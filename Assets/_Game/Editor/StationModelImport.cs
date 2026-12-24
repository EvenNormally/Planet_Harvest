using System.Collections.Generic;
using System.IO;
using System.Linq;
using PlanetHarvest.Art;
using PlanetHarvest.Station;
using UnityEditor;
using UnityEngine;

namespace PlanetHarvest.Editor
{
    /// <summary>
    /// Import of the orbital station (Tools/Blender/station, build_station.py; ENTSCHEIDUNGEN.md #497). The model follows
    /// the building kit, so the rules come from the imports that are there: <see cref="BuildingModelImport"/> turns the
    /// <c>COL_Box_*</c> proxies into colliders, <see cref="RobotModelImport"/> bakes the axes and builds the LODGroup from
    /// <c>Part__L1</c>/<c>__L2</c>. This tool reimports the file, enters it in the model library
    /// (<see cref="GameModel.OrbitalStation"/>) and checks that every place <see cref="StationLayout"/> reads is there.
    /// Batch mode: <c>-executeMethod PlanetHarvest.Editor.StationModelImport.Import</c>.
    /// </summary>
    public static class StationModelImport
    {
        public const string ModelPath = ModelImportTool.ModelRoot + "/Station/OrbitalStation.fbx";

        [MenuItem("Planet Harvest/Modelle/Raumstation importieren")]
        private static void ImportMenu() => Import();

        /// <summary>Reimports the station and enters it in the library. Throws when the file or a place is missing.</summary>
        public static void Import()
        {
            if (!File.Exists(ModelPath)) throw new FileNotFoundException(ModelPath);
            AssetDatabase.ImportAsset(ModelPath, ImportAssetOptions.ForceUpdate);
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (!asset) throw new FileNotFoundException(ModelPath);
            var missing = Missing(asset.transform);
            if (missing.Count > 0) throw new InvalidDataException("Raumstation: Plätze fehlen im Modell: " + string.Join(", ", missing));
            ModelImportTool.FillLibrary();
            var library = AssetDatabase.LoadAssetAtPath<ModelLibrary>(ModelImportTool.LibraryPath);
            if (library.Prefab(GameModel.OrbitalStation) != asset)
            {
                // The slot held another file (a renamed copy): the station of this path is the one of the game.
                var so = new SerializedObject(library);
                var more = so.FindProperty("more");
                int index = (int)GameModel.OrbitalStation - (int)GameModel.LaserPick;
                more.GetArrayElementAtIndex(index).objectReferenceValue = asset;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(library);
            }
            AssetDatabase.SaveAssets();
            int colliders = asset.GetComponentsInChildren<Collider>(true).Length;
            var group = asset.GetComponent<LODGroup>();
            Debug.Log($"Raumstation: {ModelPath} importiert, {colliders} Kollider, " +
                $"{(group ? group.lodCount : 0)} Detailstufen, {StationLayout.AnchorNames().Count()} Plätze gefunden.");
            var extra = Optional(asset.transform);
            Debug.Log($"Raumstation: {extra.Count} von {StationLayout.OptionalPartNames().Count()} wahlfreien Teilen vorhanden" +
                (extra.Count > 0 ? ": " + string.Join(", ", extra) : string.Empty) + ".");
        }

        /// <summary>Optional parts (teleporter rings, stage lamps, fans, doors …) the model has; without them they do not move.</summary>
        public static List<string> Optional(Transform model)
        {
            var names = new HashSet<string>(model.GetComponentsInChildren<Transform>(true).Select(t => t.name));
            return StationLayout.OptionalPartNames().Where(names.Contains).ToList();
        }

        /// <summary>Names <see cref="StationLayout"/> reads that the model does not have.</summary>
        public static List<string> Missing(Transform model)
        {
            var names = new HashSet<string>(model.GetComponentsInChildren<Transform>(true).Select(t => t.name));
            return StationLayout.AnchorNames().Concat(StationLayout.PartNames()).Where(n => !names.Contains(n)).ToList();
        }
    }
}
