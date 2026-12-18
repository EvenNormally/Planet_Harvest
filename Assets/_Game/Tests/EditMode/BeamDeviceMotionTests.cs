using NUnit.Framework;
using PlanetHarvest.Art;
using PlanetHarvest.Logistics;
using UnityEditor;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Rebuilt beam devices (ENTSCHEIDUNGEN.md #248): every row of a device table names a part of its model that rests
    /// unrotated, the parts the beam code moves itself are still there, and the model has three levels of detail.
    /// </summary>
    public class BeamDeviceMotionTests
    {
        [TestCase(GameModel.TractorMast, "Assets/_Game/Art/Models/TractorMast.fbx")]
        [TestCase(GameModel.BeamHopper, "Assets/_Game/Art/Models/BeamHopper.fbx")]
        [TestCase(GameModel.HoverNode, "Assets/_Game/Art/Models/Logistics/HoverNode.fbx")]
        [TestCase(GameModel.HoverHopper, "Assets/_Game/Art/Models/Logistics/HoverHopper.fbx")]
        [TestCase(GameModel.RobotBox, "Assets/_Game/Art/Models/Machines/RobotBox.fbx")]
        public void EveryDeviceTableMovesPartsItsModelHas(GameModel kind, string path)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.IsNotNull(asset, path);
            var model = Object.Instantiate(asset).transform;
            try
            {
                var table = BeamDeviceMotions.Of(kind);
                Assert.IsNotNull(table);
                foreach (var move in table)
                {
                    var part = ModelLibrary.Find(model, move.Part);
                    Assert.IsNotNull(part, move.Part);
                    Assert.Less(Quaternion.Angle(Quaternion.identity, part.localRotation), .1f, move.Part + " rests without rotation");
                }
                if (kind == GameModel.RobotBox)
                {
                    // The fleet tints the lamp and scales the fill column from its foot.
                    Assert.IsNotNull(ModelLibrary.Find(model, "Leuchte"), "lamp");
                    var column = ModelLibrary.Find(model, "Fuellstand");
                    Assert.IsNotNull(column, "fill column");
                    Assert.Less(column.localPosition.y, .2f, "the column grows from its foot");
                }
                else
                {
                    Assert.IsNotNull(ModelLibrary.Find(model, "Strahlkern"), "the beam code breathes the core");
                    Assert.IsNotNull(ModelLibrary.Find(model, "Ring"), "the beam code spins the ring");
                }
                var motion = new PartMotion(model, table);
                Assert.AreEqual(table.Length, motion.Tracks, "every row found its part");
                var levels = model.GetComponent<LODGroup>();
                Assert.IsNotNull(levels);
                Assert.AreEqual(3, levels.lodCount);
            }
            finally
            {
                Object.DestroyImmediate(model.gameObject);
            }
        }
    }
}
