using System;
using System.Collections.Generic;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using UnityEngine;

namespace PlanetHarvest.Voxel
{
    /// <summary>One floating island as the <see cref="IslandIndex"/> published it (planet-local cell coordinates).</summary>
    public readonly struct IslandInfo
    {
        /// <summary>Stable id &gt; 0 (runtime only, never saved).</summary>
        public readonly int Id;
        /// <summary>Solid cells (approximate when <see cref="Approximate"/>).</summary>
        public readonly int Cells;
        /// <summary>Inclusive cell bounds.</summary>
        public readonly Vector3Int Min, Max;
        /// <summary>Approximate centre of mass (planet-local, cell units).</summary>
        public readonly Vector3 Centroid;
        /// <summary>A solid cell of the island's largest component at publication time.</summary>
        public readonly Vector3Int Start;
        /// <summary>Material of <see cref="Start"/> (hint for display and dispatch).</summary>
        public readonly MaterialId Material;
        /// <summary>True if an untouched chunk of unknown content contributes an estimated cell count.</summary>
        public readonly bool Approximate;

        public IslandInfo(int id, int cells, Vector3Int min, Vector3Int max, Vector3 centroid, Vector3Int start,
            MaterialId material, bool approximate)
        {
            Id = id;
            Cells = cells;
            Min = min;
            Max = max;
            Centroid = centroid;
            Start = start;
            Material = material;
            Approximate = approximate;
        }

        public bool HullContains(Vector3Int cell) =>
            cell.x >= Min.x && cell.y >= Min.y && cell.z >= Min.z && cell.x <= Max.x && cell.y <= Max.y && cell.z <= Max.z;

        /// <summary>Cells of the bounding box.</summary>
        public long HullVolume => (long)(Max.x - Min.x + 1) * (Max.y - Min.y + 1) * (Max.z - Min.z + 1);

        /// <summary>Largest distance of a hull corner from the planet centre (the island's top at most).</summary>
        public float TopRadius
        {
            get
            {
                float best = 0;
                for (int i = 0; i < 8; i++)
                {
                    var corner = new Vector3((i & 1) == 0 ? Min.x : Max.x + 1, (i & 2) == 0 ? Min.y : Max.y + 1,
                        (i & 4) == 0 ? Min.z : Max.z + 1);
                    best = Mathf.Max(best, corner.magnitude);
                }
                return best;
            }
        }
    }

    /// <summary>
    /// Floating islands of a voxel planet (pure logic, host only; Plan §7.1). An island is a set of solid cells connected
    /// over the six faces that is connected to no anchor; anchors are the indestructible planet heart and the cells of an
    /// optional <see cref="IIslandAnchors"/> (elevator pillars). Edge or corner contact never connects.
    /// <para>
    /// Two levels: an untouched chunk is one node, connected in itself and to every non-air neighbour (the safe
    /// direction: in doubt a rest counts as connected and is never mined). A chunk with mined cells is split into its
    /// components; each keeps its cell count, bounds, a start cell, six extreme cells (probes), a material hint and one
    /// contact mask per chunk face it touches (one bit per face cell, so two components of neighbouring chunks are
    /// compared exactly cell by cell). Faces of untouched mixed chunks are read exactly when the grid knows them without
    /// sampling, otherwise they count as fully solid. A union-find over all nodes from the anchors leaves the islands.
    /// </para>
    /// <para>
    /// Work happens in time slices (<see cref="Step"/>): split the dirty chunks, initialise the union-find, unite all
    /// neighbours, collect the islands, assign ids. Buffers are reused; pools grow only to a new peak and never beyond
    /// <see cref="MaxBytes"/>. A chunk that does not fit stays conservative (connected) and the index reports
    /// <see cref="Incomplete"/>; no new island is released then. An island is released (<see cref="Released"/>) after it was
    /// unconnected in <see cref="ConfirmPasses"/> completed passes in a row and nothing was mined in its chunks for
    /// <see cref="QuietSeconds"/>; once released it stays released while its id lives. Ids follow probes: an old island's
    /// id goes to the largest new island holding one of its probes (so a halved island keeps its id on the larger part,
    /// the smaller one becomes a new island).
    /// </para>
    /// </summary>
    public sealed class IslandIndex
    {
        /// <summary>Default memory ceiling (Plan §11).</summary>
        public const long DefaultMaxBytes = 32L * 1024 * 1024;
        /// <summary>Most islands tracked per pass; more set <see cref="Truncated"/>.</summary>
        public const int MaxIslands = 2048;
        /// <summary>Completed passes in a row an island must be unconnected before it is released.</summary>
        public const int ConfirmPasses = 2;
        /// <summary>Seconds without mining in an island's chunks before it is released.</summary>
        public const float QuietSeconds = 3f;
        /// <summary>Components per island whose start and extreme cells become probes.</summary>
        public const int ProbeComponents = 3;
        /// <summary>Probes per component: start cell and the first cell at each of the six bounds.</summary>
        public const int ProbesPerComponent = 7;
        public const int MaxProbesPerIsland = ProbeComponents * ProbesPerComponent;
        /// <summary>
        /// Suggested work units per frame. One unit is roughly one cell visit while splitting a chunk (estimate, not
        /// measured: 5–10 ns), so this aims at the 0.3-ms budget of Plan §11.
        /// </summary>
        public const int RecommendedFrameUnits = 30000;
        /// <summary>Hulls spanning at most this many chunks also count mining in every chunk they touch (quiet rule).</summary>
        private const int HullChunkScan = 27;

        private enum Phase : byte { Idle, Scan, Decompose, Init, Union, Collect, Finish }

        // Chunk states: untouched (one node), split into components, opaque (mined but unreadable: one node, all faces
        // solid) and starved (did not fit the memory ceiling: like opaque, retried when memory is freed).
        private const byte Untouched = 0, Split = 1, Opaque = 2, Starved = 3;
        private const byte FlagInUse = 1, FlagAnchored = 2;
        private const byte ChunkHeart = 1, ChunkAnchorBox = 2;
        /// <summary>Bytes per component record and per union-find node (memory accounting).</summary>
        private const int RecordBytes = 58, NodeBytes = 17;

        private struct Published
        {
            public IslandInfo Info;
            public int Confirmations;
            public bool Released;
            /// <summary>False if no cell of the island is known to be solid (only unsampled mixed chunks): never released.</summary>
            public bool Certain;
            public int ProbeStart, ProbeCount;
            public int ChunkStart, ChunkCount;
        }

        private readonly IIslandGrid grid;
        private IIslandAnchors anchors;
        private readonly long maxBytes;
        private readonly int size, cellCount, chunkWords, faceCount, faceWords, maxComponents;
        private readonly Vector3Int keyMin;
        private readonly int spanX, spanY, spanZ, chunkCount, anchorNode;
        private readonly long fixedBytes;

