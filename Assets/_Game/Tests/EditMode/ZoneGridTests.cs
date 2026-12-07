using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Machines;
using PlanetHarvest.Planets;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// The robot zone grid (ENTSCHEIDUNGEN.md #201, #203): every cell in exactly one field, columns that never get narrow,
    /// neighbours and the zone below, reservations, and the zone an aimed point stands for.
    /// </summary>
    public class ZoneGridTests
    {
        /// <summary>The grid of the real planet: mean radius 340 m, core shell 61 m.</summary>
        private static ZoneGrid Planet() => new ZoneGrid(EarthPlanetField.CoreRadiusFor(340));

        private static RobotZone[] AllFields(ZoneGrid grid, int band, int side)
        {
            int tiles = grid.Fields(band) / side;
            var zones = new List<RobotZone>();
            for (int face = 0; face < 6; face++)
            for (int u = 0; u < tiles; u++)
            for (int v = 0; v < tiles; v++)
                zones.Add(new RobotZone(face, band, side, u, v));
            return zones.ToArray();
        }

        /// <summary>Centre of a cell far from any rounding: cells in steps over a whole planet, dense at cube edges and corners.</summary>
        private static IEnumerable<Vector3Int> Probes(int radius)
        {
            var random = new System.Random(7);
            for (int i = 0; i < 4000; i++)
            {
                var direction = new Vector3((float)random.NextDouble() - .5f, (float)random.NextDouble() - .5f, (float)random.NextDouble() - .5f).normalized;
                yield return Vector3Int.FloorToInt(direction * (62 + (float)random.NextDouble() * (radius - 63)));
            }
            // Cube edges (two equal parts) and corners (three), on both sides of the diagonal.
            for (int a = 45; a < radius * .57f; a += 3)
            for (int x = -1; x <= 1; x += 2)
            for (int y = -1; y <= 1; y += 2)
            for (int z = -1; z <= 1; z += 2)
            for (int d = -1; d <= 1; d++)
            {
                yield return new Vector3Int(x * a, y * a + d, z * a);
                yield return new Vector3Int(x * a, y * a + d, z * (a / 3));
                yield return new Vector3Int(x * (a / 3), y * a, z * a + d);
            }
        }

        [Test]
        public void TheRealPlanetHasThreeBandsDownToTheCoreShell()
        {
            var grid = Planet();
            Assert.AreEqual(61, grid.CoreRadius, 1e-4f);
            Assert.AreEqual((32, 64, 128), (grid.Fields(0), grid.Fields(1), grid.Fields(2)));
            Assert.AreEqual((61f, 122f, 244f), (grid.Bottom(0), grid.Bottom(1), grid.Bottom(2)));
            Assert.AreEqual(2, grid.BandAt(340));
            Assert.AreEqual(2, grid.BandAt(244));
            Assert.AreEqual(1, grid.BandAt(243.9));
            Assert.AreEqual(0, grid.BandAt(61));
            Assert.AreEqual(-1, grid.BandAt(60.9), "no zones in the core shell");
            Assert.IsFalse(grid.ZoneAt(new Vector3(0, 60, 0), 2).Valid);
        }

        [Test]
        public void EveryCellOfASmallPlanetLiesInExactlyOneFieldBlock()
        {
            // Core shell at 6.5 m: bands 6.5–13 m and 13–26 m, every field of both bands cell by cell over its own bounds.
            var grid = new ZoneGrid(6.5f);
            var owners = new Dictionary<Vector3Int, int>();
            for (int band = 0; band < 2; band++)
                foreach (var zone in AllFields(grid, band, 1))
                {
                    var block = grid.Block(in zone, 0, 1000);
                    for (int x = block.Min.x; x <= block.Max.x; x++)
                    for (int y = block.Min.y; y <= block.Max.y; y++)
                    for (int z = block.Min.z; z <= block.Max.z; z++)
                    {
                        if (!block.Contains(x, y, z)) continue;
                        var cell = new Vector3Int(x, y, z);
                        owners.TryGetValue(cell, out int seen);
                        owners[cell] = seen + 1;
                        Assert.AreEqual(zone, grid.ZoneAt(cell, 1), $"{cell}: block and address agree");
                    }
                }
            int expected = 0;
            for (int x = -27; x <= 27; x++)
            for (int y = -27; y <= 27; y++)
            for (int z = -27; z <= 27; z++)
            {
                float radius = (new Vector3(x, y, z) + Vector3.one * .5f).magnitude;
                if (radius < 6.5f || radius >= 26) continue;
                expected++;
                Assert.IsTrue(owners.TryGetValue(new Vector3Int(x, y, z), out int count), $"({x}, {y}, {z}) lies in no field");
                Assert.AreEqual(1, count, $"({x}, {y}, {z}) lies in several fields");
            }
            Assert.AreEqual(expected, owners.Count);
        }

        [Test]
        public void ZonesOfTheRealPlanetHoldTheirCellsAlsoAtCubeEdgesAndCorners()
        {
            var grid = Planet();
            int checkedCells = 0;
            foreach (var cell in Probes(350))
            {
                float radius = (cell + Vector3.one * .5f).magnitude;
                if (radius < 61.1f) continue;
                checkedCells++;
                foreach (int side in new[] { 1, 2, 4, 8, 16 })
                {
                    var zone = grid.ZoneAt(cell, side);
                    Assert.IsTrue(zone.Valid && grid.IsValid(in zone), $"{cell} ×{side}: {zone}");
                    Assert.IsTrue(grid.Contains(in zone, cell));
                    var block = grid.Block(in zone, radius - 2, radius + 2);
                    Assert.IsTrue(block.Contains(cell), $"{cell} ×{side}: {zone}");
                    for (int axis = 0; axis < 3; axis++)
                        Assert.IsTrue(cell[axis] >= block.Min[axis] && cell[axis] <= block.Max[axis], $"{cell} ×{side}: outside the bounds");
                    for (int u = -1; u <= 1; u++)
                    for (int v = -1; v <= 1; v++)
                    {
                        var next = grid.Neighbour(in zone, u, v);
                        if (next != zone) Assert.IsFalse(grid.Block(in next, radius - 2, radius + 2).Contains(cell), $"{cell} also in {next}");
                    }
                }
            }
            Assert.Greater(checkedCells, 4000);
        }

        [Test]
        public void NoZoneGetsNarrowerThanFourMetres()
        {
            var grid = Planet();
            float narrowest = float.MaxValue, widest = 0;
            for (int band = 0; band < 3; band++)
            {
                float top = band == 2 ? 340 : grid.Top(band);
                foreach (var zone in AllFields(grid, band, 2))
                {
                    if (zone.Face > 0) break;
                    narrowest = Mathf.Min(narrowest, grid.Width(in zone, grid.Bottom(band)));
                    widest = Mathf.Max(widest, grid.Width(in zone, top));
                }
            }
            Debug.Log($"[QA] Präzisionszone: {narrowest:0.00}–{widest:0.00} m breit zwischen Kernschale und Oberfläche");
            Assert.Greater(narrowest, 4.1f, "precision zone at the bottom of a band");
            Assert.Less(widest, 12.1f, "precision zone at the top of a band");
        }

        [Test]
        public void AddressesSurviveTheNetworkNumberAndInvalidOnesAreRefused()
        {
            var grid = Planet();
            foreach (int side in new[] { 2, 4, 8, 16 })
                for (int band = 0; band < 3; band++)
                    foreach (var zone in AllFields(grid, band, side))
                    {
                        Assert.IsTrue(grid.IsValid(in zone));
                        Assert.AreEqual(zone, RobotZone.Unpack(zone.Packed));
                    }
            Assert.IsFalse(default(RobotZone).Valid);
            Assert.IsFalse(grid.IsValid(default), "no zone");
            foreach (var zone in new[]
            {
                new RobotZone(6, 2, 2, 0, 0), new RobotZone(-1, 2, 2, 0, 0), new RobotZone(0, -1, 2, 0, 0), new RobotZone(0, 13, 2, 0, 0),
                new RobotZone(0, 2, 3, 0, 0), new RobotZone(0, 2, 2, 64, 0), new RobotZone(0, 2, 2, 0, -1), new RobotZone(0, 0, 64, 0, 0)
            })
                Assert.IsFalse(grid.IsValid(in zone), zone.ToString());
        }

        [Test]
        public void FourZonesShareTheOneBelowTheBandBorder()
        {
            var grid = Planet();
            foreach (int side in new[] { 2, 8, 16 })
            {
                var zones = AllFields(grid, 2, side);
                var above = new Dictionary<RobotZone, int>();
                foreach (var zone in zones)
                {
                    var below = grid.Below(in zone);
                    Assert.IsTrue(grid.IsValid(in below));
                    Assert.AreEqual((zone.Face, 1, side), (below.Face, below.Band, below.Side));
                    Assert.IsTrue(zone.SharesColumn(in below));
                    Assert.IsFalse(zone.Overlaps(in below), "different depth");
                    Assert.AreEqual(below, grid.ZoneIn(1, grid.Centre(in zone), side), "the middle of the column goes on there");
                    above.TryGetValue(below, out int count);
                    above[below] = count + 1;
                }
                foreach (var pair in above) Assert.AreEqual(4, pair.Value, pair.Key.ToString());
                // Just as wide again as the single zones were at the top of their band.
                var one = zones[zones.Length / 2];
                var wide = grid.Below(in one);
                Assert.AreEqual(2, grid.Width(in wide, 244) / grid.Width(in one, 244), .2f);
            }
            Assert.IsFalse(grid.Below(new RobotZone(0, 0, 2, 3, 3)).Valid, "nothing below the last band");
        }

        [Test]
        public void NeighboursLieFlushAlsoAcrossCubeEdges()
        {
            var grid = Planet();
            const float radius = 320;
            foreach (int side in new[] { 2, 8, 16 })
                foreach (var zone in AllFields(grid, 2, side))
                {
                    if (side == 2 && (zone.U + zone.V) % 7 != 0) continue;
                    float width = grid.Width(in zone, radius);
                    for (int i = 0; i < 4; i++)
                    {
                        int u = i == 0 ? 1 : i == 1 ? -1 : 0, v = i == 2 ? 1 : i == 3 ? -1 : 0;
                        var next = grid.Neighbour(in zone, u, v);
                        Assert.IsTrue(grid.IsValid(in next));
                        Assert.AreNotEqual(zone, next);
                        Assert.IsFalse(zone.Overlaps(in next));
                        // The middle of the common edge touches both.
                        Vector3 edge = grid.Direction(in zone, .5f + u * .5f, .5f + v * .5f) * radius;
                        Assert.Less(grid.Distance(in zone, edge), .01f, $"{zone} → {next}");
                        Assert.Less(grid.Distance(in next, edge), width * .01f + .01f, $"{zone} → {next}: gap");
                    }
                }
        }

        [Test]
        public void SidewaysDistanceIgnoresTheDepthOfTheShaft()
        {
            var grid = Planet();
            var zone = grid.ZoneAt(new Vector3(12, 338, -20), 2);
            Vector3 middle = grid.Centre(in zone);
            Assert.AreEqual(0, grid.Distance(in zone, middle * 338), 1e-3f);
            Assert.AreEqual(0, grid.Distance(in zone, middle * 250), 1e-3f, "deep in the shaft");
            float half = grid.Width(in zone, 338) * .5f;
            Vector3 side = Vector3.Cross(middle, Mathf.Abs(middle.x) > .5f ? Vector3.up : Vector3.right).normalized;
            float aside = grid.Distance(in zone, (middle * 338 + side * 20).normalized * 338);
            Assert.That(aside, Is.InRange(20 - half * 1.6f, 20 - half * .8f), "measured from the edge, not the middle");
            Assert.IsTrue(float.IsPositiveInfinity(grid.Distance(in zone, -middle * 338)), "far side of the planet");
        }

        [Test]
        public void PointsArePulledInsideTheTile()
        {
            var grid = Planet();
            foreach (var zone in new[] { grid.ZoneAt(new Vector3(5, 339, 3), 8), grid.ZoneAt(new Vector3(200, 190, -195), 16) })
            {
                Vector3 middle = grid.Centre(in zone) * 330;
                Assert.Less(Vector3.Distance(middle, grid.Inside(in zone, middle, .2f)), .01f, "a point inside stays");
                for (int i = 0; i < 8; i++)
                {
                    Vector3 outside = grid.Direction(in zone, .5f + Mathf.Cos(i * .785f) * 1.3f, .5f + Mathf.Sin(i * .785f) * 1.3f) * 330;
                    Vector3 inside = grid.Inside(in zone, outside, .1f);
                    Assert.AreEqual(330, inside.magnitude, .01f);
                    Assert.Less(grid.Distance(in zone, inside), 1e-3f);
                    Assert.AreEqual(zone, grid.ZoneIn(zone.Band, inside, zone.Side));
                }
                Assert.AreEqual(zone, grid.ZoneIn(zone.Band, grid.Inside(in zone, -middle, .1f), zone.Side), "far side: the middle");
            }
        }

        // ------------------------------------------------------------------ reservations

        [Test]
        public void ReservedZonesNeverShareACell()
        {
            var grid = Planet();
            var ledger = new ZoneLedger();
            object giant = new object(), sweeper = new object(), precision = new object();
            var wide = grid.ZoneAt(new Vector3(10, 339, 10), 16);
            Assert.IsTrue(ledger.TryReserve(giant, in wide));
            // Any smaller tile inside it is taken, the tile next to it is free.
            foreach (int side in new[] { 2, 4, 8, 16 })
            {
                Assert.IsTrue(ledger.Taken(grid.ZoneIn(2, grid.Direction(in wide, .1f, .9f), side)), $"×{side} inside");
                Assert.IsFalse(ledger.Taken(grid.ZoneIn(2, grid.Direction(in wide, 1.02f, .5f), side)), $"×{side} next to it");
            }
            Assert.IsFalse(ledger.TryReserve(sweeper, grid.ZoneIn(2, grid.Centre(in wide), 8)));
            Assert.AreEqual(1, ledger.Count);
            Assert.IsFalse(ledger.Taken(in wide, giant), "the own zone does not count");
            Assert.IsTrue(ledger.TryReserve(precision, grid.Below(in wide)), "another depth is free");
            var next = grid.Neighbour(in wide, 1, 0);
            Assert.IsTrue(ledger.TryReserve(giant, in next), "moving takes the new zone and frees the old one");
            Assert.AreEqual(2, ledger.Count);
            Assert.IsFalse(ledger.Taken(in wide));
            Assert.AreEqual(next, ledger.ZoneOf(giant));

            int revision = ledger.Revision;
            ledger.Track(giant, in next, true);
            Assert.AreEqual(revision, ledger.Revision, "following an unchanged robot changes nothing");
            ledger.Track(giant, in next, false);
            Assert.IsFalse(ledger.IsReserved(giant), "finished robots free their zone");
            Assert.IsFalse(ledger.Release(giant));
        }

        [Test]
        public void TheLastOfFourRobotsGoesOnBelow()
        {
            var grid = Planet();
            var ledger = new ZoneLedger();
            var first = grid.ZoneAt(new Vector3(10, 339, 10), 2);
            var below = grid.Below(in first);
            var siblings = new List<RobotZone>();
            foreach (var zone in AllFields(grid, 2, 2)) if (grid.Below(in zone) == below) siblings.Add(zone);
            Assert.AreEqual(4, siblings.Count);
            var robots = new[] { new object(), new object(), new object(), new object() };
            for (int i = 0; i < 4; i++) Assert.IsTrue(ledger.TryReserve(robots[i], siblings[i]));
            for (int i = 0; i < 3; i++)
            {
                Assert.IsFalse(ledger.MayDescend(robots[i], in below), $"robot {i}: others still dig above");
                ledger.Release(robots[i]);
            }
            Assert.IsTrue(ledger.MayDescend(robots[3], in below), "the last one continues");
            ledger.Reserve(robots[3], in below);
            // A robot placed above later meets the one that works below.
            Assert.IsTrue(ledger.TryReserve(robots[0], siblings[0]));
            Assert.IsFalse(ledger.MayDescend(robots[0], in below));
        }

        // ------------------------------------------------------------------ snapping

        [Test]
        public void TheAimedZoneHoldsUntilTheAimLeavesItClearly()
        {
            var grid = Planet();
            var ledger = new ZoneLedger();
            var spec = RobotCatalog.Sweeper;
            var zone = ZoneSnap.Under(grid, spec, new Vector3(15, 338, 8), 8);
            Vector3 Aim(float u) => grid.Direction(in zone, u, .5f) * 338;
            Assert.AreEqual(zone, ZoneSnap.Choose(grid, spec, ledger, default, Aim(.97f), Vector3.right, 8, null));
            Assert.AreEqual(zone, ZoneSnap.Choose(grid, spec, ledger, in zone, Aim(1.1f), Vector3.right, 8, null), "a little outside: held");
            var next = grid.Neighbour(in zone, 1, 0);
            Assert.AreEqual(next, ZoneSnap.Choose(grid, spec, ledger, in zone, Aim(1.2f), Vector3.right, 8, null), "clearly outside: next");
            Assert.AreEqual(next, ZoneSnap.Choose(grid, spec, ledger, in next, Aim(.9f), Vector3.right, 8, null), "and that one holds too");
            Assert.AreNotEqual(8, ZoneSnap.Choose(grid, spec, ledger, in zone, Aim(.5f), Vector3.right, 4, null).Side, "another size starts anew");
        }

        [Test]
        public void AimingAtATakenZoneJumpsFlushToTheFreeNeighbour()
        {
            var grid = Planet();
            var ledger = new ZoneLedger();
            var spec = RobotCatalog.Precision;
            var robot = new object();
            var taken = ZoneSnap.Under(grid, spec, new Vector3(15, 338, 8), 2);
            ledger.Reserve(robot, in taken);
            Vector3 middle = grid.Centre(in taken) * 338;
            for (int i = 0; i < 4; i++)
            {
                int u = i == 0 ? 1 : i == 1 ? -1 : 0, v = i == 2 ? 1 : i == 3 ? -1 : 0;
                var wanted = grid.Neighbour(in taken, u, v);
                // Aiming at the edge decides, at the middle the view direction does.
                Assert.AreEqual(wanted, ZoneSnap.Choose(grid, spec, ledger, default,
                    grid.Direction(in taken, .5f + u * .45f, .5f + v * .45f) * 338, Vector3.zero, 2, null));
                Vector3 view = (grid.Centre(in wanted) - grid.Centre(in taken)).normalized;
                Assert.AreEqual(wanted, ZoneSnap.Choose(grid, spec, ledger, in taken, middle, view, 2, null), "the next robot goes ahead");
            }
            Assert.AreEqual(taken, ZoneSnap.Choose(grid, spec, ledger, default, middle, Vector3.right, 2, robot), "moving: the own zone is free");

            // Without a free neighbour in reach the taken zone stays and the placement check refuses it.
            for (int u = -1; u <= 1; u++)
            for (int v = -1; v <= 1; v++)
                if (u != 0 || v != 0) ledger.Reserve(new object(), grid.Neighbour(in taken, u, v));
            Assert.AreEqual(taken, ZoneSnap.Choose(grid, spec, ledger, default, middle, Vector3.right, 2, null));
        }

        [Test]
        public void ANewZoneNeverBeginsInTheLastHalfShellAboveABorder()
        {
            var grid = Planet();
            var spec = RobotCatalog.Giant;
            Assert.AreEqual(2, ZoneSnap.Under(grid, spec, Vector3.up * 247, 16).Band);
            Assert.AreEqual(1, ZoneSnap.Under(grid, spec, Vector3.up * 245, 16).Band, "1 m of rock above the border: the zone below");
            Assert.AreEqual(0, ZoneSnap.Under(grid, spec, Vector3.up * 64, 16).Band);
            Assert.IsFalse(ZoneSnap.Under(grid, spec, Vector3.up * 62, 16).Valid, "core shell");
        }

        [Test]
        public void TheRobotStandsAtTheAimButNotOnTheEdge()
        {
            var grid = Planet();
            foreach (var spec in new[] { RobotCatalog.Precision, RobotCatalog.Sweeper, RobotCatalog.Giant })
            {
                var zone = ZoneSnap.Under(grid, spec, new Vector3(15, 338, 8), spec.DefaultSide);
                Vector3 middle = grid.Centre(in zone) * 338;
                Assert.Less(Vector3.Distance(middle, ZoneSnap.Stand(grid, spec, in zone, middle)), .01f);
                Vector3 stand = ZoneSnap.Stand(grid, spec, in zone, grid.Direction(in zone, 1.3f, .5f) * 338);
                Assert.AreEqual(zone, grid.ZoneIn(zone.Band, stand, zone.Side));
                float body = Mathf.Max(spec.BodySize.x, spec.BodySize.z) * .5f, half = grid.Width(in zone, 338) * .5f;
                Assert.LessOrEqual(Vector3.Distance(stand, middle), half * 1.2f - Mathf.Min(body, half * .5f) + .2f, spec.Class.ToString());
            }
        }
    }
}
