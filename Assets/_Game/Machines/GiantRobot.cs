using System;
using System.Collections.Generic;
using PlanetHarvest.Mining;
using UnityEngine;

namespace PlanetHarvest.Machines
{
    /// <summary>
    /// Tuning of the giant mining robot. Kept as code defaults instead of a ScriptableObject asset (a new asset needs a
    /// .meta from the editor); save validation reads the same constants. Values are placeholders for play tests.
    /// </summary>
    public static class GiantRobotSpec
    {
        public const int Width = 64, Length = 64, Depth = 32;
        public const int HopperCubicMetres = 600;
        public const int Price = 1200;
        public const int UnlockAfterContracts = 6;
        /// <summary>Most giant robots on the planet at once (save validation and placement).</summary>
        public const int FleetLimit = 6;
        /// <summary>Beam hoppers within this distance of the robot's stand take the hopper load (m).</summary>
        public const float UnloadRange = 16;
        /// <summary>
        /// Stroke geometry: capsules of <see cref="StrokeRadius"/> along rows and layers at most
        /// <see cref="StrokeSpacing"/> apart (2·√2 &lt; 3, so the box is covered without gaps), cut into segments.
        /// </summary>
        public const float StrokeRadius = 3, StrokeSpacing = 4, StrokeSegment = 8;
        /// <summary>Pause between two strokes (s): the machine works at a visible pace and shares the scheduler budget.</summary>
        public const float StrokePause = 1.2f;
        /// <summary>Height the body model is scaled to (m).</summary>
        public const float BodyHeight = 9;
        /// <summary>Highest hardness class the giant robot cuts; harder cells stay, fully hard strokes are skipped.</summary>
        public const int Hardness = 3;

        public static long HopperCapacity => HopperCubicMetres * HarvestInventory.CubicMetre;
    }

    /// <summary>
    /// Stroke robot (pure logic, no Unity objects): the giant mining robot, and with another <see cref="RobotSpec"/> the
    /// area sweeper and the further precision robots. Its box-shaped work area is dug top-down in layers of capsule
    /// strokes; every stroke is one <see cref="ExcavationJob"/> that runs under the shared <see cref="ExcavationScheduler"/>
    /// budget and books each removed cell once into the hopper. A full hopper stops the stroke (<see cref="RobotState.Full"/>);
    /// after unloading the same stroke resumes, already removed cells are skipped. Types with
    /// <see cref="RobotSpec.SecondsPerCubicMetre"/> wait in proportion to the mined volume, so they dig at their raw rate.
    /// </summary>
    public sealed class GiantRobot
    {
        private readonly Predicate<Vector3Int> protectedCell;
        private readonly Predicate<Vector3Int> blocked;
        private readonly Action<ExcavationJob> ended;
        private readonly List<ExcavationShape> strokes = new List<ExcavationShape>();
        private readonly Planets.StrataMap strata;
        private float pause, debt;
        private int hardness;

        /// <summary>Type of the robot (area class, pace, hopper, hardness, filter).</summary>
        public RobotSpec Spec { get; }
        public RobotWorkArea Area { get; private set; }
        public HarvestInventory Hopper { get; }
        public RobotState State { get; private set; }
        /// <summary>Index of the stroke being dug (strokes before it are done).</summary>
        public int Cursor { get; private set; }
        /// <summary>Planet-local direction the body faces; zero = along the work area.</summary>
        public Vector3 Facing { get; private set; }
        public int Revision { get; private set; }
        /// <summary>Strokes that removed at least one cell (animation, dust).</summary>
        public int Strokes { get; private set; }
        /// <summary>The scheduled job of the current stroke, or null while idle.</summary>
        public ExcavationJob Job { get; private set; }
        /// <summary>Strokes skipped because every cell was too hard, cells left standing, and the hardest class met.</summary>
        public int SkippedStrokes { get; private set; }
        public int RefusedCells { get; private set; }
        public int HardestRefused { get; private set; }
        /// <summary>First held material no taker within range of the stand accepts (<see cref="NoteTakers"/>); not saved.</summary>
        public MaterialId Untaken { get; private set; }
        /// <summary>The hopper holds material and no taker in range accepts (some of) it.</summary>
        public bool NoTaker => Untaken != MaterialId.None;
        /// <summary>Some cells were too hard: refused cells or fully refused strokes.</summary>
        public bool HasRest => RefusedCells > 0 || SkippedStrokes > 0;
        /// <summary>Finished, but cells too hard for the robot were left standing.</summary>
        public bool FinishedWithRest => State == RobotState.Finished && HasRest;
        /// <summary>Display status (HUD, light): tells "no taker" apart from "full (backlog)".</summary>
        public RobotStatus Status => RobotHopper.StatusOf(State, NoTaker, HasRest);
        /// <summary>Material filter (<see cref="MaterialFilter"/>; only types with a filter, otherwise always 0).</summary>
        public int Filter { get; private set; }
        /// <summary>Material of a cell for the filter (scene: the planet's voxel data). Without it the filter blocks nothing.</summary>
        public Func<Vector3Int, MaterialId> Materials { get; set; }
        /// <summary>The robot holds a work-area reservation: placed and its order not finished or recalled.</summary>
        public bool Reserves => Placed && State != RobotState.Finished;
        /// <summary>The order ended before the last stroke (recall); the robot waits at its stand.</summary>
        public bool Recalled => Placed && State == RobotState.Finished && Cursor < strokes.Count;
        /// <summary>Area, filter and stand may change: placed and not digging (stopped, finished or recalled).</summary>
        public bool Configurable => Placed && (State == RobotState.Stopped || State == RobotState.Finished);