        // ---- per chunk
        private readonly byte[] chunkFill, chunkState, chunkFlags;
        private readonly int[] chunkHead;
        private readonly bool[] chunkDirty;
        private readonly float[] chunkMinedAt;
        private List<int> dirty = new List<int>(256), pending = new List<int>(256);
        private readonly List<int> starved = new List<int>(16);
        private bool memoryFreed;
        private int starvedCount;

        // ---- component records (pool with free list; node id = chunkCount + 1 + record)
        private int recCapacity, freeRecord = -1, freeRecords;
        private int[] recCells = new int[0], recNext = new int[0], recChunk = new int[0], recMask = new int[0];
        private ushort[] recStart = new ushort[0], recProbe = new ushort[0];
        private byte[] recHull = new byte[0], recMaterial = new byte[0], recFlags = new byte[0];

        // ---- face mask blocks (faceWords words each)
        private int blockCapacity, freeBlock = -1, freeBlocks;
        private ulong[] blockWords = new ulong[0];
        private int[] blockNext = new int[0];

        // ---- union-find and published node → island id
        private int[] parent, rootSlot, nodeIsland, nodeNext;
        private byte[] rank;

        // ---- pass state
        private Phase phase;
        private bool rebuild = true;
        private int cursor, nodeCount, anchorRoot, slotCount, unconfirmed, unreleased;
        private bool truncated;
        private float clock;

        // ---- island slots of the running pass
        private readonly long[] slotCells = new long[MaxIslands];
        private readonly Vector3Int[] slotMin = new Vector3Int[MaxIslands], slotMax = new Vector3Int[MaxIslands];
        private readonly double[] slotSumX = new double[MaxIslands], slotSumY = new double[MaxIslands], slotSumZ = new double[MaxIslands];
        private readonly int[] slotTop = new int[MaxIslands * ProbeComponents];
        private readonly int[] slotSolidChunk = new int[MaxIslands], slotAnyChunk = new int[MaxIslands];
        private readonly int[] slotHead = new int[MaxIslands], slotFrom = new int[MaxIslands], slotId = new int[MaxIslands];
        private readonly bool[] slotApprox = new bool[MaxIslands];

        // ---- published islands
        private List<Published> published = new List<Published>(64), building = new List<Published>(64);
        private Vector3Int[] probeCell = new Vector3Int[256], nextProbeCell = new Vector3Int[256];
        private int[] probeNode = new int[256], nextProbeNode = new int[256], probeNext = new int[256];
        private int probeTotal;
        private readonly Dictionary<int, int> probeByChunk = new Dictionary<int, int>(256);
        private readonly Dictionary<int, int> idToIndex = new Dictionary<int, int>(64);
        private readonly List<IslandInfo> all = new List<IslandInfo>(64), released = new List<IslandInfo>(64);
        private readonly List<int> publishedNodes = new List<int>(256);
        private List<int> publishedChunks = new List<int>(256), nextChunks = new List<int>(256);
        private int nextId = 1;

        // ---- scratch (one chunk)
        private readonly ulong[] solid, faceBits;
        private readonly ushort[] label;
        private readonly int[] stack, faceNode;
        private readonly int[] compCells, compRecord;
        private readonly ushort[] compStart, compProbe;
        private readonly byte[] compHull, compFaces;
        private readonly bool[] compAnchored;
        private readonly int[] visitStamp, ownerStamp, owner;
        private int stamp;

        /// <summary>
        /// Index over <paramref name="grid"/>. <paramref name="anchors"/> adds anchor cells besides the heart (a planet
        /// without heart, e.g. the test sphere, needs one, otherwise everything would be an island). The first
        /// <see cref="Step"/> calls scan the whole grid (same as <see cref="RebuildAll"/>).
        /// </summary>
        public IslandIndex(IIslandGrid grid, IIslandAnchors anchors = null, long maxBytes = DefaultMaxBytes)
        {
            this.grid = grid ?? throw new ArgumentNullException(nameof(grid));
            this.anchors = anchors;
            this.maxBytes = maxBytes;
            size = grid.CellsPerChunk;
            if (size < 2 || size > 32) throw new ArgumentOutOfRangeException(nameof(grid));
            cellCount = size * size * size;
            chunkWords = (cellCount + 63) >> 6;
            faceCount = size * size;
            faceWords = (faceCount + 63) >> 6;
            maxComponents = cellCount / 2 + 1;
            keyMin = grid.ChunkKeyMin;
            Vector3Int keyMax = grid.ChunkKeyMax;
            spanX = keyMax.x - keyMin.x + 1;
            spanY = keyMax.y - keyMin.y + 1;
            spanZ = keyMax.z - keyMin.z + 1;
            if (spanX < 1 || spanY < 1 || spanZ < 1) throw new ArgumentOutOfRangeException(nameof(grid));
            chunkCount = spanX * spanY * spanZ;
            anchorNode = chunkCount;

            chunkFill = new byte[chunkCount];
            chunkState = new byte[chunkCount];
            chunkFlags = new byte[chunkCount];
            chunkHead = new int[chunkCount];
            chunkDirty = new bool[chunkCount];
            chunkMinedAt = new float[chunkCount];
            for (int c = 0; c < chunkCount; c++)
            {
                chunkFill[c] = (byte)grid.ChunkFillOf(KeyOf(c));
                chunkFlags[c] = FlagsOf(c);
                chunkHead[c] = -1;
                chunkMinedAt[c] = float.NegativeInfinity;
            }
            int nodes = chunkCount + 1;
            parent = new int[nodes];
            rank = new byte[nodes];
            rootSlot = new int[nodes];
            nodeIsland = new int[nodes];
            nodeNext = new int[nodes];

            solid = new ulong[chunkWords];
            faceBits = new ulong[faceWords];
            label = new ushort[cellCount];
            stack = new int[cellCount];
            faceNode = new int[faceCount];
            compCells = new int[maxComponents];
            compRecord = new int[maxComponents];
            compStart = new ushort[maxComponents];
            compProbe = new ushort[maxComponents * 6];
            compHull = new byte[maxComponents * 6];
            compFaces = new byte[maxComponents];
            compAnchored = new bool[maxComponents];
            visitStamp = new int[cellCount];
            ownerStamp = new int[cellCount];
            owner = new int[cellCount];

            long perChunk = 1 + 1 + 1 + 4 + 1 + 4;
            long scratch = chunkWords * 8L + faceWords * 8L + cellCount * (2L + 4 + 4 + 4 + 4) + faceCount * 4L +
                maxComponents * (4L + 4 + 2 + 12 + 6 + 1 + 1);
            long slots = MaxIslands * (8L + 12 + 12 + 24 + 4 * ProbeComponents + 4 * 5 + 1);
            long probes = probeCell.Length * (12L + 12 + 4 + 4 + 4);
            fixedBytes = chunkCount * perChunk + (long)nodes * NodeBytes + scratch + slots + probes;
        }

        // ------------------------------------------------------------------ state

