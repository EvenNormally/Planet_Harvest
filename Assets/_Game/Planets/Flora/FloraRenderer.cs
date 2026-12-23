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
    /// copied as blocks, only those on a limit are split plant by plant. Before the limit of a level a plant is in the arrays
    /// of both levels and the shader hands over by size: one copy is whole, the other grows or shrinks inside it. Every variant
    /// has its own mesh at every level, so a plant stays the same plant (<see cref="FloraSight.Lod"/>). No pixel is clipped for
    /// that, it would cost every plant its early depth test. The outer limits follow the height of the eye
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
        public const float TreeNear = FloraSight.TreeNear, TreeMiddle = FloraSight.TreeMiddle, TreeFar = 160,
            UnderNear = FloraSight.UnderNear, UnderMiddle = FloraSight.UnderMiddle, UnderFar = 45;
        /// <summary>Milliseconds per frame for generating new sectors (at least one per frame while some are missing).</summary>
        public const double BudgetMs = 1.0;
        /// <summary>Budget while most of the surroundings are missing (start of the game, teleport).</summary>
        public const double ArrivalBudgetMs = 4;
        private const int ArrivalSectors = 40;
        private const float StreamMargin = 26, ScanInterval = .25f, ScanStep = 4;
        /// <summary>Metres over which a tree or a bush grows out of the ground before its own limit.</summary>
        private const float TreeBand = 14, UnderBand = 6;
        /// <summary>Meshes per species: 3 levels and 2 shadow levels with up to six shapes.</summary>
        private const int Levels = FloraSight.DetailLevels, Slots = Levels * FloraField.Variants, ShadowLevel = FloraSight.SeenLevels,
            MaxPerCall = 1023;
        private static readonly Rings TreeRings = new Rings(true), UnderRings = new Rings(false),
            TreeSquares = TreeRings.Squared(), UnderSquares = UnderRings.Squared();
        /// <summary>Distances up to which a tree is in the array of the close shadows, from and up to which in that of the wide ones.</summary>
        private static readonly float ShadowCloseEnd = Reach(true, ShadowLevel).y, ShadowWideStart = Reach(true, ShadowLevel + 1).x,
            ShadowEnd = Reach(true, ShadowLevel + 1).y;

        /// <summary>Where a level is drawn, wider than in the shader by the way the eye may go before the next sorting.</summary>
        private static Vector2 Reach(bool tree, int level) => FloraSight.LodReach(tree, level, FloraHold.EyeSlack);

        /// <summary>
        /// The way out from the eye: near mesh up to MiddleStart, both up to NearEnd, middle mesh up to FarStart, both up to
        /// MiddleEnd, then the far mesh.
        /// </summary>
        private readonly struct Rings
        {
            public readonly float MiddleStart, NearEnd, FarStart, MiddleEnd;

            public Rings(bool tree) : this(Reach(tree, 1).x, Reach(tree, 0).y, Reach(tree, 2).x, Reach(tree, 1).y) { }

            private Rings(float middleStart, float nearEnd, float farStart, float middleEnd)
            {
                MiddleStart = middleStart;
                NearEnd = nearEnd;
                FarStart = farStart;
                MiddleEnd = middleEnd;
            }

            public Rings Squared() => new Rings(MiddleStart * MiddleStart, NearEnd * NearEnd, FarStart * FarStart, MiddleEnd * MiddleEnd);

            /// <summary>The only level at which everything between two distances is drawn, or -1.</summary>
            public int Only(float least, float most) =>
                most <= MiddleStart ? 0 : least >= MiddleEnd ? 2 : least >= NearEnd && most <= FarStart ? 1 : -1;
        }

        private sealed class Batch
        {
            public Mesh Mesh;
            /// <summary>Submeshes of the mesh.</summary>
            public int Parts;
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

            /// <summary>Takes in one instance: a ball at its foot and one at its top. Plain numbers, it runs for every split plant.</summary>
            public void Include(in Matrix4x4 pose)
            {
                float side = Side * Mathf.Sqrt(pose.m01 * pose.m01 + pose.m11 * pose.m11 + pose.m21 * pose.m21) + 1;
                Stretch(pose.m03 + pose.m01 * Bottom, pose.m03 + pose.m01 * Top, side, ref Low.x, ref High.x);
                Stretch(pose.m13 + pose.m11 * Bottom, pose.m13 + pose.m11 * Top, side, ref Low.y, ref High.y);
                Stretch(pose.m23 + pose.m21 * Bottom, pose.m23 + pose.m21 * Top, side, ref Low.z, ref High.z);
            }

            private static void Stretch(float a, float b, float side, ref float low, ref float high)
            {
                float least = (a < b ? a : b) - side, most = (a < b ? b : a) + side;
                if (least < low) low = least;
                if (most > high) high = most;
            }
        }

        private FloraWorld world;
        private VoxelPlanet planet;
        private Camera view;
        private Material material;
        private FloraCatalog.Entry[] entries;
        private readonly Batch[] batches = new Batch[FloraField.SpeciesCount * Slots];
        /// <summary>Filled batches: what is seen, and what only casts shadows (independent of the view direction).</summary>
        private readonly List<int> usedSeen = new List<int>(512), usedShadow = new List<int>(256);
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
        /// <summary>Shader values per level: trees, then undergrowth (which has no shadow levels).</summary>
        private readonly MaterialPropertyBlock[] blocks = new MaterialPropertyBlock[2 * Levels];
        /// <summary>Plants and shadows that are in the arrays of two levels, counted with the sorting.</summary>
        private int blendedSeen, blendedShadows;
        private Vector3 scannedAt = Vector3.one * float.MaxValue;
        private float nextScan;
        private static readonly int FadeId = Shader.PropertyToID("_Fade"), FlexId = Shader.PropertyToID("_Flex"),
            LodId = Shader.PropertyToID("_Lod"), FarId = Shader.PropertyToID("_PH_FloraFar");
        private static readonly Unity.Profiling.ProfilerMarker StreamMarker = new Unity.Profiling.ProfilerMarker("PH.Flora.Stream");
        private static readonly Unity.Profiling.ProfilerMarker DrawMarker = new Unity.Profiling.ProfilerMarker("PH.Flora.Draw");

        /// <summary>
        /// Plants, plants that cast shadows and draw calls of the last frame, sectors still to come. A plant between two levels
        /// counts once, so the numbers compare with those from before the bands; its second instance is in
        /// <see cref="BlendedPlants"/> or <see cref="BlendedShadows"/>.
        /// </summary>
        public int DrawnPlants { get; private set; }
        public int DrawnShadows { get; private set; }
        /// <summary>Additional instances of the last frame: plants that were drawn at two levels.</summary>
        public int BlendedPlants => blendedSeen;
        public int BlendedShadows => blendedShadows;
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
        /// thinning, no change of level, so a plant close by is always whole. The forest itself gets
        /// <see cref="FloraSight.Fade"/> and <see cref="FloraSight.Lod"/>.
        /// </summary>
        public static MaterialPropertyBlock Properties(bool tree)
        {
            var block = new MaterialPropertyBlock();
            block.SetVector(FadeId, tree ? new Vector4(TreeFar - 18, TreeFar - 2, 0, 0) : new Vector4(UnderFar - 10, UnderFar - 1, 0, 0));
            // x = gives way to the viewer, y = sway in the wind, z = strength of the individual shape.
            block.SetVector(FlexId, tree ? new Vector4(0, .55f, 1, 0) : new Vector4(1, 1, 1, 0));
            block.SetVector(LodId, Vector4.zero);
            return block;
        }

        private static int BlockOf(bool tree, int level) => tree ? level : Levels + level;

        public void Initialize(FloraWorld owner, VoxelPlanet ground, Camera camera)
        {
            world = owner;
            planet = ground;
            view = camera;
            for (int kind = 0; kind < 2; kind++)
            for (int level = 0; level < (kind == 0 ? Levels : ShadowLevel); level++)
            {
                var block = blocks[BlockOf(kind == 0, level)] = Properties(kind == 0);
                block.SetVector(LodId, FloraSight.Lod(kind == 0, level));
            }
            var catalog = owner.Catalog;
            if (!catalog || !catalog.IsReady) return;
            material = catalog.Material;
            entries = new FloraCatalog.Entry[FloraField.SpeciesCount];
            for (int s = 0; s < entries.Length; s++)
            {
                var entry = entries[s] = catalog.Find((FloraSpecies)s);
                for (int level = 0; level < 3; level++) shapes[s * 3 + level] = Mathf.Max(1, entry?.Shapes(level) ?? 1);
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
            Vector4 treeFade = FloraSight.Fade(toldTrees, TreeBand), underFade = FloraSight.Fade(toldUnder, UnderBand);
            for (int level = 0; level < Levels; level++) blocks[BlockOf(true, level)].SetVector(FadeId, treeFade);
            for (int level = 0; level < ShadowLevel; level++) blocks[BlockOf(false, level)].SetVector(FadeId, underFade);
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
            DrawnPlants -= blendedSeen;
            DrawnShadows -= blendedShadows;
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
            blendedSeen = 0;
            if (shadows)
            {
                Clear(usedShadow);
                blendedShadows = 0;
            }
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
                bool shaded = least < ShadowEnd, seen = !camera || Sees(sector.Centre, sector.Reach + FloraHold.EdgeSlack(distance + sector.Reach));
                if (!seen && !shaded) continue;
                if (sector.Recheck) sector.Refresh(planet, world.State);
                if (sector.Stale) sector.Build(planet.transform, farScale);
                drawn.Add(sector);
                int treeLevel = TreeRings.Only(least, most), underLevel = UnderRings.Only(least, most);
                for (int r = 0; r < sector.Runs.Count; r++)
                {
                    var run = sector.Runs[r];
                    bool tree = r < sector.TreeRuns;
                    if (!tree && (least > under.Sorted || !seen)) break;
                    if (seen) Sort(sector, run, tree, eye, tree ? treeLevel : underLevel, most);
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

        /// <param name="level">The only level the sector is drawn at, or -1.</param>
        /// <param name="most">Distance of the farthest foot of the sector.</param>
        private void Sort(FloraSector sector, in FloraSector.Run run, bool tree, Vector3 eye, int level, float most)
        {
            float limit = tree ? trees.Sorted : under.Sorted, thin = limit * FloraSight.ThinFrom;
            if (level >= 0)
            {
                // Thinning starts beyond the last band (96 m for trees, 27 m for undergrowth at the smallest limits), so it only
                // ever concerns the far meshes (FloraSightTests.ThinningStartsBeyondTheMiddleLevel).
                if (level == 2 && most > thin)
                {
                    Thin(sector, run, eye, limit);
                    return;
                }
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
            thin *= thin;
            var rings = tree ? TreeSquares : UnderSquares;
            Matrix4x4[] poses = sector.Near, distant = sector.Far;
            for (int i = run.Start; i < run.Start + run.Count; i++)
            {
                float x = poses[i].m03 - eye.x, y = poses[i].m13 - eye.y, z = poses[i].m23 - eye.z, square = x * x + y * y + z * z;
                if (square >= rings.MiddleEnd)
                {
                    if (square < thin || !Gone(distant[i], square, limit)) Add(c ??= Target(run.Species, run.Variant, 2), distant, i);
                    continue;
                }
                int times = 0;
                if (square < rings.NearEnd) times += Add(a ??= Target(run.Species, run.Variant, 0), poses, i);
                if (square >= rings.MiddleStart) times += Add(b ??= Target(run.Species, run.Variant, 1), poses, i);
                if (square >= rings.FarStart) times += Add(c ??= Target(run.Species, run.Variant, 2), distant, i);
                if (times > 1) blendedSeen++;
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
            Matrix4x4[] poses = sector.Near, distant = sector.Far;
            for (int i = run.Start; i < run.Start + run.Count; i++)
            {
                float x = poses[i].m03 - eye.x, y = poses[i].m13 - eye.y, z = poses[i].m23 - eye.z, square = x * x + y * y + z * z;
                if (square >= ShadowEnd * ShadowEnd) continue;
                int times = 0;
                if (square < ShadowCloseEnd * ShadowCloseEnd) times += Add(close ??= Target(run.Species, run.Variant, ShadowLevel), poses, i);
                if (square >= ShadowWideStart * ShadowWideStart) times += Add(wide ??= Target(run.Species, run.Variant, ShadowLevel + 1), distant, i);
                if (times > 1) blendedShadows++;
            }
        }

        /// <summary>Copies one plant into an array; returns the number of copies (0 if the species has no mesh).</summary>
        private static int Add(Batch batch, Matrix4x4[] poses, int index)
        {
            if (batch == null) return 0;
            if (batch.Count == batch.Poses.Length) Grow(batch, 1);
            ref readonly var pose = ref poses[index];
            batch.Poses[batch.Count++] = pose;
            batch.Include(pose);
            return 1;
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
                    Mesh = source, Parts = source.subMeshCount, Bottom = Mathf.Min(0, body.min.y) * 1.15f, Top = top, Side = wide * 1.8f + top * .27f + .4f,
                };
                batch.Clear();
            }
            // Every caller adds at least one instance right away, so an empty batch is not listed yet.
            if (batch.Count == 0) (level < ShadowLevel ? usedSeen : usedShadow).Add(key);
            return batch;
        }

        private void Flush(List<int> used, Camera camera)
        {
            var parameters = new RenderParams(material) { receiveShadows = true, camera = camera };
            for (int u = 0; u < used.Count; u++)
            {
                int key = used[u], species = key / Slots, level = key % Slots / FloraField.Variants;
                var batch = batches[key];
                if (batch.Count == 0) continue;
                bool shadow = level >= ShadowLevel;
                var bounds = new Bounds();
                bounds.SetMinMax(batch.Low, batch.High);
                parameters.matProps = blocks[BlockOf(FloraSector.IsTree(species), level)];
                parameters.shadowCastingMode = shadow ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.Off;
                // The box of the instances, not of the eye: Unity drops the batch from every shadow cascade it does not reach.
                parameters.worldBounds = bounds;
                for (int part = 0; part < batch.Parts; part++)
                    for (int start = 0; start < batch.Count; start += MaxPerCall)
                    {
                        Graphics.RenderMeshInstanced(parameters, batch.Mesh, part, batch.Poses, Mathf.Min(MaxPerCall, batch.Count - start), start);
                        DrawCalls++;
                    }
                if (shadow) DrawnShadows += batch.Count;
                else DrawnPlants += batch.Count;
            }
        }

        /// <summary>
        /// Levels whose arrays held a standing plant in the last picture (bit 0 near, 1 middle, 2 far; 0 = not drawn) and
        /// whether all of them use the mesh of its variant. Searches every instance of the species: for tests, not per frame.
        /// </summary>
        public int LevelsOf(in PlantInfo plant, out bool ownShape)
        {
            ownShape = true;
            if (!Ready) return 0;
            int levels = 0;
            Vector3 foot = planet.transform.TransformPoint(plant.Position);
            for (int level = 0; level < ShadowLevel; level++)
            for (int shape = 0; shape < FloraField.Variants; shape++)
            {
                var batch = batches[plant.Species * Slots + level * FloraField.Variants + shape];
                if (batch == null) continue;
                for (int i = 0; i < batch.Count; i++)
                {
                    ref readonly var pose = ref batch.Poses[i];
                    if ((new Vector3(pose.m03, pose.m13, pose.m23) - foot).sqrMagnitude > 1e-4f) continue;
                    levels |= 1 << level;
                    ownShape &= batch.Mesh == entries[plant.Species].MeshOf(plant.Variant, level);
                }
            }
            return levels;
        }
    }
}
