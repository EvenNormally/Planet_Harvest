using System;
using System.Collections.Generic;
using PlanetHarvest.Mining;
using UnityEngine;

namespace PlanetHarvest.Machines
{
    public enum RobotState
    {
        Stopped = 0,
        Working = 1,
        /// <summary>Hopper full; waits for unloading.</summary>
        Full = 2,
        /// <summary>Work area cleared, or the order was recalled (<see cref="DrillRobot.Recalled"/>).</summary>
        Finished = 3
    }

    /// <summary>
    /// What the HUD and the status light show for a robot. Derived from <see cref="RobotState"/>, the taker check and
    /// the hardness counters; never saved (the saved <see cref="RobotState"/> keeps its values).
    /// </summary>
    public enum RobotStatus
    {
        Stopped = 0,
        Working = 1,
        /// <summary>Hopper full and a taker in range, but the taker is full too (backlog in the chain).</summary>
        Backlog = 2,
        /// <summary>Hopper full and no taker within unload range of the stand takes (some of) its material.</summary>
        NoTaker = 3,
        Finished = 4,
        /// <summary>Finished, but cells too hard for the robot were left standing.</summary>
        FinishedWithRest = 5
    }

    /// <summary>
    /// Further takers of robot loads next to the beam hoppers (buffer store, sorter …). Robots unload into them from
    /// their stand and count them in the taker check. Implementations move material only by
    /// <see cref="HarvestInventory.TransferTo(HarvestInventory, MaterialId, long)"/>, so every cubic metre stays booked once.
    /// </summary>
    public interface IRobotTaker
    {
        /// <summary>Whether a taker within <paramref name="range"/> of <paramref name="world"/> accepts the material at all (full or not).</summary>
        bool Takes(MaterialId material, Vector3 world, float range);
        /// <summary>Moves what the takers in range accept from <paramref name="source"/>; returns the moved volume.</summary>
        long Feed(HarvestInventory source, Vector3 world, float range);
    }

    /// <summary>Pure helpers shared by all robot types (hopper transfers, taker check, status).</summary>
    public static class RobotHopper
    {
        /// <summary>Highest hardness class a save may report as refused (sanity limit of the validation).</summary>
        public const int MaxHardness = 16;

        /// <summary>
        /// First material held in <paramref name="hopper"/> that no taker accepts (<paramref name="takes"/> false), or
        /// <see cref="MaterialId.None"/> when every held material has a taker or the hopper is empty. No allocation.
        /// </summary>
        public static MaterialId Untaken(HarvestInventory hopper, Func<MaterialId, bool> takes)
        {
            if (hopper == null || hopper.Amount == 0) return MaterialId.None;
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
            {
                var material = (MaterialId)m;
                if (hopper.AmountOf(material) > 0 && (takes == null || !takes(material))) return material;
            }
            return MaterialId.None;
        }

        /// <summary>
        /// Moves the whole content of <paramref name="source"/> into <paramref name="target"/>, or nothing at all: false
        /// (and both unchanged) when the target cannot take every material completely. Every unit stays booked once.
        /// </summary>
        public static bool TryEmptyInto(HarvestInventory source, HarvestInventory target)
        {
            if (source == null || target == null || ReferenceEquals(source, target) || source.InTransit || target.InTransit) return false;
            if (source.Amount == 0) return true;
            // Both limits of the target: bulk only in its base part, everything within base part and ore compartment.
            if (target.Capacity - target.BulkAmount < source.BulkAmount || target.FreeForOre < source.Amount) return false;
            long[] moved = null;
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
            {
                var material = (MaterialId)m;
                long amount = source.AmountOf(material);
                if (amount == 0) continue;
                long done = source.TransferTo(target, material, amount);
                if (done > 0) (moved ??= new long[HarvestInventory.MaterialSlots])[m] = done;
                if (done == amount) continue;
                // The target refuses a material (single-material inventory): put everything back.
                if (moved != null)
                    for (int k = 1; k < moved.Length; k++)
                        if (moved[k] > 0) target.TransferTo(source, (MaterialId)k, moved[k]);
                return false;
            }
            return true;
        }

