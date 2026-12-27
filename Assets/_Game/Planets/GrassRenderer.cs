using System.Collections.Generic;
using PlanetHarvest.Voxel;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetHarvest.Planets
{
    /// <summary>
    /// Draws modelled 3D grass on the turf of the terrain chunks near the camera (visual overhaul 2026-12). Clumps come
    /// from <see cref="GrassField"/> for every chunk mesh within <see cref="Radius"/>, regenerated right after a chunk is
    /// remeshed, so grass vanishes in the same frame as the mined ground below it. Two layers: curved 9-blade clumps up to
    /// 16 m and sparse 4-blade clumps up to 36 m, cross-faded in the shader; beyond that the terrain's turf colour carries
    /// the meadow. Instanced (<see cref="Graphics.RenderMeshInstanced"/>), no GameObjects, no shadows cast. Nothing here
    /// is saved or sent: every client derives the same grass from the same terrain.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public sealed class GrassRenderer : MonoBehaviour
    {
        public const float NearRadius = 16;
        /// <summary>Not a constant: film pictures draw the grass farther (#541); the game never changes it.</summary>
        public static float Radius = 36;
        /// <summary>
        /// Chunk generation budget per frame (milliseconds). Chunks changed by mining get more, nearest first, but no longer
        /// all at once: a big cut shows all its chunks in one frame (VoxelPlanet), and the grass follows over a few frames.
        /// </summary>
        public const double BudgetMs = 1.5, EditedBudgetMs = 4;

        private sealed class Batch
        {
            public SurfaceBiome Biome;
            public bool Near;
            public Matrix4x4[] Matrices = new Matrix4x4[64];
            public int Count;
        }

        private sealed class ChunkGrass
        {
            public Mesh Source;
            public bool Dirty = true;
            public bool Edited;
            public Bounds Bounds;
            public readonly List<Batch> Batches = new List<Batch>();
        }

        private VoxelPlanet planet;
        private Camera view;
        private Material material;
        private Mesh nearMesh, farMesh;
        private readonly Dictionary<Vector3Int, ChunkGrass> chunks = new Dictionary<Vector3Int, ChunkGrass>();
        private readonly Dictionary<int, MaterialPropertyBlock> blocks = new Dictionary<int, MaterialPropertyBlock>();
        private readonly List<Vector3> vertices = new List<Vector3>(4096);
        private readonly List<Color> colors = new List<Color>(4096);
        private readonly List<int> triangles = new List<int>(8192);
        private readonly List<GrassClump> clumps = new List<GrassClump>(4096);
        private readonly List<ChunkGrass> work = new List<ChunkGrass>(64);
        private readonly Collider[] overlaps = new Collider[8];
        private System.Func<Vector3, Vector3, bool> excluded;
        private int groundMask;
        private static readonly int PushId = Shader.PropertyToID("_PH_GrassPush");

        public int Clumps { get; private set; }
        public int DrawnClumps { get; private set; }

        public void Initialize(VoxelPlanet owner, Camera camera)
        {
            planet = owner;
            view = camera;
            var shader = Resources.Load<Shader>("Grass");
            material = new Material(shader) { name = "Gras", enableInstancing = true };
            nearMesh = BuildClump("Grasbüschel", 11, 5, .036f, 1);
            farMesh = BuildClump("Grasbüschel fern", 4, 3, .06f, 2);
            groundMask = 1 << 2;
            excluded = Covered;
            planet.ForEachChunkMesh(OnChunkMeshed);
            planet.ChunkMeshed += OnChunkMeshed;
            planet.ChunkUnloaded += OnChunkUnloaded;
            planet.CellMined += OnCellChanged;
            planet.CellRestored += OnCellChanged;
        }

        private void OnDestroy()
        {
            if (planet)
            {
                planet.ChunkMeshed -= OnChunkMeshed;
                planet.ChunkUnloaded -= OnChunkUnloaded;
                planet.CellMined -= OnCellChanged;
                planet.CellRestored -= OnCellChanged;
            }
            if (material) Destroy(material);
            if (nearMesh) Destroy(nearMesh);
            if (farMesh) Destroy(farMesh);
        }

        private void OnChunkMeshed(Vector3Int key, Mesh mesh)
        {
            if (!chunks.TryGetValue(key, out var chunk)) chunks[key] = chunk = new ChunkGrass();
            chunk.Source = mesh;
            // Once per mesh (neither the planet nor the mesh moves afterwards): Generate compares every chunk every frame.
            chunk.Bounds = WorldBounds(mesh);
            chunk.Dirty = true;
        }

        private void OnChunkUnloaded(Vector3Int key) => chunks.Remove(key);

        /// <summary>Mined or restored cells: the chunk's grass is redone first, before the budgeted streaming work.</summary>
        private void OnCellChanged(Vector3Int cell)
        {
            int size = planet.Data.CellsPerChunk;
            var key = VoxelData.ChunkOf(cell, size);
            if (chunks.TryGetValue(key, out var chunk)) chunk.Edited = true;
        }

        /// <summary>Spots covered by buildings, paving, the elevator or machines (static colliders) carry no grass.</summary>
        private bool Covered(Vector3 local, Vector3 up)
        {
            // Reaches 15 cm below the ground point: paving and quays lying flush on the terrain are found too.
            Vector3 world = planet.transform.TransformPoint(local + up * .2f);
            // Quays and buildings share the ground layer with the terrain (placement probes): only the terrain chunks
            // themselves (children of the planet) and moving bodies are ignored.
            int hits = Physics.OverlapSphereNonAlloc(world, .36f, overlaps, ~groundMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits; i++)
            {
                var hit = overlaps[i];
                if (hit.transform.parent == planet.transform) continue;
                if (hit.attachedRigidbody && !hit.attachedRigidbody.isKinematic) continue;
                return true;
            }
            return false;
        }

        /// <summary>B-25: a headless host (<c>-nographics</c>) has no instancing; drawing there threw every frame.</summary>
        /// Read lazily on the main thread (Unity APIs are not allowed in MonoBehaviour field initialisers).
        private static int canDraw = -1;
        private static bool CanDraw => canDraw >= 0 ? canDraw == 1 : (canDraw = SystemInfo.supportsInstancing &&
            SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null ? 1 : 0) == 1;

        /// <summary>
        /// Something that covers the ground was placed, moved or removed at <paramref name="world"/> (building, deck):
        /// the grass of the chunks within <paramref name="radius"/> is scattered again with the cover test. Takes effect
        /// with the next frame, when removed colliders are really gone.
        /// </summary>
        public void Invalidate(Vector3 world, float radius)
        {
            if (pending.Count >= 256) return;
            pending.Add(new Vector4(world.x, world.y, world.z, radius));
            pendingFrames.Add(Time.frameCount);
        }

        private readonly List<Vector4> pending = new List<Vector4>(16);
        private readonly List<int> pendingFrames = new List<int>(16);

        private void ApplyPending()
        {
            int frame = Time.frameCount;
            for (int i = pending.Count - 1; i >= 0; i--)
            {
                if (pendingFrames[i] >= frame) continue;
                Vector4 spot = pending[i];
                pending.RemoveAt(i);
                pendingFrames.RemoveAt(i);
                foreach (var chunk in chunks.Values)
                {
                    // Chunks that were never built are scattered with the current cover anyway.
                    if (chunk.Dirty || !chunk.Source) continue;
                    if (chunk.Bounds.SqrDistance(spot) > spot.w * spot.w) continue;
                    // Within the streaming budget, not at once: placing a building must not cost a frame.
                    chunk.Dirty = true;
                }
            }
        }

        private void LateUpdate()
        {
            if (pending.Count > 0) ApplyPending();
            if (!CanDraw || !planet || !view || !material) return;
            Vector3 eye = view.transform.position;
            Shader.SetGlobalVector(PushId, new Vector4(eye.x, eye.y, eye.z, 1.1f));
            Generate(eye);
            Draw(eye);
        }

        /// <summary>Draws for a specific position right now (comparison shots with their own camera).</summary>
        public void DrawFor(Vector3 eye)
        {
            if (!CanDraw || !planet || !material) return;
            Physics.SyncTransforms();
            foreach (var chunk in chunks.Values)
            {
                if (!chunk.Dirty || !chunk.Source) continue;
                if (chunk.Bounds.SqrDistance(eye) < (Radius + 14) * (Radius + 14)) Build(chunk);
            }
            Draw(eye);
        }

        private static readonly Unity.Profiling.ProfilerMarker GenerateMarker = new Unity.Profiling.ProfilerMarker("PH.Grass");

        // The comparison is made once: a lambda over the eye would allocate in every frame that has work.
        private System.Comparison<ChunkGrass> nearestFirst;
        private Vector3 sortEye;
        private readonly System.Diagnostics.Stopwatch clock = new System.Diagnostics.Stopwatch();

        private void Generate(Vector3 eye)
        {
            using var _ = GenerateMarker.Auto();
            work.Clear();
            float reach = Radius + 14;
            foreach (var pair in chunks)
            {
                var chunk = pair.Value;
                // Far behind the viewer the instance data is released and rebuilt on return (memory stays bounded).
                if (!chunk.Dirty && chunk.Batches.Count > 0 && chunk.Bounds.SqrDistance(eye) > (reach + 30) * (reach + 30))
                {
                    Clumps -= Count(chunk);
                    chunk.Batches.Clear();
                    chunk.Dirty = true;
                    continue;
                }
                if (!chunk.Dirty || !chunk.Source) continue;
                if (chunk.Bounds.SqrDistance(eye) > reach * reach) continue;
                work.Add(chunk);
            }
            if (work.Count == 0) return;
            // Town colliders switched on this frame (streaming, teleport) must be visible to the cover test.
            Physics.SyncTransforms();
            sortEye = eye;
            work.Sort(nearestFirst ??= (a, b) => a.Bounds.SqrDistance(sortEye).CompareTo(b.Bounds.SqrDistance(sortEye)));
            clock.Restart();
            foreach (var chunk in work)
            {
                if (clock.Elapsed.TotalMilliseconds > (chunk.Edited ? EditedBudgetMs : BudgetMs)) break;
                Build(chunk);
            }
        }

        private Bounds WorldBounds(Mesh mesh)
        {
            var local = mesh.bounds;
            var bounds = new Bounds(planet.transform.TransformPoint(local.center), Vector3.zero);
            Vector3 e = local.extents;
            for (int i = 0; i < 8; i++)
                bounds.Encapsulate(planet.transform.TransformPoint(local.center + Vector3.Scale(e,
                    new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))));
            bounds.Expand(1.5f);
            return bounds;
        }

        private void Build(ChunkGrass chunk)
        {
            chunk.Dirty = false;
            chunk.Edited = false;
            Clumps -= Count(chunk);
            foreach (var batch in chunk.Batches) batch.Count = 0;
            if (!chunk.Source) return;
            var mesh = chunk.Source;
            mesh.GetVertices(vertices);
            if (vertices.Count == 0 || !mesh.HasVertexAttribute(VertexAttribute.Color)) return;
            mesh.GetColors(colors);
            triangles.Clear();
            // Submesh 0 is soil, the only material that wears turf.
            if (mesh.subMeshCount > 0) mesh.GetTriangles(triangles, 0);
            clumps.Clear();
            GrassField.Scatter(vertices, colors, triangles, clumps, excluded);
            var toWorld = planet.transform.localToWorldMatrix;
            var rotation = planet.transform.rotation;
            foreach (var clump in clumps)
            {
                Vector3 up = rotation * clump.Up;
                var pose = Matrix4x4.TRS(toWorld.MultiplyPoint3x4(clump.Position),
                    Quaternion.FromToRotation(Vector3.up, up) * Quaternion.Euler(0, clump.Yaw, 0),
                    new Vector3(clump.Width, clump.Height, clump.Width));
                Add(chunk, clump.Biome, true, pose);
                if (clump.Far) Add(chunk, clump.Biome, false, pose);
            }
            Clumps += Count(chunk);
        }

        private static int Count(ChunkGrass chunk)
        {
            int n = 0;
            foreach (var batch in chunk.Batches) if (batch.Near) n += batch.Count;
            return n;
        }

        private static void Add(ChunkGrass chunk, SurfaceBiome biome, bool near, Matrix4x4 pose)
        {
            Batch target = null;
            foreach (var batch in chunk.Batches)
                if (batch.Biome == biome && batch.Near == near) { target = batch; break; }
            if (target == null) chunk.Batches.Add(target = new Batch { Biome = biome, Near = near });
            if (target.Count == target.Matrices.Length) System.Array.Resize(ref target.Matrices, target.Count * 2);
            target.Matrices[target.Count++] = pose;
        }

        private void Draw(Vector3 eye)
        {
            DrawnClumps = 0;
            foreach (var chunk in chunks.Values)
            {
                float distance = Mathf.Sqrt(chunk.Bounds.SqrDistance(eye));
                if (distance > Radius) continue;
                foreach (var batch in chunk.Batches)
                {
                    if (batch.Count == 0 || (batch.Near && distance > NearRadius)) continue;
                    var parameters = new RenderParams(material)
                    {
                        matProps = Block(batch.Biome, batch.Near),
                        shadowCastingMode = ShadowCastingMode.Off,
                        receiveShadows = true,
                        worldBounds = chunk.Bounds,
                    };
                    // Constant-buffer instancing takes at most 1023 instances per draw.
                    for (int start = 0; start < batch.Count; start += 1023)
                        Graphics.RenderMeshInstanced(parameters, batch.Near ? nearMesh : farMesh, 0, batch.Matrices,
                            Mathf.Min(1023, batch.Count - start), start);
                    if (batch.Near) DrawnClumps += batch.Count;
                }
            }
        }

        private MaterialPropertyBlock Block(SurfaceBiome biome, bool near)
        {
            int id = (int)biome * 2 + (near ? 1 : 0);
            if (blocks.TryGetValue(id, out var block)) return block;
            block = new MaterialPropertyBlock();
            Palette(biome, out var baseColour, out var tip);
            block.SetColor("_Base", baseColour);
            block.SetColor("_Tip", tip);
            // Near clumps shrink away 12–16 m, far clumps grow in 11–15 m and shrink away 30–36 m.
            block.SetVector("_Fade", near ? new Vector4(-2, -1, 12, NearRadius) : new Vector4(11, 15, Radius - 6, Radius));
            blocks[id] = block;
            return block;
        }

        /// <summary>sRGB base and tip colour of the blades per biome (yellow-green meadow like the references).</summary>
        public static void Palette(SurfaceBiome biome, out Color baseColour, out Color tip)
        {
            switch (biome)
            {
                case SurfaceBiome.SporeFields: baseColour = new Color(.38f, .55f, .15f); tip = new Color(.74f, .86f, .32f); break;
                case SurfaceBiome.MushroomForest: baseColour = new Color(.16f, .40f, .28f); tip = new Color(.50f, .82f, .50f); break;
                case SurfaceBiome.GlowMarsh: baseColour = new Color(.04f, .28f, .30f); tip = new Color(.26f, .78f, .70f); break;
                case SurfaceBiome.TentacleJungle: baseColour = new Color(.34f, .10f, .30f); tip = new Color(.82f, .42f, .66f); break;
                case SurfaceBiome.Highland: baseColour = new Color(.36f, .54f, .16f); tip = new Color(.74f, .86f, .36f); break;
                // Shade grass of the primeval forest: deep green with fresh tips.
                case SurfaceBiome.DeepForest: baseColour = new Color(.15f, .37f, .16f); tip = new Color(.48f, .74f, .27f); break;
                case SurfaceBiome.Shore: baseColour = new Color(.50f, .60f, .26f); tip = new Color(.93f, .92f, .60f); break;
                default: baseColour = new Color(.34f, .54f, .14f); tip = new Color(.72f, .88f, .30f); break;
            }
        }

        /// <summary>
        /// A clump of curved, tapering blades, 1 m high in mesh space (the instance scales it). Vertex colour: r = height
        /// along the blade (wind, gradient), g = blade random.
        /// </summary>
        public static Mesh BuildClump(string name, int blades, int segments, float width, int seed)
        {
            var positions = new List<Vector3>();
            var normals = new List<Vector3>();
            var tints = new List<Color>();
            var indices = new List<int>();
            var random = new System.Random(seed);
            float Next() => (float)random.NextDouble();
            for (int b = 0; b < blades; b++)
            {
                float angle = b * 2.39996f + Next() * .6f;
                Vector3 outward = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                float r = b == 0 ? 0 : .04f + .1f * Next();
                Vector3 root = outward * r;
                float height = b == 0 ? 1 : .62f + .38f * Next();
                float lean = .12f + .32f * Next();
                Vector3 side = Vector3.Cross(Vector3.up, outward).normalized;
                // A slight twist so neighbouring blades catch the light differently.
                side = Quaternion.AngleAxis((Next() - .5f) * 50, outward) * side;
                float shade = Next();
                int start = positions.Count;
                for (int s = 0; s <= segments; s++)
                {
                    float t = s / (float)segments;
                    Vector3 spine = root + Vector3.up * height * t + outward * lean * t * t;
                    float w = width * Mathf.Pow(1 - t, .7f) * (b == 0 ? 1.15f : 1);
                    Vector3 tangent = (Vector3.up * height + outward * lean * 2 * t).normalized;
                    Vector3 normal = Vector3.Cross(side, tangent).normalized;
                    positions.Add(spine - side * w);
                    positions.Add(spine + side * w);
                    normals.Add(normal);
                    normals.Add(normal);
                    tints.Add(new Color(t * height, shade, 0, 1));
                    tints.Add(new Color(t * height, shade, 1, 1));
                }
                for (int s = 0; s < segments; s++)
                {
                    int i = start + s * 2;
                    indices.Add(i); indices.Add(i + 2); indices.Add(i + 1);
                    indices.Add(i + 1); indices.Add(i + 2); indices.Add(i + 3);
                }
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(positions);
            mesh.SetNormals(normals);
            mesh.SetColors(tints);
            mesh.SetTriangles(indices, 0);
            mesh.bounds = new Bounds(Vector3.up * .5f, new Vector3(1.2f, 1.2f, 1.2f));
            return mesh;
        }
    }
}
