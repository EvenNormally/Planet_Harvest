using System.IO;
using System.Linq;
using PlanetHarvest.Planets;
using UnityEditor;
using UnityEngine;

namespace PlanetHarvest.Editor
{
    /// <summary>
    /// Bakes the planet of the test world (<see cref="TestWorldGenerator"/>) into its own asset. The coast planet and
    /// StarterEarth are never touched; only the test ground scene refers to these assets.
    /// </summary>
    public static class TestWorldBakeTool
    {
        public const string WorldPath = WorldBakeTool.Folder + "/Testwelt.bytes";
        public const string SettingsPath = "Assets/_Game/ScriptableObjects/TestWorld.asset";
        public const string PlanetId = "testwelt";

        [MenuItem("Planet Harvest/Welt/Testwelt backen")]
        public static void BakeMenu() => Debug.Log(Bake());

        /// <summary>Bakes, writes and assigns the test world; returns a short report.</summary>
        public static string Bake()
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var world = TestWorldGenerator.Generate();
            byte[] bytes = world.Write();
            string full = Path.GetFullPath(WorldPath);
            bool changed = !File.Exists(full) || !File.ReadAllBytes(full).SequenceEqual(bytes);
            if (changed)
            {
                File.WriteAllBytes(full, bytes);
                AssetDatabase.ImportAsset(WorldPath, ImportAssetOptions.ForceUpdate);
            }
            var asset = AssetDatabase.LoadAssetAtPath<TextAsset>(WorldPath);
            EarthPlanetSettings.ClearCache();
            var settings = AssetDatabase.LoadAssetAtPath<EarthPlanetSettings>(SettingsPath);
            if (!settings)
            {
                settings = ScriptableObject.CreateInstance<EarthPlanetSettings>();
                AssetDatabase.CreateAsset(settings, SettingsPath);
            }
            var so = new SerializedObject(settings);
            so.FindProperty("planetId").stringValue = PlanetId;
            so.FindProperty("seed").intValue = world.Seed;
            so.FindProperty("radius").intValue = world.Radius;
            so.FindProperty("bakedWorld").objectReferenceValue = asset;
            if (so.ApplyModifiedPropertiesWithoutUndo()) AssetDatabase.SaveAssetIfDirty(settings);
            return $"Testwelt {world.BaseVersion}: {bytes.Length / 1024} KiB, {world.SolidCells:N0} feste Zellen, {world.Sites.Count} Orte, " +
                   $"{world.Boxes.Count} Quader, {world.Veins.Count} Vorkommen, {(changed ? "neu geschrieben" : "unverändert")}, {watch.Elapsed.TotalSeconds:F1} s";
        }
    }
}
