using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using UnityEngine;

namespace PlanetHarvest.Voxel
{
    // Sample the immutable field once. Meshes on either side of a chunk boundary use
    // exactly the same eight cell centres to locate their shared surface-net vertex.
    internal sealed class EarthVoxelGrid
    {
        private readonly EarthPlanetField field;
        private readonly int extent, side;
        private readonly float[] densities;
        private readonly byte[] materials;
        public int SolidCount { get; }

        public EarthVoxelGrid(EarthPlanetField field)
        {
            this.field = field;
            extent = field.Extent;
            side = 2 * extent;
            densities = new float[side * side * side];
            materials = new byte[densities.Length];
            int count = 0;
            for (int x = -extent; x < extent; x++)
            for (int y = -extent; y < extent; y++)
            for (int z = -extent; z < extent; z++)
            {
                var cell = new Vector3Int(x, y, z);
                Vector3 centre = (Vector3)cell + Vector3.one * 0.5f;
                int i = Index(cell);
                float density = field.Density(centre);
                densities[i] = density;
                if (density <= 0) continue;
                materials[i] = (byte)field.SolidMaterial(centre);
                count++;
            }
            SolidCount = count;
        }

        private int Index(Vector3Int p) => ((p.x + extent) * side + p.y + extent) * side + p.z + extent;
        private bool Contains(Vector3Int p) => p.x >= -extent && p.x < extent && p.y >= -extent
            && p.y < extent && p.z >= -extent && p.z < extent;
        public MaterialId MaterialAt(Vector3Int p) => Contains(p) ? (MaterialId)materials[Index(p)] : MaterialId.None;
        private float Density(Vector3Int p) => Contains(p) ? densities[Index(p)] : -1;

        /// <summary>
        /// Current solidity without a hash lookup: removed cells carry a negative density (see SetRemoved), so a
        /// cell is solid exactly when it was originally solid and its density is still positive.
        /// </summary>
        public bool IsSolid(Vector3Int p)
        {
            if (!Contains(p)) return false;
            int i = Index(p);
            return materials[i] != 0 && densities[i] > 0;
        }

        public void SetRemoved(Vector3Int cell, bool removed)
        {
            densities[Index(cell)] = removed ? -.75f : field.Density((Vector3)cell + Vector3.one * .5f);
        }

        public bool HasBoundary(Vector3Int key, int chunkSize)
        {
            Vector3Int start = key * chunkSize - Vector3Int.one;
            bool first = MaterialAt(start) != MaterialId.None;
            for (int x = 0; x < chunkSize + 2; x++)
            for (int y = 0; y < chunkSize + 2; y++)
            for (int z = 0; z < chunkSize + 2; z++)
                if ((MaterialAt(start + new Vector3Int(x, y, z)) != MaterialId.None) != first)
                    return true;
            return false;
        }

        public Vector3 SurfaceVertex(Vector3Int corner)
        {
            Vector3 sum = Vector3.zero;
            int crossings = 0;
            Vector3Int start = corner - Vector3Int.one;
            for (int i = 0; i < 8; i++)
            {
                var cell = start + new Vector3Int(i & 1, (i >> 1) & 1, i >> 2);
                float value = Density(cell);
                if ((i & 1) == 0) Accumulate(cell, Vector3Int.right, value, ref sum, ref crossings);
                if ((i & 2) == 0) Accumulate(cell, Vector3Int.up, value, ref sum, ref crossings);
                if ((i & 4) == 0) Accumulate(cell, Vector3Int.forward, value, ref sum, ref crossings);
            }
            return crossings == 0 ? (Vector3)corner : sum / crossings;
        }

        /// <summary>
        /// Outward surface normal at a cell corner from the density gradient of the eight surrounding cells.
        /// Falls back to the radial direction where the field is locally flat (e.g. fully enclosed corners).
        /// </summary>
        public Vector3 CornerNormal(Vector3Int corner)
        {
            Vector3 gradient = Vector3.zero;
            Vector3Int start = corner - Vector3Int.one;
            for (int i = 0; i < 8; i++)
            {
                var offset = new Vector3Int(i & 1, (i >> 1) & 1, i >> 2);
                // Clamp so a single deep sample cannot dominate the corner's direction.
                float value = Mathf.Clamp(Density(start + offset), -1, 1);
                gradient += new Vector3(offset.x * 2 - 1, offset.y * 2 - 1, offset.z * 2 - 1) * value;
            }
            // Density is positive inside, so the outward normal points down the gradient.
            Vector3 normal = -gradient;
            float length = normal.magnitude;
            return length > 1e-4f ? normal / length : ((Vector3)corner).normalized;
        }

        private void Accumulate(Vector3Int cell, Vector3Int axis, float from, ref Vector3 sum, ref int crossings)
        {
            float to = Density(cell + axis);
            if ((from > 0) == (to > 0)) return;
            if (from < 0 && MaterialAt(cell) != MaterialId.None) to = Mathf.Min(to, 1);
            if (to < 0 && MaterialAt(cell + axis) != MaterialId.None) from = Mathf.Min(from, 1);
            float t = Mathf.Clamp(from / (from - to), 0.02f, 0.98f);
            sum += (Vector3)cell + Vector3.one * 0.5f + (Vector3)axis * t;
            crossings++;
        }
    }
}
