using System.Linq;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using UnityEditor;
using UnityEngine;

namespace PlanetHarvest.Editor
{
    /// <summary>
    /// Creates the data of the Raumstation-Hub round once and idempotently: material definitions for gold, titanium,
    /// alien alloy and core material (ids 10-13) and the first contracts of act 4 (Industrielle Expansion).
    /// Existing entries are never changed; only missing ones are appended.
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

        private static readonly (string id, string title, int bonus, (MaterialId material, int volume)[] needs)[] Act4 =
        {
            ("titantraeger", "Titanträger", 120, new[] { (MaterialId.Titanium, 8), (MaterialId.Stone, 30) }),
            ("quarzlinsen", "Quarzlinsen", 140, new[] { (MaterialId.Quartz, 6), (MaterialId.Crystal, 4) }),
            ("industriehalle", "Industriehalle", 180, new[] { (MaterialId.Titanium, 12), (MaterialId.IronOre, 10), (MaterialId.CopperOre, 6) }),
        };

        [MenuItem("Planet Harvest/Daten/Rohstoffe 10-13 und Akt 4 anlegen")]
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
            var contracts = so.FindProperty("contracts");
            foreach (var c in Act4)
            {
                bool exists = Enumerable.Range(0, contracts.arraySize)
                    .Any(i => contracts.GetArrayElementAtIndex(i).FindPropertyRelative("id").stringValue == c.id);
                if (exists) continue;
                contracts.arraySize++;
                var entry = contracts.GetArrayElementAtIndex(contracts.arraySize - 1);
                entry.FindPropertyRelative("id").stringValue = c.id;
                entry.FindPropertyRelative("title").stringValue = c.title;
                entry.FindPropertyRelative("act").stringValue = "Akt 4";
                entry.FindPropertyRelative("bonusCredits").intValue = c.bonus;
                var needs = entry.FindPropertyRelative("requirements");
                needs.arraySize = c.needs.Length;
                for (int i = 0; i < c.needs.Length; i++)
                {
                    needs.GetArrayElementAtIndex(i).FindPropertyRelative("material").intValue = (int)c.needs[i].material;
                    needs.GetArrayElementAtIndex(i).FindPropertyRelative("cubicMetres").intValue = c.needs[i].volume;
                }
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(set);
            AssetDatabase.SaveAssets();
        }
    }
}