        /// <summary>Display status from the saved state, the taker check and the left-standing cells.</summary>
        public static RobotStatus StatusOf(RobotState state, bool noTaker, bool rest) => state switch
        {
            RobotState.Working => RobotStatus.Working,
            RobotState.Full => noTaker ? RobotStatus.NoTaker : RobotStatus.Backlog,
            RobotState.Finished => rest ? RobotStatus.FinishedWithRest : RobotStatus.Finished,
            _ => RobotStatus.Stopped
        };
    }

    /// <summary>
    /// Robot types. Values are save data (<see cref="RobotSnapshot.kind"/>) and the ids of <see cref="RobotCatalog"/>:
    /// append only.
    /// </summary>
    public enum RobotClass
    {
        /// <summary>The precision robot (former drill robot): the single <c>robot</c> entry of the save and the <c>precision</c> fleet.</summary>
        Drill = 0,
        /// <summary>Giant mining robot of the fleet (version 15).</summary>
        Giant = 1,
        /// <summary>Area sweeper: wide, shallow work areas (Plan 5.1).</summary>
        Sweeper = 2
    }

    /// <summary>Largest work area per robot class (cells); the catalog narrows this to the choosable sizes.</summary>
    public readonly struct RobotClassLimits
    {
        public readonly int MaxWidth, MaxLength, MaxDepth;

        public RobotClassLimits(int maxWidth, int maxLength, int maxDepth)
        {
            MaxWidth = maxWidth;
            MaxLength = maxLength;
            MaxDepth = maxDepth;
        }

        public static RobotClassLimits Of(RobotClass robotClass) => robotClass switch
        {
            RobotClass.Giant => new RobotClassLimits(64, 64, 32),
            RobotClass.Sweeper => new RobotClassLimits(32, 32, 3),
            _ => new RobotClassLimits(32, 32, 16)
        };
    }

    /// <summary>
    /// Box-shaped work area on the planet surface in planet-local cell space. The box is aligned with the local
    /// up direction at its centre; it is excavated in horizontal tranches from the top down.
    /// A cell belongs to the area by its centre. Precision and sweeper areas use an exact half-open box (an aligned
    /// W × L × D area holds exactly W·L·(D + 2) cells: D layers below the stand cell's top and two above it); giant areas
    /// keep the inclusive box of version 15.
    /// </summary>
    public sealed class RobotWorkArea
    {
        public const float Above = 2f;
        private readonly List<Vector3Int> contacts = new List<Vector3Int>();
        /// <summary>Box in the area frame (right, forward, up from <see cref="Point"/> origin).</summary>
        private readonly float minA, maxA, minB, maxB, bottom, top;
        private readonly bool exact;
        private readonly int rows, cols;
        /// <summary>Cells of each contact (precision robots, built on first use): CSR offsets and cells.</summary>
        private int[] patchStart;
        private Vector3Int[] patchCells;

        public Vector3Int Centre { get; }
        public int Width { get; }
        public int Length { get; }
        public int Depth { get; }
        public Vector3 Up { get; }
        public Vector3 Right { get; }
        public Vector3 Forward { get; }
        public IReadOnlyList<Vector3Int> Contacts => contacts;
        public int Tranches => Depth + Mathf.CeilToInt(Above);

        /// <summary>Class whose limits the area obeys; giant and sweeper areas are dug by strokes, not contacts.</summary>
        public RobotClass Class { get; }

        public RobotWorkArea(Vector3Int centre, int width, int length, int depth) : this(centre, width, length, depth, RobotClass.Drill) { }

