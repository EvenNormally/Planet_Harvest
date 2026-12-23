using System.Collections.Generic;
using PlanetHarvest.Voxel;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetHarvest.Planets.Flora
{
    /// <summary>
    /// Draws the vegetation round the camera with <see cref="Graphics.RenderMeshInstanced"/>: sectors stream in within a time
    /// budget, the sectors in the picture are sorted into three levels of detail and copied into one array per mesh. The
    /// arrays stay as they are until the eye, the view or a sector changes (<see cref="FloraHold"/>). Whole sectors are
    /// copied as blocks, only those on a limit are split plant by plant. The outer limits follow the height of the eye
    /// (<see cref="FloraSight"/>); before them the plants thin out, each at a limit of its own, and those beyond it are left
    /// out of the arrays. Shadows come from the simpler meshes and only close by. Beyond <see cref="TreeLimit"/> the ground
    /// colour carries the forest. No allocation per frame once the arrays have grown.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public sealed class FloraRenderer : MonoBehaviour
    {
        /// <summary>
        /// Limits of the three levels in metres: trees and undergrowth. The far ones are the smallest; the limits in force are
        /// <see cref="TreeLimit"/> and <see cref="UnderLimit"/>.
        /// </summary>
        public const float TreeNear = 35, TreeMiddle = 80, TreeFar = 160, UnderNear = 12, UnderMiddle = 25, UnderFar = 45;
        /// <summary>Trees cast shadows this far, close ones from their middle mesh, the rest from the far mesh.</summary>
        public const float ShadowFar = 42, ShadowNear = 16;
        /// <summary>Milliseconds per frame for generating new sectors (at least one per frame while some are missing).</summary>
        public const double BudgetMs = 1.0;
        /// <summary>Budget while most of the surroundings are missing (start of the game, teleport).</summary>
        public const double ArrivalBudgetMs = 4;
        private const int ArrivalSectors = 40;
        private const float StreamMargin = 26, ScanInterval = .25f, ScanStep = 4;
        /// <summary>Metres over which a tree or a bush grows out of the ground before its own limit.</summary>
        private const float TreeBand = 14, UnderBand = 6;
        /// <summary>Undergrowth of the middle level shares this many shapes (fewer draw calls, invisible in the thicket).</summary>
        private const int UnderMiddleShapes = 3;
        /// <summary>Meshes per species: 3 levels and 2 shadow levels with up to six shapes.</summary>
        private const int Levels = 5, Slots = Levels * FloraField.Variants, ShadowLevel = 3, MaxPerCall = 1023;

        private sealed class Batch
        {
            public Mesh Mesh;
            public Matrix4x4[] Poses = new Matrix4x4[64];
            public int Count;
            /// <summary>World box round everything the instances draw (own shape, wind and lean included).</summary>
            public Vector3 Low, High;
            /// <summary>Size of the mesh for that box: lowest and highest point, reach beside the axis (unscaled metres).</summary>
            public float Bottom, Top, Side;

            public void Clear()
            {
                Count = 0;
                Low = Vector3.positiveInfinity;
                High = Vector3.negativeInfinity;
            }

            public void Include(Vector3 point, float radius)
            {
                var reach = new Vector3(radius, radius, radius);
                Low = Vector3.Min(Low, point - reach);
                High = Vector3.Max(High, point + reach);
            }
        }

        private FloraWorld world;
        private VoxelPlanet planet;
        private Camera view;
        private Material material;
        private FloraCatalog.Entry[] entries;
        private readonly Batch[] batches = new Batch[FloraField.SpeciesCount * Slots];
        /// <summary>Filled batches: what is seen, and what only casts shadows (independent of the view direction).</summary>
        private readonly List<int> usedSeen = new List<int>(256), usedShadow = new List<int>(128);
        /// <summary>Sectors the batches were sorted from, and those of them that contributed.</summary>
        private readonly List<FloraSector> sortedFrom = new List<FloraSector>(256), drawn = new List<FloraSector>(256);
        private bool sorted;
        private Vector3 sortedEye;
        private Quaternion sortedTurn;
        private Matrix4x4 sortedLens;
        private float sortedTrees, sortedUnder;
        private FloraLimit trees = new FloraLimit(TreeFar), under = new FloraLimit(UnderFar);
        /// <summary>The limits were set from an eye once; what the shaders were told last.</summary>
        private bool limited;
        private float toldTrees = -1, toldUnder = -1;
        private readonly int[] shapes = new int[FloraField.SpeciesCount * 3];
        private readonly float[] farScale = new float[FloraField.SpeciesCount * FloraField.Variants];
        private readonly List<int> pending = new List<int>(256);
        private readonly List<FloraSector> near = new List<FloraSector>(256);
        private readonly Plane[] sight = new Plane[6];
        private readonly System.Diagnostics.Stopwatch clock = new System.Diagnostics.Stopwatch();
        private MaterialPropertyBlock treeBlock, underBlock;
        private Vector3 scannedAt = Vector3.one * float.MaxValue;
        private float nextScan;
        private static readonly int FadeId = Shader.PropertyToID("_Fade"), FlexId = Shader.PropertyToID("_Flex"),
            FarId = Shader.PropertyToID("_PH_FloraFar");
        private static readonly Unity.Profiling.ProfilerMarker StreamMarker = new Unity.Profiling.ProfilerMarker("PH.Flora.Stream");
        private static readonly Unity.Profiling.ProfilerMarker DrawMarker = new Unity.Profiling.ProfilerMarker("PH.Flora.Draw");

        /// <summary>Instances and draw calls of the last frame (without shadow instances), sectors still to come.</summary>
        public int DrawnPlants { get; private set; }
        public int DrawnShadows { get; private set; }
        public int DrawCalls { get; private set; }
        public int PendingSectors => pending.Count;
        /// <summary>Drawing limits in force (metres): no tree and no undergrowth is drawn farther away.</summary>
        public float TreeLimit => trees.Sorted;
        public float UnderLimit => under.Sorted;
        /// <summary>Main-thread milliseconds of the last frame (streaming and drawing).</summary>
        public double LastFrameMs { get; private set; }

        // A headless host has no instancing. Read lazily: Unity APIs are not allowed in field initialisers.
        private static int canDraw = -1;
        private static bool CanDraw => canDraw >= 0 ? canDraw == 1 : (canDraw = SystemInfo.supportsInstancing &&
            SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null ? 1 : 0) == 1;

        /// <summary>
        /// Fade distances and flexibility of trees or undergrowth for a single plant (falling ones): the smallest limit and no
        /// thinning, so a plant close by is always whole. The forest itself gets <see cref="FloraSight.Fade"/>.
        /// </summary>
        public static MaterialPropertyBlock Properties(bool tree)
        {
            var block = new MaterialPropertyBlock();
            block.SetVector(FadeId, tree ? new Vector4(TreeFar - 18, TreeFar - 2, 0, 0) : new Vector4(UnderFar - 10, UnderFar - 1, 0, 0));
            // x = gives way to the viewer, y = sway in the wind, z = strength of the individual shape.
            block.SetVector(FlexId, tree ? new Vector4(0, .55f, 1, 0) : new Vector4(1, 1, 1, 0));
            return block;
        }

        public void Initialize(FloraWorld owner, VoxelPlanet ground, Camera camera)
        {
            world = owner;
            planet = ground;
            view = camera;
            treeBlock = Properties(true);
            underBlock = Properties(false);
            var catalog = owner.Catalog;
            if (!catalog || !catalog.IsReady) return;
            material = catalog.Material;
            entries = new FloraCatalog.Entry[FloraField.SpeciesCount];
            for (int s = 0; s < entries.Length; s++)
            {
                var entry = entries[s] = catalog.Find((FloraSpecies)s);
                for (int level = 0; level < 3; level++) shapes[s * 3 + level] = Mathf.Max(1, entry?.Shapes(level) ?? 1);
                if (!FloraSector.IsTree(s)) shapes[s * 3 + 1] = Mathf.Min(UnderMiddleShapes, shapes[s * 3 + 1]);
                for (int v = 0; v < FloraField.Variants; v++)
                {
                    var far = entry?.MeshOf(v, 2);
                    farScale[s * FloraField.Variants + v] = far && far.bounds.max.y > .1f
                        ? Mathf.Clamp(entry.Traits.HeightOf(v) / far.bounds.max.y, .6f, 1.6f) : 1;
                }
            }
        }

        private void LateUpdate()
        {
            if (!CanDraw || !view || !Ready) return;
            clock.Restart();
            Vector3 eye = view.transform.position;
            using (StreamMarker.Auto())
            {
                Scan(eye, false);
                // Real time: the limits also settle while a menu stops the game. A hitch must not become a jump.
                float seconds = Mathf.Min(Time.unscaledDeltaTime, .1f);
                trees.Glide(seconds);
                under.Glide(seconds);
                TellLimits();
                double budget = pending.Count > ArrivalSectors ? ArrivalBudgetMs : BudgetMs;
                while (pending.Count > 0)
                {
                    LoadNearest(eye);
                    if (clock.Elapsed.TotalMilliseconds > budget) break;
                }
            }
            using (DrawMarker.Auto()) Draw(eye, view);
            LastFrameMs = clock.Elapsed.TotalMilliseconds;
        }

        private bool Ready => world && planet && material && world.Map != null;

        // Without the forest the ground falls back to its fixed canopy distances.
        private void OnDisable()
        {
            if (toldTrees < 0) return;
            toldTrees = toldUnder = -1;
            Shader.SetGlobalVector(FarId, Vector4.zero);
        }

        /// <summary>Limits for the height of an eye (planet-local, <paramref name="height"/> = its distance from the centre).</summary>
        private void SetLimits(Vector3 local, float height, bool now)
        {
            var ground = world.Map.Ground;
            float above = height < 1 ? 0 : FloraSight.EyeHeight(height, ground.SurfaceRadius(local / height), ground.Radius);
            now |= !limited;
            limited = true;
            trees.Want(FloraSight.Trees(ground.Radius, above), now);
            under.Want(FloraSight.Undergrowth(ground.Radius, above), now);
            TellLimits();
        }

        /// <summary>
        /// Hands changed limits to the plants and to the terrain (global _PH_FloraFar: x = limit of the trees, y = of the
        /// undergrowth, z = distance from which the trees thin out; the canopy colour of EarthTerrain.shader takes over there).
        /// </summary>
        private void TellLimits()
        {
            if (trees.Shown == toldTrees && under.Shown == toldUnder) return;
            toldTrees = trees.Shown;
            toldUnder = under.Shown;
            treeBlock.SetVector(FadeId, FloraSight.Fade(toldTrees, TreeBand));
            underBlock.SetVector(FadeId, FloraSight.Fade(toldUnder, UnderBand));
            Shader.SetGlobalVector(FarId, new Vector4(toldTrees, toldUnder, toldTrees * FloraSight.ThinFrom, 0));
        }

        /// <summary>Loads everything in range and draws it for one position right now (shots with their own camera).</summary>
        public void DrawFor(Vector3 eye)
        {
            if (!CanDraw || !Ready) return;
            LoadAll(eye);
            Draw(eye, null);
        }

        /// <summary>Generates every missing sector round a position now (start of the game, shots, tests).</summary>
        public void LoadAll(Vector3 eye)
        {
            if (!Ready) return;
            Scan(eye, true);
            while (pending.Count > 0) LoadNearest(eye);
        }

        /// <summary>Lists the sectors in range (loaded and missing) a few times per second or after a few metres.</summary>
        private void Scan(Vector3 eye, bool now)
        {
            if (!now && Time.unscaledTime < nextScan && (eye - scannedAt).sqrMagnitude < ScanStep * ScanStep) return;
            nextScan = Time.unscaledTime + ScanInterval;
            scannedAt = eye;
            pending.Clear();
            near.Clear();
            var map = world.Map;
            Vector3 local = transform.InverseTransformPoint(eye);
            float height = local.magnitude, radius = map.Ground.Radius;
            SetLimits(local, height, now);
            // Direction test over all sectors (about two thousand): chord on the mean sphere against the range.
            float reach = trees.Sorted + StreamMargin;
            if (height < 1 || height > map.Ground.Extent + reach) return;
            Vector3 up = local / height;
            float limit = reach / radius;
            float least = 1 - limit * limit * .5f;
            for (int s = 0; s < map.SectorCount; s++)
            {
                if (Vector3.Dot(map.Centre(s), up) < least) continue;
                if (world.TryLoaded(s, out var sector))
                {
                    sector.LastUsed = Time.unscaledTime;
                    near.Add(sector);
                }
                else pending.Add(s);
            }
        }

        private void LoadNearest(Vector3 eye)
        {
            Vector3 up = transform.InverseTransformPoint(eye).normalized;
            int best = 0;
            float closest = -2;
            for (int i = 0; i < pending.Count; i++)
            {
                float dot = Vector3.Dot(world.Map.Centre(pending[i]), up);
                if (dot <= closest) continue;
                closest = dot;
                best = i;
            }
            int id = pending[best];
            pending[best] = pending[pending.Count - 1];
            pending.RemoveAt(pending.Count - 1);
            // Collision or a query may have loaded it since the scan.
            near.Add(world.Load(id));
        }

        // ------------------------------------------------------------------ drawing

        private void Draw(Vector3 eye, Camera camera)
        {
            // A drawing without a camera (shots) takes everything round the eye and leaves nothing for the next frame.
            bool here = sorted && camera && FloraHold.EyeHolds(sortedEye, eye) && sortedTrees == trees.Sorted &&
                sortedUnder == under.Sorted && SectorsUnchanged();
            if (!here || !FloraHold.TurnHolds(sortedTurn, camera.transform.rotation) || camera.projectionMatrix != sortedLens)
                Gather(here ? sortedEye : eye, camera, !here);
            sorted = camera;
            DrawnPlants = DrawnShadows = DrawCalls = 0;
            Flush(usedSeen, camera);
            Flush(usedShadow, camera);
        }

        /// <summary>The same sectors are loaded, and in none that is drawn a plant fell or came back.</summary>
        private bool SectorsUnchanged()
        {
            if (near.Count != sortedFrom.Count) return false;
            for (int i = 0; i < near.Count; i++) if (!ReferenceEquals(near[i], sortedFrom[i])) return false;
            for (int i = 0; i < drawn.Count; i++) if (drawn[i].Recheck || drawn[i].Stale) return false;
            return true;
        }

        /// <summary>
        /// Sorts the sectors into the batches. <paramref name="shadows"/> false: only the view turned, the eye is the one of
        /// the last sorting and the shadow batches stay.
        /// </summary>
        private void Gather(Vector3 eye, Camera camera, bool shadows)
        {
            Clear(usedSeen);
            if (shadows) Clear(usedShadow);
            sortedFrom.Clear();
            sortedFrom.AddRange(near);
            drawn.Clear();
            sortedEye = eye;
            sortedTrees = trees.Sorted;
            sortedUnder = under.Sorted;
            if (camera)
            {
                sortedTurn = camera.transform.rotation;
                sortedLens = camera.projectionMatrix;
                GeometryUtility.CalculateFrustumPlanes(camera, sight);
            }
            for (int i = 0; i < near.Count; i++)
            {
                var sector = near[i];
                if (sector.Plants.Count == 0) continue;
                Vector3 to = sector.Centre - eye;
                float distance = to.magnitude, least = Mathf.Max(0, distance - sector.FootReach), most = distance + sector.FootReach;
                if (least > trees.Sorted) continue;
                bool shaded = least < ShadowFar, seen = !camera || Sees(sector.Centre, sector.Reach + FloraHold.EdgeSlack(distance + sector.Reach));
                if (!seen && !shaded) continue;
                if (sector.Recheck) sector.Refresh(planet, world.State);
                if (sector.Stale) sector.Build(planet.transform, farScale);
                drawn.Add(sector);
                for (int r = 0; r < sector.Runs.Count; r++)
                {
                    var run = sector.Runs[r];
                    bool tree = r < sector.TreeRuns;
                    if (!tree && (least > under.Sorted || !seen)) break;
                    if (seen) Sort(sector, run, tree, eye, least, most);
                    if (tree && shaded && shadows) Shade(sector, run, eye);
                }
            }
        }

        private void Clear(List<int> used)
        {
            for (int i = 0; i < used.Count; i++) batches[used[i]].Clear();
            used.Clear();
        }

        /// <summary>A sphere is at least partly between the four side planes of the picture.</summary>
        private bool Sees(Vector3 centre, float radius)
        {
            for (int p = 0; p < 4; p++) if (sight[p].GetDistanceToPoint(centre) < -radius) return false;
            return true;
        }

        private int LevelAt(bool tree, float distance) => tree
            ? distance < TreeNear ? 0 : distance < TreeMiddle ? 1 : distance < trees.Sorted ? 2 : 3
            : distance < UnderNear ? 0 : distance < UnderMiddle ? 1 : distance < under.Sorted ? 2 : 3;

        private void Sort(FloraSector sector, in FloraSector.Run run, bool tree, Vector3 eye, float least, float most)
        {
            int level = LevelAt(tree, least);
            if (level > 2) return;
            // Thinning starts beyond the middle level, so it only ever concerns the far meshes.
            float limit = tree ? trees.Sorted : under.Sorted, thin = limit * FloraSight.ThinFrom;
            if (level == 2 && most > thin)
            {
                Thin(sector, run, eye, limit);
                return;
            }
            if (level == LevelAt(tree, most))
            {
                var whole = Target(run.Species, run.Variant, level);
                if (whole == null) return;
                Grow(whole, run.Count);
                System.Array.Copy(level == 2 ? sector.Far : sector.Near, run.Start, whole.Poses, whole.Count, run.Count);
                whole.Count += run.Count;
                // The crowns of a sector lie within its reach; the own shape adds up to an eighth, wind and lean a little.
                whole.Include(sector.Centre, sector.Reach * 1.15f + 3);
                return;
            }
            Batch a = null, b = null, c = null;
            float first = tree ? TreeNear : UnderNear, second = tree ? TreeMiddle : UnderMiddle;
            first *= first; second *= second; thin *= thin;
            var poses = sector.Near;
            for (int i = run.Start; i < run.Start + run.Count; i++)
            {
                float x = poses[i].m03 - eye.x, y = poses[i].m13 - eye.y, z = poses[i].m23 - eye.z, square = x * x + y * y + z * z;
                if (square >= thin && Gone(sector.Far[i], square, limit)) continue;
                if (square < first) Add(a ??= Target(run.Species, run.Variant, 0), poses, i);
                else if (square < second) Add(b ??= Target(run.Species, run.Variant, 1), poses, i);
                else Add(c ??= Target(run.Species, run.Variant, 2), sector.Far, i);
            }
        }

        /// <summary>
        /// A run whose plants all have the far mesh, partly in the thinning: copies those that are not beyond their own limit.
        /// Undrawn they save the copy and the vertex work, about a third of everything within the limit.
        /// </summary>
        private void Thin(FloraSector sector, in FloraSector.Run run, Vector3 eye, float limit)
        {
            Batch batch = null;
            var poses = sector.Far;
            float thin = limit * FloraSight.ThinFrom;
            thin *= thin;
            for (int i = run.Start; i < run.Start + run.Count; i++)
            {
                ref readonly var pose = ref poses[i];
                float x = pose.m03 - eye.x, y = pose.m13 - eye.y, z = pose.m23 - eye.z, square = x * x + y * y + z * z;
                if (square >= thin && Gone(pose, square, limit)) continue;
                if (batch == null)
                {
                    batch = Target(run.Species, run.Variant, 2);
                    if (batch == null) return;
                    Grow(batch, run.Count);
                    batch.Include(sector.Centre, sector.Reach * 1.15f + 3);
                }
                batch.Poses[batch.Count++] = pose;
            }
        }

        /// <summary>The plant with this matrix is beyond its own limit (Flora.hlsl has shrunk it to nothing).</summary>
        private static bool Gone(in Matrix4x4 pose, float square, float limit)
        {
            if (square >= limit * limit) return true;
            float size = Mathf.Sqrt(pose.m01 * pose.m01 + pose.m11 * pose.m11 + pose.m21 * pose.m21);
            float own = limit * FloraSight.Share(pose.m03, pose.m13, pose.m23, size);
            return square >= own * own;
        }

        private void Shade(FloraSector sector, in FloraSector.Run run, Vector3 eye)
        {
            Batch close = null, wide = null;
            var poses = sector.Near;
            for (int i = run.Start; i < run.Start + run.Count; i++)
            {
                float x = poses[i].m03 - eye.x, y = poses[i].m13 - eye.y, z = poses[i].m23 - eye.z, square = x * x + y * y + z * z;
                if (square >= ShadowFar * ShadowFar) continue;
                if (square < ShadowNear * ShadowNear) Add(close ??= Target(run.Species, run.Variant, ShadowLevel), poses, i);
                else Add(wide ??= Target(run.Species, run.Variant, ShadowLevel + 1), sector.Far, i);
            }
        }

        private static void Add(Batch batch, Matrix4x4[] poses, int index)
        {
            if (batch == null) return;
            Grow(batch, 1);
            batch.Poses[batch.Count++] = poses[index];
            ref readonly var pose = ref poses[index];
            var foot = new Vector3(pose.m03, pose.m13, pose.m23);
            var axis = new Vector3(pose.m01, pose.m11, pose.m21);
            float side = batch.Side * axis.magnitude + 1;
            batch.Include(foot + axis * batch.Bottom, side);
            batch.Include(foot + axis * batch.Top, side);
        }

        private static void Grow(Batch batch, int more)
        {
            if (batch.Count + more <= batch.Poses.Length) return;
            System.Array.Resize(ref batch.Poses, Mathf.Max(batch.Count + more, batch.Poses.Length * 2));
        }

        /// <summary>The array that collects one mesh; null if the species has no mesh.</summary>
        private Batch Target(int species, int variant, int level)
        {
            int mesh = level < ShadowLevel ? level : level - ShadowLevel + 1;
            int shape = variant % shapes[species * 3 + mesh], key = species * Slots + level * FloraField.Variants + shape;
            var batch = batches[key];
            if (batch == null)
            {
                var source = entries[species]?.MeshOf(shape, mesh);
                if (!source) return null;
                // Room for the own shape of every instance (Flora.hlsl): an eighth taller, a quarter wider, leaning over by
                // up to a quarter of the height.
                Bounds body = source.bounds;
                float wide = Mathf.Max(Mathf.Max(Mathf.Abs(body.min.x), Mathf.Abs(body.max.x)), Mathf.Max(Mathf.Abs(body.min.z), Mathf.Abs(body.max.z)));
                float top = Mathf.Max(0, body.max.y) * 1.15f;
                batches[key] = batch = new Batch
                {
                    Mesh = source, Bottom = Mathf.Min(0, body.min.y) * 1.15f, Top = top, Side = wide * 1.8f + top * .27f + .4f,
                };
                batch.Clear();
            }
            // Every caller adds at least one instance right away, so an empty batch is not listed yet.
            if (batch.Count == 0) (level < ShadowLevel ? usedSeen : usedShadow).Add(key);
            return batch;
        }

        private void Flush(List<int> used, Camera camera)
        {
            for (int u = 0; u < used.Count; u++)
            {
                int key = used[u], species = key / Slots, level = key % Slots / FloraField.Variants;
                var batch = batches[key];
                if (batch.Count == 0) continue;
                bool tree = FloraSector.IsTree(species), shadow = level >= ShadowLevel;
                var bounds = new Bounds();
                bounds.SetMinMax(batch.Low, batch.High);
                var parameters = new RenderParams(material)
                {
                    matProps = tree ? treeBlock : underBlock,
                    shadowCastingMode = shadow ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.Off,
                    receiveShadows = true,
                    // The box of the instances, not of the eye: Unity drops the batch from every shadow cascade it does not reach.
                    worldBounds = bounds,
                    camera = camera,
                };
                for (int part = 0; part < batch.Mesh.subMeshCount; part++)
                    for (int start = 0; start < batch.Count; start += MaxPerCall)
                    {
                        Graphics.RenderMeshInstanced(parameters, batch.Mesh, part, batch.Poses, Mathf.Min(MaxPerCall, batch.Count - start), start);
                        DrawCalls++;
                    }
                if (shadow) DrawnShadows += batch.Count;
                else DrawnPlants += batch.Count;
            }
        }
    }
}
