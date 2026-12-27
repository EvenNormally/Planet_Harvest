using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using PlanetHarvest.Planets;
using UnityEditor;
using UnityEngine;

namespace PlanetHarvest.Editor
{
    /// <summary>
    /// Writes the shipped planet as plain arrays for the stand-in of the trailer (Tools/Blender/trailer): per cube face the
    /// surface radius, the biome and the water body of every sample at twice the baked resolution, and a JSON with the
    /// mapping, the water levels and the places that must keep their shape. Edit mode, no scene needed.
    /// </summary>
    public static class TrailerExport
    {
        public const string SettingsPath = "Assets/_Game/ScriptableObjects/StarterEarth.asset";
        public const string Folder = "Builds/Trailer2/ersatzplanet/basis";

        [MenuItem("Planet Harvest/Trailer/Planetendaten für den Ersatzplaneten schreiben")]
        public static void WriteMenu() => Debug.Log(Write(1280));

        public static string Write(int n)
        {
            var settings = AssetDatabase.LoadAssetAtPath<EarthPlanetSettings>(SettingsPath);
            var field = settings.CreateField();
            var world = field.Baked;
            Directory.CreateDirectory(Folder);
            int side = n + 1;
            for (int face = 0; face < 6; face++)
            {
                var radius = new float[side * side];
                var biome = new byte[side * side];
                var water = new byte[side * side];
                int f = face;
                Parallel.For(0, side, i =>
                {
                    for (int j = 0; j < side; j++)
                    {
                        Vector3 d = BakedWorld.SampleDirection(f, i, j, n);
                        int k = i * side + j;
                        radius[k] = field.SurfaceRadius(d);
                        biome[k] = (byte)field.BiomeAt(d);
                        int body = field.WaterBodyAt(d);
                        water[k] = body < 0 ? (byte)255 : (byte)body;
                    }
                });
                var raw = new byte[radius.Length * 4];
                System.Buffer.BlockCopy(radius, 0, raw, 0, raw.Length);
                File.WriteAllBytes(Path.Combine(Folder, $"face{face}.radius.f32"), raw);
                File.WriteAllBytes(Path.Combine(Folder, $"face{face}.biome.u8"), biome);
                File.WriteAllBytes(Path.Combine(Folder, $"face{face}.water.u8"), water);
            }

            var c = CultureInfo.InvariantCulture;
            var json = new StringBuilder();
            json.Append("{\n");
            json.Append($"  \"world\": \"{world.BaseVersion}\",\n  \"n\": {n},\n  \"side\": {side},\n");
            json.Append($"  \"radius\": {field.Radius.ToString(c)},\n  \"bakedFaceSize\": {world.FaceSize},\n");
            json.Append("  \"order\": \"index = i * side + j; direction = normalize(N + U*tan((2i/n-1)*pi/4) + V*tan((2j/n-1)*pi/4)); Unity axes (x right, y up, z forward, left-handed), metres from the planet centre\",\n");
            json.Append("  \"faceN\": [[1,0,0],[-1,0,0],[0,1,0],[0,-1,0],[0,0,1],[0,0,-1]],\n");
            json.Append("  \"faceU\": [[0,0,1],[0,0,-1],[1,0,0],[1,0,0],[-1,0,0],[1,0,0]],\n");
            json.Append("  \"faceV\": [[0,1,0],[0,1,0],[0,0,1],[0,0,-1],[0,1,0],[0,1,0]],\n");
            json.Append("  \"biomes\": [");
            var names = System.Enum.GetNames(typeof(SurfaceBiome));
            for (int i = 0; i < names.Length; i++) json.Append(i > 0 ? ", " : "").Append('"').Append(names[i]).Append('"');
            json.Append("],\n  \"water\": [");
            for (int i = 0; i < field.Lakes.Count; i++)
                json.Append(i > 0 ? ", " : "").Append($"{{\"index\": {i}, \"level\": {field.LevelOf(i).ToString(c)}, \"sea\": {(i == field.SeaIndex ? "true" : "false")}}}");
            json.Append("],\n");
            Vector3 spawn = field.SpawnDirection;
            Vector3 cannon = (spawn * field.Radius + new Vector3(32, 0, 32)).normalized;
            json.Append($"  \"spawn\": {V(spawn)},\n  \"cannon\": {V(cannon)},\n");
            json.Append("  \"sites\": [");
            for (int i = 0; i < world.Sites.Count; i++)
                json.Append(i > 0 ? ",\n    " : "\n    ").Append($"{{\"name\": \"{world.Sites[i].Name}\", \"position\": {V(world.Sites[i].Position)}}}");
            json.Append("\n  ],\n  \"structures\": [");
            for (int i = 0; i < world.Structures.Count; i++)
            {
                var s = world.Structures[i];
                json.Append(i > 0 ? ",\n    " : "\n    ")
                    .Append($"{{\"model\": \"{s.Model}\", \"group\": \"{s.Group}\", \"scale\": {s.Scale.ToString(c)}, \"position\": {V(s.Position)}}}");
            }
            json.Append("\n  ]\n}\n");
            File.WriteAllText(Path.Combine(Folder, "basis.json"), json.ToString());
            return $"{world.BaseVersion}: 6 x {side} x {side} nach {Path.GetFullPath(Folder)}";
        }

        private static string V(Vector3 v)
        {
            var c = CultureInfo.InvariantCulture;
            return $"[{v.x.ToString("R", c)}, {v.y.ToString("R", c)}, {v.z.ToString("R", c)}]";
        }
    }
}