        /// <summary>Completed passes since construction.</summary>
        public int Generation { get; private set; }
        /// <summary>True while a pass runs or one is due (dirty chunks, rebuild, islands waiting for confirmation).</summary>
        public bool Busy => phase != Phase.Idle || PassNeeded;
        /// <summary>True while a mined chunk could not be split within <see cref="MaxBytes"/>; no new island is released.</summary>
        public bool Incomplete => starvedCount > 0;
        /// <summary>True if the last pass found more than <see cref="MaxIslands"/> islands (the rest is not tracked).</summary>
        public bool Truncated { get; private set; }
        public long MaxBytes => maxBytes;
        /// <summary>Memory held by the index (tables, pools, scratch; estimate from array sizes).</summary>
        public long MemoryBytes => BytesFor(recCapacity, blockCapacity) + (probeCell.Length - 256) * (12L + 12 + 4 + 4 + 4);
        /// <summary>Component records in use.</summary>
        public int Components => recCapacity - freeRecords;
        /// <summary>Chunks split into components.</summary>
        public int SplitChunks { get; private set; }
        /// <summary>Every island of the last completed pass (ascending slot order). Index with a for loop.</summary>
        public IReadOnlyList<IslandInfo> Islands => all;
        /// <summary>Islands released as targets (subset of <see cref="Islands"/>). Index with a for loop.</summary>
        public IReadOnlyList<IslandInfo> Released => released;

        private bool PassNeeded => rebuild || dirty.Count > 0 || unconfirmed > 0 || (memoryFreed && starved.Count > 0);

        // ------------------------------------------------------------------ input

        /// <summary>Marks a chunk (key in chunk units) for a new split in the next pass.</summary>
        public void MarkDirty(Vector3Int key)
        {
            int c = ChunkIndex(key);
            if (c < 0 || chunkDirty[c]) return;
            chunkDirty[c] = true;
            dirty.Add(c);
        }

        /// <summary>
        /// A cell was mined at game time <paramref name="time"/> (feed it from <c>VoxelPlanet.CellMined</c>): marks its chunk
        /// dirty and stamps the time for the quiet rule, on face neighbours too when the cell lies on a chunk face. The
        /// neighbours need no new split (their own cells did not change; the union reads both stored masks every pass).
        /// </summary>
        public void NoteMined(Vector3Int cell, float time)
        {
            var key = new Vector3Int(FloorDiv(cell.x, size), FloorDiv(cell.y, size), FloorDiv(cell.z, size));
            int c = ChunkIndex(key);
            if (c < 0) return;
            Stamp(c, time);
            MarkDirty(key);
            int lx = cell.x - key.x * size, ly = cell.y - key.y * size, lz = cell.z - key.z * size;
            if (lx == 0) Stamp(ChunkIndex(key + Vector3Int.left), time);
            if (lx == size - 1) Stamp(ChunkIndex(key + Vector3Int.right), time);
            if (ly == 0) Stamp(ChunkIndex(key + Vector3Int.down), time);
            if (ly == size - 1) Stamp(ChunkIndex(key + Vector3Int.up), time);
            if (lz == 0) Stamp(ChunkIndex(key + new Vector3Int(0, 0, -1)), time);
            if (lz == size - 1) Stamp(ChunkIndex(key + new Vector3Int(0, 0, 1)), time);
        }

        private void Stamp(int c, float time)
        {
            if (c >= 0 && !(chunkMinedAt[c] >= time)) chunkMinedAt[c] = time;
        }

        /// <summary>
        /// Starts over after loading or joining: the next passes rescan every chunk (in slices). Published islands are
        /// dropped at once (their ids are not reused), mining times are forgotten.
        /// </summary>
        public void RebuildAll()
        {
            rebuild = true;
            phase = Phase.Idle;
            for (int c = 0; c < chunkCount; c++) chunkMinedAt[c] = float.NegativeInfinity;
            for (int i = 0; i < publishedNodes.Count; i++) nodeIsland[publishedNodes[i]] = 0;
            publishedNodes.Clear();
            published.Clear();
            publishedChunks.Clear();
            probeTotal = 0;
            probeByChunk.Clear();
            RebuildViews();
        }

        /// <summary>Replaces the anchor cells (e.g. the elevator moved) and rebuilds.</summary>
        public void SetAnchors(IIslandAnchors value)
        {
            anchors = value;
            RebuildAll();
        }

        // ------------------------------------------------------------------ work

        /// <summary>
        /// Does at most about <paramref name="budget"/> work units (at least one step of progress) and returns the units
        /// spent. <paramref name="now"/> is the game time for the quiet rule. Passes run back to back while one is due;
        /// releases are checked on every call. Allocation-free once the pools reached their size.
        /// </summary>
        public int Step(int budget, float now)
        {
            clock = now;
            if (budget < 1) budget = 1;
            int spent = 0;
            while (spent < budget)
            {
                if (phase == Phase.Idle)
                {
                    if (!PassNeeded) break;
                    BeginPass();
                }
                spent += Advance(budget - spent);
            }
            // Published data stays as it is until the next pass finishes, so releases are checked during passes too.
            if (unreleased > 0) UpdateReleases(now);
            return spent;
        }

        private void BeginPass()
        {
            truncated = false;
            if (rebuild)
            {
                rebuild = false;
                for (int i = 0; i < dirty.Count; i++) chunkDirty[dirty[i]] = false;
                dirty.Clear();
                pending.Clear();
                starved.Clear();
                memoryFreed = false;
                phase = Phase.Scan;
                cursor = 0;
                return;
            }
            var swap = pending;
            pending = dirty;
            dirty = swap;
            dirty.Clear();
            for (int i = 0; i < pending.Count; i++) chunkDirty[pending[i]] = false;
            if (memoryFreed && starved.Count > 0)
            {
                for (int i = 0; i < starved.Count; i++) pending.Add(starved[i]);
                starved.Clear();
            }
            memoryFreed = false;
            phase = Phase.Decompose;
            cursor = 0;
        }

        private int Advance(int allowance)
        {
            switch (phase)
            {
                case Phase.Scan:
                    return ScanSome(allowance);
                case Phase.Decompose:
                    if (cursor < pending.Count) return Decompose(pending[cursor++]);
                    nodeCount = chunkCount + 1 + recCapacity;
                    phase = Phase.Init;
                    cursor = 0;
                    return 1;
                case Phase.Init:
                    return InitSome(allowance);
                case Phase.Union:
                    if (cursor < chunkCount) return UnionChunk(cursor++);
                    anchorRoot = Find(anchorNode);
                    slotCount = 0;
                    phase = Phase.Collect;
                    cursor = 0;
                    return 1;
                case Phase.Collect:
                    return CollectSome(allowance);
                case Phase.Finish:
                    return Finish();
                default:
                    return 1;
            }
        }

