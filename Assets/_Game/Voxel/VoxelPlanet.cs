using System.Collections.Generic;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using UnityEngine;
using Unity.Jobs;
using UnityEngine.Rendering;

namespace PlanetHarvest.Voxel
{
    public sealed class VoxelPlanet : MonoBehaviour
    {
        [SerializeField] private HarvestSettings settings;
        [SerializeField] private Material material;
        [SerializeField] private Material stoneMaterial;
        [SerializeField] private EarthPlanetSettings earthSettings;
        /// <summary>
        /// Planet the next scene loads instead of its serialized one (test world, <see cref="Core.TestGround"/>); null = the
        /// scene's own. Only read in <see cref="Awake"/>, never saved.
        /// </summary>
        internal static EarthPlanetSettings SettingsOverride { get; set; }

        // Without a domain reload on entering play mode the override would outlive the session.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOverride() => SettingsOverride = null;
        [SerializeField] private Material ironMaterial;
        private string worldKey;
        /// <summary>
        /// World identity for saves and the network. Baked worlds use their base version (hash of the shipped data);
        /// procedural ones the generator version and settings as before.
        /// </summary>
        public string WorldKey => worldKey ??= (Earth != null && Earth.Baked != null
            ? earthSettings.PlanetId + "/base/" + Earth.Baked.BaseVersion
            : earthSettings.PlanetId + "/" + EarthPlanetField.GeneratorVersion + "/" + JsonUtility.ToJson(earthSettings))
            // The ore layout is computed, not baked: its version is part of the key (#257).
            + Planets.OreDistribution.KeySuffix;
        private readonly HashSet<Vector3Int> dirty = new HashSet<Vector3Int>();
        private readonly List<Vector3Int> rebuildBatch = new List<Vector3Int>();
        public event System.Action<Vector3Int> CellRestored;
        public EarthPlanetField Earth { get; private set; }
        private Material[] terrainMaterials;
        public event System.Action<Vector3Int> CellMined;
        /// <summary>A chunk mesh was rebuilt (visual layers such as grass follow it).</summary>
        public event System.Action<Vector3Int, Mesh> ChunkMeshed;
        /// <summary>A chunk mesh was removed (streaming).</summary>
        public event System.Action<Vector3Int> ChunkUnloaded;
        [SerializeField] private GameObject editorPreview;
        public int CellSize => earthSettings != null ? 1 : settings.CellSize;
        private readonly Dictionary<Vector3Int, MeshFilter> chunks = new Dictionary<Vector3Int, MeshFilter>();
        private readonly Dictionary<Collider, List<Vector3Int>> triangleCells = new Dictionary<Collider, List<Vector3Int>>();
        public VoxelData Data { get; private set; }
        /// <summary>
        /// Geological layers (hardness) of this planet, created with <see cref="Data"/>: from the untouched field on earth
        /// planets, radial on the test sphere. Read-only; mining never changes it.
        /// </summary>
        public StrataMap Strata { get; private set; }
        /// <summary>Diagnostics: chunk meshes rebuilt since start, and chunks still waiting for a rebuild.</summary>
        public int MeshRebuilds { get; private set; }
        public int PendingRebuilds => dirty.Count;
        public double RebuildMilliseconds => rebuildTicks * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
        private long rebuildTicks;
        private static readonly Vector3Int[] Directions =
        {
            Vector3Int.right, Vector3Int.left, Vector3Int.up,
            Vector3Int.down, Vector3Int.forward, Vector3Int.back
        };

        private void Awake()
        {
            if (editorPreview != null) editorPreview.SetActive(false);
            if (SettingsOverride && earthSettings != null) earthSettings = SettingsOverride;
            Earth = earthSettings != null ? earthSettings.CreateField() : null;
            terrainMaterials = Earth != null ? new[] { material, stoneMaterial, ironMaterial,
                // Ore colours match the HUD chips: copper turquoise, iron orange, quartz/crystal magenta.
                // Each ore also has its own habit (last number), so a wall reads by pattern as well as by colour.
                OreFinish("Kupfererz", new Color(.36f,.40f,.52f), new Color(.20f,.86f,.88f), 1),
                OreFinish("Quarz", new Color(.42f,.34f,.56f), new Color(.97f,.42f,.86f), 2),
                OreFinish("Gold", new Color(.42f,.34f,.30f), new Color(1f,.80f,.22f), 3),
                OreFinish("Titan", new Color(.38f,.40f,.48f), new Color(.80f,.86f,.95f), 4),
                OreFinish("Alien-Legierung", new Color(.20f,.30f,.34f), new Color(.45f,1f,.80f), 5),
                OreFinish("Kernmaterial", new Color(.55f,.18f,.10f), new Color(1f,.45f,.12f), 6),
                // Planet heart: a pattern alpha below 1 makes the terrain shader glow (EarthTerrain.shader).
                OreFinish("Planetenherz", new Color(.95f,.36f,.10f), new Color(1f,.92f,.55f,.2f), 7) }
                : new[] { material, stoneMaterial != null ? stoneMaterial : material };
            // Ore faces end in the rock of their neighbours (OreRim): they need the stone's colour to draw it. A global
            // colour is passed as it is, a material's is converted: hence linear.
            if (Earth != null && stoneMaterial != null) Shader.SetGlobalColor(StoneGroundId, stoneMaterial.GetColor("_Ground").linear);
            Data = Earth != null ? new VoxelData(Earth, earthSettings.ChunkCells) : new VoxelData(settings.MoonRadius / CellSize);
            Strata = Earth != null ? new StrataMap(Earth) : new StrataMap(Data.Radius, CellSize);
            if (Data.Streaming)
            {
                // Baked world: only the near range around the landing site is meshed now; the rest streams in
                // around the camera and the players, the far view is the low-detail shell.
                Streaming = true;
                EnsureLoadedLocal(Earth.SpawnDirection * Earth.SurfaceRadius(Earth.SpawnDirection), StartRadius);
                // Not a child of the planet: everything under the planet is a terrain chunk with a collider.
                FarShell = new GameObject("Fernansicht").AddComponent<PlanetFarShell>();
                FarShell.transform.SetParent(transform.parent, false);
                FarShell.transform.SetPositionAndRotation(transform.position, transform.rotation);
                FarShell.Build(this, material);
                return;
            }
            int min = Mathf.FloorToInt(-Data.Radius / (float)Data.CellsPerChunk);
            int max = Mathf.FloorToInt((Data.Radius - 1) / (float)Data.CellsPerChunk);
            // Finding the surface chunks only reads the field and sampled chunks: done on all cores, meshed in order.
            int span = max - min + 1;
            var surface = new bool[span * span * span];
            var data = Data;
            System.Threading.Tasks.Parallel.For(0, surface.Length, i =>
                surface[i] = data.IsSurfaceChunk(new Vector3Int(i / (span * span) + min, i / span % span + min, i % span + min)));
            for (int i = 0; i < surface.Length; i++)
                if (surface[i]) Rebuild(new Vector3Int(i / (span * span) + min, i / span % span + min, i % span + min));
        }

        /// <summary>
        /// <paramref name="habit"/> is the pattern the ore grows in (EarthTerrain.shader, OreHabit): 0 iron beds (the
        /// material asset itself), 1 veins, 2 shards, 3 nuggets, 4 plates, 5 lattice, 6 cracks, 7 the heart's blotches.
        /// </summary>
        private static readonly int StoneGroundId = Shader.PropertyToID("_PHStoneGround");

        private Material OreFinish(string label, Color host, Color seam, int habit)
        {
            var finish = new Material(ironMaterial) { name = label };
            finish.SetColor("_Ground", host);
            finish.SetColor("_Mark", seam);
            finish.SetFloat("_Ore", habit);
            return finish;
        }

        public bool TryMine(HarvestSession session, Vector3Int cell) => TryMine(session, cell, out _);

        public bool TryMine(HarvestSession session, Vector3Int cell, out MaterialId mined)
        {
            return TryMine(session.Buffer, session.MiningVolume, cell, out mined);
        }

        public bool TryMine(HarvestInventory inventory, Vector3Int cell, out MaterialId mined) =>
            TryMine(inventory, (long)CellSize * CellSize * CellSize * HarvestInventory.CubicMetre, cell, out mined);

        private bool TryMine(HarvestInventory inventory, long volume, Vector3Int cell, out MaterialId mined)
        {
            if (!inventory.TryMine(Data, cell, volume, out mined)) return false;
            Changed(cell, true);
            // Single edits rebuild at once; inside a batch (a whole drill hole) the chunks are collected and rebuilt
            // under the per-frame time budget instead of once per cell (QA 002: up to 177 ms spikes).
            if (batchDepth == 0) Flush(int.MaxValue);
            return true;
        }

        private int batchDepth;

