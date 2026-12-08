using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Machines;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Movement of the robot bodies without a scene: reach of legs and arms, hydraulics, gait, tracks, standing places and the
    /// whole body on a planet that is dug away under it. Joint positions are those of the models (Tools/Blender/roboter/manifest).
    /// </summary>
    public class RobotIkTests
    {
        private const float Close = .002f;

        // ------------------------------------------------------------------ models

        /// <summary>Hip, thigh, knee and ankle of a leg on the right side at the front; the others are mirrored.</summary>
        private static readonly Vector3[] PrecisionCorner = { new Vector3(.336f, .55f, .345f), new Vector3(.4187f, .55f, .4096f),
            new Vector3(.6853f, .6731f, .6179f), new Vector3(.7872f, .1129f, .6976f) };
        private static readonly Vector3[] PrecisionMiddle = { new Vector3(.28f, .55f, 0), new Vector3(.385f, .55f, 0),
            new Vector3(.7233f, .6731f, 0), new Vector3(.8526f, .1129f, 0) };
        private static readonly Vector3[] GiantCorner = { new Vector3(1.3f, 2.85f, 1.3f), new Vector3(1.7243f, 2.85f, 1.7243f),
            new Vector3(3.1255f, 3.1199f, 3.1255f), new Vector3(3.1385f, .62f, 3.1385f) };
        /// <summary>Ring, shoulder, elbow, wrist, tip.</summary>
        private static readonly Vector3[] PrecisionArm = { new Vector3(0, .9f, .29f), new Vector3(0, 1.08f, .33f),
            new Vector3(0, 1.3535f, -.3144f), new Vector3(0, 1.3765f, .3452f), new Vector3(0, 1.3765f, .8112f) };
        private static readonly Vector3[] GiantArm = { new Vector3(0, 3.86f, 0), new Vector3(0, 5.1f, .85f),
            new Vector3(0, 7.9284f, -1.9784f), new Vector3(0, 8.0907f, 1.1173f), new Vector3(0, 5.5687f, 3.1562f) };

        /// <summary>Pivots of leg i in the order of the model: front left, front right, (middle,) rear left, rear right.</summary>
        private static Vector3[] LegPivots(bool giant, int i)
        {
            int row = i / 2, last = giant ? 1 : 2;
            var source = giant ? GiantCorner : row == 1 ? PrecisionMiddle : PrecisionCorner;
            return Array.ConvertAll(source, p => new Vector3((i & 1) == 0 ? -p.x : p.x, p.y, row == last ? -p.z : p.z));
        }

        private static LegBones Bones(Vector3[] p) => new LegBones(p[0], p[1], p[2], p[3]);

        private static ArmBones ArmOf(bool giant)
        {
            var p = giant ? GiantArm : PrecisionArm;
            var style = giant ? RobotStyle.Giant : RobotStyle.Precision;
            return new ArmBones(p[0], p[1], p[2], p[3], p[4], style.HeadLow, style.HeadHigh, style.MaxSlew);
        }

        private static RobotMeasure Measure(RobotClass type)
        {
            var measure = new RobotMeasure();
            if (type == RobotClass.Sweeper) return measure;
            bool giant = type == RobotClass.Giant;
            measure.Legs = new LegBones[giant ? 4 : 6];
            for (int i = 0; i < measure.Legs.Length; i++) measure.Legs[i] = Bones(LegPivots(giant, i));
            measure.HasArm = true;
            measure.Arm = ArmOf(giant);
            return measure;
        }

        private static bool Finite(float f) => !float.IsNaN(f) && !float.IsInfinity(f);
        private static bool Finite(Vector3 v) => Finite(v.x) && Finite(v.y) && Finite(v.z);
        private static bool Finite(Quaternion q) => Finite(q.x) && Finite(q.y) && Finite(q.z) && Finite(q.w);

        // ------------------------------------------------------------------ reach

        /// <summary>Ankle of the nested model parts: every joint turns about its axis in the rest pose's directions.</summary>
        private static Vector3 Chain(Vector3[] p, in LegBones bones, in LegPose pose) => p[0] + RobotIk.Turn(pose.Swing, Vector3.up) *
            (p[1] - p[0] + RobotIk.Turn(pose.Thigh, bones.Pitch) * (p[2] - p[1] + RobotIk.Turn(pose.Shin, bones.Pitch) * (p[3] - p[2])));

        [TestCase(false)]
        [TestCase(true)]
        public void LegsStandOnEveryPointInReach(bool giant)
        {
            var random = new System.Random(3);
            float size = giant ? 4 : 1;
            for (int i = 0; i < (giant ? 4 : 6); i++)
            {
                var pivots = LegPivots(giant, i);
                var bones = Bones(pivots);
                var rest = bones.Solve(pivots[3], 45);
                Assert.IsTrue(rest.Reached);
                Assert.Less(Mathf.Abs(rest.Swing) + Mathf.Abs(rest.Thigh) + Mathf.Abs(rest.Shin), .1f, "the rest pose needs no turn");
                for (int n = 0; n < 200; n++)
                {
                    var offset = new Vector3((float)random.NextDouble() - .5f, (float)random.NextDouble() - .5f, (float)random.NextDouble() - .5f);
                    Vector3 target = pivots[3] + offset * (.34f * size);
                    var pose = bones.Solve(target, 60);
                    Assert.IsTrue(pose.Reached, $"leg {i} reaches {offset}");
                    Assert.Less(Vector3.Distance(bones.AnkleOf(in pose), target), Close * size);
                    Assert.Less(Vector3.Distance(Chain(pivots, in bones, in pose), target), Close * size, "the nested parts end at the same point");
                }
            }
        }

        [Test]
        public void LegsOutOfReachOnlyPointTowardsTheTarget()
        {
            var pivots = LegPivots(false, 1);
            var bones = Bones(pivots);
            foreach (var target in new[] { pivots[3] + Vector3.down * 50, pivots[3] + new Vector3(30, 4, 20), pivots[0], pivots[1], Vector3.zero,
                new Vector3(-40, 0, -40), pivots[3] + Vector3.up * 1e6f })
            {
                var pose = bones.Solve(target, 45);
                Assert.IsTrue(Finite(pose.Swing) && Finite(pose.Thigh) && Finite(pose.Shin), target.ToString());
                Assert.IsTrue(Finite(bones.AnkleOf(in pose)), target.ToString());
                Assert.IsFalse(pose.Reached, target.ToString());
                Assert.LessOrEqual(Mathf.Abs(pose.Swing), 45.001f);
            }
            var down = bones.Solve(pivots[1] + Vector3.down * 5 + (pivots[1] - pivots[0]) * .001f, 45);
            Assert.Less(bones.AnkleOf(in down).y, pivots[1].y - .9f * (bones.Thigh + bones.Shin), "stretched towards the ground below");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ArmsPutTheToolOnTheGroundInFrontOfTheRobot(bool giant)
        {
            var style = giant ? RobotStyle.Giant : RobotStyle.Precision;
            var arm = ArmOf(giant);
            var p = giant ? GiantArm : PrecisionArm;
            var rest = arm.Rest;
            Assert.Less(Vector3.Distance(arm.Tip(in rest), p[4]), Close * 4);
            arm.Turns(in rest, out float a, out float b, out float c);
            Assert.Less(Mathf.Abs(a) + Mathf.Abs(b) + Mathf.Abs(c), .01f, "the rest pose needs no turn");
            for (float z = style.Near; z <= style.Reach; z += (style.Reach - style.Near) / 6)
            for (float x = -style.Side; x <= style.Side; x += style.Side / 3)
            {
                var target = new Vector3(x * .8f, 0, z);
                float least = float.MaxValue;
                for (int i = 0; i < 3 && least > style.Tolerance; i++)
                {
                    float off = arm.Solve(target, style.Head + i * 12, out var pose);
                    if (off >= least) continue;
                    least = off;
                    Assert.AreEqual(off, Vector3.Distance(arm.Tip(in pose), target), Close, "tells how far the tip is away");
                    arm.Turns(in pose, out float upper, out float fore, out float head);
                    Vector3 X = Vector3.right, tip = p[0] + RobotIk.Turn(pose.Slew, Vector3.up) * (p[1] - p[0] + RobotIk.Turn(upper, X) *
                        (p[2] - p[1] + RobotIk.Turn(fore, X) * (p[3] - p[2] + RobotIk.Turn(head, X) * (p[4] - p[3]))));
                    Assert.Less(Vector3.Distance(tip, arm.Tip(in pose)), Close * 5, "the nested parts end at the same point");
                }
                Assert.Less(least, style.Tolerance, $"{target} is in reach");
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ArmsOutOfReachStayWithinTheirJoints(bool giant)
        {
            var arm = ArmOf(giant);
            foreach (var target in new[] { new Vector3(0, 0, 500), new Vector3(90, -80, 3), new Vector3(0, 900, 0), new Vector3(0, 0, -60),
                arm.Ring, arm.Shoulder, Vector3.zero })
                foreach (float lean in new[] { -90f, -40f, 0f, 70f })
                {
                    float off = arm.Solve(target, lean, out var pose);
                    Assert.IsTrue(Finite(off) && Finite(pose.Slew) && Finite(pose.Upper) && Finite(pose.Fore) && Finite(pose.Head), $"{target} {lean}");
                    Assert.LessOrEqual(Mathf.Abs(pose.Slew), arm.MaxSlew + .001f);
                    Assert.That(pose.Head - pose.Fore, Is.InRange(arm.HeadLow - .01f, arm.HeadHigh + .01f));
                    Assert.Less(Vector3.Distance(arm.Tip(in pose), arm.Shoulder), arm.Upper + arm.Fore + arm.Head + .01f);
                }
        }

        [Test]
        public void TwoBonesHoldTheirLengthsAndKeepTheJointOnTop()
        {
            for (float x = -1.8f; x <= 1.8f; x += .3f)
            for (float y = -1.8f; y <= 1.8f; y += .3f)
            {
                bool reached = RobotIk.TwoBone(x, y, 1, .7f, out float first, out float second);
                Assert.IsTrue(Finite(first) && Finite(second));
                float a = first * Mathf.Deg2Rad, b = second * Mathf.Deg2Rad;
                var end = new Vector2(Mathf.Cos(a) + .7f * Mathf.Cos(b), Mathf.Sin(a) + .7f * Mathf.Sin(b));
                if (reached) Assert.Less((end - new Vector2(x, y)).magnitude, Close, $"{x}/{y}");
                // The bend always goes to the same side of the line to the target.
                Assert.GreaterOrEqual(end.x * Mathf.Sin(a) - end.y * Mathf.Cos(a), -Close);
            }
        }

        [Test]
        public void CylinderAndRodAlwaysPointAtEachOther()
        {
            // Lifting ram of the precision robot (slewing ring and upper arm) and a knee ram of the giant (thigh and shin).
            Vector3 shoulder = PrecisionArm[1], cylinder = new Vector3(0, .97f, .33f), rod = new Vector3(0, 1.152f, .0835f);
            for (float turn = -40; turn <= 130; turn += 10)
                Check(Quaternion.identity, cylinder, RobotIk.Turn(turn, Vector3.right), shoulder + RobotIk.Turn(turn, Vector3.right) * (rod - shoulder),
                    cylinder, rod, Vector3.right);
            var leg = LegPivots(true, 1);
            var bones = Bones(leg);
            cylinder = new Vector3(2.1634f, 2.8841f, 2.1634f);
            rod = new Vector3(3.0944f, 2.2996f, 3.0944f);
            for (float thigh = -30; thigh <= 30; thigh += 10)
            for (float shin = -30; shin <= 30; shin += 10)
            {
                Quaternion first = RobotIk.Turn(thigh, bones.Pitch), both = RobotIk.Turn(thigh + shin, bones.Pitch);
                Vector3 knee = leg[1] + first * (leg[2] - leg[1]);
                Check(first, leg[1] + first * (cylinder - leg[1]), both, knee + both * (rod - leg[2]), cylinder, rod, bones.Pitch);
            }

            void Check(Quaternion cylinderParent, Vector3 cylinderNow, Quaternion rodParent, Vector3 rodNow, Vector3 cylinderRest, Vector3 rodRest, Vector3 axis)
            {
                Vector3 line = rodNow - cylinderNow, rest = rodRest - cylinderRest;
                foreach (var parent in new[] { cylinderParent, rodParent })
                {
                    Quaternion part = parent * RobotIk.Turn(RobotIk.Aim(rest, RobotIk.Back(parent) * line, axis), axis);
                    Assert.Less(Vector3.Distance((part * rest).normalized, line.normalized), .001f, "the part lies on the line between the bolts");
                }
            }
        }

        // ------------------------------------------------------------------ time, tracks

        [Test]
        public void SpringsDoNotDependOnTheFrameRate()
        {
            float one = 0, many = 0, oneSpeed = 2, manySpeed = 2, swing = 0, swings = 0, swingSpeed = 2, swingsSpeed = 2;
            one = RobotIk.Spring(one, 1, ref oneSpeed, 7, .4f);
            swing = RobotIk.Swing(swing, 1, ref swingSpeed, 9, .2f, .4f);
            for (int i = 0; i < 40; i++)
            {
                many = RobotIk.Spring(many, 1, ref manySpeed, 7, .01f);
                swings = RobotIk.Swing(swings, 1, ref swingsSpeed, 9, .2f, .01f);
            }
            Assert.AreEqual(one, many, 1e-3f);
            Assert.AreEqual(oneSpeed, manySpeed, 1e-2f);
            Assert.AreEqual(swing, swings, 1e-3f);
            Assert.AreEqual(swingSpeed, swingsSpeed, 1e-2f);
            float speed = 3;
            Assert.AreEqual(.5f, RobotIk.Spring(.5f, 2, ref speed, 7, 0), 1e-6f, "a paused game holds everything");
            Assert.AreEqual(.5f, RobotIk.Swing(.5f, 2, ref speed, 7, .3f, 0), 1e-6f);
            Assert.AreEqual(3, speed, 1e-4f);
        }

        [Test]
        public void TrackLinksWrapAtOneLinkInBothDirections()
        {
            foreach (float step in new[] { .013f, -.013f, .161f, -.47f, 3.2f, -3.2f, 0f })
            {
                float shift = 0;
                double way = 0;
                for (int i = 0; i < 300; i++)
                {
                    shift = RobotIk.TrackShift(shift, step);
                    way += step;
                    Assert.That(shift, Is.GreaterThanOrEqualTo(0).And.LessThan(RobotIk.TrackPitch));
                }
                double links = (way - shift) / RobotIk.TrackPitch;
                Assert.AreEqual(Math.Round(links), links, .02, $"step {step}: only whole links are left out");
            }
            Assert.AreEqual(14 * RobotIk.TrackPitch, 2 * Mathf.PI * RobotIk.TrackRadius, 1e-4f, "whole links on the wheel");
        }

        [Test]
        public void TracksRunAgainstEachOtherOnTheSpot()
        {
            RobotIk.TrackTravel(2, 0, 1, out float left, out float right);
            Assert.AreEqual(2, left, 1e-5f);
            Assert.AreEqual(2, right, 1e-5f);
            // A turn to the right: the left track runs forwards.
            RobotIk.TrackTravel(0, 90, 1, out left, out right);
            Assert.AreEqual(Mathf.PI * .5f, left, 1e-4f);
            Assert.AreEqual(-left, right, 1e-5f);
        }

        // ------------------------------------------------------------------ gait

        /// <summary>Sphere with steps, like ground that was dug shell by shell.</summary>
        private sealed class Steps : IRobotGround
        {
            public float Radius = 100, Height, Length = 2;
            public bool Ready => true;

            public bool Find(Vector3 local, float above, float below, out Vector3 point, out Vector3 normal)
            {
                normal = local.normalized;
                point = normal * (Radius + (Mathf.Repeat(local.x / Length, 2) < 1 ? 0 : Height));
                return true;
            }
        }

        [Test]
        public void NeighbouringLegsBelongToDifferentGroups()
        {
            foreach (int legs in new[] { 4, 6 })
                for (int i = 0; i < legs; i++)
                {
                    Assert.AreNotEqual(RobotGait.Group(i), RobotGait.Group(i ^ 1), "left and right");
                    if (i + 2 < legs) Assert.AreNotEqual(RobotGait.Group(i), RobotGait.Group(i + 2), "front and rear");
                }
        }

        [TestCase(false, 1.6f, 0f, 0f)]
        [TestCase(false, .4f, 60f, .5f)]
        [TestCase(false, 2f, -90f, .8f)]
        [TestCase(true, 3f, 0f, 0f)]
        [TestCase(true, .5f, 25f, 1.5f)]
        [TestCase(true, 4.8f, -20f, 3f)]
        public void WalkingNeverLiftsNeighboursAndNeverDragsAFoot(bool giant, float speed, float turn, float step)
        {
            var style = giant ? RobotStyle.Giant : RobotStyle.Precision;
            var homes = Array.ConvertAll(Measure(giant ? RobotClass.Giant : RobotClass.Precision).Legs, l => new Vector3(l.Ankle.x, 0, l.Ankle.z));
            var ground = new Steps { Height = step, Length = giant ? 9 : 3 };
            var gait = new RobotGait(homes, in style.Gait);
            Vector3 position = new Vector3(0, 100, 0), ahead = Vector3.forward;
            gait.Plant(position, RobotIk.Frame(ahead, position), ground);
            var last = new Vector3[homes.Length];
            var stood = new bool[homes.Length];
            var landings = new int[homes.Length];
            const float dt = 1 / 60f;
            for (int t = 0; t < 1200; t++)
            {
                Vector3 up = position.normalized;
                ahead = RobotIk.Level(RobotIk.Turn(turn * dt, up) * ahead, up);
                Vector3 velocity = ahead * speed;
                position = (position + velocity * dt).normalized * 100;
                Quaternion heading = RobotIk.Frame(ahead, position);
                gait.Tick(position, heading, velocity, turn, ground, dt);
                for (int i = 0; i < homes.Length; i++)
                {
                    bool stands = !gait.Swinging(i);
                    Assert.IsTrue(Finite(gait.Sole(i)) && Finite(gait.Normal(i)) && Finite(gait.Ahead(i)));
                    if (!stands)
                        for (int other = 0; other < homes.Length; other++)
                            if (RobotGait.Group(other) != RobotGait.Group(i)) Assert.IsFalse(gait.Swinging(other), $"legs {i} and {other} are both in the air");
                    if (stands && stood[i])
                    {
                        Assert.Less(Vector3.Distance(gait.Sole(i), last[i]), 1e-3f, "a standing foot keeps its place");
                        ground.Find(gait.Sole(i), 0, 0, out Vector3 point, out _);
                        Assert.Less(Vector3.Distance(point, gait.Sole(i)), .02f, "and stands on the ground");
                    }
                    if (stands && !stood[i]) landings[i]++;
                    stood[i] = stands;
                    last[i] = gait.Sole(i);
                }
                Assert.Less(gait.Farthest(position, heading), 4.5f + step / style.Gait.Stride, "no foot stays behind");
            }
            foreach (int count in landings) Assert.Greater(count, 3, "every leg walks");
        }

        [Test]
        public void AStandingRobotPutsItsFeetDownAndLeavesThemThere()
        {
            var style = RobotStyle.Precision;
            var homes = Array.ConvertAll(Measure(RobotClass.Precision).Legs, l => new Vector3(l.Ankle.x, 0, l.Ankle.z));
            var gait = new RobotGait(homes, in style.Gait);
            var ground = new Steps();
            var position = new Vector3(0, 100, 0);
            gait.Plant(position, RobotIk.Frame(Vector3.forward, position), ground);
            Vector3 moved = position + new Vector3(.3f, 0, .1f);
            Quaternion heading = RobotIk.Frame(Vector3.forward, moved);
            int swings = 0;
            for (int t = 0; t < 600; t++)
            {
                gait.Tick(moved, heading, Vector3.zero, 0, ground, 1 / 60f);
                if (t < 420) continue;
                for (int i = 0; i < gait.Count; i++) if (gait.Swinging(i)) swings++;
            }
            Assert.AreEqual(0, swings, "it has found its stand");
            for (int i = 0; i < gait.Count; i++)
                Assert.Less(Vector3.Distance(gait.Sole(i), moved + heading * homes[i]), style.Gait.Stride * .6f);
        }

        // ------------------------------------------------------------------ places and the whole body

        private static RobotStyle StyleOf(RobotClass type) => RobotStyle.Of(type);

        [TestCase(RobotClass.Precision)]
        [TestCase(RobotClass.Sweeper)]
        [TestCase(RobotClass.Giant)]
        public void EveryStandingPlaceKeepsTheBodyInsideTheZoneAndOffThePiece(RobotClass type)
        {
            var spec = RobotCatalog.Spec(type);
            var style = StyleOf(type);
            var grid = RobotRun.Grid();
            foreach (int side in spec.Sides)
            {
                Vector3 direction = new Vector3(.2f, 1, .1f).normalized;
                var zone = grid.ZoneAt(direction * 190, side);
                RobotStands.Widths(grid, in zone, 190, out float widthU, out float widthV);
                var plan = spec.Plan;
                for (int piece = 0; piece < plan.Pieces(in zone); piece++)
                {
                    var place = RobotStands.Find(in plan, in zone, piece, widthU, widthV, style);
                    float marginU = Mathf.Min(.5f, style.Margin / widthU), marginV = Mathf.Min(.5f, style.Margin / widthV);
                    Assert.That(place.U, Is.InRange(marginU - 1e-4f, 1 - marginU + 1e-4f), $"{side} piece {piece}");
                    Assert.That(place.V, Is.InRange(marginV - 1e-4f, 1 - marginV + 1e-4f), $"{side} piece {piece}");
                    Assert.IsFalse(place.U > place.LowU && place.U < place.HighU && place.V > place.LowV && place.V < place.HighV,
                        $"{side} piece {piece}: the robot does not stand on what it cuts");
                    Vector3 facing = RobotStands.Facing(grid, in zone, place.U, place.V, place.FaceU, place.FaceV);
                    Assert.AreEqual(1, facing.magnitude, 1e-3f);
                    RobotStands.Share(grid, in zone, grid.Direction(in zone, place.U, place.V) * 190, out float u, out float v);
                    Assert.AreEqual(place.U, u, 1e-3f);
                    Assert.AreEqual(place.V, v, 1e-3f);
                }
            }
        }

        private static MiningRobot Placed(RobotClass type, VoxelData terrain, ZoneGrid grid)
        {
            var spec = RobotCatalog.Spec(type);
            var robot = new MiningRobot(spec, grid, terrain);
            var zone = grid.ZoneAt(new Vector3(.2f, 1, .1f).normalized * 199, spec.DefaultSide);
            robot.Place(in zone, spec.DefaultDepth, grid.Direction(in zone, .55f, .6f) * 200, Vector3.right);
            return robot;
        }

        private static void AssertSound(RobotMotion motion)
        {
            Assert.IsTrue(Finite(motion.Position) && Finite(motion.Heading) && Finite(motion.BodyOffset) && Finite(motion.BodyTurn), "body");
            var arm = motion.Arm;
            Assert.IsTrue(Finite(arm.Slew) && Finite(arm.Upper) && Finite(arm.Fore) && Finite(arm.Head) && Finite(motion.Drum) && Finite(motion.Blade), "tool");
            Assert.IsTrue(Finite(motion.ToolTurn) && Finite(motion.FanTurn) && Finite(motion.Hatch) && Finite(motion.LookYaw) && Finite(motion.LookPitch) &&
                Finite(motion.AntennaX) && Finite(motion.AntennaZ) && Finite(motion.ShiftLeft) && Finite(motion.ShiftRight), "small parts");
            foreach (var leg in motion.Legs) Assert.IsTrue(Finite(leg.Swing) && Finite(leg.Thigh) && Finite(leg.Shin), "legs");
            foreach (var foot in motion.Feet) Assert.IsTrue(Finite(foot), "feet");
        }

        [TestCase(RobotClass.Precision)]
        [TestCase(RobotClass.Sweeper)]
        [TestCase(RobotClass.Giant)]
        public void TheBodyFollowsItsWorkInsideTheZoneOnTheGround(RobotClass type)
        {
            var terrain = new VoxelData(200);
            var grid = RobotRun.Grid();
            var host = Placed(type, terrain, grid);
            // The guest only knows the replicated state.
            var guest = new MiningRobot(host.Spec, grid, terrain);
            guest.Restore(host.Capture());
            Assert.IsNull(guest.Job);
            var style = StyleOf(type);
            var ground = new RobotGround(terrain, 1, style.Headroom);
            RobotGround.Refill();
            var motion = new RobotMotion(guest, style, Measure(type), ground, 5);
            motion.Deploy();
            Assert.Less(Vector3.Distance(motion.Position, host.Stand), 1.5f, "it sets itself up where it was placed");
            Assert.IsTrue(motion.SettingUp);
            Assert.AreEqual(0, motion.Lamp);
            var sink = RobotRun.Sink();
            var mined = new List<Vector3Int>();
            int frames = 0, works = 0, apart = 0;
            float strayed = 0;
            for (float t = 0; t < 60; t += RobotRun.Tick)
            {
                RobotRun.Step(host, terrain, mined);
                RobotRun.Drain(host.Hopper, sink);
                mined.Clear();
                if (frames % 5 == 0) guest.Restore(host.Capture());
                RobotGround.Refill();
                motion.Drive(RobotRun.Tick, true);
                motion.Pose(RobotRun.Tick, true);
                AssertSound(motion);
                frames++;
                var zone = guest.Zone;
                RobotStands.Widths(grid, in zone, motion.Position.magnitude, out float widthU, out float widthV);
                RobotStands.Share(grid, in zone, motion.Position, out float u, out float v);
                float border = Mathf.Max(Mathf.Max(-u, u - 1) * widthU, Mathf.Max(-v, v - 1) * widthV);
                strayed = Mathf.Max(strayed, border + style.Margin);
                if (motion.Contact > .5f) works++;
                if (ground.Find(motion.Position, 6, 30, out Vector3 point, out _) &&
                    Mathf.Abs(point.magnitude - motion.Position.magnitude) > style.Climb * .6f) apart++;
            }
            Assert.IsFalse(motion.SettingUp);
            Assert.AreEqual(1, motion.Lamp);
            Assert.Less(strayed, .4f, "the body stays inside the zone");
            Assert.Less(apart, frames / 6, "in the air or in the rock only for moments, when the ground disappears");
            Assert.Greater(works, frames / 4, "the tool is in the rock for a good part of the time");
            Assert.Greater(motion.Pieces, 2, "finished pieces are counted without the job");
        }

        [Test]
        public void PausedHastyAndFarRobotsStaySound()
        {
            foreach (RobotClass type in new[] { RobotClass.Precision, RobotClass.Sweeper, RobotClass.Giant })
            {
                var terrain = new VoxelData(200);
                var grid = RobotRun.Grid();
                var robot = Placed(type, terrain, grid);
                var motion = new RobotMotion(robot, StyleOf(type), Measure(type), new RobotGround(terrain, 1, StyleOf(type).Headroom), 9);
                RobotGround.Refill();
                motion.Settle();
                AssertSound(motion);
                Assert.IsFalse(motion.SettingUp, "a loaded robot stands at once");
                Vector3 place = motion.Position;
                Quaternion turn = motion.BodyTurn;
                for (int i = 0; i < 20; i++)
                {
                    RobotGround.Refill();
                    motion.Drive(0, true);
                    motion.Pose(0, true);
                }
                AssertSound(motion);
                Assert.Less(Vector3.Distance(place, motion.Position), 1e-3f, "nothing moves while the game is paused");
                Assert.Greater(Mathf.Abs(Quaternion.Dot(turn, motion.BodyTurn)), .9999f);
                var mined = new List<Vector3Int>();
                foreach (float dt in new[] { .25f, 1f, 3f, .004f, 20f })
                    for (int i = 0; i < 12; i++)
                    {
                        RobotRun.Step(robot, terrain, mined, Mathf.Min(dt, .5f));
                        RobotRun.Drain(robot.Hopper, RobotRun.Sink());
                        RobotGround.Refill();
                        motion.Drive(dt, i % 3 == 0);
                        if (i % 2 == 0) motion.Pose(dt, i % 3 == 0);
                        AssertSound(motion);
                    }
            }
        }

        [Test]
        public void ARobotKeepsItsLastPlaceWhenEverythingElseIsTaken()
        {
            var terrain = new VoxelData(200);
            var grid = RobotRun.Grid();
            var robot = Placed(RobotClass.Precision, terrain, grid);
            var motion = new RobotMotion(robot, RobotStyle.Precision, Measure(RobotClass.Precision), new RobotGround(terrain, 1, 1.8f), 2);
            RobotGround.Refill();
            motion.Deploy();
            Vector3 stand = motion.Position;
            motion.Blocked = point => Vector3.Distance(point, stand) > .6f;
            var mined = new List<Vector3Int>();
            for (float t = 0; t < 14; t += RobotRun.Tick)
            {
                RobotRun.Step(robot, terrain, mined);
                RobotGround.Refill();
                motion.Drive(RobotRun.Tick, true);
                motion.Pose(RobotRun.Tick, true);
                Vector3 way = motion.Position - stand;
                way -= stand.normalized * Vector3.Dot(way, stand.normalized);
                Assert.Less(way.magnitude, .65f);
                Assert.IsFalse(motion.Blocked(motion.Goal.normalized * stand.magnitude), "it does not even want to go there");
            }
        }

        [Test]
        public void WaitingRobotsOpenTheirHatchAndWorkingOnesSpinTheirTool()
        {
            var terrain = new VoxelData(200);
            var grid = RobotRun.Grid();
            var robot = Placed(RobotClass.Precision, terrain, grid);
            var motion = new RobotMotion(robot, RobotStyle.Precision, Measure(RobotClass.Precision), new RobotGround(terrain, 1, 1.8f), 2);
            RobotGround.Refill();
            motion.Settle();
            var mined = new List<Vector3Int>();
            void Run(float seconds)
            {
                for (float t = 0; t < seconds; t += RobotRun.Tick)
                {
                    RobotRun.Step(robot, terrain, mined);
                    RobotGround.Refill();
                    motion.Drive(RobotRun.Tick, true);
                    motion.Pose(RobotRun.Tick, true);
                }
            }
            Run(4);
            Assert.AreEqual(RobotStatus.Working, robot.Status);
            float before = motion.ToolTurn;
            Run(RobotRun.Tick);
            Assert.AreNotEqual(before, motion.ToolTurn, "the drill turns");
            // Nobody empties the hopper: it fills up.
            Run(60);
            Assert.AreEqual(RobotStatus.Backlog, robot.Status);
            Assert.Less(motion.Hatch, RobotStyle.Precision.Hatch * .8f, "hatch open");
            Assert.AreEqual(0, motion.Contact);
            before = motion.ToolTurn;
            Run(RobotRun.Tick);
            Assert.AreEqual(before, motion.ToolTurn, .5f, "the drill stands still");
            robot.Toggle();
            robot.Toggle();
            Assert.IsTrue(robot.Recall());
            Run(4);
            Assert.Greater(motion.Hatch, RobotStyle.Precision.Hatch * .1f, "hatch closed");
            var arm = motion.Arm;
            Assert.Less(Vector3.Distance(motion.Measure.Arm.Tip(in arm), PrecisionArm[4]), .25f, "the arm is folded");
        }
    }
}
