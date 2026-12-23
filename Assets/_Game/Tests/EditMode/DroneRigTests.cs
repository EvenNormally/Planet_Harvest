using NUnit.Framework;
using PlanetHarvest.Art;
using UnityEditor;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Rebuilt transport drone (ENTSCHEIDUNGEN.md #248): the rig finds its parts, folds the legs out when docked, reels the
    /// hook in under a load and reads speed and climb from the movement.
    /// </summary>
    public class DroneRigTests
    {
        private const string DronePath = "Assets/_Game/Art/Models/Transport/TowDrone.fbx";
        private GameObject holder;
        private Transform model;

        [SetUp]
        public void Spawn()
        {
            holder = new GameObject("Drohne");
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(DronePath);
            Assert.IsNotNull(asset, DronePath);
            model = Object.Instantiate(asset, holder.transform).transform;
        }

        [TearDown]
        public void Remove() => Object.DestroyImmediate(holder);

        [Test]
        public void TheDroneModelKeepsItsRotorsAndHasThreeLevels()
        {
            for (int r = 0; r < 4; r++) Assert.IsNotNull(ModelLibrary.Find(model, "Rotor" + r), "Rotor" + r);
            Assert.IsNotNull(ModelLibrary.Find(model, "Haken"));
            var rig = Drones.DroneRig.Create(model);
            Assert.IsNotNull(rig);
            Assert.AreEqual(44, rig.Parts, "every part of the table is in the model");
            var levels = model.GetComponent<LODGroup>();
            Assert.IsNotNull(levels);
            Assert.AreEqual(3, levels.lodCount);
        }

        [Test]
        public void DockedLegsReachDownAndALoadPullsTheHookUp()
        {
            var rig = Drones.DroneRig.Create(model);
            var foot = ModelLibrary.Find(model, "Landefuss0");
            var hook = ModelLibrary.Find(model, "Haken");
            float footFlying = foot.position.y, hookEmpty = hook.position.y;
            for (int i = 0; i < 60; i++) rig.Step(.05f, holder.transform.position, Vector3.up, false, true, true, false);
            Assert.Less(foot.position.y, footFlying - .3f, "legs fold down on the pad");
            Assert.Greater(hook.position.y, hookEmpty + .3f, "the hook is reeled in under a load");
        }

        [Test]
        public void TheAnchorsForLoadAndBeamsLieWhereTheViewsExpectThem()
        {
            foreach (string name in new[] { "Lastpunkt", "Traktorpunkt", "Strahlpunkt", "Schweisspunkt", "Leuchtfeuerpunkt" })
                Assert.IsNotNull(ModelLibrary.Find(model, name), name);
            // Middle of the 0.8 x 0.5 x 0.8 m pod of the couriers (CourierViews).
            Assert.Less(Vector3.Distance(new Vector3(0, -.55f, 0), At("Lastpunkt")), .01f);
            Assert.Less(Vector3.Distance(new Vector3(0, -.23f, 0), At("Traktorpunkt")), .01f, "the tractor beam starts below the body");
        }

        [Test]
        public void TheWeldingArmStaysFoldedOnThePadAndSwingsOutToWeld()
        {
            var rig = Drones.DroneRig.Create(model);
            Vector3 folded = At("Schweisspunkt");
            // A courier on its pad works its winch but does not weld.
            for (int i = 0; i < 100; i++) rig.Step(.05f, holder.transform.position, Vector3.up, false, true, true, true);
            Assert.AreEqual(1, rig.Signal(Drones.DroneRig.Work));
            Assert.AreEqual(0, rig.Signal(Drones.DroneRig.Weld));
            Assert.Less(Vector3.Distance(folded, At("Schweisspunkt")), .001f, "the arm of a docked courier stays folded");
            // A build drone at a seam.
            for (int i = 0; i < 100; i++) rig.Step(.05f, holder.transform.position, Vector3.up, true, false, false, true, true);
            Assert.AreEqual(1, rig.Signal(Drones.DroneRig.Weld));
            Vector3 tip = At("Schweisspunkt");
            Assert.Less(tip.y, folded.y - .25f, "the torch reaches down");
            Assert.Greater(tip.z, folded.z + .3f, "and forwards");
            for (int i = 0; i < 100; i++) rig.Step(.05f, holder.transform.position, Vector3.up, true, false, false, false);
            Assert.Less(Vector3.Distance(folded, At("Schweisspunkt")), .01f, "folded again after the work");
        }

        /// <summary>Place of a named part in the frame of the drone.</summary>
        private Vector3 At(string name) => holder.transform.InverseTransformPoint(ModelLibrary.Find(model, name).position);

        [Test]
        public void SpeedAndClimbComeFromTheMovement()
        {
            var rig = Drones.DroneRig.Create(model);
            rig.Step(.1f, Vector3.zero, Vector3.up, true, false, false, false);
            rig.Step(.1f, new Vector3(0, .2f, 1), Vector3.up, true, false, false, false);
            Assert.AreEqual(1f / .1f / Drones.DroneRig.FullSpeed, rig.Signal(Drones.DroneRig.Speed), 1e-3f);
            Assert.AreEqual(.2f / .1f / Drones.DroneRig.FullClimb, rig.Signal(Drones.DroneRig.Climb), 1e-3f);
            rig.Step(.1f, new Vector3(0, 0, 50), Vector3.up, true, false, false, false);
            Assert.AreEqual(0, rig.Signal(Drones.DroneRig.Speed), "a jump is no speed");
        }
    }
}
