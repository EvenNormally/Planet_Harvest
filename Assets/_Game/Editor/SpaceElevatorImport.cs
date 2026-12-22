using System.Collections.Generic;
using System.IO;
using System.Linq;
using PlanetHarvest.Art;
using PlanetHarvest.Logistics;
using UnityEditor;
using UnityEngine;

namespace PlanetHarvest.Editor
{
    /// <summary>
    /// Import of the orbital cannon (Tools/Blender/kanone, k_build.py; the same conventions as the space elevator v4 it
    /// replaced): uniform scale
    /// <see cref="SpaceElevatorModel.Scale"/>, Blender custom properties (ph_*) as <see cref="ModelPart"/>, collider
    /// proxies (COL_*) as Box/convex Mesh colliders without renderer, the keep-out volume as bounds only.
    /// </summary>
    public sealed class SpaceElevatorImport : AssetPostprocessor
    {
        private void OnPreprocessModel()
        {
            if (!SpaceElevatorModel.IsElevatorAsset(assetPath)) return;
            var importer = (ModelImporter)assetImporter;
            importer.globalScale = SpaceElevatorModel.ScaleFor(assetPath);
            importer.useFileScale = true;
            importer.addCollider = false;
            importer.importNormals = ModelImporterNormals.Import;
            importer.isReadable = true;
        }

        private void OnPostprocessGameObjectWithUserProperties(GameObject go, string[] names, object[] values)
        {
            if (!SpaceElevatorModel.IsElevatorAsset(assetPath)) return;
            var part = go.GetComponent<ModelPart>() ?? go.AddComponent<ModelPart>();
            float scale = SpaceElevatorModel.ScaleFor(assetPath);
            for (int i = 0; i < names.Length; i++) part.Set(names[i], values[i], scale);
        }

