using NUnit.Framework;
using PlanetHarvest.Vehicles;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// The suspension as a rule (#526, #527): the running gear follows the ground at once within its travel, the body is a
    /// damped mass above it that keeps calm at every frame time, and a strut's halves look at each other.
    /// </summary>
    public class SuspensionTests
    {
        private static readonly SuspensionSpec Spec = new SuspensionSpec(1.5f, 1, .12f, 3, 4, 2, -3, .10f, .08f);

        /// <summary>Four wheels: front left, front right, rear left, rear right.</summary>
        private static Suspension Car(SuspensionSpec spec) => new Suspension(spec, new[]
        {
            new Vector3(-1, 0, 2), new Vector3(1, 0, 2), new Vector3(-1, 0, -2), new Vector3(1, 0, -2)
        });

        private static void Run(Suspension s, float[] ground, float seconds, float frame, float push = 0, float turn = 0)
        {
            for (float t = 0; t < seconds; t += frame) s.Step(frame, ground, 0, 0, 0, push, turn);
        }

        [Test]
        public void OnLevelGroundNothingMoves()
        {
            var s = Car(Spec);
            Run(s, new float[4], 2, 1 / 60f);
            Assert.AreEqual(0, s.Heave, 1e-6f);
            Assert.AreEqual(0, s.Pitch, 1e-6f);
            Assert.AreEqual(0, s.Roll, 1e-6f);
            for (int i = 0; i < 4; i++) Assert.AreEqual(0, s.Travel(i), 1e-6f);
        }

        [Test]
        public void TheGearTakesAStepAtOnceAndTheBodyFollowsSoftly()
        {
            var s = Car(Spec);
            var ground = new[] { .06f, .06f, .06f, .06f };
            s.Step(1 / 60f, ground);
            // The wheels are up on the step in the first frame, the body has hardly moved.
            Assert.Greater(s.Travel(0), .5f, "the gear is pushed in at once");
            Assert.Less(s.Heave, .003f, "the body has not jumped");
            float last = s.Heave, highest = 0;
            for (int i = 0; i < 180; i++)
            {
                s.Step(1 / 60f, ground);
                Assert.GreaterOrEqual(s.Heave, last - 1e-5f, "it rises evenly, without swinging back (damping 1)");
                last = s.Heave;
                highest = Mathf.Max(highest, s.Heave);
            }
            // It goes along with its share of the ground, the gear keeps the rest.
            Assert.AreEqual(Spec.Follow * .06f, s.Heave, .002f);
            Assert.LessOrEqual(highest, Spec.Follow * .06f + .001f, "no overshoot");
            Assert.AreEqual((.06f - s.Heave) / Spec.FullTravel, s.Travel(0), 1e-4f);
        }

        [Test]
        public void ItSettlesTheSameAtEveryFrameTimeAndNeverLeavesItsLimits()
        {
            foreach (float frame in new[] { 1 / 240f, 1 / 120f, 1 / 60f, 1 / 30f, 1 / 20f, .5f })
            {
                var s = Car(Spec);
                // A hard case: a step as high as the travel under the front, full brake, full turn.
                var ground = new[] { .1f, .1f, 0, 0 };
                for (float t = 0; t < 4; t += frame)
                {
                    s.Step(frame, ground, 0, 0, 0, -1, 1);
                    Assert.IsFalse(float.IsNaN(s.Heave) || float.IsNaN(s.Pitch) || float.IsNaN(s.Roll), $"frame {frame}: numbers");
                    Assert.LessOrEqual(Mathf.Abs(s.Heave), Spec.Heave + 1e-5f, $"frame {frame}: heave");
                    Assert.LessOrEqual(Mathf.Abs(s.Pitch), Spec.Pitch + 1e-4f, $"frame {frame}: pitch");
                    Assert.LessOrEqual(Mathf.Abs(s.Roll), Spec.Roll + 1e-4f, $"frame {frame}: roll");
                    for (int i = 0; i < 4; i++) Assert.LessOrEqual(Mathf.Abs(s.Travel(i)), 1 + 1e-5f, $"frame {frame}: travel");
                }
                // The front stands 0.1 m higher over 4 m: 1.43 degrees nose up, half of it for the body, less the brake dive.
                float slope = Mathf.Atan(.1f / 4) * Mathf.Rad2Deg;
                Assert.AreEqual(Spec.Follow * slope - Spec.Dive, s.Pitch, .05f, $"frame {frame}: pitch at rest");
                Assert.AreEqual(Spec.Lean, s.Roll, .05f, $"frame {frame}: it leans into the curve");
                Assert.AreEqual(Spec.Follow * .05f, s.Heave, .003f, $"frame {frame}: heave at rest");
            }
        }

        [Test]
        public void GroundUnderOneSideTiltsTheBodyThatWayAndPushesThatGearIn()
        {
            var s = Car(Spec);
            // Higher under the two right wheels.
            Run(s, new[] { 0, .08f, 0, .08f }, 3, 1 / 60f);
            Assert.Greater(s.Roll, .3f, "right side up");
            Assert.AreEqual(0, s.Pitch, .01f);
            Assert.Greater(s.Travel(1), s.Travel(0) + .3f, "the right gear is pushed in further than the left");
            // Higher under the nose.
            s.Reset();
            Run(s, new[] { .08f, .08f, 0, 0 }, 3, 1 / 60f);
            Assert.Greater(s.Pitch, .2f, "nose up");
            Assert.AreEqual(0, s.Roll, .01f);
        }

        [Test]
        public void TwoStationsInARowGiveNoRoll()
        {
            var s = new Suspension(Spec, new[] { new Vector3(0, 0, 1), new Vector3(0, 0, -1) });
            Run(s, new[] { .05f, -.05f }, 3, 1 / 60f);
            Assert.Greater(s.Pitch, .5f);
            Assert.AreEqual(0, s.Roll, 1e-5f);
            Assert.AreEqual(0, s.Heave, 1e-4f, "the ground under the middle has not risen");
        }

        [Test]
        public void AJoltOfTheChassisLeavesTheBodyWhereItWasAndItComesBack()
        {
            var s = Car(Spec);
            var level = new float[4];
            const float frame = 1 / 60f;
            // The chassis is thrown up at 1 m/s for one frame (1.7 cm) and stands again.
            s.Step(frame, level, 1);
            float after = s.Heave;
            // The damper passes a part of the jolt on, the rest of the way the chassis rises under the body.
            Assert.That(after, Is.InRange(-frame, -.6f * frame), "the body mostly stayed where it was");
            Assert.Greater(s.Travel(0), 0, "and the gear took the way");
            s.Step(frame, level, -1);
            float lowest = 0;
            for (int i = 0; i < 240; i++)
            {
                s.Step(frame, level);
                lowest = Mathf.Min(lowest, s.Heave);
            }
            Assert.Greater(lowest, -.03f, "a jolt of 1.7 cm is no dive");
            Assert.AreEqual(0, s.Heave, 1e-3f, "back at rest");
        }

        [Test]
        public void AHardJoltIsCaughtBeforeTheEndOfTheWayInsteadOfStoppingThereInOneFrame()
        {
            var s = Car(Spec);
            var level = new float[4];
            const float frame = 1 / 60f;
            // The chassis is thrown up at 3 m/s and keeps that speed: without stops the body would dive 0.13 m, past its way.
            s.Step(frame, level, 3);
            float last = s.Heave, lowest = 0, hardest = 0;
            float speed = (s.Heave - 0) / frame;
            for (int i = 0; i < 120; i++)
            {
                s.Step(frame, level);
                float now = (s.Heave - last) / frame;
                hardest = Mathf.Max(hardest, Mathf.Abs(now - speed) / frame);
                speed = now;
                last = s.Heave;
                lowest = Mathf.Min(lowest, s.Heave);
            }
            Assert.Greater(lowest, -Spec.Heave, "caught by the stop before the end of the way");
            Assert.Less(lowest, -Suspension.SoftShare * Spec.Heave, "and it did use the way");
            // Stopping 3 m/s within one frame would be 180 m/s².
            Assert.Less(hardest, 70, "no stop within one frame");
        }

        [Test]
        public void TheHoverSpringTakesRisingGroundAtOnceAndGroundThatFallsAwaySlowly()
        {
            const float tick = .02f;
            Assert.AreEqual(.3f, PlanetHarvest.Player.RadialPlayer.HoverEased(.5f, .3f, 4, tick), 1e-6f, "the ground comes up: at once");
            Assert.AreEqual(.58f, PlanetHarvest.Player.RadialPlayer.HoverEased(.5f, 1.5f, 4, tick), 1e-6f, "a probe past an edge: 8 cm a step");
            Assert.AreEqual(.9f, PlanetHarvest.Player.RadialPlayer.HoverEased(float.MaxValue, .9f, 4, tick), 1e-6f, "the first reading counts as it is");
        }

        [Test]
        public void WithoutGroundTheGearHangsOutAndResetPutsEverythingToRest()
        {
            var s = Car(Spec);
            Run(s, new[] { float.NaN, 0, 0, 0 }, 1, 1 / 60f);
            Assert.AreEqual(-Spec.TravelOut / Spec.FullTravel, s.Travel(0), 1e-5f);
            Assert.AreEqual(0, s.Travel(3), .05f);
            Run(s, new[] { .1f, .1f, 0, 0 }, 1, 1 / 60f, 1, 1);
            s.Reset();
            Assert.AreEqual(0, s.Heave);
            Assert.AreEqual(0, s.Pitch);
            Assert.AreEqual(0, s.Roll);
            Assert.AreEqual(0, s.Travel(0));
        }

        [Test]
        public void EveryVehicleThatTouchesTheGroundHasASuspensionAndTheLeviathanNone()
        {
            foreach (VehicleKind kind in System.Enum.GetValues(typeof(VehicleKind)))
            {
                var spec = SuspensionSpec.Of(kind);
                if (kind == VehicleKind.Leviathan) Assert.IsFalse(spec.Valid, "it swims through the rock");
                else
                {
                    Assert.IsTrue(spec.Valid, kind.ToString());
                    Assert.That(spec.Frequency, Is.InRange(.5f, 2.5f), kind + ": own frequency");
                    Assert.That(spec.Damping, Is.InRange(.5f, 1.2f), kind + ": damping");
                }
            }
        }

        [Test]
        public void AStrutLooksAtItsOtherEndAndItsSpringKeepsItsSeats()
        {
            // Rod joint moves from straight below the cylinder's joint to 30 degrees aside.
            Vector3 rest = Vector3.down, now = Quaternion.Euler(0, 0, 30) * Vector3.down;
            Quaternion turn = StrutPairs.Turn(rest, now);
            Assert.Less(Vector3.Angle(turn * rest, now), .01f);
            Assert.AreEqual(30, Quaternion.Angle(Quaternion.identity, turn), .01f, "the shortest turn, no twist");
            // Joints 0.5 m apart, spring 0.3 m: 5 cm closer squeezes the spring by 5 cm, both seats stay on their halves.
            Assert.AreEqual(.25f / .3f, StrutPairs.Squeeze(.5f, .45f, .3f), 1e-5f);
            Assert.AreEqual(1, StrutPairs.Squeeze(.5f, .5f, .3f), 1e-6f);
            Assert.AreEqual(.2f, StrutPairs.Squeeze(.5f, .1f, .3f), 1e-6f, "never flatter than coil on coil");
        }

        [Test]
        public void AModelsStrutsAreFoundAimedAndSqueezed()
        {
            var model = new GameObject("Model").transform;
            try
            {
                Transform Node(string name, Transform parent, Vector3 at)
                {
                    var t = new GameObject(name).transform;
                    t.SetParent(parent, false);
                    t.position = at;
                    return t;
                }
                var hull = Node("Rumpf", model, Vector3.zero);
                var arm = Node("Schwinge", hull, new Vector3(0, .2f, 1));
                var cylinder = Node("Federbein0_Zylinder", hull, new Vector3(0, 1, 1));
                var spring = Node("Federbein0_Spirale", cylinder, new Vector3(0, .9f, 1));
                var rod = Node("Federbein0_Stange", arm, new Vector3(0, .2f, 1));
                Node("Federbein0_Sitz", rod, new Vector3(0, .3f, 1));
                var struts = StrutPairs.Create(model);
                Assert.NotNull(struts);
                Assert.AreEqual(1, struts.Count);
                // The arm swings up and ahead: the joints come closer and the line between them leans.
                arm.position = new Vector3(0, .4f, 1.3f);
                struts.Aim();
                Vector3 line = (rod.position - cylinder.position).normalized;
                Assert.Less(Vector3.Angle(cylinder.rotation * Vector3.down, line), .05f, "the cylinder looks at the rod's joint");
                Assert.Less(Vector3.Angle(rod.rotation * Vector3.down, line), .05f, "the rod lies in the same line");
                float length = Vector3.Distance(rod.position, cylinder.position);
                Assert.AreEqual((.6f + length - .8f) / .6f, spring.parent.localScale.y, 1e-4f, "the spring spans its seats");
                Assert.AreEqual(1, spring.parent.localScale.x, 1e-6f, "and keeps its width");
            }
            finally
            {
                Object.DestroyImmediate(model.gameObject);
            }
        }

        [Test]
        public void ASmallerModelMovesItsGearFurtherInItsOwnMetres()
        {
            var s = Car(Spec);
            var ground = new float[4];
            ground[0] = .5f * Spec.TravelIn;
            s.Step(1 / 60f, ground, 0, 0, 0, 0, 0);
            float world = s.Travel(0);
            Assert.Greater(world, .2f);
            Assert.AreEqual(world, s.Signal(0, 1), 1e-6f, "a model at full size: the signal is the travel");
            Assert.AreEqual(Mathf.Min(world / .8f, Spec.TravelIn / Spec.FullTravel), s.Signal(0, .8f), 1e-6f, "a smaller model moves further");
            ground[0] = 10;
            s.Reset();
            s.Step(1 / 60f, ground, 0, 0, 0, 0, 0);
            Assert.AreEqual(Spec.TravelIn / Spec.FullTravel, s.Signal(0, .5f), 1e-6f, "never past the way of the model");
            Assert.AreEqual(0, s.Signal(0, 0), "no scale, no signal");
        }
    }
}
