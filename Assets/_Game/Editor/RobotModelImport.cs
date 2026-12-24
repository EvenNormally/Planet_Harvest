using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PlanetHarvest.Art;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetHarvest.Editor
{
    /// <summary>
    /// Import of the three mining robots (Tools/Blender/roboter, one manifest/&lt;Name&gt;.json per model). The models keep their
    /// nested joints and move by code (<see cref="Machines.RobotRig"/>), so they have no clips. Every part carries its simpler
    /// versions <c>&lt;Part&gt;__L1</c> and <c>__L2</c> as children; the import puts them into one LODGroup on the root of the model
    /// itself, so the FBX stays the asset everybody refers to (GUIDs and file ids do not change).
    /// Batch mode: <c>-executeMethod PlanetHarvest.Editor.RobotModelImport.Import</c>.
    /// </summary>
    public sealed class RobotModelImport : AssetPostprocessor
    {
        public const string ManifestFolder = "Tools/Blender/roboter/manifest";
        /// <summary>
        /// The water buildings (Tools/Blender/pumpen) are built with the same kit: nested moving parts, three levels of detail,
        /// Z-up export. They get the rules of this import on top of the colliders of <see cref="BuildingModelImport"/>.
        /// </summary>
        public const string PumpManifestFolder = "Tools/Blender/pumpen/manifest";
        /// <summary>The logistics buildings (Tools/Blender/logistics: merger, sorter, drone stations) use the pump kit too.</summary>
        public const string LogisticsManifestFolder = "Tools/Blender/logistics/manifest";
        /// <summary>The rebuilt vehicles and buildings (Tools/Blender/fahrzeuge, Tools/Blender/gebaeude) follow the same rules.</summary>
        public const string VehicleManifestFolder = "Tools/Blender/fahrzeuge/manifest";
        public const string BuildingManifestFolder = "Tools/Blender/gebaeude/manifest";
        /// <summary>The construction parts (Tools/Blender/konstruktion: plates, stairs, walls, posts) are built with the building kit.</summary>
        public const string ConstructionManifestFolder = "Tools/Blender/konstruktion/manifest";
        /// <summary>The orbital station (Tools/Blender/station) is one model of the building kit: same levels, same export.</summary>
        public const string StationManifestFolder = "Tools/Blender/station/manifest";
        /// <summary>Endings of the simpler parts.</summary>
        public const string FirstSuffix = "__L1", SecondSuffix = "__L2";
        /// <summary>Share of the screen height a level is shown down to (lodBias 1); below the last one the robot disappears.</summary>
        private static readonly float[] Heights = { .28f, .09f, .006f };
        /// <summary>Parts smaller than this share of the model cast no shadow.</summary>
        private const float ShadowShare = .06f;

        [Serializable]
        public sealed class RobotEntry
        {
            public string name;
            public string fbx;
        }

        /// <summary>Manifest name → slot of the model library.</summary>
        private static readonly (string name, GameModel model)[] Slots =
        {
            ("DrillRobot", GameModel.DrillRobot), ("Machine_AreaSweeper", GameModel.AreaSweeper), ("MiningMech", GameModel.MiningMech)
        };

        private static HashSet<string> paths;

        public static List<RobotEntry> Load()
        {
            string root = Path.GetDirectoryName(Application.dataPath);
            return new[] { ManifestFolder, PumpManifestFolder, LogisticsManifestFolder, VehicleManifestFolder, BuildingManifestFolder, ConstructionManifestFolder, StationManifestFolder }.Select(f => Path.Combine(root, f)).Where(Directory.Exists)
                .SelectMany(f => Directory.GetFiles(f, "*.json").OrderBy(p => p, StringComparer.Ordinal))
                .Select(p => JsonUtility.FromJson<RobotEntry>(File.ReadAllText(p))).Where(r => r != null && !string.IsNullOrEmpty(r.fbx)).ToList();
        }

        /// <summary>Model of the robot kit. The manifests are read once per domain (the question comes with every imported model).</summary>
        public static bool IsRobotModel(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            paths ??= new HashSet<string>(Load().Select(r => r.fbx.Replace('\\', '/')), StringComparer.Ordinal);
            return paths.Contains(path.Replace('\\', '/'));
        }

        /// <summary>After <see cref="BuildingModelImport"/>, which also configures the sweeper's folder.</summary>
        public override int GetPostprocessOrder() => 10;

        private void OnPreprocessModel()
        {
            if (!IsRobotModel(assetPath)) return;
            var importer = (ModelImporter)assetImporter;
            importer.globalScale = 1;
            importer.useFileScale = true;
            // Exported in Blender's Z-up space like the tools (ToolModelImport.IsKitModel): every joint ends up without rotation.
            importer.bakeAxisConversion = true;
            importer.addCollider = false;
            importer.importNormals = ModelImporterNormals.Import;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importAnimation = false;
            importer.animationType = ModelImporterAnimationType.None;
            if (importer.clipAnimations.Length > 0) importer.clipAnimations = new ModelImporterClipAnimation[0];
            importer.isReadable = false;
        }

        private void OnPostprocessModel(GameObject root)
        {
            if (IsRobotModel(assetPath)) BuildLevels(root);
        }

        /// <summary>0 = full model, 1 and 2 = simpler versions.</summary>
        private static int LevelOf(string part) =>
            part.EndsWith(FirstSuffix, StringComparison.Ordinal) ? 1 : part.EndsWith(SecondSuffix, StringComparison.Ordinal) ? 2 : 0;

        private static void BuildLevels(GameObject root)
        {
            var levels = new[] { new List<Renderer>(), new List<Renderer>(), new List<Renderer>() };
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            float largest = 0;
            foreach (var renderer in renderers) largest = Mathf.Max(largest, renderer.bounds.size.magnitude);
            foreach (var renderer in renderers)
            {
                levels[LevelOf(renderer.name)].Add(renderer);
                if (renderer.bounds.size.magnitude < largest * ShadowShare) renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
            if (levels.Any(l => l.Count == 0)) return;
            var group = root.GetComponent<LODGroup>();
            if (!group) group = root.AddComponent<LODGroup>();
            group.SetLODs(levels.Select((l, i) => new LOD(Heights[i], l.ToArray())).ToArray());
            group.RecalculateBounds();
        }

        [MenuItem("Planet Harvest/Modelle/Roboter importieren")]
        private static void ImportMenu() => Import();

        /// <summary>
        /// Reimports the robots of the manifests with the rules above, enters them in the model library and cleans their old
        /// preview prefabs. Throws when a model is missing (batch mode then ends with an error).
        /// </summary>
        public static void Import()
        {
            paths = null;
            var robots = Load();
            foreach (var (name, _) in Slots)
                if (robots.All(r => r.name != name)) throw new FileNotFoundException($"{ManifestFolder}/{name}.json");
            foreach (var robot in robots) AssetDatabase.ImportAsset(robot.fbx, ImportAssetOptions.ForceUpdate);

            var library = AssetDatabase.LoadAssetAtPath<ModelLibrary>(ModelImportTool.LibraryPath);
            if (!library) throw new FileNotFoundException(ModelImportTool.LibraryPath);
            var so = new SerializedObject(library);
            int assigned = 0;
            foreach (var (name, model) in Slots)
            {
                string path = robots.First(r => r.name == name).fbx;
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (!asset) throw new FileNotFoundException(path);
                if (!asset.GetComponent<LODGroup>()) Debug.LogWarning($"Roboterimport: {path} hat keine Detailstufen ({FirstSuffix}, {SecondSuffix}).");
                var slot = Slot(so, model);
                if (slot.objectReferenceValue == asset) continue;
                slot.objectReferenceValue = asset;
                assigned++;
            }
            if (so.ApplyModifiedPropertiesWithoutUndo()) EditorUtility.SetDirty(library);
            int prefabs = robots.Count(r => CleanPrefab(r.name));
            AssetDatabase.SaveAssets();
            Debug.Log($"Roboterimport: {robots.Count} Modelle neu importiert, {assigned} Einträge der Modellbibliothek geändert, " +
                $"{prefabs} Vorschau-Prefabs bereinigt. Danach die Symbole neu erzeugen (IconBaker).");
        }

        private static SerializedProperty Slot(SerializedObject library, GameModel model)
        {
            if (model == GameModel.DrillRobot) return library.FindProperty("drillRobot");
            var more = library.FindProperty("more");
            int index = (int)model - (int)GameModel.LaserPick;
            while (more.arraySize <= index)
            {
                // A new element copies the last one: clear it.
                more.arraySize++;
                more.GetArrayElementAtIndex(more.arraySize - 1).objectReferenceValue = null;
            }
            return more.GetArrayElementAtIndex(index);
        }

        /// <summary>The preview prefab of the old model played a clip; the new one is moved by code only.</summary>
        private static bool CleanPrefab(string name)
        {
            string path = AssetDatabase.FindAssets(name + " t:Prefab", new[] { ModelImportTool.PrefabRoot }).Select(AssetDatabase.GUIDToAssetPath)
                .FirstOrDefault(p => Path.GetFileNameWithoutExtension(p) == name);
            if (path == null) return false;
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var animator = root.GetComponent<Animator>();
                if (!animator) return false;
                UnityEngine.Object.DestroyImmediate(animator);
                PrefabUtility.SaveAsPrefabAsset(root, path);
                return true;
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }
}
