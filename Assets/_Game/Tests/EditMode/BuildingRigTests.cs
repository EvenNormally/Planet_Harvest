using NUnit.Framework;
using PlanetHarvest.Art;
using PlanetHarvest.Buildings;
using UnityEditor;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Rebuilt buildings move by table (ENTSCHEIDUNGEN.md #248): every row names a part of the model that rests unrotated,
    /// the model has three levels of detail, and a busy building keeps every part with it.
    /// </summary>
    public class BuildingRigTests
    {
        [TestCase(BuildingKind.Workshop, "Assets/_Game/Art/Models/Buildings/Building_Workshop.fbx", 35)]
        [TestCase(BuildingKind.Hangar, "Assets/_Game/Art/Models/Buildings/Building_Hangar.fbx", 20)]
        [TestCase(BuildingKind.Buffer, "Assets/_Game/Art/Models/Buildings/Building_Buffer.fbx", 18)]
        [TestCase(BuildingKind.Survey, "Assets/_Game/Art/Models/Buildings/Building_Survey.fbx", 18)]
        [TestCase(BuildingKind.Teleporter, "Assets/_Game/Art/Models/Buildings/Building_Teleporter.fbx", 28)]
        [TestCase(BuildingKind.Depot, "Assets/_Game/Art/Models/Buildings/Building_Depot.fbx", 22)]
        [TestCase(BuildingKind.Sorter, "Assets/_Game/Art/Models/Buildings/Building_Sorter.fbx", 14)]
        [TestCase(BuildingKind.Merger, "Assets/_Game/Art/Models/Buildings/Building_Merger.fbx", 14)]
        [TestCase(BuildingKind.DroneSender, "Assets/_Game/Art/Models/Buildings/Building_DroneSender.fbx", 12)]
        [TestCase(BuildingKind.DroneReceiver, "Assets/_Game/Art/Models/Buildings/Building_DroneReceiver.fbx", 12)]
        [TestCase(BuildingKind.PumpHub, "Assets/_Game/Art/Models/Buildings/Building_PumpHub.fbx", 24)]
        [TestCase(BuildingKind.BallTank, "Assets/_Game/Art/Models/Buildings/Building_BallTank.fbx", 17)]
        [TestCase(BuildingKind.ShorePump, "Assets/_Game/Art/Models/Buildings/Building_ShorePump.fbx", 16)]
        [TestCase(BuildingKind.FloatPump, "Assets/_Game/Art/Models/Buildings/Building_FloatPump.fbx", 22)]
        [TestCase(BuildingKind.SuctionTower, "Assets/_Game/Art/Models/Buildings/Building_SuctionTower.fbx", 20)]
        public void EveryRebuiltBuildingHasThePartsOfItsTable(BuildingKind kind, string path, int moving)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.IsNotNull(asset, path);
            var model = Object.Instantiate(asset).transform;
            try
            {
                var table = BuildingMotions.Of(kind);
                Assert.IsNotNull(table, kind.ToString());
                foreach (var move in table)
                {
                    string name = move.Part.EndsWith("*") ? move.Part.TrimEnd('*') + "0" : move.Part;
                    var part = ModelLibrary.Find(model, name);
                    Assert.IsNotNull(part, name);
                    Assert.Less(Quaternion.Angle(Quaternion.identity, part.localRotation), .1f, name + " rests without rotation");
                }
                var rig = BuildingRig.Create(kind, model);
                Assert.IsNotNull(rig);
                Assert.GreaterOrEqual(rig.Parts, moving, "moving parts");
                var levels = model.GetComponent<LODGroup>();
                Assert.IsNotNull(levels, "three levels of detail");
                Assert.AreEqual(3, levels.lodCount);
                var renderers = model.GetComponentsInChildren<Renderer>();
                var rest = new Vector3[renderers.Length];
                for (int r = 0; r < renderers.Length; r++) rest[r] = renderers[r].bounds.center;
                var busy = new BuildingRigInput { Powered = true, Working = true, Progress = .6f, AtDoor = true, AtGate = true, Fill = 1 };
                for (int i = 0; i < 120; i++) rig.Step(.05f, busy);
                for (int r = 0; r < renderers.Length; r++)
                    Assert.Less(Vector3.Distance(renderers[r].bounds.center, rest[r]), 6.5f, renderers[r].name + " stays with the building");
            }
            finally
            {
                Object.DestroyImmediate(model.gameObject);
            }
        }

        [Test]
        public void TheHangarRaisesItsLiftAndOpensItsRoofForDroneTraffic()
        {
            var model = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Art/Models/Buildings/Building_Hangar.fbx")).transform;
            try
            {
                var rig = BuildingRig.Create(BuildingKind.Hangar, model);
                var lift = ModelLibrary.Find(model, "Hebebuehne");
                var leaf = ModelLibrary.Find(model, "LukeL0");
                float liftRest = lift.localPosition.y, leafRest = leaf.localPosition.x;
                var traffic = new BuildingRigInput { Powered = true, AtGate = true };
                for (int i = 0; i < 200; i++) rig.Step(.05f, traffic);
                Assert.AreEqual(liftRest + 1.88f, lift.localPosition.y, .05f, "the pad rises into the roof opening");
                Assert.AreEqual(leafRest - .85f, leaf.localPosition.x, .05f, "the roof leaf slides aside");
                var quiet = new BuildingRigInput { Powered = true };
                for (int i = 0; i < 200; i++) rig.Step(.05f, quiet);
                Assert.AreEqual(liftRest, lift.localPosition.y, .05f, "back down without traffic");
            }
            finally
            {
                Object.DestroyImmediate(model.gameObject);
            }
        }
    }
}
