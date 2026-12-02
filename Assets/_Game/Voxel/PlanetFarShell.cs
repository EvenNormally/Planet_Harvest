using System.Collections.Generic;
using PlanetHarvest.Planets;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetHarvest.Voxel
{
    /// <summary>
    /// Low-detail far view of a baked world (ENTSCHEIDUNGEN.md #96): the cube-sphere height map as 6 x 16 x 16 tiles of
    /// about 3.3-m quads, drawn slightly below the true surface and without colliders. Tiles completely inside the meshed
    /// near range of the camera are switched off, so near voxel chunks (with mined holes) are never covered.
    /// The far view shows the untouched base world; mining far from every player appears once someone gets close.
    /// </summary>
    public sealed class PlanetFarShell : MonoBehaviour
    {
        public const int TilesPerFace = 16, Step = 4;
        /// <summary>Metres the shell sits below the real surface (no z-fighting where it overlaps near chunks).</summary>
        public const float Sink = .45f;
        private readonly List<(MeshRenderer renderer, Vector3 centre, float radius)> tiles = new List<(MeshRenderer, Vector3, float)>();
        private readonly List<Mesh> meshes = new List<Mesh>();
        private VoxelPlanet planet;
        public int VisibleTiles { get; private set; }
        public int TileCount => tiles.Count;

        public void Build(VoxelPlanet owner, Material material)
        {
            planet = owner;
            var field = owner.Earth;
            var world = field.Baked;
            int n = world.FaceSize, perTile = n / TilesPerFace;
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var colors = new List<Color32>();
            var indices = new List<int>();
            for (int face = 0; face < 6; face++)
            for (int ty = 0; ty < TilesPerFace; ty++)
            for (int tx = 0; tx < TilesPerFace; tx++)
            {
                vertices.Clear(); normals.Clear(); colors.Clear(); indices.Clear();
                int i0 = tx * perTile, j0 = ty * perTile;
                int i1 = tx == TilesPerFace - 1 ? n : i0 + perTile, j1 = ty == TilesPerFace - 1 ? n : j0 + perTile;
                int columns = 0;
                for (int j = j0; j <= j1; j += Step) columns++;
                for (int i = i0; i <= i1; i += Step)
                for (int j = j0; j <= j1; j += Step)
                {
                    Vector3 d = BakedWorld.SampleDirection(face, i, j, n);
                    float r = field.SurfaceRadius(d) - Sink;
                    vertices.Add(d * r);
                    // Smooth normal from neighbouring samples (finite differences on the sphere).
                    Vector3 a = BakedWorld.SampleDirection(face, Mathf.Min(n, i + 1), j, n), b = BakedWorld.SampleDirection(face, i, Mathf.Min(n, j + 1), n);
                    Vector3 pa = a * field.SurfaceRadius(a), pb = b * field.SurfaceRadius(b), p = d * (r + Sink);
                    Vector3 normal = Vector3.Cross(pb - p, pa - p).normalized;
                    if (Vector3.Dot(normal, d) < 0) normal = -normal;
                    if (normal.sqrMagnitude < .5f) normal = d;
                    normals.Add(normal);
                    var biome = field.BiomeAt(d);
                    bool turf = Vector3.Dot(normal, d) > .55f && biome != SurfaceBiome.Shore && biome != SurfaceBiome.RockField;
                    colors.Add(new Color(turf ? 1 : 0, 0, (int)biome / 16f, 1));
                }
                int rows = vertices.Count / columns;
                for (int x = 0; x < rows - 1; x++)
                for (int y = 0; y < columns - 1; y++)
                {
                    int v = x * columns + y;
                    indices.Add(v); indices.Add(v + 1); indices.Add(v + columns + 1);
                    indices.Add(v); indices.Add(v + columns + 1); indices.Add(v + columns);
                }
                var mesh = new Mesh { name = $"Fern {face}/{tx}/{ty}", indexFormat = IndexFormat.UInt32 };
                mesh.SetVertices(vertices);
                mesh.SetNormals(normals);
                mesh.SetColors(colors);
                mesh.SetTriangles(indices, 0);
                // Front faces must look outward: flip if the first triangle points inward.
                if (indices.Count >= 3)
                {
                    Vector3 v0 = vertices[indices[0]], v1 = vertices[indices[1]], v2 = vertices[indices[2]];
                    if (Vector3.Dot(Vector3.Cross(v1 - v0, v2 - v0), v0) < 0)
                    {
                        for (int k = 0; k < indices.Count; k += 3) (indices[k + 1], indices[k + 2]) = (indices[k + 2], indices[k + 1]);
                        mesh.SetTriangles(indices, 0);
                    }
                }
                mesh.RecalculateBounds();
                meshes.Add(mesh);
                var tile = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer));
                tile.transform.SetParent(transform, false);
                tile.GetComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = tile.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                tiles.Add((renderer, mesh.bounds.center, mesh.bounds.extents.magnitude));
            }
        }

        private void LateUpdate()
        {
            if (!planet) return;
            transform.SetPositionAndRotation(planet.transform.position, planet.transform.rotation);
            var view = Camera.main;
            if (!view) return;
            Vector3 eye = transform.InverseTransformPoint(view.transform.position);
            // Tiles wholly inside the meshed near range are hidden (near chunks cover them, holes stay visible).
            float hide = Mathf.Min(planet.ReadyRadius, VoxelPlanet.MeshRadius) - 6;
            int visible = 0;
            foreach (var (renderer, centre, radius) in tiles)
            {
                bool show = (centre - eye).magnitude + radius > hide;
                if (renderer.enabled != show) renderer.enabled = show;
                if (show) visible++;
            }
            VisibleTiles = visible;
        }

        private void OnDestroy()
        {
            foreach (var mesh in meshes) if (mesh) Destroy(mesh);
        }
    }
}