        /// <summary>Collects all cells mined until the scope ends; their chunks rebuild under the frame budget.</summary>
        public BatchScope Batch()
        {
            batchDepth++;
            return new BatchScope(this);
        }

        public readonly struct BatchScope : System.IDisposable
        {
            private readonly VoxelPlanet planet;
            internal BatchScope(VoxelPlanet owner) => planet = owner;
            public void Dispose() { if (planet) planet.batchDepth = Mathf.Max(0, planet.batchDepth - 1); }
        }

        /// <summary>Milliseconds of chunk meshing allowed per frame (at least one chunk is always rebuilt).</summary>
        public const double FrameMeshingBudgetMs = 6;

        /// <summary>
        /// Marks the chunks round a cell for a rebuild. With <paramref name="cut"/> (<see cref="BeginCut"/>) they keep their
        /// old picture until the whole cut is meshed; without one each chunk shows its new mesh as soon as it is rebuilt.
        /// </summary>
        internal void Changed(Vector3Int cell, bool removed, Cut cut = null)
        {
            Vector3Int min = Data.ChunkKey(cell - Vector3Int.one);
            Vector3Int max = Data.ChunkKey(cell + Vector3Int.one);
            if (cut != null) cut = cut.Root;
            // Neighbouring cells of a big cut nearly always touch the same chunks as the cell before.
            if (!marked || min != markedMin || max != markedMax || cut != markedCut) Mark(min, max, cut);
            if (removed)
            {
                if (breaking) Break(cell);
                CellMined?.Invoke(cell);
            }
            else CellRestored?.Invoke(cell);
        }

        // ------------------------------------------------------------------ look of mined ground (effect only)

        /// <summary>
        /// Mined cells until their chunk shows the hole (<see cref="GroundBreakRenderer"/>). Only cells removed inside
        /// <see cref="Breaking"/> get there: loading and joining stay without effect, on the host and in solo also the platform
        /// anchor and developer digs. A guest cannot tell those apart: every cell of a running update breaks there, without a
        /// note of the host it crumbles (<see cref="ApplyCells"/>).
        /// </summary>
        public GroundBreakQueue Breaks { get; } = new GroundBreakQueue();
        private bool breaking;
        private BreakSource breakSource;
        private float breakTime;

        /// <summary>Until the scope ends, removed cells come apart in the way of this source. Changes nothing but the look.</summary>
        internal BreakScope Breaking(in BreakSource source)
        {
            var scope = new BreakScope(this, breaking, breakSource);
            breaking = true;
            breakSource = source;
            breakTime = Time.time;
            return scope;
        }

        internal readonly struct BreakScope : System.IDisposable
        {
            private readonly VoxelPlanet planet;
            private readonly bool before;
            private readonly BreakSource source;

            internal BreakScope(VoxelPlanet owner, bool active, in BreakSource outer)
            {
                planet = owner;
                before = active;
                source = outer;
            }

            public void Dispose()
            {
                if (!planet) return;
                planet.breaking = before;
                planet.breakSource = source;
            }
        }

        private void Break(Vector3Int cell)
        {
            if (Breaks.Pick(cell, breakSource, breakTime, out var source))
                Breaks.Add(Data.ChunkKey(cell), cell, Data.OriginalMaterial(cell), source);
        }

        // The chunks marked last; void as soon as one of them is rebuilt, unloaded or shown.
        private bool marked;
        private Vector3Int markedMin, markedMax;
        private Cut markedCut;

        private void Mark(Vector3Int min, Vector3Int max, Cut cut)
        {
            var asked = cut;
            // Chunks that share a changed cell must change their picture together: a cell at a chunk that waits already
            // (whatever dug it) joins that cut, and two cuts that meet become one.
            if (cutOf.Count > 0)
                for (int x = min.x; x <= max.x; x++)
                for (int y = min.y; y <= max.y; y++)
                for (int z = min.z; z <= max.z; z++)
                    if (cutOf.TryGetValue(new Vector3Int(x, y, z), out var waiting)) cut = cut == null ? waiting : Merge(cut, waiting);
            for (int x = min.x; x <= max.x; x++)
            for (int y = min.y; y <= max.y; y++)
            for (int z = min.z; z <= max.z; z++)
            {
                var key = new Vector3Int(x, y, z);
                dirty.Add(key);
                if (Streaming) { editedKeys.Add(key); emptyKeys.Remove(key); }
                if (cut != null) Hold(key, cut);
            }
            marked = true;
            markedMin = min;
            markedMax = max;
            markedCut = asked?.Root;
        }

        /// <summary>The chunk is up to date: no rebuild is due any more.</summary>
        private void Clean(Vector3Int key)
        {
            dirty.Remove(key);
            marked = false;
        }

        // ------------------------------------------------------------------ cuts: large excavations appear in one piece

        /// <summary>
        /// One large excavation as the picture sees it. Its chunks are meshed under the frame budget like all others, but
        /// into a second mesh (<see cref="staged"/>); when the digging has ended and all of them are ready, meshes,
        /// colliders and owner lists change in one frame. Otherwise neighbouring chunks disagree for some frames and the sky
        /// shines through the missing walls between them.
        /// </summary>
        internal sealed class Cut
        {
            internal readonly List<Vector3Int> Keys = new List<Vector3Int>(48);
            /// <summary>Excavations still digging in this cut.</summary>
            internal int Open = 1;
            /// <summary>Seconds since the first change that does not show yet.</summary>
            internal float Held;
            /// <summary>The wait began anew when the digging ended (once per showing).</summary>
            internal bool Extended;
            private Cut into;

            /// <summary>The cut this one was merged into, or itself.</summary>
            internal Cut Root
            {
                get
                {
                    var cut = this;
                    while (cut.into != null) cut = cut.into;
                    return cut;
                }
            }

            internal void MergeInto(Cut other) => into = other;
        }

        /// <summary>A meshed chunk that does not show yet.</summary>
        private sealed class StagedChunk
        {
            public Mesh Mesh;
            public List<Vector3Int> Owners;
            public JobHandle Bake;
            public bool Baking, Empty;

            /// <summary>The mesh may only be changed, shown or destroyed after its collider bake.</summary>
            public void Finish()
            {
                if (!Baking) return;
                Bake.Complete();
                Baking = false;
            }
        }

        /// <summary>
        /// Longest wait (s) of a cut that is still being dug, and again from the end of the digging: then it shows what is
        /// ready, so machines that dig without a pause never freeze the ground. A slow frame counts at most
        /// <see cref="LongestHoldStep"/>.
        /// </summary>
        public const float CutHoldSeconds = .5f;
        private const float LongestHoldStep = .1f;
        /// <summary>Cells of one incoming change (co-op guest) from which its chunks appear together.</summary>
        public const int GroupedCells = 128;
        private const int MostStaged = 128;

        private readonly List<Cut> cuts = new List<Cut>(8);
        private readonly Dictionary<Vector3Int, Cut> cutOf = new Dictionary<Vector3Int, Cut>(128);
        private readonly Dictionary<Vector3Int, StagedChunk> staged = new Dictionary<Vector3Int, StagedChunk>(128);
        private readonly Stack<StagedChunk> stagedPool = new Stack<StagedChunk>(MostStaged);

        /// <summary>True while changed chunks of a large excavation wait for the rest of it.</summary>
        public bool CutsPending => cuts.Count > 0;
        /// <summary>Chunks that keep their old mesh and collider until their cut is complete (diagnostics, tests).</summary>
        public int WaitingChunks => cutOf.Count;
        /// <summary>Diagnostics: cuts shown since start, and those of them that ran out of time before all chunks were ready.</summary>
        public int CutsShown { get; private set; }
        public int CutTimeouts { get; private set; }
        /// <summary>True if this chunk still shows the ground from before a running cut.</summary>
        public bool WaitsForCut(Vector3Int key) => cutOf.ContainsKey(key);

        /// <summary>True while a chunk touched by the cell box waits for its cut (a machine asks whether its last bite shows).</summary>
        public bool CutPendingIn(Vector3Int minCell, Vector3Int maxCell)
        {
            if (cuts.Count == 0) return false;
            Vector3Int lo = Data.ChunkKey(minCell - Vector3Int.one), hi = Data.ChunkKey(maxCell + Vector3Int.one);
            foreach (var cut in cuts)
                foreach (var key in cut.Keys)
                    if (key.x >= lo.x && key.y >= lo.y && key.z >= lo.z && key.x <= hi.x && key.y <= hi.y && key.z <= hi.z) return true;
            return false;
        }

        /// <summary>Starts a cut: pass it to <see cref="Changed"/> for every cell and close it with <see cref="EndCut"/>.</summary>
        internal Cut BeginCut() => new Cut();

