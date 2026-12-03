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
        /// <summary>Beam hoppers within this distance of the body take the hopper load (m).</summary>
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
    /// Giant mining robot (pure logic, no Unity objects). Its box-shaped work area (up to 64 × 64 × 32 cells) is dug
    /// top-down in layers of capsule strokes; every stroke is one <see cref="ExcavationJob"/> that runs under the shared
    /// <see cref="ExcavationScheduler"/> budget and books each removed cell once into the hopper. A full hopper stops the
    /// stroke (<see cref="RobotState.Full"/>); after unloading the same stroke resumes, already removed cells are skipped.
    /// </summary>
    public sealed class GiantRobot
    {
        private readonly Predicate<Vector3Int> protectedCell;
        private readonly Predicate<Vector3Int> blocked;
        private readonly Action<ExcavationJob> ended;
        private readonly List<ExcavationShape> strokes = new List<ExcavationShape>();
        private float pause;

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

        private readonly CellGate gate;
        /// <summary>Most fully refused strokes skipped in one tick (each costs one job object).</summary>
        private const int SkipPerTick = 8;

        /// <param name="strata">Layers of the planet; null cuts every layer (tests, planets without strata).</param>
        public GiantRobot(int hopperCubicMetres, Predicate<Vector3Int> protectedCell, Planets.StrataMap strata = null)
        {
            if (hopperCubicMetres < 1) throw new ArgumentOutOfRangeException(nameof(hopperCubicMetres));
            Hopper = new HarvestInventory(hopperCubicMetres * HarvestInventory.CubicMetre);
            this.protectedCell = protectedCell ?? (_ => false);
            blocked = Blocked;
            ended = OnEnded;
            gate = new CellGate(strata, new Clearance(GiantRobotSpec.Hardness), blocked);
        }

        public bool Placed => Area != null;
        public int StrokeCount => strokes.Count;
        public float Progress => strokes.Count == 0 ? 0 : (float)Cursor / strokes.Count;
        public ExcavationShape Stroke(int index) => strokes[index];
        public ExcavationShape CurrentStroke => strokes[Mathf.Clamp(Cursor, 0, strokes.Count - 1)];
        /// <summary>Free room a full robot waits for before it digs again (no stop-and-go for single cubic metres).</summary>
        public long ResumeFree => Math.Min(Hopper.Capacity, 16 * HarvestInventory.CubicMetre);

        /// <summary>Cells outside the work area and protected cells are never removed.</summary>
        public bool Blocked(Vector3Int cell) => Area == null || !Area.Contains(cell) || protectedCell(cell);

        public void Place(RobotWorkArea area, Vector3 facing = default)
        {
            if (area == null) throw new ArgumentNullException(nameof(area));
            if (area.Class != RobotClass.Giant) throw new ArgumentException("A giant robot needs a giant work area.", nameof(area));
            CancelJob();
            Area = area;
            Facing = facing;
            BuildStrokes(area, strokes);
            Cursor = 0;
            State = RobotState.Stopped;
            Revision++;
        }

        /// <summary>Removes the robot. Only allowed with an empty hopper so no material is lost.</summary>
        public bool TryRemove()
        {
            if (!Placed || Hopper.Amount != 0) return false;
            CancelJob();
            Area = null;
            strokes.Clear();
            State = RobotState.Stopped;
            Revision++;
            return true;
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
        /// Host tick: resumes after unloading and starts the next stroke as a job when none is running and
        /// <see cref="GiantRobotSpec.StrokePause"/> has passed. <paramref name="enqueue"/> hands the job to the
        /// scheduler; false (queue full) retries on the next tick.
        /// </summary>
        public void Advance(float seconds, Func<ExcavationJob, bool> enqueue)
        {
            if (!Placed || enqueue == null) return;
            if (State == RobotState.Full && Hopper.Free >= ResumeFree) { State = RobotState.Working; Revision++; }
            if (State != RobotState.Working || Job != null) return;
            if (seconds > 0) pause += seconds;
            if (pause < GiantRobotSpec.StrokePause) return;
            if (Cursor >= strokes.Count) { State = RobotState.Finished; Revision++; return; }
            if (Hopper.Free < HarvestInventory.CubicMetre) { State = RobotState.Full; Revision++; return; }
            var job = new ExcavationJob(strokes[Cursor], Hopper, in gate);
            // A stroke whose every cell is too hard is not queued: skip it without waiting for the pause.
            for (int skipped = 0; job.FullyRefused; )
            {
                SkippedStrokes++;
                HardestRefused = Math.Max(HardestRefused, GiantRobotSpec.Hardness + 1);
                Cursor++;
                Revision++;
                if (Cursor >= strokes.Count) { State = RobotState.Finished; return; }
                if (++skipped >= SkipPerTick) return;
                job = new ExcavationJob(strokes[Cursor], Hopper, in gate);
            }
            job.Ended += ended;
            Job = job;
            pause = 0;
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
            job.Cancel();
        }

        /// <summary>
        /// Strokes of a giant work area, top layer first; rows alternate direction like a plough. Every cell inside the
        /// area lies in at least one stroke (rows and layers are at most <see cref="GiantRobotSpec.StrokeSpacing"/> apart).
        /// </summary>
        public static void BuildStrokes(RobotWorkArea area, List<ExcavationShape> into)
        {
            into.Clear();
            float spacing = GiantRobotSpec.StrokeSpacing, radius = GiantRobotSpec.StrokeRadius, segment = GiantRobotSpec.StrokeSegment;
            float top = RobotWorkArea.Above + .5f, height = top + area.Depth;
            int layers = Mathf.Max(1, Mathf.CeilToInt(height / spacing));
            int rows = Mathf.Max(1, Mathf.CeilToInt(area.Length / spacing));
            int pieces = Mathf.Max(1, Mathf.CeilToInt(area.Width / segment));
            float layerStep = height / layers, rowStep = (float)area.Length / rows, pieceStep = (float)area.Width / pieces;
            int row = 0;
            for (int layer = 0; layer < layers; layer++)
            {
                float h = top - (layer + .5f) * layerStep;
                for (int r = 0; r < rows; r++, row++)
                {
                    float b = -area.Length * .5f + (r + .5f) * rowStep;
                    for (int i = 0; i < pieces; i++)
                    {
                        int piece = row % 2 == 0 ? i : pieces - 1 - i;
                        float a0 = -area.Width * .5f + piece * pieceStep, a1 = a0 + pieceStep;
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
                kind = (int)RobotClass.Giant
            };
            for (int m = 0; m < state.hopper.Length; m++) state.hopper[m] = Hopper.AmountOf((MaterialId)m);
            return state;
        }

        /// <summary>Applies a validated snapshot; the strokes are rebuilt only when the area moved (guest updates).</summary>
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
                Revision++;
                return;
            }
            if (Area == null || Area.Centre != state.centre)
            {
                Area = area(state.centre);
                BuildStrokes(Area, strokes);
            }
            Facing = state.facing;
            Cursor = Mathf.Clamp(state.cursor, 0, strokes.Count);
            State = state.state;
            for (int m = 1; m < state.hopper.Length; m++)
                if (state.hopper[m] > 0) Hopper.TryAdd((MaterialId)m, state.hopper[m]);
            Revision++;
        }

        /// <summary>One fleet entry: a placed giant robot with a hopper within capacity.</summary>
        public static void Validate(RobotSnapshot state, long hopperCapacity)
        {
            if (state == null || !state.placed || state.kind != (int)RobotClass.Giant)
                throw new System.IO.InvalidDataException("Ungültiger Großroboter.");
            DrillRobot.Validate(state, hopperCapacity, float.MaxValue);
        }

        /// <summary>The whole fleet (version 15); null and empty are valid.</summary>
        public static void ValidateFleet(RobotSnapshot[] fleet, long hopperCapacity)
        {
            if (fleet == null) return;
            if (fleet.Length > GiantRobotSpec.FleetLimit) throw new System.IO.InvalidDataException("Zu viele Großroboter.");
            foreach (var state in fleet) Validate(state, hopperCapacity);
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
