using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Ruins stand on the ground: the pure siting on simple terrain (slope, hill, hollow), and every structure of the shipped
    /// world with its foundation in solid ground, about half buried, on dry land and clear of its neighbours.
    /// </summary>
    public class StructureSitingTests
    {
        private const float Radius = 340;
        private static readonly StructureSpec House = new StructureSpec("Test_House", 5, 4, 8, 3, 4, true, RevealKind.Open, 90);
        /// <summary>A place away from the axes, so no direction is special.</summary>
        private static readonly Vector3 Place = new Vector3(.4f, .7f, -.5f).normalized;
        private static readonly Vector3 Right = Vector3.Cross(Place, Vector3.up).normalized;

        /// <summary>Metres along <see cref="Right"/> and across it from <see cref="Place"/>.</summary>
        private static Vector2 Local(Vector3 n) => new Vector2(Vector3.Dot(n, Right), Vector3.Dot(n, Vector3.Cross(Place, Right))) * Radius;

        private static float LowestUnder(in StructureSpec spec, StructureSiting.Pose pose, Func<Vector3, float> surface)
        {
            // Finer than the siting itself, so a miss between its samples would show.
            float low = float.MaxValue;
            for (float x = -spec.HalfX; x <= spec.HalfX + .01f; x += .25f)
            for (float z = -spec.HalfZ; z <= spec.HalfZ + .01f; z += .25f)
            {
                Vector3 n = (pose.Position + pose.Rotation * new Vector3(x, 0, z)).normalized;
                low = Mathf.Min(low, Vector3.Dot(n * surface(n) - pose.Position, pose.Rotation * Vector3.up));
            }
            return low;
        }

        // ------------------------------------------------------------------ pure cases

        [Test]
        public void OnASlopeTheGroundLineLiesAtTheLowestCorner()
        {
            Func<Vector3, float> slope = n => Radius + 10 + Local(n).x * .2f;
            foreach (float turn in new[] { 0f, 35f, 90f, 200f })
            {
                Vector3 forward = Quaternion.AngleAxis(turn, Place) * Right;
                var pose = StructureSiting.Place(House, Place, forward, slope);
                Assert.IsTrue(pose.Fits, "a slope of 20 % fits a foundation of 3 m");
                Assert.AreEqual(0, LowestUnder(House, pose, slope), .06f, "the ground line touches the lowest ground");
                Assert.That(pose.Relief, Is.InRange(1.4f, 2.6f), "8 to 13 m of slope below the footprint");
                Assert.AreEqual(1, Vector3.Dot(pose.Rotation * Vector3.up, Place), 1e-5f, "up is the radial");
                Assert.AreEqual(1, Vector3.Dot(pose.Rotation * Vector3.forward, forward), 1e-4f, "the turn is kept");
                Assert.LessOrEqual(StructureSiting.LargestGap(House, pose.Position, pose.Rotation, slope), -House.Foundation + .05f, "no gap below the foundation");
            }
        }

        [Test]
        public void OnAHilltopItSinksToTheRimAndInAHollowItRestsOnTheBottom()
        {
            Func<Vector3, float> hill = n => Radius + 10 - Local(n).sqrMagnitude * .04f;
            var onHill = StructureSiting.Place(House, Place, Right, hill);
            Assert.IsTrue(onHill.Fits);
            // The corners are 6.4 m from the middle, 6.2 m measured at the sphere: 1.56 m lower, plus 6 cm of planet curvature.
            Assert.AreEqual(Radius + 10 - 1.56f - .06f, onHill.Position.magnitude, .05f, "the ground line lies at the corners");
            Assert.AreEqual(0, LowestUnder(House, onHill, hill), .06f);

            Func<Vector3, float> hollow = n => Radius + 10 + Local(n).sqrMagnitude * .04f;
            var inHollow = StructureSiting.Place(House, Place, Right, hollow);
            Assert.AreEqual(Radius + 10, inHollow.Position.magnitude, .06f, "the lowest point is in the middle");
            Assert.AreEqual(0, LowestUnder(House, inHollow, hollow), .06f);
            Assert.Greater(StructureSiting.BuriedShare(House, inHollow.Position, inHollow.Rotation, hollow), .03f, "the rim of the hollow covers some of it");
        }

        [Test]
        public void TooSteepGroundIsReportedAndAFloatingPoseIsMeasured()
        {
            Func<Vector3, float> cliff = n => Radius + (Local(n).x > 0 ? 6 : 0);
            var pose = StructureSiting.Place(House, Place, Right, cliff);
            Assert.IsFalse(pose.Fits, "6 m of relief is more than the foundation bridges");
            Assert.AreEqual(6, pose.Relief, .1f);
            Func<Vector3, float> flat = n => Radius;
            var level = StructureSiting.Place(House, Place, Right, flat);
            Assert.IsTrue(level.Fits);
            Assert.Greater(StructureSiting.LargestGap(House, level.Position + Place * 5, level.Rotation, flat), 1.9f, "5 m up, the 3-m foundation hangs in the air");
            Assert.AreEqual(0, StructureSiting.BuriedShare(House, level.Position, level.Rotation, flat), .02f, "nothing buried on flat ground");
            Assert.AreEqual(.5f, StructureSiting.BuriedShare(House, level.Position, level.Rotation, n => Radius + 4), .02f, "4 of 8 m under earth");
        }

        [Test]
        public void DistanceAndOverlapFollowTheTurnedFootprint()
        {
            var turn = Quaternion.LookRotation(Quaternion.AngleAxis(30, Place) * Right, Place);
            Vector3 at = Place * Radius;
            Assert.Less(StructureSiting.Distance(House, at, turn, at), 0);
            Assert.AreEqual(2, StructureSiting.Distance(House, at, turn, at + turn * new Vector3(7, 3, 0)), .01f, "beside it, at any height");
            Assert.AreEqual(5, StructureSiting.Distance(House, at, turn, at + turn * new Vector3(8, 0, 8)), .01f, "off a corner");
            Assert.AreEqual(float.MaxValue, StructureSiting.Distance(House, at, turn, -at), "not on the far side of the planet");
            bool Hits(float x, float z, float yaw)
            {
                Vector3 up = (at + turn * new Vector3(x, 0, z)).normalized;
                var other = Quaternion.LookRotation(Vector3.ProjectOnPlane(turn * Quaternion.Euler(0, yaw, 0) * Vector3.forward, up), up);
                return StructureSiting.Overlap(House, at, turn, House, up * Radius, other);
            }
            Assert.IsTrue(Hits(3, 3, 0));
            Assert.IsTrue(Hits(8, 0, 90), "long side against short side: 5 + 4 m");
            Assert.IsFalse(Hits(9.5f, 0, 90));
            Assert.IsFalse(Hits(10.1f, 0, 0), "side by side");
            Assert.IsTrue(Hits(8.5f, 0, 45));
        }

        // ------------------------------------------------------------------ measures

        [Test]
        public void EveryModelHasCompleteMeasures()
        {
            var names = new HashSet<string>();
            foreach (var spec in StructureSpecs.All)
            {
                Assert.IsTrue(names.Add(spec.Model), spec.Model + " is listed once");
                Assert.IsTrue(StructureSpecs.TryGet(spec.Model, out var found) && found.Height == spec.Height);
                Assert.GreaterOrEqual(spec.Foundation, 3, spec.Model + ": foundation");
                Assert.That(spec.BuriedShare, Is.InRange(.4f, .6f), spec.Model + ": burial depth");
                Assert.AreEqual(spec.IsSite, spec.Reveal != RevealKind.None, spec.Model + ": every site has a moving part, nothing else");
                foreach (var room in spec.Interior)
                {
                    Assert.LessOrEqual(Mathf.Abs(room.center.x) + room.extents.x, spec.HalfX + .01f, spec.Model + ": room inside the walls");
                    Assert.LessOrEqual(Mathf.Abs(room.center.z) + room.extents.z, spec.HalfZ + .01f, spec.Model + ": room inside the walls");
                }
            }
            Assert.AreEqual(38, names.Count);
            Assert.IsFalse(StructureSpecs.TryGet(null, out _));
            Assert.IsFalse(StructureSpecs.TryGet("Harbor_TowerA", out _), "models of the first cities are gone");
        }

        // ------------------------------------------------------------------ the shipped world

        private static IEnumerable<(BakedWorld.Structure placed, StructureSpec spec, string name)> Shipped()
        {
            var list = ShippedWorld.World.Structures;
            for (int i = 0; i < list.Count; i++)
            {
                Assert.IsTrue(StructureSpecs.TryGet(list[i].Model, out var spec), "measures of " + list[i].Model);
                yield return (list[i], spec, $"{list[i].Model} ({i}, {list[i].Group})");
            }
        }

        [Test]
        public void EveryShippedStructureHasItsWholeFoundationInTheGround()
        {
            var field = ShippedWorld.Field;
            float worst = float.MinValue;
            foreach (var (placed, spec, name) in Shipped())
            {
                Assert.AreEqual(1, placed.Scale, name + ": measures are for scale 1");
                float gap = StructureSiting.LargestGap(spec, placed.Position, placed.Rotation, field.SurfaceRadius);
                worst = Mathf.Max(worst, gap);
                Assert.LessOrEqual(gap, 0, name + " floats");
                // The same on the solid ground itself: no cave, room or carved shaft opens below a foundation.
                for (int i = 0; i <= 8; i++)
                for (int j = 0; j <= 8; j++)
                {
                    var foot = new Vector3(Mathf.Lerp(-spec.HalfX, spec.HalfX, i / 8f), -spec.Foundation + .25f, Mathf.Lerp(-spec.HalfZ, spec.HalfZ, j / 8f));
                    Assert.Greater(field.Density(placed.Position + placed.Rotation * foot), 0, $"{name}: open ground below the foundation at {foot}");
                }
            }
            TestContext.WriteLine($"Largest gap below a foundation: {worst:F2} m (negative = in the ground)");
        }

        [Test]
        public void EveryShippedStructureIsAboutHalfBuried()
        {
            float least = 1, most = 0;
            foreach (var (placed, spec, name) in Shipped())
            {
                float share = StructureSiting.BuriedShare(spec, placed.Position, placed.Rotation, ShippedWorld.Field.SurfaceRadius);
                least = Mathf.Min(least, share);
                most = Mathf.Max(most, share);
                Assert.That(share, Is.InRange(.35f, .65f), name + ": share under earth");
            }
            TestContext.WriteLine($"Buried share: {least * 100:F0} to {most * 100:F0} %");
        }

        [Test]
        public void NoShippedStructuresOverlapAndNoneStandsInTheWater()
        {
            var all = new List<(BakedWorld.Structure placed, StructureSpec spec, string name)>(Shipped());
            for (int i = 0; i < all.Count; i++)
            {
                var a = all[i];
                for (int j = i + 1; j < all.Count; j++)
                    Assert.IsFalse(StructureSiting.Overlap(a.spec, a.placed.Position, a.placed.Rotation, all[j].spec, all[j].placed.Position, all[j].placed.Rotation),
                        a.name + " overlaps " + all[j].name);
                if (a.spec.Model == "Harbor_Quay" || a.spec.Model == "Harbor_ShipHull") continue;
                for (int k = 0; k < 81; k++)
                {
                    var foot = new Vector3(Mathf.Lerp(-a.spec.HalfX, a.spec.HalfX, k % 9 / 8f), 0, Mathf.Lerp(-a.spec.HalfZ, a.spec.HalfZ, k / 9 / 8f));
                    Assert.IsFalse(ShippedWorld.Wet((a.placed.Position + a.placed.Rotation * foot).normalized), a.name + " stands in the water");
                }
            }
        }

        [Test]
        public void TheReservedAreasFollowTheFootprints()
        {
            var footprints = CoastSettlements.Footprints(ShippedWorld.World);
            Assert.AreEqual(ShippedWorld.World.Structures.Count, footprints.Length);
            foreach (var (placed, spec, name) in Shipped())
            {
                Vector3 Ground(float x, float z)
                {
                    Vector3 n = (placed.Position + placed.Rotation * new Vector3(x, 0, z)).normalized;
                    return n * ShippedWorld.Field.SurfaceRadius(n);
                }
                Assert.IsTrue(CoastSettlements.IsReserved(footprints, Ground(0, 0)), name);
                Assert.IsTrue(CoastSettlements.IsReserved(footprints, Ground(spec.HalfX, -spec.HalfZ)), name + ": corner");
                if (placed.Group == CoastWorldGenerator.Wilds)
                    Assert.IsFalse(CoastSettlements.IsReserved(footprints, Ground(spec.HalfX + 3, 0)), name + ": 3 m beside it plants may grow");
            }
            Assert.IsFalse(CoastSettlements.IsReserved(footprints, ShippedWorld.Field.SpawnDirection * ShippedWorld.Field.Radius));
            Assert.AreEqual(0, CoastSettlements.Footprints(null).Length, "procedural planets have no ruins");
        }

        [Test]
        public void TheLoneRuinsAreSpreadOverTheLandAwayFromTheLandingPlateau()
        {
            var wild = new List<Vector3>();
            foreach (var (placed, _, name) in Shipped())
            {
                float fromPole = Vector3.Angle(placed.Position, Vector3.up) * Mathf.Deg2Rad * Radius;
                Assert.Greater(fromPole, 100, name + ": the landing plateau stays free");
                if (placed.Group == CoastWorldGenerator.Wilds) wild.Add(placed.Position.normalized);
            }
            Assert.That(wild.Count, Is.InRange(12, 16));
            for (int i = 0; i < wild.Count; i++)
            for (int j = i + 1; j < wild.Count; j++)
                Assert.Greater(Vector3.Angle(wild[i], wild[j]) * Mathf.Deg2Rad * Radius, 100, "lone ruins stand far apart");
        }

        [Test]
        public void TheSameSeedGivesTheSamePlaces()
        {
            var a = CoastWorldGenerator.Generate(7219, 340, 96, false);
            var b = CoastWorldGenerator.Generate(7219, 340, 96, false);
            Assert.AreEqual(a.Structures.Count, b.Structures.Count);
            for (int i = 0; i < a.Structures.Count; i++)
            {
                Assert.AreEqual(a.Structures[i].Model, b.Structures[i].Model);
                Assert.AreEqual(a.Structures[i].Position, b.Structures[i].Position);
            }
        }
    }
}