        /// <summary>The digging of this cut has ended: it shows as soon as its last chunk is meshed.</summary>
        internal void EndCut(Cut cut)
        {
            cut = cut.Root;
            if (--cut.Open > 0 || cut.Extended) return;
            cut.Extended = true;
            cut.Held = 0;
        }

        private void Hold(Vector3Int key, Cut cut)
        {
            // A chunk still waiting for its first mesh (streaming) has no old picture to keep.
            if (cutOf.ContainsKey(key) || pendingSet.Contains(key) && !chunks.ContainsKey(key)) return;
            cutOf.Add(key, cut);
            cut.Keys.Add(key);
            if (cut.Keys.Count > 1) return;
            cut.Held = 0;
            cut.Extended = cut.Open <= 0;
            cuts.Add(cut);
        }

        private Cut Merge(Cut a, Cut b)
        {
            if (a == b) return a;
            if (a.Keys.Count < b.Keys.Count) (a, b) = (b, a);
            foreach (var key in b.Keys)
            {
                cutOf[key] = a;
                a.Keys.Add(key);
            }
            a.Open += b.Open;
            // The longer wait counts, so a chain of merging cuts cannot put the picture off for ever.
            a.Held = Mathf.Max(a.Held, b.Held);
            a.Extended |= b.Extended;
            b.Keys.Clear();
            cuts.Remove(b);
            b.MergeInto(a);
            return a;
        }

        private void AgeCuts()
        {
            float step = Mathf.Min(Time.unscaledDeltaTime, LongestHoldStep);
            foreach (var cut in cuts) cut.Held += step;
        }

        /// <summary>Shows every cut that is complete or has waited too long; <paramref name="all"/>: every cut.</summary>
        private void ShowCuts(bool all)
        {
            if (cuts.Count == 0) return;
            long started = System.Diagnostics.Stopwatch.GetTimestamp();
            for (int i = cuts.Count - 1; i >= 0; i--)
            {
                var cut = cuts[i];
                bool complete = cut.Open <= 0;
                for (int k = 0; k < cut.Keys.Count && complete; k++) complete = !dirty.Contains(cut.Keys[k]);
                if (!complete && !all)
                {
                    if (cut.Held < CutHoldSeconds) continue;
                    CutTimeouts++;
                }
                ReleaseCut(cut);
            }
            rebuildTicks += System.Diagnostics.Stopwatch.GetTimestamp() - started;
        }

        /// <summary>
        /// Shows what is meshed of a cut and lets its other chunks go: they show as soon as they are rebuilt. An excavation
        /// that is still running starts to collect again.
        /// </summary>
        private void ReleaseCut(Cut cut)
        {
            marked = false;
            cuts.Remove(cut);
            foreach (var key in cut.Keys)
            {
                cutOf.Remove(key);
                if (!staged.TryGetValue(key, out var next)) continue;
                staged.Remove(key);
                Show(key, next);
            }
            cut.Keys.Clear();
            CutsShown++;
        }

        /// <summary>An unloaded chunk leaves its cut; its waiting mesh is dropped.</summary>
        private void LeaveCut(Vector3Int key)
        {
            if (!cutOf.TryGetValue(key, out var cut)) return;
            marked = false;
            cutOf.Remove(key);
            cut.Keys.Remove(key);
            if (cut.Keys.Count == 0) cuts.Remove(cut);
            if (!staged.TryGetValue(key, out var next)) return;
            staged.Remove(key);
            Recycle(next);
        }

        /// <summary>Keeps the mesh just built (scratch buffers) for the moment its cut shows; the collider is cooked meanwhile.</summary>
        private void Stage(Vector3Int key)
        {
            if (staged.TryGetValue(key, out var next)) next.Finish();
            else
            {
                next = stagedPool.Count > 0 ? stagedPool.Pop()
                    : new StagedChunk { Mesh = NewChunkMesh(), Owners = new List<Vector3Int>(1024) };
                staged.Add(key, next);
            }
            next.Empty = meshVertices.Count == 0;
            FillOwners(next.Owners);
            FillMesh(next.Mesh);
            if (next.Owners.Count == 0) return;
            // To the graphics card now, not for all chunks of the cut in the frame that shows them.
            next.Mesh.UploadMeshData(false);
            next.Bake = new ColliderBake { Mesh = next.Mesh.GetEntityId(), Options = cooking }.Schedule();
            next.Baking = true;
            JobHandle.ScheduleBatchedJobs();
        }

        /// <summary>Mesh, owner list and collider of a chunk change together; the old mesh serves the next cut.</summary>
        private void Show(Vector3Int key, StagedChunk next)
        {
            // After a timeout this mesh can be older than the last cells: they wait for the rebuild that is still due (or are
            // dropped with the chunk), or their lumps would start in solid ground.
            if (!dirty.Contains(key)) Breaks.Release(key);
            next.Finish();
            if (!chunks.TryGetValue(key, out var filter))
            {
                if (next.Empty)
                {
                    if (Streaming && !dirty.Contains(key)) emptyKeys.Add(key);
                    Recycle(next);
                    return;
                }
                filter = AddChunk(key);
            }
            var collider = filter.GetComponent<MeshCollider>();
            if (!triangleCells.TryGetValue(collider, out var oldOwners)) oldOwners = new List<Vector3Int>(1024);
            Mesh mesh = next.Mesh, oldMesh = filter.sharedMesh;
            triangleCells[collider] = next.Owners;
            filter.sharedMesh = mesh;
            // Already cooked with the same options (Stage).
            collider.sharedMesh = next.Owners.Count > 0 ? mesh : null;
            next.Mesh = oldMesh;
            next.Owners = oldOwners;
            ChunkMeshed?.Invoke(key, mesh);
            Recycle(next);
        }

        private void Recycle(StagedChunk next)
        {
            next.Finish();
            next.Owners.Clear();
            if (stagedPool.Count >= MostStaged) { Destroy(next.Mesh); return; }
            next.Mesh.Clear();
            stagedPool.Push(next);
        }

        internal void ApplyCells(Vector3Int[] cells, bool replace)
        {
            if (replace)
            {
                Breaks.ClearAll();
                var wanted = new HashSet<Vector3Int>(cells);
                foreach (var old in new List<Vector3Int>(Data.Removed))
                {
                    if (wanted.Contains(old)) continue;
                    Data.RestoreCell(old);
                    Changed(old, false);
                }
            }
            // A guest gets a large excavation of the host as one or a few big changes: each appears in one piece.
            var cut = !replace && cells.Length >= GroupedCells ? BeginCut() : null;
            if (replace)
            {
                foreach (var cell in cells)
                    if (Data.TryRemove(cell, out _)) Changed(cell, true);
            }
            else
                // How each cell breaks says the note of the host that came with it (GroundBreakQueue.Expect); without one it
                // crumbles, also where the host shows nothing (sinking platform, developer dig).
                using (Breaking(new BreakSource(BreakStyle.Crumble, Vector3.zero, cells: cells.Length)))
                    foreach (var cell in cells)
                        if (Data.TryRemove(cell, out _)) Changed(cell, true, cut);
            if (cut != null) EndCut(cut);
            if (replace) Flush(int.MaxValue);
        }

        /// <summary>
        /// Puts every mined cell within <paramref name="radius"/> metres of the line from the planet centre through
        /// <paramref name="localDirection"/> back (reset of a test world station, at any depth). The chunks rebuild under the
        /// frame budget. Books nothing: every cell is reported to <paramref name="account"/>. Returns the number of cells.
        /// </summary>
        internal int RestoreColumn(Vector3 localDirection, float radius, System.Action<MaterialId, long> account)
        {
            Vector3 axis = localDirection.normalized;
            var cells = new List<Vector3Int>();
            foreach (var cell in Data.Removed)
            {
                Vector3 p = ((Vector3)cell + Vector3.one * .5f) * CellSize;
                float along = Vector3.Dot(p, axis);
                if (along > 0 && (p - axis * along).sqrMagnitude <= radius * radius) cells.Add(cell);
            }
            foreach (var cell in cells)
            {
                Data.RestoreCell(cell);
                Changed(cell, false);
                account(Data.OriginalMaterial(cell), (long)CellSize * CellSize * CellSize * HarvestInventory.CubicMetre);
            }
            return cells.Count;
        }

        // Profiler markers of the terrain work; the test world's meter reads them (TestWorld/FrameSpikes.cs).
        private static readonly Unity.Profiling.ProfilerMarker StreamingMarker = new Unity.Profiling.ProfilerMarker("PH.Streaming"),
            PendingMarker = new Unity.Profiling.ProfilerMarker("PH.BuildPending"), FlushMarker = new Unity.Profiling.ProfilerMarker("PH.Flush"),
            EnsureMarker = new Unity.Profiling.ProfilerMarker("PH.EnsureLoaded"), ColliderMarker = new Unity.Profiling.ProfilerMarker("PH.ColliderWait");

