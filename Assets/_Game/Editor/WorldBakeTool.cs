using System.IO;
using PlanetHarvest.Planets;
using UnityEditor;
using UnityEngine;

namespace PlanetHarvest.Editor
{
    /// <summary>
    /// Explicit, reproducible bake of the shared base world (ENTSCHEIDUNGEN.md #95). Writes
    /// Assets/_Game/World/Kuestenplanet.bytes (a TextAsset shipped in the player build through StarterEarth) and assigns
    /// it to the planet settings. A bake never runs implicitly: changing the generator changes nothing until someone
    /// re-bakes on purpose, and the new hash then makes older saves ask for the matching base.
    /// Batch: Unity -batchmode -quit -projectPath . -executeMethod PlanetHarvest.Editor.WorldBakeTool.BakeFromCommandLine
    /// </summary>
    public static class WorldBakeTool
    {
        public const string Folder = "Assets/_Game/World";
        public const string WorldPath = Folder + "/Kuestenplanet.bytes";
        public const string SettingsPath = "Assets/_Game/ScriptableObjects/StarterEarth.asset";

        [MenuItem("Planet Harvest/Welt/Küstenplanet neu backen")]
        public static void BakeMenu()
        {
            if (!EditorUtility.DisplayDialog("Küstenplanet neu backen",
                    "Die Grundwelt wird neu erzeugt und ersetzt Kuestenplanet.bytes. Ändert sich der Inhalt, passen bestehende " +
                    "Spielstände nicht mehr zur Basis (sie bleiben erhalten). Fortfahren?", "Backen", "Abbrechen")) return;
            var report = Bake();
            EditorUtility.DisplayDialog("Küstenplanet", report, "OK");
        }

        /// <summary>
        /// Equirectangular overview of a world (water depth, biomes, relief, structures black, land belt red) and the
        /// key measurements as text. Used for the acceptance report.
        /// </summary>
        public static string RenderMap(BakedWorld world, string path, int width = 1440)
        {
            var field = new EarthPlanetField(world);
            int height = width / 2;
            var tex = new Texture2D(width, height);
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float lat = 90 - (y + .5f) * 180f / height, lon = (x + .5f) * 360f / width - 180;
                Vector3 n = Direction(lat, lon);
                float h = world.Height(n);
                int body = field.WaterBodyAt(n);
                Color c;
                if (body >= 0 && field.SurfaceRadius(n) < field.LevelOf(body))
                    c = Color.Lerp(new Color(.45f, .85f, 1f), new Color(0, .12f, .45f), Mathf.Clamp01((field.LevelOf(body) - field.SurfaceRadius(n)) / 18f));
                else
                {
                    Color b;
                    switch (field.BiomeAt(n))
                    {
                        case SurfaceBiome.Shore: b = new Color(.92f, .82f, .52f); break;
                        case SurfaceBiome.RockField: b = new Color(.52f, .46f, .62f); break;
                        case SurfaceBiome.GlowMarsh: b = new Color(.3f, .9f, .75f); break;
                        case SurfaceBiome.MushroomForest: b = new Color(.88f, .52f, .3f); break;
                        case SurfaceBiome.CrystalSteppe: b = new Color(.9f, .62f, .92f); break;
                        case SurfaceBiome.Highland: b = new Color(.62f, .6f, .42f); break;
                        case SurfaceBiome.TentacleJungle: b = new Color(.2f, .6f, .35f); break;
                        case SurfaceBiome.SporeFields: b = new Color(.72f, .82f, .3f); break;
                        case SurfaceBiome.DeepForest: b = new Color(.12f, .42f, .2f); break;
                        default: b = new Color(.45f, .75f, .3f); break;
                    }
                    c = b * Mathf.Lerp(.5f, 1.25f, Mathf.InverseLerp(-2, 34, h));
                    if (Mathf.Abs(n.z) < .004f) c = Color.red;
                }
                c.a = 1;
                tex.SetPixel(x, height - 1 - y, c);
            }
            void Mark(Vector3 p, Color color, int size)
            {
                Vector3 n = p.normalized;
                float lat = Mathf.Asin(n.y) * Mathf.Rad2Deg, lon = Mathf.Atan2(n.x, n.z) * Mathf.Rad2Deg;
                int px = (int)((lon + 180) / 360f * width), py = height - 1 - (int)((90 - lat) / 180f * height);
                for (int dx = -size; dx <= size; dx++)
                for (int dy = -size; dy <= size; dy++)
                    if (px + dx >= 0 && px + dx < width && py + dy >= 0 && py + dy < height) tex.SetPixel(px + dx, py + dy, color);
            }
            foreach (var s in world.Structures) Mark(s.Position, Color.black, 0);
            foreach (var s in world.Sites) Mark(s.Position, Color.white, 1);
            foreach (var p in world.Route) Mark(p, new Color(1, .3f, 0), 0);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            var share = CoastWorldSurvey.WaterShare(field);
            var text = new System.Text.StringBuilder();
            for (int i = 0; i < field.Lakes.Count; i++) text.Append($"{field.Lakes[i].Name}: {share[i] * 100:F1} % · ");
            text.Append($"Höhen {world.GlobalMin:F1}..{world.GlobalMax:F1} m");
            return text.ToString();
        }

