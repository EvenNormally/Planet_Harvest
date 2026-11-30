using System.Collections.Generic;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetHarvest.Voxel
{
    public sealed class VoxelPlanet : MonoBehaviour
    {
        [SerializeField] private HarvestSettings settings;
        [SerializeField] private Material material;
        [SerializeField] private Material stoneMaterial;
        [SerializeField] private EarthPlanetSettings earthSettings;
        [SerializeField] private Material ironMaterial;
        private string worldKey;
        public string WorldKey => worldKey ??= earthSettings.PlanetId + "/" + EarthPlanetField.GeneratorVersion + "/" + JsonUtility.ToJson(earthSettings);
        private readonly HashSet<Vector3Int> dirty = new HashSet<Vector3Int>();
        private readonly List<Vector3Int> rebuildBatch = new List<Vector3Int>();
        public event System.Action<Vector3Int> CellRestored;
        public EarthPlanetField Earth { get; private set; }
        private Material[] terrainMaterials;
        public event System.Action<Vector3Int> CellMined;
        [SerializeField] private GameObject editorPreview;
        public int CellSize => earthSettings != null ? 1 : settings.CellSize;
        private readonly Dictionary<Vector3Int, MeshFilter> chunks = new Dictionary<Vector3Int, MeshFilter>();
        private readonly Dictionary<Collider, List<Vector3Int>> triangleCells = new Dictionary<Collider, List<Vector3Int>>();
        public VoxelData Data { get; private set; }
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
            Earth = earthSettings != null ? earthSettings.CreateField() : null;
            terrainMaterials = Earth != null ? new[] { material, stoneMaterial, ironMaterial,
                // Ore colours match the HUD chips: copper turquoise, iron orange, quartz/crystal magenta.
                OreFinish("Kupfererz", new Color(.36f,.40f,.52f), new Color(.20f,.86f,.88f)),
                OreFinish("Quarz", new Color(.42f,.34f,.56f), new Color(.97f,.42f,.86f)),
                OreFinish("Gold", new Color(.42f,.34f,.30f), new Color(1f,.80f,.22f)),
                OreFinish("Titan", new Color(.38f,.40f,.48f), new Color(.80f,.86f,.95f)),
                OreFinish("Alien-Legierung", new Color(.20f,.30f,.34f), new Color(.45f,1f,.80f)),
                OreFinish("Kernmaterial", new Color(.55f,.18f,.10f), new Color(1f,.45f,.12f)) }
                : new[] { material, stoneMaterial != null ? stoneMaterial : material };
            Data = Earth != null ? new VoxelData(Earth, earthSettings.ChunkCells) : new VoxelData(settings.MoonRadius / CellSize);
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

        private Material OreFinish(string label, Color host, Color seam)
        {
            var finish = new Material(ironMaterial) { name = label };
            finish.SetColor("_Ground", host);
            finish.SetColor("_Mark", seam);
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

        internal void Changed(Vector3Int cell, bool removed)
        {
            Vector3Int min = Data.ChunkKey(cell - Vector3Int.one);
            Vector3Int max = Data.ChunkKey(cell + Vector3Int.one);
            for (int x = min.x; x <= max.x; x++)
            for (int y = min.y; y <= max.y; y++)
            for (int z = min.z; z <= max.z; z++) dirty.Add(new Vector3Int(x, y, z));
            if (removed) CellMined?.Invoke(cell);
            else CellRestored?.Invoke(cell);
        }

        internal void ApplyCells(Vector3Int[] cells, bool replace)
        {
            if (replace)
            {
                var wanted = new HashSet<Vector3Int>(cells);
                foreach (var old in new List<Vector3Int>(Data.Removed))
                {
                    if (wanted.Contains(old)) continue;
                    Data.RestoreCell(old);
                    Changed(old, false);
                }
            }
            foreach (var cell in cells)
                if (Data.TryRemove(cell, out _)) Changed(cell, true);
            if (replace) Flush(int.MaxValue);
        }

        private void LateUpdate() => Flush(8, FrameMeshingBudgetMs);

        private void Flush(int budget, double milliseconds = double.MaxValue)
        {
            rebuildBatch.Clear();
            foreach (var key in dirty)
            {
                rebuildBatch.Add(key);
                if (rebuildBatch.Count >= budget) break;
            }
            if (rebuildBatch.Count == 0) return;
            long started = System.Diagnostics.Stopwatch.GetTimestamp();
            long limit = milliseconds >= double.MaxValue ? long.MaxValue
                : started + (long)(milliseconds * System.Diagnostics.Stopwatch.Frequency / 1000);
            foreach (var key in rebuildBatch)
            {
                Rebuild(key);
                dirty.Remove(key);
                if (System.Diagnostics.Stopwatch.GetTimestamp() > limit) break;
            }
            rebuildTicks += System.Diagnostics.Stopwatch.GetTimestamp() - started;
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
        private const float SmoothShading = 0.78f;
        private static readonly Vector3[] FaceU = new Vector3[6], FaceV = new Vector3[6];

        static VoxelPlanet()
        {
            for (int i = 0; i < Directions.Length; i++)
            {
                Vector3 n = Directions[i];
                FaceU[i] = Mathf.Abs(n.y) > 0.5f ? Vector3.right : Vector3.up;
                FaceV[i] = Vector3.Cross(n, FaceU[i]);
            }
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
                int layer = resource switch
                {
                    MaterialId.Stone => 1, MaterialId.IronOre => 2,
                    MaterialId.CopperOre => 3, MaterialId.Quartz => 4, MaterialId.Crystal => 4,
                    MaterialId.Gold => 5, MaterialId.Titanium => 6, MaterialId.AlienAlloy => 7, MaterialId.CoreMaterial => 8, _ => 0
                };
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
                            normal = Vector3.Lerp(faceNormal, cornerNormals[quad[i]], SmoothShading).normalized;
                            // Turf follows the smoothed normal so grass edges curve instead of zig-zagging per cell.
                            bool turf = resource == MaterialId.Soil && depth < 1 && originalFace
                                && Vector3.Dot(normal, vertex.normalized) > 0.42f;
                            colors.Add(new Color(turf ? 1 : 0, Mathf.Clamp01(depth / 8), biomeTint, 1));
                        }
                        else normal = exterior ? vertex.normalized : faceNormal;
                        normals.Add(normal);
                        // Project in planet-local metres so neighbouring chunks share the same tile origin.
                        uv.Add(new Vector2(Vector3.Dot(vertex, u), Vector3.Dot(vertex, v)) * (CellSize / 2f));
                    }
                    AddTriangle(index, index + 1, index + 2, cell, vertices, faceTriangles, faceOwners);
                    AddTriangle(index, index + 2, index + 3, cell, vertices, faceTriangles, faceOwners);
                }
            }
            if (!chunks.TryGetValue(key, out var filter))
            {
                if (vertices.Count == 0) return;
                var chunk = new GameObject($"Chunk {key}", typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider));
                chunk.transform.SetParent(transform, false);
                // Placement probes hit only this layer (see Planets/Placement/GroundLayer).
                chunk.layer = Planets.Placement.GroundLayer.Layer;
                chunk.transform.localScale = Vector3.one * CellSize;
                chunk.GetComponent<MeshRenderer>().sharedMaterials = terrainMaterials;
                filter = chunk.GetComponent<MeshFilter>();
                filter.sharedMesh = new Mesh { name = chunk.name, indexFormat = IndexFormat.UInt32 };
                chunks.Add(key, filter);
            }
            Mesh mesh = filter.sharedMesh;
            var collider = filter.GetComponent<MeshCollider>();
            // Raycast triangleIndex traverses the submeshes in index order. The owner list belongs to the
            // collider and is reused across rebuilds of the same chunk.
            if (!triangleCells.TryGetValue(collider, out var owners))
                triangleCells[collider] = owners = new List<Vector3Int>(1024);
            owners.Clear();
            for (int i = 0; i < cells.Length; i++) owners.AddRange(cells[i]);
            collider.sharedMesh = null;
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            if (colors != null) mesh.SetColors(colors);
            mesh.SetUVs(0, uv);
            mesh.subMeshCount = terrainMaterials.Length;
            for (int i = 0; i < indices.Length; i++) mesh.SetTriangles(indices[i], i);
            mesh.RecalculateBounds();
            if (owners.Count > 0) collider.sharedMesh = mesh;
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
            foreach (var hit in Physics.RaycastAll(origin, -up, Earth.Extent, ~0, QueryTriggerInteraction.Ignore))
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

        private void OnDestroy()
        {
            if (Earth != null)
                for (int i = 3; i < terrainMaterials.Length; i++) Destroy(terrainMaterials[i]);
            foreach (var filter in chunks.Values)
                if (filter != null && filter.sharedMesh != null) Destroy(filter.sharedMesh);
        }
    }
}