        private void OnPostprocessModel(GameObject root)
        {
            if (!SpaceElevatorModel.IsElevatorAsset(assetPath)) return;
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                if (child == root.transform) continue;
                var filter = child.GetComponent<MeshFilter>();
                var mesh = filter ? filter.sharedMesh : null;
                var part = child.GetComponent<ModelPart>() ?? child.gameObject.AddComponent<ModelPart>();
                if (mesh) part.SetBounds(mesh.bounds);
                if (!child.name.StartsWith("COL_")) continue;
                // Collider proxies: never rendered. Boxes (12 triangles) become BoxColliders, cylinders convex mesh colliders.
                if (!part.Keepout && mesh)
                {
                    if (IsAxisBox(mesh))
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

        /// <summary>True when every vertex sits on a corner of the mesh bounds (an axis-aligned box, not a sloped ramp).</summary>
        private static bool IsAxisBox(Mesh mesh)
        {
            if (mesh.triangles.Length / 3 > 12) return false;
            var bounds = mesh.bounds;
            const float e = .002f;
            foreach (var v in mesh.vertices)
            {
                bool x = Mathf.Abs(v.x - bounds.min.x) < e || Mathf.Abs(v.x - bounds.max.x) < e;
                bool y = Mathf.Abs(v.y - bounds.min.y) < e || Mathf.Abs(v.y - bounds.max.y) < e;
                bool z = Mathf.Abs(v.z - bounds.min.z) < e || Mathf.Abs(v.z - bounds.max.z) < e;
                if (!(x && y && z)) return false;
            }
            return true;
        }

        public const string PrefabPath = ModelImportTool.PrefabRoot + "/Base/" + SpaceElevatorModel.AssetName + ".prefab";
        private const string ModelFolder = ModelImportTool.ModelRoot + "/Base/";

        /// <summary>
        /// Builds the gameplay prefab: LOD0 with colliders, LOD1/LOD2 parts parented under their LOD0 part (so code-driven
        /// motion moves every LOD), parts that follow a moving part (ph_follows) parented to it, one LODGroup, and every
        /// material slot on the shared finish (glow slots SE_Glow_* / PH_glow_* on the emissive glow material, see-through
        /// field slots SE_Field_* on <see cref="VeilPath"/>, without shadows).
        /// </summary>
        [MenuItem("Planet Harvest/Modelle/Orbitalkanone Prefab bauen")]
        public static void BuildPrefab()
        {
            var finish = AssetDatabase.LoadAssetAtPath<Material>(ModelImportTool.FinishPath);
            var glow = AssetDatabase.LoadAssetAtPath<Material>(ModelImportTool.GlowPath);
            var veil = FieldVeil();
            var lod0 = AssetDatabase.LoadAssetAtPath<GameObject>(ModelFolder + SpaceElevatorModel.AssetName + ".fbx");
            if (!lod0 || !finish || !glow) throw new FileNotFoundException("Modell der Orbitalkanone oder Materialien fehlen.");
            var root = new GameObject(SpaceElevatorModel.AssetName);
            try
            {
                var main = ((GameObject)PrefabUtility.InstantiatePrefab(lod0, root.transform)).transform;
                PrefabUtility.UnpackPrefabInstance(main.gameObject, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                var parts = new Dictionary<string, Transform>();
                foreach (Transform part in main) parts[part.name] = part;
                var levels = new List<Renderer>[3];
                levels[0] = main.GetComponentsInChildren<Renderer>(true).ToList();
                for (int level = 1; level <= 2; level++)
                {
                    levels[level] = new List<Renderer>();
                    var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelFolder}{SpaceElevatorModel.AssetName}_LOD{level}.fbx");
                    if (!asset) continue;
                    var instance = ((GameObject)PrefabUtility.InstantiatePrefab(asset, root.transform)).transform;
                    PrefabUtility.UnpackPrefabInstance(instance.gameObject, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                    foreach (var child in instance.Cast<Transform>().ToList())
                    {
                        string baseName = child.name.Replace($"_LOD{level}", "");
                        if (parts.TryGetValue(baseName, out var owner)) child.SetParent(owner, true);
                        else child.SetParent(main, true);
                        var extra = child.GetComponent<ModelPart>();
                        if (extra) Object.DestroyImmediate(extra);
                        levels[level].AddRange(child.GetComponentsInChildren<Renderer>(true));
                    }
                    Object.DestroyImmediate(instance.gameObject);
                }
                // Collider proxies and details that ride on a moving part.
                foreach (var part in parts.Values.ToList())
                {
                    var info = part.GetComponent<ModelPart>();
                    string follows = info ? info.Follows : null;
                    if (string.IsNullOrEmpty(follows) && part.name.StartsWith("COL_Bridge_Rail_")) follows = "SE_Bridge_Straight";
                    if (!string.IsNullOrEmpty(follows) && parts.TryGetValue(follows, out var leader) && leader != part)
                        part.SetParent(leader, true);
                }
                foreach (var level in levels)
                foreach (var renderer in level)
                {
                    var source = renderer.sharedMaterials;
                    var slots = new Material[Mathf.Max(1, source.Length)];
                    bool field = false;
                    for (int i = 0; i < slots.Length; i++)
                    {
                        string slotName = i < source.Length && source[i] ? source[i].name : null;
                        field |= IsField(slotName);
                        slots[i] = IsField(slotName) ? veil : IsGlow(slotName) ? glow : finish;
                    }
                    renderer.sharedMaterials = slots;
                    // Only the big structure casts shadows; small details, bridge rails and energy fields do not (QA budget).
                    var bounds = renderer.bounds;
                    renderer.shadowCastingMode = bounds.size.magnitude > 4 && !field ? UnityEngine.Rendering.ShadowCastingMode.On
                        : UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                var group = root.AddComponent<LODGroup>();
                group.SetLODs(new[]
                {
                    new LOD(.22f, levels[0].ToArray()),
                    new LOD(.08f, levels[1].ToArray()),
                    new LOD(.015f, levels[2].ToArray())
                });
                group.RecalculateBounds();
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally { Object.DestroyImmediate(root); }
            var library = AssetDatabase.LoadAssetAtPath<ModelLibrary>(ModelImportTool.LibraryPath);
            var so = new SerializedObject(library);
            so.FindProperty("spaceElevator").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();
            Debug.Log($"Orbitalkanone: Prefab {PrefabPath} gebaut und in der Modellbibliothek eingetragen.");
        }

        /// <summary>See-through energy field material of the v5 model (teleporter light rings).</summary>
        public const string VeilPath = "Assets/_Game/Art/Materials/FieldVeil.mat";

        public static bool IsField(string materialName) => materialName != null && materialName.StartsWith("SE_Field");

        /// <summary>Loads the field material, creating it from the Field Veil shader on first use.</summary>
        private static Material FieldVeil()
        {
            var veil = AssetDatabase.LoadAssetAtPath<Material>(VeilPath);
            if (veil) return veil;
            var shader = Shader.Find("Planet Harvest/Field Veil");
            if (!shader) throw new FileNotFoundException("Shader Planet Harvest/Field Veil fehlt.");
            veil = new Material(shader) { name = "FieldVeil", enableInstancing = true };
            AssetDatabase.CreateAsset(veil, VeilPath);
            return veil;
        }

        public static bool IsGlow(string materialName) =>
            ModelImportTool.IsGlowName(materialName) || (materialName != null && materialName.StartsWith("SE_Glow"));
    }
}
