using System.Diagnostics;
using PlanetHarvest.Planets;
using PlanetHarvest.Voxel;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetHarvest.Art
{
    /// <summary>
    /// Pure parts of the world map's globe: directions and index layout of the cube sphere, the colours of land, rock and
    /// water, the map's own longitude and latitude, and what the horizon hides. Nothing here needs a scene.
    /// </summary>
    public static class GlobeMath
    {
        public const int Faces = 6;
        /// <summary>Quads per face edge: about 5.5 m each on the 340-m planet.</summary>
        public const int Quads = 96;
        /// <summary>Metres dug before the ground counts as mined (the far view's samples are coarse on slopes).</summary>
        public const float MinedFrom = 1.5f;
        /// <summary>Water depth stored for ground without a water body.</summary>
        public const float Dry = -6;
        public const float MaxLatitude = 85;

        public static int VerticesPerFace(int quads) => (quads + 1) * (quads + 1);
        public static int IndicesPerFace(int quads) => quads * quads * 6;

        /// <summary>Unit direction of grid point (i, j) of a face; one step beyond the edge is allowed (for normals).</summary>
        public static Vector3 Direction(int face, int i, int j, int quads) => BakedWorld.SampleDirection(face, i, j, quads);

        /// <summary>Face and continuous grid coordinates (0..quads) of a direction: the inverse of <see cref="Direction"/>.</summary>
        public static void Locate(Vector3 direction, int quads, out int face, out float x, out float y) =>
            BakedWorld.Project(direction, quads, out face, out x, out y);

        /// <summary>True when a face's grid runs so that (i, j) triangles already look outward.</summary>
        public static bool RunsOutward(int face)
        {
            Vector3 a = Direction(face, 0, 0, 2), b = Direction(face, 1, 0, 2), c = Direction(face, 0, 1, 2);
            return Vector3.Dot(Vector3.Cross(b - a, c - a), a) > 0;
        }

        /// <summary>Triangles of a face for vertices stored row by row (index = j * (quads + 1) + i), looking outward.</summary>
        public static void FillIndices(ushort[] into, int quads, bool runsOutward)
        {
            int row = quads + 1, at = 0;
            for (int j = 0; j < quads; j++)
            for (int i = 0; i < quads; i++)
            {
                int a = j * row + i, b = a + 1, c = a + row, d = c + 1;
                into[at++] = (ushort)a;
                into[at++] = (ushort)(runsOutward ? b : d);
                into[at++] = (ushort)(runsOutward ? d : b);
                into[at++] = (ushort)a;
                into[at++] = (ushort)(runsOutward ? d : c);
                into[at++] = (ushort)(runsOutward ? c : d);
            }
        }

        // ------------------------------------------------------------------ colours
        // sRGB. Source: Frag of Art/Shaders/EarthTerrain.shader (grassLow/grassHigh per biome, Canopy per forest biome, the shore sand, the cliff
        // rock and DepthRamp). Change both together, or the map shows another planet than the game.

        private static readonly Color MeadowLow = new Color(.40f, .60f, .17f), MeadowHigh = new Color(.66f, .80f, .25f);
        private static readonly Color HighlandLow = new Color(.38f, .62f, .22f), HighlandHigh = new Color(.62f, .80f, .30f);
        // Forest biomes show their canopy (Canopy() of the terrain shader), not the ground below it.
        private static readonly Color ForestLow = new Color(.10f, .29f, .16f), ForestHigh = new Color(.31f, .52f, .21f);
        private static readonly Color MushroomLow = new Color(.14f, .38f, .28f), MushroomHigh = new Color(.52f, .62f, .36f);
        private static readonly Color CrystalLow = new Color(.60f, .50f, .82f), CrystalHigh = new Color(.86f, .70f, .96f);
        private static readonly Color MarshLow = new Color(.05f, .31f, .34f), MarshHigh = new Color(.16f, .58f, .52f);
        private static readonly Color JungleLow = new Color(.33f, .12f, .33f), JungleHigh = new Color(.62f, .27f, .52f);
        private static readonly Color SporeLow = new Color(.31f, .47f, .14f), SporeHigh = new Color(.58f, .71f, .25f);
        private static readonly Color SandLow = new Color(.93f, .80f, .56f), SandHigh = new Color(.98f, .88f, .66f);
        private static readonly Color CliffLow = new Color(.50f, .44f, .40f), CliffHigh = new Color(.64f, .56f, .49f);
        private static readonly Color EarthTop = new Color(.86f, .50f, .25f), EarthDeep = new Color(.80f, .42f, .21f);
        private static readonly Color ClayTop = new Color(.82f, .68f, .46f), ClayDeep = new Color(.72f, .58f, .41f);
        private static readonly Color RockTop = new Color(.47f, .44f, .52f), RockDeep = new Color(.36f, .38f, .46f);
        private static readonly Color DeepTop = new Color(.25f, .45f, .52f), DeepDeep = new Color(.14f, .32f, .38f);
        private static readonly Color SeaShallow = new Color(.30f, .90f, .84f), SeaDeep = new Color(.04f, .30f, .86f);
        private static readonly Color TarnShallow = new Color(.42f, .92f, .90f), TarnDeep = new Color(.06f, .40f, .78f);
        private static readonly Color LakeShallow = new Color(.46f, .92f, .70f), LakeDeep = new Color(.20f, .26f, .74f);

        /// <summary>Colour of a biome's ground; <paramref name="tone"/> 0..1 runs from its dark to its light turf.</summary>
        public static Color Ground(SurfaceBiome biome, float tone) => biome switch
        {
            SurfaceBiome.Highland => Color.Lerp(HighlandLow, HighlandHigh, tone),
            SurfaceBiome.MushroomForest => Color.Lerp(MushroomLow, MushroomHigh, tone),
            SurfaceBiome.RockField => Color.Lerp(CliffLow, EarthTop, .25f + tone * .35f),
            SurfaceBiome.Shore => Color.Lerp(SandLow, SandHigh, tone),
            SurfaceBiome.CrystalSteppe => Color.Lerp(CrystalLow, CrystalHigh, tone),
            SurfaceBiome.GlowMarsh => Color.Lerp(MarshLow, MarshHigh, tone),
            SurfaceBiome.TentacleJungle => Color.Lerp(JungleLow, JungleHigh, tone),
            SurfaceBiome.SporeFields => Color.Lerp(SporeLow, SporeHigh, tone),
            SurfaceBiome.DeepForest => Color.Lerp(ForestLow, ForestHigh, tone),
            _ => Color.Lerp(MeadowLow, MeadowHigh, tone)
        };

        /// <summary>Bare rock at a depth below the untouched surface (metres), layer by layer like the walls of a pit.</summary>
        public static Color Rock(float depth) =>
            depth < 4 ? Color.Lerp(EarthTop, EarthDeep, depth / 3.5f)
            : depth < 13 ? Color.Lerp(ClayTop, ClayDeep, (depth - 4) / 9)
            : depth < 40 ? Color.Lerp(RockTop, RockDeep, (depth - 13) / 27)
            : Color.Lerp(DeepTop, DeepDeep, (depth - 40) / 70);

        /// <summary>
        /// Land colour of a vertex: rock where something was mined, sand along the water line, cliffs on steep slopes,
        /// otherwise the biome. <paramref name="upright"/> is the cosine between ground normal and planet up,
        /// <paramref name="water"/> the metres of water above the ground (negative above the water line).
        /// </summary>
        public static Color32 Land(SurfaceBiome biome, float tone, float upright, float mined, float water) =>
            Land(Ground(biome, tone), tone, upright, mined, water);

        /// <summary>The same for a ground colour that is already known (a mix of the biomes round a place).</summary>
        public static Color32 Land(Color biome, float tone, float upright, float mined, float water)
        {
            if (mined > MinedFrom) return Rock(mined);
            Color ground = water > -.9f ? Color.Lerp(SandLow, SandHigh, tone) : biome;
            return Color.Lerp(Color.Lerp(CliffLow, CliffHigh, tone), ground, Mathf.InverseLerp(.5f, .72f, upright));
        }

        /// <summary>Water colour at a depth: 0 = the sea, 1 = the mountain lake at the landing site, 2 = every other lake.</summary>
        public static Color Water(int kind, float depth)
        {
            float t = 1 - Mathf.Exp(-Mathf.Max(0, depth) / 4);
            return kind == 0 ? Color.Lerp(SeaShallow, SeaDeep, t) : kind == 1 ? Color.Lerp(TarnShallow, TarnDeep, t) : Color.Lerp(LakeShallow, LakeDeep, t);
        }

        // ------------------------------------------------------------------ view

        /// <summary>
        /// Direction of the map's longitude and latitude (degrees). The map's poles lie on the planet's z axis, so the base
        /// at the landing site sits on the map's equator and the view never has to turn over it.
        /// </summary>
        public static Vector3 Direction(float longitude, float latitude)
        {
            float lon = longitude * Mathf.Deg2Rad, lat = latitude * Mathf.Deg2Rad, flat = Mathf.Cos(lat);
            return new Vector3(Mathf.Sin(lon) * flat, Mathf.Cos(lon) * flat, Mathf.Sin(lat));
        }

        /// <summary>Upper edge of the picture for a view on a direction: towards the map's north pole.</summary>
        public static Vector3 North(float longitude, float latitude)
        {
            float lon = longitude * Mathf.Deg2Rad, lat = latitude * Mathf.Deg2Rad, down = -Mathf.Sin(lat);
            return new Vector3(Mathf.Sin(lon) * down, Mathf.Cos(lon) * down, Mathf.Cos(lat));
        }

        /// <summary>Longitude and latitude of a direction, the latitude kept away from the poles.</summary>
        public static void Angles(Vector3 direction, out float longitude, out float latitude)
        {
            Vector3 n = direction.normalized;
            longitude = Mathf.Atan2(n.x, n.y) * Mathf.Rad2Deg;
            latitude = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(n.z, -1, 1)) * Mathf.Rad2Deg, -MaxLatitude, MaxLatitude);
        }

        /// <summary>False when the ball of <paramref name="radius"/> around the centre stands between eye and point.</summary>
        public static bool Visible(Vector3 eye, Vector3 point, float radius)
        {
            Vector3 way = point - eye;
            float length = way.sqrMagnitude;
            if (length < 1e-6f) return true;
            float t = -Vector3.Dot(eye, way) / length;
            return t <= 0 || t >= 1 || (eye + way * t).sqrMagnitude >= radius * radius;
        }
    }

    /// <summary>
    /// Snapshot of the whole planet for the world map: a cube sphere of six meshes in planet metres, built from the height
    /// map, lowered to what has been mined, with the lakes at their current level. <see cref="Begin"/> starts a snapshot,
    /// <see cref="Step"/> works on it for a few milliseconds a frame; the last snapshot stays visible until a face is
    /// replaced. The planet itself is only read.
    /// </summary>
    public sealed class PlanetGlobe : MonoBehaviour
    {
        /// <summary>Hills and pits count this much steeper for the light only; heights stay true, so markers stand on the ground.</summary>
        public const float ShadedRelief = 1.7f;

        private readonly Mesh[] meshes = new Mesh[GlobeMath.Faces];
        private readonly MeshRenderer[] renderers = new MeshRenderer[GlobeMath.Faces];
        private Material material;
        private EarthPlanetField field;
        private VoxelPlanet planet;
        private WaterLevels water;
        private int quads, face = GlobeMath.Faces, row;
        // Samples of one face with a border of one step (row by row): direction, ground, depth mined and water above it.
        private Vector3[] directions, relief;
        private float[] ground, mined, wet;
        private int[] body;
        private Vector3[] vertices, normals;
        private Color32[] colours;
        private Vector4[] waters;
        private ushort[] indices;
        // Ground colour of a sample where biomes are mixed (Blend above 0), else unused.
        private Color[] tints;

        /// <summary>
        /// Metres over which neighbouring biomes run into one another, 0 = each vertex has the colour of its own biome
        /// (the world map, where a border is a border). Seen from far away the steps of the biome grid would stand out.
        /// Takes effect with the next snapshot.
        /// </summary>
        public float Blend;

        // Directions of the six samples round a place (a ring in its tangent plane).
        private static readonly Vector2[] Ring =
        {
            new(1, 0), new(.5f, .8660254f), new(-.5f, .8660254f), new(-1, 0), new(-.5f, -.8660254f), new(.5f, -.8660254f),
        };

        /// <summary>The last snapshot is complete.</summary>
        public bool Ready => face >= GlobeMath.Faces && Snapshots > 0;
        /// <summary>Snapshots started since the globe exists.</summary>
        public int Snapshots { get; private set; }
        /// <summary>Mean radius of the planet (metres).</summary>
        public float Radius { get; private set; } = 1;
        /// <summary>Mesh of a face, null before its first build.</summary>
        public Mesh MeshOf(int index) => meshes[index];

        /// <summary>A globe without a snapshot. <paramref name="shader"/> is its look (in Resources), by default the world map's.</summary>
        public static PlanetGlobe Create(Transform parent, string shader = "PlanetGlobe")
        {
            var globe = new GameObject("Weltkugel").AddComponent<PlanetGlobe>();
            globe.transform.SetParent(parent, false);
            globe.material = new Material(Resources.Load<Shader>(shader)) { name = "Weltkugel (Laufzeit)" };
            return globe;
        }

        /// <summary>Starts a new snapshot. <paramref name="owner"/> and <paramref name="levels"/> may be null (untouched planet, full lakes).</summary>
        public void Begin(EarthPlanetField source, VoxelPlanet owner, WaterLevels levels, int quadsPerEdge = GlobeMath.Quads)
        {
            field = source;
            planet = owner;
            water = levels;
            Radius = field != null ? field.Radius : owner ? owner.Data.Radius : 1;
            if (quads != quadsPerEdge) Allocate(quadsPerEdge);
            face = row = 0;
            Snapshots++;
        }

        private void Allocate(int quadsPerEdge)
        {
            quads = quadsPerEdge;
            int bordered = (quads + 3) * (quads + 3), count = GlobeMath.VerticesPerFace(quads);
            directions = new Vector3[bordered];
            relief = new Vector3[bordered];
            ground = new float[bordered];
            mined = new float[bordered];
            wet = new float[bordered];
            body = new int[bordered];
            vertices = new Vector3[count];
            normals = new Vector3[count];
            colours = new Color32[count];
            waters = new Vector4[count];
            indices = new ushort[GlobeMath.IndicesPerFace(quads)];
            tints = null;
            for (int i = 0; i < meshes.Length; i++) if (meshes[i]) { Discard(meshes[i]); meshes[i] = null; }
        }

        /// <summary>Goes on with the snapshot for about <paramref name="milliseconds"/>; true once it is complete.</summary>
        public bool Step(double milliseconds)
        {
            if (face >= GlobeMath.Faces) return true;
            long until = Stopwatch.GetTimestamp() + (long)(milliseconds * Stopwatch.Frequency / 1000);
            do
            {
                if (row < quads + 3) Sample(row++);
                else
                {
                    Assemble();
                    row = 0;
                    face++;
                }
            }
            while (face < GlobeMath.Faces && Stopwatch.GetTimestamp() < until);
            return face >= GlobeMath.Faces;
        }

        /// <summary>Reads one row of the current face (with its border) from the planet.</summary>
        private void Sample(int j)
        {
            int width = quads + 3;
            bool mixed = Blend > 0 && field != null;
            if (mixed && tints == null) tints = new Color[width * width];
            for (int i = 0; i < width; i++)
            {
                int at = j * width + i;
                Vector3 n = GlobeMath.Direction(face, i - 1, j - 1, quads);
                float original = field != null ? field.SurfaceRadius(n) : Radius, now = Current(n, original);
                int lake = field != null ? field.WaterBodyAt(n) : -1;
                float depth = GlobeMath.Dry;
                if (lake >= 0 && (water == null || !water.Empty(lake)))
                    depth = Mathf.Max(GlobeMath.Dry, (water != null ? water.Shown(lake) : field.LevelOf(lake)) - now);
                directions[at] = n;
                ground[at] = now;
                mined[at] = original - now;
                wet[at] = depth;
                body[at] = lake;
                relief[at] = n * (Radius + (now - Radius) * ShadedRelief);
                if (mixed) tints[at] = Mixed(n, Mathf.Clamp01(.35f + (now - Radius) / 40));
            }
        }

        /// <summary>Ground colour at <paramref name="n"/> as the mean of its own biome (counted twice) and six places round it.</summary>
        private Color Mixed(Vector3 n, float tone)
        {
            Vector3 side = Vector3.Cross(n, Mathf.Abs(n.y) < .9f ? Vector3.up : Vector3.right).normalized, along = Vector3.Cross(n, side);
            float reach = Blend / Mathf.Max(1, Radius);
            Color sum = GlobeMath.Ground(field.BiomeAt(n), tone) * 2;
            for (int k = 0; k < Ring.Length; k++)
                sum += GlobeMath.Ground(field.BiomeAt(n + (side * Ring[k].x + along * Ring[k].y) * reach), tone);
            return sum / (Ring.Length + 2);
        }

        /// <summary>Radius of the ground now: the original surface, or the floor of what was dug there.</summary>
        private float Current(Vector3 n, float original)
        {
            if (!planet || planet.Data == null || field == null || planet.Data.RemovedCount == 0) return original;
            // Only columns whose upper chunks were touched are looked at (O(1) each).
            if (!Touched(n, original - 1) && !Touched(n, original - 9)) return original;
            float now;
            if (planet.FarShell) now = planet.FarShell.ShownRadius(n) + PlanetFarShell.Sink;
            // Without the far view: a short ray down; a pit deeper than the ray counts as deep as the ray reaches.
            else now = planet.TryGround(n, out var point, out _, out _) ? point.magnitude : original - 20;
            return original - now > GlobeMath.MinedFrom ? now : original;
        }

        private bool Touched(Vector3 n, float radius) =>
            planet.Data.ChunkMinedCells(planet.Data.ChunkKey(Vector3Int.FloorToInt(n * (radius / planet.CellSize)))) > 0;

        /// <summary>Turns the sampled face into its mesh.</summary>
        private void Assemble()
        {
            int width = quads + 3, at = 0;
            for (int j = 1; j <= quads + 1; j++)
            for (int i = 1; i <= quads + 1; i++, at++)
            {
                int s = j * width + i;
                Vector3 n = directions[s];
                Vector3 normal = Vector3.Cross(relief[s + 1] - relief[s - 1], relief[s + width] - relief[s - width]).normalized;
                if (Vector3.Dot(normal, n) < 0) normal = -normal;
                float depth = wet[s], tone = Mathf.Clamp01(.35f + (ground[s] - Radius) / 40);
                // Water stands level on its body, the ground below it is not shown.
                vertices[at] = n * (ground[s] + Mathf.Max(0, depth));
                normals[at] = normal;
                colours[at] = tints != null && Blend > 0
                    ? GlobeMath.Land(tints[s], tone, Vector3.Dot(normal, n), mined[s], depth)
                    : GlobeMath.Land(field != null ? field.BiomeAt(n) : SurfaceBiome.Meadow, tone, Vector3.Dot(normal, n), mined[s], depth);
                Color wave = GlobeMath.Water(field != null && body[s] == field.SeaIndex ? 0 : body[s] == 0 ? 1 : 2, depth);
                waters[at] = new Vector4(wave.r, wave.g, wave.b, depth);
            }
            var mesh = meshes[face];
            bool first = !mesh;
            if (first) mesh = meshes[face] = new Mesh { name = "Weltkugel " + face, indexFormat = IndexFormat.UInt16 };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetColors(colours);
            mesh.SetUVs(0, waters);
            if (first)
            {
                GlobeMath.FillIndices(indices, quads, GlobeMath.RunsOutward(face));
                mesh.SetIndices(indices, MeshTopology.Triangles, 0);
            }
            mesh.RecalculateBounds();
            if (!renderers[face])
            {
                var side = new GameObject("Seite " + face, typeof(MeshFilter), typeof(MeshRenderer));
                side.transform.SetParent(transform, false);
                var made = side.GetComponent<MeshRenderer>();
                made.sharedMaterial = material;
                made.shadowCastingMode = ShadowCastingMode.Off;
                made.receiveShadows = false;
                made.lightProbeUsage = LightProbeUsage.Off;
                made.reflectionProbeUsage = ReflectionProbeUsage.Off;
                renderers[face] = made;
            }
            renderers[face].GetComponent<MeshFilter>().sharedMesh = mesh;
        }

        private static void Discard(Object thing)
        {
            if (Application.isPlaying) Destroy(thing);
            else DestroyImmediate(thing);
        }

        private void OnDestroy()
        {
            foreach (var mesh in meshes) if (mesh) Discard(mesh);
            if (material) Discard(material);
        }
    }
}
