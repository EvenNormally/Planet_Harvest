using System.Linq;
using PlanetHarvest.Art;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace PlanetHarvest.Editor
{
    /// <summary>
    /// Project side of the stylised look (Art/ShaderLook.cs), done through the asset database so nobody edits YAML by hand:
    /// enters <see cref="ShaderLookFeature"/> in the renderer assets, creates the project default
    /// (Resources/ShaderLook.asset, "Variante B") and takes a tried-out look as the new project default.
    /// Idempotent. Batch mode: <c>-executeMethod PlanetHarvest.Editor.ShaderLookSetup.Apply</c>.
    /// </summary>
    public static class ShaderLookSetup
    {
        public const string FeatureName = "Geländekonturen";
        public const string ConfigPath = "Assets/_Game/Resources/ShaderLook.asset";

        public static bool Has(ScriptableRendererData data) => data && data.rendererFeatures.Any(f => f is ShaderLookFeature);

        /// <summary>Returns the number of assets that were created or changed.</summary>
        [MenuItem("Planet Harvest/Grafik/Shader-Look einrichten")]
        public static int Apply()
        {
            int changed = 0;
            foreach (string path in UnderwaterFeatureSetup.Renderers)
            {
                var data = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(path);
                if (!data || Has(data)) continue;
                var feature = ScriptableObject.CreateInstance<ShaderLookFeature>();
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
                changed++;
            }
            if (!AssetDatabase.LoadAssetAtPath<ShaderLookConfig>(ConfigPath))
            {
                var config = ScriptableObject.CreateInstance<ShaderLookConfig>();
                AssetDatabase.CreateAsset(config, ConfigPath);
                changed++;
            }
            if (changed > 0) AssetDatabase.SaveAssets();
            Debug.Log($"Shader-Look: {changed} Assets angelegt oder ergänzt.");
            return changed;
        }

        /// <summary>
        /// The way from a good preset to the project default: play, tune and press "Übernehmen" in the shader panel, then
        /// run this. It copies the player's applied values (shader-look.json) into Resources/ShaderLook.asset.
        /// </summary>
        [MenuItem("Planet Harvest/Grafik/Shader-Look: übernommene Werte als Projektstandard")]
        public static void AdoptApplied()
        {
            var config = AssetDatabase.LoadAssetAtPath<ShaderLookConfig>(ConfigPath);
            if (!config) { Apply(); config = AssetDatabase.LoadAssetAtPath<ShaderLookConfig>(ConfigPath); }
            var values = ShaderLookStore.Load(config.Defaults()).Applied;
            if (values == null)
            {
                Debug.Log("Shader-Look: Es sind keine eigenen Werte übernommen; der Projektstandard bleibt.");
                return;
            }
            Undo.RecordObject(config, "Shader-Look als Projektstandard");
            config.Adopt(values);
            EditorUtility.SetDirty(config);
            AssetDatabase.SaveAssets();
            Debug.Log($"Shader-Look: Werte aus {ShaderLookStore.FilePath} sind jetzt Projektstandard ({ConfigPath}).");
        }
    }
}