        private int ScanSome(int allowance)
        {
            int done = 0, limit = Math.Max(1, allowance);
            while (done < limit && cursor < chunkCount)
            {
                int c = cursor++;
                done++;
                chunkFlags[c] = FlagsOf(c);
                if (grid.ChunkHasMined(KeyOf(c))) pending.Add(c);
                else if (chunkState[c] != Untouched)
                {
                    FreeChunk(c);
                    SetState(c, Untouched);
                    ResolveProbes(c, false);
                }
            }
            if (cursor >= chunkCount)
            {
                phase = Phase.Decompose;
                cursor = 0;
            }
            return Math.Max(1, done);
        }

        private int InitSome(int allowance)
        {
            // Overflow-safe for huge budgets: at most the nodes that are left.
            int left = nodeCount - cursor;
            int end = cursor + (allowance >= left / 16 + 1 ? left : Math.Min(left, Math.Max(16, allowance * 16)));
            for (int i = cursor; i < end; i++)
            {
                parent[i] = i;
                rank[i] = 0;
                rootSlot[i] = -1;
            }
            int cost = (end - cursor + 15) / 16;
            cursor = end;
            if (cursor >= nodeCount)
            {
                phase = Phase.Union;
                cursor = 0;
            }
            return Math.Max(1, cost);
        }

        // ------------------------------------------------------------------ split one chunk

        private int Decompose(int c)
        {
            var key = KeyOf(c);
            FreeChunk(c);
            if (!grid.ChunkHasMined(key))
            {
                SetState(c, Untouched);
                ResolveProbes(c, false);
                return 4;
            }
            if (!grid.TryCopySolidBits(key, solid))
            {
                // Mined chunks are sampled on earth planets; if a grid cannot tell, the chunk stays one connected node.
                SetState(c, Opaque);
                ResolveProbes(c, false);
                return 4;
            }
            Vector3Int origin = key * size;
            Array.Clear(label, 0, cellCount);
            bool heart = (chunkFlags[c] & ChunkHeart) != 0;
            bool anchorBox = anchors != null && (chunkFlags[c] & ChunkAnchorBox) != 0;
            int s2 = size * size, comps = 0, visited = 0;
            for (int i = 0; i < cellCount; i++)
            {
                if (label[i] != 0 || !Bit(solid, i)) continue;
                int k = comps++;
                var tag = (ushort)comps;
                int h = k * 6;
                compHull[h] = compHull[h + 3] = (byte)(i / s2);
                compHull[h + 1] = compHull[h + 4] = (byte)(i / size % size);
                compHull[h + 2] = compHull[h + 5] = (byte)(i % size);
                for (int j = 0; j < 6; j++) compProbe[h + j] = (ushort)i;
                compStart[k] = (ushort)i;
                compCells[k] = 0;
                compAnchored[k] = false;
                compFaces[k] = 0;
                label[i] = tag;
                int top = 0;
                stack[top++] = i;
                while (top > 0)
                {
                    int p = stack[--top];
                    int x = p / s2, y = p / size % size, z = p % size;
                    compCells[k]++;
                    if (x < compHull[h]) { compHull[h] = (byte)x; compProbe[h] = (ushort)p; }
                    if (y < compHull[h + 1]) { compHull[h + 1] = (byte)y; compProbe[h + 1] = (ushort)p; }
                    if (z < compHull[h + 2]) { compHull[h + 2] = (byte)z; compProbe[h + 2] = (ushort)p; }
                    if (x > compHull[h + 3]) { compHull[h + 3] = (byte)x; compProbe[h + 3] = (ushort)p; }
                    if (y > compHull[h + 4]) { compHull[h + 4] = (byte)y; compProbe[h + 4] = (ushort)p; }
                    if (z > compHull[h + 5]) { compHull[h + 5] = (byte)z; compProbe[h + 5] = (ushort)p; }
                    if ((heart || anchorBox) && !compAnchored[k])
                    {
                        var cell = new Vector3Int(origin.x + x, origin.y + y, origin.z + z);
                        if ((heart && grid.IsHeart(cell)) || (anchorBox && anchors.IsAnchor(cell))) compAnchored[k] = true;
                    }
                    if (x + 1 < size) Flood(p + s2, tag, ref top);
                    if (x > 0) Flood(p - s2, tag, ref top);
                    if (y + 1 < size) Flood(p + size, tag, ref top);
                    if (y > 0) Flood(p - size, tag, ref top);
                    if (z + 1 < size) Flood(p + 1, tag, ref top);
                    if (z > 0) Flood(p - 1, tag, ref top);
                }
                visited += compCells[k];
            }
            int cost = 4 + cellCount / 16 + visited * 2 + 6 * faceCount / 8;
            int blocks = 0;
            for (int f = 0; f < 6; f++)
            {
                var bit = (byte)(1 << f);
                for (int u = 0; u < size; u++)
                for (int v = 0; v < size; v++)
                {
                    int t = label[VoxelData.FaceCell(f, u, v, size)];
                    if (t == 0 || (compFaces[t - 1] & bit) != 0) continue;
                    compFaces[t - 1] |= bit;
                    blocks++;
                }
            }
            if (comps > 0 && !Reserve(comps, blocks))
            {
                SetState(c, Starved);
                starved.Add(c);
                ResolveProbes(c, false);
                return cost;
            }
            int previous = -1;
            for (int k = 0; k < comps; k++)
            {
                int r = TakeRecord();
                compRecord[k] = r;
                recCells[r] = compCells[k];
                recChunk[r] = c;
                recStart[r] = compStart[k];
                for (int j = 0; j < 6; j++)
                {
                    recHull[r * 6 + j] = compHull[k * 6 + j];
                    recProbe[r * 6 + j] = compProbe[k * 6 + j];
                    recMask[r * 6 + j] = (compFaces[k] & (1 << j)) != 0 ? TakeBlock() : -1;
                }
                recMaterial[r] = (byte)grid.MaterialAt(origin + LocalOffset(compStart[k]));
                byte flags = FlagInUse;
                if (compAnchored[k]) flags |= FlagAnchored;
                recFlags[r] = flags;
                recNext[r] = -1;
                nodeIsland[Node(r)] = 0;
                if (previous < 0) chunkHead[c] = r;
                else recNext[previous] = r;
                previous = r;
            }
            for (int f = 0; f < 6; f++)
            for (int u = 0; u < size; u++)
            for (int v = 0; v < size; v++)
            {
                int t = label[VoxelData.FaceCell(f, u, v, size)];
                if (t == 0) continue;
                int block = recMask[compRecord[t - 1] * 6 + f];
                int b = u * size + v;
                blockWords[block * faceWords + (b >> 6)] |= 1UL << (b & 63);
            }
            SetState(c, Split);
            ResolveProbes(c, true);
            return cost;
        }

        private void Flood(int q, ushort tag, ref int top)
        {
            if (label[q] != 0 || !Bit(solid, q)) return;
            label[q] = tag;
            stack[top++] = q;
        }

