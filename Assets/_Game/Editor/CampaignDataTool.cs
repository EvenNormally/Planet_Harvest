using System.Linq;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using UnityEditor;
using UnityEngine;

namespace PlanetHarvest.Editor
{
    /// <summary>
    /// Creates the material definitions for gold, titanium, alien alloy and core material (ids 10-13) once and
    /// idempotently and lists them in the contract asset. Existing entries are never changed. The stages themselves are
    /// edited in the asset only (<see cref="StageGate"/> names them): no tool writes them.
    /// </summary>
    public static class CampaignDataTool
    {
        public const string MaterialFolder = "Assets/_Game/ScriptableObjects/Materials";
        public const string ContractPath = "Assets/_Game/ScriptableObjects/ElevatorContracts_Akt1.asset";

        private static readonly (string file, MaterialId id, string name, float density, float credits, int container, ContainerKind kind, Color color)[] Materials =
        {
            ("Gold", MaterialId.Gold, "Gold", 19300, 60, 4, ContainerKind.GoldVault, new Color(1f, .8f, .22f)),
            ("Titanium", MaterialId.Titanium, "Titan", 4500, 30, 6, ContainerKind.HeavyDuty, new Color(.8f, .86f, .95f)),
            ("AlienAlloy", MaterialId.AlienAlloy, "Alien-Legierung", 3100, 150, 2, ContainerKind.StasisRing, new Color(.45f, 1f, .8f)),
            ("CoreMaterial", MaterialId.CoreMaterial, "Kernmaterial", 12000, 200, 2, ContainerKind.CoreField, new Color(1f, .45f, .12f)),
        };

        [MenuItem("Planet Harvest/Daten/Rohstoffe 10-13 anlegen")]
        public static void Run()
        {
            var set = AssetDatabase.LoadAssetAtPath<ElevatorContractSet>(ContractPath);
            var so = new SerializedObject(set);
            var list = so.FindProperty("materials");
            foreach (var m in Materials)
            {
                string path = $"{MaterialFolder}/{m.file}.asset";
                var definition = AssetDatabase.LoadAssetAtPath<MaterialDefinition>(path);
                if (!definition)
                {
                    definition = ScriptableObject.CreateInstance<MaterialDefinition>();
                    var d = new SerializedObject(definition);
                    d.FindProperty("id").intValue = (int)m.id;
                    d.FindProperty("displayName").stringValue = m.name;
                    d.FindProperty("densityKgPerCubicMetre").floatValue = m.density;
                    d.FindProperty("creditsPerCubicMetre").floatValue = m.credits;
                    d.FindProperty("containerCubicMetres").intValue = m.container;
                    d.FindProperty("container").intValue = (int)m.kind;
                    d.FindProperty("containerColor").colorValue = m.color;
                    d.ApplyModifiedPropertiesWithoutUndo();
                    AssetDatabase.CreateAsset(definition, path);
                }
                bool listed = Enumerable.Range(0, list.arraySize).Any(i => list.GetArrayElementAtIndex(i).objectReferenceValue == definition);
                if (listed) continue;
                list.arraySize++;
                list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = definition;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(set);
            AssetDatabase.SaveAssets();
        }
    }
}