        private void LateUpdate()
        {
            // One budget for the frame: streaming in new chunks takes at most half of it, edits get the rest. (Each used
            // to have the whole budget, so a frame could spend twice as long meshing.)
            frameMeshingStarted = System.Diagnostics.Stopwatch.GetTimestamp();
            if (Streaming) UpdateStreaming();
            double spent = (System.Diagnostics.Stopwatch.GetTimestamp() - frameMeshingStarted) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            AgeCuts();
            using (FlushMarker.Auto()) Flush(8, System.Math.Max(FrameMeshingBudgetMs * .5, FrameMeshingBudgetMs - spent));
        }

        private long frameMeshingStarted;

        /// <summary>
        /// Rebuilds every pending chunk now and shows every waiting cut (developer scenarios, acceptance shots); no frame budget.
        /// </summary>
        public void FlushAllNow()
        {
            Breaks.Clear();
            Flush(int.MaxValue);
        }

        private void Flush(int budget, double milliseconds = double.MaxValue)
        {
            RebuildDirty(budget, milliseconds);
            ShowCuts(budget == int.MaxValue);
        }

        private void RebuildDirty(int budget, double milliseconds)
        {
            rebuildBatch.Clear();
            if (Streaming && focusLocal.Count > 0)
            {
                // Edits outside the near range of every focus are not meshed now; the chunk is rebuilt on approach.
                // Large excavations far away (giant robots) therefore cost no meshing at all.
                farDirty.Clear();
                foreach (var key in dirty)
                    if (!InRange(key, MeshRadius + UnloadMargin)) farDirty.Add(key);
                foreach (var key in farDirty) { Clean(key); Unload(key); }
                // The nearest dirty chunks first: the ground under players and machines gets its collider first.
                if (dirty.Count > budget)
                {
                    nearDirty.Clear();
                    foreach (var key in dirty) nearDirty.Add((Distance(key), key));
                    nearDirty.Sort((a, b) => a.distance.CompareTo(b.distance));
                    for (int i = 0; i < budget; i++) rebuildBatch.Add(nearDirty[i].key);
                }
            }
            if (rebuildBatch.Count == 0)
                foreach (var key in dirty)
                {
                    rebuildBatch.Add(key);
                    if (rebuildBatch.Count >= budget) break;
                }
            if (rebuildBatch.Count == 0) return;
            long started = System.Diagnostics.Stopwatch.GetTimestamp();
            long limit = milliseconds >= double.MaxValue ? long.MaxValue
                : started + (long)(milliseconds * System.Diagnostics.Stopwatch.Frequency / 1000);
            // Collider cooking runs on worker threads while the main thread meshes the next chunk (Physics.BakeMesh);
            // the colliders of all chunks that show at once are assigned before the flush returns; those of a cut follow
            // with its meshes (ShowCuts).
            deferColliders = true;
            try
            {
                foreach (var key in rebuildBatch)
                {
                    Rebuild(key);
                    Clean(key);
                    if (System.Diagnostics.Stopwatch.GetTimestamp() > limit) break;
                }
            }
            finally
            {
                deferColliders = false;
                AssignBakedColliders();
            }
            rebuildTicks += System.Diagnostics.Stopwatch.GetTimestamp() - started;
        }

        private readonly List<Vector3Int> farDirty = new List<Vector3Int>(256);
        private readonly List<(float distance, Vector3Int key)> nearDirty = new List<(float, Vector3Int)>(256);
        private bool deferColliders;
        private readonly List<(MeshCollider collider, Mesh mesh, Unity.Jobs.JobHandle bake)> bakes =
            new List<(MeshCollider, Mesh, Unity.Jobs.JobHandle)>(16);

        private struct ColliderBake : Unity.Jobs.IJob
        {
            public EntityId Mesh;
            public MeshColliderCookingOptions Options;
            public void Execute() => Physics.BakeMesh(Mesh, false, Options);
        }

        private void AssignBakedColliders()
        {
            using var _ = ColliderMarker.Auto();
            foreach (var (collider, mesh, bake) in bakes)
            {
                bake.Complete();
                // The cooked data is reused because mesh and cooking options are unchanged since the bake.
                if (collider && mesh) collider.sharedMesh = mesh;
            }
            bakes.Clear();
        }

        public Vector3Int CellAt(RaycastHit hit)
        {
            // Rounded faces no longer necessarily lie inside their original grid cell.
            if (triangleCells.TryGetValue(hit.collider, out var cells) && hit.triangleIndex >= 0 && hit.triangleIndex < cells.Count)
                return cells[hit.triangleIndex];
            return Vector3Int.FloorToInt(transform.InverseTransformPoint(hit.point - hit.normal * 0.01f) / CellSize);
        }

        // Rebuild scratch buffers: reused for every chunk so meshing does not allocate per rebuild.
        private readonly List<Vector3> meshVertices = new List<Vector3>(4096);
        private readonly List<Vector3> meshNormals = new List<Vector3>(4096);
        private readonly List<Vector2> meshUv = new List<Vector2>(4096);
        private readonly List<Color32> meshColors = new List<Color32>(4096);
        private List<int>[] meshIndices;
        private List<Vector3Int>[] meshCells;
        // Per-chunk corner cache: every surface corner is shared by up to twelve quads.
        private Vector3[] cornerPositions, cornerNormals;
        private int[] cornerStamps;
        private int cornerStamp, cornerSpan;
        private readonly int[] cornerQuad = new int[4];
        private Vector3Int cornerOrigin;
        /// <summary>Share of the smooth density normal in the shading normal; the rest keeps the low-poly facet.</summary>
        /// <summary>Normal smoothing of soil (soft hills) and of rock and ore (visible facets, low-poly look).</summary>
        private const float SmoothShading = 0.78f, RockSmoothing = 0.5f;
        private static readonly Vector3[] FaceU = new Vector3[6], FaceV = new Vector3[6];
        // Per face direction: the cells beside a face across its edges and corners, in the order of OreRim's bits.
        private static readonly Vector3Int[] RimSteps = new Vector3Int[6 * OreRim.Around];
        private readonly int[] rimAround = new int[OreRim.Around];

        static VoxelPlanet()
        {
            for (int i = 0; i < Directions.Length; i++)
            {
                Vector3 n = Directions[i];
                FaceU[i] = Mathf.Abs(n.y) > 0.5f ? Vector3.right : Vector3.up;
                FaceV[i] = Vector3.Cross(n, FaceU[i]);
                Vector3Int u = Vector3Int.RoundToInt(FaceU[i]), v = Vector3Int.RoundToInt(FaceV[i]);
                int at = i * OreRim.Around;
                RimSteps[at] = -u; RimSteps[at + 1] = u; RimSteps[at + 2] = -v; RimSteps[at + 3] = v;
                RimSteps[at + 4] = -u - v; RimSteps[at + 5] = u - v; RimSteps[at + 6] = u + v; RimSteps[at + 7] = -u + v;
            }
        }

        /// <summary>Submesh (terrain material) of a solid cell; the numbers are those of <see cref="OreRim"/>.</summary>
        private static int LayerOf(MaterialId resource) => resource switch
        {
            MaterialId.Stone => 1, MaterialId.IronOre => 2,
            MaterialId.CopperOre => 3, MaterialId.Quartz => 4, MaterialId.Crystal => 4,
            MaterialId.Gold => 5, MaterialId.Titanium => 6, MaterialId.AlienAlloy => 7, MaterialId.CoreMaterial => 8,
            MaterialId.PlanetHeart => 9, _ => 0
        };

        /// <summary>
        /// Where the ore of this face ends (<see cref="OreRim"/>): the face that continues it across an edge or corner is
        /// the side of the cell above that neighbour (an inside corner) or else the neighbour's own face.
        /// </summary>
        private void RimOf(Vector3Int cell, int d, int layer, out int all, out int stone)
        {
            Vector3Int direction = Directions[d];
            int at = d * OreRim.Around;
            for (int k = 0; k < OreRim.Around; k++)
            {
                Vector3Int beside = cell + RimSteps[at + k];
                var other = Data.MaterialAt(beside + direction);
                if (other == MaterialId.None) other = Data.MaterialAt(beside);
                rimAround[k] = other == MaterialId.None ? OreRim.Nothing : LayerOf(other);
            }
            OreRim.Masks(layer, rimAround, out all, out stone);
        }

        private void PrepareBuffers()
        {
            if (meshIndices != null && meshIndices.Length == terrainMaterials.Length) return;
            meshIndices = new List<int>[terrainMaterials.Length];
            meshCells = new List<Vector3Int>[terrainMaterials.Length];
            for (int i = 0; i < meshIndices.Length; i++)
            {
                meshIndices[i] = new List<int>(2048);
                meshCells[i] = new List<Vector3Int>(1024);
            }
            cornerSpan = Data.CellsPerChunk + 1;
            int corners = cornerSpan * cornerSpan * cornerSpan;
            cornerPositions = new Vector3[corners];
            cornerNormals = new Vector3[corners];
            cornerStamps = new int[corners];
        }

