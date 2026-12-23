using System;
using System.Collections.Generic;
using PlanetHarvest.Planets;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Mining
{
    /// <summary>
    /// Volume removed by a large excavation (dynamite, heavy vehicles, giant robots, alien tools), in planet-local cell
    /// units: a capsule from <see cref="From"/> to <see cref="To"/> whose radius runs from <see cref="Radius"/> to
    /// <see cref="RadiusTo"/> (a cone with round caps); a sphere is a capsule with both ends equal. A square shape
    /// (<see cref="Square"/>, phase splitter profile choice) is a box tunnel instead: half width = radius, flat ends, one
    /// side pair facing <see cref="Across"/>.
    /// </summary>
    public readonly struct ExcavationShape
    {
        public readonly Vector3 From, To;
        public readonly float Radius, RadiusTo;
        /// <summary>Square shapes: unit vector across the axis that one side pair faces (the floor normal); zero for the round capsule.</summary>
        public readonly Vector3 Across;

        public ExcavationShape(Vector3 from, Vector3 to, float radius) : this(from, to, radius, radius) { }

        public ExcavationShape(Vector3 from, Vector3 to, float radius, float radiusTo) : this(from, to, radius, radiusTo, Vector3.zero) { }

        private ExcavationShape(Vector3 from, Vector3 to, float radius, float radiusTo, Vector3 across)
        {
            if (!(radius > 0)) throw new ArgumentOutOfRangeException(nameof(radius));
            if (!(radiusTo > 0)) throw new ArgumentOutOfRangeException(nameof(radiusTo));
            From = from;
            To = to;
            Radius = radius;
            RadiusTo = radiusTo;
            Across = across;
        }

        public static ExcavationShape Sphere(Vector3 centre, float radius) => new ExcavationShape(centre, centre, radius);

        /// <summary>
        /// Box tunnel from <paramref name="from"/> to <paramref name="to"/> with a square cross-section of half width
        /// <paramref name="halfWidth"/> and flat ends; the floor faces <paramref name="up"/> (projected across the axis, so
        /// a sloped tunnel keeps a level floor sideways). A degenerate axis gives the round capsule.
        /// </summary>
        public static ExcavationShape Box(Vector3 from, Vector3 to, float halfWidth, Vector3 up)
        {
            Vector3 axis = to - from;
            if (axis.sqrMagnitude < 1e-6f) return new ExcavationShape(from, to, halfWidth);
            axis.Normalize();
            Vector3 across = Vector3.ProjectOnPlane(up, axis);
            // Looking straight along "up": any direction across the axis will do for the square.
            if (across.sqrMagnitude < 1e-6f) across = Vector3.ProjectOnPlane(Mathf.Abs(axis.x) < .9f ? Vector3.right : Vector3.forward, axis);
            return new ExcavationShape(from, to, halfWidth, halfWidth, across.normalized);
        }

        /// <summary>True for a box tunnel (<see cref="Box"/>).</summary>
        public bool Square => Across.sqrMagnitude > .5f;

        /// <summary>True if the centre of <paramref name="cell"/> lies inside the shape.</summary>
        public bool Contains(Vector3Int cell) => Contains(cell, 1);

        /// <summary>True if the cell centre lies inside the shape with its radius scaled by <paramref name="scale"/>.</summary>
        public bool Contains(Vector3Int cell, float scale)
        {
            Vector3 p = (Vector3)cell + Vector3.one * .5f;
            Vector3 axis = To - From;
            float length = axis.sqrMagnitude;
            float along = length < 1e-6f ? 0 : Vector3.Dot(p - From, axis) / length;
            bool square = Square;
            // The box has flat ends: nothing before the start or beyond the end.
            if (square && (along < 0 || along > 1)) return false;
            float t = Mathf.Clamp01(along);
            float radius = (Radius + (RadiusTo - Radius) * t) * scale;
            Vector3 offset = p - (From + axis * t);
            if (!square) return offset.sqrMagnitude <= radius * radius;
            // Across the axis: the component towards the floor normal and the remaining side component, each within
            // the half width.
            float up = Vector3.Dot(offset, Across);
            if (Mathf.Abs(up) > radius) return false;
            return (offset - Across * up).sqrMagnitude <= radius * radius;
        }

        /// <summary>Volume of the shape in cells (also what is air in it).</summary>
        public float Volume
        {
            get
            {
                float length = (To - From).magnitude, a = Radius, b = RadiusTo;
                if (Square) return length * (2 * a) * (2 * a);
                return Mathf.PI / 3 * length * (a * a + a * b + b * b) + Mathf.PI * 2 / 3 * (a * a * a + b * b * b);
            }
        }

        /// <summary>Farthest reach across the axis (a square reaches into its corners).</summary>
        private float Widest => Mathf.Max(Radius, RadiusTo) * (Square ? 1.4143f : 1);
        public Vector3Int Min => Vector3Int.FloorToInt(Vector3.Min(From, To) - Vector3.one * Widest);
        public Vector3Int Max => Vector3Int.FloorToInt(Vector3.Max(From, To) + Vector3.one * Widest);
    }

    /// <summary>
    /// A multi-frame excavation run by <see cref="ExcavationScheduler"/>: shape jobs (<see cref="ExcavationJob"/>) and
    /// vein jobs (<see cref="VeinJob"/>). Every removed cell is booked exactly once.
    /// </summary>
    public interface IExcavation
    {
        bool Running { get; }
        ExcavationState State { get; }
        int Mined { get; }
        /// <summary>Cells the job may touch (prefetch on a worker thread).</summary>
        Vector3Int Min { get; }
        Vector3Int Max { get; }
        /// <summary>Game time passed (jobs with a fixed pace use it; <see cref="float.PositiveInfinity"/> lifts the pace).</summary>
        void Tick(float seconds);
        int Step(VoxelData terrain, int budget, List<Vector3Int> mined);
        void Cancel();
    }

    /// <summary>
    /// A large excavation that runs over several frames (pure logic, no Unity objects). Every removed cell is booked
    /// exactly once: into <see cref="Target"/> while it has room, otherwise into <see cref="Overflow"/> (if given) or
    /// the job stops as <see cref="ExcavationState.Full"/>. Cells the gate refuses (heart, protected, too hard) stay
    /// untouched; a cell refused for hardness costs only its visit and is counted in <see cref="Refused"/>.
    /// </summary>
    public sealed class ExcavationJob : IExcavation, IBreaksGround
    {
        /// <summary>Work units: visiting a cell costs one, removing one costs <see cref="MineCost"/>.</summary>
        public const int MineCost = 6;

        public ExcavationShape Shape { get; }
        public HarvestInventory Target { get; }
        public HarvestInventory Overflow { get; }
        public ExcavationState State { get; private set; } = ExcavationState.Running;
        public int Mined { get; private set; }
        /// <summary>Solid cells of the shape left standing because their layer is too hard for the gate's clearance.</summary>
        public int Refused { get; private set; }
        /// <summary>Highest hardness class among the refused cells (0 if none was refused).</summary>
        public int HardestRefused { get; private set; }
        /// <summary>
        /// True if every cell the shape can touch is too hard (or heart) for the gate: nothing could be cut, so callers
        /// should not queue the job at all. Decided once from the layer range of the box; false for ungated jobs.
        /// </summary>
        public bool FullyRefused { get; }
        /// <summary>Called once when the job leaves the running state (finished, full or cancelled).</summary>
        public event Action<ExcavationJob> Ended;

        /// <summary>
        /// How the ground comes apart (effect only, no influence on the cells). Without a number of cells the volume of the
        /// shape counts; vehicles that cut mostly air name their own.
        /// </summary>
        public BreakSource Break
        {
            get => breaking;
            set => breaking = value.Cells > 0 ? value : value.For(Mathf.Max(1, Mathf.CeilToInt(Shape.Volume)));
        }
        private BreakSource breaking;

        private readonly CellGate gate;
        /// <summary>False when the layer range of the whole box passes the gate: the per-cell layer lookup is skipped.</summary>
        private readonly bool testStrata;
        private readonly Func<MaterialId, float> materialScale;
        private readonly Vector3Int min, max;
        private Vector3Int cursor;

        /// <param name="materialScale">Optional radius factor per material (at most 1): the resonance fork reaches
        /// further into brittle rock than into soft soil. Null cuts every material alike.</param>
        public ExcavationJob(ExcavationShape shape, HarvestInventory target, Predicate<Vector3Int> protectedCell = null,
            HarvestInventory overflow = null, Func<MaterialId, float> materialScale = null)
            : this(shape, target, CellGate.Unrestricted(protectedCell), overflow, materialScale) { }

        /// <summary>Job whose cells pass <paramref name="gate"/> (layer hardness, heart, protection).</summary>
        /// <param name="materialScale">Optional radius factor per material, see the other constructor.</param>
        public ExcavationJob(ExcavationShape shape, HarvestInventory target, in CellGate gate,
            HarvestInventory overflow = null, Func<MaterialId, float> materialScale = null)
        {
            Shape = shape;
            Target = target ?? throw new ArgumentNullException(nameof(target));
            Overflow = overflow;
            Break = default;
            this.gate = gate;
            this.materialScale = materialScale;
            min = shape.Min;
            max = shape.Max;
            cursor = min;
            gate.Survey(min, max, out bool allPass, out bool allRefused);
            testStrata = gate.Restricts && !allPass;
            FullyRefused = gate.Restricts && allRefused;
        }

        public bool Running => State == ExcavationState.Running;
        public Vector3Int Min => min;
        public Vector3Int Max => max;
        public void Tick(float seconds) { }

        public void Cancel() => End(ExcavationState.Cancelled);

        /// <summary>
        /// Advances by at most <paramref name="budget"/> work units; removed cells are appended to
        /// <paramref name="mined"/> (the caller marks their chunks dirty). Returns the work actually spent.
        /// </summary>
        public int Step(VoxelData terrain, int budget, List<Vector3Int> mined)
        {
            if (!Running) return 0;
            int spent = 0;
            while (spent < budget)
            {
                if (cursor.x > max.x) { End(ExcavationState.Finished); break; }
                var cell = cursor;
                Advance();
                spent++;
                if (!Shape.Contains(cell)) continue;
                var access = gate.Check(terrain, cell, testStrata, out var stratum);
                if (access == Access.Air || access == Access.Sealed || access == Access.Protected) continue;
                if (materialScale != null && !Shape.Contains(cell, materialScale(terrain.MaterialAt(cell)))) continue;
                if (access == Access.TooHard)
                {
                    // Left standing; costs only the visit already counted.
                    Refused++;
                    HardestRefused = Math.Max(HardestRefused, StrataMap.Hardness(stratum));
                    continue;
                }
                // Room per material (ore compartment): a bulk cell without room stays standing while ore still fits.
                var into = Target.FreeFor(terrain.MaterialAt(cell)) >= HarvestInventory.CubicMetre ? Target : Overflow;
                if (into == null)
                {
                    if (Target.FreeForOre < HarvestInventory.CubicMetre) { End(ExcavationState.Full); break; }
                    continue;
                }
                if (!into.TryMine(terrain, cell, HarvestInventory.CubicMetre, out _)) continue;
                mined.Add(cell);
                Mined++;
                spent += MineCost;
            }
            return spent;
        }

        private void Advance()
        {
            if (++cursor.z <= max.z) return;
            cursor.z = min.z;
            if (++cursor.y <= max.y) return;
            cursor.y = min.y;
            cursor.x++;
        }

        private void End(ExcavationState state)
        {
            if (!Running) return;
            State = state;
            Ended?.Invoke(this);
        }
    }

    public enum ExcavationState { Running, Finished, Full, Cancelled }
}