        /// <summary>Top-down detail map (hill-shaded height, water, structures) of a square round a direction.</summary>
        public static void RenderLocal(BakedWorld world, Vector3 centre, float halfMetres, string path, int size = 512)
        {
            var field = new EarthPlanetField(world);
            Vector3 up = centre.normalized;
            Vector3 north = Vector3.ProjectOnPlane(Vector3.up, up);
            if (north.sqrMagnitude < 1e-4f) north = Vector3.ProjectOnPlane(Vector3.forward, up);
            north.Normalize();
            Vector3 east = Vector3.Cross(up, north);
            var tex = new Texture2D(size, size);
            float scale = 2 * halfMetres / size;
            var heights = new float[size, size];
            var dirs = new Vector3[size, size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                Vector3 d = (up * world.Radius + east * ((x - size / 2) * scale) + north * ((y - size / 2) * scale)).normalized;
                dirs[x, y] = d;
                heights[x, y] = world.Height(d);
            }
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                Vector3 d = dirs[x, y];
                float h = heights[x, y];
                float dx = heights[Mathf.Min(size - 1, x + 1), y] - heights[Mathf.Max(0, x - 1), y];
                float dy = heights[x, Mathf.Min(size - 1, y + 1)] - heights[x, Mathf.Max(0, y - 1)];
                float shade = Mathf.Clamp01(.75f + (-dx + dy) / (4 * scale) * .25f);
                int body = field.WaterBodyAt(d);
                Color c;
                if (body >= 0 && world.Radius + h < field.LevelOf(body))
                    c = Color.Lerp(new Color(.45f, .85f, 1f), new Color(0, .12f, .45f), Mathf.Clamp01((field.LevelOf(body) - world.Radius - h) / 18f));
                else
                {
                    float t = Mathf.InverseLerp(-2, 34, h);
                    c = Color.Lerp(new Color(.35f, .6f, .25f), new Color(.85f, .8f, .7f), t) * shade;
                    if (Mathf.Abs(Mathf.Repeat(h, 2f)) < .12f) c *= .8f;
                }
                c.a = 1;
                tex.SetPixel(x, y, c);
            }
            foreach (var s in world.Structures)
            {
                Vector3 p = s.Position.normalized * world.Radius - up * world.Radius;
                int px = Mathf.RoundToInt(Vector3.Dot(p, east) / scale) + size / 2, py = Mathf.RoundToInt(Vector3.Dot(p, north) / scale) + size / 2;
                Vector3 fwd = s.Rotation * Vector3.forward;
                for (int k = 0; k < 6; k++)
                {
                    int qx = px + Mathf.RoundToInt(Vector3.Dot(fwd, east) * k), qy = py + Mathf.RoundToInt(Vector3.Dot(fwd, north) * k);
                    if (qx >= 0 && qx < size && qy >= 0 && qy < size) tex.SetPixel(qx, qy, k == 0 ? Color.red : Color.black);
                }
            }
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        public static Vector3 Direction(float lat, float lon)
        {
            float a = lat * Mathf.Deg2Rad, o = lon * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(a) * Mathf.Sin(o), Mathf.Sin(a), Mathf.Cos(a) * Mathf.Cos(o));
        }

        /// <summary>Generates without writing (diagnostics): map and measurements.</summary>
        public static string Preview(string path)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var world = CoastWorldGenerator.Generate(CoastWorldGenerator.DefaultSeed, CoastWorldGenerator.DefaultRadius, CoastWorldGenerator.DefaultFaceSize, false);
            double seconds = watch.Elapsed.TotalSeconds;
            return $"{seconds:F1} s · " + RenderMap(world, path);
        }

        public static void BakeFromCommandLine()
        {
            Debug.Log(Bake());
        }

        /// <summary>Bakes, writes and assigns the world; returns a short report (base version, size, time).</summary>
        public static string Bake()
        {
            var settings = AssetDatabase.LoadAssetAtPath<EarthPlanetSettings>(SettingsPath);
            if (!settings) throw new FileNotFoundException(SettingsPath);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            BakedWorld world;
            try
            {
                world = CoastWorldGenerator.Generate(settings.Seed, CoastWorldGenerator.DefaultRadius, CoastWorldGenerator.DefaultFaceSize, true,
                    (step, progress) => EditorUtility.DisplayProgressBar("Küstenplanet backen", step, progress));
            }
            finally { EditorUtility.ClearProgressBar(); }
            byte[] bytes = world.Write();
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/_Game", "World");
            string full = Path.GetFullPath(WorldPath);
            byte[] old = File.Exists(full) ? File.ReadAllBytes(full) : null;
            bool changed = old == null || !System.Linq.Enumerable.SequenceEqual(old, bytes);
            if (changed)
            {
                File.WriteAllBytes(full, bytes);
                AssetDatabase.ImportAsset(WorldPath, ImportAssetOptions.ForceUpdate);
            }
            var asset = AssetDatabase.LoadAssetAtPath<TextAsset>(WorldPath);
            EarthPlanetSettings.ClearCache();
            if (settings.BakedWorldAsset != asset)
            {
                settings.AssignBakedWorld(asset);
                var so = new SerializedObject(settings);
                so.FindProperty("radius").intValue = world.Radius;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(settings);
                AssetDatabase.SaveAssets();
            }
            return $"Küstenplanet {world.BaseVersion}: r {world.Radius} m, {bytes.Length / 1024} KiB, {world.SolidCells:N0} feste Zellen, " +
                   $"{world.Structures.Count} Bauteile, {world.Sites.Count} Orte, {world.Carves.Count} Höhlenkapseln, {world.Boxes.Count} Quader, " +
                   $"{world.Veins.Count} Adern, {(changed ? "neu geschrieben" : "unverändert")}, {watch.Elapsed.TotalSeconds:F1} s";
        }
    }
}
