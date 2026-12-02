using System;
using System.Collections.Generic;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using UnityEngine;

namespace PlanetHarvest.Voxel
{
    /// <summary>
    /// Mined state of a voxel planet. The original planet is implicit (a field); only mined cells are stored.
    /// Earth planets keep them chunk by chunk as bitsets (<see cref="EarthVoxelGrid"/>); the analytic test sphere keeps
    /// a small set. Both expose the same chunked delta for saves and the network (<see cref="ChunkDeltaCodec"/>).
    /// </summary>
    public sealed class VoxelData
    {
        public const int ChunkSize = 8;
        /// <summary>Largest analytic test sphere (cells); earth planets are bounded by their settings.</summary>
        public const int MaximumTestRadius = 1024;
        // The sphere is implicit. Store only mined cells, never its filled interior.
        private readonly HashSet<Vector3Int> removed;
        private readonly int initialCount;
        private readonly EarthVoxelGrid earth;
        private int removedCount;
        /// <summary>
        /// Minable solid cells of the untouched planet. The indestructible planet heart is not part of it, so mining
        /// everything (RemovedCount == InitialCount) is reachable.
        /// </summary>
        public int InitialCount => initialCount;
        /// <summary>Same as <see cref="InitialCount"/>: the planet volume that can be mined (heart excluded).</summary>
        public int MinableInitialCount => initialCount;
        public int SolidCount => initialCount - removedCount;
        public int RemovedCount => removedCount;
        public int Radius { get; }
        public int CellsPerChunk { get; } = ChunkSize;
        /// <summary>Chunks holding sampled cells (memory diagnostics; 0 for the test sphere).</summary>
        public int SampledChunks => earth?.SampledChunks ?? 0;

        public VoxelData(int radius)
        {
            if (radius < 1 || radius > MaximumTestRadius) throw new ArgumentOutOfRangeException(nameof(radius));
            Radius = radius;
            removed = new HashSet<Vector3Int>();
            long count = 0;
            for (int x = -radius; x < radius; x++)
            for (int y = -radius; y < radius; y++)
            {
                float remaining = radius * (float)radius - (x + 0.5f) * (x + 0.5f) - (y + 0.5f) * (y + 0.5f);
                if (remaining >= 0) count += 2 * Mathf.Max(0, Mathf.FloorToInt(Mathf.Sqrt(remaining) + 0.5f));
            }
            initialCount = (int)count;
        }

        public VoxelData(EarthPlanetField field, int cellsPerChunk = 16)
        {
            if (cellsPerChunk < 1) throw new ArgumentOutOfRangeException(nameof(cellsPerChunk));
            CellsPerChunk = cellsPerChunk;
            earth = new EarthVoxelGrid(field, cellsPerChunk);
            Radius = field.Extent;
            initialCount = earth.SolidCount;
        }

        /// <summary>Every mined cell, chunk by chunk (fixed order).</summary>
        public IEnumerable<Vector3Int> Removed
        {
            get
            {
                if (earth == null)
                {
                    foreach (var cell in removed) yield return cell;
                    yield break;
                }
                foreach (var (key, bits) in earth.RemovedChunks())
                    for (int word = 0; word < bits.Length; word++)
                    {
                        ulong value = bits[word];
                        while (value != 0)
                        {
                            int bit = TrailingZeros(value);
                            value &= value - 1;
                            yield return earth.CellOf(key, word * 64 + bit);
                        }
                    }
            }
        }

        /// <summary>Nearest solid cell by chunk search (earth planets); false for the test sphere.</summary>
        public bool TryNearestSolidByChunks(Vector3Int origin, int maxDistance, out Vector3Int nearest)
        {
            nearest = default;
            return earth != null && earth.NearestSolid(origin, maxDistance, out nearest);
        }

        public bool SupportsChunkSearch => earth != null;

        /// <summary>Baked worlds stream their chunks (lazy sampling, meshes near the focus points only).</summary>
        public bool Streaming => earth != null && earth.Lazy;

        /// <summary>Cheap pre-test for streaming: the chunk crosses the surface or a cave, or holds mined cells.</summary>
        public bool MayHoldSurface(Vector3Int key) => earth != null && earth.MayHoldSurface(key);

        /// <summary>Samples chunks on all cores (thread-safe; earth planets only).</summary>
        public void Prefetch(IReadOnlyList<Vector3Int> keys) => earth?.Prefetch(keys);

        /// <summary>Releases the sample cache of unmined chunks matching the predicate.</summary>
        public void ReleaseWhere(Predicate<Vector3Int> far) => earth?.ReleaseWhere(far);

        public bool IsRemoved(Vector3Int cell) => earth != null ? earth.IsRemoved(cell) : removed.Contains(cell);

        /// <summary>
        /// True for a cell of the untouched planet that can be mined (and so may appear in a mined delta). Cells of the
        /// indestructible heart are solid (<see cref="IsSolid"/>) but never originally minable, so saves and network
        /// deltas naming them are rejected.
        /// </summary>
        public bool IsOriginalSolid(Vector3Int cell) => earth != null
            ? !earth.IsHeart(cell) && earth.MaterialAt(cell) != MaterialId.None
            : ((Vector3)cell + Vector3.one * 0.5f).sqrMagnitude <= Radius * Radius;