        private void SetState(int c, byte state)
        {
            byte old = chunkState[c];
            if (old == Starved) starvedCount--;
            if (old == Split) SplitChunks--;
            chunkState[c] = state;
            if (state == Starved) starvedCount++;
            if (state == Split) SplitChunks++;
        }

        /// <summary>Re-points the probes inside chunk <paramref name="c"/> after it changed (label scratch valid if split).</summary>
        private void ResolveProbes(int c, bool split)
        {
            if (!probeByChunk.TryGetValue(c, out int p)) return;
            var key = KeyOf(c);
            for (; p >= 0; p = probeNext[p])
            {
                if (!split)
                {
                    probeNode[p] = c;
                    continue;
                }
                int t = label[LocalIndex(probeCell[p], key)];
                probeNode[p] = t == 0 ? -1 : Node(compRecord[t - 1]);
            }
        }

        private void FreeChunk(int c)
        {
            int r = chunkHead[c];
            while (r >= 0)
            {
                int next = recNext[r];
                for (int j = 0; j < 6; j++)
                {
                    int b = recMask[r * 6 + j];
                    if (b < 0) continue;
                    blockNext[b] = freeBlock;
                    freeBlock = b;
                    freeBlocks++;
                    recMask[r * 6 + j] = -1;
                }
                recFlags[r] = 0;
                nodeIsland[Node(r)] = 0;
                recNext[r] = freeRecord;
                freeRecord = r;
                freeRecords++;
                memoryFreed = true;
                r = next;
            }
            chunkHead[c] = -1;
            nodeIsland[c] = 0;
        }

        // ------------------------------------------------------------------ pools

        private long BytesFor(int records, int blocks) =>
            fixedBytes + (long)records * (RecordBytes + NodeBytes) + (long)blocks * (faceWords * 8 + 4);

        private bool Reserve(int records, int blocks)
        {
            if (freeRecords < records && !GrowRecords(records - freeRecords)) return false;
            if (freeBlocks < blocks && !GrowBlocks(blocks - freeBlocks)) return false;
            return true;
        }

        private bool GrowRecords(int needed)
        {
            int minimum = recCapacity + needed;
            int target = Math.Max(Math.Max(64, recCapacity * 2), minimum);
            while (target > minimum && BytesFor(target, blockCapacity) > maxBytes) target = minimum + (target - minimum) / 2;
            if (BytesFor(target, blockCapacity) > maxBytes) return false;
            int old = recCapacity;
            Array.Resize(ref recCells, target);
            Array.Resize(ref recNext, target);
            Array.Resize(ref recChunk, target);
            Array.Resize(ref recStart, target);
            Array.Resize(ref recMaterial, target);
            Array.Resize(ref recFlags, target);
            Array.Resize(ref recProbe, target * 6);
            Array.Resize(ref recHull, target * 6);
            Array.Resize(ref recMask, target * 6);
            int nodes = chunkCount + 1 + target;
            Array.Resize(ref parent, nodes);
            Array.Resize(ref rank, nodes);
            Array.Resize(ref rootSlot, nodes);
            Array.Resize(ref nodeIsland, nodes);
            Array.Resize(ref nodeNext, nodes);
            for (int r = target - 1; r >= old; r--)
            {
                recFlags[r] = 0;
                for (int j = 0; j < 6; j++) recMask[r * 6 + j] = -1;
                recNext[r] = freeRecord;
                freeRecord = r;
            }
            freeRecords += target - old;
            recCapacity = target;
            return true;
        }

        private bool GrowBlocks(int needed)
        {
            int minimum = blockCapacity + needed;
            int target = Math.Max(Math.Max(64, blockCapacity * 2), minimum);
            while (target > minimum && BytesFor(recCapacity, target) > maxBytes) target = minimum + (target - minimum) / 2;
            if (BytesFor(recCapacity, target) > maxBytes) return false;
            int old = blockCapacity;
            Array.Resize(ref blockWords, target * faceWords);
            Array.Resize(ref blockNext, target);
            for (int b = target - 1; b >= old; b--)
            {
                blockNext[b] = freeBlock;
                freeBlock = b;
            }
            freeBlocks += target - old;
            blockCapacity = target;
            return true;
        }

        private int TakeRecord()
        {
            int r = freeRecord;
            freeRecord = recNext[r];
            freeRecords--;
            return r;
        }

        private int TakeBlock()
        {
            int b = freeBlock;
            freeBlock = blockNext[b];
            freeBlocks--;
            Array.Clear(blockWords, b * faceWords, faceWords);
            return b;
        }

        // ------------------------------------------------------------------ union

        private int Node(int record) => chunkCount + 1 + record;

        private int Find(int x)
        {
            while (parent[x] != x)
            {
                parent[x] = parent[parent[x]];
                x = parent[x];
            }
            return x;
        }

        private void Union(int a, int b)
        {
            a = Find(a);
            b = Find(b);
            if (a == b) return;
            if (rank[a] < rank[b]) parent[a] = b;
            else if (rank[a] > rank[b]) parent[b] = a;
            else
            {
                parent[b] = a;
                rank[a]++;
            }
        }

        /// <summary>Untouched non-air, opaque or starved: one node with every face solid (or read exactly).</summary>
        private bool IsWhole(int c)
        {
            byte state = chunkState[c];
            if (state == Split) return false;
            if (state == Opaque || state == Starved) return true;
            return chunkFill[c] != (byte)ChunkFill.Air;
        }

        private int UnionChunk(int c)
        {
            int cost = 4;
            bool split = chunkState[c] == Split;
            bool whole = !split && IsWhole(c);
            if (!split && !whole) return cost;
            if (whole)
            {
                if (chunkFlags[c] != 0) Union(c, anchorNode);
            }
            else
                for (int r = chunkHead[c]; r >= 0; r = recNext[r])
                    if ((recFlags[r] & FlagAnchored) != 0) Union(Node(r), anchorNode);
            int ix = c / (spanY * spanZ), iy = c / spanZ % spanY, iz = c % spanZ;
            for (int axis = 0; axis < 3; axis++)
            {
                int nx = ix + (axis == 0 ? 1 : 0), ny = iy + (axis == 1 ? 1 : 0), nz = iz + (axis == 2 ? 1 : 0);
                if (nx >= spanX || ny >= spanY || nz >= spanZ) continue;
                int d = (nx * spanY + ny) * spanZ + nz;
                bool dSplit = chunkState[d] == Split;
                bool dWhole = !dSplit && IsWhole(d);
                if (!dSplit && !dWhole) continue;
                int face = axis * 2, back = face + 1;
                if (whole && dWhole) Union(c, d);
                else if (whole) cost += Attach(c, face, d, back);
                else if (dWhole) cost += Attach(d, back, c, face);
                else cost += Pair(c, face, d, back);
            }
            return cost;
        }