        public RobotWorkArea(Vector3Int centre, int width, int length, int depth, RobotClass robotClass)
        {
            var limits = RobotClassLimits.Of(robotClass);
            if (width < 2 || length < 2 || depth < 1 || width > limits.MaxWidth || length > limits.MaxLength || depth > limits.MaxDepth)
                throw new ArgumentOutOfRangeException(nameof(width));
            Vector3 position = (Vector3)centre + Vector3.one * .5f;
            if (position.sqrMagnitude < 1) throw new ArgumentOutOfRangeException(nameof(centre));
            Centre = centre;
            Width = width;
            Length = length;
            Depth = depth;
            Class = robotClass;
            Up = position.normalized;
            Right = Vector3.Cross(Up, Mathf.Abs(Up.y) < .9f ? Vector3.up : Vector3.right).normalized;
            Forward = Vector3.Cross(Right, Up);
            exact = robotClass != RobotClass.Giant;
            float w = width * .5f, l = length * .5f;
            if (exact)
            {
                // Bounds between cell centres (half-integers in an aligned frame), so the cell count does not depend on
                // tiny tilts of the frame: offsets −W/2 … W/2−1 across, −L/2 … L/2−1 along, −D+1 … +2 up.
                minA = -w - .5f;
                maxA = w - .5f;
                minB = -l - .5f;
                maxB = l - .5f;
                bottom = -depth + .5f;
            }
            else
            {
                minA = -w;
                maxA = w;
                minB = -l;
                maxB = l;
                bottom = -depth;
            }
            top = Above + .5f;
            // Giant and sweeper robots dig whole capsule strokes (GiantRobot.BuildStrokes); only the precision robot walks contacts.
            if (robotClass != RobotClass.Drill) return;
            cols = width / 2;
            for (float b = -length * .5f + 1; b <= length * .5f - 1 + 1e-3f; b += 2) rows++;
            // Tranches from the top: every layer is visited on a 2-cell grid, rows alternating like a plough.
            for (int layer = 0; layer < Tranches; layer++)
            {
                float height = Above - layer;
                int row = 0;
                for (float b = -length * .5f + 1; b <= length * .5f - 1 + 1e-3f; b += 2, row++)
                for (int i = 0; i <= width / 2 - 1; i++)
                {
                    float a = row % 2 == 0 ? -width * .5f + 1 + i * 2 : width * .5f - 1 - i * 2;
                    contacts.Add(Cell(a, b, height));
                }
            }
        }

        public Vector3 Point(float right, float forward, float up) =>
            (Vector3)Centre + Vector3.one * .5f + Right * right + Forward * forward + Up * up;

        /// <summary>Stand of the robot (planet-local): the centre of the cell the work area snapped to at placement.</summary>
        public Vector3 Stand => StandOf(Centre);

        /// <summary>
        /// Stand for a work-area cell (planet-local). Unloading is measured from here, not from the walking body. The
        /// cell is derived from the confirmed foot (<c>AreaCell</c>: foot − 0.3 m along the radial up, floored), so the
        /// stand lies within about 1.2 m of the foot and needs no field of its own in the save: preview, host, guest and
        /// a loaded game all get the same point from the saved <see cref="RobotSnapshot.centre"/>.
        /// </summary>
        public static Vector3 StandOf(Vector3Int centre) => (Vector3)centre + Vector3.one * .5f;

        private Vector3Int Cell(float right, float forward, float up) => Vector3Int.FloorToInt(Point(right, forward, up));

        public bool Contains(Vector3Int cell)
        {
            Vector3 d = (Vector3)(cell - Centre);
            float a = Vector3.Dot(d, Right), b = Vector3.Dot(d, Forward), h = Vector3.Dot(d, Up);
            if (!exact) return Mathf.Abs(a) <= Width * .5f && Mathf.Abs(b) <= Length * .5f && h >= -Depth && h <= Above + .5f;
            return InBox(a, b, h);
        }

        private bool InBox(float a, float b, float h) => a >= minA && a < maxA && b >= minB && b < maxB && h > bottom && h <= top;

        /// <summary>The area box in its own frame (across, along, up), measured from <see cref="Point"/>'s origin.</summary>
        public void Box(out float minRight, out float maxRight, out float minForward, out float maxForward, out float minUp, out float maxUp)
        {
            minRight = minA;
            maxRight = maxA;
            minForward = minB;
            maxForward = maxB;
            minUp = bottom;
            maxUp = top;
        }

        /// <summary>
        /// Planet-local corner <paramref name="k"/> of the box: 0–3 top, 4–7 bottom, each ring (−a,−b), (a,−b), (a,b), (−a,b)
        /// (the order of the units' <c>AreaCorners</c>).
        /// </summary>
        public Vector3 Corner(int k)
        {
            int ring = k % 4;
            return Point(ring == 0 || ring == 3 ? minA : maxA, ring < 2 ? minB : maxB, k < 4 ? top : bottom);
        }

        /// <summary>Planet-local centre of the box and its half extents along right, forward and up (overlap tests).</summary>
        public Vector3 BoxCentre => Point((minA + maxA) * .5f, (minB + maxB) * .5f, (bottom + top) * .5f);
        public Vector3 HalfExtents => new Vector3((maxA - minA) * .5f, (maxB - minB) * .5f, (top - bottom) * .5f);

