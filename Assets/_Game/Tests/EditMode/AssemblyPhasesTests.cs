using NUnit.Framework;
using PlanetHarvest.Vehicles;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>Drone assembly of large vehicles as a pure function of the progress (<see cref="AssemblyPhases"/>).</summary>
    public class AssemblyPhasesTests
    {
        private static readonly float[] Borders =
        {
            AssemblyPhases.ChassisStart, AssemblyPhases.SuperstructureStart, AssemblyPhases.DepartStart, AssemblyPhases.ReleaseStart
        };

        [Test]
        public void DurationsFollowThePrice()
        {
            Assert.AreEqual(23.6f, AssemblyPhases.Duration(900), 1e-4f, "giant drill");
            Assert.AreEqual(29.6f, AssemblyPhases.Duration(2400), 1e-4f, "crystal crawler");
            Assert.AreEqual(44f, AssemblyPhases.Duration(6000), 1e-4f, "bucket wheel");
            Assert.AreEqual(90f, AssemblyPhases.Duration(60000), 1e-4f, "leviathan: capped");
            Assert.AreEqual(20f, AssemblyPhases.Duration(-5), 1e-4f);
            Assert.AreEqual(8.15f, AssemblyPhases.SmallDuration(150), 1e-4f, "hover bike");
            Assert.AreEqual(12f, AssemblyPhases.SmallDuration(9000), 1e-4f, "capped");
        }

        [Test]
        public void ProgressIsRobust()
        {
            Assert.AreEqual(0f, AssemblyPhases.Progress(40, 40));
            Assert.AreEqual(.25f, AssemblyPhases.Progress(30, 40), 1e-6f);
            Assert.AreEqual(1f, AssemblyPhases.Progress(0, 40));
            Assert.AreEqual(1f, AssemblyPhases.Progress(-3, 40), "overdue");
            Assert.AreEqual(0f, AssemblyPhases.Progress(50, 40), "more left than the total");
            Assert.AreEqual(1f, AssemblyPhases.Progress(5, 0), "no build time");
            Assert.AreEqual(1f, AssemblyPhases.Progress(5, -1));
            Assert.AreEqual(1f, AssemblyPhases.Progress(5, float.NaN));
            Assert.AreEqual(0f, AssemblyPhases.Progress(float.NaN, 40));
        }

        [Test]
        public void PhasesRiseMonotonicallyWithTheirBorders()
        {
            Assert.AreEqual(AssemblyPhase.Approach, AssemblyPhases.PhaseOf(0, out float local));
            Assert.AreEqual(0f, local);
            Assert.AreEqual(AssemblyPhase.Approach, AssemblyPhases.PhaseOf(.05f, out local));
            Assert.AreEqual(.5f, local, 1e-5f);
            Assert.AreEqual(AssemblyPhase.Chassis, AssemblyPhases.PhaseOf(.10f, out local));
            Assert.AreEqual(0f, local, 1e-5f);
            Assert.AreEqual(AssemblyPhase.Superstructure, AssemblyPhases.PhaseOf(.45f, out _));
            Assert.AreEqual(AssemblyPhase.Depart, AssemblyPhases.PhaseOf(.85f, out _));
            Assert.AreEqual(AssemblyPhase.Release, AssemblyPhases.PhaseOf(.95f, out _));
            Assert.AreEqual(AssemblyPhase.Release, AssemblyPhases.PhaseOf(1, out local));
            Assert.AreEqual(1f, local, 1e-5f);
            Assert.AreEqual(AssemblyPhase.Release, AssemblyPhases.PhaseOf(7, out _), "clamped");
            Assert.AreEqual(AssemblyPhase.Approach, AssemblyPhases.PhaseOf(float.NaN, out _));

            var previous = AssemblyPhase.Approach;
            for (int i = 0; i <= 1000; i++)
            {
                var phase = AssemblyPhases.PhaseOf(i / 1000f, out local);
                Assert.GreaterOrEqual((int)phase, (int)previous, $"progress {i / 1000f}");
                Assert.That(local, Is.InRange(0f, 1f), $"progress {i / 1000f}");
                previous = phase;
            }
        }

        [Test]
        public void GroupsAppearMonotonicallyAndAreCompleteAtDepart()
        {
            foreach (int groups in new[] { 1, 2, 5, 8, 13 })
            {
                int previous = 0, lower = (groups + 1) / 2;
                for (int i = 0; i <= 1000; i++)
                {
                    float p = i / 1000f;
                    int shown = AssemblyPhases.RevealedGroups(p, groups);
                    Assert.GreaterOrEqual(shown, previous, $"{groups} groups at {p}");
                    Assert.LessOrEqual(shown, groups);
                    var phase = AssemblyPhases.PhaseOf(p, out _);
                    if (phase == AssemblyPhase.Approach) Assert.AreEqual(0, shown, $"{groups} groups at {p}");
                    if (phase == AssemblyPhase.Chassis) Assert.LessOrEqual(shown, lower, $"{groups} groups at {p}: lower half only");
                    if (phase == AssemblyPhase.Superstructure) Assert.GreaterOrEqual(shown, lower);
                    if (phase >= AssemblyPhase.Depart) Assert.AreEqual(groups, shown, $"{groups} groups at {p}");
                    previous = shown;
                }
                Assert.Greater(AssemblyPhases.RevealedGroups(AssemblyPhases.ChassisStart + .01f, groups), 0, "the first group right after the start");
                Assert.AreEqual(lower, AssemblyPhases.RevealedGroups(AssemblyPhases.SuperstructureStart - 1e-4f, groups), "lower half done");
            }
            Assert.AreEqual(0, AssemblyPhases.RevealedGroups(.9f, 0));
        }

        [Test]
        public void DroneCountGrowsWithTheFootprint()
        {
            Assert.AreEqual(2, AssemblyPhases.DroneCount(new Vector2(1.6f, 2.6f)), "hover hauler");
            Assert.AreEqual(3, AssemblyPhases.DroneCount(new Vector2(5.5f, 10)), "giant drill");
            Assert.AreEqual(3, AssemblyPhases.DroneCount(new Vector2(9, 10)), "crystal crawler");
            Assert.AreEqual(4, AssemblyPhases.DroneCount(new Vector2(9, 12)), "bucket wheel tracks");
            Assert.AreEqual(4, AssemblyPhases.DroneCount(new Vector2(26, 60)), "leviathan");
            Assert.AreEqual(2, AssemblyPhases.DroneCount(new Vector2(float.NaN, 3)));
        }

        [Test]
        public void DronePathsAreContinuousAndAboveTheMinimum()
        {
            var zones = new[] { new Vector3(5.5f, 4.5f, 10), new Vector3(12, 15, 30), new Vector3(26, 18, 60), Vector3.zero };
            // The fastest drone (60 m vehicle, release) moves about 500 m per unit of progress: 2e-5 either side of a
            // border is at most 0.02 m apart unless the path jumps there.
            const float step = 2e-5f;
            foreach (var zone in zones)
            {
                for (int drones = 2; drones <= 4; drones++)
                for (int drone = 0; drone < drones; drone++)
                {
                    foreach (float border in Borders)
                    {
                        Vector3 before = AssemblyPhases.DroneOffset(drone, drones, border - step, zone);
                        Vector3 after = AssemblyPhases.DroneOffset(drone, drones, border + step, zone);
                        Assert.Less(Vector3.Distance(before, after), .05f, $"zone {zone} drone {drone}/{drones} at {border}");
                    }
                    Vector3 last = AssemblyPhases.DroneOffset(drone, drones, 0, zone);
                    for (int i = 0; i <= 2000; i++)
                    {
                        float p = i / 2000f;
                        Vector3 position = AssemblyPhases.DroneOffset(drone, drones, p, zone);
                        Assert.GreaterOrEqual(position.y, AssemblyPhases.MinHeight, $"zone {zone} drone {drone} at {p}");
                        Assert.IsFalse(float.IsNaN(position.x) || float.IsNaN(position.y) || float.IsNaN(position.z));
                        Assert.Less(Vector3.Distance(last, position), 1.5f, $"zone {zone} drone {drone} jumps at {p}");
                        Assert.AreEqual(position, AssemblyPhases.DroneOffset(drone, drones, p, zone), "deterministic");
                        last = position;
                    }
                }
            }
        }

        [Test]
        public void DronesComeFromHighOutsideAndLeaveUpward()
        {
            var zone = new Vector3(5.5f, 4.5f, 10);
            Vector3 start = AssemblyPhases.DroneOffset(0, 3, 0, zone);
            Vector3 working = AssemblyPhases.DroneOffset(0, 3, .5f, zone);
            Vector3 end = AssemblyPhases.DroneOffset(0, 3, 1, zone);
            float outside = Mathf.Max(zone.x, zone.z) * .5f;
            Assert.Greater(new Vector2(start.x, start.z).magnitude, outside, "approach from outside the zone");
            Assert.Greater(start.y, zone.y + 10, "and high above it");
            Assert.LessOrEqual(Mathf.Abs(working.x), zone.x * .5f, "over the vehicle while building");
            Assert.LessOrEqual(Mathf.Abs(working.z), zone.z * .5f);
            Assert.Greater(end.y, working.y + 10, "climbs away");
            Assert.AreNotEqual(AssemblyPhases.DroneOffset(0, 3, .5f, zone), AssemblyPhases.DroneOffset(1, 3, .5f, zone), "drones spread out");
            Assert.AreEqual(AssemblyPhases.DroneOffset(1, 3, .3f, zone), AssemblyPhases.DroneOffset(4, 3, .3f, zone), "index wraps");
        }
    }
}