        private int Corner(Vector3Int corner)
        {
            Vector3Int local = corner - cornerOrigin;
            int slot = (local.x * cornerSpan + local.y) * cornerSpan + local.z;
            if (cornerStamps[slot] == cornerStamp) return slot;
            cornerStamps[slot] = cornerStamp;
            cornerPositions[slot] = SurfaceVertex(corner);
            cornerNormals[slot] = Earth != null ? Data.SurfaceNormal(corner) : Vector3.zero;
            return slot;
        }

        private void Rebuild(Vector3Int key)
        {
            MeshRebuilds++;
            marked = false;
            PrepareBuffers();
            var vertices = meshVertices;
            var normals = meshNormals;
            var uv = meshUv;
            var colors = Earth != null ? meshColors : null;
            var indices = meshIndices;
            var cells = meshCells;
            vertices.Clear(); normals.Clear(); uv.Clear(); meshColors.Clear();
            for (int i = 0; i < indices.Length; i++)
            {
                indices[i].Clear();
                cells[i].Clear();
            }
            Vector3Int start = key * Data.CellsPerChunk;
            cornerOrigin = start;
            if (++cornerStamp == int.MaxValue)
            {
                System.Array.Clear(cornerStamps, 0, cornerStamps.Length);
                cornerStamp = 1;
            }
            var quad = cornerQuad;
            for (int x = 0; x < Data.CellsPerChunk; x++)
            for (int y = 0; y < Data.CellsPerChunk; y++)
            for (int z = 0; z < Data.CellsPerChunk; z++)
            {
                Vector3Int cell = start + new Vector3Int(x, y, z);
                var resource = Data.MaterialAt(cell);
                if (resource == MaterialId.None) continue;
                int layer = LayerOf(resource);
                var faceTriangles = indices[layer];
                var faceOwners = cells[layer];
                float depth = 0, biomeTint = 0;
                bool depthKnown = false;
                for (int d = 0; d < Directions.Length; d++)
                {
                    Vector3Int direction = Directions[d];
                    if (Data.IsSolid(cell + direction)) continue;
                    Vector3 n = direction;
                    Vector3 u = FaceU[d];
                    Vector3 v = FaceV[d];
                    Vector3 centre = (Vector3)cell + Vector3.one * 0.5f + n * 0.5f;
                    int index = vertices.Count;
                    // Quad corners are integer lattice points: centre ± u/2 ± v/2.
                    quad[0] = Corner(Vector3Int.RoundToInt(centre - u * 0.5f - v * 0.5f));
                    quad[1] = Corner(Vector3Int.RoundToInt(centre + u * 0.5f - v * 0.5f));
                    quad[2] = Corner(Vector3Int.RoundToInt(centre + u * 0.5f + v * 0.5f));
                    quad[3] = Corner(Vector3Int.RoundToInt(centre - u * 0.5f + v * 0.5f));
                    for (int i = 0; i < 4; i++) vertices.Add(cornerPositions[quad[i]]);
                    bool originalFace = !Data.IsOriginalSolid(cell + direction);
                    bool exterior = Earth == null && settings.RoundedSurface && originalFace;
                    Vector3 faceNormal = Vector3.Cross(vertices[index + 1] - vertices[index], vertices[index + 2] - vertices[index]).normalized;
                    int rimAll = 0, rimStone = 0;
                    if (colors != null && OreRim.Fades(layer)) RimOf(cell, d, layer, out rimAll, out rimStone);
                    if (colors != null && !depthKnown)
                    {
                        depth = Earth.Depth((Vector3)cell + Vector3.one * 0.5f);
                        depthKnown = true;
                        // Turf colour of the surface biome (alien biomes tint the grass; shader reads blue = index / 16).
                        biomeTint = resource == MaterialId.Soil && depth < 1.5f
                            ? (int)Earth.BiomeAt((Vector3)cell + Vector3.one * 0.5f) / 16f : 0;
                    }
                    for (int i = 0; i < 4; i++)
                    {
                        Vector3 vertex = vertices[index + i];
                        Vector3 normal;
                        if (colors != null)
                        {
                            normal = Vector3.Lerp(faceNormal, cornerNormals[quad[i]],
                                resource == MaterialId.Soil ? SmoothShading : RockSmoothing).normalized;
                            // Turf follows the smoothed normal so grass edges curve instead of zig-zagging per cell.
                            bool turf = resource == MaterialId.Soil && depth < 1 && originalFace
                                && Vector3.Dot(normal, vertex.normalized) > 0.42f;
                            // Shores (visual only): sand instead of turf up to the beach line, and the height over the
                            // original water line in alpha (1 = no shore); dug ground shows its strata instead.
                            float coast = depth < 1.5f && originalFace ? Earth.Shore.Height(vertex) : Planets.ShoreMap.Highest;
                            if (turf && coast < Planets.ShoreMap.SandTop(vertex)) turf = false;
                            // Green: burial depth as sqrt(depth / 220 m), so the terrain shader can ramp warm surface
                            // strata into cool deep rock down to the domes (visual only).
                            colors.Add(new Color(turf ? 1 : 0, Mathf.Sqrt(Mathf.Clamp01(depth / 220f)), biomeTint,
                                Planets.ShoreMap.Encode(coast)));
                        }
                        else normal = exterior ? vertex.normalized : faceNormal;
                        normals.Add(normal);
                        // Earth: no shader reads a tile there; uv0 carries the place in the face and where its ore ends.
                        if (colors != null)
                            uv.Add(new Vector2(OreRim.Pack(i == 1 || i == 2 ? 1 : 0, rimAll), OreRim.Pack(i >= 2 ? 1 : 0, rimStone)));
                        // Project in planet-local metres so neighbouring chunks share the same tile origin.
                        else uv.Add(new Vector2(Vector3.Dot(vertex, u), Vector3.Dot(vertex, v)) * (CellSize / 2f));
                    }
                    AddTriangle(index, index + 1, index + 2, cell, vertices, faceTriangles, faceOwners);
                    AddTriangle(index, index + 2, index + 3, cell, vertices, faceTriangles, faceOwners);
                }
            }
            if (cutOf.ContainsKey(key)) { Stage(key); return; }
            Breaks.Release(key);
            if (!chunks.TryGetValue(key, out var filter))
            {
                if (vertices.Count == 0) { if (Streaming) emptyKeys.Add(key); return; }
                filter = AddChunk(key);
            }
            Mesh mesh = filter.sharedMesh;
            var collider = filter.GetComponent<MeshCollider>();
            // Raycast triangleIndex traverses the submeshes in index order. The owner list belongs to the
            // collider and is reused across rebuilds of the same chunk.
            if (!triangleCells.TryGetValue(collider, out var owners))
                triangleCells[collider] = owners = new List<Vector3Int>(1024);
            FillOwners(owners);
            collider.sharedMesh = null;
            FillMesh(mesh);
            ChunkMeshed?.Invoke(key, mesh);
            if (owners.Count == 0) return;
            if (deferColliders)
            {
                bakes.Add((collider, mesh, new ColliderBake { Mesh = mesh.GetEntityId(), Options = collider.cookingOptions }.Schedule()));
                // Without this the workers may only start when the main thread waits in AssignBakedColliders.
                JobHandle.ScheduleBatchedJobs();
            }
            else collider.sharedMesh = mesh;
        }

        /// <summary>Cooking options of the chunk colliders: a bake counts only for the same options.</summary>
        private MeshColliderCookingOptions cooking = MeshColliderCookingOptions.CookForFasterSimulation |
            MeshColliderCookingOptions.EnableMeshCleaning | MeshColliderCookingOptions.WeldColocatedVertices |
            MeshColliderCookingOptions.UseFastMidphase;

        private static Mesh NewChunkMesh() => new Mesh { name = "Chunk", indexFormat = IndexFormat.UInt32 };

        /// <summary>Object of a chunk that had none so far: a spare one or a new one, with an empty mesh of its own.</summary>
        private MeshFilter AddChunk(Vector3Int key)
        {
            emptyKeys.Remove(key);
            var filter = TakeSpare();
            if (!filter)
            {
                // One name for all: the object serves many keys, one after the other.
                var chunk = new GameObject("Chunk", typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider));
                chunk.transform.SetParent(transform, false);
                // Placement probes hit only this layer (see Planets/Placement/GroundLayer).
                chunk.layer = Planets.Placement.GroundLayer.Layer;
                chunk.transform.localScale = Vector3.one * CellSize;
                chunk.GetComponent<MeshRenderer>().sharedMaterials = terrainMaterials;
                cooking = chunk.GetComponent<MeshCollider>().cookingOptions;
                filter = chunk.GetComponent<MeshFilter>();
                filter.sharedMesh = NewChunkMesh();
            }
            chunks.Add(key, filter);
            return filter;
        }