        private CellGate gate;
        /// <summary>Most fully refused strokes skipped in one tick (each costs one job object).</summary>
        private const int SkipPerTick = 8;
        /// <summary>Most waiting time a paced robot carries into the next stroke (s): no bursts after a long frame.</summary>
        private const float MaxCarry = .5f;

        /// <param name="strata">Layers of the planet; null cuts every layer (tests, planets without strata).</param>
        public GiantRobot(int hopperCubicMetres, Predicate<Vector3Int> protectedCell, Planets.StrataMap strata = null)
            : this(RobotCatalog.Giant, hopperCubicMetres, protectedCell, strata) { }

        /// <summary>Stroke robot of a catalog type with the type's hopper.</summary>
        public GiantRobot(RobotSpec spec, Predicate<Vector3Int> protectedCell, Planets.StrataMap strata = null)
            : this(spec, spec != null ? spec.HopperCubicMetres : 0, protectedCell, strata) { }

        private GiantRobot(RobotSpec spec, int hopperCubicMetres, Predicate<Vector3Int> protectedCell, Planets.StrataMap strata)
        {
            Spec = spec ?? throw new ArgumentNullException(nameof(spec));
            if (hopperCubicMetres < 1) throw new ArgumentOutOfRangeException(nameof(hopperCubicMetres));
            Hopper = new HarvestInventory(hopperCubicMetres * HarvestInventory.CubicMetre);
            this.protectedCell = protectedCell ?? (_ => false);
            this.strata = strata;
            blocked = Blocked;
            ended = OnEnded;
            hardness = spec.Hardness;
            gate = new CellGate(strata, new Clearance(hardness), blocked);
        }

        /// <summary>
        /// Highest hardness class cut (the type's hardness, raised by depot stage 2 within the contract floors, see
        /// <see cref="RobotSpec.HardnessAt"/>). A running stroke keeps the class it started with.
        /// </summary>
        public int Hardness
        {
            get => hardness;
            set
            {
                value = Mathf.Clamp(value, 0, RobotHopper.MaxHardness);
                if (value == hardness) return;
                hardness = value;
                gate = new CellGate(strata, new Clearance(hardness), blocked);
            }
        }

        public bool Placed => Area != null;
        public int StrokeCount => strokes.Count;
        public float Progress => strokes.Count == 0 ? 0 : (float)Cursor / strokes.Count;
        public ExcavationShape Stroke(int index) => strokes[index];
        public ExcavationShape CurrentStroke => strokes[Mathf.Clamp(Cursor, 0, strokes.Count - 1)];
        /// <summary>Free room a full robot waits for before it digs again (no stop-and-go for single cubic metres).</summary>
        public long ResumeFree => Math.Min(Hopper.Capacity, Spec.ResumeCubicMetres * HarvestInventory.CubicMetre);

        /// <summary>Cells outside the work area, protected cells and filtered cells are never removed.</summary>
        public bool Blocked(Vector3Int cell) => Area == null || !Area.Contains(cell) || protectedCell(cell) || Filtered(cell);

        /// <summary>True if the filter excludes the cell's material.</summary>
        public bool Filtered(Vector3Int cell) =>
            Filter != MaterialFilter.All && Materials != null && !MaterialFilter.Allows(Filter, Materials(cell));

