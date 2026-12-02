using System.Collections.Generic;
using System.IO;
using System.Linq;
using PlanetHarvest.Art;
using UnityEditor;
using UnityEngine;

namespace PlanetHarvest.Editor
{
    /// <summary>
    /// Imports the three Küstenplanet model packages (BlenderExports/FBX/CoastHarbor, CoastLocks, CoastHighTown) into
    /// Assets/_Game/Art/Models/Coast, builds prefabs (finish/glow materials, COL_* proxies become hidden MeshColliders)
    /// and fills ScriptableObjects/CoastModels.asset, which ModelLibrary references. Existing .meta files are kept, so
    /// re-imports keep their GUIDs.
    /// </summary>
    public static class CoastModelImport
    {
        public const string ExportRoot = @"E:\Planet_Miner\BlenderExports\FBX";
        public static readonly string[] Categories = { "CoastHarbor", "CoastLocks", "CoastHighTown" };
        public const string ModelFolder = ModelImportTool.ModelRoot + "/Coast";
        public const string PrefabFolder = ModelImportTool.PrefabRoot + "/Coast";
        public const string SetPath = "Assets/_Game/ScriptableObjects/CoastModels.asset";

        [MenuItem("Planet Harvest/Modelle/Küstenstädte importieren")]
        public static void ImportMenu() => Debug.Log(Import());

        public static string Import(bool copy = true)
        {
            EnsureFolder(ModelImportTool.ModelRoot, "Coast");
            EnsureFolder(ModelImportTool.PrefabRoot, "Coast");
            var fbxPaths = new List<string>();
            foreach (var category in Categories)
            {
                EnsureFolder(ModelFolder, category);
                string source = Path.Combine(ExportRoot, category);
                if (copy && Directory.Exists(source))
                    foreach (var file in Directory.GetFiles(source, "*.fbx"))
                    {
                        string target = $"{ModelFolder}/{category}/{Path.GetFileName(file)}";
                        string full = Path.GetFullPath(target);
                        if (!File.Exists(full) || !File.ReadAllBytes(full).SequenceEqual(File.ReadAllBytes(file))) File.Copy(file, full, true);
                    }
                AssetDatabase.Refresh();
                fbxPaths.AddRange(Directory.GetFiles(Path.GetFullPath($"{ModelFolder}/{category}"), "*.fbx")
                    .Select(p => $"{ModelFolder}/{category}/{Path.GetFileName(p)}"));
            }
            foreach (var path in fbxPaths) Configure(path);
            var finish = AssetDatabase.LoadAssetAtPath<Material>(ModelImportTool.FinishPath);
            var glow = AssetDatabase.LoadAssetAtPath<Material>(ModelImportTool.GlowPath);
            var prefabs = new List<GameObject>();
            int colliders = 0;
            foreach (var path in fbxPaths.OrderBy(p => p)) prefabs.Add(BuildPrefab(path, finish, glow, ref colliders));
            var set = AssetDatabase.LoadAssetAtPath<CoastModelSet>(SetPath);
            if (!set)
            {
                set = ScriptableObject.CreateInstance<CoastModelSet>();
                AssetDatabase.CreateAsset(set, SetPath);
            }
            set.Assign(prefabs.ToArray());
            EditorUtility.SetDirty(set);
            var library = AssetDatabase.LoadAssetAtPath<ModelLibrary>(ModelImportTool.LibraryPath);
            if (library)
            {
                var so = new SerializedObject(library);
                so.FindProperty("coast").objectReferenceValue = set;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(library);
            }
            AssetDatabase.SaveAssets();
            return $"Küstenmodelle: {prefabs.Count} Prefabs, {colliders} Kollisionskörper";
        }

        private static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + name)) AssetDatabase.CreateFolder(parent, name);
        }

        private static void Configure(string path)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            if (importer == null) return;
            bool changed = false;
            void Set<T>(T current, T wanted, System.Action<T> apply)
            {
                if (EqualityComparer<T>.Default.Equals(current, wanted)) return;
                apply(wanted);
                changed = true;
            }
            Set(importer.globalScale, 1f, v => importer.globalScale = v);
            Set(importer.useFileScale, true, v => importer.useFileScale = v);
            Set(importer.bakeAxisConversion, false, v => importer.bakeAxisConversion = v);
            Set(importer.addCollider, false, v => importer.addCollider = v);
            Set(importer.importNormals, ModelImporterNormals.Import, v => importer.importNormals = v);
            Set(importer.materialImportMode, ModelImporterMaterialImportMode.ImportStandard, v => importer.materialImportMode = v);
            Set(importer.materialLocation, ModelImporterMaterialLocation.InPrefab, v => importer.materialLocation = v);
            // Collision proxies become MeshColliders at run time on every platform.
            Set(importer.isReadable, true, v => importer.isReadable = v);
            Set(importer.importAnimation, false, v => importer.importAnimation = v);
            Set(importer.animationType, ModelImporterAnimationType.None, v => importer.animationType = v);
            if (changed) importer.SaveAndReimport();
        }

        private static GameObject BuildPrefab(string fbxPath, Material finish, Material glow, ref int colliders)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            string prefabPath = $"{PrefabFolder}/{model.name}.prefab";
            var root = (GameObject)PrefabUtility.InstantiatePrefab(model);
            try
            {
                PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    var go = filter.gameObject;
                    if (go.name.StartsWith("COL_"))
                    {
                        var collider = go.AddComponent<MeshCollider>();
                        collider.sharedMesh = filter.sharedMesh;
                        Object.DestroyImmediate(go.GetComponent<MeshRenderer>());
                        Object.DestroyImmediate(filter);
                        colliders++;
                        continue;
                    }
                    var renderer = go.GetComponent<MeshRenderer>();
                    if (!renderer) continue;
                    var names = renderer.sharedMaterials;
                    var slots = new Material[Mathf.Max(1, names.Length)];
                    for (int i = 0; i < slots.Length; i++)
                        slots[i] = i < names.Length && names[i] && ModelImportTool.IsGlowName(names[i].name) ? glow : finish;
                    renderer.sharedMaterials = slots;
                    // The game generates the observatory relief from the baked terrain.
                    if (go.name == "Relief") go.SetActive(false);
                }
                var saved = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                return saved;
            }
            finally { Object.DestroyImmediate(root); }
        }
    }
}