        /// <summary>Owner cell of every triangle of the chunk just built, in the order of the submeshes.</summary>
        private void FillOwners(List<Vector3Int> owners)
        {
            owners.Clear();
            for (int i = 0; i < meshCells.Length; i++) owners.AddRange(meshCells[i]);
        }

        /// <summary>Writes the chunk just built (scratch buffers) into a mesh.</summary>
        private void FillMesh(Mesh mesh)
        {
            mesh.Clear();
            mesh.SetVertices(meshVertices);
            mesh.SetNormals(meshNormals);
            if (Earth != null) mesh.SetColors(meshColors);
            mesh.SetUVs(0, meshUv);
            mesh.subMeshCount = terrainMaterials.Length;
            // Bounds once for the whole mesh below, not once per submesh.
            for (int i = 0; i < meshIndices.Length; i++) mesh.SetTriangles(meshIndices[i], i, false);
            mesh.RecalculateBounds();
        }

        private Vector3 SurfaceVertex(Vector3Int corner) => SurfaceVertex((Vector3)corner);

        private Vector3 SurfaceVertex(Vector3 vertex) => Earth != null || settings.RoundedSurface
            ? Data.RoundSurfaceVertex(vertex) : vertex;

        public Vector3 SpawnPosition()
        {
            Vector3 up = transform.TransformDirection(Earth.SpawnDirection);
            Vector3 origin = transform.position + up * (Earth.Extent + 4);
            Physics.SyncTransforms();
            float nearest = float.PositiveInfinity;
            foreach (var hit in Physics.RaycastAll(origin, -up, Earth.Extent, Physics.AllLayers, QueryTriggerInteraction.Ignore))
                if (hit.collider.GetComponentInParent<VoxelPlanet>() == this)
                    nearest = Mathf.Min(nearest, hit.distance);
            if (!float.IsPositiveInfinity(nearest)) return origin - up * (nearest - 1.25f);
            throw new System.InvalidOperationException("The spawn has no terrain collider.");
        }

