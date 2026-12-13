using System.IO;
using NUnit.Framework;
using PlanetHarvest.Art;
using PlanetHarvest.Buildings;
using UnityEditor;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// The rig of the logistics buildings (<see cref="LogisticsRig"/>, Tools/Blender/logistics): geometry equals the
    /// Blender modules, the imported models bring the ports and parts, and the parts move with the building's state.
    /// </summary>
    public class LogisticsRigTests
    {
        [System.Serializable]
        private sealed class Rig
        {
            public float gate, clamp, arm, flap;
        }

        [System.Serializable]
        private sealed class Manifest
        {
            public string name;
            public string fbx;
            public Rig rig;
        }

        private GameObject host;

        [SetUp]
        public void SetUp() => host = new GameObject("LogisticsRigTests");

        [TearDown]
        public void TearDown()
        {
            if (host) Object.DestroyImmediate(host);
        }

        private Transform Spawn(BuildingKind kind, out BuildingPoints points)
        {
            var library = AssetDatabase.LoadAssetAtPath<ModelLibrary>("Assets/_Game/ScriptableObjects/ModelLibrary.asset");
            var finish = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Materials/FieldFinish.mat");
            return BuildingModels.Build(kind, 0, host.transform, finish, library, string.Empty, out points);
        }

        [TestCase(BuildingKind.Merger)]
        [TestCase(BuildingKind.Sorter)]
        [TestCase(BuildingKind.DroneSender)]
        [TestCase(BuildingKind.DroneReceiver)]
        public void TheGeometryEqualsTheBlenderModuleAndTheModelIsImported(BuildingKind kind)
        {
            string path = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Tools/Blender/logistics/manifest",
                BuildingModels.ModelName(kind) + ".json");
            Assert.IsTrue(File.Exists(path), path);
            var manifest = JsonUtility.FromJson<Manifest>(File.ReadAllText(path));
            var geometry = LogisticsRig.GeometryOf(kind);
            Assert.AreEqual(manifest.rig.gate, geometry.Gate, 1e-4f, "gate");
            Assert.AreEqual(manifest.rig.clamp, geometry.Clamp, 1e-4f, "clamp");
            Assert.AreEqual(manifest.rig.arm, geometry.Arm, 1e-4f, "arm");
            Assert.AreEqual(manifest.rig.flap, geometry.Flap, 1e-4f, "flap");
            Assert.IsTrue(LogisticsRig.Has(kind));
            Assert.IsTrue(AssetDatabase.LoadAssetAtPath<GameObject>(manifest.fbx), manifest.fbx);

            var model = Spawn(kind, out var points);
            Assert.IsNotNull(ModelLibrary.Find(model, "Rumpf"), kind + ": the Blender model is used, not the primitives");
            Assert.IsNotNull(model.GetComponentInChildren<LODGroup>(), kind + ": levels of detail from the import");
            Assert.IsTrue(points.Lamp, kind + " lamp");
            Assert.IsTrue(points.Console, kind + " console");
            Assert.IsTrue(new LogisticsRig(kind, model).Any, kind + " has parts of the contract");
            switch (kind)
            {
                case BuildingKind.Sorter:
                    Assert.IsTrue(points.PortIn && points.PortOut && points.PortOutB && points.PortOutC, "sorter ports");
                    Assert.Less(points.PortOut.localPosition.x, -1.9f, "A on -x");
                    Assert.Less(points.PortOutB.localPosition.z, -1.9f, "B on -z");
                    Assert.Greater(points.PortOutC.localPosition.x, 1.9f, "C on +x");
                    break;
                case BuildingKind.Merger:
                    Assert.IsTrue(points.PortIn && points.PortOut, "merger ports");
                    break;
                case BuildingKind.DroneSender:
                    Assert.IsTrue(points.PortIn && points.Launch, "sender: inlet and pad");
                    break;
                case BuildingKind.DroneReceiver:
                    Assert.IsTrue(points.PortOut && points.Launch, "receiver: outlet and pad");
                    break;
            }
        }

        [Test]
        public void TheMergerDrumTurnsOnlyWhileMaterialPassesAndOpensOneFlapPerChain()
        {
            var model = Spawn(BuildingKind.Merger, out _);
            var rig = new LogisticsRig(BuildingKind.Merger, model);
            var flap0 = ModelLibrary.Find(model, "Einlassklappe0");
            var flap3 = ModelLibrary.Find(model, "Einlassklappe3");
            Assert.NotNull(flap0);
            rig.Step(.1f, default);
            float spin = rig.Spin;
            for (int i = 0; i < 30; i++) rig.Step(1 / 30f, default);
            Assert.AreEqual(spin, rig.Spin, .5f, "idle: the drum stands");
            var work = new LogisticsRigInput { Working = true, Inlets = 2, Outlet = -1, Fill = .5f };
            for (int i = 0; i < 90; i++) rig.Step(1 / 30f, work);
            Assert.AreNotEqual(spin, rig.Spin, "working: the drum turns");
            Assert.Greater(Quaternion.Angle(Quaternion.identity, flap0.localRotation), 60, "the first chain's flap is open");
            Assert.Less(Quaternion.Angle(Quaternion.identity, flap3.localRotation), 1, "no fourth chain, the flap stays shut");
            Assert.AreEqual(.5f, ModelLibrary.Find(model, "Fuellstand").localScale.y, .02f, "the sight glass shows the store");
        }

        [Test]
        public void TheSorterHeadTurnsToTheOutletAndOnlyItsGateLifts()
        {
            var model = Spawn(BuildingKind.Sorter, out _);
            var rig = new LogisticsRig(BuildingKind.Sorter, model);
            var gateB = ModelLibrary.Find(model, "Klappe1");
            var gateA = ModelLibrary.Find(model, "Klappe0");
            Vector3 restB = gateB.localPosition, restA = gateA.localPosition;
            var work = new LogisticsRigInput { Working = true, Outlet = 1 };
            for (int i = 0; i < 60; i++) rig.Step(1 / 30f, work);
            Assert.AreEqual(LogisticsRig.HeadAngle(1), Mathf.DeltaAngle(0, rig.Yaw), .5f, "head at outlet B");
            Assert.AreEqual(LogisticsRig.GeometryOf(BuildingKind.Sorter).Gate, gateB.localPosition.y - restB.y, .01f, "gate B lifted");
            Assert.AreEqual(restA.y, gateA.localPosition.y, .001f, "gate A shut");
        }

        [Test]
        public void TheStationClampsAndArmCloseWhileACourierIsDocked()
        {
            var model = Spawn(BuildingKind.DroneSender, out _);
            var rig = new LogisticsRig(BuildingKind.DroneSender, model);
            var clamp = ModelLibrary.Find(model, "Landeklammer0");
            var arm = ModelLibrary.Find(model, "Ladearm");
            for (int i = 0; i < 60; i++) rig.Step(1 / 30f, new LogisticsRigInput { Docked = true, Outlet = -1 });
            Assert.AreEqual(1, rig.Dock, 1e-4f);
            Assert.AreEqual(LogisticsRig.GeometryOf(BuildingKind.DroneSender).Clamp, Quaternion.Angle(Quaternion.identity, clamp.localRotation), .5f);
            Assert.AreEqual(LogisticsRig.GeometryOf(BuildingKind.DroneSender).Arm, Quaternion.Angle(Quaternion.identity, arm.localRotation), .5f);
            for (int i = 0; i < 60; i++) rig.Step(1 / 30f, new LogisticsRigInput { Outlet = -1 });
            Assert.AreEqual(0, rig.Dock, 1e-4f, "open again after take-off");
            Assert.Less(Quaternion.Angle(Quaternion.identity, clamp.localRotation), .5f);
        }
    }
}