        /// <summary>Inclusive bounds of every cell that may belong to the area (by its centre).</summary>
        public void CellBounds(out Vector3Int min, out Vector3Int max)
        {
            Vector3 lo = Vector3.positiveInfinity, hi = Vector3.negativeInfinity;
            for (int k = 0; k < 8; k++)
            {
                Vector3 corner = Corner(k);
                lo = Vector3.Min(lo, corner);
                hi = Vector3.Max(hi, corner);
            }
            // A cell's centre is cell + 0.5.
            min = Vector3Int.FloorToInt(lo - Vector3.one * .5f);
            max = Vector3Int.CeilToInt(hi - Vector3.one * .5f);
        }

        /// <summary>Appends every cell of the area (tests, overlays; allocates through the list only).</summary>
        public void Cells(List<Vector3Int> into)
        {
            CellBounds(out var min, out var max);
            for (int x = min.x; x <= max.x; x++)
            for (int y = min.y; y <= max.y; y++)
            for (int z = min.z; z <= max.z; z++)
            {
                var cell = new Vector3Int(x, y, z);
                if (Contains(cell)) into.Add(cell);
            }
        }

        /// <summary>Same centre and class, other size (configuring a placed robot, restoring a saved size).</summary>
        public RobotWorkArea Resized(int width, int length, int depth) =>
            width == Width && length == Length && depth == Depth ? this : new RobotWorkArea(Centre, width, length, depth, Class);

        /// <summary>True if this area has the given size.</summary>
        public bool Sized(int width, int length, int depth) => width == Width && length == Length && depth == Depth;

        /// <summary>
        /// First index into <see cref="PatchCell"/> of the cells a contact owns (precision areas). Every cell of the area
        /// belongs to exactly one contact: the 2 × 2 column of its tranche around the contact, so cutting every patch in
        /// order clears the whole area top-down. Built on first use (placement, not per frame).
        /// </summary>
        public int PatchBegin(int contact)
        {
            EnsurePatches();
            return patchStart[contact];
        }

        /// <summary>End (exclusive) of a contact's cells, see <see cref="PatchBegin"/>.</summary>
        public int PatchEnd(int contact)
        {
            EnsurePatches();
            return patchStart[contact + 1];
        }

        public Vector3Int PatchCell(int index)
        {
            EnsurePatches();
            return patchCells[index];
        }

        /// <summary>Number of cells in all patches (precision areas: every cell of the area; 0 for stroke areas).</summary>
        public int PatchCellCount
        {
            get
            {
                EnsurePatches();
                return patchCells.Length;
            }
        }

        private void EnsurePatches()
        {
            if (patchStart != null) return;
            int count = contacts.Count;
            var start = new int[count + 1];
            if (count == 0 || rows == 0 || cols == 0)
            {
                patchCells = Array.Empty<Vector3Int>();
                patchStart = start;
                return;
            }
            int perLayer = rows * cols, tranches = Math.Max(1, count / perLayer);
            var cells = new List<Vector3Int>(Width * Length * (Depth + 2) + 16);
            var owner = new List<int>(cells.Capacity);
            CellBounds(out var min, out var max);
            for (int x = min.x; x <= max.x; x++)
            for (int y = min.y; y <= max.y; y++)
            for (int z = min.z; z <= max.z; z++)
            {
                var cell = new Vector3Int(x, y, z);
                Vector3 d = (Vector3)(cell - Centre);
                float a = Vector3.Dot(d, Right), b = Vector3.Dot(d, Forward), h = Vector3.Dot(d, Up);
                if (!InBox(a, b, h)) continue;
                // Tranche of contact height Above − layer owns h in (top − layer − 1, top − layer].
                int layer = Mathf.Clamp(Mathf.FloorToInt(top - h), 0, tranches - 1);
                int row = Mathf.Clamp(Mathf.FloorToInt((b - minB) * .5f), 0, rows - 1);
                int column = Mathf.Clamp(Mathf.FloorToInt((a - minA) * .5f), 0, cols - 1);
                int index = layer * perLayer + row * cols + (row % 2 == 0 ? column : cols - 1 - column);
                cells.Add(cell);
                owner.Add(index);
                start[index + 1]++;
            }
            for (int i = 0; i < count; i++) start[i + 1] += start[i];
            var fill = new int[count];
            Array.Copy(start, fill, count);
            var ordered = new Vector3Int[cells.Count];
            for (int k = 0; k < cells.Count; k++) ordered[fill[owner[k]]++] = cells[k];
            patchCells = ordered;
            patchStart = start;
        }
    }

