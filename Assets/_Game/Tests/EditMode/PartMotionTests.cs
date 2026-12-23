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

        [Test]
        public void ASwollenPartReturnsToItsExactSize()
        {
            Part("Arm").localScale = Vector3.one * 2;
            var motion = new PartMotion(model.transform, new[] { new MoveSpec("Arm", Move.Swell, Vector3.up, .5f, 0) });
            var signals = new float[] { 1 };
            motion.Step(1000, signals);
            Assert.AreEqual(3, Part("Arm").localScale.x, 1e-4f);
            signals[0] = 0;
            motion.Step(1000, signals);
            Assert.AreEqual(2, Part("Arm").localScale.x, 1e-6f, "one large step back to rest");
        }

        [Test]
        public void ASettledModelStandsAtItsSignalsAndItsWavesFadeIn()
        {
            var motion = new PartMotion(model.transform, new[]
            {
                new MoveSpec("Tor*", Move.Slide, Vector3.up, 1, 0, delay: .5f), new MoveSpec("Rad", Move.Spin, Vector3.right, 100, 0),
                new MoveSpec("Arm", Move.Bob, Vector3.up, 1, 0, 1000, rate: 1, phase: .25f, pace: Pace.Way)
            });
            var signals = new float[] { 1 };
            motion.Settle(signals, new[] { 4f });
            for (int i = 0; i < 3; i++) Assert.AreEqual(3, Part("Tor" + i).localPosition.y, 1e-4f, "slat " + i);
            Assert.AreEqual(40, Turned("Rad"), .1f, "4 s at 100 degrees per second");
            Assert.AreEqual(2, Part("Arm").localPosition.y, 1e-4f, "the wave rests");
            float last = 2;
            for (float t = 0; t < PartMotion.WakeSeconds + .1f; t += .05f)
            {
                motion.Step(.05f, signals);
                float now = Part("Arm").localPosition.y;
                Assert.That(now - last, Is.InRange(-1e-4f, .04f), "it swells without a jump");
                last = now;
            }
            Assert.AreEqual(3, last, 1e-3f, "and is fully there in the end");
            motion.Settle(signals);
            Assert.AreEqual(0, Turned("Rad"), .1f, "nothing has run: at rest");
        }

        private const float Link = .25f, Bend = 30;

        /// <summary>A chain: straight run "Arm", bent run "Tor0" and a wheel "Rad" on the way of signal 0.</summary>
        private PartMotion Chain() => new PartMotion(model.transform, new[]
        {
            new MoveSpec("Arm", Move.Scroll, Vector3.forward, Link, 0), new MoveSpec("Tor0", Move.ScrollTurn, Vector3.right, Bend, 0, pitch: Link),
            new MoveSpec("Rad", Move.Roll, Vector3.right, 90, 0), new MoveSpec("Tor1", Move.Scroll, Vector3.forward, -Link, 0)
        });

        /// <summary>Turn of a part about the parent's x axis since its rest (degrees, signed).</summary>
        private float Turned(string name) =>
            Vector3.SignedAngle(Vector3.forward, Part(name).localRotation * Quaternion.Inverse(Quaternion.Euler(0, 90, 0)) * Vector3.forward, Vector3.right);

        [Test]
        public void AChainFollowsTheSignOfItsWayAndRestsWithoutOne()
        {
            var motion = Chain();
            Assert.AreEqual(4, motion.Tracks);
            var signals = new float[] { 0 };
            motion.Step(.02f, signals);
            Assert.AreEqual(3, Part("Arm").localPosition.z, 1e-4f, "no way: at rest");
            Assert.AreEqual(0, Turned("Tor0"), .01f);
            Assert.AreEqual(0, Turned("Rad"), .01f);
            foreach (float way in new[] { .05f, -.05f })
            {
                signals[0] = way;
                motion.Step(.02f, signals);
                Assert.AreEqual(3 + way, Part("Arm").localPosition.z, 1e-4f, "at once and as far as the way goes: " + way);
                Assert.AreEqual(3 - way, Part("Tor1").localPosition.z, 1e-4f, "a negative amount runs back: " + way);
                Assert.AreEqual(Bend * way / Link, Turned("Tor0"), .05f, "the bend in step: " + way);
                Assert.AreEqual(90 * way, Turned("Rad"), .05f, "the wheel: " + way);
            }
            motion.Step(5, signals);
            Assert.AreEqual(3 - .05f, Part("Arm").localPosition.z, 1e-4f, "time does not move a chain");
        }

        [Test]
        public void AChainStartsAgainAfterEveryLink()
        {
            var motion = Chain();
            var signals = new float[] { 0 };
            const float step = .01f;
            float last = 0;
            int jumps = 0;
            motion.Step(.02f, signals);
            for (int i = 1; i <= 200; i++)
            {
                signals[0] = i * step;
                motion.Step(.02f, signals);
                float now = Part("Arm").localPosition.z - 3;
                Assert.LessOrEqual(Mathf.Abs(now), Link * .5f + 1e-4f, "never farther than half a link");
                Assert.AreEqual(now / Link * Bend, Turned("Tor0"), .05f, "straight and bent run jump together");
                float moved = now - last;
                if (moved < 0)
                {
                    jumps++;
                    Assert.AreEqual(step - Link, moved, 1e-3f, "back by exactly one link, where the next one looks the same");
                }
                else Assert.AreEqual(step, moved, 1e-3f, "on with the way");
                last = now;
            }
            Assert.AreEqual(8, jumps, "2 m are eight links");
            Assert.That(() => motion.Step(.02f, signals), Is.Not.AllocatingGCMemory());
        }
    }
}