        public void Place(RobotWorkArea area, Vector3 facing = default)
        {
            if (area == null) throw new ArgumentNullException(nameof(area));
            if (area.Class != Spec.Class) throw new ArgumentException("The work area belongs to another robot type.", nameof(area));
            CancelJob();
            Area = area;
            Facing = facing;
            BuildStrokes(area, strokes);
            Cursor = 0;
            State = RobotState.Stopped;
            ResetCounters();
            Revision++;
        }

        /// <summary>Places the robot with a material filter (types with a filter only). The hopper keeps its load.</summary>
        public void Place(RobotWorkArea area, Vector3 facing, int filter)
        {
            if (!Spec.IsValidFilter(filter)) throw new ArgumentOutOfRangeException(nameof(filter));
            Place(area, facing);
            Filter = filter;
        }

        /// <summary>
        /// New work area and filter for a placed robot that is not digging (stopped, finished or recalled). The stand and
        /// the hopper stay; the order starts again with the first stroke. False otherwise.
        /// </summary>
        public bool Configure(RobotWorkArea area, int filter)
        {
            if (!Configurable || area == null || area.Class != Spec.Class || !Spec.IsValidFilter(filter)) return false;
            CancelJob();
            Area = area;
            BuildStrokes(area, strokes);
            Filter = filter;
            Cursor = 0;
            State = RobotState.Stopped;
            ResetCounters();
            Revision++;
            return true;
        }

        /// <summary>
        /// Recall: cancels the running stroke and ends the order (state finished, the reservation ends); the robot keeps
        /// its stand and load and can be moved or configured. False if not placed or already finished.
        /// </summary>
        public bool Recall()
        {
            if (!Placed || State == RobotState.Finished) return false;
            CancelJob();
            State = RobotState.Finished;
            Revision++;
            return true;
        }

        private void ResetCounters()
        {
            SkippedStrokes = 0;
            RefusedCells = 0;
            HardestRefused = 0;
            Untaken = MaterialId.None;
        }

        /// <summary>Removes the robot. Only allowed with an empty hopper so no material is lost.</summary>
        public bool TryRemove()
        {
            if (!Placed || Hopper.Amount != 0) return false;
            CancelJob();
            Area = null;
            strokes.Clear();
            State = RobotState.Stopped;
            Filter = MaterialFilter.All;
            ResetCounters();
            Revision++;
            return true;
        }

        /// <summary>
        /// Removes the robot with its load: the whole hopper first moves into <paramref name="catcher"/> (the caller's
        /// collecting container), then the running stroke is cancelled and the robot removed. Nothing changes when the
        /// catcher cannot take everything. Jobs book on the same thread, so nothing arrives between the two steps.
        /// </summary>
        public bool TryRemove(HarvestInventory catcher)
        {
            if (!Placed || !RobotHopper.TryEmptyInto(Hopper, catcher)) return false;
            return TryRemove();
        }

        /// <summary>
        /// Result of the taker check at the stand (scene side, host and guest): the first held material without a
        /// taker in range, or <see cref="MaterialId.None"/>. An empty hopper never reports a missing taker.
        /// </summary>
        public void NoteTakers(MaterialId untaken)
        {
            if (Hopper.Amount == 0) untaken = MaterialId.None;
            if (untaken == Untaken) return;
            Untaken = untaken;
            Revision++;
        }

        public void Toggle()
        {
            if (!Placed) return;
            if (State == RobotState.Stopped) State = Cursor >= strokes.Count ? RobotState.Finished : RobotState.Working;
            else if (State == RobotState.Working || State == RobotState.Full)
            {
                State = RobotState.Stopped;
                CancelJob();
            }
            Revision++;
        }

