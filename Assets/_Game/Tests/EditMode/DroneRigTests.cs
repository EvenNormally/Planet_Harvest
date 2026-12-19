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
            Assert.GreaterOrEqual(rig.Parts, 30, "moving parts");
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
