using System;
using System.Collections.Generic;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using UnityEngine;
using Fill = PlanetHarvest.Planets.ChunkFill;

namespace PlanetHarvest.Voxel
{
    /// <summary>
    /// Chunked, lazily sampled view of the immutable planet field plus the mined cells (ENTSCHEIDUNGEN.md #68).
    /// Every chunk is classified once from the field's bounds: pure air and untouched solid rock need no memory and
    /// answer from the field directly; only chunks that cross the surface or a cave, or in which something was mined,
    /// hold sampled densities, materials and a removal bitset. Meshes on either side of a chunk boundary still use
    /// exactly the same eight cell centres for their shared surface-net vertex, because a cell's density is the same
    /// whether it is sampled into a chunk or read from the field.
    /// </summary>
    internal sealed class EarthVoxelGrid
    {
        internal sealed class Chunk
        {
            public readonly float[] Densities;
            public readonly byte[] Materials;
            /// <summary>One bit per cell, set when the cell was mined.</summary>
            public readonly ulong[] Removed;
            /// <summary>Mined cells, and the minable solid cells of the untouched chunk (planet heart excluded).</summary>
            public int RemovedCount, OriginalSolid;
            public int SolidCount => OriginalSolid - RemovedCount;

            public Chunk(int cells)
            {
                Densities = new float[cells];
                Materials = new byte[cells];
                Removed = new ulong[(cells + 63) / 64];
            }
        }

        private const float RemovedDensity = -.75f;
        private readonly EarthPlanetField field;
        private readonly int size, cellsPerChunk, min, span;
        private readonly Fill[] fills;
        private readonly Chunk[] chunks;
        private readonly int extent;
        public int SolidCount { get; }
        public int ChunkSize => size;
        private int sampledChunks;
        /// <summary>Chunks holding sampled data (diagnostics: memory).</summary>
        public int SampledChunks => sampledChunks;
        /// <summary>Chunks crossing the surface or a cave (sampled on demand on baked worlds).</summary>
        public int MixedChunks { get; }
        /// <summary>
        /// Baked worlds sample mixed chunks lazily (ENTSCHEIDUNGEN.md #96): an unsampled chunk answers every query from
        /// the field with exactly the values a sampled chunk would hold, so sampling is only a cache.
        /// </summary>
        public bool Lazy { get; }

        public EarthVoxelGrid(EarthPlanetField field, int chunkSize) : this(field, chunkSize, field.Baked != null, false) { }

        private EarthVoxelGrid(EarthPlanetField field, int chunkSize, bool lazy, bool countOnly)
        {
            if (chunkSize < 4 || chunkSize > 32 || (chunkSize * chunkSize * chunkSize) % 64 != 0)
                throw new ArgumentOutOfRangeException(nameof(chunkSize));
            this.field = field;
            size = chunkSize;
            cellsPerChunk = size * size * size;
            extent = field.Extent;
            min = FloorDiv(-extent, size);
            int max = FloorDiv(extent - 1, size);
            span = max - min + 1;
            fills = new Fill[span * span * span];
            chunks = new Chunk[fills.Length];
            long count = 0;
            var mixed = new List<int>();
            for (int x = 0; x < span; x++)
            for (int y = 0; y < span; y++)
            for (int z = 0; z < span; z++)
            {
                int index = (x * span + y) * span + z;
                Vector3Int origin = new Vector3Int(x + min, y + min, z + min) * size;
                fills[index] = Classify(origin);
                if (fills[index] == Fill.Solid) count += cellsPerChunk;
                else if (fills[index] == Fill.Mixed) mixed.Add(index);
            }
            MixedChunks = mixed.Count;
            Lazy = lazy;
            if (lazy && !countOnly)
            {
                // The bake counted the untouched planet with exactly this code (CountSolid).
                long baked = field.Baked != null ? field.Baked.SolidCells : 0;
                SolidCount = baked > 0 ? (int)baked : CountMixed(mixed, count);
                return;
            }
            if (countOnly) { SolidCount = CountMixed(mixed, count); return; }
            // The field is pure, so the surface chunks are sampled on all cores (QA-006: 10.6 s single-threaded).
            var counts = new int[mixed.Count];
            System.Threading.Tasks.Parallel.For(0, mixed.Count, i =>
            {
                var chunk = Build(OriginOf(mixed[i]));
                chunks[mixed[i]] = chunk;
                counts[i] = chunk.OriginalSolid;
            });
            sampledChunks = mixed.Count;
            foreach (int solid in counts) count += solid;
            SolidCount = (int)count;
        }

