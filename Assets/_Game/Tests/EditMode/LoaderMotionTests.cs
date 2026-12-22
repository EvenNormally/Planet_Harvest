using NUnit.Framework;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>Timetable of the cannon's loader arm: order of the stages, carriage, claw, falling container, continuity.</summary>
    public class LoaderMotionTests
    {
        private const int Steps = 4000;
        /// <summary>Float noise of the eased values.</summary>
        private const float Rounding = 1e-5f;

        private static LoaderStep Up(float progress) => LoaderMotion.At(true, false, progress);
        private static LoaderStep Back(float progress) => LoaderMotion.At(true, true, progress);

        [Test]
        public void RestsWithoutWork()
        {
            foreach (float progress in new[] { 0f, .5f, 1f })
            foreach (bool returning in new[] { false, true })
            {
                var step = LoaderMotion.At(false, returning, progress);
                Assert.AreEqual(LoaderStage.Rest, step.Stage);
                Assert.AreEqual(0f, step.Ride);
                Assert.IsFalse(step.Holding);
                Assert.Less(step.Falling, 0, "nothing falls");
            }
            Assert.AreEqual(LoaderStage.Rest, LoaderMotion.At(new EarthFreight(TestFreight.Act1())).Stage);
            var none = LoaderMotion.At(null);
            Assert.AreEqual(LoaderStage.Rest, none.Stage);
            Assert.IsFalse(none.Holding);
        }

        [Test]
        public void TheStagesFollowEachOtherInOrder()
        {
            var last = LoaderStage.Reach;
            Assert.AreEqual(LoaderStage.Reach, Up(0).Stage);
            for (int i = 0; i <= 2 * Steps; i++)
            {
                var step = i <= Steps ? Up(i / (float)Steps) : Back((i - Steps) / (float)Steps);
                Assert.That((int)step.Stage - (int)last, Is.InRange(0, 1), $"{last} → {step.Stage}");
                Assert.That(step.Blend, Is.InRange(-Rounding, 1 + Rounding));
                last = step.Stage;
            }
            Assert.AreEqual(LoaderStage.Park, last);
            Assert.AreEqual(LoaderStage.Release, Up(1).Stage);
            Assert.AreEqual(LoaderStage.Withdraw, Back(0).Stage);
        }

        [Test]
        public void TheCarriageMovesOnlyInRideAndDescend()
        {
            float before = 0;
            for (int i = 0; i <= Steps; i++)
            {
                var step = Up(i / (float)Steps);
                if (step.Stage < LoaderStage.Ride) Assert.AreEqual(0f, step.Ride, step.Stage.ToString());
                else if (step.Stage > LoaderStage.Ride) Assert.AreEqual(1f, step.Ride, step.Stage.ToString());
                Assert.GreaterOrEqual(step.Ride, before - Rounding, "up only");
                before = step.Ride;
            }
            Assert.AreEqual(1f, before);
            for (int i = 0; i <= Steps; i++)
            {
                var step = Back(i / (float)Steps);
                if (step.Stage == LoaderStage.Withdraw) Assert.AreEqual(1f, step.Ride);
                else if (step.Stage == LoaderStage.Park) Assert.AreEqual(0f, step.Ride);
                else Assert.AreEqual(LoaderStage.Descend, step.Stage);
                Assert.LessOrEqual(step.Ride, before + Rounding, "down only");
                before = step.Ride;
            }
            Assert.AreEqual(0f, before);
            Assert.That(Up((LoaderMotion.RaiseEnd + LoaderMotion.RideEnd) / 2).Ride, Is.EqualTo(.5f).Within(1e-3f));
            Assert.That(Back((LoaderMotion.WithdrawEnd + LoaderMotion.DescendEnd) / 2).Ride, Is.EqualTo(.5f).Within(1e-3f));
        }

        [Test]
        public void TheClawHoldsTheContainerExactlyFromRaiseToSwing()
        {
            for (int i = 0; i <= Steps; i++)
            {
                var up = Up(i / (float)Steps);
                Assert.AreEqual(up.Stage >= LoaderStage.Raise && up.Stage <= LoaderStage.Swing, up.Holding, up.Stage.ToString());
                Assert.IsFalse(up.Holding && up.Falling >= 0, "held or falling, never both");
                Assert.IsFalse(Back(i / (float)Steps).Holding, "empty on the way back");
            }
        }

        [Test]
        public void TheArmIsOffTheMuzzleWhenTheCannonMayFire()
        {
            Assert.AreEqual(LoaderStage.Withdraw, Back(EarthFreight.MuzzleClear - .001f).Stage);
            for (int i = 0; i <= Steps; i++)
            {
                float progress = Mathf.Lerp(EarthFreight.MuzzleClear, 1, i / (float)Steps);
                Assert.AreNotEqual(LoaderStage.Withdraw, Back(progress).Stage, $"progress {progress}");
            }
            // The same moment in the rules: not ready before, ready from there on.
            var freight = new EarthFreight(TestFreight.Act1());
            var pack = new HarvestInventory(32 * HarvestInventory.CubicMetre);
            pack.TryAdd(MaterialId.Soil, 20 * HarvestInventory.CubicMetre);
            pack.TryAdd(MaterialId.Stone, 12 * HarvestInventory.CubicMetre);
            freight.Unload(pack);
            freight.Advance(2 * EarthFreight.LiftSeconds + EarthFreight.ReturnSeconds);
            for (int i = 0; i < 100; i++)
            {
                if (freight.CheckFire() == FireCheck.Ready)
                    Assert.AreNotEqual(LoaderStage.Withdraw, LoaderMotion.At(freight).Stage);
                else
                    Assert.AreEqual(LoaderStage.Withdraw, LoaderMotion.At(freight).Stage, "the arm is what the cannon waits for");
                freight.Advance(EarthFreight.ReturnSeconds / 100);
            }
            Assert.AreEqual(FireCheck.Ready, freight.CheckFire());
        }

        [Test]
        public void TheContainerFallsFromTheReleaseForItsFallTime()
        {
            // Seconds since the release over both ways: continuous, starts at 0 and ends after FallSeconds.
            float release = LoaderMotion.SwingEnd * EarthFreight.LiftSeconds;
            const float dt = .01f;
            bool fell = false;
            for (float time = 0; time < EarthFreight.LiftSeconds + EarthFreight.ReturnSeconds; time += dt)
            {
                bool back = time >= EarthFreight.LiftSeconds;
                var step = back ? Back((time - EarthFreight.LiftSeconds) / EarthFreight.ReturnSeconds) : Up(time / EarthFreight.LiftSeconds);
                float since = time - release;
                if (since > 1e-3f && since < LoaderMotion.FallSeconds - 1e-3f)
                {
                    Assert.AreEqual(since, step.Falling, 1e-3f, $"{time:F2} s");
                    fell = true;
                }
                else if (since < -1e-3f || since > LoaderMotion.FallSeconds + 1e-3f)
                    Assert.Less(step.Falling, 0, $"{time:F2} s: nothing falls");
            }
            Assert.IsTrue(fell);
        }

        [Test]
        public void TheCarriageNeverJumps()
        {
            const float dt = .005f;
            const float trip = EarthFreight.LiftSeconds + EarthFreight.ReturnSeconds;
            float before = 0;
            for (int i = 0; i * dt <= trip; i++)
            {
                float time = i * dt;
                float ride = (time < EarthFreight.LiftSeconds
                    ? Up(time / EarthFreight.LiftSeconds)
                    : Back((time - EarthFreight.LiftSeconds) / EarthFreight.ReturnSeconds)).Ride;
                Assert.Less(Mathf.Abs(ride - before), .005f, $"{time:F3} s");
                before = ride;
            }
            // From the end of the way back to rest and into the next way up.
            Assert.AreEqual(0f, Back(1).Ride);
            Assert.AreEqual(0f, LoaderMotion.At(false, false, 0).Ride);
            Assert.AreEqual(0f, Up(0).Ride);
        }
    }
}
