using System.IO;
using System.Linq;
using PlanetHarvest.Art;
using UnityEditor;
using UnityEngine;

namespace PlanetHarvest.Editor
{
    /// <summary>
    /// Import of the building and construction kit models (Tools/Blender/buildings/models_buildings.py, FBX under
    /// Art/Models/Buildings and Art/Models/Construction). Collider proxies become real colliders without renderer:
    /// <c>COL_Box_*</c> a BoxCollider from the mesh bounds, <c>COL_Hull_*</c> a convex MeshCollider (stairs, ramps).
    /// Named points (Bedienpult, Ausgabe, Bucht, Port_In, Port_Out, Ankunft, Start) stay as empty transforms.
    /// The menu entry fills <see cref="BuildingModelSet"/> and links it in the model library. The space elevator has
    /// its own import (<see cref="SpaceElevatorImport"/>), which this tool does not touch.
    /// </summary>
    public sealed class BuildingModelImport : AssetPostprocessor
    {
        public const string BuildingFolder = ModelImportTool.ModelRoot + "/Buildings";
        public const string KitFolder = ModelImportTool.ModelRoot + "/Construction";
        public const string SetPath = "Assets/_Game/ScriptableObjects/BuildingModels.asset";
        private const string BoxPrefix = BuildingModelSet.ColliderPrefix + "Box_";

        public static bool IsBuildingAsset(string path)
        {
            if (string.IsNullOrEmpty(path) || !path.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase)) return false;
            path = path.Replace('\\', '/');
            return path.StartsWith(BuildingFolder + "/", System.StringComparison.Ordinal) ||
                path.StartsWith(KitFolder + "/", System.StringComparison.Ordinal) ||
                // The orbital station brings collider proxies of the same kind (walls, floors, desks).
                path == StationModelImport.ModelPath;
        }

        private void OnPreprocessModel()
        {
            if (!IsBuildingAsset(assetPath)) return;
            var importer = (ModelImporter)assetImporter;
            importer.globalScale = 1;
            importer.useFileScale = true;
            importer.addCollider = false;
            importer.importNormals = ModelImporterNormals.Import;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
            // Convex hull colliders are cooked from these meshes.
            importer.isReadable = true;
            importer.importAnimation = false;
        }

        private void OnPostprocessModel(GameObject root)
        {
            if (!IsBuildingAsset(assetPath)) return;
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                if (child == root.transform || !child.name.StartsWith(BuildingModelSet.ColliderPrefix, System.StringComparison.Ordinal))
                    continue;
                var filter = child.GetComponent<MeshFilter>();
                var mesh = filter ? filter.sharedMesh : null;
                if (mesh)
                {
                    if (child.name.StartsWith(BoxPrefix, System.StringComparison.Ordinal))
                    {
                        var box = child.gameObject.AddComponent<BoxCollider>();
                        box.center = mesh.bounds.center;
                        box.size = mesh.bounds.size;
                    }
                    else
                    {
                        var hull = child.gameObject.AddComponent<MeshCollider>();
                        hull.sharedMesh = mesh;
                        hull.convex = true;
                    }
                }
                var renderer = child.GetComponent<MeshRenderer>();
                if (renderer) Object.DestroyImmediate(renderer);
                if (filter) Object.DestroyImmediate(filter);
            }
        }

        /// <summary>
        /// Reimports the building models with the rules above, stores them by name in the <see cref="BuildingModelSet"/>
        /// asset and links that in the model library. Returns the number of models in the set.
        /// </summary>
        [MenuItem("Planet Harvest/Modelle/Gebäudemodelle importieren")]
        public static int Import()
        {
            var folders = new[] { BuildingFolder, KitFolder }.Where(AssetDatabase.IsValidFolder).ToArray();
            if (folders.Length == 0) throw new DirectoryNotFoundException(BuildingFolder);
            var paths = AssetDatabase.FindAssets("t:Model", folders).Select(AssetDatabase.GUIDToAssetPath)
                .Where(IsBuildingAsset).Distinct().OrderBy(p => p, System.StringComparer.Ordinal).ToList();
            foreach (var path in paths) AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var models = paths.Select(AssetDatabase.LoadAssetAtPath<GameObject>).Where(m => m).ToArray();

            var set = AssetDatabase.LoadAssetAtPath<BuildingModelSet>(SetPath);
            if (!set)
            {
                set = ScriptableObject.CreateInstance<BuildingModelSet>();
                AssetDatabase.CreateAsset(set, SetPath);
            }
            set.Assign(models);
            EditorUtility.SetDirty(set);

            var library = AssetDatabase.LoadAssetAtPath<ModelLibrary>(ModelImportTool.LibraryPath);
            if (!library) throw new FileNotFoundException(ModelImportTool.LibraryPath);
            var so = new SerializedObject(library);
            so.FindProperty("buildings").objectReferenceValue = set;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(library);
            // The area sweeper is a gameplay model of the library (GameModel.AreaSweeper).
            ModelImportTool.FillLibrary();
            AssetDatabase.SaveAssets();
            Debug.Log($"Gebäudemodelle: {models.Length} Modelle in {SetPath} eingetragen.");
            return models.Length;
        }
    }
}
