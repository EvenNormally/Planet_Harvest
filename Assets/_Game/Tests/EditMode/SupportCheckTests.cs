using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Planets.Placement;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>Centre probe, support share after terrain loss (plan §8) and the voxel ground ray.</summary>
    public class SupportCheckTests
    {
        private const float Radius = 48;

        /// <summary>Analytic planet: solid below the surface radius of a point (outside → inside hits only).</summary>
        private sealed class AnalyticGround : IPlacementGround
        {
            public Func<Vector3, float> Surface = p => Radius;

            public bool Cast(Vector3 origin, Vector3 direction, float distance, out float hitDistance, out Vector3 normal)
            {
                bool previous = origin.magnitude < Surface(origin);
                for (float t = .004f; t <= distance; t += .004f)
                {
                    Vector3 p = origin + direction * t;
                    bool solid = p.magnitude < Surface(p);
                    if (solid && !previous)
                    {
                        hitDistance = t;
                        normal = p.normalized;
                        return true;
                    }
                    previous = solid;
                }
                hitDistance = 0;
                normal = Vector3.zero;
                return false;
            }
        }

        /// <summary>Shaft of the given radius around a world (x, z) point at the north pole.</summary>
        private static Func<Vector3, float> Shaft(float x, float z, float radius, Func<Vector3, float> rest = null) =>
            p => new Vector2(p.x - x, p.z - z).magnitude < radius ? 10 : (rest ?? (_ => Radius))(p);

        /// <summary>4 × 4 m building: probes a 3 × 3 grid (corners, edge middles, centre).</summary>
        private static readonly PlacementFootprint Building = new PlacementFootprint("Gebäude", FootprintShape.Rectangle,
            new Vector2(4, 4), maxSlope: 22, maxFoundation: 1.6f);
        private static readonly PlacementFootprint Mast = new PlacementFootprint("Mast", FootprintShape.Rectangle, Vector2.one,
            maxSlope: 30, maxFoundation: 1.4f, clearance: 3.2f);

        private static PlacementRequest Request(PlacementFootprint footprint) => new PlacementRequest
        {
            Footprint = footprint, Target = Vector3.up * Radius, PlanetCentre = Vector3.zero, ReferenceForward = Vector3.forward
        };

        private static Pose Placed(PlacementFootprint footprint, AnalyticGround ground)
        {
            var result = PlacementService.Evaluate(Request(footprint), ground);
            Assert.IsTrue(result.Valid, result.Reason);
            return result.Pose;
        }

        private static int Count(ulong mask)
        {
            int count = 0;
            for (; mask != 0; mask &= mask - 1) count++;
            return count;
        }

        // ------------------------------------------------------------------ centre probe

        [Test]
        public void SmallRectanglesProbeTheirCentreExactlyOnce()
        {
            var points = new List<Vector2>();
            foreach (var (size, grid) in new[]
            {
                (new Vector2(1f, 1f), 4), (new Vector2(1.8f, 1.8f), 4), (new Vector2(1.4f, 1.6f), 4), (new Vector2(2.9f, 2.9f), 9),
                (new Vector2(4f, 4f), 9), (new Vector2(1.6f, 4f), 6), (new Vector2(9f, 12f), 30)
            })
            {
                new PlacementFootprint("Test", FootprintShape.Rectangle, size).SamplePoints(points);
                int centres = points.FindAll(p => p == Vector2.zero).Count;
                Assert.AreEqual(1, centres, $"{size}");
                // Grid points plus the appended centre where the grid has no middle point.
                Assert.AreEqual(grid + (grid % 2 == 0 ? 1 : 0), points.Count, $"{size}");
            }
        }

        [Test]
        public void CentreProbeFindsAHoleUnderASmallFootprint()
        {
            // Before the centre probe the mast only probed its four corners at ±0.5 m and stood over the shaft.
            var ground = new AnalyticGround { Surface = Shaft(0, 0, .3f) };
            var result = PlacementService.Evaluate(Request(Mast), ground);
            Assert.IsFalse(result.Valid);
            Assert.AreEqual("place.overhang", result.Reason);
            Assert.AreEqual(5, result.Samples);
            Assert.AreEqual(4, result.Contacts);
            Assert.IsTrue(PlacementService.Evaluate(Request(Mast), new AnalyticGround()).Valid);
        }

        // ------------------------------------------------------------------ probe points

        [Test]
        public void ProbePointsKeepTheCentreLastAndStayWithinSixtyFour()
        {
            var points = new List<Vector2>();
            Assert.AreEqual(8, SupportCheck.Points(Building, points));
            Assert.AreEqual(9, points.Count);
            Assert.AreEqual(Vector2.zero, points[8]);
            Assert.AreEqual(4, SupportCheck.Points(Mast, points), "Mast: four corners, then the centre");

            var elevator = new PlacementFootprint("Elevator", FootprintShape.Circle, new Vector2(35, 35), maxFoundation: 8);
            var raw = new List<Vector2>();
            elevator.SamplePoints(raw);
            Assert.Greater(raw.Count, SupportCheck.MaxPoints, "The elevator needs thinning");
            int centre = SupportCheck.Points(elevator, points);
            Assert.AreEqual(SupportCheck.MaxPoints, points.Count);
            Assert.AreEqual(points.Count - 1, centre);
            Assert.AreEqual(Vector2.zero, points[centre]);
            Assert.AreEqual(1, points.FindAll(p => p == Vector2.zero).Count);
            foreach (var p in points) Assert.LessOrEqual(p.magnitude, elevator.Radius + 1e-3f);
            Assert.Greater(Mathf.Max(points.ConvertAll(p => p.magnitude).ToArray()), elevator.Radius * .9f, "The rim stays probed");

            var leviathan = new PlacementFootprint("Leviathan", FootprintShape.Rectangle, new Vector2(12, 24));
            SupportCheck.Points(leviathan, points);
            Assert.LessOrEqual(points.Count, SupportCheck.MaxPoints);
            var again = new List<Vector2>();
            SupportCheck.Points(leviathan, again);
            CollectionAssert.AreEqual(points, again, "Same footprint, same bit order");
        }

        // ------------------------------------------------------------------ support share

        [Test]
        public void FullGroundCarries()
        {
            var ground = new AnalyticGround();
            Pose pose = Placed(Building, ground);
            ulong baseline = SupportCheck.Baseline(Building, pose, ground);
            Assert.AreEqual((1UL << 9) - 1, baseline);
            Assert.AreEqual(1f, SupportCheck.Share(Building, pose, ground, baseline, out bool centre));
            Assert.IsTrue(centre);
            Assert.AreEqual(SupportState.Carries, SupportCheck.Check(Building, pose, ground, baseline, out _));
        }

        [Test]
        public void LosingACornerStillCarriesLosingASideEndangers()
        {
            var ground = new AnalyticGround();
            Pose pose = Placed(Building, ground);
            ulong baseline = SupportCheck.Baseline(Building, pose, ground);

            ground.Surface = Shaft(2, 2, .4f);
            float share = SupportCheck.Share(Building, pose, ground, baseline, out bool centre);
            Assert.AreEqual(8 / 9f, share, 1e-6f);
            Assert.IsTrue(centre);
            Assert.AreEqual(SupportState.Carries, SupportCheck.Classify(share, centre));

            // The whole +x side breaks away: 6 of 9 points left.
            ground.Surface = p => p.x > 1.5f ? 10 : Radius;
            Assert.AreEqual(SupportState.Endangered, SupportCheck.Check(Building, pose, ground, baseline, out share));
            Assert.AreEqual(6 / 9f, share, 1e-6f);
        }

        [Test]
        public void LosingTheCentreIsLostEvenWithMostPointsLeft()
        {
            var ground = new AnalyticGround();
            Pose pose = Placed(Building, ground);
            ulong baseline = SupportCheck.Baseline(Building, pose, ground);
            ground.Surface = Shaft(0, 0, .4f);
            float share = SupportCheck.Share(Building, pose, ground, baseline, out bool centre);
            Assert.AreEqual(8 / 9f, share, 1e-6f);
            Assert.IsFalse(centre);
            Assert.AreEqual(SupportState.Lost, SupportCheck.Classify(share, centre));
        }

        [Test]
        public void LosingEverythingIsLost()
        {
            var ground = new AnalyticGround();
            Pose pose = Placed(Building, ground);
            ulong baseline = SupportCheck.Baseline(Building, pose, ground);
            ground.Surface = p => 10;
            Assert.AreEqual(SupportState.Lost, SupportCheck.Check(Building, pose, ground, baseline, out float share));
            Assert.AreEqual(0f, share);
        }

        [Test]
        public void AFreshBuildingOnASlopeHasFullSupport()
        {
            // Valid placement on a 14° slope: every point has ground, all bits set.
            var slope = new AnalyticGround { Surface = p => Radius + .25f * p.x };
            Pose pose = Placed(Building, slope);
            ulong baseline = SupportCheck.Baseline(Building, pose, slope);
            Assert.AreEqual(9, Count(baseline));
            Assert.AreEqual(SupportState.Carries, SupportCheck.Check(Building, pose, slope, baseline, out float share));
            Assert.AreEqual(1f, share);

            // Steeper hang with a short foundation: the downhill row is out of reach, but the baseline is the
            // reference, so the building still has 100 %.
            var steep = new AnalyticGround { Surface = p => Radius + .6f * p.x };
            var shortLegs = new PlacementFootprint("Kurz", FootprintShape.Rectangle, new Vector2(4, 4), maxFoundation: .6f);
            var hang = new Pose(new Vector3(0, Radius + 1.08f, 0), Quaternion.identity);
            baseline = SupportCheck.Baseline(shortLegs, hang, steep);
            Assert.AreEqual(6, Count(baseline));
            Assert.AreEqual(0UL, baseline & 0b111, "The three points at x = -2 m had no ground");
            Assert.AreEqual(SupportState.Carries, SupportCheck.Check(shortLegs, hang, steep, baseline, out share));
            Assert.AreEqual(1f, share);
        }

        [Test]
        public void ThresholdsFollowThePlan()
        {
            Assert.AreEqual(SupportState.Carries, SupportCheck.Classify(1, true));
            Assert.AreEqual(SupportState.Carries, SupportCheck.Classify(.75f, true));
            Assert.AreEqual(SupportState.Endangered, SupportCheck.Classify(.74f, true));
            Assert.AreEqual(SupportState.Endangered, SupportCheck.Classify(.40f, true));
            Assert.AreEqual(SupportState.Lost, SupportCheck.Classify(.39f, true));
            Assert.AreEqual(SupportState.Lost, SupportCheck.Classify(1, false));
            Assert.AreEqual(SupportState.Lost, SupportCheck.Classify(float.NaN, true));
            // Placed in the air: no baseline, nothing to lose.
            Assert.AreEqual(1f, SupportCheck.Share(Building, new Pose(Vector3.up * 80, Quaternion.identity), new AnalyticGround(),
                0, out bool centre));
            Assert.IsTrue(centre);
        }

        // ------------------------------------------------------------------ voxel ground

        [Test]
        public void VoxelGroundHitsTheFirstSolidCell()
        {
            IPlacementGround floor = new VoxelGround(c => c.y < 5);
            Assert.IsTrue(floor.Cast(new Vector3(.5f, 10.3f, .5f), Vector3.down, 20, out float distance, out Vector3 normal));
            Assert.AreEqual(5.3f, distance, 1e-4f);
            Assert.AreEqual(Vector3.up, normal);
            Assert.IsFalse(floor.Cast(new Vector3(.5f, 10.3f, .5f), Vector3.down, 5.2f, out _, out _), "Out of reach");
            Assert.IsFalse(floor.Cast(new Vector3(.5f, 10.3f, .5f), Vector3.up, 20, out _, out _), "Away from the floor");

            // A shaft in one column reaches down to y = 2.
            IPlacementGround shaft = new VoxelGround(c => c.y < 5 && !(c.x == 0 && c.z == 0 && c.y >= 2));
            Assert.IsTrue(shaft.Cast(new Vector3(.5f, 10.3f, .5f), Vector3.down, 20, out distance, out _));
            Assert.AreEqual(8.3f, distance, 1e-4f);

            // Like colliders: a ray starting in rock leaves it first; the next entry (below an air layer) is the hit.
            IPlacementGround layered = new VoxelGround(c => c.y < 5 && c.y != 1);
            Assert.IsTrue(layered.Cast(new Vector3(.5f, 3.5f, .5f), Vector3.down, 10, out distance, out normal));
            Assert.AreEqual(2.5f, distance, 1e-4f);
            Assert.AreEqual(Vector3.up, normal);

            // Diagonal ray against a wall at x = 4.
            IPlacementGround wall = new VoxelGround(c => c.x >= 4);
            Assert.IsTrue(wall.Cast(new Vector3(.5f, .5f, .5f), new Vector3(1, 1, 0), 30, out distance, out normal));
            Assert.AreEqual(3.5f * Mathf.Sqrt(2), distance, 1e-4f);
            Assert.AreEqual(Vector3.left, normal);

            // Cells of 2 m: the floor top lies at y = 10.
            IPlacementGround coarse = new VoxelGround(c => c.y < 5, 2);
            Assert.IsTrue(coarse.Cast(new Vector3(1, 20.6f, 1), Vector3.down, 30, out distance, out _));
            Assert.AreEqual(10.6f, distance, 1e-4f);

            Assert.IsFalse(new VoxelGround(c => false).Cast(Vector3.zero, Vector3.down, 50, out _, out _));
        }

        [Test]
        public void VoxelTraversalReportsTheEnteredCellAndFace()
        {
            var visited = new List<Vector3Int>();
            bool Solid(Vector3Int c)
            {
                visited.Add(c);
                return c == new Vector3Int(3, -2, 1);
            }
            Assert.IsTrue(VoxelGround.Traverse(Solid, new Vector3(.5f, .5f, .5f), new Vector3(3.5f, -1.5f, 1.5f),
                out float fraction, out Vector3Int face, out Vector3Int cell));
            Assert.AreEqual(new Vector3Int(3, -2, 1), cell);
            Assert.That(fraction, Is.GreaterThan(0).And.LessThanOrEqualTo(1));
            Assert.AreEqual(1, Mathf.Abs(face.x) + Mathf.Abs(face.y) + Mathf.Abs(face.z), "One face");
            // Every visited cell after the first touches the previous one through a face (6-connected walk).
            for (int i = 1; i < visited.Count; i++)
            {
                Vector3Int step = visited[i] - visited[i - 1];
                Assert.AreEqual(1, Mathf.Abs(step.x) + Mathf.Abs(step.y) + Mathf.Abs(step.z), $"step {i}");
            }
            Assert.AreEqual(cell + face, visited[visited.Count - 2], "The face points back to the cell the ray came from");
        }

        [Test]
        public void SupportCheckWorksOverVoxelGround()
        {
            // Flat voxel floor with its top at y = 50, a 4 × 4 m building standing on it. Mining empties whole columns.
            bool between = false, corner = false, middle = false;
            var ground = new VoxelGround(c => c.y < 50
                && !(between && c.x == 1 && c.z == 1)
                && !(corner && c.x == 2 && c.z == 2)
                && !(middle && c.x == 0 && c.z == 0));
            var pose = new Pose(new Vector3(0, 50, 0), Quaternion.identity);
            ulong baseline = SupportCheck.Baseline(Building, pose, ground);
            Assert.AreEqual(9, Count(baseline));

            between = true;
            Assert.AreEqual(SupportState.Carries, SupportCheck.Check(Building, pose, ground, baseline, out float share));
            Assert.AreEqual(1f, share, "Column (1, 1) lies between the probes at x, z = 0 and 2");
            corner = true;
            Assert.AreEqual(SupportState.Carries, SupportCheck.Check(Building, pose, ground, baseline, out share));
            Assert.AreEqual(8 / 9f, share, 1e-6f, "The corner probe at (2, 2) lies in column (2, 2)");
            middle = true;
            Assert.AreEqual(SupportState.Lost, SupportCheck.Check(Building, pose, ground, baseline, out share));
        }
    }
}
