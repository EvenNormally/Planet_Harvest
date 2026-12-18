using NUnit.Framework;
using PlanetHarvest.Art;
using PlanetHarvest.Vehicles;
using UnityEditor;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Rebuilt vehicles (ENTSCHEIDUNGEN.md #248): the movement table of a type names parts its model really has, and the
    /// rig reads speed, steering and parking from the way the body moves.
    /// </summary>
    public class VehicleRigTests
    {
        private const string BikePath = "Assets/_Game/Art/Models/Vehicles/HoverBike.fbx";
        private GameObject body;
        private Transform model;

        [SetUp]
        public void Spawn()
        {
            body = new GameObject("Karosse");
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(BikePath);
            Assert.IsNotNull(asset, BikePath);
            model = Object.Instantiate(asset, body.transform).transform;
        }

        [TearDown]
        public void Remove() => Object.DestroyImmediate(body);

        [Test]
        public void TheHoverBikeModelHasEveryPartItsTableMoves()
        {
            var table = VehicleMotions.Of(VehicleKind.HoverBike);
            Assert.IsNotNull(table);
            foreach (var move in table.Moves)
            {
                string name = move.Part.EndsWith("*") ? move.Part.TrimEnd('*') + "0" : move.Part;
                var part = ModelLibrary.Find(model, name);
                Assert.IsNotNull(part, name);
                Assert.Less(Quaternion.Angle(Quaternion.identity, part.localRotation), .1f, name + " rests without rotation");
            }
            foreach (var upgrade in table.Upgrades) Assert.IsNotNull(ModelLibrary.Find(model, upgrade.Part), upgrade.Part);
            var rig = VehicleRig.Create(VehicleKind.HoverBike, body.transform, model);
            Assert.IsNotNull(rig);
            Assert.GreaterOrEqual(rig.Parts, 30, "moving parts");
            var levels = model.GetComponent<LODGroup>();
            Assert.IsNotNull(levels, "three levels of detail");
            Assert.AreEqual(3, levels.lodCount);
        }

        [Test]
        public void UpgradePartsAppearWithTheirStage()
        {
            var rig = VehicleRig.Create(VehicleKind.HoverBike, body.transform, model);
            for (int stage = 0; stage <= 3; stage++)
            {
                rig.Step(.1f, Vector3.up, false, 10, stage);
                Assert.AreEqual(stage >= 1, ModelLibrary.Find(model, "Turbo").gameObject.activeSelf, "turbo at stage " + stage);
                Assert.AreEqual(stage >= 2, ModelLibrary.Find(model, "Satteltasche_L").gameObject.activeSelf, "bags at stage " + stage);
                Assert.AreEqual(stage >= 3, ModelLibrary.Find(model, "Sprintmodul").gameObject.activeSelf, "sprint module at stage " + stage);
            }
        }

        [Test]
        public void TheRigReadsParkingSpeedSteeringAndSprintFromTheBody()
        {
            var rig = VehicleRig.Create(VehicleKind.HoverBike, body.transform, model);
            var stand = ModelLibrary.Find(model, "Staender_L");
            for (int i = 0; i < 100; i++) rig.Step(.02f, Vector3.up, false, 10, 0);
            Assert.AreEqual(1, rig.Signal(VehicleRig.Parked), .01f);
            Assert.AreEqual(0, rig.Lift, .01f, "stands on its stand");
            Assert.Greater(Quaternion.Angle(Quaternion.identity, stand.localRotation), 80, "stand down");

            // Straight ahead at cruise speed.
            for (int i = 0; i < 100; i++)
            {
                body.transform.position += body.transform.forward * (10 * .02f);
                rig.Step(.02f, Vector3.up, true, 10, 0);
            }
            Assert.AreEqual(0, rig.Signal(VehicleRig.Parked), .01f);
            Assert.AreEqual(1, rig.Signal(VehicleRig.Speed), .05f);
            Assert.AreEqual(0, rig.Signal(VehicleRig.Steer), .05f);
            Assert.AreEqual(0, rig.Signal(VehicleRig.Boost), .05f);
            Assert.AreEqual(1, rig.Lift, .01f);
            Assert.Less(Quaternion.Angle(Quaternion.identity, stand.localRotation), 5, "stand folded");

            // A right curve at sprint speed: steering positive, the machine leans to the right.
            for (int i = 0; i < 60; i++)
            {
                body.transform.Rotate(0, 60 * .02f, 0);
                body.transform.position += body.transform.forward * (18 * .02f);
                rig.Step(.02f, Vector3.up, true, 10, 0);
            }
            Assert.Greater(rig.Signal(VehicleRig.Steer), .3f);
            Assert.Greater(rig.Signal(VehicleRig.Boost), .5f);
            Assert.Greater(Vector3.Dot(model.up, body.transform.right), .03f, "leans into the curve");

            // A jump (call, teleport) is no speed.
            body.transform.position += Vector3.right * 500;
            rig.Step(.02f, Vector3.up, true, 10, 0);
            Assert.Less(rig.Signal(VehicleRig.Speed), .01f);
        }
    }
}
