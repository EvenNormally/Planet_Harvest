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
        /// <summary>Mined cells per chunk key (test sphere only; the earth grid keeps its own counters).</summary>
        private readonly Dictionary<Vector3Int, int> removedPerChunk;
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
            removedPerChunk = new Dictionary<Vector3Int, int>();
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
        public bool TryNearestSolidByChunks(Vector3Int origin, int maxDistance, out Vector3Int nearest,
            System.Predicate<Vector3Int> skip = null)
        {
            nearest = default;
            return earth != null && earth.NearestSolid(origin, maxDistance, out nearest, skip);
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
        /// <summary>
        /// Current solidity (heart cells count as solid). Cost on earth planets: sampled chunks and untouched air/rock
        /// chunks answer from arrays (O(1)); a cell of an unsampled mixed chunk (lazy, baked worlds) is evaluated from
        /// the planet field every time (density and material, no sampling, no cache).
        /// </summary>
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
            else
            {
                removed.Add(cell);
                var key = ChunkKey(cell);
                removedPerChunk.TryGetValue(key, out int mined);
                removedPerChunk[key] = mined + 1;
            }
            removedCount++;
            return true;
        }

        internal void RestoreCell(Vector3Int cell)
        {
            if (!IsRemoved(cell)) return;
            if (earth != null) earth.SetRemoved(cell, false);
            else
            {
                removed.Remove(cell);
                var key = ChunkKey(cell);
                if (removedPerChunk.TryGetValue(key, out int mined))
                {
                    if (mined <= 1) removedPerChunk.Remove(key);
                    else removedPerChunk[key] = mined - 1;
                }
            }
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

        /// <summary>Chunk key (chunk units, <see cref="CellsPerChunk"/> cells per edge) of a cell.</summary>
        public Vector3Int ChunkKey(Vector3Int cell) => ChunkOf(cell, CellsPerChunk);

        // ------------------------------------------------------------------ read-only chunk queries
        // O(1), no allocation and never sampling a chunk (island index, support checks). Earth planets read the chunk
        // grid; the analytic test sphere answers from its bounds and a per-chunk mined counter.

        /// <summary>Returned by <see cref="KnownSolidCells"/> when the count is unknown without sampling.</summary>
        public const int UnknownSolidCells = -1;

        /// <summary>Lowest chunk key holding planet cells (inclusive).</summary>
        public Vector3Int ChunkKeyMin => earth != null ? earth.KeyMin : Vector3Int.one * FloorDiv(-Radius, CellsPerChunk);

        /// <summary>Highest chunk key holding planet cells (inclusive).</summary>
        public Vector3Int ChunkKeyMax => earth != null ? earth.KeyMax : Vector3Int.one * FloorDiv(Radius - 1, CellsPerChunk);

        public bool IsChunkKeyInRange(Vector3Int key)
        {
            Vector3Int low = ChunkKeyMin, high = ChunkKeyMax;
            return key.x >= low.x && key.y >= low.y && key.z >= low.z && key.x <= high.x && key.y <= high.y && key.z <= high.z;
        }

        /// <summary>
        /// Air, solid rock or mixed for the untouched chunk (mining is not reflected; see <see cref="ChunkMinedCells"/>).
        /// Earth: the grid's conservative classification (chunks reaching the heart are mixed). Test sphere: solid when
        /// every cell centre lies inside the sphere, air when none can, otherwise mixed. Air outside the key range.
        /// </summary>
        public ChunkFill ChunkFillOf(Vector3Int key)
        {
            if (earth != null) return earth.ChunkFillOf(key);
            if (!IsChunkKeyInRange(key)) return ChunkFill.Air;
            Vector3Int low = key * CellsPerChunk;
            float limit = Radius * Radius;
            // Same float arithmetic as IsOriginalSolid on the farthest cell centre, so "solid" is exact.
            var far = new Vector3(Farthest(low.x), Farthest(low.y), Farthest(low.z));
            if (far.sqrMagnitude <= limit) return ChunkFill.Solid;
            var near = new Vector3(Nearest(low.x), Nearest(low.y), Nearest(low.z));
            return near.sqrMagnitude > limit ? ChunkFill.Air : ChunkFill.Mixed;
        }

        /// <summary>Mined cells in a chunk (0 when untouched or outside the planet).</summary>
        public int ChunkMinedCells(Vector3Int key)
        {
            if (earth != null) return earth.MinedCells(key);
            return removedPerChunk.TryGetValue(key, out int mined) ? mined : 0;
        }

        /// <summary>True if something was mined in the chunk.</summary>
        public bool ChunkHasMined(Vector3Int key) => ChunkMinedCells(key) > 0;

        /// <summary>
        /// Solid minable cells of a chunk now, when known without sampling: untouched rock the full chunk, air 0,
        /// sampled earth chunks their exact count (planet heart excluded); <see cref="UnknownSolidCells"/> for mixed
        /// chunks that are not sampled (earth) and for mixed chunks of the test sphere.
        /// </summary>
        public int KnownSolidCells(Vector3Int key)
        {
            if (earth != null) return earth.KnownSolidCells(key);
            switch (ChunkFillOf(key))
            {
                case ChunkFill.Air: return 0;
                case ChunkFill.Solid: return CellsPerChunk * CellsPerChunk * CellsPerChunk - ChunkMinedCells(key);
                default: return UnknownSolidCells;
            }
        }

        /// <summary>True if the chunk holds sampled data (earth planets), i.e. its cells answer from arrays.</summary>
        public bool IsChunkSampled(Vector3Int key) => earth != null && earth.IsSampled(key);

        /// <summary>Radius of the indestructible heart (cell centres closer to the centre are heart); 0 on the test sphere.</summary>
        public float HeartRadius => earth != null ? earth.HeartRadius : 0f;

        /// <summary>True if a cell of the chunk can be heart (exact: its nearest cell centre lies inside the heart).</summary>
        public bool ChunkMayHoldHeart(Vector3Int key)
        {
            float radius = HeartRadius;
            if (!(radius > 0)) return false;
            Vector3Int low = key * CellsPerChunk;
            var near = new Vector3(Nearest(low.x), Nearest(low.y), Nearest(low.z));
            return near.sqrMagnitude < radius * radius;
        }

        /// <summary>Words of a chunk bitset (<see cref="TryCopySolidBits"/>): one bit per cell.</summary>
        public int SolidWordsPerChunk => (CellsPerChunk * CellsPerChunk * CellsPerChunk + 63) / 64;

        /// <summary>Words of a face bitset (<see cref="TryCopySolidFace"/>): one bit per face cell.</summary>
        public int FaceWordsPerChunk => (CellsPerChunk * CellsPerChunk + 63) / 64;

        /// <summary>
        /// Local index (chunk order: ((x × size) + y) × size + z) of the face cell (u, v). Faces: 0 +x, 1 −x, 2 +y, 3 −y,
        /// 4 +z, 5 −z; u and v are the two other axes in x, y, z order (x faces: y, z; y faces: x, z; z faces: x, y).
        /// </summary>
        public static int FaceCell(int face, int u, int v, int size)
        {
            int edge = (face & 1) == 0 ? size - 1 : 0;
            switch (face >> 1)
            {
                case 0: return (edge * size + u) * size + v;
                case 1: return (u * size + edge) * size + v;
                default: return (u * size + v) * size + edge;
            }
        }

        /// <summary>
        /// Copies the current solidity of every cell of a chunk into <paramref name="bits"/> (at least
        /// <see cref="SolidWordsPerChunk"/> words, bit = local index in chunk order). Read-only and allocation-free; never
        /// samples a chunk: false (bits undefined) for an unsampled mixed chunk of an earth planet, whose cells would each
        /// cost a field evaluation. Chunks with mined cells are always sampled. Heart cells count as solid like
        /// <see cref="IsSolid"/>.
        /// </summary>
        public bool TryCopySolidBits(Vector3Int key, ulong[] bits)
        {
            if (bits == null || bits.Length < SolidWordsPerChunk) throw new ArgumentException("Bitfeld zu klein.", nameof(bits));
            if (earth != null) return earth.TryCopySolid(key, bits);
            int size = CellsPerChunk;
            int words = SolidWordsPerChunk;
            Array.Clear(bits, 0, words);
            var fill = ChunkFillOf(key);
            if (fill == ChunkFill.Air) return true;
            if (fill == ChunkFill.Solid && ChunkMinedCells(key) == 0)
            {
                int cells = size * size * size;
                for (int i = 0; i < cells; i++) bits[i >> 6] |= 1UL << (i & 63);
                return true;
            }
            Vector3Int low = key * size;
            int index = 0;
            for (int x = 0; x < size; x++)
            for (int y = 0; y < size; y++)
            for (int z = 0; z < size; z++, index++)
                if (IsSolid(new Vector3Int(low.x + x, low.y + y, low.z + z))) bits[index >> 6] |= 1UL << (index & 63);
            return true;
        }

        /// <summary>
        /// Copies the current solidity of one face layer of a chunk (bit u × size + v, see <see cref="FaceCell"/>) into
        /// <paramref name="bits"/> (at least <see cref="FaceWordsPerChunk"/> words). Same rules as
        /// <see cref="TryCopySolidBits"/>: read-only, allocation-free, never samples.
        /// </summary>
        public bool TryCopySolidFace(Vector3Int key, int face, ulong[] bits)
        {
            if (bits == null || bits.Length < FaceWordsPerChunk) throw new ArgumentException("Bitfeld zu klein.", nameof(bits));
            if ((uint)face > 5) throw new ArgumentOutOfRangeException(nameof(face));
            if (earth != null) return earth.TryCopySolidFace(key, face, bits);
            int size = CellsPerChunk;
            Array.Clear(bits, 0, FaceWordsPerChunk);
            if (ChunkFillOf(key) == ChunkFill.Air) return true;
            Vector3Int low = key * size;
            for (int u = 0; u < size; u++)
            for (int v = 0; v < size; v++)
            {
                int local = FaceCell(face, u, v, size);
                var cell = new Vector3Int(low.x + local / (size * size), low.y + local / size % size, low.z + local % size);
                if (!IsSolid(cell)) continue;
                int bit = u * size + v;
                bits[bit >> 6] |= 1UL << (bit & 63);
            }
            return true;
        }

        private float Farthest(int low) => Mathf.Max(Mathf.Abs(low + .5f), Mathf.Abs(low + CellsPerChunk - .5f));

        private float Nearest(int low) => Mathf.Clamp(0f, low + .5f, low + CellsPerChunk - .5f);

        private static int FloorDiv(int value, int divisor) => value >= 0 ? value / divisor : -((-value + divisor - 1) / divisor);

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
