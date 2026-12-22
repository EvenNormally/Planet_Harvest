using System.Collections.Generic;
using PlanetHarvest.Planets;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetHarvest.Voxel
{
    /// <summary>
    /// Low-detail far view of a baked world (ENTSCHEIDUNGEN.md #96): the cube-sphere height map as 6 x 16 x 16 tiles of
    /// about 3.3-m quads, drawn slightly below the true surface and without colliders. Tiles completely inside the meshed
    /// near range of the camera are switched off; the rest is cut out per pixel inside the meshed spheres of all focus
    /// points (PlanetFarCut.hlsl), so its coarse slopes never stand in front of the real walls of a pit.
    /// B-15: mined cells mark their tile; up to <see cref="TilesPerFrame"/> dirty tiles a frame lower their samples to the
    /// first solid cell of the column (craters, pits and finally the shrinking planet show from afar; tunnels do not).
    /// </summary>
    public sealed class PlanetFarShell : MonoBehaviour
    {
        public const int TilesPerFace = 16, Step = 4;
        /// <summary>Metres the shell sits below the real surface (no z-fighting where it overlaps near chunks).</summary>
        public const float Sink = .45f;
        public const int TilesPerFrame = 3;
        private readonly List<(MeshRenderer renderer, Vector3 centre, float radius)> tiles = new List<(MeshRenderer, Vector3, float)>();
        private readonly List<Mesh> meshes = new List<Mesh>();
        // Per tile: sample directions, current vertices, original radii and colours, sample range (for column scans).
        private readonly List<Vector3[]> directions = new List<Vector3[]>(), shown = new List<Vector3[]>();
        private readonly List<float[]> original = new List<float[]>();
        private readonly List<Color32[]> tints = new List<Color32[]>(), baseTints = new List<Color32[]>();
        private readonly Queue<int> pending = new Queue<int>();
        private bool[] queued;
        private int faceSize, perTile;
        private VoxelPlanet planet;
        /// <summary>Cut-out spheres; same number as PH_FAR_SPHERES in PlanetFarCut.hlsl.</summary>
        private const int MaxSpheres = 8;
        /// <summary>Metres the far view reaches into the meshed range, so no gap opens at the border.</summary>
        private const float Overlap = 1;
        private static readonly int SpheresId = Shader.PropertyToID("_PHFarNear"), SphereCountId = Shader.PropertyToID("_PHFarNearCount");
        private readonly Vector4[] spheres = new Vector4[MaxSpheres];
        private Material shellMaterial;
        /// <summary>Tiles rebuilt from the voxel data since the start (diagnostics, tests).</summary>
        public int Refreshes { get; private set; }
        public int PendingTiles => pending.Count;
        public int VisibleTiles { get; private set; }
        public int TileCount => tiles.Count;

        public void Build(VoxelPlanet owner, Material material)
        {
            planet = owner;
            shellMaterial = new Material(material) { name = material.name + " (Fernansicht)" };
            shellMaterial.EnableKeyword("_PH_FAR_SHELL");
            var field = owner.Earth;
            var world = field.Baked;
            int n = world.FaceSize;
            perTile = n / TilesPerFace;
            faceSize = n;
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
                    bool turf = Vector3.Dot(normal, d) > .55f && biome != SurfaceBiome.RockField;
                    float coast = field.Shore.Height(p);
                    if (coast < ShoreMap.SandTop(p)) turf = false;
                    colors.Add(new Color(turf ? 1 : 0, 0, (int)biome / 16f, ShoreMap.Encode(coast)));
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
                var dirs = new Vector3[vertices.Count];
                var radii = new float[vertices.Count];
                for (int k = 0; k < dirs.Length; k++) { dirs[k] = vertices[k].normalized; radii[k] = vertices[k].magnitude; }
                directions.Add(dirs);
                original.Add(radii);
                shown.Add(vertices.ToArray());
                tints.Add(colors.ToArray());
                baseTints.Add(colors.ToArray());
                var tile = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer));
                tile.transform.SetParent(transform, false);
                tile.GetComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = tile.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = shellMaterial;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                tiles.Add((renderer, mesh.bounds.center, mesh.bounds.extents.magnitude));
            }
            queued = new bool[tiles.Count];
            owner.CellMined -= Touch;
            owner.CellRestored -= Touch;
            owner.CellMined += Touch;
            owner.CellRestored += Touch;
        }

        /// <summary>Tile of a planet-local direction (same layout as <see cref="Build"/>), and its nearest sample.</summary>
        private int TileOf(Vector3 n, out int sample)
        {
            BakedWorld.Project(n, faceSize, out int face, out float x, out float y);
            int tx = Mathf.Min(TilesPerFace - 1, (int)(x / perTile)), ty = Mathf.Min(TilesPerFace - 1, (int)(y / perTile));
            int i0 = tx * perTile, j0 = ty * perTile;
            int j1 = ty == TilesPerFace - 1 ? faceSize : j0 + perTile;
            int columns = (j1 - j0) / Step + 1;
            int row = Mathf.RoundToInt((x - i0) / Step), column = Mathf.RoundToInt((y - j0) / Step);
            int index = (face * TilesPerFace + ty) * TilesPerFace + tx;
            int count = shown.Count > index ? shown[index].Length : 0;
            sample = Mathf.Clamp(row * columns + Mathf.Clamp(column, 0, columns - 1), 0, Mathf.Max(0, count - 1));
            return index;
        }

        private void Touch(Vector3Int cell)
        {
            if (queued == null) return;
            Vector3 p = ((Vector3)cell + Vector3.one * .5f) * planet.CellSize;
            if (p.sqrMagnitude < 1e-6f) return;
            int index = TileOf(p, out _);
            if (index < 0 || index >= queued.Length || queued[index]) return;
            queued[index] = true;
            pending.Enqueue(index);
        }

        /// <summary>Shown radius of the far view nearest to a planet-local direction (tests).</summary>
        public float ShownRadius(Vector3 localDirection)
        {
            int index = TileOf(localDirection.normalized, out int sample);
            return shown[index][sample].magnitude;
        }

        /// <summary>Lowers every sample of the tile to the first solid cell of its column (bare rock where it was dug).</summary>
        private void Refresh(int index)
        {
            queued[index] = false;
            var dirs = directions[index];
            var points = shown[index];
            var radii = original[index];
            var colors = tints[index];
            var source = baseTints[index];
            var data = planet.Data;
            float cell = planet.CellSize, step = cell * .5f;
            bool changed = false;
            for (int k = 0; k < dirs.Length; k++)
            {
                Vector3 d = dirs[k];
                float top = radii[k] + Sink;
                float r = top + cell;
                // Untouched columns hit rock within one or two steps; dug ones walk down to the crater floor (or the core).
                while (r > 0 && !data.IsSolid(Vector3Int.FloorToInt(d * (r / cell)))) r -= step;
                // Within 1.5 cells of the baked surface counts as untouched (surface nets put the boundary inside that band).
                float target = r >= top - 1.5f * cell ? radii[k] : Mathf.Max(0, r - Sink);
                // Dug samples: no turf, and the burial depth in green (as in VoxelPlanet) for the colour of their stratum.
                float depth = radii[k] - target;
                var tint = depth > .5f
                    ? new Color32(0, (byte)Mathf.RoundToInt(255 * Mathf.Sqrt(Mathf.Clamp01(depth / 220f))), source[k].b, 255) : source[k];
                if (Mathf.Abs(points[k].magnitude - target) < .01f && colors[k].r == tint.r && colors[k].g == tint.g) continue;
                points[k] = d * target;
                colors[k] = tint;
                changed = true;
            }
            Refreshes++;
            if (!changed) return;
            var mesh = meshes[index];
            mesh.SetVertices(points);
            mesh.SetColors(colors);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var (renderer, _, _) = tiles[index];
            tiles[index] = (renderer, mesh.bounds.center, mesh.bounds.extents.magnitude);
        }

        private static readonly Unity.Profiling.ProfilerMarker RefreshMarker = new Unity.Profiling.ProfilerMarker("PH.FarShell");

        private void LateUpdate()
        {
            if (!planet) return;
            using var _ = RefreshMarker.Auto();
            for (int k = 0; k < TilesPerFrame && pending.Count > 0; k++) Refresh(pending.Dequeue());
            transform.SetPositionAndRotation(planet.transform.position, planet.transform.rotation);
            CutOutNearRange();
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

        private void CutOutNearRange()
        {
            var ready = planet.ReadySpheres;
            int count = 0;
            for (int i = 0; i < ready.Count && count < MaxSpheres; i++)
            {
                Vector4 sphere = ready[i];
                sphere.w -= Overlap;
                if (sphere.w > 0) spheres[count++] = sphere;
            }
            Shader.SetGlobalVectorArray(SpheresId, spheres);
            Shader.SetGlobalFloat(SphereCountId, count);
        }

        private void OnDestroy()
        {
            Shader.SetGlobalFloat(SphereCountId, 0);
            if (shellMaterial) Destroy(shellMaterial);
            if (planet) { planet.CellMined -= Touch; planet.CellRestored -= Touch; }
            foreach (var mesh in meshes) if (mesh) Destroy(mesh);
        }
    }
}