        /// <summary>Unites the components of split chunk <paramref name="s"/> touching the face of whole chunk <paramref name="w"/>.</summary>
        private int Attach(int w, int wFace, int s, int sFace)
        {
            int cost = 1;
            bool exact = chunkState[w] == Untouched && chunkFill[w] == (byte)ChunkFill.Mixed &&
                grid.TryCopySolidFace(KeyOf(w), wFace, faceBits);
            if (exact) cost += faceCount / 8;
            for (int r = chunkHead[s]; r >= 0; r = recNext[r])
            {
                int block = recMask[r * 6 + sFace];
                if (block < 0) continue;
                cost++;
                if (!exact || Overlaps(block)) Union(Node(r), w);
            }
            return cost;
        }

        private bool Overlaps(int block)
        {
            int start = block * faceWords;
            for (int i = 0; i < faceWords; i++)
                if ((blockWords[start + i] & faceBits[i]) != 0) return true;
            return false;
        }

        /// <summary>Unites the components of two split chunks that share at least one pair of solid face cells.</summary>
        private int Pair(int a, int aFace, int b, int bFace)
        {
            int cost = 1 + faceCount / 8;
            for (int i = 0; i < faceCount; i++) faceNode[i] = -1;
            for (int r = chunkHead[b]; r >= 0; r = recNext[r])
            {
                int block = recMask[r * 6 + bFace];
                if (block < 0) continue;
                int node = Node(r);
                int start = block * faceWords;
                for (int w = 0; w < faceWords; w++)
                {
                    ulong value = blockWords[start + w];
                    while (value != 0)
                    {
                        faceNode[(w << 6) + TrailingZeros(value)] = node;
                        value &= value - 1;
                        cost++;
                    }
                }
            }
            for (int r = chunkHead[a]; r >= 0; r = recNext[r])
            {
                int block = recMask[r * 6 + aFace];
                if (block < 0) continue;
                int node = Node(r), last = -1;
                int start = block * faceWords;
                for (int w = 0; w < faceWords; w++)
                {
                    ulong value = blockWords[start + w];
                    while (value != 0)
                    {
                        int other = faceNode[(w << 6) + TrailingZeros(value)];
                        value &= value - 1;
                        cost++;
                        if (other < 0 || other == last) continue;
                        Union(node, other);
                        last = other;
                    }
                }
            }
            return cost;
        }

        // ------------------------------------------------------------------ collect and publish

        private int CollectSome(int allowance)
        {
            int end = cursor + Math.Min(nodeCount - cursor, Math.Max(1, allowance));
            for (int n = cursor; n < end; n++) CollectNode(n);
            int cost = end - cursor;
            cursor = end;
            if (cursor >= nodeCount) phase = Phase.Finish;
            return Math.Max(1, cost);
        }

        private void CollectNode(int n)
        {
            int record = -1;
            if (n < chunkCount)
            {
                if (chunkState[n] == Split || !IsWhole(n)) return;
            }
            else if (n == anchorNode) return;
            else
            {
                record = n - chunkCount - 1;
                if ((recFlags[record] & FlagInUse) == 0) return;
            }
            int root = Find(n);
            if (root == anchorRoot) return;
            int slot = rootSlot[root];
            if (slot < 0)
            {
                if (slotCount >= MaxIslands)
                {
                    truncated = true;
                    return;
                }
                slot = slotCount++;
                rootSlot[root] = slot;
                OpenSlot(slot);
            }
            nodeNext[n] = slotHead[slot];
            slotHead[slot] = n;
            if (record < 0) AddChunk(slot, n);
            else AddRecord(slot, record);
        }

        private void OpenSlot(int s)
        {
            slotCells[s] = 0;
            slotMin[s] = new Vector3Int(int.MaxValue, int.MaxValue, int.MaxValue);
            slotMax[s] = new Vector3Int(int.MinValue, int.MinValue, int.MinValue);
            slotSumX[s] = slotSumY[s] = slotSumZ[s] = 0;
            for (int t = 0; t < ProbeComponents; t++) slotTop[s * ProbeComponents + t] = -1;
            slotSolidChunk[s] = -1;
            slotAnyChunk[s] = -1;
            slotHead[s] = -1;
            slotApprox[s] = false;
        }

        private void AddChunk(int s, int c)
        {
            var key = KeyOf(c);
            int known = grid.KnownSolidCells(key);
            if (known < 0)
            {
                known = cellCount / 2;
                slotApprox[s] = true;
            }
            Vector3Int low = key * size;
            Grow(s, low, low + Vector3Int.one * (size - 1), known);
            if (slotAnyChunk[s] < 0) slotAnyChunk[s] = c;
            if (slotSolidChunk[s] < 0 && chunkState[c] == Untouched && chunkFill[c] == (byte)ChunkFill.Solid) slotSolidChunk[s] = c;
        }

        private void AddRecord(int s, int r)
        {
            Vector3Int low = KeyOf(recChunk[r]) * size;
            int h = r * 6;
            var min = new Vector3Int(low.x + recHull[h], low.y + recHull[h + 1], low.z + recHull[h + 2]);
            var max = new Vector3Int(low.x + recHull[h + 3], low.y + recHull[h + 4], low.z + recHull[h + 5]);
            int cells = recCells[r];
            Grow(s, min, max, cells);
            int t = s * ProbeComponents;
            for (int i = 0; i < ProbeComponents; i++)
            {
                int other = slotTop[t + i];
                if (other >= 0 && recCells[other] >= cells) continue;
                for (int j = ProbeComponents - 1; j > i; j--) slotTop[t + j] = slotTop[t + j - 1];
                slotTop[t + i] = r;
                break;
            }
        }

        private void Grow(int s, Vector3Int min, Vector3Int max, int cells)
        {
            slotMin[s] = Vector3Int.Min(slotMin[s], min);
            slotMax[s] = Vector3Int.Max(slotMax[s], max);
            slotCells[s] += cells;
            slotSumX[s] += (min.x + max.x + 1) * .5 * cells;
            slotSumY[s] += (min.y + max.y + 1) * .5 * cells;
            slotSumZ[s] += (min.z + max.z + 1) * .5 * cells;
        }

