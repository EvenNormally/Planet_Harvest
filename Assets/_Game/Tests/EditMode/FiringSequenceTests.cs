using NUnit.Framework;
using PlanetHarvest.Logistics;
using PlanetHarvest.Progression;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>Timetable of a shot (lock, charge, shot, flight, afterglow) and the clock that follows it on host and guests.</summary>
    public class FiringSequenceTests
    {
        private const float Step = 1 / 1000f;
        private const int Segments = 8;

        private static FiringFrame At(float age) => FiringSequence.At(age, Segments);

        [Test]
        public void ThePhasesFollowEachOtherAndMatchTheRules()
        {
            Assert.AreEqual(9, FiringSequence.BlastAt);
            Assert.AreEqual(21, FiringSequence.ArriveAt);
            Assert.AreEqual(30, FiringSequence.EndAt);
            Assert.AreEqual(EarthFreight.ShotSeconds, FiringSequence.AgeOf(1), 1e-4f);
            Assert.AreEqual(FiringPhase.Idle, At(-1).Phase);
            Assert.AreEqual(FiringPhase.Idle, At(float.NaN).Phase);
            Assert.AreEqual(FiringPhase.Lock, At(0).Phase);
            Assert.AreEqual(FiringPhase.Charge, At(FiringSequence.LockSeconds).Phase);
            Assert.AreEqual(FiringPhase.Flight, At(FiringSequence.BlastAt).Phase);
            Assert.AreEqual(FiringPhase.Afterglow, At(FiringSequence.ArriveAt).Phase);
            Assert.AreEqual(FiringPhase.Idle, At(FiringSequence.EndAt).Phase);
            var previous = FiringPhase.Lock;
            for (float age = 0; age < FiringSequence.EndAt; age += Step)
            {
                var frame = At(age);
                Assert.GreaterOrEqual((int)frame.Phase, (int)previous, $"{age} s");
                Assert.AreEqual(age >= FiringSequence.BlastAt, frame.Fired, $"{age} s");
                previous = frame.Phase;
            }
            Assert.AreEqual(FiringPhase.Afterglow, previous);
        }

        [Test]
        public void EveryValueStaysInItsRangeAndMovesWithoutJumps()
        {
            var last = At(0);
            for (float age = Step; age < FiringSequence.EndAt; age += Step)
            {
                var frame = At(age);
                string when = $"{age} s";
                foreach (float value in new[] { frame.Charge, frame.Rumble, frame.Recoil, frame.Lever, frame.Heat, frame.Flash, frame.Steam, frame.Smoke })
                    Assert.That(value, Is.InRange(-1e-5f, 1 + 1e-5f), when);
                Assert.AreEqual(last.Recoil, frame.Recoil, .03f, when);
                Assert.AreEqual(last.Lever, frame.Lever, .03f, when);
                Assert.AreEqual(last.Steam, frame.Steam, .03f, when);
                Assert.AreEqual(last.Flash, frame.Flash, .03f, when);
                Assert.AreEqual(last.Charge, frame.Charge, .03f, when);
                // Trembling, glow and smoke jump with the shot, and only then.
                if (frame.Fired == last.Fired)
                {
                    Assert.AreEqual(last.Rumble, frame.Rumble, .03f, when);
                    Assert.AreEqual(last.Heat, frame.Heat, .03f, when);
                    Assert.AreEqual(last.Smoke, frame.Smoke, .03f, when);
                }
                last = frame;
            }
            Assert.AreEqual(0, last.Recoil, 1e-3f, "The barrel is back");
            Assert.AreEqual(0, last.Heat, 1e-3f, "and cold");
            Assert.AreEqual(0, last.Smoke, 1e-3f);
            Assert.AreEqual(0, last.Rumble, 1e-3f);
        }

        [Test]
        public void TheChargeClimbsTheBarrelSegmentBySegment([Values(4, 5, 8)] int segments)
        {
            Assert.AreEqual(0, FiringSequence.At(FiringSequence.LockSeconds - Step, segments).LitSegments, "Nothing glows while the breech locks");
            Assert.AreEqual(-1, FiringSequence.At(0, segments).Segment);
            int lit = 0;
            float charge = 0, rumble = 0;
            for (float age = FiringSequence.LockSeconds; age < FiringSequence.BlastAt; age += Step)
            {
                var frame = FiringSequence.At(age, segments);
                Assert.That(frame.LitSegments - lit, Is.InRange(0, 1), $"{age} s");
                Assert.GreaterOrEqual(frame.Charge, charge, $"{age} s");
                Assert.GreaterOrEqual(frame.Rumble, rumble, $"{age} s");
                lit = frame.LitSegments;
                charge = frame.Charge;
                rumble = frame.Rumble;
            }
            Assert.AreEqual(segments, lit, "The whole barrel glows before the shot");
            Assert.AreEqual(1, charge, .01f);
            Assert.AreEqual(0, FiringSequence.At(FiringSequence.BlastAt, segments).LitSegments, "The shot takes it along");
        }

        [Test]
        public void TheShotKicksFlashesAndClimbsOutOfSight()
        {
            Assert.AreEqual(1, At(FiringSequence.BlastAt).Rumble, 1e-4f);
            Assert.AreEqual(1, At(FiringSequence.BlastAt + FiringSequence.SlamSeconds).Recoil, .01f, "Full recoil");
            Assert.Greater(At(FiringSequence.BlastAt + 1).Recoil, .2f, "It takes its time to come back");
            Assert.AreEqual(0, At(FiringSequence.BlastAt + FiringSequence.SlamSeconds + FiringSequence.ReturnSeconds).Recoil, 1e-4f);
            Assert.AreEqual(1, At(FiringSequence.BlastAt + FiringSequence.FlashAttack).Flash, .01f);
            Assert.AreEqual(0, At(FiringSequence.BlastAt + FiringSequence.FlashSeconds).Flash, 1e-4f);
            Assert.AreEqual(0, At(FiringSequence.BlastAt - Step).Height);
            float height = 0;
            for (float age = FiringSequence.BlastAt + .1f; age < FiringSequence.ArriveAt; age += .1f)
            {
                Assert.Greater(At(age).Height, height, $"{age} s");
                height = At(age).Height;
            }
            Assert.Greater(height, 1500);
            Assert.AreEqual(At(FiringSequence.ArriveAt).Height, At(FiringSequence.EndAt - 1).Height, 1e-2f, "Arrived");
        }

        [Test]
        public void TheHostsClockFiresExactlyOnce([Values(1 / 144f, 1 / 60f, 1 / 20f, .3f)] float frame)
        {
            var clock = new FiringClock();
            int began = 0, fired = 0, arrived = 0;
            float progress = 0;
            for (float time = 0; time < 40; time += frame)
            {
                progress += frame / EarthFreight.ShotSeconds;
                bool shot = progress < 1;
                clock.Step(frame, shot, shot ? progress : 0, true);
                if (clock.Began) began++;
                if (clock.Fired) { fired++; Assert.AreEqual(FiringPhase.Flight, FiringSequence.PhaseAt(clock.Age)); }
                if (clock.Arrived) { arrived++; Assert.AreEqual(FiringPhase.Afterglow, FiringSequence.PhaseAt(clock.Age)); }
            }
            Assert.AreEqual((1, 1, 1), (began, fired, arrived));
            Assert.Less(clock.Age, 0, "Over");
        }

        [Test]
        public void AGuestsClockRunsSmoothlyBetweenTheHostsReports()
        {
            const float frame = 1 / 60f;
            var clock = new FiringClock();
            int began = 0, fired = 0, arrived = 0;
            float host = 0, heard = 0, nextReport = 0, last = 0;
            for (float time = 0; time < 40; time += frame)
            {
                host += frame;
                if (time >= nextReport)
                {
                    heard = host;
                    nextReport += .1f;
                }
                bool shot = heard < EarthFreight.ShotSeconds;
                clock.Step(frame, shot, shot ? heard / EarthFreight.ShotSeconds : 0, false);
                if (clock.Began) began++;
                if (clock.Fired) fired++;
                if (clock.Arrived) arrived++;
                if (clock.Age > 0 && last > 0 && !clock.Arrived)
                    Assert.That(clock.Age - last, Is.InRange(0, frame * 1.51f), $"{time} s");
                if (shot) Assert.AreEqual(host, clock.Age, .25f, $"{time} s");
                last = clock.Age;
            }
            Assert.AreEqual((1, 1, 1), (began, fired, arrived));
        }

        [Test]
        public void JoiningOrLoadingContinuesInThePhaseWithoutASecondShot()
        {
            var clock = new FiringClock();
            clock.Snap(true, 14 / EarthFreight.ShotSeconds);
            Assert.AreEqual(FiringPhase.Flight, FiringSequence.PhaseAt(clock.Age));
            clock.Step(.1f, true, 14.1f / EarthFreight.ShotSeconds, true);
            Assert.IsFalse(clock.Began);
            Assert.IsFalse(clock.Fired, "The shot is over, no second flash");
            Assert.AreEqual(14.1f, clock.Age, 1e-3f);

            // Joined while the cannon charges: the shot is still to come.
            clock.Snap(true, 5 / EarthFreight.ShotSeconds);
            int fired = 0;
            for (float age = 5; age < 12; age += .05f)
            {
                clock.Step(.05f, true, age / EarthFreight.ShotSeconds, true);
                Assert.IsFalse(clock.Began);
                if (clock.Fired) fired++;
            }
            Assert.AreEqual(1, fired);

            // Loaded a state without a shot: nothing goes on.
            clock.Snap(false, 0);
            Assert.AreEqual(FiringPhase.Idle, FiringSequence.PhaseAt(clock.Age));
            clock.Step(.1f, false, 0, true);
            Assert.IsFalse(clock.Arrived);
            Assert.Less(clock.Age, 0);
        }

        [Test]
        public void AShotTakenAwayInTheBarrelEndsWithoutABang()
        {
            var clock = new FiringClock();
            clock.Step(.1f, true, 0, true);
            Assert.IsTrue(clock.Began);
            clock.Step(3, true, 3 / EarthFreight.ShotSeconds, true);
            clock.Step(.1f, false, 0, true);
            Assert.IsFalse(clock.Fired);
            Assert.IsFalse(clock.Arrived);
            Assert.Less(clock.Age, 0);
        }

        [Test]
        public void ASavedShotContinuesWhereItWas()
        {
            var freight = new EarthFreight(TestFreight.Act1());
            var pack = new Mining.HarvestInventory(32 * Mining.HarvestInventory.CubicMetre);
            pack.TryAdd(Mining.MaterialId.Soil, 20 * Mining.HarvestInventory.CubicMetre);
            pack.TryAdd(Mining.MaterialId.Stone, 12 * Mining.HarvestInventory.CubicMetre);
            freight.Unload(pack);
            freight.Advance(2 * (EarthFreight.LiftSeconds + EarthFreight.ReturnSeconds));
            Assert.IsTrue(freight.Fire());
            freight.Advance(6);
            var copy = TestFreight.Reload(freight);
            Assert.IsTrue(copy.Igniting);
            var clock = new FiringClock();
            clock.Snap(copy.ShotFlying, copy.ShotProgress);
            Assert.AreEqual(6, clock.Age, 1e-3f);
            Assert.AreEqual(FiringPhase.Charge, FiringSequence.PhaseAt(clock.Age));
        }
    }
}