    [Serializable]
    public sealed class RobotSnapshot
    {
        public bool placed;
        public Vector3Int centre;
        public int cursor;
        public RobotState state;
        public float timer;
        /// <summary>Hopper indexed by <see cref="MaterialId"/>.</summary>
        public long[] hopper;
        /// <summary>Version 13: confirmed planet-local facing; zero (older saves) means along the work area.</summary>
        public Vector3 facing;
        /// <summary>Version 15: <see cref="RobotClass"/> of the entry; 0 (older saves, the single robot) = drill robot.</summary>
        public int kind;
        /// <summary>
        /// Optional (0 when absent): refusals of cells too hard for the robot since it was placed. Cells met by several
        /// overlapping strokes count each time; the HUD uses it for "finished with rest".
        /// </summary>
        public int refused;
        /// <summary>Optional (0 when absent): hardest class among the refused cells.</summary>
        public int hardest;
        /// <summary>Optional (0 when absent, giant robots only): strokes skipped because every cell was too hard.</summary>
        public int skipped;
        /// <summary>
        /// Optional work-area size (cells). All three 0 when absent: the default size of the type, so older saves load
        /// unchanged. Written for every placed robot.
        /// </summary>
        public int width, length, depth;
        /// <summary>Optional material filter (<see cref="MaterialFilter"/>, precision robots only); 0 when absent = every material.</summary>
        public int filter;
    }

    /// <summary>
    /// The first machine. Uses the same terrain cut as the players through a delegate, so it can only remove
    /// cells that are really solid, and books every cell into its own hopper. Pure logic without Unity objects.
    /// </summary>
    public sealed class DrillRobot
    {
        /// <summary>Cuts at a contact cell along an axis and returns the number of removed cells.</summary>
        public delegate int Cutter(Vector3Int contact, Vector3 axis, HarvestInventory hopper, Predicate<Vector3Int> blocked);

        /// <summary>Highest hardness class the robot cuts (<see cref="Planets.StrataMap.Hardness"/>); harder contacts are skipped.</summary>
        public const int Hardness = 2;

        /// <summary>
        /// Longest stroke time a save of this branch may have used (3.25 s, first wave of the robot rework). A saved timer
        /// below it stays valid after the stroke time was shortened; the robot then strokes at once.
        /// </summary>
        public const float LongestSavedStroke = 3.25f;

        private readonly Predicate<Vector3Int> protectedCell;
        private readonly Predicate<Vector3Int> blocked;
        public RobotWorkArea Area { get; private set; }
        public HarvestInventory Hopper { get; }
        public RobotState State { get; private set; }
        public int Cursor { get; private set; }
        /// <summary>Planet-local direction the body faces; zero = along the work area.</summary>
        public Vector3 Facing { get; private set; }
        public float StrokeSeconds { get; }
        public int Revision { get; private set; }
        public int Strokes { get; private set; }
        /// <summary>Refusals of too hard cells since placement (overlapping strokes count a cell again), saved.</summary>
        public int RefusedCells { get; private set; }
        /// <summary>Hardest class among the refused cells (0 if none), saved.</summary>
        public int HardestRefused { get; private set; }
        /// <summary>First held material no taker within range of the stand accepts (<see cref="NoteTakers"/>); not saved.</summary>
        public MaterialId Untaken { get; private set; }
        /// <summary>The hopper holds material and no taker in range accepts (some of) it.</summary>
        public bool NoTaker => Untaken != MaterialId.None;
        /// <summary>Finished, but cells too hard for the robot were left standing.</summary>
        public bool FinishedWithRest => State == RobotState.Finished && RefusedCells > 0;
        /// <summary>Display status (HUD, light): tells "no taker" apart from "full (backlog)".</summary>
        public RobotStatus Status => RobotHopper.StatusOf(State, NoTaker, RefusedCells > 0);

