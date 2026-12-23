using NUnit.Framework;
using PlanetHarvest.Art;
using PlanetHarvest.Logistics;
using UnityEditor;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Heads of the beam devices turn along the leaving beam: yaw and pitch from a direction, the limits of the models, the
    /// turn over time in any orientation on the planet, and the joints of the four device models.
    /// </summary>
    public class BeamHeadAimTests
    {
        private const string MastPath = "Assets/_Game/Art/Models/TractorMast.fbx";
        private const string HopperPath = "Assets/_Game/Art/Models/BeamHopper.fbx";
        private const string NodePath = "Assets/_Game/Art/Models/Logistics/HoverNode.fbx";
        private const string HoverHopperPath = "Assets/_Game/Art/Models/Logistics/HoverHopper.fbx";

        /// <summary>A pose on the far side of a planet: up is neither world Y nor any other axis.</summary>
        private static readonly Quaternion Tilted = Quaternion.Euler(130, 25, 70);

        private GameObject device;

        [TearDown]
        public void Remove()
        {
            if (device) Object.DestroyImmediate(device);
        }

        /// <summary>Joints like in the models: body, yaw joint, emitter with its pivot in the core.</summary>
        private BeamHeadAim Build(string joint, out Transform table, out Transform head)
        {
            device = new GameObject("Geraet");
            device.transform.SetPositionAndRotation(new Vector3(12, -340, 7), Tilted);
            var body = Child(device.transform, "Mast", Vector3.zero);
            table = Child(body, joint, new Vector3(0, 2.66f, 0));
            head = Child(table, BeamHeadAim.Emitter, new Vector3(0, .54f, 0));
            return BeamHeadAim.Of(device.transform);
        }

        private static Transform Child(Transform parent, string name, Vector3 at)
        {
            var child = new GameObject(name).transform;
            child.SetParent(parent, false);
            child.localPosition = at;
            return child;
        }

        private static float Run(BeamHeadAim aim, float most = 3)
        {
            float time = 0;
            while (aim.Turning && time < most) { aim.Step(.02f); time += .02f; }
            return time;
        }

        [TestCase(0, 0, 1, 0, 0)]
        [TestCase(1, 0, 0, 90, 0)]
        [TestCase(-1, 0, 0, -90, 0)]
        [TestCase(1, 0, 1, 45, 0)]
        [TestCase(0, 1, 1, 0, -45)]
        [TestCase(0, -1, 1, 0, 45)]
        [TestCase(20, -20, 0, 90, 45)]
        public void AnglesPointAlongTheBeam(float x, float y, float z, float yaw, float pitch)
        {
            var along = new Vector3(x, y, z);
            Assert.IsTrue(BeamHeadAim.Angles(along, out float turned, out float tilted));
            Assert.AreEqual(yaw, turned, .01f, "yaw");
            Assert.AreEqual(pitch, tilted, .01f, "pitch, positive = down");
            Vector3 forward = Quaternion.AngleAxis(turned, Vector3.up) * Quaternion.AngleAxis(tilted, Vector3.right) * Vector3.forward;
            Assert.Less(Vector3.Angle(along, forward), .1f, "the head looks along the beam");
        }

        [Test]
        public void SteepBeamsStopAtTheLimitOfTheModelAndKeepTheirYaw()
        {
            Assert.IsTrue(BeamHeadAim.Angles(new Vector3(1, 10, 0), out float yaw, out float pitch));
            Assert.AreEqual(90, yaw, .01f);
            Assert.AreEqual(-BeamHeadAim.MaxPitch, pitch, .001f);
            Assert.IsTrue(BeamHeadAim.Angles(new Vector3(-1, -10, 0), out yaw, out pitch));
            Assert.AreEqual(-90, yaw, .01f);
            Assert.AreEqual(BeamHeadAim.MaxPitch, pitch, .001f);
            Assert.IsTrue(BeamHeadAim.Angles(Vector3.up * 5, out yaw, out pitch));
            Assert.AreEqual(0, yaw, "straight up has no yaw");
            Assert.AreEqual(-BeamHeadAim.MaxPitch, pitch, .001f);
        }

        [Test]
        public void WithoutADirectionTheHeadRests()
        {
            foreach (var along in new[] { Vector3.zero, new Vector3(float.NaN, 0, 1), Vector3.positiveInfinity })
            {
                Assert.IsFalse(BeamHeadAim.Angles(along, out float yaw, out float pitch));
                Assert.AreEqual(0, yaw);
                Assert.AreEqual(0, pitch);
            }
        }

        [TestCase(BeamHeadAim.Fork)]
        [TestCase(BeamHeadAim.Hoop)]
        public void TheFirstAimIsShownAtOnceAndLaterOnesTurnSmoothly(string joint)
        {
            var aim = Build(joint, out _, out var head);
            Assert.IsNotNull(aim);
            Vector3 first = Tilted * new Vector3(6, 1, 3), second = Tilted * new Vector3(-4, -2, 5);
            Assert.IsFalse(aim.Point(first, false), "a loaded save shows the head where it belongs");
            Assert.Less(Vector3.Angle(first, head.forward), .1f);

            Assert.IsTrue(aim.Point(second, false), "a new link turns it");
            Assert.Less(Vector3.Angle(first, head.forward), .1f, "it starts where it was");
            aim.Step(.05f);
            Assert.Greater(Vector3.Angle(first, head.forward), 1);
            Assert.Greater(Vector3.Angle(second, head.forward), 1, "no jump");
            Assert.IsFalse(aim.Point(second, false), "the same direction is not started twice");
            float time = Run(aim);
            Assert.IsFalse(aim.Turning, "it arrives and needs no more steps");
            Assert.Less(time, 1.2f);
            Assert.Less(Vector3.Angle(second, head.forward), .1f);
        }

        [Test]
        public void TheHeadTakesTheShortWayRound()
        {
            var aim = Build(BeamHeadAim.Fork, out var table, out _);
            aim.Point(Tilted * Quaternion.Euler(0, 170, 0) * Vector3.forward, true);
            aim.Point(Tilted * Quaternion.Euler(0, -170, 0) * Vector3.forward, false);
            while (aim.Turning)
            {
                aim.Step(.02f);
                Assert.Less(Vector3.Angle(Vector3.back, table.localRotation * Vector3.forward), 10.5f, "through the back, not through the front");
            }
        }

        [Test]
        public void LosingTheTargetTurnsTheHeadBackToItsRestPose()
        {
            var aim = Build(BeamHeadAim.Fork, out var table, out var head);
            aim.Point(Tilted * new Vector3(3, 2, -3), true);
            Assert.IsTrue(aim.Point(Vector3.zero, false));
            Run(aim);
            Assert.Less(Quaternion.Angle(Quaternion.identity, table.localRotation), .1f);
            Assert.Less(Quaternion.Angle(Quaternion.identity, head.localRotation), .1f);
        }

        [Test]
        public void ANewPoseOfTheDeviceIsAimedAnew()
        {
            var aim = Build(BeamHeadAim.Fork, out _, out var head);
            Vector3 along = Tilted * new Vector3(1, 0, 4);
            aim.Point(along, true);
            device.transform.rotation = Tilted * Quaternion.Euler(0, 90, 0);
            aim.Posed();
            aim.Point(along, false);
            Run(aim);
            Assert.Less(Vector3.Angle(along, head.forward), .1f);
        }

        [Test]
        public void AModelWithoutJointsHasNoHead()
        {
            device = new GameObject("Ersatzform");
            Child(device.transform, "Mast", Vector3.zero);
            Assert.IsNull(BeamHeadAim.Of(device.transform));
        }

        [TestCase(GameModel.TractorMast, MastPath, BeamHeadAim.Fork, BeamNetwork.OrbHeight)]
        [TestCase(GameModel.HoverNode, NodePath, BeamHeadAim.Fork, BeamNetwork.OrbHeight)]
        [TestCase(GameModel.BeamHopper, HopperPath, BeamHeadAim.Hoop, BeamNetwork.HopperHeight)]
        [TestCase(GameModel.HoverHopper, HoverHopperPath, BeamHeadAim.Hoop, BeamNetwork.HopperHeight)]
        public void EveryDeviceModelTurnsItsHeadAroundTheBeamCore(GameModel kind, string path, string joint, float height)
        {
            var model = Spawn(path);
            Assert.IsNotNull(ModelLibrary.Find(model, joint), joint);
            var head = ModelLibrary.Find(model, BeamHeadAim.Emitter);
            var core = ModelLibrary.Find(model, "Strahlkern");
            // The motion table must not write the joints the aim writes.
            foreach (var row in BeamDeviceMotions.Of(kind))
                Assert.IsFalse(row.Part == joint || row.Part == BeamHeadAim.Emitter, row.Part + " belongs to the aim");
            var aim = BeamHeadAim.Of(model);
            Assert.IsNotNull(aim);
            device.transform.SetPositionAndRotation(new Vector3(-200, 90, 250), Tilted);
            foreach (var local in new[] { new Vector3(0, 0, 1), new Vector3(5, 2, 3), new Vector3(-4, -3, -6) })
            {
                Vector3 along = Tilted * local;
                aim.Point(along, true);
                Assert.Less(Vector3.Angle(along, head.forward), .1f, "the front of the head looks along the beam");
                Assert.Less(Vector3.Distance(device.transform.TransformPoint(Vector3.up * height), core.position), .01f,
                    "the core stays where the beam starts");
            }
        }

        /// <summary>The plate of a junction mast lies between what turns below the fork and the fork itself.</summary>
        [TestCase(MastPath)]
        [TestCase(NodePath)]
        public void TheJunctionPlateLiesFreeBelowTheFork(string path)
        {
            var model = Spawn(path);
            var fork = ModelLibrary.Find(model, BeamHeadAim.Fork).GetComponent<Renderer>();
            var ring = ModelLibrary.Find(model, "Ring").GetComponent<Renderer>();
            Assert.LessOrEqual(BeamNetwork.JunctionPlateTop, fork.bounds.min.y, "below the bearing disc of the fork");
            Assert.GreaterOrEqual(BeamNetwork.JunctionPlateTop - BeamNetwork.JunctionPlateThickness, ring.bounds.max.y, "above the ring");
        }

        private Transform Spawn(string path)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.IsNotNull(asset, path);
            device = Object.Instantiate(asset);
            device.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            return device.transform;
        }
    }
}