        private int Finish()
        {
            int cost = 1 + slotCount;
            // Ids: an old island hands its id to the largest new island holding one of its probes; the older id wins a tie.
            for (int s = 0; s < slotCount; s++) slotFrom[s] = -1;
            for (int o = 0; o < published.Count; o++)
            {
                var old = published[o];
                int best = -1;
                for (int p = old.ProbeStart; p < old.ProbeStart + old.ProbeCount; p++)
                {
                    int node = probeNode[p];
                    cost++;
                    if (node < 0 || node >= nodeCount) continue;
                    int root = Find(node);
                    if (root == anchorRoot) continue;
                    int s = rootSlot[root];
                    if (s < 0) continue;
                    if (best < 0 || slotCells[s] > slotCells[best]) best = s;
                }
                if (best < 0) continue;
                if (slotFrom[best] < 0 || old.Info.Id < published[slotFrom[best]].Info.Id) slotFrom[best] = o;
            }

            for (int i = 0; i < publishedNodes.Count; i++) nodeIsland[publishedNodes[i]] = 0;
            publishedNodes.Clear();
            building.Clear();
            nextChunks.Clear();
            EnsureProbeCapacity(slotCount * MaxProbesPerIsland);
            int total = 0;
            for (int s = 0; s < slotCount; s++)
            {
                int id, confirmations;
                bool wasReleased;
                if (slotFrom[s] >= 0)
                {
                    var old = published[slotFrom[s]];
                    id = old.Info.Id;
                    confirmations = Math.Min(old.Confirmations + 1, 1000);
                    wasReleased = old.Released;
                }
                else
                {
                    id = nextId++;
                    confirmations = 1;
                    wasReleased = false;
                }
                slotId[s] = id;

                int first = slotTop[s * ProbeComponents];
                Vector3Int start;
                MaterialId material;
                bool certain = true;
                int probeStart = total;
                if (first >= 0)
                {
                    start = RecordCell(first, recStart[first]);
                    material = (MaterialId)recMaterial[first];
                    for (int t = 0; t < ProbeComponents; t++)
                    {
                        int r = slotTop[s * ProbeComponents + t];
                        if (r < 0) break;
                        AddProbe(ref total, RecordCell(r, recStart[r]), Node(r));
                        for (int k = 0; k < 6; k++)
                        {
                            ushort local = recProbe[r * 6 + k];
                            bool duplicate = local == recStart[r];
                            for (int j = 0; j < k && !duplicate; j++) duplicate = recProbe[r * 6 + j] == local;
                            if (!duplicate) AddProbe(ref total, RecordCell(r, local), Node(r));
                        }
                    }
                }
                else
                {
                    int chunk = slotSolidChunk[s] >= 0 ? slotSolidChunk[s] : slotAnyChunk[s];
                    certain = slotSolidChunk[s] >= 0;
                    start = KeyOf(chunk) * size + Vector3Int.one * (size / 2);
                    material = certain ? grid.MaterialAt(start) : MaterialId.None;
                    AddProbe(ref total, start, chunk);
                }

                int chunkStart = nextChunks.Count, lastChunk = -1;
                for (int n = slotHead[s]; n >= 0; n = nodeNext[n])
                {
                    nodeIsland[n] = id;
                    publishedNodes.Add(n);
                    int chunkOfNode = n < chunkCount ? n : recChunk[n - chunkCount - 1];
                    if (chunkOfNode != lastChunk) nextChunks.Add(chunkOfNode);
                    lastChunk = chunkOfNode;
                    cost++;
                }

                long cells = slotCells[s];
                Vector3 centroid = cells > 0
                    ? new Vector3((float)(slotSumX[s] / cells), (float)(slotSumY[s] / cells), (float)(slotSumZ[s] / cells))
                    : ((Vector3)slotMin[s] + (Vector3)slotMax[s]) * .5f;
                var info = new IslandInfo(id, cells > int.MaxValue ? int.MaxValue : (int)cells, slotMin[s], slotMax[s],
                    centroid, start, material, slotApprox[s]);
                building.Add(new Published
                {
                    Info = info, Confirmations = confirmations, Released = wasReleased, Certain = certain,
                    ProbeStart = probeStart, ProbeCount = total - probeStart,
                    ChunkStart = chunkStart, ChunkCount = nextChunks.Count - chunkStart
                });
            }

            var cellsSwap = probeCell;
            probeCell = nextProbeCell;
            nextProbeCell = cellsSwap;
            var nodesSwap = probeNode;
            probeNode = nextProbeNode;
            nextProbeNode = nodesSwap;
            probeTotal = total;
            probeByChunk.Clear();
            for (int p = 0; p < probeTotal; p++)
            {
                int c = CellChunk(probeCell[p]);
                probeNext[p] = -1;
                if (c < 0) continue;
                if (probeByChunk.TryGetValue(c, out int head)) probeNext[p] = head;
                probeByChunk[c] = p;
            }
            var listSwap = published;
            published = building;
            building = listSwap;
            var chunkSwap = publishedChunks;
            publishedChunks = nextChunks;
            nextChunks = chunkSwap;

            Truncated = truncated;
            Generation++;
            phase = Phase.Idle;
            RebuildViews();
            return cost;
        }

        private void AddProbe(ref int total, Vector3Int cell, int node)
        {
            nextProbeCell[total] = cell;
            nextProbeNode[total] = node;
            total++;
        }

        private void EnsureProbeCapacity(int needed)
        {
            if (needed <= nextProbeCell.Length) return;
            int target = Math.Max(needed, nextProbeCell.Length * 2);
            // Only the next buffers grow now; the published ones keep their probes until the swap.
            Array.Resize(ref nextProbeCell, target);
            Array.Resize(ref nextProbeNode, target);
            if (probeCell.Length < target)
            {
                Array.Resize(ref probeCell, target);
                Array.Resize(ref probeNode, target);
            }
            if (probeNext.Length < target) Array.Resize(ref probeNext, target);
        }

        private void RebuildViews()
        {
            idToIndex.Clear();
            all.Clear();
            released.Clear();
            unconfirmed = 0;
            unreleased = 0;
            for (int i = 0; i < published.Count; i++)
            {
                var record = published[i];
                idToIndex[record.Info.Id] = i;
                all.Add(record.Info);
                if (record.Released) released.Add(record.Info);
                else if (record.Certain)
                {
                    unreleased++;
                    if (record.Confirmations < ConfirmPasses) unconfirmed++;
                }
            }
        }

        private void UpdateReleases(float now)
        {
            if (Incomplete) return;
            bool changed = false;
            for (int i = 0; i < published.Count; i++)
            {
                var record = published[i];
                if (record.Released || !record.Certain || record.Confirmations < ConfirmPasses) continue;
                if (now - LastMined(record) < QuietSeconds) continue;
                record.Released = true;
                published[i] = record;
                changed = true;
            }
            if (changed) RebuildViews();
        }

        /// <summary>Latest mining time in the island's chunks (and, for small hulls, in every chunk the hull touches).</summary>
        private float LastMined(in Published record)
        {
            float last = float.NegativeInfinity;
            for (int i = record.ChunkStart; i < record.ChunkStart + record.ChunkCount; i++)
                last = Mathf.Max(last, chunkMinedAt[publishedChunks[i]]);
            var low = new Vector3Int(FloorDiv(record.Info.Min.x, size), FloorDiv(record.Info.Min.y, size), FloorDiv(record.Info.Min.z, size));
            var high = new Vector3Int(FloorDiv(record.Info.Max.x, size), FloorDiv(record.Info.Max.y, size), FloorDiv(record.Info.Max.z, size));
            long span = (long)(high.x - low.x + 1) * (high.y - low.y + 1) * (high.z - low.z + 1);
            if (span > HullChunkScan) return last;
            for (int x = low.x; x <= high.x; x++)
            for (int y = low.y; y <= high.y; y++)
            for (int z = low.z; z <= high.z; z++)
            {
                int c = ChunkIndex(new Vector3Int(x, y, z));
                if (c >= 0) last = Mathf.Max(last, chunkMinedAt[c]);
            }
            return last;
        }

