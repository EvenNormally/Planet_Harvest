using NUnit.Framework;
using PlanetHarvest.Audio;
using PlanetHarvest.Vehicles;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>The engine of a vehicle as levels and pitches of its layers (<see cref="EngineTone"/>, pure).</summary>
    public sealed class EngineToneTests
    {
        private const float Frame = 1 / 60f;

        private static readonly VehicleKind[] Kinds =
        {
            VehicleKind.HoverBike, VehicleKind.HoverHauler, VehicleKind.GiantDrill, VehicleKind.BucketWheel,
            VehicleKind.DriftCollector, VehicleKind.CrystalCrawler, VehicleKind.Leviathan
        };

        private static EngineState Running(VehicleKind kind, EngineInput input, float seconds = 6)
        {
            var state = new EngineState();
            EngineTone.Begin(ref state, true);
            Run(kind, input, ref state, seconds);
            return state;
        }

        private static void Run(VehicleKind kind, EngineInput input, ref EngineState state, float seconds)
        {
            var voice = EngineTone.Of(kind);
            for (float t = 0; t < seconds; t += Frame) EngineTone.Step(voice, input, ref state, Frame);
        }

        [Test]
        public void EveryTypeHasAnEngineOfItsOwn()
        {
            Assert.AreEqual(VehicleBay.Count, Kinds.Length);
            foreach (var kind in Kinds)
            {
                var voice = EngineTone.Of(kind);
                Assert.AreNotEqual(SoundId.None, voice.Start, kind.ToString());
                Assert.AreNotEqual(SoundId.None, voice.Stop, kind.ToString());
                Assert.AreNotEqual(SoundId.None, voice.Idle, kind.ToString());
                Assert.AreNotEqual(SoundId.None, voice.Run, kind.ToString());
                Assert.Greater(voice.Reach, 0, kind.ToString());
                Assert.AreEqual(VehicleBay.Spec(kind).Heavy, voice.Heavy, kind.ToString());
                foreach (var other in Kinds)
                    if (other != kind) Assert.AreNotEqual(voice.Idle, EngineTone.Of(other).Idle);
            }
            Assert.AreEqual(SoundId.WheelSlew, EngineTone.Of(VehicleKind.BucketWheel).Layer(EngineTone.Slew));
            Assert.AreEqual(SoundId.None, EngineTone.Of((VehicleKind)99).Idle);
        }

        [TestCaseSource(nameof(Kinds))]
        public void AStandingVehicleOnlyIdles(VehicleKind kind)
        {
            var state = Running(kind, default);
            Assert.AreEqual(1, state.Level(EngineTone.Idle), 1e-3f);
            Assert.AreEqual(1, state.Pitch(EngineTone.Idle), 1e-3f);
            Assert.AreEqual(0, state.Level(EngineTone.Run), 1e-3f);
            Assert.AreEqual(0, state.Level(EngineTone.Tool), 1e-3f);
            Assert.AreEqual(0, state.Level(EngineTone.Slew), 1e-3f);
        }

        [TestCaseSource(nameof(Kinds))]
        public void FasterIsLouderAndHigherAndTheIdleStepsBack(VehicleKind kind)
        {
            float level = 0, pitch = 0, idle = 1;
            for (int i = 1; i <= 5; i++)
            {
                var state = Running(kind, new EngineInput { Speed = i / 5f, Boost = i == 5 ? 1 : 0 });
                Assert.Greater(state.Level(EngineTone.Run), level - 1e-3f);
                Assert.Greater(state.Pitch(EngineTone.Run), pitch);
                Assert.LessOrEqual(state.Level(EngineTone.Idle), idle + 1e-3f);
                Assert.That(state.Pitch(EngineTone.Run), Is.InRange(EngineTone.CrawlPitch, EngineTone.TopPitch + 1e-3f));
                level = state.Level(EngineTone.Run);
                pitch = state.Pitch(EngineTone.Run);
                idle = state.Level(EngineTone.Idle);
            }
            Assert.Greater(level, .75f);
            Assert.Less(idle, .65f);
        }

        [Test]
        public void TheTopSpeedOfTheBikeTakesItsBoost()
        {
            var cruise = Running(VehicleKind.HoverBike, new EngineInput { Speed = 1 });
            var top = Running(VehicleKind.HoverBike, new EngineInput { Speed = 1, Boost = 1 });
            Assert.AreEqual(0, cruise.Level(EngineTone.Tool), 1e-3f);
            Assert.AreEqual(1, top.Level(EngineTone.Tool), 1e-3f);
            Assert.Greater(top.Pitch(EngineTone.Run), cruise.Pitch(EngineTone.Run) + .2f);
            Assert.AreEqual(EngineTone.TopPitch, top.Pitch(EngineTone.Run), .01f);
        }

        [TestCase(VehicleKind.DriftCollector)]
        [TestCase(VehicleKind.CrystalCrawler)]
        [TestCase(VehicleKind.Leviathan)]
        public void AlienEnginesKeepTheirChordTogether(VehicleKind kind)
        {
            var state = new EngineState();
            EngineTone.Begin(ref state, false);
            var voice = EngineTone.Of(kind);
            for (int i = 0; i < 400; i++)
            {
                EngineTone.Step(voice, new EngineInput { Speed = i < 200 ? 1 : 0, Load = .5f, Slope = .3f }, ref state, Frame);
                Assert.AreEqual(state.Pitch(EngineTone.Idle), state.Pitch(EngineTone.Run), 1e-6f);
            }
        }

        [TestCaseSource(nameof(Kinds))]
        public void TheEngineHasInertiaAndNoSteps(VehicleKind kind)
        {
            var state = Running(kind, new EngineInput { Speed = 1, Boost = 1, Throttle = 1 });
            float level = state.Level(EngineTone.Run), pitch = state.Pitch(EngineTone.Run), full = state.Rev;
            var voice = EngineTone.Of(kind);
            for (int i = 0; i < 180; i++)
            {
                EngineTone.Step(voice, default, ref state, Frame);
                Assert.Less(Mathf.Abs(state.Level(EngineTone.Run) - level), .1f, "level, frame " + i);
                Assert.Less(Mathf.Abs(state.Pitch(EngineTone.Run) - pitch), .06f, "pitch, frame " + i);
                level = state.Level(EngineTone.Run);
                pitch = state.Pitch(EngineTone.Run);
                if (i == 14) Assert.Greater(state.Rev, full * .4f, "still turning after a quarter of a second");
            }
            Assert.Less(state.Rev, .05f);
        }

        [Test]
        public void TheIdleWaitsForTheStart()
        {
            foreach (var kind in Kinds)
            {
                var voice = EngineTone.Of(kind);
                var state = new EngineState();
                EngineTone.Begin(ref state, false);
                Run(kind, default, ref state, voice.WakeAt - .05f);
                Assert.AreEqual(0, state.Level(EngineTone.Idle), 1e-3f, kind.ToString());
                Run(kind, default, ref state, voice.WakeFade + .1f);
                Assert.AreEqual(1, state.Level(EngineTone.Idle), 1e-3f, kind.ToString());

                EngineTone.Begin(ref state, true);
                EngineTone.Step(voice, default, ref state, Frame);
                Assert.AreEqual(1, state.Level(EngineTone.Idle), 1e-3f, "it already ran: " + kind);
            }
        }

        [Test]
        public void AHeavyMachineLaboursUphillAndInTheRock()
        {
            var level = Running(VehicleKind.GiantDrill, new EngineInput { Speed = .6f });
            var uphill = Running(VehicleKind.GiantDrill, new EngineInput { Speed = .6f, Slope = .4f });
            var digging = Running(VehicleKind.GiantDrill, new EngineInput { Speed = .6f, Digging = true, Cutting = true });
            var worst = Running(VehicleKind.GiantDrill,
                new EngineInput { Speed = .6f, Slope = 1, Load = 1, Digging = true, Cutting = true, Stalled = true });
            Assert.Less(uphill.Pitch(EngineTone.Run), level.Pitch(EngineTone.Run));
            Assert.Less(digging.Pitch(EngineTone.Run), level.Pitch(EngineTone.Run));
            Assert.GreaterOrEqual(worst.Pitch(EngineTone.Run), level.Pitch(EngineTone.Run) * (1 - EngineTone.MostSag) - .01f);
            var bike = Running(VehicleKind.HoverBike, new EngineInput { Speed = .6f, Slope = 1 });
            Assert.AreEqual(Running(VehicleKind.HoverBike, new EngineInput { Speed = .6f }).Pitch(EngineTone.Run), bike.Pitch(EngineTone.Run), 1e-4f);
        }

        [TestCase(VehicleKind.GiantDrill)]
        [TestCase(VehicleKind.BucketWheel)]
        public void AToolRunsFreeQuieterThanInTheRock(VehicleKind kind)
        {
            var free = Running(kind, new EngineInput { Digging = true });
            var cutting = Running(kind, new EngineInput { Digging = true, Cutting = true });
            Assert.AreEqual(EngineTone.FreeTool, free.Level(EngineTone.Tool), .01f);
            Assert.AreEqual(1, cutting.Level(EngineTone.Tool), .01f);
            Assert.That(free.Pitch(EngineTone.Tool), Is.InRange(EngineTone.ToolLow, EngineTone.ToolHigh));
            Assert.That(cutting.Pitch(EngineTone.Tool), Is.InRange(EngineTone.ToolLow, EngineTone.ToolHigh));
            Assert.Greater(cutting.Rev, 0, "a tool wants power, also from a machine that stands");
        }

        [Test]
        public void TheBucketsAreHeardAsOftenAsTheyAreSeen()
        {
            var state = Running(VehicleKind.BucketWheel, new EngineInput { Digging = true, Cutting = true });
            Assert.AreEqual(12 * BucketWheelRig.SpinDegreesPerSecond / 360, 1.25f * state.Pitch(EngineTone.Tool), .01f);
        }

        [Test]
        public void TheBoomIsHeardWhileItSlews()
        {
            var slow = Running(VehicleKind.BucketWheel, new EngineInput { Slew = -.3f });
            var fast = Running(VehicleKind.BucketWheel, new EngineInput { Slew = 1 });
            Assert.Greater(slow.Level(EngineTone.Slew), .3f);
            Assert.Greater(fast.Level(EngineTone.Slew), slow.Level(EngineTone.Slew));
            Assert.Greater(fast.Pitch(EngineTone.Slew), slow.Pitch(EngineTone.Slew));
            Assert.AreEqual(0, Running(VehicleKind.GiantDrill, new EngineInput { Slew = 1 }).Level(EngineTone.Slew));
        }

        [Test]
        public void AChargeClimbsAndBreaksOff()
        {
            var state = Running(VehicleKind.CrystalCrawler, new EngineInput { Charge = .01f }, .1f);
            Assert.AreEqual(EngineTone.ChargeLow, state.Pitch(EngineTone.Tool), .02f);
            Run(VehicleKind.CrystalCrawler, new EngineInput { Charge = 1 }, ref state, Frame);
            Assert.AreEqual(EngineTone.ChargeHigh, state.Pitch(EngineTone.Tool), 1e-3f);
            Assert.AreEqual(1, state.Level(EngineTone.Tool), 1e-3f);
            Run(VehicleKind.CrystalCrawler, default, ref state, Frame);
            Assert.AreEqual(0, state.Level(EngineTone.Tool));
            Assert.AreEqual(EngineTone.ChargeHigh, state.Pitch(EngineTone.Tool), 1e-3f, "no slide down");
        }

        [Test]
        public void TheSameSoundAtEveryFrameRate()
        {
            var voice = EngineTone.Of(VehicleKind.HoverHauler);
            var input = new EngineInput { Speed = .8f, Throttle = 1, Load = .4f };
            EngineState fast = new EngineState(), slow = new EngineState();
            EngineTone.Begin(ref fast, true);
            EngineTone.Begin(ref slow, true);
            for (int i = 0; i < 60; i++) EngineTone.Step(voice, input, ref fast, 1 / 120f);
            for (int i = 0; i < 15; i++) EngineTone.Step(voice, input, ref slow, 1 / 30f);
            Assert.AreEqual(fast.Pitch(EngineTone.Run), slow.Pitch(EngineTone.Run), .01f);
            Assert.AreEqual(fast.Level(EngineTone.Run), slow.Level(EngineTone.Run), .01f);
        }

        [Test]
        public void StandingTimeChangesNothing()
        {
            var state = Running(VehicleKind.GiantDrill, new EngineInput { Speed = 1 });
            float rev = state.Rev, since = state.Since;
            EngineTone.Step(EngineTone.Of(VehicleKind.GiantDrill), default, ref state, 0);
            Assert.AreEqual(rev, state.Rev);
            Assert.AreEqual(since, state.Since);
        }

        [Test]
        public void ALongBodyIsHeardFromItsNearestPoint()
        {
            Vector3 beside = EngineTone.Nearest(Vector3.zero, Vector3.forward, 20, new Vector3(5, 0, 12));
            Assert.AreEqual(0, (beside - new Vector3(0, 0, 12)).magnitude, 1e-4f);
            Vector3 ahead = EngineTone.Nearest(Vector3.zero, Vector3.forward, 20, new Vector3(0, 0, 90));
            Assert.AreEqual(0, (ahead - new Vector3(0, 0, 20)).magnitude, 1e-4f);

            Vector3 seat = EngineTone.Within(new Vector3(0, 0, 40), Vector3.zero, 3.5f);
            Assert.AreEqual(0, (seat - new Vector3(0, 0, 3.5f)).magnitude, 1e-4f);
            Assert.AreEqual(Vector3.one, EngineTone.Within(Vector3.one, Vector3.zero, 3.5f), "already near");
        }
    }
}