        private static void AddTriangle(int a, int b, int c, Vector3Int cell, List<Vector3> vertices,
            List<int> indices, List<Vector3Int> owners)
        {
            if (Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]).sqrMagnitude < 0.00000001f) return;
            indices.Add(a); indices.Add(b); indices.Add(c);
            owners.Add(cell);
        }

        // ------------------------------------------------------------------ streaming (baked worlds)

        /// <summary>True on baked worlds: chunk meshes and colliders exist only near the focus points.</summary>
        public bool Streaming { get; private set; }
        public PlanetFarShell FarShell { get; private set; }
        /// <summary>Metres around each focus point with meshes and colliders; start radius round the landing site.</summary>
        public const float MeshRadius = 104, StartRadius = 84, UnloadMargin = 24, ReleaseMargin = 48;
        /// <summary>Focus points closer than this to the centre count as unplaced (a camera still at the origin).</summary>
        private const float UnplacedFocus = .5f;
        private static readonly List<Transform> extraFocus = new List<Transform>();
        private readonly List<Vector3> focusLocal = new List<Vector3>(8);
        private readonly List<Vector3> lastFocus = new List<Vector3>(8);
        private readonly HashSet<Vector3Int> emptyKeys = new HashSet<Vector3Int>();
        private readonly HashSet<Vector3Int> editedKeys = new HashSet<Vector3Int>();
        private readonly List<(float distance, Vector3Int key)> pending = new List<(float, Vector3Int)>(1024);
        private readonly HashSet<Vector3Int> pendingSet = new HashSet<Vector3Int>();
        private readonly List<Vector3Int> scratchKeys = new List<Vector3Int>(1024);
        private readonly List<Vector3Int> unloadKeys = new List<Vector3Int>(256);
        private System.Threading.Tasks.Task prefetch;
        private float nextStreamingCheck;
        /// <summary>Radius (m) round the camera inside which every wanted chunk is meshed (far shell hides inside it).</summary>
        public float ReadyRadius { get; private set; }
        // Completely meshed spheres: focus point (planet-local) and radius, both from the same streaming check. The point
        // is kept with its radius because the focus moves on between two checks.
        private readonly List<Vector4> readySpheres = new List<Vector4>(8);
        /// <summary>Spheres (planet-local centre, w = radius in metres) in which every wanted chunk is meshed, camera first.</summary>
        public IReadOnlyList<Vector4> ReadySpheres => readySpheres;
        public int MeshedChunks => chunks.Count;
        public int PendingChunks => pending.Count;

        /// <summary>Extra streaming focus (the co-op partner's avatar on the host, robots far from the player).</summary>
        public static void AddFocus(Transform focus) { if (focus && !extraFocus.Contains(focus)) extraFocus.Add(focus); }
        public static void RemoveFocus(Transform focus) => extraFocus.Remove(focus);

        /// <summary>
        /// Meshes every chunk within <paramref name="radius"/> of a world point right now (spawn, teleport, loading a
        /// save): voxels, meshes and colliders are consistent before anyone stands there.
        /// </summary>
        public void EnsureLoadedAround(Vector3 world, float radius)
        {
            if (!Streaming) return;
            EnsureLoadedLocal(transform.InverseTransformPoint(world), radius);
        }

        private void EnsureLoadedLocal(Vector3 local, float radius)
        {
            using var _ = EnsureMarker.Auto();
            scratchKeys.Clear();
            CollectKeys(local, radius, scratchKeys);
            Data.Prefetch(scratchKeys);
            // Someone is about to stand here: no chunk may show the ground from before a cut any longer.
            if (cutOf.Count > 0)
                foreach (var key in scratchKeys)
                    if (cutOf.TryGetValue(key, out var cut)) ReleaseCut(cut);
            // Colliders cook on worker threads while the next chunk is meshed; all are assigned before this returns.
            bool outer = deferColliders;
            deferColliders = true;
            try
            {
                foreach (var key in scratchKeys)
                {
                    if (chunks.ContainsKey(key) && !dirty.Contains(key)) continue;
                    if (emptyKeys.Contains(key) && !dirty.Contains(key)) continue;
                    Rebuild(key);
                    Clean(key);
                    pendingSet.Remove(key);
                }
            }
            finally
            {
                deferColliders = outer;
                AssignBakedColliders();
            }
            Physics.SyncTransforms();
        }

        /// <summary>
        /// Meshes the chunks a ray segment (world space) passes through if any of them is missing; true if something
        /// was built (callers then retry their physics query). Chunks outside the streaming range stay for
        /// <see cref="HoldSeconds"/> after the last probe that crossed them: a mast, a robot or a test station that asks
        /// for its ground again and again far from every player would otherwise mesh the same chunks after every
        /// streaming check (QA-022: 70 to 130 ms four times a second).
        /// </summary>
        public bool EnsureLoadedAlong(Vector3 origin, Vector3 direction, float distance)
        {
            if (!Streaming) return false;
            using var _ = EnsureMarker.Auto();
            Vector3 a = transform.InverseTransformPoint(origin), d = transform.InverseTransformDirection(direction).normalized;
            int size = Data.CellsPerChunk;
            float scale = transform.lossyScale.x;
            bool built = false, outer = deferColliders;
            // Step by step along the ray, and no further than the first ground: a probe from the sky towards the centre
            // would otherwise mesh every cave and shaft below the surface it is looking for.
            for (float t = 0; t <= distance + size; t += size * .5f)
            {
                scratchKeys.Clear();
                bool solid = false;
                var key = VoxelData.ChunkOf(Vector3Int.FloorToInt(a + d * Mathf.Min(t, distance)), size);
                for (int x = -1; x <= 1; x++)
                for (int y = -1; y <= 1; y++)
                for (int z = -1; z <= 1; z++)
                {
                    var k = key + new Vector3Int(x, y, z);
                    if (held.Count > 0 && held.ContainsKey(k)) held[k] = Time.unscaledTime + HoldSeconds;
                    if (!Data.MayHoldSurface(k) || chunks.ContainsKey(k) || emptyKeys.Contains(k)) continue;
                    if (cutOf.TryGetValue(k, out var cut))
                    {
                        // Freshly dug ground that waits for the rest of its cut: the probe needs it now.
                        ReleaseCut(cut);
                        if (chunks.ContainsKey(k)) { built = solid = true; continue; }
                        if (emptyKeys.Contains(k)) continue;
                    }
                    scratchKeys.Add(k);
                }
                if (scratchKeys.Count == 0 && !solid) continue;
                built = true;
                Data.Prefetch(scratchKeys);
                ensureBatch.Clear();
                ensureBatch.AddRange(scratchKeys);
                // Colliders cook on worker threads while the next chunk is meshed; all are assigned before the cast below.
                deferColliders = true;
                try
                {
                    foreach (var k in ensureBatch)
                    {
                        Rebuild(k);
                        Clean(k);
                        if (!InRange(k, MeshRadius + UnloadMargin)) held[k] = Time.unscaledTime + HoldSeconds;
                        solid |= chunks.ContainsKey(k);
                    }
                }
                finally
                {
                    deferColliders = outer;
                    AssignBakedColliders();
                }
                if (!solid) continue;
                Physics.SyncTransforms();
                // Everything up to this step is meshed now, so a hit within it is the nearest ground.
                if (Physics.Raycast(origin, direction, Mathf.Min(distance, t * scale), Planets.Placement.GroundLayer.GroundMask,
                        QueryTriggerInteraction.Ignore)) break;
            }
            if (built) Physics.SyncTransforms();
            return built;
        }

        /// <summary>Seconds a chunk meshed for a ground probe outside the streaming range stays after its last probe.</summary>
        public const float HoldSeconds = 20;
        private readonly Dictionary<Vector3Int, float> held = new Dictionary<Vector3Int, float>();
        private readonly List<Vector3Int> ensureBatch = new List<Vector3Int>(64);
        private System.Predicate<Vector3Int> farEmpty, farSample;
        /// <summary>Chunks currently kept for ground probes outside the streaming range (diagnostics, tests).</summary>
        public int HeldChunks => held.Count;

        private bool Held(Vector3Int key) => held.Count > 0 && held.ContainsKey(key);

        /// <summary>Chunks that can hold surface within the radius: mixed ones and those next to mined cells.</summary>
        private void CollectKeys(Vector3 local, float radius, List<Vector3Int> keys)
        {
            int size = Data.CellsPerChunk;
            Vector3Int lo = Vector3Int.FloorToInt((local - Vector3.one * radius) / size);
            Vector3Int hi = Vector3Int.FloorToInt((local + Vector3.one * radius) / size);
            float reach = radius + size * .87f;
            for (int x = lo.x; x <= hi.x; x++)
            for (int y = lo.y; y <= hi.y; y++)
            for (int z = lo.z; z <= hi.z; z++)
            {
                var key = new Vector3Int(x, y, z);
                Vector3 centre = ((Vector3)key + Vector3.one * .5f) * size;
                if ((centre - local).sqrMagnitude > reach * reach) continue;
                if (Data.MayHoldSurface(key) || editedKeys.Contains(key)) keys.Add(key);
            }
        }

        /// <summary>The same for several points close together in one walk: every key that one of them alone would find.</summary>
        private void CollectKeys(List<Vector3> points, float radius, List<Vector3Int> keys)
        {
            if (points.Count == 1) { CollectKeys(points[0], radius, keys); return; }
            int size = Data.CellsPerChunk;
            Vector3 low = points[0], high = points[0];
            for (int i = 1; i < points.Count; i++) { low = Vector3.Min(low, points[i]); high = Vector3.Max(high, points[i]); }
            Vector3Int lo = Vector3Int.FloorToInt((low - Vector3.one * radius) / size);
            Vector3Int hi = Vector3Int.FloorToInt((high + Vector3.one * radius) / size);
            float reach = radius + size * .87f, half = size * .5f;
            for (int x = lo.x; x <= hi.x; x++)
            for (int y = lo.y; y <= hi.y; y++)
            for (int z = lo.z; z <= hi.z; z++)
            {
                var key = new Vector3Int(x, y, z);
                Vector3 centre = ((Vector3)key + Vector3.one * .5f) * size;
                bool wanted = false;
                for (int i = 0; i < points.Count && !wanted; i++)
                {
                    Vector3 d = centre - points[i];
                    // Inside the reach, and the chunk touches the box round the point (as in the walk for one point).
                    wanted = d.sqrMagnitude <= reach * reach && Mathf.Abs(d.x) <= radius + half && Mathf.Abs(d.y) <= radius + half
                        && Mathf.Abs(d.z) <= radius + half;
                }
                if (wanted && (Data.MayHoldSurface(key) || editedKeys.Contains(key))) keys.Add(key);
            }
        }

        private bool InRange(Vector3Int key, float radius)
        {
            Vector3 centre = ((Vector3)key + Vector3.one * .5f) * Data.CellsPerChunk;
            float reach = radius + Data.CellsPerChunk * .87f;
            foreach (var focus in focusLocal)
                if ((centre - focus).sqrMagnitude <= reach * reach) return true;
            return false;
        }

        private bool playerFocus;

        private void GatherFocus()
        {
            focusLocal.Clear();
            playerFocus = false;
            var view = Camera.main;
            if (view) focusLocal.Add(transform.InverseTransformPoint(view.transform.position));
            foreach (var player in Player.RadialPlayer.Active)
                if (player && player.isActiveAndEnabled)
                {
                    focusLocal.Add(transform.InverseTransformPoint(player.transform.position));
                    playerFocus = true;
                }
            for (int i = extraFocus.Count - 1; i >= 0; i--)
            {
                if (!extraFocus[i]) { extraFocus.RemoveAt(i); continue; }
                if (extraFocus[i].gameObject.activeInHierarchy) focusLocal.Add(transform.InverseTransformPoint(extraFocus[i].position));
            }
            // Points far outside the planet (station, orbit camera) or exactly at the centre (a camera not yet placed) do
            // not stream terrain. Deep shafts, domes and the core chamber do: the whole planet can be mined out.
            for (int i = focusLocal.Count - 1; i >= 0; i--)
                if (focusLocal[i].magnitude > Earth.Extent + MeshRadius || focusLocal[i].sqrMagnitude < UnplacedFocus * UnplacedFocus)
                    focusLocal.RemoveAt(i);
        }

        private void UpdateStreaming()
        {
            GatherFocus();
            // A jump (teleport, respawn, load) loads the ground under the new position at once.
            bool jumped = false;
            for (int i = 0; i < focusLocal.Count; i++)
            {
                bool known = false;
                foreach (var last in lastFocus) if ((last - focusLocal[i]).sqrMagnitude < 30 * 30) { known = true; break; }
                if (!known && lastFocus.Count > 0) { EnsureLoadedLocal(focusLocal[i], 48); jumped = true; }
            }
            // Without any focus (loading, menus) nothing is unloaded or queued.
            if (focusLocal.Count == 0) return;
            if (Time.unscaledTime >= nextStreamingCheck || jumped)
            {
                nextStreamingCheck = Time.unscaledTime + .25f;
                using (StreamingMarker.Auto())
                {
                    // Standing still with everything meshed, the list would come out empty again: what is wanted depends
                    // only on the focus points (edits in range are rebuilt by Flush).
                    if (jumped || pending.Count > 0 || !FocusRests())
                    {
                        lastFocus.Clear();
                        lastFocus.AddRange(focusLocal);
                        RefreshPending();
                        nextUnload = 0;
                    }
                    // Unload only while a player is on the planet (not during loading, menus or a station visit). At rest
                    // only what probes meshed or sampled far away can become due.
                    if (playerFocus && (held.Count > 0 || chunks.Count != unloadedAt || Time.unscaledTime >= nextUnload))
                    {
                        UnloadFar();
                        unloadedAt = chunks.Count;
                        nextUnload = Time.unscaledTime + RestUnloadInterval;
                    }
                }
            }
            using (PendingMarker.Auto()) BuildPending();
        }

        /// <summary>Way of a focus (m) below which the streaming check has nothing new to find, and seconds between two
        /// searches for far chunks and samples while every focus rests.</summary>
        private const float FocusStep = .5f, RestUnloadInterval = 1;
        private float nextUnload;
        private int unloadedAt = -1;

        private bool FocusRests()
        {
            if (lastFocus.Count != focusLocal.Count) return false;
            for (int i = 0; i < focusLocal.Count; i++)
                if ((focusLocal[i] - lastFocus[i]).sqrMagnitude > FocusStep * FocusStep) return false;
            return true;
        }

        /// <summary>Focus points closer together than this share one walk over the chunk keys (camera and player).</summary>
        private const float SharedFocus = 8;
        private readonly List<Vector3> focusGroup = new List<Vector3>(8);
        private readonly List<bool> focusTaken = new List<bool>(8);

        private void RefreshPending()
        {
            pending.Clear();
            pendingSet.Clear();
            focusTaken.Clear();
            for (int f = 0; f < focusLocal.Count; f++) focusTaken.Add(false);
            for (int f = 0; f < focusLocal.Count; f++)
            {
                if (focusTaken[f]) continue;
                focusGroup.Clear();
                for (int g = f; g < focusLocal.Count; g++)
                {
                    if (focusTaken[g] || (focusLocal[g] - focusLocal[f]).sqrMagnitude > SharedFocus * SharedFocus) continue;
                    focusTaken[g] = true;
                    focusGroup.Add(focusLocal[g]);
                }
                scratchKeys.Clear();
                CollectKeys(focusGroup, MeshRadius, scratchKeys);
                foreach (var key in scratchKeys)
                {
                    // A chunk of a waiting cut appears with it.
                    if (chunks.ContainsKey(key) || emptyKeys.Contains(key) || cutOf.ContainsKey(key) || !pendingSet.Add(key)) continue;
                    pending.Add((Distance(key), key));
                }
            }
            pending.Sort((a, b) => b.distance.CompareTo(a.distance));
            // Sample the next ring in the background while the main thread meshes (the field is immutable).
            if ((prefetch == null || prefetch.IsCompleted) && pending.Count > 0)
            {
                var batch = new List<Vector3Int>(Mathf.Min(pending.Count, 96));
                for (int i = pending.Count - 1; i >= 0 && batch.Count < 96; i--) batch.Add(pending[i].key);
                var data = Data;
                prefetch = System.Threading.Tasks.Task.Run(() => data.Prefetch(batch));
            }
            UpdateReadyRadius();
        }

        private float Distance(Vector3Int key)
        {
            Vector3 centre = ((Vector3)key + Vector3.one * .5f) * Data.CellsPerChunk;
            float best = float.MaxValue;
            foreach (var focus in focusLocal) best = Mathf.Min(best, (centre - focus).sqrMagnitude);
            return Mathf.Sqrt(best);
        }

        private void UpdateReadyRadius()
        {
            // The points the pending list was made for, not the current ones: those may have moved on since the check.
            readySpheres.Clear();
            foreach (var focus in lastFocus)
            {
                float nearestPending = MeshRadius;
                foreach (var (_, key) in pending)
                {
                    Vector3 centre = ((Vector3)key + Vector3.one * .5f) * Data.CellsPerChunk;
                    nearestPending = Mathf.Min(nearestPending, (centre - focus).magnitude - Data.CellsPerChunk);
                }
                readySpheres.Add(new Vector4(focus.x, focus.y, focus.z, Mathf.Max(0, nearestPending)));
            }
            ReadyRadius = readySpheres.Count > 0 ? readySpheres[0].w : 0;
        }

        private void BuildPending()
        {
            if (pending.Count == 0) return;
            long started = System.Diagnostics.Stopwatch.GetTimestamp();
            long limit = started + (long)(FrameMeshingBudgetMs * .5 * System.Diagnostics.Stopwatch.Frequency / 1000);
            // Colliders cook on worker threads while the next chunk is meshed, as in Flush; all are assigned below.
            bool outer = deferColliders;
            deferColliders = true;
            try
            {
                while (pending.Count > 0)
                {
                    var (_, key) = pending[pending.Count - 1];
                    pending.RemoveAt(pending.Count - 1);
                    pendingSet.Remove(key);
                    if (chunks.ContainsKey(key) || emptyKeys.Contains(key) || cutOf.ContainsKey(key)) continue;
                    Rebuild(key);
                    if (System.Diagnostics.Stopwatch.GetTimestamp() > limit) break;
                }
            }
            finally
            {
                deferColliders = outer;
                AssignBakedColliders();
            }
            rebuildTicks += System.Diagnostics.Stopwatch.GetTimestamp() - started;
            if (pending.Count == 0) UpdateReadyRadius();
        }

        private void UnloadFar()
        {
            // Probed chunks whose hold ran out, or that a focus has reached meanwhile, are ordinary chunks again.
            if (held.Count > 0)
            {
                unloadKeys.Clear();
                foreach (var pair in held)
                    if (pair.Value < Time.unscaledTime || InRange(pair.Key, MeshRadius + UnloadMargin)) unloadKeys.Add(pair.Key);
                foreach (var key in unloadKeys) held.Remove(key);
            }
            unloadKeys.Clear();
            foreach (var key in chunks.Keys)
                if (!InRange(key, MeshRadius + UnloadMargin) && !Held(key)) unloadKeys.Add(key);
            foreach (var key in unloadKeys) Unload(key);
            // The predicates are made once: a lambda per check would allocate four times a second.
            farEmpty ??= key => !InRange(key, MeshRadius + UnloadMargin) && !Held(key);
            farSample ??= key => !InRange(key, MeshRadius + ReleaseMargin) && !Held(key);
            emptyKeys.RemoveWhere(farEmpty);
            Data.ReleaseWhere(farSample);
        }

        private void Unload(Vector3Int key)
        {
            held.Remove(key);
            LeaveCut(key);
            Breaks.Drop(key);
            if (!chunks.TryGetValue(key, out var filter)) return;
            chunks.Remove(key);
            ChunkUnloaded?.Invoke(key);
            if (!filter) return;
            var collider = filter.GetComponent<MeshCollider>();
            if (spare.Count < MostSpare && collider && filter.sharedMesh)
            {
                // Without its shape and inactive: nothing meets it, and its mesh holds no data until it serves again.
                collider.sharedMesh = null;
                filter.sharedMesh.Clear();
                if (triangleCells.TryGetValue(collider, out var owners)) owners.Clear();
                filter.gameObject.SetActive(false);
                spare.Push(filter);
                return;
            }
            if (collider) triangleCells.Remove(collider);
            if (filter.sharedMesh) Destroy(filter.sharedMesh);
            Destroy(filter.gameObject);
        }

        /// <summary>Unloaded chunk objects with their mesh, kept for the next chunks (walking swaps a few all the time).</summary>
        private const int MostSpare = 96;
        private readonly Stack<MeshFilter> spare = new Stack<MeshFilter>(MostSpare);

        private MeshFilter TakeSpare()
        {
            while (spare.Count > 0)
            {
                var filter = spare.Pop();
                if (!filter || !filter.sharedMesh) continue;
                filter.gameObject.SetActive(true);
                return filter;
            }
            return null;
        }

        /// <summary>
        /// Ray against the voxel data instead of colliders (planet-local metres): works for every chunk, streamed or not,
        /// and respects mined cells. Steps 0.2 m; the hit is the boundary of the first solid cell, the normal the smooth
        /// density gradient used by the mesher.
        /// </summary>
        public bool TryVoxelRay(Vector3 localOrigin, Vector3 localDirection, float maxDistance, out Vector3 localPoint,
            out Vector3 localNormal, out Vector3Int cell)
        {
            Vector3 d = localDirection.normalized;
            const float step = .2f;
            Vector3Int last = new Vector3Int(int.MinValue, 0, 0);
            for (float t = 0; t <= maxDistance; t += step)
            {
                Vector3 p = localOrigin + d * t;
                var c = Vector3Int.FloorToInt(p / CellSize);
                if (c == last) continue;
                last = c;
                if (!Data.IsSolid(c)) continue;
                cell = c;
                localPoint = p - d * (step * .5f);
                localNormal = Data.SurfaceNormal(Vector3Int.RoundToInt(localPoint));
                if (Vector3.Dot(localNormal, -d) < 0) localNormal = -d;
                return true;
            }
            localPoint = localNormal = default;
            cell = default;
            return false;
        }

        /// <summary>Ground below a planet-local direction (from just above the highest possible surface).</summary>
        public bool TryGround(Vector3 localDirection, out Vector3 localPoint, out Vector3 localNormal, out Vector3Int cell)
        {
            Vector3 n = localDirection.normalized;
            float top = Earth.SurfaceRadius(n) + 4;
            return TryVoxelRay(n * top, -n, 24, out localPoint, out localNormal, out cell);
        }

        /// <summary>True if a chunk currently has a mesh (tests, diagnostics).</summary>
        public bool HasChunkMesh(Vector3Int key) => chunks.ContainsKey(key);

        /// <summary>Visits every current chunk mesh (visual layers that start after the first meshing).</summary>
        public void ForEachChunkMesh(System.Action<Vector3Int, Mesh> visit)
        {
            foreach (var pair in chunks) if (pair.Value && pair.Value.sharedMesh) visit(pair.Key, pair.Value.sharedMesh);
        }

        private void OnDestroy()
        {
            if (Earth != null)
                for (int i = 3; i < terrainMaterials.Length; i++) Destroy(terrainMaterials[i]);
            foreach (var filter in chunks.Values)
                if (filter != null && filter.sharedMesh != null) Destroy(filter.sharedMesh);
            foreach (var filter in spare)
                if (filter != null && filter.sharedMesh != null) Destroy(filter.sharedMesh);
            foreach (var next in staged.Values)
            {
                next.Finish();
                Destroy(next.Mesh);
            }
            foreach (var next in stagedPool) Destroy(next.Mesh);
        }
    }
}