        /// <summary>
        /// Cells one stroke removes at most, across contacts (precision cutting); 0 keeps the original rule of one
        /// contact with a removal per stroke.
        /// </summary>
        public int StrokeCells { get; set; }
        /// <summary>Cells the current stroke may still remove (read by the cutter; unlimited without <see cref="StrokeCells"/>).</summary>
        public int StrokeRemaining { get; private set; } = int.MaxValue;
        /// <summary>Material filter (<see cref="MaterialFilter"/>, 0 = everything); filtered cells are blocked like protected ones.</summary>
        public int Filter { get; private set; }
        /// <summary>Material of a cell for the filter (scene: the planet's voxel data). Without it the filter blocks nothing.</summary>
        public Func<Vector3Int, MaterialId> Materials { get; set; }
        /// <summary>The robot holds a work-area reservation: placed and its order not finished or recalled.</summary>
        public bool Reserves => Placed && State != RobotState.Finished;
        /// <summary>The order ended before the area was cleared (recall); the robot waits at its stand.</summary>
        public bool Recalled => Placed && State == RobotState.Finished && Cursor < Area.Contacts.Count;
        /// <summary>Area, filter and stand may change: placed and not digging (stopped, finished or recalled).</summary>
        public bool Configurable => Placed && (State == RobotState.Stopped || State == RobotState.Finished);
        private float timer;

        public DrillRobot(int hopperCubicMetres, float strokeSeconds, Predicate<Vector3Int> protectedCell)
        {
            if (!(strokeSeconds > 0)) throw new ArgumentOutOfRangeException(nameof(strokeSeconds));
            Hopper = new HarvestInventory(hopperCubicMetres * HarvestInventory.CubicMetre);
            StrokeSeconds = strokeSeconds;
            this.protectedCell = protectedCell ?? (_ => false);
            blocked = Blocked;
        }

        public bool Placed => Area != null;
        public float Progress => Placed ? (float)Cursor / Area.Contacts.Count : 0;
        public Vector3Int CurrentContact => Area.Contacts[Math.Min(Cursor, Area.Contacts.Count - 1)];

        public void Place(RobotWorkArea area, Vector3 facing = default)
        {
            Area = area ?? throw new ArgumentNullException(nameof(area));
            Facing = facing;
            Cursor = 0;
            timer = 0;
            State = RobotState.Stopped;
            ResetCounters();
            Revision++;
        }

        /// <summary>Places the robot with a material filter (see <see cref="Filter"/>). The hopper keeps its load.</summary>
        public void Place(RobotWorkArea area, Vector3 facing, int filter)
        {
            if (!MaterialFilter.IsValid(filter)) throw new ArgumentOutOfRangeException(nameof(filter));
            Place(area, facing);
            Filter = filter;
        }

        /// <summary>
        /// New work area and filter for a placed robot that is not digging (stopped, finished or recalled). The stand and
        /// the hopper stay; the order starts again from the top (cleared cells are air and skipped). False otherwise.
        /// </summary>
        public bool Configure(RobotWorkArea area, int filter)
        {
            if (!Configurable || area == null || area.Class != Area.Class || !MaterialFilter.IsValid(filter)) return false;
            Area = area;
            Filter = filter;
            Cursor = 0;
            timer = 0;
            State = RobotState.Stopped;
            ResetCounters();
            Revision++;
            return true;
        }

        /// <summary>
        /// Recall: ends the order (state finished, the reservation ends), the robot stays at its stand with its load and
        /// can be moved or configured. False if not placed or already finished.
        /// </summary>
        public bool Recall()
        {
            if (!Placed || State == RobotState.Finished) return false;
            State = RobotState.Finished;
            timer = 0;
            Revision++;
            return true;
        }

        private void ResetCounters()
        {
            RefusedCells = 0;
            HardestRefused = 0;
            Untaken = MaterialId.None;
        }

        /// <summary>Removes the robot. Only allowed with an empty hopper so no material is lost.</summary>
        public bool TryRemove()
        {
            if (!Placed || Hopper.Amount != 0) return false;
            Area = null;
            State = RobotState.Stopped;
            Filter = MaterialFilter.All;
            ResetCounters();
            Revision++;
            return true;
        }

        /// <summary>
        /// Removes the robot with its load: the whole hopper first moves into <paramref name="catcher"/> (the caller's
        /// collecting container), then the robot is removed. Nothing changes when the catcher cannot take everything.
        /// </summary>
        public bool TryRemove(HarvestInventory catcher)
        {
            if (!Placed || !RobotHopper.TryEmptyInto(Hopper, catcher)) return false;
            return TryRemove();
        }