        private int CountMixed(List<int> mixed, long count)
        {
            long total = count;
            object gate = new object();
            System.Threading.Tasks.Parallel.For(0, mixed.Count, () => 0L, (i, _, local) => local + Build(OriginOf(mixed[i])).OriginalSolid,
                local => { lock (gate) total += local; });
            return (int)total;
        }

        /// <summary>Solid cells of the untouched planet (the bake stores this; samples every mixed chunk once).</summary>
        public static long CountSolid(EarthPlanetField field, int chunkSize) => new EarthVoxelGrid(field, chunkSize, true, true).SolidCount;

        /// <summary>Samples the given chunks (keys in chunk units) on all cores; already sampled ones are skipped.</summary>
        public void Prefetch(IReadOnlyList<Vector3Int> keys)
        {
            var wanted = new List<int>(keys.Count);
            foreach (var key in keys)
            {
                int index = IndexOf(key);
                if (index >= 0 && fills[index] == Fill.Mixed && chunks[index] == null) wanted.Add(index);
            }
            if (wanted.Count == 0) return;
            System.Threading.Tasks.Parallel.For(0, wanted.Count, i => Sample(wanted[i], OriginOf(wanted[i])));
        }

        /// <summary>Drops the sample cache of an unmined chunk (memory); returns true if it was released.</summary>
        public bool Release(Vector3Int key)
        {
            if (!Lazy) return false;
            int index = IndexOf(key);
            if (index < 0) return false;
            var chunk = chunks[index];
            if (chunk == null || chunk.RemovedCount != 0) return false;
            if (System.Threading.Interlocked.CompareExchange(ref chunks[index], null, chunk) != chunk) return false;
            System.Threading.Interlocked.Decrement(ref sampledChunks);
            return true;
        }

        /// <summary>Streaming pre-test: mixed chunks and chunks with mined cells can hold surface.</summary>
        public bool MayHoldSurface(Vector3Int key)
        {
            int index = IndexOf(key);
            if (index < 0) return false;
            var chunk = chunks[index];
            return fills[index] == Fill.Mixed || (chunk != null && chunk.RemovedCount > 0);
        }

        private readonly List<Vector3Int> releaseScratch = new List<Vector3Int>();

        public void ReleaseWhere(Predicate<Vector3Int> far)
        {
            if (!Lazy) return;
            releaseScratch.Clear();
            for (int index = 0; index < chunks.Length; index++)
            {
                var chunk = chunks[index];
                if (chunk == null || chunk.RemovedCount != 0) continue;
                int ix = index / (span * span), iy = index / span % span, iz = index % span;
                var key = new Vector3Int(ix + min, iy + min, iz + min);
                if (far(key)) releaseScratch.Add(key);
            }
            foreach (var key in releaseScratch) Release(key);
        }

        public bool IsSampled(Vector3Int key)
        {
            int index = IndexOf(key);
            return index >= 0 && chunks[index] != null;
        }

        // ------------------------------------------------------------------ read-only chunk queries (O(1), never sample)

        /// <summary>Lowest chunk key of the grid (chunk units, inclusive).</summary>
        public Vector3Int KeyMin => new Vector3Int(min, min, min);
        /// <summary>Highest chunk key of the grid (chunk units, inclusive).</summary>
        public Vector3Int KeyMax => new Vector3Int(min + span - 1, min + span - 1, min + span - 1);

        /// <summary>Classification of the untouched chunk (air outside the grid); ignores mining.</summary>
        public Fill ChunkFillOf(Vector3Int key) => FillOf(key);

        /// <summary>Mined cells of a chunk (0 outside the grid or when untouched).</summary>
        public int MinedCells(Vector3Int key)
        {
            int index = IndexOf(key);
            if (index < 0) return 0;
            var chunk = chunks[index];
            return chunk != null ? chunk.RemovedCount : 0;
        }

        /// <summary>
        /// Minable solid cells of a chunk now (planet heart excluded) if known without sampling: sampled chunks from
        /// their counters, untouched rock the full chunk, air 0; -1 for an unsampled mixed chunk.
        /// </summary>
        public int KnownSolidCells(Vector3Int key)
        {
            int index = IndexOf(key);
            if (index < 0) return 0;
            var chunk = chunks[index];
            if (chunk != null) return chunk.SolidCount;
            return fills[index] switch
            {
                Fill.Solid => cellsPerChunk,
                Fill.Air => 0,
                _ => -1
            };
        }

        /// <summary>Radius of the indestructible heart: cells whose centre lies closer to the centre are heart.</summary>
        public float HeartRadius => field.PlanetHeartRadius;

