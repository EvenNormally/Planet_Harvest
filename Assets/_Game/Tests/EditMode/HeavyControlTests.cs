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

        /// <summary>#551: the view of the leviathan's rider changes its place rarely and for a reason.</summary>
        [Test]
        public void TheSwimmersViewKeepsItsSide()
        {
            const float dt = 1 / 60f;
            float waited = 0;
            bool inRock = false;
            // A bite takes cells away over several frames: room at the camera's centre comes and goes every tenth of a second.
            int changes = 0;
            for (int i = 0; i < 600; i++)
            {
                bool before = inRock;
                inRock = HeavyControl.SwimSide(inRock, i / 6 % 2 == 0, dt, ref waited);
                if (inRock != before) changes++;
            }
            Assert.AreEqual(0, changes, "an answer that does not last does not move the view");
            Assert.IsFalse(HeavyControl.SwimSide(inRock, true, dt, ref waited), "not at once");
            for (float t = 0; t < HeavyControl.SwimViewSettle + dt; t += dt) inRock = HeavyControl.SwimSide(inRock, true, dt, ref waited);
            Assert.IsTrue(inRock, "it follows what lasts");
            for (int i = 0; i < 6; i++) inRock = HeavyControl.SwimSide(inRock, false, dt, ref waited);
            Assert.IsTrue(inRock, "a short gap");
            inRock = HeavyControl.SwimSide(inRock, true, dt, ref waited);
            for (float t = 0; t < HeavyControl.SwimViewSettle + dt; t += dt) inRock = HeavyControl.SwimSide(inRock, false, dt, ref waited);
            Assert.IsFalse(inRock, "and back when that lasts");

            // The eye at the end of the boom: hills over it do not take it into the rock and out again.
            Assert.IsFalse(HeavyControl.EyeInRock(false, 0), "in the open");
            Assert.IsFalse(HeavyControl.EyeInRock(false, HeavyControl.SwimEyeIn - 1), "under a hill it is lifted over the ground");
            Assert.IsTrue(HeavyControl.EyeInRock(false, HeavyControl.SwimEyeIn + 1), "deep down it stays in the rock");
            Assert.IsTrue(HeavyControl.EyeInRock(true, HeavyControl.SwimEyeIn - 1), "and does not come out for a hollow above it");
            Assert.IsFalse(HeavyControl.EyeInRock(true, HeavyControl.SwimEyeOut - 1), "only near the surface");

            // Its lift: up at once when the ground rises over it, down gently, never below what keeps it out of the ground.
            float speed = 0;
            float lift = HeavyControl.EyeLift(0, 6, 6 + HeavyControl.SwimEyeClear, dt, ref speed);
            Assert.GreaterOrEqual(lift, 6, "out of the ground in the same frame");
            Assert.Less(lift, 6 + HeavyControl.SwimEyeClear, "the rest of the way it glides");
            for (int i = 0; i < 240; i++) lift = HeavyControl.EyeLift(lift, 6, 6 + HeavyControl.SwimEyeClear, dt, ref speed);
            Assert.AreEqual(6 + HeavyControl.SwimEyeClear, lift, .05f);
            float high = lift;
            lift = HeavyControl.EyeLift(lift, 0, 0, dt, ref speed);
            Assert.Greater(lift, high - 1, "down gently");
            for (int i = 0; i < 240; i++) lift = HeavyControl.EyeLift(lift, 0, 0, dt, ref speed);
            Assert.AreEqual(0, lift, .05f);
            Assert.AreEqual(3, HeavyControl.EyeLift(3, 0, 0, 0, ref speed), "no time, no move");
        }

        /// <summary>One cut where the slew stands, as a job of the driver takes it.</summary>
        private static void Cut(BucketWheelSweep sweep) => sweep.NextCut(new Vector3(0, 100, 0), Vector3.forward, 100, 16, 5, 1);

        [Test]
        public void ManualSlewTurnsAllTheWayRoundAndThePendulumDoesNotMoveIt()
        {
            var sweep = new BucketWheelSweep();
            sweep.Configure(35, 14);
            sweep.Manual = true;
            Assert.AreEqual(20, sweep.Turn(20), 1e-5f);
            Assert.AreEqual(0, sweep.Centre, 1e-5f, "inside the pendulum arc the arc stays");
            Assert.AreEqual(30, sweep.Turn(30), 1e-5f, "no stop at the end of the arc");
            Assert.AreEqual(50, sweep.Angle, 1e-4f);
            Assert.AreEqual(15, sweep.Centre, 1e-4f, "the hand drags the arc along");
            sweep.Turn(140);
            Assert.AreEqual(-170, sweep.Angle, 1e-3f, "past straight behind the angle runs on in (-180, 180]");
            Cut(sweep);
            Assert.AreEqual(0, sweep.Swing(5), "the manual pattern does not swing on its own");
            Assert.AreEqual(-170, sweep.Angle, 1e-3f);
            sweep.Home(30);
            Assert.AreEqual(-140, sweep.Angle, 1e-3f, "drive mode swings it back to straight ahead, the shorter way round");
            sweep.Turn(-70);
            Assert.AreEqual(150, sweep.Angle, 1e-3f);
            sweep.Home(30);
            Assert.AreEqual(120, sweep.Angle, 1e-3f, "from the right half through the right");
            sweep.Home(1000);
            Assert.AreEqual(0, sweep.Angle, 1e-4f);
            Assert.AreEqual(0, sweep.Centre, 1e-4f, "and the pendulum arc lies straight ahead again");
            sweep.Manual = false;
            Cut(sweep);
            Assert.AreEqual(7, sweep.Swing(.5f), 1e-4f, "the pendulum swings again");
        }

        /// <summary>The rider may slew in the pendulum pattern too: the swing goes on from there, in the direction of the hand.</summary>
        [Test]
        public void TheHandTakesOverThePendulumAndItGoesOnFromThere()
        {
            var sweep = new BucketWheelSweep();
            sweep.Configure(35, 14);
            Assert.AreEqual(0, sweep.Swing(.5f), "nothing to connect to yet: the pendulum waits for the first cut");
            Cut(sweep);
            Assert.AreEqual(7, sweep.Swing(.5f), 1e-4f, "swings right on its own");
            Assert.AreEqual(-12, sweep.Turn(-12), 1e-5f, "the hand slews left");
            Assert.AreEqual(-5, sweep.Angle, 1e-5f);
            Assert.AreEqual(7, sweep.Swing(.5f), 1e-4f);
            Assert.AreEqual(-12, sweep.Angle, 1e-4f, "and goes on to the left");
            Assert.AreEqual(0, sweep.Centre, 1e-5f);
            // Past the end of the arc the hand takes the arc with it; the pendulum then swings about the new middle.
            sweep.Turn(-60);
            Assert.AreEqual(-72, sweep.Angle, 1e-4f);
            Assert.AreEqual(-37, sweep.Centre, 1e-4f);
            Cut(sweep);
            Assert.AreEqual(0, sweep.Swing(.1f), "it stands at the left end of the arc");
            Assert.IsTrue(sweep.AtEdge);
            Cut(sweep);
            Assert.AreEqual(1, sweep.Direction, "the cut took the end of the arc: back to the right");
            Assert.Greater(sweep.Swing(.1f), 0);
        }

        /// <summary>
        /// The pendulum moves every frame, not from job to job (it used to jump 7–9° twice a second): it runs up, keeps its
        /// rate, brakes before the turning point and waits there for the cut. Without cuts it stops a step ahead of the last.
        /// </summary>
        [Test]
        public void ThePendulumSwingsFrameByFrameAndWaitsForTheCut()
        {
            const float frame = 1f / 60;
            var sweep = new BucketWheelSweep();
            sweep.Configure(35, 14);
            Cut(sweep);
            float before = sweep.Angle, last = 0, largest = 0;
            for (int i = 0; i < 12; i++)
            {
                float step = sweep.Swing(frame);
                Assert.GreaterOrEqual(step, last - 1e-5f, $"frame {i}: it runs up");
                Assert.LessOrEqual(step, 14 * frame + 1e-5f, $"frame {i}: never faster than its rate");
                last = step;
            }
            Assert.Greater(sweep.Angle, before);
            // No cut for a long time (the job hangs): it waits one step ahead instead of leaving a gap.
            for (int i = 0; i < 600; i++) sweep.Swing(frame);
            Assert.AreEqual(BucketWheelSweep.MaxStepDegrees, sweep.Angle, 1e-3f);
            Assert.IsFalse(sweep.AtEdge);
            // Cuts twice a second: it reaches the end of the arc smoothly, stands, and turns once a cut took the end.
            float time = 0, nextCut = 0;
            int turns = 0, direction = sweep.Direction;
            float shown = sweep.Angle;
            for (int i = 0; i < 60 * 30; i++, time += frame)
            {
                if (time >= nextCut || sweep.AtEdge)
                {
                    if (sweep.AtEdge) Assert.AreEqual(35, Mathf.Abs(sweep.Angle), 1e-3f, "the end of the arc is cut exactly");
                    Cut(sweep);
                    nextCut = time + BucketWheelSweep.JobInterval;
                }
                sweep.Swing(frame);
                largest = Mathf.Max(largest, Mathf.Abs(sweep.Angle - shown));
                shown = sweep.Angle;
                if (sweep.Direction != direction) { turns++; direction = sweep.Direction; }
                Assert.LessOrEqual(Mathf.Abs(sweep.Angle), 35 + 1e-3f);
            }
            Assert.GreaterOrEqual(turns, 4, "it swings to and fro");
            Assert.LessOrEqual(largest, 14 * frame + 1e-4f, "no frame moves it further than its rate allows");
        }

        /// <summary>An arc that lies across straight behind: the pendulum swings through ±180° without a jump.</summary>
        [Test]
        public void ThePendulumSwingsAcrossStraightBehind()
        {
            const float frame = 1f / 30;
            var sweep = new BucketWheelSweep();
            sweep.Configure(50, 18);
            sweep.Turn(120);
            sweep.Turn(110);
            Assert.AreEqual(-130, sweep.Angle, 1e-3f);
            Assert.AreEqual(180, Mathf.Abs(sweep.Centre), 1e-3f);
            float time = 0, nextCut = 0, shown = sweep.Angle;
            bool right = false, left = false;
            for (int i = 0; i < 30 * 30; i++, time += frame)
            {
                if (time >= nextCut || sweep.AtEdge) { Cut(sweep); nextCut = time + BucketWheelSweep.JobInterval; }
                sweep.Swing(frame);
                Assert.LessOrEqual(Mathf.Abs(Mathf.DeltaAngle(shown, sweep.Angle)), 18 * frame + 1e-3f, $"frame {i}");
                Assert.GreaterOrEqual(Mathf.Abs(sweep.Angle), 130 - 1e-3f, "it stays inside its arc");
                shown = sweep.Angle;
                right |= sweep.Angle > 0;
                left |= sweep.Angle < 0;
            }
            Assert.IsTrue(right && left, "both sides of straight behind");
        }

        /// <summary>The shown slew follows the replicated one the shorter way round and takes a large jump at once.</summary>
        [Test]
        public void TheShownSlewFollowsTheShorterWayRound()
        {
            float speed = 0;
            float shown = BucketWheelRig.Ease(170, -170, ref speed, 1f / 60);
            float moved = Mathf.DeltaAngle(170, shown);
            Assert.Greater(moved, 0, "through straight behind, not back through the front");
            Assert.Less(moved, 20);
            for (int i = 0; i < 120; i++) shown = BucketWheelRig.Ease(shown, -170, ref speed, 1f / 60);
            Assert.AreEqual(0, Mathf.DeltaAngle(shown, -170), .05f, "it arrives");
            speed = 3;
            Assert.AreEqual(90, BucketWheelRig.Ease(0, 90, ref speed, 1f / 60), 1e-4f, "a jump (load, reset) is shown at once");
            Assert.AreEqual(0, speed);
            // Ten values a second, as a guest gets them: the shown angle never stands still and never jumps.
            float target = 0, last = 0;
            shown = 0;
            speed = 0;
            for (int i = 0; i < 240; i++)
            {
                if (i % 6 == 0) target += 1.8f;
                shown = BucketWheelRig.Ease(shown, target, ref speed, 1f / 60);
                if (i > 60)
                {
                    Assert.Greater(shown - last, .05f, $"frame {i}: keeps moving between two values");
                    Assert.Less(shown - last, .6f, $"frame {i}: no step");
                }
                last = shown;
            }
        }

        /// <summary>
        /// The ground under a heavy vehicle is measured to the face of the cell (#471): the distance changes by exactly as
        /// much as the origin moves. The voxel ray alone steps 0.2 m from its origin, so its hit jumped with the vehicle.
        /// </summary>
        [Test]
        public void TheGroundDistanceFollowsTheOriginWithoutSteps()
        {
            var cell = new Vector3Int(3, 10, -2);
            float last = HeavyControl.CellEntry(new Vector3(3.4f, 14, -1.5f), Vector3.down, cell, -1);
            Assert.AreEqual(3, last, 1e-5f, "down onto the top face at y 11");
            for (int i = 1; i <= 40; i++)
            {
                float distance = HeavyControl.CellEntry(new Vector3(3.4f, 14 - i * .013f, -1.5f), Vector3.down, cell, -1);
                Assert.AreEqual(last - .013f, distance, 1e-4f, $"step {i}");
                last = distance;
            }
            Assert.AreEqual(0, HeavyControl.CellEntry(new Vector3(3.5f, 10.5f, -1.5f), Vector3.down, cell, -1), "inside the cell");
            Assert.AreEqual(-1, HeavyControl.CellEntry(new Vector3(5.5f, 14, -1.5f), Vector3.down, cell, -1), "beside the cell: the caller's value");
            Vector3 slanted = new Vector3(1, -1, 0).normalized;
            Assert.AreEqual(Mathf.Sqrt(2), HeavyControl.CellEntry(new Vector3(2.5f, 12, -1.5f), slanted, cell, -1), 1e-4f, "a slanted ray enters through the top");
        }

        /// <summary>Heavy vehicles pull away and stop over a moment (#471), at any frame rate in the same time.</summary>
        [Test]
        public void HeavyVehiclesPullAwayAndStopOverAMoment()
        {
            foreach (float frame in new[] { 1f / 144, 1f / 60, 1f / 20 })
            {
                float speed = 0, time = 0;
                while (speed < 6 && time < 2) { speed = HeavyControl.Ramp(speed, 6, 6, HeavyControl.DriveRamp, frame); time += frame; }
                Assert.AreEqual(HeavyControl.DriveRamp, time, frame + 1e-4f, $"frame {frame}: full speed after the ramp");
                Assert.AreEqual(6, speed, 1e-5f, "never past the wanted speed");
                Assert.Less(HeavyControl.Ramp(6, 0, 6, HeavyControl.DriveRamp, frame), 6, "and it brakes the same way");
            }
            Assert.AreEqual(.5f, HeavyControl.Ramp(0, .5f, 6, HeavyControl.DriveRamp, 1f / 30), 1e-5f, "the creep in work mode is there at once");
            Assert.AreEqual(3, HeavyControl.Ramp(0, 3, 0, HeavyControl.DriveRamp, 1f / 30), "without a top speed there is no ramp");
        }

        /// <summary>
        /// The hover spring (#472) holds the clearance: too low it lifts, too high it lets the machine down no faster than
        /// its sink rate, at rest at the clearance it does nothing, and it settles without swinging.
        /// </summary>
        [Test]
        public void TheHoverSpringSettlesAtItsClearanceWithoutSwinging()
        {
            const float ride = VehicleBay.HoverClearance, gravity = 9.81f, tick = .02f;
            Assert.AreEqual(0, PlanetHarvest.Player.RadialPlayer.HoverPush(ride, ride, 0, gravity), 1e-5f);
            Assert.Greater(PlanetHarvest.Player.RadialPlayer.HoverPush(0, ride, 0, gravity), 0, "on the ground: up");
            Assert.Less(PlanetHarvest.Player.RadialPlayer.HoverPush(ride + .5f, ride, 0, gravity), 0, "too high: down");
            Assert.GreaterOrEqual(PlanetHarvest.Player.RadialPlayer.HoverPush(ride + 1, ride, -10, gravity), 0, "falling fast: it catches the machine");
            foreach (float start in new[] { 0f, ride + 1 })
            {
                float gap = start, rise = start > ride ? -6 : 0, turns = 0, lastSide = 0;
                for (int i = 0; i < 150; i++)
                {
                    rise += PlanetHarvest.Player.RadialPlayer.HoverPush(gap, ride, rise, gravity) * tick;
                    gap += rise * tick;
                    float side = Mathf.Abs(gap - ride) < .005f ? 0 : Mathf.Sign(gap - ride);
                    if (side != 0 && lastSide != 0 && side != lastSide) turns++;
                    if (side != 0) lastSide = side;
                    Assert.Greater(gap, -.6f, $"from {start}: it never goes far into the ground");
                }
                Assert.AreEqual(ride, gap, .01f, $"from {start}: settled after three seconds");
                Assert.LessOrEqual(turns, 1, $"from {start}: no swinging about the clearance");
            }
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

        /// <summary>#528: a machine that meets something in its way slows down in time, with the brake of its drive ramp.</summary>
        [Test]
        public void AnApproachSlowsDownInTimeAndArrives()
        {
            const float brake = 16, dt = 1 / 60f;
            Assert.AreEqual(HeavyControl.ApproachCreep, HeavyControl.Approach(0, brake), 1e-6f, "at the obstacle: a creep, it arrives");
            Assert.AreEqual(HeavyControl.ApproachCreep, HeavyControl.Approach(-1, brake), 1e-6f);
            // Driving at 5 m/s towards a wall 1.5 m ahead: the pace never changes by more than the brake allows.
            float pace = 5, wall = 1.5f, hardest = 0;
            for (int i = 0; i < 600 && wall > 1e-3f; i++)
            {
                float allowed = HeavyControl.Approach(wall - pace * dt, brake);
                float next = Mathf.Min(pace, allowed);
                hardest = Mathf.Max(hardest, (pace - next) / dt);
                pace = next;
                wall -= Mathf.Min(wall, pace * dt);
            }
            Assert.Less(wall, .01f, "it arrives");
            Assert.Less(pace, .5f, "slow at the end");
            Assert.Less(hardest, brake * 2.5f, "no stop in one frame (that would be 300 m/s²)");
        }
    }
}