        /// <summary>
        /// Host tick: resumes after unloading and starts the next stroke as a job when none is running and the stroke
        /// pause (<see cref="RobotSpec.StrokePause"/> plus the volume wait of paced types) has passed.
        /// <paramref name="enqueue"/> hands the job to the scheduler; false (queue full) retries on the next tick.
        /// </summary>
        public void Advance(float seconds, Func<ExcavationJob, bool> enqueue)
        {
            if (!Placed || enqueue == null) return;
            if (State == RobotState.Full && Hopper.Free >= ResumeFree) { State = RobotState.Working; Revision++; }
            if (State != RobotState.Working || Job != null) return;
            if (seconds > 0) pause += seconds;
            float required = Spec.StrokePause + debt;
            if (pause < required) return;
            if (Cursor >= strokes.Count) { State = RobotState.Finished; Revision++; return; }
            if (Hopper.Free < HarvestInventory.CubicMetre) { State = RobotState.Full; Revision++; return; }
            var job = new ExcavationJob(strokes[Cursor], Hopper, in gate);
            // A stroke whose every cell is too hard is not queued: skip it without waiting for the pause. With a filter
            // the job runs anyway, so filtered cells are not reported as too hard (the gate tests protection first).
            for (int skipped = 0; job.FullyRefused && Filter == MaterialFilter.All; )
            {
                SkippedStrokes++;
                HardestRefused = Math.Max(HardestRefused, hardness + 1);
                Cursor++;
                Revision++;
                if (Cursor >= strokes.Count) { State = RobotState.Finished; return; }
                if (++skipped >= SkipPerTick) return;
                job = new ExcavationJob(strokes[Cursor], Hopper, in gate);
            }
            job.Ended += ended;
            Job = job;
            // The giant robot keeps its fixed pause; paced types carry the rest of the tick so they keep their rate.
            pause = Spec.SecondsPerCubicMetre > 0 ? Mathf.Min(pause - required, MaxCarry) : 0;
            debt = 0;
            if (!enqueue(job) && Job == job)
            {
                job.Ended -= ended;
                Job = null;
            }
        }

        private void OnEnded(ExcavationJob job)
        {
            job.Ended -= ended;
            if (job != Job) return;
            Job = null;
            if (job.Mined > 0) Strokes++;
            debt += job.Mined * Spec.SecondsPerCubicMetre;
            RefusedCells += job.Refused;
            HardestRefused = Math.Max(HardestRefused, job.HardestRefused);
            if (job.State == ExcavationState.Finished) Cursor++;
            else if (job.State == ExcavationState.Full && State == RobotState.Working) State = RobotState.Full;
            // Cancelled: the same stroke starts again; removed cells are skipped then.
            Revision++;
        }

        private void CancelJob()
        {
            var job = Job;
            Job = null;
            if (job == null) return;
            job.Ended -= ended;
            debt += job.Mined * Spec.SecondsPerCubicMetre;
            job.Cancel();
        }

        /// <summary>
        /// Strokes of a work area, top layer first; rows alternate direction like a plough. Every cell inside the area
        /// lies in at least one stroke (rows and layers are at most <see cref="GiantRobotSpec.StrokeSpacing"/> apart).
        /// The strokes follow the area box (<see cref="RobotWorkArea.Box"/>): the inclusive box of giant areas, the exact
        /// box of sweeper and precision areas.
        /// </summary>
        public static void BuildStrokes(RobotWorkArea area, List<ExcavationShape> into)
        {
            into.Clear();
            float spacing = GiantRobotSpec.StrokeSpacing, radius = GiantRobotSpec.StrokeRadius, segment = GiantRobotSpec.StrokeSegment;
            area.Box(out float minA, out float maxA, out float minB, out float maxB, out float bottom, out float top);
            float width = maxA - minA, length = maxB - minB, height = top - bottom;
            int layers = Mathf.Max(1, Mathf.CeilToInt(height / spacing));
            int rows = Mathf.Max(1, Mathf.CeilToInt(length / spacing));
            int pieces = Mathf.Max(1, Mathf.CeilToInt(width / segment));
            float layerStep = height / layers, rowStep = length / rows, pieceStep = width / pieces;
            int row = 0;
            for (int layer = 0; layer < layers; layer++)
            {
                float h = top - (layer + .5f) * layerStep;
                for (int r = 0; r < rows; r++, row++)
                {
                    float b = minB + (r + .5f) * rowStep;
                    for (int i = 0; i < pieces; i++)
                    {
                        int piece = row % 2 == 0 ? i : pieces - 1 - i;
                        float a0 = minA + piece * pieceStep, a1 = a0 + pieceStep;
                        if (row % 2 != 0) (a0, a1) = (a1, a0);
                        into.Add(new ExcavationShape(area.Point(a0, b, h), area.Point(a1, b, h), radius));
                    }
                }
            }
        }

        public RobotSnapshot Capture()
        {
            var state = new RobotSnapshot
            {
                placed = Placed, centre = Placed ? Area.Centre : default, cursor = Cursor, state = State, timer = 0,
                hopper = new long[HarvestInventory.MaterialSlots], facing = Placed ? Facing : Vector3.zero,
                kind = (int)Spec.Class, refused = Placed ? RefusedCells : 0, hardest = Placed ? HardestRefused : 0,
                skipped = Placed ? SkippedStrokes : 0, width = Placed ? Area.Width : 0, length = Placed ? Area.Length : 0,
                depth = Placed ? Area.Depth : 0, filter = Placed ? Filter : 0
            };
            for (int m = 0; m < state.hopper.Length; m++) state.hopper[m] = Hopper.AmountOf((MaterialId)m);
            return state;
        }

