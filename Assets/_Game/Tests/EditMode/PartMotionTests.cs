using NUnit.Framework;
using PlanetHarvest.Art;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace PlanetHarvest.Tests
{
    /// <summary>Table-driven part movements (ENTSCHEIDUNGEN.md #248).</summary>
    public class PartMotionTests
    {
        private GameObject model;

        [SetUp]
        public void Build()
        {
            model = new GameObject("Modell");
            foreach (string name in new[] { "Tor0", "Tor1", "Tor2", "Arm", "Rad" })
            {
                var part = new GameObject(name).transform;
                part.SetParent(model.transform, false);
                part.localPosition = new Vector3(1, 2, 3);
                part.localRotation = Quaternion.Euler(0, 90, 0);
            }
        }

        [TearDown]
        public void Remove() => Object.DestroyImmediate(model);

        private Transform Part(string name) => model.transform.Find(name);

        private static void Run(PartMotion motion, float seconds, params float[] signals)
        {
            for (float t = 0; t < seconds; t += .05f) motion.Step(.05f, signals);
        }

        [Test]
        public void PartsFollowTheirSignalAndReturnToTheirRest()
        {
            var motion = new PartMotion(model.transform, new[]
            {
                new MoveSpec("Arm", Move.Turn, Vector3.right, 40, 0), new MoveSpec("Arm", Move.Slide, Vector3.up, .5f, 1),
                new MoveSpec("Fehlt", Move.Spin, Vector3.up, 90, 0)
            });
            Assert.AreEqual(2, motion.Tracks, "a missing part is skipped");
            Assert.AreEqual(1, motion.Parts);
            Run(motion, 4, 1, 1);
            Assert.Less(Vector3.Distance(new Vector3(1, 2.5f, 3), Part("Arm").localPosition), .01f);
            Assert.Less(Quaternion.Angle(Quaternion.AngleAxis(40, Vector3.right) * Quaternion.Euler(0, 90, 0), Part("Arm").localRotation), .5f);
            Run(motion, 4, 0, 0);
            Assert.Less(Vector3.Distance(new Vector3(1, 2, 3), Part("Arm").localPosition), .01f);
            Assert.Less(Quaternion.Angle(Quaternion.Euler(0, 90, 0), Part("Arm").localRotation), .5f);
        }

        [Test]
        public void ARowOpensOneAfterTheOtherAndEndsFullyOpen()
        {
            var motion = new PartMotion(model.transform, new[] { new MoveSpec("Tor*", Move.Slide, Vector3.up, 1, 0, 20, delay: .5f) });
            Assert.AreEqual(3, motion.Tracks);
            Run(motion, 2, .5f);
            Assert.Greater(Part("Tor0").localPosition.y, Part("Tor1").localPosition.y + .1f);
            Assert.Greater(Part("Tor1").localPosition.y, Part("Tor2").localPosition.y + .1f);
            Run(motion, 2, 1);
            for (int i = 0; i < 3; i++) Assert.AreEqual(3, Part("Tor" + i).localPosition.y, .01f, "slat " + i);
        }

        [Test]
        public void AWheelSpinsWithItsSignalAndStepsDoNotAllocate()
        {
            var motion = new PartMotion(model.transform, new[]
            {
                new MoveSpec("Rad", Move.Spin, Vector3.up, 90, 0, 50), new MoveSpec("Arm", Move.Sway, Vector3.up, 5, 0)
            });
            var signals = new float[] { 0 };
            motion.Step(.1f, signals);
            var still = Part("Rad").localRotation;
            motion.Step(.1f, signals);
            Assert.Less(Quaternion.Angle(still, Part("Rad").localRotation), .01f, "no signal, no movement");
            signals[0] = 1;
            motion.Step(.5f, signals);
            Assert.Greater(Quaternion.Angle(still, Part("Rad").localRotation), 30);
            Assert.That(() => motion.Step(.02f, signals), Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void ARowMayCountItsCyclesByTheWay()
        {
            var motion = new PartMotion(model.transform, new[]
                { new MoveSpec("Arm", Move.Bob, Vector3.up, 1, 0, 1000, rate: .25f, phase: .25f, pace: Pace.Way) });
            var signals = new float[] { 1 };
            motion.Step(3, signals);
            Assert.AreEqual(3, Part("Arm").localPosition.y, .001f, "a quarter ahead, and time does not move it");
            motion.Step(.1f, signals, 2);
            Assert.AreEqual(1, Part("Arm").localPosition.y, .001f, "half a cycle after 2 m");
        }
    }
}
