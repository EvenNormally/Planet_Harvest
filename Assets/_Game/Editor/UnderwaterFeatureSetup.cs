using System.Linq;
using PlanetHarvest.Art;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace PlanetHarvest.Editor
{
    /// <summary>
    /// Enters <see cref="UnderwaterFeature"/> in the renderer assets (Assets/Settings/PC_Renderer, Mobile_Renderer) through
    /// the asset database, so nobody edits their YAML by hand. Idempotent: a renderer that already has the feature is
    /// left alone. Batch mode: <c>-executeMethod PlanetHarvest.Editor.UnderwaterFeatureSetup.Apply</c>.
    /// </summary>
    public static class UnderwaterFeatureSetup
    {
        public static readonly string[] Renderers = { "Assets/Settings/PC_Renderer.asset", "Assets/Settings/Mobile_Renderer.asset" };
        public const string FeatureName = "Unterwasser";

        public static bool Has(ScriptableRendererData data) => data && data.rendererFeatures.Any(f => f is UnderwaterFeature);

        /// <summary>Returns the number of renderers the feature was added to.</summary>
        [MenuItem("Planet Harvest/Grafik/Unterwasser-Pass eintragen")]
        public static int Apply()
        {
            int added = 0;
            foreach (string path in Renderers)
            {
                var data = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(path);
                if (!data || Has(data)) continue;
                var feature = ScriptableObject.CreateInstance<UnderwaterFeature>();
                feature.name = FeatureName;
                AssetDatabase.AddObjectToAsset(feature, data);
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out _, out long id);
                var serialized = new SerializedObject(data);
                var features = serialized.FindProperty("m_RendererFeatures");
                var map = serialized.FindProperty("m_RendererFeatureMap");
                features.arraySize++;
                features.GetArrayElementAtIndex(features.arraySize - 1).objectReferenceValue = feature;
                map.arraySize++;
                map.GetArrayElementAtIndex(map.arraySize - 1).longValue = id;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                data.SetDirty();
                EditorUtility.SetDirty(data);
                added++;
            }
            if (added > 0) AssetDatabase.SaveAssets();
            Debug.Log($"Unterwasser-Pass: in {added} Renderer eingetragen.");
            return added;
        }
    }
}