        /// <summary>
        /// Applies a validated snapshot; the strokes are rebuilt only when the area moved or changed size (guest
        /// updates). <paramref name="area"/> builds the default-size area for a centre; a saved size replaces it, absent
        /// size fields (older saves) keep the default.
        /// </summary>
        public void Restore(RobotSnapshot state, Func<Vector3Int, RobotWorkArea> area)
        {
            CancelJob();
            Hopper.Empty();
            if (state == null || !state.placed)
            {
                Area = null;
                strokes.Clear();
                State = RobotState.Stopped;
                Cursor = 0;
                Filter = MaterialFilter.All;
                ResetCounters();
                Revision++;
                return;
            }
            bool sized = DrillRobot.HasSize(state);
            bool rebuild = Area == null || Area.Centre != state.centre ||
                (sized && !Area.Sized(state.width, state.length, state.depth));
            RobotWorkArea next = null;
            if (!rebuild && !sized)
            {
                // Older entry without a size: the default size of the type decides.
                next = area(state.centre);
                rebuild = !Area.Sized(next.Width, next.Length, next.Depth);
            }
            if (rebuild)
            {
                next ??= area(state.centre);
                if (sized) next = next.Resized(state.width, state.length, state.depth);
                Area = next;
                BuildStrokes(Area, strokes);
            }
            Facing = state.facing;
            Cursor = Mathf.Clamp(state.cursor, 0, strokes.Count);
            State = state.state;
            Filter = Spec.Filter ? state.filter : MaterialFilter.All;
            RefusedCells = Math.Max(0, state.refused);
            HardestRefused = Mathf.Clamp(state.hardest, 0, RobotHopper.MaxHardness);
            SkippedStrokes = Math.Max(0, state.skipped);
            for (int m = 1; m < state.hopper.Length; m++)
                if (state.hopper[m] > 0) Hopper.TryAdd((MaterialId)m, state.hopper[m]);
            if (Hopper.Amount == 0) Untaken = MaterialId.None;
            Revision++;
        }

        /// <summary>One fleet entry: a placed giant robot with a hopper within capacity.</summary>
        public static void Validate(RobotSnapshot state, long hopperCapacity)
        {
            if (state == null || !state.placed || state.kind != (int)RobotClass.Giant)
                throw new System.IO.InvalidDataException("Ungültiger Großroboter.");
            DrillRobot.Validate(state, hopperCapacity, float.MaxValue);
        }

        /// <summary>One fleet entry of a catalog type: placed, of this type, hopper within the type's capacity, no foreign filter.</summary>
        public static void Validate(RobotSnapshot state, RobotSpec spec)
        {
            if (spec == null) throw new ArgumentNullException(nameof(spec));
            if (state == null || !state.placed || state.kind != (int)spec.Class)
                throw new System.IO.InvalidDataException("Ungültiger Roboter in der Flotte.");
            DrillRobot.Validate(state, spec.HopperCapacity, float.MaxValue);
            if (!spec.IsValidFilter(state.filter)) throw new System.IO.InvalidDataException("Ungültiger Materialfilter.");
        }

        /// <summary>The whole fleet (version 15); null and empty are valid.</summary>
        public static void ValidateFleet(RobotSnapshot[] fleet, long hopperCapacity)
        {
            if (fleet == null) return;
            if (fleet.Length > GiantRobotSpec.FleetLimit) throw new System.IO.InvalidDataException("Zu viele Großroboter.");
            foreach (var state in fleet) Validate(state, hopperCapacity);
        }

        /// <summary>
        /// A fleet of one catalog type (precision, sweeper or giant); null and empty are valid. At most the type's limit at
        /// depot stage 2: robots stay when the depot is removed later.
        /// </summary>
        public static void ValidateFleet(RobotSnapshot[] fleet, RobotSpec spec)
        {
            if (spec == null) throw new ArgumentNullException(nameof(spec));
            if (fleet == null) return;
            if (fleet.Length > spec.MaxLimit) throw new System.IO.InvalidDataException("Zu viele Roboter dieses Typs.");
            foreach (var state in fleet) Validate(state, spec);
        }

        /// <summary>Material held by all fleet hoppers (material balance).</summary>
        public static long Holding(RobotSnapshot[] fleet, MaterialId material)
        {
            if (fleet == null) return 0;
            long total = 0;
            foreach (var state in fleet) total += DrillRobot.Holding(state, material);
            return total;
        }
    }
}
