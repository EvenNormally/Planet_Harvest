using System;
using System.Collections.Generic;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Mining
{
    /// <summary>
    /// Volume removed by a large excavation (dynamite, heavy vehicles, giant robots), in planet-local cell units:
    /// a capsule from <see cref="From"/> to <see cref="To"/>; a sphere is a capsule with both ends equal.
    /// </summary>
    public readonly struct ExcavationShape
    {
        public readonly Vector3 From, To;
        public readonly float Radius;

        public ExcavationShape(Vector3 from, Vector3 to, float radius)
        {
            if (!(radius > 0)) throw new ArgumentOutOfRangeException(nameof(radius));
            From = from;
            To = to;
            Radius = radius;
        }

        public static ExcavationShape Sphere(Vector3 centre, float radius) => new ExcavationShape(centre, centre, radius);

        /// <summary>True if the centre of <paramref name="cell"/> lies inside the shape.</summary>
        public bool Contains(Vector3Int cell)
        {
            Vector3 p = (Vector3)cell + Vector3.one * .5f;
            Vector3 axis = To - From;
            float length = axis.sqrMagnitude;
            float t = length < 1e-6f ? 0 : Mathf.Clamp01(Vector3.Dot(p - From, axis) / length);
            return (p - (From + axis * t)).sqrMagnitude <= Radius * Radius;
        }

        public Vector3Int Min => Vector3Int.FloorToInt(Vector3.Min(From, To) - Vector3.one * Radius);
        public Vector3Int Max => Vector3Int.FloorToInt(Vector3.Max(From, To) + Vector3.one * Radius);
    }

    /// <summary>
    /// A large excavation that runs over several frames (pure logic, no Unity objects). Every removed cell is booked
    /// exactly once: into <see cref="Target"/> while it has room, otherwise into <see cref="Overflow"/> (if given) or
    /// the job stops as <see cref="ExcavationState.Full"/>. Cells the predicate protects stay untouched.
    /// </summary>
    public sealed class ExcavationJob
    {
        /// <summary>Work units: visiting a cell costs one, removing one costs <see cref="MineCost"/>.</summary>
        public const int MineCost = 6;

        public ExcavationShape Shape { get; }
        public HarvestInventory Target { get; }
        public HarvestInventory Overflow { get; }
        public ExcavationState State { get; private set; } = ExcavationState.Running;
        public int Mined { get; private set; }
        /// <summary>Called once when the job leaves the running state (finished, full or cancelled).</summary>
        public event Action<ExcavationJob> Ended;

        private readonly Predicate<Vector3Int> protectedCell;
        private readonly Vector3Int min, max;
        private Vector3Int cursor;

        public ExcavationJob(ExcavationShape shape, HarvestInventory target, Predicate<Vector3Int> protectedCell = null,
            HarvestInventory overflow = null)
        {
            Shape = shape;
            Target = target ?? throw new ArgumentNullException(nameof(target));
            Overflow = overflow;
            this.protectedCell = protectedCell;
            min = shape.Min;
            max = shape.Max;
            cursor = min;
        }

        public bool Running => State == ExcavationState.Running;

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
                if (!Shape.Contains(cell) || !terrain.IsSolid(cell) || (protectedCell != null && protectedCell(cell))) continue;
                var into = Target.Free >= HarvestInventory.CubicMetre ? Target : Overflow;
                if (into == null) { End(ExcavationState.Full); break; }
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
