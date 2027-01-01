using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetHarvest.Station;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// The arms of the upgrade room (#499): joint turns, ways and hull, measured on the contract of the model
    /// (Tools/Blender/station/st_contract.json), so a changed model is seen here before it is imported.
    /// </summary>
    public class StationArmIkTests
    {
        private static string contract;

        private static Vector3 Read(string name, string field)
        {
            contract ??= File.ReadAllText("Tools/Blender/station/st_contract.json");
            var match = Regex.Match(contract, "\"" + name + "\": \\{[^}]*?\"" + field + "\": \\[\\s*([-0-9.eE]+),\\s*([-0-9.eE]+),\\s*([-0-9.eE]+)");
            Assert.IsTrue(match.Success, $"{name}.{field} is part of the contract");
            float Number(int i) => float.Parse(match.Groups[i].Value, CultureInfo.InvariantCulture);
            return new Vector3(Number(1), Number(2), Number(3));
        }

        private static Vector3 Table => Read("ST_Turntable", "point");

        private static StationArmIk Arm(string arm)
        {
            Vector3 Joint(string name) => Read("ST_Arm" + arm + "_" + name, "pivot");
            var names = arm == "A" ? new[] { "ST_ArmA_Tip_1", "ST_ArmA_Tip_2", "ST_ArmA_Tip_3" } : new[] { "ST_ArmB_Tip" };
            var tips = new Vector3[names.Length];
            var points = new Vector3[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                tips[i] = Read(names[i], "point");
                // The tool points along -y of its anchor, and leans the way the anchor's +z leans up.
                Vector3 forward = Read(names[i], "forward"), flat = new Vector3(forward.x, 0, forward.z).normalized;
                points[i] = flat * forward.y - Vector3.up * new Vector2(forward.x, forward.z).magnitude;
            }
            return new StationArmIk(Table, Joint("Base"), Joint("Shoulder"), Joint("Elbow"), Joint("Wrist"), Joint("Head"), tips, points);
        }

        private static void InRange(in StationArmPose pose, int side, string what)
        {
            const float slack = .01f;
            Assert.That(pose.Base, Is.InRange(-StationArmIk.BaseMost, StationArmIk.BaseMost), what + " base");
            Assert.That(pose.Shoulder * side, Is.InRange(-slack, StationArmIk.ShoulderMost + slack), what + " shoulder");
            Assert.That(pose.Elbow * side, Is.InRange(-StationArmIk.ElbowMost - slack, slack), what + " elbow");
            Assert.That(pose.Wrist * side, Is.InRange(StationArmIk.WristLeast - slack, StationArmIk.WristMost + slack), what + " wrist");
            Assert.That(pose.Head, Is.InRange(-180.01f, 180.01f), what + " head");
        }

        private static StationHull Box(float x, float z, float height, float foot = 0)
        {
            var hull = new StationHull();
            hull.Clear(foot, foot + height);
            hull.Add(new Vector3(-x, foot, -z), new Vector3(x, foot + height, z));
            return hull;
        }

        [Test]
        public void ReachablePlacesAreHitWithinACentimetreOnTheSideOfTheArm()
        {
            foreach (string name in new[] { "A", "B" })
            {
                var arm = Arm(name);
                int side = name == "A" ? 1 : -1, reached = 0;
                Assert.AreEqual(35.94f, arm.Toward, .05f, "the base turns towards the table, not away from it");
                for (int tool = 0; tool < arm.Tools; tool++)
                    for (float distance = .2f; distance < 1.16f; distance += .05f)
                        for (float height = .5f; height < 2; height += .05f)
                            foreach (float pitch in new[] { 40f, 50f, 60f })
                            {
                                var pose = arm.Solve(new StationArmPlace(distance, height, pitch), tool);
                                InRange(pose, side, $"{name} {distance} {height}");
                                if (!pose.Reached) continue;
                                reached++;
                                Vector3 tip = arm.Tip(pose, tool), away = tip - Table;
                                Assert.AreEqual(height, tip.y, .01f);
                                Assert.AreEqual(distance, arm.FromAxis(tip), .01f);
                                Assert.Less(Mathf.Abs(Mathf.DeltaAngle(Mathf.Atan2(away.x, away.z) * Mathf.Rad2Deg, arm.Bearing)), 2f, "on the side the arm hangs on");
                            }
                Assert.Greater(reached, 500, name);
            }
        }

        [Test]
        public void TheReadyPlaceIsReachedByEveryToolAndNearTheTable()
        {
            var a = Arm("A");
            var b = Arm("B");
            var plan = new UpgradeBayPlan(a, b, Table.y);
            for (int tool = 0; tool < 3; tool++) Assert.IsTrue(a.Solve(plan.Ready, tool).Reached, "tool " + tool);
            Assert.IsTrue(b.Solve(plan.Ready, 0).Reached);
            Assert.Less(UpgradeBayPlan.ReadyDistance, 1.2f);
        }

        [Test]
        public void AnArmWithoutTipsStillGoesToTheTable()
        {
            var arm = new StationArmIk(Table, Read("ST_ArmA_Base", "pivot"), Read("ST_ArmA_Shoulder", "pivot"), Read("ST_ArmA_Elbow", "pivot"),
                Read("ST_ArmA_Wrist", "pivot"), Read("ST_ArmA_Head", "pivot"));
            Assert.AreEqual(1, arm.Tools);
            var pose = arm.Solve(new StationArmPlace(1, 1.2f, 20), (int)StationTool.Scanner);
            Assert.AreEqual(1, arm.FromAxis(arm.Tip(pose, 2)), .01f, "an unknown tool falls back to the only point");
        }

        [Test]
        public void EveryFittingMovesWithoutAJumpStaysInRangeAndOutsideThePiece()
        {
            var a = Arm("A");
            var b = Arm("B");
            var plan = new UpgradeBayPlan(a, b, Table.y);
            var pieces = new[]
            {
                ("vehicle", Box(.55f, .83f, .75f)), ("building", Box(.6f, .6f, 1.6f)), ("mast", Box(.16f, .16f, 1.6f)), ("hand tool", Box(.09f, .55f, .3f, .7f)),
                ("backpack", Box(.45f, .25f, 1.0f, .35f)), ("flat", Box(.7f, .7f, .25f))
            };
            foreach (var (name, hull) in pieces)
                foreach (StationTool tool in System.Enum.GetValues(typeof(StationTool)))
                    for (int level = 1; level <= UpgradeBayRules.HighestLevel; level++)
                    {
                        string what = $"{name}, {tool}, {level}";
                        plan.Prepare(hull, tool, level);
                        float seconds = UpgradeBayRules.Duration(StationDesk.Vehicles, level);
                        int frames = Mathf.CeilToInt(seconds * 240);
                        StationArmPose lastA = default, lastB = default;
                        for (int frame = 0; frame <= frames; frame++)
                        {
                            float t = (float)frame / frames, turned = UpgradeBayRules.Table(t, level);
                            var poseA = plan.PoseA(t, seconds);
                            var poseB = plan.PoseB(t, seconds);
                            InRange(poseA, 1, $"{what}: A at {t:F3}");
                            InRange(poseB, -1, $"{what}: B at {t:F3}");
                            Steady(lastA, poseA, $"{what}: A at {t:F3}");
                            Steady(lastB, poseB, $"{what}: B at {t:F3}");
                            lastA = poseA;
                            lastB = poseB;
                            Clear(a, poseA, (int)plan.ToolAt(t), hull, turned, $"{what}: A at {t:F3}");
                            Clear(b, poseB, 0, hull, turned, $"{what}: B at {t:F3}");
                        }
                        foreach (float share in new[] { .20f, .40f, .66f })
                        {
                            Assert.Less(a.FromAxis(a.Tip(plan.PoseA(share, seconds), (int)plan.ToolAt(share))), 1.2f, $"{what}: A over the table at {share}");
                            Assert.Less(b.FromAxis(b.Tip(plan.PoseB(share, seconds), 0)), 1.2f, $"{what}: B over the table at {share}");
                        }
                        foreach (float end in new[] { 0f, 1f })
                        {
                            Assert.AreEqual(default(StationArmPose), plan.PoseA(end, seconds), what);
                            Assert.AreEqual(default(StationArmPose), plan.PoseB(end, seconds), what);
                        }
                    }
        }

        /// <summary>No joint moves faster than 700° a second; the head may spin its revolver.</summary>
        private static void Steady(in StationArmPose before, in StationArmPose now, string what)
        {
            const float most = 700f / 240;
            Assert.Less(Mathf.Abs(now.Base - before.Base), most, what + " base");
            Assert.Less(Mathf.Abs(now.Shoulder - before.Shoulder), most, what + " shoulder");
            Assert.Less(Mathf.Abs(now.Elbow - before.Elbow), most, what + " elbow");
            Assert.Less(Mathf.Abs(now.Wrist - before.Wrist), most, what + " wrist");
            Assert.Less(Mathf.Abs(Mathf.DeltaAngle(now.Head, before.Head)), most * 3, what + " head");
        }

        private static void Clear(StationArmIk arm, in StationArmPose pose, int tool, StationHull hull, float turned, string what)
        {
            Vector3 tip = arm.Tip(pose, tool), away = tip - Table;
            float inside = hull.Radius(Mathf.Atan2(away.x, away.z) * Mathf.Rad2Deg - turned, away.y) - arm.FromAxis(tip);
            Assert.Less(inside, .005f, what + ": the tip is in the piece");
        }

        [Test]
        public void TheNozzleStandsAtTheSeamWhileTheTableTurnsUnderIt()
        {
            var b = Arm("B");
            var plan = new UpgradeBayPlan(Arm("A"), b, Table.y);
            var hull = Box(.5f, .75f, 1.2f);
            plan.Prepare(hull, StationTool.Gripper, 4);
            float seconds = UpgradeBayRules.Duration(StationDesk.Vehicles, 4), height = 0;
            int last = -1;
            Vector3 stood = default;
            for (int frame = 0; frame <= 2000; frame++)
            {
                float t = frame / 2000f;
                int burst = UpgradeBayRules.Burst(t, 4);
                if (burst < 0) continue;
                Vector3 tip = b.Tip(plan.PoseB(t, seconds), 0);
                Assert.Less(b.FromAxis(tip), 1.2f);
                if (burst == last) Assert.Less(Vector3.Distance(stood, tip), .02f, "it stands still during a burst");
                else
                {
                    Assert.Greater(tip.y, height, "every seam sits higher than the one before");
                    stood = tip;
                    height = tip.y;
                    last = burst;
                }
            }
            Assert.AreEqual(3, last);
        }

        [Test]
        public void TheHullOfABoxReachesToItsSidesAndCorners()
        {
            var hull = Box(.4f, .8f, 1);
            Assert.AreEqual(.8f, hull.Radius(0, .5f), .05f);
            Assert.AreEqual(.4f, hull.Radius(90, .5f), .05f);
            Assert.AreEqual(new Vector2(.4f, .8f).magnitude, hull.Envelope(0, 360, 0, 1), 1e-3f, "no corner is missed");
            Assert.AreEqual(hull.Envelope(0, 360, 0, 1), hull.Envelope(-400, 400, .2f, .3f), 1e-3f);
            Assert.AreEqual(0, hull.Radius(0, 1.2f));
            Assert.AreEqual(0, hull.Envelope(0, 360, 1.1f, 2));
        }
    }
}
