using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Vehicles;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Steering and dig patterns of the heavy vehicles (#254): every mining vehicle has its own steering and its own
    /// patterns, only the bucket wheel switches between drive and work mode with a change-over (the drill bores at any
    /// time, #464), patterns and modes survive a save as valid values, the bucket wheel slews by hand in both patterns
    /// and by itself in one (#466), the crawler's pulse grows with its charge and the leviathan keeps momentum.
    /// </summary>
    public class HeavyControlTests
    {
        private static readonly VehicleKind[] Mining =
            { VehicleKind.GiantDrill, VehicleKind.BucketWheel, VehicleKind.CrystalCrawler, VehicleKind.Leviathan };

        [Test]
        public void EveryMiningVehicleHasItsOwnPatternsAndSteering()
        {
            var seen = new HashSet<DigPattern>();
            var steering = new HashSet<(Steering, bool)>();
            foreach (var kind in Mining)
            {
                var profile = HeavyControl.Profile(kind);
                Assert.GreaterOrEqual(profile.PatternCount, 2, $"{kind}: at least two dig patterns");
                for (int i = 0; i < profile.PatternCount; i++)
                    Assert.IsTrue(seen.Add(profile.Pattern(i)), $"{kind}: pattern {profile.Pattern(i)} belongs to one vehicle only");
                steering.Add((profile.Steering, profile.Modes));
            }
            Assert.AreEqual(Steering.Tracks, HeavyControl.Profile(VehicleKind.GiantDrill).Steering);
            Assert.AreEqual(Steering.Walker, HeavyControl.Profile(VehicleKind.CrystalCrawler).Steering);
            Assert.AreEqual(Steering.Swimmer, HeavyControl.Profile(VehicleKind.Leviathan).Steering);
            Assert.IsTrue(HeavyControl.Profile(VehicleKind.BucketWheel).Modes, "the bucket wheel either drives or works");
            Assert.IsFalse(HeavyControl.Profile(VehicleKind.GiantDrill).Modes, "the drill has no bore mode: its head runs at any time");
            Assert.AreEqual(0, HeavyControl.Profile(VehicleKind.GiantDrill).ArmSeconds);
            Assert.IsTrue(HeavyControl.MayDig(VehicleKind.GiantDrill, HeavyMode.Drive));
            Assert.AreEqual(4, steering.Count, "tracks with and without modes, walker and swimmer");
            Assert.AreEqual(DigPattern.Manual, HeavyControl.Default(VehicleKind.BucketWheel), "a new bucket wheel is slewed by hand");
        }

        [Test]
        public void ModeChangeOverTakesItsTimeAndCanTurnBack()
        {
            float left = 0;
            var mode = HeavyControl.Toggle(HeavyMode.Drive, 3, ref left);
            Assert.AreEqual(HeavyMode.Arming, mode);
            Assert.AreEqual(3, left, 1e-5f);
            Assert.IsFalse(HeavyControl.MayMove(mode), "no driving during the change-over");
            Assert.IsFalse(HeavyControl.MayDig(VehicleKind.BucketWheel, mode), "no digging during the change-over");
            mode = HeavyControl.Tick(mode, 2, ref left);
            Assert.AreEqual(HeavyMode.Arming, mode);
            Assert.AreEqual(2f / 3, HeavyControl.WorkShare(mode, left, 3), 1e-4f);
            // Turning back after 2 s needs those 2 s again.
            mode = HeavyControl.Toggle(mode, 3, ref left);
            Assert.AreEqual(HeavyMode.Stowing, mode);
            Assert.AreEqual(2, left, 1e-5f);
            mode = HeavyControl.Tick(mode, 2.1f, ref left);
            Assert.AreEqual(HeavyMode.Drive, mode);
            Assert.AreEqual(0, left);

            mode = HeavyControl.Toggle(HeavyMode.Drive, 3, ref left);
            mode = HeavyControl.Tick(mode, 3, ref left);
            Assert.AreEqual(HeavyMode.Work, mode);
            Assert.IsTrue(HeavyControl.MayDig(VehicleKind.BucketWheel, mode));
            Assert.IsTrue(HeavyControl.MayMove(mode));
            Assert.IsFalse(HeavyControl.MayDig(VehicleKind.BucketWheel, HeavyMode.Drive), "the bucket wheel never digs while driving");
            Assert.IsTrue(HeavyControl.MayDig(VehicleKind.CrystalCrawler, HeavyMode.Drive), "the crawler digs while it walks");
        }

        [Test]
        public void SavedModesAndPatternsLoadAsValidValues()
        {
            Assert.AreEqual(HeavyMode.Work, HeavyControl.Settled(HeavyMode.Arming));
            Assert.AreEqual(HeavyMode.Drive, HeavyControl.Settled(HeavyMode.Stowing));
            // A bucket wheel saved while setting up has not confirmed its level yet: it loads in drive mode.
            Assert.AreEqual(HeavyMode.Drive, HeavyControl.Settled(VehicleKind.BucketWheel, HeavyMode.Arming));
            Assert.AreEqual(HeavyMode.Work, HeavyControl.Settled(VehicleKind.GiantDrill, HeavyMode.Arming));
            Assert.AreEqual(HeavyMode.Drive, HeavyControl.Settled(VehicleKind.BucketWheel, HeavyMode.Stowing));
            Assert.AreEqual(HeavyMode.Drive, HeavyControl.Sanitize(VehicleKind.CrystalCrawler, (int)HeavyMode.Work), "no modes: always drive");
            Assert.AreEqual(HeavyMode.Drive, HeavyControl.Sanitize(VehicleKind.BucketWheel, 99));
            Assert.AreEqual(HeavyMode.Work, HeavyControl.Sanitize(VehicleKind.BucketWheel, 1));
            Assert.AreEqual(HeavyMode.Drive, HeavyControl.Sanitize(VehicleKind.GiantDrill, (int)HeavyMode.Work), "a drill saved in its old bore mode just drives");

            var drill0 = VehicleUpgrades.Stage(VehicleKind.GiantDrill, 0);
            var drill1 = VehicleUpgrades.Stage(VehicleKind.GiantDrill, 1);
            Assert.AreEqual(DigPattern.Tube, HeavyControl.Sanitize(VehicleKind.GiantDrill, (int)DigPattern.Ramp, drill0), "ramp locked at stage 0");
            Assert.AreEqual(DigPattern.Ramp, HeavyControl.Sanitize(VehicleKind.GiantDrill, (int)DigPattern.Ramp, drill1));
            var wheel = VehicleUpgrades.Stage(VehicleKind.BucketWheel, 0);
            Assert.AreEqual(DigPattern.Manual, HeavyControl.Sanitize(VehicleKind.BucketWheel, 0, wheel), "0 (old saves) = the type's first pattern");
            Assert.AreEqual(DigPattern.Manual, HeavyControl.Sanitize(VehicleKind.BucketWheel, (int)DigPattern.Maw, wheel), "a foreign pattern");
            Assert.AreEqual(DigPattern.Pendulum, HeavyControl.Sanitize(VehicleKind.BucketWheel, (int)DigPattern.Pendulum, wheel), "a saved pendulum stays");
            Assert.AreEqual(DigPattern.Manual, HeavyControl.Sanitize(VehicleKind.BucketWheel, -3, wheel));
        }

        [Test]
        public void PatternsCycleThroughWhatTheStageAllows()
        {
            var drill0 = VehicleUpgrades.Stage(VehicleKind.GiantDrill, 0);
            var drill1 = VehicleUpgrades.Stage(VehicleKind.GiantDrill, 1);
            Assert.AreEqual(DigPattern.Tube, HeavyControl.Next(VehicleKind.GiantDrill, DigPattern.Tube, drill0), "only the tube at stage 0");
            Assert.AreEqual(DigPattern.Ramp, HeavyControl.Next(VehicleKind.GiantDrill, DigPattern.Tube, drill1));
            Assert.AreEqual(DigPattern.Tube, HeavyControl.Next(VehicleKind.GiantDrill, DigPattern.Ramp, drill1));
            var crawler = VehicleUpgrades.Stage(VehicleKind.CrystalCrawler, 0);
            Assert.AreEqual(DigPattern.Pulse, HeavyControl.Next(VehicleKind.CrystalCrawler, DigPattern.Swath, crawler));
            var leviathan = VehicleUpgrades.Stage(VehicleKind.Leviathan, 0);
            Assert.AreEqual(DigPattern.Layer, HeavyControl.Next(VehicleKind.Leviathan, DigPattern.Maw, leviathan));
            Assert.AreEqual(DigPattern.Maw, HeavyControl.Next(VehicleKind.Leviathan, DigPattern.Layer, leviathan));
        }

        [Test]
        public void SteeringFollowsTheCameraWithADeadZone()
        {
            Assert.AreEqual(0, HeavyControl.SteerTowards(1));
            Assert.AreEqual(0, HeavyControl.SteerTowards(-2.5f));
            Assert.AreEqual(1, HeavyControl.SteerTowards(40), 1e-5f);
            Assert.AreEqual(-1, HeavyControl.SteerTowards(-90), 1e-5f);
            Assert.AreEqual(-1, HeavyControl.SteerTowards(300), 1e-5f, "300° right is 60° left");
            float half = HeavyControl.SteerTowards((HeavyControl.SteerDeadZone + HeavyControl.SteerFull) * .5f);
            Assert.AreEqual(.5f, half, 1e-4f);
        }

        [Test]
        public void DriveFlagsCarryDigAndStrafe()
        {
            Assert.AreEqual(1, HeavyControl.Flags(true, 0), "dig alone stays 1 as before");
            int flags = HeavyControl.Flags(false, -1);
            Assert.AreEqual(-1, HeavyControl.StrafeOf(flags));
            Assert.AreEqual(0, flags & HeavyControl.DigFlag);
            Assert.AreEqual(1, HeavyControl.StrafeOf(HeavyControl.Flags(true, 1)));
            Assert.AreEqual(0, HeavyControl.StrafeOf(HeavyControl.Flags(true, .2f)));
        }

        [Test]
        public void PulseGrowsWithItsChargeUpToTheStageRadius()
        {
            var stage0 = VehicleUpgrades.Stage(VehicleKind.CrystalCrawler, 0);
            var stage3 = VehicleUpgrades.Stage(VehicleKind.CrystalCrawler, 3);
            Assert.AreEqual(HeavyControl.PulseMinRadius, HeavyControl.PulseRadius(0, stage0), 1e-5f);
            float full0 = HeavyControl.PulseRadius(HeavyControl.PulseChargeSeconds, stage0);
            Assert.AreEqual(stage0.CutRadius * HeavyControl.PulseRadiusFactor, full0, 1e-4f);
            Assert.AreEqual(full0, HeavyControl.PulseRadius(99, stage0), 1e-5f, "the charge stops at full");
            Assert.Greater(HeavyControl.PulseRadius(1, stage0), HeavyControl.PulseRadius(.5f, stage0));
            Assert.Greater(HeavyControl.PulseRadius(HeavyControl.PulseChargeSeconds, stage3), full0, "a higher stage makes a larger crater");
        }

        [Test]
        public void CutHeightStaysBetweenTheLevelAndItsLimit()
        {
            Assert.AreEqual(1.5f, HeavyControl.CutHeight(0, 1, 1), 1e-5f);
            Assert.AreEqual(HeavyControl.MaxCutHeight, HeavyControl.CutHeight(5, 1, 10), 1e-5f);
            Assert.AreEqual(0, HeavyControl.CutHeight(1, -1, 10), 1e-5f, "never below the working level");
            Assert.AreEqual(0, HeavyControl.CutHeight(float.NaN, 0, 1));
        }

        [Test]
        public void LeviathanKeepsMomentum()
        {
            float speed = 0;
            speed = HeavyControl.Swim(speed, 1, 12, 1);
            Assert.AreEqual(HeavyControl.SwimAcceleration, speed, 1e-4f, "it accelerates, no jump to full speed");
            for (int i = 0; i < 10; i++) speed = HeavyControl.Swim(speed, 1, 12, 1);
            Assert.AreEqual(12, speed, 1e-4f);
            speed = HeavyControl.Swim(speed, 0, 12, .5f);
            Assert.AreEqual(12 - HeavyControl.SwimBraking * .5f, speed, 1e-4f, "released, it glides and brakes");
            speed = HeavyControl.Swim(speed, 1, 8, 1);
            Assert.AreEqual(8, speed, 1e-4f, "opening the maw slows it to the dig speed");
        }

        [Test]
        public void ManualSlewStaysInsideTheLimitAndThePendulumDoesNotMoveIt()
        {
            var sweep = new BucketWheelSweep();
            sweep.Configure(35, 14);
            sweep.Manual = true;
            Assert.AreEqual(20, sweep.Turn(20), 1e-5f);
            Assert.AreEqual(15, sweep.Turn(30), 1e-5f, "stops at the limit");
            Assert.AreEqual(35, sweep.Angle, 1e-5f);
            sweep.Accumulate(5);
            Assert.AreEqual(0, sweep.Step(), "the manual pattern does not swing on its own");
            Assert.AreEqual(35, sweep.Angle, 1e-5f);
            sweep.Turn(-80);
            Assert.AreEqual(-35, sweep.Angle, 1e-5f);
            sweep.Home(10);
            Assert.AreEqual(-25, sweep.Angle, 1e-5f, "drive mode swings it back to the middle");
            sweep.Home(100);
            Assert.AreEqual(0, sweep.Angle, 1e-5f);
            sweep.Manual = false;
            sweep.Accumulate(.5f);
            Assert.AreEqual(7, sweep.Step(), 1e-4f, "the pendulum swings again");
        }

        /// <summary>The rider may slew in the pendulum pattern too: the swing goes on from there, in the direction of the hand.</summary>
        [Test]
        public void TheHandTakesOverThePendulumAndItGoesOnFromThere()
        {
            var sweep = new BucketWheelSweep();
            sweep.Configure(35, 14);
            sweep.Accumulate(.5f);
            Assert.AreEqual(7, sweep.Step(), 1e-4f, "swings right on its own");
            sweep.Accumulate(.4f);
            Assert.AreEqual(-12, sweep.Turn(-12), 1e-5f, "the hand slews left");
            Assert.AreEqual(-5, sweep.Angle, 1e-5f);
            Assert.AreEqual(0, sweep.Step(), "the time gathered before the hand came is dropped: no jump when it lets go");
            sweep.Accumulate(.5f);
            Assert.AreEqual(7, sweep.Step(), 1e-4f);
            Assert.AreEqual(-12, sweep.Angle, 1e-4f, "and goes on to the left");
        }

        [Test]
        public void HoverVehiclesHandleDifferently()
        {
            float bike = VehicleBay.Handling(VehicleKind.HoverBike);
            float collector = VehicleBay.Handling(VehicleKind.DriftCollector);
            float hauler = VehicleBay.Handling(VehicleKind.HoverHauler);
            Assert.AreEqual(Player.RadialPlayer.WalkAcceleration, bike, "the bike reacts like a rider on foot");
            Assert.Less(collector, bike, "the collector glides");
            Assert.Less(hauler, collector, "the hauler pushes on longest");
            Assert.Greater(hauler, 0);
        }

        [Test]
        public void VehicleStateCarriesModePatternAndAimThroughASave()
        {
            var json = JsonUtility.ToJson(new VehicleSnapshot { owned = true, mode = 1, pattern = (int)DigPattern.Manual, aim = 2.5f });
            var back = JsonUtility.FromJson<VehicleSnapshot>(json);
            Assert.AreEqual(1, back.mode);
            Assert.AreEqual((int)DigPattern.Manual, back.pattern);
            Assert.AreEqual(2.5f, back.aim, 1e-5f);
            var old = JsonUtility.FromJson<VehicleSnapshot>("{\"owned\":true,\"level\":1}");
            Assert.AreEqual(0, old.mode, "older saves: drive mode");
            Assert.AreEqual(0, old.aim);
        }

        [Test]
        public void TheDrillNeverStandsInFrontOfItsOwnTube()
        {
            // Review of #464: with the wide tube of stages 3 and 4 the round face ended so far behind the bow that the
            // cells the driver asks to be free kept their centres outside it. A cell is cut when its centre is inside,
            // and the centre of the cell round a point is up to half a diagonal away.
            const VehicleKind kind = VehicleKind.GiantDrill;
            var spec = VehicleBay.Spec(kind);
            float halfCell = Mathf.Sqrt(3) * .5f, climb = spec.Climb > 0 ? spec.Climb : 1.6f, step = .1f;
            for (int level = 0; level <= VehicleUpgrades.MaxLevel(kind); level++)
            {
                var stage = VehicleUpgrades.Stage(kind, level);
                float radius = stage.CutRadius > 0 ? stage.CutRadius : spec.CutRadius;
                float face = HeavyControl.BoreFace(spec.Size.z * .5f, radius);
                float ahead = spec.Footprint.y * .5f + HeavyControl.BlockAhead + step - face, side = spec.Footprint.x * HeavyControl.BlockSide;
                foreach (float height in new[] { HeavyControl.BlockLow, HeavyControl.BlockHigh })
                {
                    // The axis lies one radius above the tracks, the asked point above the climb.
                    float up = radius - (climb + height);
                    float reach = Mathf.Sqrt(ahead * ahead + up * up + side * side);
                    Assert.Less(reach + halfCell, radius, $"stage {level}: the cell at {height} m is cut by the face");
                }
                Assert.GreaterOrEqual(face, spec.Size.z * .5f - HeavyControl.BoreFaceBack - 1e-4f, $"stage {level}");
            }
        }
    }
}