        /// <summary>
        /// Copies the current solidity of every cell of a chunk into <paramref name="bits"/> (one bit per cell in the
        /// chunk's local order, x major; at least cells / 64 words). Same answer as <see cref="IsSolid"/> per cell. Never
        /// samples: false for an unsampled mixed chunk (the bits are undefined then). Outside the grid: all air.
        /// </summary>
        public bool TryCopySolid(Vector3Int key, ulong[] bits)
        {
            int words = cellsPerChunk >> 6;
            int index = IndexOf(key);
            if (index < 0) { Array.Clear(bits, 0, words); return true; }
            var chunk = chunks[index];
            if (chunk != null)
            {
                var materials = chunk.Materials;
                var densities = chunk.Densities;
                for (int w = 0, i = 0; w < words; w++)
                {
                    ulong value = 0;
                    for (int b = 0; b < 64; b++, i++)
                        if (materials[i] != 0 && densities[i] > 0) value |= 1UL << b;
                    bits[w] = value;
                }
                return true;
            }
            switch (fills[index])
            {
                case Fill.Solid:
                    for (int w = 0; w < words; w++) bits[w] = ulong.MaxValue;
                    return true;
                case Fill.Air:
                    Array.Clear(bits, 0, words);
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// Copies the solidity of one face layer of a chunk (<see cref="VoxelData.FaceCell"/> order, bit u × size + v) into
        /// <paramref name="bits"/>. Never samples: false for an unsampled mixed chunk. Outside the grid: all air.
        /// </summary>
        public bool TryCopySolidFace(Vector3Int key, int face, ulong[] bits)
        {
            int count = size * size, words = (count + 63) >> 6;
            int index = IndexOf(key);
            Array.Clear(bits, 0, words);
            if (index < 0) return true;
            var chunk = chunks[index];
            if (chunk == null)
            {
                if (fills[index] == Fill.Mixed) return false;
                if (fills[index] == Fill.Solid)
                    for (int i = 0; i < count; i++) bits[i >> 6] |= 1UL << (i & 63);
                return true;
            }
            for (int u = 0; u < size; u++)
            for (int v = 0; v < size; v++)
            {
                int local = VoxelData.FaceCell(face, u, v, size);
                if (chunk.Materials[local] == 0 || !(chunk.Densities[local] > 0)) continue;
                int bit = u * size + v;
                bits[bit >> 6] |= 1UL << (bit & 63);
            }
            return true;
        }

        private static int FloorDiv(int value, int divisor) => value >= 0 ? value / divisor : -((-value + divisor - 1) / divisor);

        /// <summary>Air, solid rock or something in between, decided conservatively from the field bounds.</summary>
        private Fill Classify(Vector3Int origin)
        {
            // Cells outside the old dense grid stay air so the planet keeps its exact extent.
            var fill = field.Classify((Vector3)origin, (Vector3)(origin + Vector3Int.one * size));
            if (fill == Fill.Solid && !InsideGrid(origin, size)) fill = Fill.Mixed;
            return fill;
        }

        private bool InsideGrid(Vector3Int origin, int length) =>
            origin.x >= -extent && origin.y >= -extent && origin.z >= -extent &&
            origin.x + length <= extent && origin.y + length <= extent && origin.z + length <= extent;

        private Vector3Int OriginOf(int index)
        {
            int ix = index / (span * span), iy = index / span % span, iz = index % span;
            return new Vector3Int(ix + min, iy + min, iz + min) * size;
        }

        private Chunk Sample(int index, Vector3Int origin)
        {
            var existing = chunks[index];
            if (existing != null) return existing;
            var chunk = Build(origin);
            // Thread-safe publish: a chunk sampled concurrently by a prefetch wins, the duplicate is dropped.
            existing = System.Threading.Interlocked.CompareExchange(ref chunks[index], chunk, null);
            if (existing != null) return existing;
            System.Threading.Interlocked.Increment(ref sampledChunks);
            return chunk;
        }

        /// <summary>Samples one chunk from the field (thread-safe: reads only the immutable field).</summary>
        private Chunk Build(Vector3Int origin)
        {
            var chunk = new Chunk(cellsPerChunk);
            int i = 0;
            for (int x = 0; x < size; x++)
            for (int y = 0; y < size; y++)
            for (int z = 0; z < size; z++, i++)
            {
                var cell = new Vector3Int(origin.x + x, origin.y + y, origin.z + z);
                if (!Contains(cell)) { chunk.Densities[i] = -1; continue; }
                Vector3 centre = (Vector3)cell + Vector3.one * .5f;
                float density = field.Density(centre, out float depth);
                chunk.Densities[i] = density;
                if (density > 0)
                {
                    var material = field.SolidMaterial(centre, depth);
                    chunk.Materials[i] = (byte)material;
                    // The indestructible heart is solid but not part of the minable planet volume.
                    if (material != MaterialId.PlanetHeart) chunk.OriginalSolid++;
                }
            }
            return chunk;
        }

        private bool Contains(Vector3Int p) => p.x >= -extent && p.x < extent && p.y >= -extent
            && p.y < extent && p.z >= -extent && p.z < extent;

        private int ChunkIndex(Vector3Int p, out int local)
        {
            int cx = FloorDiv(p.x, size), cy = FloorDiv(p.y, size), cz = FloorDiv(p.z, size);
            int ix = cx - min, iy = cy - min, iz = cz - min;
            local = ((p.x - cx * size) * size + (p.y - cy * size)) * size + (p.z - cz * size);
            if ((uint)ix >= (uint)span || (uint)iy >= (uint)span || (uint)iz >= (uint)span) return -1;
            return (ix * span + iy) * span + iz;
        }

        private Chunk Ensure(int index)
        {
            var chunk = chunks[index];
            if (chunk != null) return chunk;
            return Sample(index, OriginOf(index));
        }

        /// <summary>True for a cell whose centre lies in the indestructible planet heart (same test as the field).</summary>
        public bool IsHeart(Vector3Int p) => field.IsHeart((Vector3)p + Vector3.one * .5f);

        /// <summary>Original material of a cell (ignores mining).</summary>
        public MaterialId MaterialAt(Vector3Int p)
        {
            if (!Contains(p)) return MaterialId.None;
            int index = ChunkIndex(p, out int local);
            var chunk = chunks[index];
            if (chunk != null) return (MaterialId)chunk.Materials[local];
            if (fills[index] == Fill.Mixed) return FieldMaterial(p);
            return fills[index] == Fill.Solid ? field.SolidMaterial((Vector3)p + Vector3.one * .5f) : MaterialId.None;
        }

        private float Density(Vector3Int p)
        {
            if (!Contains(p)) return -1;
            int index = ChunkIndex(p, out int local);
            var chunk = chunks[index];
            if (chunk != null) return chunk.Densities[local];
            // Same value a sampled chunk would hold, so surface vertices do not depend on which chunks are sampled.
            return field.Density((Vector3)p + Vector3.one * .5f);
        }

        /// <summary>Current solidity: originally solid and not mined.</summary>
        public bool IsSolid(Vector3Int p)
        {
            if (!Contains(p)) return false;
            int index = ChunkIndex(p, out int local);
            var chunk = chunks[index];
            if (chunk != null) return chunk.Materials[local] != 0 && chunk.Densities[local] > 0;
            if (fills[index] == Fill.Mixed) return FieldMaterial(p) != MaterialId.None;
            return fills[index] == Fill.Solid;
        }

        /// <summary>The value an unmined sampled cell would hold (unsampled mixed chunks of lazy grids).</summary>
        private MaterialId FieldMaterial(Vector3Int p)
        {
            Vector3 centre = (Vector3)p + Vector3.one * .5f;
            float density = field.Density(centre, out float depth);
            return density > 0 ? field.SolidMaterial(centre, depth) : MaterialId.None;
        }

        public bool IsRemoved(Vector3Int p)
        {
            if (!Contains(p)) return false;
            int index = ChunkIndex(p, out int local);
            var chunk = chunks[index];
            return chunk != null && (chunk.Removed[local >> 6] & (1UL << (local & 63))) != 0;
        }

        /// <summary>Marks a cell mined or restores it; the chunk is sampled on first change.</summary>
        public void SetRemoved(Vector3Int cell, bool removed)
        {
            int index = ChunkIndex(cell, out int local);
            if (index < 0) return;
            var chunk = Ensure(index);
            ulong bit = 1UL << (local & 63);
            bool was = (chunk.Removed[local >> 6] & bit) != 0;
            if (was == removed) return;
            if (removed)
            {
                chunk.Removed[local >> 6] |= bit;
                chunk.RemovedCount++;
                chunk.Densities[local] = RemovedDensity;
            }
            else
            {
                chunk.Removed[local >> 6] &= ~bit;
                chunk.RemovedCount--;
                chunk.Densities[local] = field.Density((Vector3)cell + Vector3.one * .5f);
            }
        }

        /// <summary>Chunk keys (in chunk units) and removal bitsets of every chunk with mined cells, in a fixed order.</summary>
        public IEnumerable<(Vector3Int key, ulong[] bits)> RemovedChunks()
        {
            for (int index = 0; index < chunks.Length; index++)
            {
                var chunk = chunks[index];
                if (chunk == null || chunk.RemovedCount == 0) continue;
                int ix = index / (span * span), iy = index / span % span, iz = index % span;
                yield return (new Vector3Int(ix + min, iy + min, iz + min), chunk.Removed);
            }
        }

        /// <summary>
        /// Nearest solid cell to <paramref name="origin"/> within <paramref name="maxDistance"/> (Chebyshev), searching
        /// whole chunks from near to far and skipping air and dug-out chunks (residue scanner on the large planet). The heart
        /// and cells <paramref name="skip"/> names (protected cells, B-13) never count.
        /// </summary>
        public bool NearestSolid(Vector3Int origin, int maxDistance, out Vector3Int nearest, Predicate<Vector3Int> skip = null)
        {
            nearest = default;
            var candidates = new List<(float distance, int index)>();
            for (int index = 0; index < fills.Length; index++)
            {
                var chunk = chunks[index];
                if (chunk != null ? chunk.SolidCount == 0 : fills[index] == Fill.Air) continue;
                int ix = index / (span * span), iy = index / span % span, iz = index % span;
                Vector3Int low = new Vector3Int(ix + min, iy + min, iz + min) * size;
                Vector3Int gap = Vector3Int.Max(Vector3Int.zero, Vector3Int.Max(low - origin, origin - (low + Vector3Int.one * (size - 1))));
                if (Mathf.Max(gap.x, Mathf.Max(gap.y, gap.z)) > maxDistance) continue;
                candidates.Add((gap.sqrMagnitude, index));
            }
            candidates.Sort((a, b) => a.distance.CompareTo(b.distance));
            float best = float.MaxValue;
            foreach (var (distance, index) in candidates)
            {
                if (distance >= best) break;
                int ix = index / (span * span), iy = index / span % span, iz = index % span;
                Vector3Int low = new Vector3Int(ix + min, iy + min, iz + min) * size;
                for (int x = 0; x < size; x++)
                for (int y = 0; y < size; y++)
                for (int z = 0; z < size; z++)
                {
                    var cell = low + new Vector3Int(x, y, z);
                    float d = (cell - origin).sqrMagnitude;
                    if (d >= best || !IsSolid(cell) || IsHeart(cell) || (skip != null && skip(cell))) continue;
                    Vector3Int offset = cell - origin;
                    if (Mathf.Max(Mathf.Abs(offset.x), Mathf.Max(Mathf.Abs(offset.y), Mathf.Abs(offset.z))) > maxDistance) continue;
                    best = d;
                    nearest = cell;
                }
            }
            return best < float.MaxValue;
        }

        /// <summary>Cell of a bit in a chunk's removal bitset.</summary>
        public Vector3Int CellOf(Vector3Int key, int local) =>
            key * size + new Vector3Int(local / (size * size), local / size % size, local % size);

        public bool HasBoundary(Vector3Int key, int chunkSize)
        {
            if (chunkSize == size)
            {
                // Untouched air or rock surrounded by the same kind has no surface inside.
                Fill own = FillOf(key);
                if (own != Fill.Mixed && chunks[IndexOf(key)] == null)
                {
                    bool uniform = true;
                    for (int d = 0; d < 6 && uniform; d++)
                    {
                        var neighbour = key + Faces[d];
                        uniform = FillOf(neighbour) == own && (IndexOf(neighbour) < 0 || chunks[IndexOf(neighbour)] == null);
                    }
                    if (uniform) return false;
                }
            }
            Vector3Int start = key * chunkSize - Vector3Int.one;
            bool first = MaterialAt(start) != MaterialId.None;
            for (int x = 0; x < chunkSize + 2; x++)
            for (int y = 0; y < chunkSize + 2; y++)
            for (int z = 0; z < chunkSize + 2; z++)
                if ((MaterialAt(start + new Vector3Int(x, y, z)) != MaterialId.None) != first)
                    return true;
            return false;
        }

        private static readonly Vector3Int[] Faces =
            { Vector3Int.right, Vector3Int.left, Vector3Int.up, Vector3Int.down, Vector3Int.forward, Vector3Int.back };

        private int IndexOf(Vector3Int key)
        {
            int ix = key.x - min, iy = key.y - min, iz = key.z - min;
            if ((uint)ix >= (uint)span || (uint)iy >= (uint)span || (uint)iz >= (uint)span) return -1;
            return (ix * span + iy) * span + iz;
        }

        private Fill FillOf(Vector3Int key)
        {
            int index = IndexOf(key);
            return index < 0 ? Fill.Air : fills[index];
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