        /// <summary>True for a cell of the indestructible planet heart (earth planets; never on the test sphere).</summary>
        public bool IsHeart(Vector3Int cell) => earth != null && earth.IsHeart(cell);
        // The Earth grid mirrors every removal in its chunk data, so both queries skip the set there.
        public bool IsSolid(Vector3Int cell) => earth != null
            ? earth.IsSolid(cell)
            : IsOriginalSolid(cell) && !removed.Contains(cell);
        public MaterialId MaterialAt(Vector3Int cell) => earth != null
            ? (earth.IsSolid(cell) ? earth.MaterialAt(cell) : MaterialId.None)
            : removed.Contains(cell) ? MaterialId.None : OriginalMaterial(cell);

        internal MaterialId OriginalMaterial(Vector3Int cell)
        {
            if (!IsOriginalSolid(cell)) return MaterialId.None;
            if (earth != null) return earth.MaterialAt(cell);
            float stoneRadius = Radius - 1;
            return ((Vector3)cell + Vector3.one * 0.5f).sqrMagnitude <= stoneRadius * stoneRadius
                ? MaterialId.Stone : MaterialId.Regolith;
        }

        internal bool TryRemove(Vector3Int cell, out MaterialId material)
        {
            material = MaterialAt(cell);
            // Hard rule for every removal path (tools, robots, explosives, saves, network): the heart stays.
            if (material == MaterialId.PlanetHeart) { material = MaterialId.None; return false; }
            if (material == MaterialId.None) return false;
            if (earth != null) earth.SetRemoved(cell, true);
            else removed.Add(cell);
            removedCount++;
            return true;
        }

        internal void RestoreCell(Vector3Int cell)
        {
            if (!IsRemoved(cell)) return;
            if (earth != null) earth.SetRemoved(cell, false);
            else removed.Remove(cell);
            removedCount--;
        }

        /// <summary>Compact chunked delta of every mined cell (save v9 and the join snapshot).</summary>
        public byte[] EncodeRemoved() => ChunkDeltaCodec.Encode(CellsPerChunk, Removed);

        /// <summary>Mined cells of an encoded delta (validated: every cell lies inside the planet bounds).</summary>
        public Vector3Int[] DecodeRemoved(byte[] delta) => ChunkDeltaCodec.Decode(delta, CellsPerChunk, Radius + CellsPerChunk);

        public Vector3 RoundSurfaceVertex(Vector3 vertex)
        {
            Vector3Int corner = Vector3Int.RoundToInt(vertex);
            if (earth != null) return earth.SurfaceVertex(corner);
            bool solid = false, air = false;
            for (int x = -1; x <= 0; x++)
            for (int y = -1; y <= 0; y++)
            for (int z = -1; z <= 0; z++)
            {
                if (IsOriginalSolid(corner + new Vector3Int(x, y, z))) solid = true;
                else air = true;
            }
            // Shared, immutable mapping keeps adjacent chunks AND mined hole rims watertight.
            // Only the original outer boundary is rounded; underground excavation stays volumetric.
            return solid && air ? vertex.normalized * Radius : vertex;
        }

        /// <summary>Smooth outward normal at a cell corner; radial on the analytic test sphere.</summary>
        public Vector3 SurfaceNormal(Vector3Int corner) =>
            earth != null ? earth.CornerNormal(corner) : ((Vector3)corner).normalized;

        public bool IsSurfaceChunk(Vector3Int key)
        {
            if (earth != null) return earth.HasBoundary(key, CellsPerChunk);
            Vector3 min = key * ChunkSize;
            Vector3 max = min + Vector3.one * ChunkSize;
            var bounds = new Bounds((min + max) * 0.5f, Vector3.one * (ChunkSize + 2));
            float closest = bounds.SqrDistance(Vector3.zero);
            Vector3 farthest = new Vector3(Mathf.Max(Mathf.Abs(min.x), Mathf.Abs(max.x)),
                Mathf.Max(Mathf.Abs(min.y), Mathf.Abs(max.y)), Mathf.Max(Mathf.Abs(min.z), Mathf.Abs(max.z)));
            return closest <= Radius * Radius && farthest.sqrMagnitude >= (Radius - 1) * (Radius - 1);
        }

        internal Vector3Int ChunkKey(Vector3Int cell) => ChunkOf(cell, CellsPerChunk);

        public static Vector3Int ChunkOf(Vector3Int cell, int chunkSize = ChunkSize) => new Vector3Int(
            Mathf.FloorToInt((float)cell.x / chunkSize),
            Mathf.FloorToInt((float)cell.y / chunkSize),
            Mathf.FloorToInt((float)cell.z / chunkSize));

        private static int TrailingZeros(ulong value)
        {
            int count = 0;
            while ((value & 1) == 0) { value >>= 1; count++; }
            return count;
        }
    }
}
