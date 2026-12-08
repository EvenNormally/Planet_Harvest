using System.IO;
using NUnit.Framework;
using PlanetHarvest.Art;
using PlanetHarvest.Buildings;
using UnityEditor;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// The rig of the water buildings (<see cref="PumpRig"/>): its geometry equals the Blender modules, the slider crank is
    /// exact, and the imported models really move when a pump works and stand still when it does not.
    /// </summary>
    public class PumpRigTests
    {
        [System.Serializable]
        private sealed class Rig
        {
            public float crank, rod, telescope, @float;
        }

        [System.Serializable]
        private sealed class Manifest
        {
            public string name;
            public Rig rig;
        }

        private GameObject host;

        [SetUp]
        public void SetUp() => host = new GameObject("PumpRigTests");

        [TearDown]
        public void TearDown()
        {
            if (host) Object.DestroyImmediate(host);
        }

        private Transform Spawn(BuildingKind kind)
        {
            var library = AssetDatabase.LoadAssetAtPath<ModelLibrary>("Assets/_Game/ScriptableObjects/ModelLibrary.asset");
            var finish = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Materials/FieldFinish.mat");
            return BuildingModels.Build(kind, 0, host.transform, finish, library, string.Empty, out _);
        }

        [TestCase(BuildingKind.ShorePump)]
        [TestCase(BuildingKind.FloatPump)]
        [TestCase(BuildingKind.SuctionTower)]
        [TestCase(BuildingKind.BallTank)]
        [TestCase(BuildingKind.PumpHub)]
        public void TheGeometryEqualsTheBlenderModule(BuildingKind kind)
        {
            string path = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Tools/Blender/pumpen/manifest",
                BuildingModels.ModelName(kind) + ".json");
            Assert.IsTrue(File.Exists(path), path);
            var manifest = JsonUtility.FromJson<Manifest>(File.ReadAllText(path));
            var geometry = PumpRig.GeometryOf(kind);
            Assert.AreEqual(manifest.rig.crank, geometry.Crank, 1e-4f, "crank");
            Assert.AreEqual(manifest.rig.rod, geometry.Rod, 1e-4f, "rod");
            Assert.AreEqual(manifest.rig.telescope, geometry.Telescope, 1e-4f, "telescope");
            Assert.AreEqual(manifest.rig.@float, geometry.Float, 1e-4f, "float");
            Assert.IsTrue(PumpRig.Has(kind));
        }

        [Test]
        public void ThePistonFollowsTheCrankExactly()
        {
            var g = PumpRig.GeometryOf(BuildingKind.ShorePump);
            Assert.AreEqual(0, PumpRig.PistonOffset(g, 0, 0, out float rod), 1e-5f, "even pistons rest at the top");
            Assert.AreEqual(0, rod, 1e-4f);
            Assert.AreEqual(0, PumpRig.PistonOffset(g, 1, 0, out rod), 1e-5f, "odd pistons rest at the bottom");
            Assert.AreEqual(0, rod, 1e-3f);
            Assert.AreEqual(-2 * g.Crank, PumpRig.PistonOffset(g, 0, 180, out _), 1e-5f, "stroke = two crank radii");
            Assert.AreEqual(2 * g.Crank, PumpRig.PistonOffset(g, 1, 180, out _), 1e-5f);
            for (int degrees = 0; degrees < 360; degrees += 15)
            {
                float offset = PumpRig.PistonOffset(g, 0, degrees, out rod);
                // The lower eye of the rod sits on the crank pin: same side offset, rod length kept.
                float pinSide = g.Crank * Mathf.Sin(degrees * Mathf.Deg2Rad), pinHeight = g.Crank * Mathf.Cos(degrees * Mathf.Deg2Rad);
                float eyeSide = -g.Rod * Mathf.Sin(rod * Mathf.Deg2Rad);
                float eyeHeight = g.Crank + g.Rod + offset - g.Rod * Mathf.Cos(rod * Mathf.Deg2Rad);
                Assert.AreEqual(pinSide, eyeSide, 1e-4f, "side at " + degrees);
                Assert.AreEqual(pinHeight, eyeHeight, 1e-4f, "height at " + degrees);
            }
            Assert.AreEqual(PumpRig.NeedleZero, PumpRig.NeedleAngle(0));
            Assert.AreEqual(PumpRig.NeedleZero + PumpRig.NeedleSweep, PumpRig.NeedleAngle(1));
        }

        [TestCase(BuildingKind.ShorePump)]
        [TestCase(BuildingKind.FloatPump)]
        [TestCase(BuildingKind.SuctionTower)]
        [TestCase(BuildingKind.PumpHub)]
        public void AWorkingPumpMovesAndAnIdleOneStandsStill(BuildingKind kind)
        {
            var model = Spawn(kind);
            var rig = new PumpRig(kind, model);
            Assert.IsTrue(rig.Any, kind + " has parts of the contract");
            var piston = ModelLibrary.Find(model, "Kolben0");
            Assert.NotNull(piston);
            var idle = new PumpRigInput { Speed = 1, Drop = -1 };
            rig.Step(.1f, idle);
            Vector3 rest = piston.localPosition;
            float angle = rig.CrankAngle;
            rig.Step(.5f, idle);
            Assert.AreEqual(angle, rig.CrankAngle, 1e-4f, "no effort, no turn");
            Assert.AreEqual(rest, piston.localPosition);

            var work = new PumpRigInput { Effort = 1, Speed = 1, Fill = .5f, Drop = -1 };
            float lowest = float.MaxValue, highest = float.MinValue;
            for (int i = 0; i < 100; i++)
            {
                rig.Step(1 / 60f, work);
                lowest = Mathf.Min(lowest, piston.localPosition.y);
                highest = Mathf.Max(highest, piston.localPosition.y);
            }
            Assert.AreNotEqual(angle, rig.CrankAngle);
            Assert.AreEqual(2 * PumpRig.GeometryOf(kind).Crank, highest - lowest, .02f, "full stroke within a turn");
            var column = ModelLibrary.Find(model, "Fuellstand");
            if (column) Assert.AreEqual(.5f, column.localScale.y, .01f, "the sight glass shows the tank");
        }

        [Test]
        public void TheFloatingPumpSwingsItsOutriggersDownOnTheBed()
        {
            var model = Spawn(BuildingKind.FloatPump);
            var rig = new PumpRig(BuildingKind.FloatPump, model);
            var leg = ModelLibrary.Find(model, "Stelze0");
            rig.Step(.1f, new PumpRigInput { Speed = 1, Drop = -1 });
            Assert.AreEqual(0, Quaternion.Angle(Quaternion.identity, leg.localRotation), .01f, "up while afloat");
            for (int i = 0; i < 40; i++) rig.Step(.1f, new PumpRigInput { Speed = 1, Drop = -1, Settled = true });
            Assert.AreEqual(180, Quaternion.Angle(Quaternion.identity, leg.localRotation), .5f, "down on the bed");
        }

        [Test]
        public void TheTowerLowersItsNozzleToTheWaterAndTheTankShowsItsFill()
        {
            var tower = Spawn(BuildingKind.SuctionTower);
            var rig = new PumpRig(BuildingKind.SuctionTower, tower);
            var nozzle = ModelLibrary.Find(tower, "Saugkopf");
            rig.Step(.1f, new PumpRigInput { Speed = 1, Drop = -1 });
            float high = tower.InverseTransformPoint(nozzle.position).y;
            rig.Step(.1f, new PumpRigInput { Speed = 1, Drop = -1 });
            for (int i = 0; i < 100; i++) rig.Step(.1f, new PumpRigInput { Speed = 1, Drop = .2f, Intake = new Vector3(-1, 0, -1) });
            float low = tower.InverseTransformPoint(nozzle.position).y;
            Assert.AreEqual(-.2f, low, .45f, "the nozzle hangs at the water line");
            Assert.Less(low, high - 4);
            Assert.AreEqual(45, ModelLibrary.Find(tower, "Ausleger").localEulerAngles.y, .5f, "the jib points at the intake");

            var tank = Spawn(BuildingKind.BallTank);
            var tankRig = new PumpRig(BuildingKind.BallTank, tank);
            var floater = ModelLibrary.Find(tank, "Schwimmer");
            tankRig.Step(.1f, new PumpRigInput { Fill = 0, Drop = -1 });
            float empty = floater.localPosition.y;
            for (int i = 0; i < 40; i++) tankRig.Step(.1f, new PumpRigInput { Fill = 1, Drop = -1 });
            Assert.AreEqual(PumpRig.GeometryOf(BuildingKind.BallTank).Float, floater.localPosition.y - empty, .01f);
        }
    }
}