        /// <summary>Counts cells a stroke left standing because they were too hard (scene cutter, HUD).</summary>
        public void NoteRefused(int cells, int hardest)
        {
            if (cells <= 0) return;
            RefusedCells = RefusedCells > int.MaxValue - cells ? int.MaxValue : RefusedCells + cells;
            HardestRefused = Mathf.Clamp(Math.Max(HardestRefused, hardest), 0, RobotHopper.MaxHardness);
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

        /// <summary>
        /// Cells the robot never removes: outside its area, protected (foundations, base) or filtered out. Cutters pass
        /// it to <see cref="CellGate"/> as the protection predicate, so filtered cells stay, are not booked and never
        /// count as too hard.
        /// </summary>
        public bool Blocked(Vector3Int cell) => !Area.Contains(cell) || protectedCell(cell) || Filtered(cell);

        /// <summary>True if the filter excludes the cell's material.</summary>
        public bool Filtered(Vector3Int cell) =>
            Filter != MaterialFilter.All && Materials != null && !MaterialFilter.Allows(Filter, Materials(cell));

        public void Toggle()
        {
            if (!Placed) return;
            State = State == RobotState.Stopped ? (Cursor >= Area.Contacts.Count ? RobotState.Finished : RobotState.Working)
                : State == RobotState.Working || State == RobotState.Full ? RobotState.Stopped : State;
            Revision++;
        }

        public void Advance(float seconds, Cutter cut)
        {
            if (!Placed || !(seconds > 0)) return;
            if (State == RobotState.Full && Hopper.Free >= HarvestInventory.CubicMetre) { State = RobotState.Working; Revision++; }
            if (State != RobotState.Working) return;
            timer += seconds;
            while (timer >= StrokeSeconds && State == RobotState.Working)
            {
                timer -= StrokeSeconds;
                Stroke(cut);
            }
        }

        private void Stroke(Cutter cut)
        {
            if (Hopper.Free < HarvestInventory.CubicMetre) { BecomeFull(); return; }
            if (StrokeCells > 0)
            {
                QuotaStroke(cut);
                return;
            }
            // Skip air and protected contacts in the same tick; one real cut per stroke.
            while (Cursor < Area.Contacts.Count)
            {
                int removed = cut(Area.Contacts[Cursor], Area.Up, Hopper, blocked);
                if (removed > 0) Strokes++;
                // Full mid-cut: keep the cursor so the rest of this contact is cut after unloading.
                if (Hopper.Free < HarvestInventory.CubicMetre && removed > 0) { BecomeFull(); return; }
                Cursor++;
                if (removed > 0) { Revision++; return; }
            }
            State = RobotState.Finished;
            Revision++;
        }

        /// <summary>
        /// Precision stroke: removes up to <see cref="StrokeCells"/> cells across contacts. A contact whose cut used up
        /// the quota keeps the cursor (it may hold more cells); an exhausted contact moves the cursor on. Empty, filtered
        /// and protected contacts are passed in the same tick.
        /// </summary>
        private void QuotaStroke(Cutter cut)
        {
            StrokeRemaining = StrokeCells;
            bool any = false;
            while (Cursor < Area.Contacts.Count)
            {
                int removed = cut(Area.Contacts[Cursor], Area.Up, Hopper, blocked);
                if (removed > 0 && !any) { Strokes++; any = true; }
                StrokeRemaining -= removed;
                if (removed > 0 && StrokeRemaining <= 0) { Revision++; return; }
                // Full mid-cut: keep the cursor so the rest of this contact is cut after unloading.
                if (removed > 0 && Hopper.Free < HarvestInventory.CubicMetre) { BecomeFull(); return; }
                Cursor++;
            }
            State = RobotState.Finished;
            Revision++;
        }

        /// <summary>Waiting time is not banked: after unloading the robot resumes at its normal pace.</summary>
        private void BecomeFull()
        {
            State = RobotState.Full;
            timer = 0;
            Revision++;
        }

        public RobotSnapshot Capture()
        {
            var state = new RobotSnapshot { placed = Placed, centre = Placed ? Area.Centre : default, cursor = Cursor,
                state = State, timer = timer, hopper = new long[HarvestInventory.MaterialSlots],
                facing = Placed ? Facing : Vector3.zero, refused = Placed ? RefusedCells : 0, hardest = Placed ? HardestRefused : 0,
                width = Placed ? Area.Width : 0, length = Placed ? Area.Length : 0, depth = Placed ? Area.Depth : 0,
                filter = Placed ? Filter : 0 };
            for (int m = 0; m < state.hopper.Length; m++) state.hopper[m] = Hopper.AmountOf((MaterialId)m);
            return state;
        }

        /// <summary>
        /// Applies a validated snapshot. <paramref name="area"/> builds the default-size area for a centre; a saved size
        /// (<see cref="RobotSnapshot.width"/> …) replaces it, absent fields keep the default (older saves).
        /// </summary>
        public void Restore(RobotSnapshot state, Func<Vector3Int, RobotWorkArea> area)
        {
            Hopper.Empty();
            if (state == null || !state.placed)
            {
                Area = null;
                State = RobotState.Stopped;
                Cursor = 0;
                timer = 0;
                Filter = MaterialFilter.All;
                ResetCounters();
                Revision++;
                return;
            }
            var restored = area(state.centre);
            if (HasSize(state)) restored = restored.Resized(state.width, state.length, state.depth);
            Area = restored;
            Facing = state.facing;
            Cursor = Mathf.Clamp(state.cursor, 0, Area.Contacts.Count);
            State = state.state;
            timer = state.timer;
            Filter = state.filter;
            RefusedCells = Math.Max(0, state.refused);
            HardestRefused = Mathf.Clamp(state.hardest, 0, RobotHopper.MaxHardness);
            for (int m = 1; m < state.hopper.Length; m++)
                if (state.hopper[m] > 0) Hopper.TryAdd((MaterialId)m, state.hopper[m]);
            // The taker check runs again at the stand; an empty hopper never misses a taker.
            if (Hopper.Amount == 0) Untaken = MaterialId.None;
            Revision++;
        }

        /// <summary>True if the snapshot names a work-area size (all three fields set).</summary>
        public static bool HasSize(RobotSnapshot state) => state != null && (state.width != 0 || state.length != 0 || state.depth != 0);

        public static void Validate(RobotSnapshot state, long hopperCapacity, float strokeSeconds)
        {
            if (state == null) return;
            // Timers of saves under a longer stroke time (0.8 s originally, 3.25 s in the first rework wave) stay valid.
            float longestTimer = Math.Max(strokeSeconds, LongestSavedStroke);
            if (state.hopper == null || state.hopper.Length != HarvestInventory.MaterialSlots || state.hopper[0] != 0 ||
                state.cursor < 0 || (uint)state.state > (uint)RobotState.Finished || !(state.timer >= 0 && state.timer < longestTimer) ||
                state.refused < 0 || state.hardest < 0 || state.hardest > RobotHopper.MaxHardness || state.skipped < 0 ||
                !RobotCatalog.IsKnown(state.kind))
                throw new System.IO.InvalidDataException("Ungültiger Bohrroboter.");
            // Everything RobotWorkArea would throw on must fail here, before any state is applied.
            if (state.placed && (((Vector3)state.centre + Vector3.one * .5f).sqrMagnitude < 1 ||
                    state.centre.sqrMagnitude > 1000 * 1000 || !(state.facing.sqrMagnitude <= 1.01f)))
                throw new System.IO.InvalidDataException("Ungültige Roboterposition.");
            if (HasSize(state))
            {
                var limits = RobotClassLimits.Of((RobotClass)state.kind);
                if (state.width < 2 || state.length < 2 || state.depth < 1 || state.width > limits.MaxWidth ||
                    state.length > limits.MaxLength || state.depth > limits.MaxDepth)
                    throw new System.IO.InvalidDataException("Ungültige Arbeitsfläche.");
            }
            if (!MaterialFilter.IsValid(state.filter) || (state.filter != MaterialFilter.All && state.kind != (int)RobotClass.Drill))
                throw new System.IO.InvalidDataException("Ungültiger Materialfilter.");
            long total = 0;
            foreach (long amount in state.hopper)
            {
                if (amount < 0 || amount > hopperCapacity - total) throw new System.IO.InvalidDataException("Ungültiger Robotertrichter.");
                total += amount;
            }
            if (!state.placed && total != 0) throw new System.IO.InvalidDataException("Roboterladung ohne Roboter.");
        }

        public static long Holding(RobotSnapshot state, MaterialId material) =>
            state?.hopper == null || (int)material >= state.hopper.Length ? 0 : state.hopper[(int)material];
    }
}