        // ------------------------------------------------------------------ queries

        public bool TryGet(int id, out IslandInfo info)
        {
            if (idToIndex.TryGetValue(id, out int index))
            {
                info = published[index].Info;
                return true;
            }
            info = default;
            return false;
        }

        public bool IsReleased(int id) => idToIndex.TryGetValue(id, out int index) && published[index].Released;

        /// <summary>Passes in a row the island was found unconnected (0 if unknown).</summary>
        public int Confirmations(int id) => idToIndex.TryGetValue(id, out int index) ? published[index].Confirmations : 0;

        /// <summary>
        /// Appends the probe cells of an island (start and extreme cells of its largest components, as published; some
        /// may be mined since) and returns how many were added.
        /// </summary>
        public int Probes(int id, List<Vector3Int> into)
        {
            if (into == null || !idToIndex.TryGetValue(id, out int index)) return 0;
            var record = published[index];
            for (int p = record.ProbeStart; p < record.ProbeStart + record.ProbeCount; p++) into.Add(probeCell[p]);
            return record.ProbeCount;
        }

        /// <summary>
        /// Id of the published island holding a solid <paramref name="cell"/>. Chunks split again since the last pass
        /// answer false until the next pass completes. Cost: up to one chunk flood for split chunks (not per frame).
        /// </summary>
        public bool IslandAt(Vector3Int cell, out int id)
        {
            id = 0;
            int c = CellChunk(cell);
            if (c < 0) return false;
            if (chunkState[c] != Split)
            {
                id = nodeIsland[c];
                return id != 0;
            }
            int r = LocateRecord(c, cell);
            if (r < 0) return false;
            id = nodeIsland[Node(r)];
            return id != 0;
        }

        /// <summary><see cref="IslandAt"/>, else the published island with the smallest hull containing the cell.</summary>
        public bool TryFindNear(Vector3Int cell, out int id)
        {
            if (IslandAt(cell, out id)) return true;
            long best = long.MaxValue;
            for (int i = 0; i < published.Count; i++)
            {
                var info = published[i].Info;
                if (!info.HullContains(cell)) continue;
                long volume = info.HullVolume;
                if (volume >= best) continue;
                best = volume;
                id = info.Id;
            }
            return id != 0;
        }

        private int LocateRecord(int c, Vector3Int cell)
        {
            var key = KeyOf(c);
            if (!grid.TryCopySolidBits(key, solid)) return -1;
            int local = LocalIndex(cell, key);
            if (!Bit(solid, local)) return -1;
            if (++stamp == int.MaxValue)
            {
                Array.Clear(visitStamp, 0, visitStamp.Length);
                Array.Clear(ownerStamp, 0, ownerStamp.Length);
                stamp = 1;
            }
            for (int r = chunkHead[c]; r >= 0; r = recNext[r])
            {
                Own(recStart[r], r);
                for (int k = 0; k < 6; k++) Own(recProbe[r * 6 + k], r);
            }
            int s2 = size * size, top = 0;
            visitStamp[local] = stamp;
            stack[top++] = local;
            while (top > 0)
            {
                int p = stack[--top];
                if (ownerStamp[p] == stamp) return owner[p];
                int x = p / s2, y = p / size % size, z = p % size;
                if (x + 1 < size) Visit(p + s2, ref top);
                if (x > 0) Visit(p - s2, ref top);
                if (y + 1 < size) Visit(p + size, ref top);
                if (y > 0) Visit(p - size, ref top);
                if (z + 1 < size) Visit(p + 1, ref top);
                if (z > 0) Visit(p - 1, ref top);
            }
            return -1;
        }

        private void Own(int local, int record)
        {
            ownerStamp[local] = stamp;
            owner[local] = record;
        }

        private void Visit(int q, ref int top)
        {
            if (visitStamp[q] == stamp || !Bit(solid, q)) return;
            visitStamp[q] = stamp;
            stack[top++] = q;
        }

        // ------------------------------------------------------------------ helpers

        private byte FlagsOf(int c)
        {
            var key = KeyOf(c);
            byte flags = 0;
            if (grid.ChunkMayHoldHeart(key)) flags |= ChunkHeart;
            Vector3Int low = key * size;
            if (anchors != null && anchors.MayAnchor(low, low + Vector3Int.one * (size - 1))) flags |= ChunkAnchorBox;
            return flags;
        }

        private Vector3Int KeyOf(int c)
        {
            int ix = c / (spanY * spanZ), iy = c / spanZ % spanY, iz = c % spanZ;
            return new Vector3Int(keyMin.x + ix, keyMin.y + iy, keyMin.z + iz);
        }

        private int ChunkIndex(Vector3Int key)
        {
            int ix = key.x - keyMin.x, iy = key.y - keyMin.y, iz = key.z - keyMin.z;
            if ((uint)ix >= (uint)spanX || (uint)iy >= (uint)spanY || (uint)iz >= (uint)spanZ) return -1;
            return (ix * spanY + iy) * spanZ + iz;
        }

        private int CellChunk(Vector3Int cell) =>
            ChunkIndex(new Vector3Int(FloorDiv(cell.x, size), FloorDiv(cell.y, size), FloorDiv(cell.z, size)));

        private int LocalIndex(Vector3Int cell, Vector3Int key) =>
            ((cell.x - key.x * size) * size + (cell.y - key.y * size)) * size + (cell.z - key.z * size);

        private Vector3Int LocalOffset(int local) => new Vector3Int(local / (size * size), local / size % size, local % size);

        private Vector3Int RecordCell(int record, int local) => KeyOf(recChunk[record]) * size + LocalOffset(local);

        private static bool Bit(ulong[] bits, int index) => (bits[index >> 6] & (1UL << (index & 63))) != 0;

        private static int FloorDiv(int value, int divisor) => value >= 0 ? value / divisor : -((-value + divisor - 1) / divisor);

        private static int TrailingZeros(ulong value)
        {
            int n = 0;
            if ((value & 0xFFFFFFFFUL) == 0) { n += 32; value >>= 32; }
            if ((value & 0xFFFFUL) == 0) { n += 16; value >>= 16; }
            if ((value & 0xFFUL) == 0) { n += 8; value >>= 8; }
            if ((value & 0xFUL) == 0) { n += 4; value >>= 4; }
            if ((value & 0x3UL) == 0) { n += 2; value >>= 2; }
            if ((value & 0x1UL) == 0) n += 1;
            return n;
        }
    }
}
