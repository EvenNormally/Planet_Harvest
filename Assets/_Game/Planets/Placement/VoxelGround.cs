using System;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Planets.Placement
{
    /// <summary>Solid test per cell for <see cref="VoxelGround.Traverse{TCells}"/> (struct implementations avoid boxing).</summary>
    public interface ISolidCells
    {
        bool IsSolid(Vector3Int cell);
    }

    /// <summary>
    /// Terrain rays straight through the voxel data, without colliders (plan §8): works for every chunk, meshed or not,
    /// so support checks run far from every player and do not mesh anything. Hits are the faces of the first solid cell
    /// entered from a non-solid one, like mesh colliders (a ray starting inside rock first has to leave it), so heights
    /// are quantised to the 1 m cells: up to about half a cell away from the smooth surface-net mesh. Use it for support
    /// and "is there ground" questions, the collider-based <see cref="PlanetGround"/> for exact poses.
    /// <para>No allocation per call. The scene variant reads <see cref="VoxelData.IsSolid"/>; on lazily sampled worlds a
    /// cell of an unsampled mixed chunk is evaluated from the planet field (no sampling, no cache).</para>
    /// </summary>
    public sealed class VoxelGround : IPlacementGround
    {
        private readonly VoxelPlanet planet;
        private readonly Func<Vector3Int, bool> solid;
        private readonly float cellSize;
        private readonly bool scene;

        /// <summary>Rays in world space against the planet's voxel data (transform and cell size of the planet).</summary>
        public VoxelGround(VoxelPlanet planet)
        {
            if (planet == null) throw new ArgumentNullException(nameof(planet));
            this.planet = planet;
            scene = true;
        }

        /// <summary>
        /// Pure variant: world = cell space scaled by <paramref name="cellSize"/> (cell c covers [c, c + 1) × cellSize).
        /// </summary>
        public VoxelGround(Func<Vector3Int, bool> solid, float cellSize = 1)
        {
            this.solid = solid ?? throw new ArgumentNullException(nameof(solid));
            if (!(cellSize > 0)) throw new ArgumentOutOfRangeException(nameof(cellSize));
            this.cellSize = cellSize;
        }

        public bool Cast(Vector3 origin, Vector3 direction, float distance, out float hitDistance, out Vector3 normal)
        {
            hitDistance = 0;
            normal = Vector3.zero;
            if (!(distance > 0) || !(direction.sqrMagnitude > 1e-12f)) return false;
            Vector3 end = origin + direction.normalized * distance;
            if (scene)
            {
                if (!planet) return false;
                var data = planet.Data;
                if (data == null) return false;
                Transform frame = planet.transform;
                float cell = planet.CellSize;
                var cells = new DataCells(data);
                if (!Traverse(frame.InverseTransformPoint(origin) / cell, frame.InverseTransformPoint(end) / cell, ref cells,
                        out float fraction, out Vector3Int face, out _))
                    return false;
                hitDistance = fraction * distance;
                normal = frame.TransformDirection((Vector3)face);
                return true;
            }
            var lookup = new FuncCells(solid);
            if (!Traverse(origin / cellSize, end / cellSize, ref lookup, out float part, out Vector3Int side, out _)) return false;
            hitDistance = part * distance;
            normal = side;
            return true;
        }

        /// <summary>
        /// Pure cell traversal (Amanatides–Woo) of the segment <paramref name="from"/> → <paramref name="to"/> in cell
        /// units. Returns the first entry into a solid cell from a non-solid one: <paramref name="fraction"/> of the
        /// segment (0..1), the entered face's outward normal and the solid cell.
        /// </summary>
        public static bool Traverse<TCells>(Vector3 from, Vector3 to, ref TCells cells, out float fraction,
            out Vector3Int normal, out Vector3Int cell) where TCells : struct, ISolidCells
        {
            fraction = 0;
            normal = default;
            cell = default;
            if (!SurfaceGrid.Finite(from) || !SurfaceGrid.Finite(to)) return false;
            double dx = (double)to.x - from.x, dy = (double)to.y - from.y, dz = (double)to.z - from.z;
            if (dx == 0 && dy == 0 && dz == 0) return false;
            int x = (int)Math.Floor((double)from.x), y = (int)Math.Floor((double)from.y), z = (int)Math.Floor((double)from.z);
            int sx = Math.Sign(dx), sy = Math.Sign(dy), sz = Math.Sign(dz);
            double tMaxX = Boundary(from.x, x, sx, dx), tMaxY = Boundary(from.y, y, sy, dy), tMaxZ = Boundary(from.z, z, sz, dz);
            double tDeltaX = sx != 0 ? 1 / Math.Abs(dx) : double.PositiveInfinity;
            double tDeltaY = sy != 0 ? 1 / Math.Abs(dy) : double.PositiveInfinity;
            double tDeltaZ = sz != 0 ? 1 / Math.Abs(dz) : double.PositiveInfinity;
            bool previous = cells.IsSolid(new Vector3Int(x, y, z));
            // Every step crosses one cell face; the segment crosses at most |dx| + |dy| + |dz| + 3 of them.
            int guard = (int)Math.Min(1 << 20, Math.Abs(dx) + Math.Abs(dy) + Math.Abs(dz) + 4);
            for (int step = 0; step < guard; step++)
            {
                double t;
                int axis;
                if (tMaxX <= tMaxY && tMaxX <= tMaxZ) { t = tMaxX; axis = 0; x += sx; tMaxX += tDeltaX; }
                else if (tMaxY <= tMaxZ) { t = tMaxY; axis = 1; y += sy; tMaxY += tDeltaY; }
                else { t = tMaxZ; axis = 2; z += sz; tMaxZ += tDeltaZ; }
                if (t > 1) return false;
                var current = new Vector3Int(x, y, z);
                bool solidNow = cells.IsSolid(current);
                if (solidNow && !previous)
                {
                    fraction = (float)Math.Max(0, t);
                    normal = axis == 0 ? new Vector3Int(-sx, 0, 0) : axis == 1 ? new Vector3Int(0, -sy, 0) : new Vector3Int(0, 0, -sz);
                    cell = current;
                    return true;
                }
                previous = solidNow;
            }
            return false;
        }

        /// <summary>Delegate convenience for <see cref="Traverse{TCells}"/> (EditMode tests, tools).</summary>
        public static bool Traverse(Func<Vector3Int, bool> solid, Vector3 from, Vector3 to, out float fraction,
            out Vector3Int normal, out Vector3Int cell)
        {
            if (solid == null) throw new ArgumentNullException(nameof(solid));
            var cells = new FuncCells(solid);
            return Traverse(from, to, ref cells, out fraction, out normal, out cell);
        }

        /// <summary>Segment parameter of the first face crossing on one axis (infinite without motion).</summary>
        private static double Boundary(float start, int cell, int sign, double delta)
        {
            if (sign > 0) return (cell + 1 - (double)start) / delta;
            if (sign < 0) return (cell - (double)start) / delta;
            return double.PositiveInfinity;
        }

        private readonly struct DataCells : ISolidCells
        {
            private readonly VoxelData data;
            public DataCells(VoxelData data) => this.data = data;
            public bool IsSolid(Vector3Int cell) => data.IsSolid(cell);
        }

        private readonly struct FuncCells : ISolidCells
        {
            private readonly Func<Vector3Int, bool> solid;
            public FuncCells(Func<Vector3Int, bool> solid) => this.solid = solid;
            public bool IsSolid(Vector3Int cell) => solid(cell);
        }
    }
}
