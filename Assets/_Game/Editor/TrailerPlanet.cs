using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using PlanetHarvest.Planets;
using PlanetHarvest.Voxel;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetHarvest.Editor
{
    /// <summary>
    /// The stand-in planet of the trailer for every view from outside (play mode): the whole surface at 1281² samples per
    /// face (64 times the far view of the game) from the relief of Tools/Blender/trailer, drawn with the ground material of
    /// the game, so colour, raster and water match the pictures from the ground. Holes dug in the session show after
    /// <see cref="Dig"/>. Clouds and the rim of air are for the film only. Nothing of it is stored under Assets.
    /// </summary>
    public static class TrailerPlanet
    {
        public const string Folder = "Builds/Trailer2/ersatzplanet";
        private const int Tiles = 16;

        private sealed class Tile
        {
            public Mesh Mesh;
            public Vector3[] Points;
            public Color32[] Tints;
            public int Face, I0, J0;
            public Vector3 Centre;
            public float Reach;
            public int Tile0(int k, int edge, int side) => (I0 + k / edge) * side + J0 + k % edge;
        }

        private static GameObject root, clouds, air;
        private static readonly List<Tile> tiles = new List<Tile>();
        private static float[][] relief, basis;
        private static int n, side, perTile;
        private static Material airMaterial, cloudMaterial;
        public static bool Built => root;
        public static bool Shown { get; private set; }
        public static string Notes = string.Empty;

        private static float[] Floats(string path)
        {
            byte[] bytes = File.ReadAllBytes(path);
            var values = new float[bytes.Length / 4];
            Buffer.BlockCopy(bytes, 0, values, 0, values.Length * 4);
            return values;
        }

        /// <summary>Loads the relief and builds all tiles (about 20 million triangles); hidden until <see cref="Show"/>.</summary>
        public static string Build()
        {
            if (Built) return Notes;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var planet = TrailerKit.Miner.Planet;
            var field = planet.Earth;
            relief = new float[6][];
            basis = new float[6][];
            var biomes = new byte[6][];
            for (int f = 0; f < 6; f++)
            {
                relief[f] = Floats(Path.Combine(Folder, "relief", $"face{f}.radius.f32"));
                basis[f] = Floats(Path.Combine(Folder, "basis", $"face{f}.radius.f32"));
                biomes[f] = File.ReadAllBytes(Path.Combine(Folder, "basis", $"face{f}.biome.u8"));
            }
            side = Mathf.RoundToInt(Mathf.Sqrt(relief[0].Length));
            n = side - 1;
            perTile = n / Tiles;
            int edge = perTile + 1, wide = edge + 2;
            const byte rock = (byte)SurfaceBiome.RockField;

            var made = new Tile[6 * Tiles * Tiles];
            var normals = new Vector3[made.Length][];
            var flipped = new bool[made.Length];
            Parallel.For(0, made.Length, index =>
            {
                int face = index / (Tiles * Tiles), ty = index / Tiles % Tiles, tx = index % Tiles;
                int i0 = tx * perTile, j0 = ty * perTile;
                // The samples of the tile and one ring round it (clamped at the edge of the face) for the normals.
                var ring = new Vector3[wide * wide];
                for (int a = 0; a < wide; a++)
                for (int b = 0; b < wide; b++)
                {
                    int i = Mathf.Clamp(i0 + a - 1, 0, n), j = Mathf.Clamp(j0 + b - 1, 0, n);
                    ring[a * wide + b] = BakedWorld.SampleDirection(face, i, j, n) * relief[face][i * side + j];
                }
                var points = new Vector3[edge * edge];
                var normal = new Vector3[edge * edge];
                var tints = new Color32[edge * edge];
                Vector3 sum = Vector3.zero;
                for (int a = 0; a < edge; a++)
                for (int b = 0; b < edge; b++)
                {
                    int at = (a + 1) * wide + b + 1, k = a * edge + b;
                    Vector3 p = ring[at], d = p.normalized;
                    Vector3 up = Vector3.Cross(ring[at + 1] - ring[at - 1], ring[at + wide] - ring[at - wide]).normalized;
                    if (Vector3.Dot(up, d) < 0) up = -up;
                    if (up.sqrMagnitude < .5f) up = d;
                    points[k] = p;
                    normal[k] = up;
                    sum += p;
                    byte biome = biomes[face][(i0 + a) * side + j0 + b];
                    bool turf = Vector3.Dot(up, d) > .55f && biome != rock;
                    float coast = field.Shore.Height(p);
                    if (coast < ShoreMap.SandTop(p)) turf = false;
                    tints[k] = new Color(turf ? 1 : 0, 0, biome / 16f, ShoreMap.Encode(coast));
                }
                Vector3 centre = sum / points.Length;
                float reach = 0;
                foreach (var p in points) reach = Mathf.Max(reach, (p - centre).magnitude);
                made[index] = new Tile { Points = points, Tints = tints, Face = face, I0 = i0, J0 = j0, Centre = centre, Reach = reach };
                normals[index] = normal;
                // Front faces look outward.
                flipped[index] = Vector3.Dot(Vector3.Cross(points[1] - points[0], points[edge + 1] - points[0]), points[0]) < 0;
            });

            var forward = new ushort[perTile * perTile * 6];
            var backward = new ushort[forward.Length];
            int w = 0;
            for (int a = 0; a < perTile; a++)
            for (int b = 0; b < perTile; b++)
            {
                int v = a * edge + b;
                forward[w] = (ushort)v; forward[w + 1] = (ushort)(v + 1); forward[w + 2] = (ushort)(v + edge + 1);
                forward[w + 3] = (ushort)v; forward[w + 4] = (ushort)(v + edge + 1); forward[w + 5] = (ushort)(v + edge);
                backward[w] = (ushort)v; backward[w + 1] = (ushort)(v + edge + 1); backward[w + 2] = (ushort)(v + 1);
                backward[w + 3] = (ushort)v; backward[w + 4] = (ushort)(v + edge); backward[w + 5] = (ushort)(v + edge + 1);
                w += 6;
            }

            root = new GameObject("Trailer-Ersatzplanet");
            root.transform.SetPositionAndRotation(planet.transform.position, planet.transform.rotation);
            var material = (Material)TrailerKit.Get(planet.FarShell, "shellMaterial");
            tiles.Clear();
            for (int index = 0; index < made.Length; index++)
            {
                var tile = made[index];
                var mesh = new Mesh { name = $"Ersatz {tile.Face}/{tile.I0}/{tile.J0}" };
                mesh.SetVertices(tile.Points);
                mesh.SetNormals(normals[index]);
                mesh.SetColors(tile.Tints);
                mesh.SetIndices(flipped[index] ? backward : forward, MeshTopology.Triangles, 0, false);
                mesh.bounds = new Bounds(tile.Centre, Vector3.one * (tile.Reach * 2 + 140));
                tile.Mesh = mesh;
                var go = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(root.transform, false);
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                tiles.Add(tile);
            }
            normals = null;
            BuildClouds();
            BuildAir(field.Radius);
            root.SetActive(false);
            Notes = $"Ersatzplanet: {tiles.Count} Kacheln, {tiles.Count * (long)edge * edge} Punkte, {tiles.Count * (long)perTile * perTile * 2} Dreiecke, {watch.Elapsed.TotalSeconds:0.0} s";
            return Notes;
        }

        private static void BuildClouds()
        {
            string file = Path.Combine(Folder, "wolken", "wolken.bin");
            if (!File.Exists(file)) return;
            clouds = new GameObject("Wolken");
            clouds.transform.SetParent(root.transform, false);
            cloudMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Trailer-Wolken" };
            cloudMaterial.SetColor("_BaseColor", new Color(1f, 1f, 1f));
            cloudMaterial.SetFloat("_Smoothness", 0);
            cloudMaterial.SetFloat("_SpecularHighlights", 0);
            cloudMaterial.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            cloudMaterial.SetFloat("_EnvironmentReflections", 0);
            cloudMaterial.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            using var reader = new BinaryReader(File.OpenRead(file));
            int chunk = 0;
            while (reader.BaseStream.Position < reader.BaseStream.Length)
            {
                int vertices = reader.ReadInt32(), indices = reader.ReadInt32();
                var points = new Vector3[vertices];
                var normal = new Vector3[vertices];
                for (int i = 0; i < vertices; i++) points[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                for (int i = 0; i < vertices; i++) normal[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                var index = new int[indices];
                for (int i = 0; i < indices; i++) index[i] = (int)reader.ReadUInt32();
                var mesh = new Mesh { name = "Wolken " + chunk, indexFormat = IndexFormat.UInt32 };
                mesh.SetVertices(points);
                mesh.SetNormals(normal);
                mesh.SetIndices(index, MeshTopology.Triangles, 0, true);
                var go = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(clouds.transform, false);
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = cloudMaterial;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                chunk++;
            }
        }

        private static void BuildAir(float radius)
        {
            var shader = Shader.Find("Hidden/PlanetHarvest/TrailerAir");
            if (!shader) return;
            airMaterial = new Material(shader) { name = "Trailer-Luft" };
            airMaterial.SetFloat("_Inner", radius);
            airMaterial.SetFloat("_Outer", radius + AirHeight);
            air = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            air.name = "Luft";
            UnityEngine.Object.Destroy(air.GetComponent<Collider>());
            air.transform.SetParent(root.transform, false);
            // The ball of Unity has many flat faces: a little larger, so every face lies outside the air it stands for.
            air.transform.localScale = Vector3.one * (radius + AirHeight) * 2.04f;
            var renderer = air.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = airMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        public const float AirHeight = 42;

        /// <summary>Strength of the air (0 = none) and its colour.</summary>
        public static void Air(float density, Color colour)
        {
            if (!airMaterial) return;
            airMaterial.SetFloat("_Density", density);
            airMaterial.SetColor("_Color", colour);
            air.SetActive(density > 0);
        }

        /// <summary>Removes the clouds whose middle lies within an angle of a direction (whole clouds, never a cut one).</summary>
        public static int CutClouds(Vector3 direction, float degrees)
        {
            if (!clouds) return 0;
            int cut = 0;
            direction = clouds.transform.InverseTransformDirection(direction).normalized;
            float least = Mathf.Cos(degrees * Mathf.Deg2Rad);
            foreach (var filter in clouds.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = filter.sharedMesh;
                var points = mesh.vertices;
                var index = mesh.triangles;
                // The export does not share points between clouds, but it may repeat them within one: join by place.
                var first = new Dictionary<Vector3, int>(points.Length);
                var parent = new int[points.Length];
                for (int i = 0; i < points.Length; i++)
                {
                    if (first.TryGetValue(points[i], out int same)) parent[i] = same;
                    else { first[points[i]] = i; parent[i] = i; }
                }
                Func<int, int> find = null;
                find = i => { while (parent[i] != i) { parent[i] = parent[parent[i]]; i = parent[i]; } return i; };
                for (int i = 0; i < index.Length; i += 3)
                {
                    int a = find(index[i]), b = find(index[i + 1]), c = find(index[i + 2]);
                    parent[b] = a;
                    parent[find(c)] = a;
                }
                var sum = new Dictionary<int, Vector3>();
                for (int i = 0; i < points.Length; i++)
                {
                    int island = find(i);
                    sum.TryGetValue(island, out Vector3 total);
                    sum[island] = total + points[i];
                }
                var gone = new HashSet<int>();
                foreach (var pair in sum) if (Vector3.Dot(pair.Value.normalized, direction) > least) gone.Add(pair.Key);
                if (gone.Count == 0) continue;
                var kept = new List<int>(index.Length);
                for (int i = 0; i < index.Length; i += 3)
                    if (!gone.Contains(find(index[i]))) { kept.Add(index[i]); kept.Add(index[i + 1]); kept.Add(index[i + 2]); }
                mesh.SetIndices(kept, MeshTopology.Triangles, 0, true);
                cut += gone.Count;
            }
            return cut;
        }

        public static void Clouds(bool on)
        {
            if (clouds) clouds.SetActive(on);
        }

        /// <summary>
        /// Shows the stand-in instead of the ground of the game. The meshes of the game are unloaded for it, so things that
        /// lie on the ground fall: shots from outside come last in a session.
        /// </summary>
        public static void Show(bool on)
        {
            if (!Built) Build();
            Shown = on;
            root.SetActive(on);
            TrailerDetail.ShowShell(!on);
            if (!on) return;
            TrailerDetail.Freeze(true);
            TrailerDetail.Trim(Vector3.one * 1e6f, 0);
            TrailerDetail.PinShell(new List<Vector4>());
        }

        /// <summary>
        /// Takes over what was dug inside a world sphere: every sample goes down to the first solid cell of its column and
        /// shows the colour of its depth, as the far view of the game does it.
        /// </summary>
        public static int Dig(Vector3 world, float radius)
        {
            if (!Built) Build();
            var planet = TrailerKit.Miner.Planet;
            var data = planet.Data;
            float cell = planet.CellSize, step = cell * .5f;
            Vector3 centre = planet.transform.InverseTransformPoint(world);
            int edge = perTile + 1, changedTiles = 0;
            foreach (var tile in tiles)
            {
                if ((tile.Centre - centre).magnitude > radius + tile.Reach + 70) continue;
                bool changed = false;
                var points = tile.Points;
                var tints = tile.Tints;
                for (int k = 0; k < points.Length; k++)
                {
                    int at = (tile.I0 + k / edge) * side + tile.J0 + k % edge;
                    float shown = relief[tile.Face][at], ground = basis[tile.Face][at];
                    Vector3 d = points[k].normalized;
                    // Flat distance on the old surface: deep samples of a crater still belong to it.
                    if ((d * ground - centre.normalized * ground).magnitude > radius) continue;
                    float r = ground + cell;
                    while (r > 0 && !data.IsSolid(Vector3Int.FloorToInt(d * (r / cell)))) r -= step;
                    float target = r >= ground - 1.5f * cell ? shown : Mathf.Max(0, r);
                    if (Mathf.Abs(points[k].magnitude - target) < .01f) continue;
                    points[k] = d * target;
                    float depth = shown - target;
                    if (depth > .5f) tints[k] = new Color32(0, (byte)Mathf.RoundToInt(255 * Mathf.Sqrt(Mathf.Clamp01(depth / 220f))), tints[k].b, 255);
                    changed = true;
                }
                if (!changed) continue;
                tile.Mesh.SetVertices(points);
                tile.Mesh.SetColors(tints);
                tile.Mesh.RecalculateNormals();
                changedTiles++;
            }
            return changedTiles;
        }

        /// <summary>Radius of the untouched ground in a direction from the centre (nearest sample of the basis).</summary>
        public static float GroundRadius(Vector3 direction)
        {
            if (!Built) Build();
            direction.Normalize();
            Tile best = null;
            float most = -2;
            foreach (var tile in tiles)
            {
                float dot = Vector3.Dot(tile.Centre.normalized, direction);
                if (dot > most) { most = dot; best = tile; }
            }
            int edge = perTile + 1, nearest = 0;
            most = -2;
            for (int k = 0; k < best.Points.Length; k++)
            {
                float dot = Vector3.Dot(best.Points[k].normalized, direction);
                if (dot > most) { most = dot; nearest = k; }
            }
            return basis[best.Face][(best.Tile0(nearest, edge, side))];
        }

        /// <summary>
        /// A stepped crater for the pictures from orbit, by the same shape as <see cref="TrailerKit.Hole"/>: benches down to a
        /// flat floor, a ragged rim, the colours of the depth. <paramref name="share"/> 0…1 lets it grow; it only ever deepens.
        /// </summary>
        public static int Carve(Vector3 world, float radius, float depth, float share, float bench = 9, int seed = 0)
        {
            if (!Built) Build();
            share = Mathf.Clamp01(share);
            if (share <= 0) return 0;
            Vector3 centre = TrailerKit.Miner.Planet.transform.InverseTransformPoint(world).normalized;
            Vector3 east = Vector3.Cross(centre, Mathf.Abs(centre.y) < .9f ? Vector3.up : Vector3.right).normalized, north = Vector3.Cross(east, centre);
            float now = radius * Mathf.Lerp(.18f, 1, share), deep = depth * Mathf.Lerp(.25f, 1, share);
            int edge = perTile + 1, changedTiles = 0;
            foreach (var tile in tiles)
            {
                Vector3 middle = tile.Centre.normalized;
                if ((middle - centre).magnitude * 345 > now * 1.25f + tile.Reach + 20) continue;
                bool changed = false;
                var points = tile.Points;
                var tints = tile.Tints;
                for (int k = 0; k < points.Length; k++)
                {
                    int at = (tile.I0 + k / edge) * side + tile.J0 + k % edge;
                    float shown = relief[tile.Face][at];
                    float length = points[k].magnitude;
                    Vector3 d = points[k] / length;
                    float x = Vector3.Dot(d, east) * shown, y = Vector3.Dot(d, north) * shown;
                    float flat = Mathf.Sqrt(x * x + y * y);
                    if (flat > now * 1.25f || Vector3.Dot(d, centre) < 0) continue;
                    float angle = Mathf.Atan2(y, x);
                    float rim = now * (1 + .09f * Mathf.Sin(angle * 3 + seed) + .06f * Mathf.Sin(angle * 7 + seed * 2.3f) + .03f * Mathf.Sin(angle * 13 + seed * .7f));
                    if (flat >= rim) continue;
                    // Benches: the wall falls in steps from the rim to a floor of a third of the width.
                    float wall = Mathf.Clamp01((rim - flat) / (rim * .66f)) * deep;
                    float step = Mathf.Floor(wall / bench) * bench, inStep = (wall - step) / bench;
                    float down = Mathf.Min(deep, step + bench * Mathf.SmoothStep(0, 1, Mathf.Clamp01(inStep * 3.2f)));
                    float target = shown - down;
                    if (target >= length - .02f) continue;
                    points[k] = d * target;
                    tints[k] = new Color32(0, (byte)Mathf.RoundToInt(255 * Mathf.Sqrt(Mathf.Clamp01(down / 220f))), tints[k].b, 255);
                    changed = true;
                }
                if (!changed) continue;
                tile.Mesh.SetVertices(points);
                tile.Mesh.SetColors(tints);
                tile.Mesh.RecalculateNormals();
                changedTiles++;
            }
            return changedTiles;
        }

        public static void Destroy()
        {
            foreach (var tile in tiles) if (tile.Mesh) UnityEngine.Object.Destroy(tile.Mesh);
            tiles.Clear();
            if (root) UnityEngine.Object.Destroy(root);
            if (airMaterial) UnityEngine.Object.Destroy(airMaterial);
            if (cloudMaterial) UnityEngine.Object.Destroy(cloudMaterial);
            relief = basis = null;
            Shown = false;
        }
    }
}
