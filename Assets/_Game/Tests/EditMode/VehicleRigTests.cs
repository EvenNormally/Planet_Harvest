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

        /// <summary>Every rebuilt type: table parts exist and rest unrotated, upgrades exist, three levels of detail.</summary>
        [TestCase(VehicleKind.HoverHauler, "Assets/_Game/Art/Models/Vehicles/HoverHauler.fbx", 45)]
        [TestCase(VehicleKind.DriftCollector, "Assets/_Game/Art/Models/AlienTech/AlienVehicle_DriftCollector.fbx", 35)]
        [TestCase(VehicleKind.GiantDrill, "Assets/_Game/Art/Models/Vehicles/DrillTank.fbx", 50)]
        [TestCase(VehicleKind.BucketWheel, "Assets/_Game/Art/Models/Machines/BucketWheelDrill.fbx", 40)]
        [TestCase(VehicleKind.CrystalCrawler, "Assets/_Game/Art/Models/AlienTech/AlienVehicle_CrystalCrawler.fbx", 85)]
        [TestCase(VehicleKind.Leviathan, "Assets/_Game/Art/Models/AlienTech/AlienVehicle_Leviathan.fbx", 45)]
        public void EveryRebuiltModelHasThePartsOfItsTable(VehicleKind kind, string path, int moving)
        {
            var holder = new GameObject("Karosse " + kind);
            try
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Assert.IsNotNull(asset, path);
                var other = Object.Instantiate(asset, holder.transform).transform;
                var table = VehicleMotions.Of(kind);
                Assert.IsNotNull(table, kind.ToString());
                foreach (var move in table.Moves)
                {
                    string name = move.Part.EndsWith("*") ? move.Part.TrimEnd('*') + "0" : move.Part;
                    var part = ModelLibrary.Find(other, name);
                    Assert.IsNotNull(part, name);
                    Assert.Less(Quaternion.Angle(Quaternion.identity, part.localRotation), .1f, name + " rests without rotation");
                }
                foreach (var upgrade in table.Upgrades) Assert.IsNotNull(ModelLibrary.Find(other, upgrade.Part), upgrade.Part);
                var rig = VehicleRig.Create(kind, holder.transform, other);
                Assert.IsNotNull(rig);
                Assert.GreaterOrEqual(rig.Parts, moving, "moving parts");
                var levels = other.GetComponent<LODGroup>();
                Assert.IsNotNull(levels, "three levels of detail");
                Assert.AreEqual(3, levels.lodCount);
                // Parked, then driven (and digging): no part leaves its place by more than a few metres or a third of its
                // distance from the centre, as a wrong axis or amount would.
                var renderers = other.GetComponentsInChildren<Renderer>();
                var rest = new Vector3[renderers.Length];
                for (int r = 0; r < renderers.Length; r++) rest[r] = other.InverseTransformPoint(renderers[r].bounds.center);
                for (int i = 0; i < 40; i++) rig.Step(.05f, Vector3.up, false, 10, 4);
                for (int i = 0; i < 40; i++)
                {
                    holder.transform.position += Vector3.forward * .5f;
                    rig.Step(.05f, Vector3.up, true, 10, 4, i % 2 == 0);
                }
                for (int r = 0; r < renderers.Length; r++)
                {
                    float drift = Vector3.Distance(other.InverseTransformPoint(renderers[r].bounds.center), rest[r]);
                    Assert.Less(drift, Mathf.Max(3, rest[r].magnitude * .35f), renderers[r].name + " stays with the vehicle");
                }
            }
            finally
            {
                Object.DestroyImmediate(holder);
            }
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

        /// <summary>Walkers: the shares of the gait are signed, add up to one full gait and vanish when the body stands.</summary>
        [Test]
        public void TheRigSplitsTheGaitIntoWalkingSidlingAndTurning()
        {
            var rig = VehicleRig.Create(VehicleKind.HoverBike, body.transform, model);
            void Go(Vector3 perSecond, float turn, int steps)
            {
                for (int i = 0; i < steps; i++)
                {
                    body.transform.Rotate(0, turn * .02f, 0);
                    body.transform.position += body.transform.TransformDirection(perSecond) * .02f;
                    rig.Step(.02f, Vector3.up, true, 5, 0, false, .5f, .25f, true);
                }
            }
            Go(new Vector3(0, 0, -4), 0, 100);
            Assert.AreEqual(-1, rig.Signal(VehicleRig.Walk), .02f, "backwards");
            Assert.AreEqual(1, rig.Signal(VehicleRig.Gait), .02f);
            Go(new Vector3(3, 0, 3), 0, 150);
            Assert.AreEqual(.5f, rig.Signal(VehicleRig.Walk), .02f);
            Assert.AreEqual(.5f, rig.Signal(VehicleRig.Shuffle), .02f, "to the right");
            Assert.AreEqual(.6f, rig.Signal(VehicleRig.Strafe), .02f);
            Go(Vector3.zero, -60, 150);
            Assert.AreEqual(-1, rig.Signal(VehicleRig.Pivot), .02f, "turns to the left on the spot");
            Go(Vector3.zero, 0, 150);
            Assert.AreEqual(0, rig.Signal(VehicleRig.Gait), .02f);
            Assert.AreEqual(.5f, rig.Signal(VehicleRig.Charge));
            Assert.AreEqual(.25f, rig.Signal(VehicleRig.Load));
            Assert.AreEqual(1, rig.Signal(VehicleRig.Unload));
        }
    }
}
