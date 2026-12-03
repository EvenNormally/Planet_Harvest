using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using PlanetHarvest.Player;
using PlanetHarvest.Progression;
using PlanetHarvest.UI;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// The six stage mechanics that were only flags before (Plan 3.3): plasma lash arc strike, gravity grapple multi grab,
    /// phase splitter profile choice, nanite swarm vein bridge, residue scanner material filter and three marks with the
    /// remaining amount. Pure rules on the analytic test sphere, the small procedural planet and synthetic scanner fields.
    /// </summary>
    public class HandToolMechanicsTests
    {
        private const long Unit = HarvestInventory.CubicMetre;
        private const int MoonRadius = 30;

        private static List<Vector3Int> Run(IExcavation job, VoxelData terrain)
        {
            var all = new List<Vector3Int>();
            var step = new List<Vector3Int>();
            for (int guard = 0; job.Running && guard < 200000; guard++)
            {
                job.Tick(float.PositiveInfinity);
                step.Clear();
                job.Step(terrain, 97, step);
                all.AddRange(step);
            }
            Assert.IsFalse(job.Running, "The job ends.");
            return all;
        }

        private static List<Vector3Int> RunShapes(ExcavationShape[] shapes, int count, VoxelData terrain, HarvestInventory pack, CellGate gate)
        {
            var mined = new List<Vector3Int>();
            for (int i = 0; i < count; i++) mined.AddRange(Run(new ExcavationJob(shapes[i], pack, gate), terrain));
            return mined;
        }

        // ------------------------------------------------------------------ plasma lash 3: arc strike

        [Test]
        public void ArcStrikeCutsAlongThePathAndNothingBeside()
        {
            const int level = 3;
            Assert.IsTrue(HandToolCatalog.Has(MiningTool.PlasmaLash, 3, ToolFeature.ArcStrike));
            Assert.IsFalse(HandToolCatalog.Has(MiningTool.PlasmaLash, 2, ToolFeature.ArcStrike));
            // An L inside the stone of the test sphere: 4 m along x, then 4 m along z.
            var a = new Vector3Int(-4, 5, 0);
            var b = new Vector3Int(0, 5, 0);
            var c = new Vector3Int(0, 5, 4);
            var bends = new Vector3Int[AlienToolRules.ShotPoints];
            int count = 0;
            Assert.IsTrue(AlienToolRules.AddArcPoint(level, a, bends, ref count, b));
            var shapes = new ExcavationShape[AlienToolRules.ArcMaxPoints - 1];
            int n = AlienToolRules.ArcShapes(level, a, bends, count, c, Vector3.forward, shapes);
            Assert.AreEqual(2, n, "one segment per leg");

            var terrain = new VoxelData(MoonRadius);
            int before = terrain.SolidCount;
            var pack = new HarvestInventory(1000 * Unit);
            var mined = RunShapes(shapes, n, terrain, pack, CellGate.Unrestricted(null));
            var expected = new HashSet<Vector3Int>();
            for (int x = -4; x <= 0; x++) expected.Add(new Vector3Int(x, 5, 0));
            for (int z = 0; z <= 4; z++) expected.Add(new Vector3Int(0, 5, z));
            CollectionAssert.AreEquivalent(expected, mined, "exactly the cells on the path (radius 0.6)");
            Assert.AreEqual(mined.Count, mined.Distinct().Count(), "the shared corner is booked once");
            Assert.AreEqual(mined.Count * Unit, pack.Amount);
            Assert.AreEqual(before - mined.Count, terrain.SolidCount);

            // The straight trench from the press to the release would cut the diagonal; the arc leaves it standing.
            var diagonal = new Vector3Int(-2, 5, 2);
            Assert.IsTrue(AlienToolRules.SweepShape(level, AlienToolRules.Centre(a), AlienToolRules.Centre(c), Vector3.forward)
                .Contains(diagonal));
            Assert.IsTrue(terrain.IsSolid(diagonal), "nothing beside the path");
            Assert.IsTrue(terrain.IsSolid(new Vector3Int(-1, 5, 1)), "the inner corner stays");
        }

        [Test]
        public void ArcStrikeKeepsSpacingPointCountAndTheStageLength()
        {
            var start = Vector3Int.zero;
            var bends = new Vector3Int[AlienToolRules.ShotPoints];
            int count = 0;
            // Stage 3: 12 m, points at least 12 / 5 = 2.4 m apart.
            Assert.AreEqual(2.4f, AlienToolRules.ArcSpacing(3), 1e-4f);
            Assert.AreEqual(3.2f, AlienToolRules.ArcSpacing(4), 1e-4f);
            Assert.IsFalse(AlienToolRules.AddArcPoint(3, start, bends, ref count, new Vector3Int(2, 0, 0)), "closer than the spacing");
            Assert.AreEqual(0, count);

            // Stage 4 (16 m): at most four bends, the release is the sixth point.
            for (int i = 1; i <= 4; i++)
                Assert.IsTrue(AlienToolRules.AddArcPoint(4, start, bends, ref count, new Vector3Int(4 * i, 0, i % 2)), "bend " + i);
            Assert.IsFalse(AlienToolRules.AddArcPoint(4, start, bends, ref count, new Vector3Int(30, 0, 0)), "a fifth bend");
            Assert.AreEqual(AlienToolRules.ArcMaxPoints - 2, count);

            // Stage 3 (12 m): once the path is 12 m long no bend is added, and the trench ends after exactly 12 m.
            count = 0;
            Assert.IsTrue(AlienToolRules.AddArcPoint(3, start, bends, ref count, new Vector3Int(5, 0, 0)));
            Assert.IsTrue(AlienToolRules.AddArcPoint(3, start, bends, ref count, new Vector3Int(10, 0, 0)));
            Assert.IsTrue(AlienToolRules.AddArcPoint(3, start, bends, ref count, new Vector3Int(15, 0, 0)), "10 m used, still room");
            Assert.IsFalse(AlienToolRules.AddArcPoint(3, start, bends, ref count, new Vector3Int(20, 0, 0)), "15 m used");
            var shapes = new ExcavationShape[AlienToolRules.ArcMaxPoints - 1];
            int n = AlienToolRules.ArcShapes(3, start, bends, count, new Vector3Int(20, 0, 5), Vector3.right, shapes);
            Assert.AreEqual(3, n, "the release lies beyond the length and adds nothing");
            float total = 0;
            for (int i = 0; i < n; i++)
            {
                total += (shapes[i].To - shapes[i].From).magnitude;
                if (i > 0) Assert.Less(Vector3.Distance(shapes[i - 1].To, shapes[i].From), 1e-4f, "the segments join");
                Assert.AreEqual(HandToolCatalog.Stage(MiningTool.PlasmaLash, 3).RadiusNear, shapes[i].Radius, 1e-5f);
            }
            Assert.AreEqual(12f, total, 1e-3f);
            Assert.Less(Vector3.Distance(AlienToolRules.Centre(start) + new Vector3(12, 0, 0), shapes[n - 1].To), 1e-3f,
                "the last segment stops after 12 m");

            // A hostile point list (a guest's packet): too many, too close, far away. Never more than five segments and
            // never longer than the stage.
            var hostile = new Vector3Int[12];
            for (int i = 0; i < hostile.Length; i++) hostile[i] = new Vector3Int(i % 3 == 0 ? 1 : 40 * i, 3 * i, 0);
            n = AlienToolRules.ArcShapes(4, start, hostile, hostile.Length, new Vector3Int(200, 0, 0), Vector3.right, shapes);
            Assert.LessOrEqual(n, AlienToolRules.ArcMaxPoints - 1);
            total = 0;
            for (int i = 0; i < n; i++) total += (shapes[i].To - shapes[i].From).magnitude;
            Assert.LessOrEqual(total, HandToolCatalog.Stage(MiningTool.PlasmaLash, 4).Length + 1e-3f);

            // Without a usable bend the arc is the straight sweep of the lower stages.
            n = AlienToolRules.ArcShapes(3, start, bends, 0, new Vector3Int(6, 0, 0), Vector3.right, shapes);
            Assert.AreEqual(1, n);
            var straight = AlienToolRules.SweepShape(3, AlienToolRules.Centre(start), AlienToolRules.Centre(new Vector3Int(6, 0, 0)), Vector3.right);
            Assert.AreEqual(straight.From, shapes[0].From);
            Assert.AreEqual(straight.To, shapes[0].To);
            Assert.AreEqual(straight.Radius, shapes[0].Radius);
        }

        [Test]
        public void ArcStrikeKeepsTheGate()
        {
            var a = new Vector3Int(-4, 5, 0);
            var b = new Vector3Int(0, 5, 0);
            var c = new Vector3Int(0, 5, 4);
            var bends = new Vector3Int[AlienToolRules.ShotPoints];
            bends[0] = b;
            var shapes = new ExcavationShape[AlienToolRules.ArcMaxPoints - 1];
            int n = AlienToolRules.ArcShapes(3, a, bends, 1, c, Vector3.forward, shapes);
            var terrain = new VoxelData(MoonRadius);
            var pack = new HarvestInventory(1000 * Unit);
            // The corner is protected (a foundation): it stays, the rest of the path is cut.
            var mined = RunShapes(shapes, n, terrain, pack, CellGate.Unrestricted(cell => cell == b));
            Assert.AreEqual(8, mined.Count);
            CollectionAssert.DoesNotContain(mined, b);
            Assert.IsTrue(terrain.IsSolid(b));
            // A full pack ends the cut like every other excavation.
            var small = new HarvestInventory(3 * Unit);
            var full = RunShapes(shapes, n, new VoxelData(MoonRadius), small, CellGate.Unrestricted(null));
            Assert.AreEqual(3, full.Count);
            Assert.AreEqual(3 * Unit, small.Amount);
        }

        // ------------------------------------------------------------------ gravity grapple 3: multi grab

        [Test]
        public void MultiGrabTakesAtMostThreeDistinctTargets()
        {
            Assert.IsTrue(HandToolCatalog.Has(MiningTool.GravityGrapple, 3, ToolFeature.MultiGrab));
            Assert.IsFalse(HandToolCatalog.Has(MiningTool.GravityGrapple, 2, ToolFeature.MultiGrab));
            float spacing = AlienToolRules.GrabSpacing(3);
            Assert.AreEqual(2.8f, spacing, 1e-4f, "one plug diameter at stage 3");
            Assert.AreEqual(4f, AlienToolRules.GrabSpacing(4), 1e-4f);

            var marks = new Vector3Int[AlienToolRules.ShotPoints];
            int count = 0;
            Assert.IsTrue(AlienToolRules.AddGrabTarget(marks, ref count, Vector3Int.zero, spacing));
            Assert.IsFalse(AlienToolRules.AddGrabTarget(marks, ref count, Vector3Int.zero, spacing), "never the same cell twice");
            Assert.IsFalse(AlienToolRules.AddGrabTarget(marks, ref count, new Vector3Int(2, 0, 0), spacing), "closer than one plug");
            Assert.IsTrue(AlienToolRules.AddGrabTarget(marks, ref count, new Vector3Int(3, 0, 0), spacing));
            Assert.IsTrue(AlienToolRules.AddGrabTarget(marks, ref count, new Vector3Int(0, 3, 0), spacing));
            Assert.IsFalse(AlienToolRules.AddGrabTarget(marks, ref count, new Vector3Int(0, 0, 9), spacing), "three at most");
            Assert.AreEqual(AlienToolRules.MaxGrabTargets, count);

            var result = new Vector3Int[AlienToolRules.MaxGrabTargets];
            var release = new Vector3Int(0, 0, 9);
            int n = AlienToolRules.GrabTargets(3, release, marks, count, result);
            CollectionAssert.AreEqual(marks.Take(3), result.Take(n), "three marks: the release adds nothing");
            n = AlienToolRules.GrabTargets(3, release, marks, 2, result);
            CollectionAssert.AreEqual(new[] { marks[0], marks[1], release }, result.Take(n), "two marks and the release");
            n = AlienToolRules.GrabTargets(3, marks[0], marks, 2, result);
            Assert.AreEqual(2, n, "released on a mark: no plug twice");
            n = AlienToolRules.GrabTargets(2, release, marks, 3, result);
            CollectionAssert.AreEqual(new[] { release }, result.Take(n), "below stage 3 only the released aim");
            // A guest sending the same cell four times gets one plug for it.
            var spam = new[] { marks[1], marks[1], marks[1], marks[1] };
            n = AlienToolRules.GrabTargets(3, release, spam, spam.Length, result);
            CollectionAssert.AreEqual(new[] { marks[1], release }, result.Take(n));
            for (int i = 0; i < n; i++)
            for (int j = i + 1; j < n; j++)
                Assert.GreaterOrEqual((AlienToolRules.Centre(result[i]) - AlienToolRules.Centre(result[j])).magnitude, spacing);
        }

        [Test]
        public void MultiGrabPlugsAreBookedOnce()
        {
            var terrain = new VoxelData(MoonRadius);
            var targets = new[] { new Vector3Int(0, 10, 0), new Vector3Int(4, 10, 0), new Vector3Int(0, 10, 4) };
            var shapes = new ExcavationShape[targets.Length];
            for (int i = 0; i < targets.Length; i++)
                shapes[i] = AlienToolRules.Shape(MiningTool.GravityGrapple, 3, AlienToolRules.Centre(targets[i]), Vector3.down);
            int before = terrain.SolidCount;
            var pack = new HarvestInventory(10000 * Unit);
            var mined = RunShapes(shapes, shapes.Length, terrain, pack, CellGate.Unrestricted(null));
            foreach (var target in targets) CollectionAssert.Contains(mined, target, "every plug lifts its aimed cell");
            Assert.AreEqual(mined.Count, mined.Distinct().Count());
            Assert.AreEqual(mined.Count * Unit, pack.Amount);
            Assert.AreEqual(before - mined.Count, terrain.SolidCount);
            TestContext.WriteLine($"three plugs at stage 3: {mined.Count} m³");
        }

        // ------------------------------------------------------------------ phase splitter 2: profile choice

        [Test]
        public void PhaseSplitterProfilesHaveTheirShapes()
        {
            Assert.AreEqual(1, HandToolCatalog.Options(MiningTool.PhaseSplitter, 1));
            for (int stage = 2; stage <= HandToolCatalog.MaxStage; stage++)
                Assert.AreEqual(3, HandToolCatalog.Options(MiningTool.PhaseSplitter, stage), "stage " + stage);
            for (int option = 0; option < 3; option++)
            {
                string key = HandToolCatalog.OptionKey(MiningTool.PhaseSplitter, 2, option);
                Assert.AreNotEqual(key, Localization.Text(key), key + " has a text");
            }

            var contactCell = new Vector3Int(0, 15, 0);
            var contact = AlienToolRules.Centre(contactCell);
            var plain = AlienToolRules.Shape(MiningTool.PhaseSplitter, 2, contact, Vector3.right, -1);
            var round = AlienToolRules.TunnelShape(2, contact, Vector3.right, -1, AlienToolRules.TunnelRound);
            Assert.AreEqual(plain.From, round.From);
            Assert.AreEqual(plain.To, round.To);
            Assert.AreEqual(plain.Radius, round.Radius);
            Assert.IsFalse(round.Square);

            var square = AlienToolRules.TunnelShape(2, contact, Vector3.right, -1, AlienToolRules.TunnelSquare);
            Assert.IsTrue(square.Square);
            Assert.AreEqual(plain.From, square.From, "same axis and length");
            Assert.AreEqual(plain.To, square.To);
            // A cross-section 3 m into the tunnel: the round tube (r 1.4) holds 5 cells, the square one 3 × 3.
            int roundCells = 0, squareCells = 0;
            for (int dy = -3; dy <= 3; dy++)
            for (int dz = -3; dz <= 3; dz++)
            {
                var cell = new Vector3Int(3, contactCell.y + dy, dz);
                if (round.Contains(cell)) roundCells++;
                if (square.Contains(cell)) squareCells++;
            }
            Assert.AreEqual(5, roundCells);
            Assert.AreEqual(9, squareCells);
            Assert.IsTrue(square.Contains(new Vector3Int(3, 16, 1)), "the square keeps its corners");
            Assert.IsFalse(round.Contains(new Vector3Int(3, 16, 1)));
            // Flat ends: right behind the start the round cap reaches, the box does not.
            Assert.IsTrue(round.Contains(new Vector3Int(-1, 15, 0)));
            Assert.IsFalse(square.Contains(new Vector3Int(-1, 15, 0)));

            // The excavation of the box reaches its corners (its bounding box covers them) and books every cell once.
            var terrain = new VoxelData(MoonRadius);
            var pack = new HarvestInventory(100000 * Unit);
            var mined = Run(new ExcavationJob(square, pack, CellGate.Unrestricted(null)), terrain);
            int inside = 0;
            var fresh = new VoxelData(MoonRadius);
            for (int x = square.Min.x - 3; x <= square.Max.x + 3; x++)
            for (int y = square.Min.y - 3; y <= square.Max.y + 3; y++)
            for (int z = square.Min.z - 3; z <= square.Max.z + 3; z++)
            {
                var cell = new Vector3Int(x, y, z);
                if (square.Contains(cell) && fresh.IsSolid(cell)) inside++;
            }
            Assert.AreEqual(inside, mined.Count);
            Assert.AreEqual(mined.Count, mined.Distinct().Count());
            Assert.AreEqual(mined.Count * Unit, pack.Amount);
        }

        [Test]
        public void RampProfileSlopesTwentyDegreesAgainstTheRadialHorizontal()
        {
            // At the "equator" (+X) local up is +X: world Y is sideways here, the ramp must not care.
            var contact = AlienToolRules.Centre(new Vector3Int(20, 0, 0));
            Vector3 up = contact.normalized;
            foreach (var (view, rising) in new[] { (new Vector3(.3f, 1, .2f), true), (new Vector3(.4f, -.2f, 1), true),
                         (new Vector3(-.5f, .3f, -1), false), (new Vector3(-.05f, 0, 1), false) })
            {
                var shape = AlienToolRules.TunnelShape(2, contact, view, -1, AlienToolRules.TunnelRamp);
                Vector3 axis = (shape.To - shape.From).normalized;
                Vector3 level = Vector3.ProjectOnPlane(axis, up);
                Assert.AreEqual(AlienToolRules.RampDegrees, Vector3.Angle(axis, level), .05f, view.ToString());
                Assert.AreEqual(rising, Vector3.Dot(axis, up) > 0, view + " rises with the view");
                Assert.Greater(Vector3.Dot(level.normalized, Vector3.ProjectOnPlane(view, up).normalized), .999f, "heading of the view");
                Assert.IsFalse(shape.Square);
            }
            // Straight down there is no heading: the tube follows the view.
            var down = AlienToolRules.TunnelShape(2, contact, -up, -1, AlienToolRules.TunnelRamp);
            Assert.Greater(Vector3.Dot((down.To - down.From).normalized, -up), .9999f);
        }

        // ------------------------------------------------------------------ nanite swarm 2: vein bridge

        [Test]
        public void VeinBridgeRuleJumpsOnlyOneForeignSolidCell()
        {
            Assert.IsTrue(HandToolCatalog.Has(MiningTool.NaniteSwarm, 2, ToolFeature.VeinBridge));
            Assert.IsFalse(HandToolCatalog.Has(MiningTool.NaniteSwarm, 1, ToolFeature.VeinBridge));
            var stone = MaterialId.Stone;
            Assert.IsTrue(VeinJob.CanBridge(stone, MaterialId.Soil, Access.Allowed, stone));
            Assert.IsTrue(VeinJob.CanBridge(stone, MaterialId.CopperOre, Access.TooHard, stone), "a hard gap stays but is jumped");
            Assert.IsFalse(VeinJob.CanBridge(stone, MaterialId.Soil, Access.Allowed, MaterialId.Soil),
                "a second foreign cell behind the first ends the bridge (no jump over two)");
            Assert.IsFalse(VeinJob.CanBridge(stone, MaterialId.Soil, Access.Allowed, MaterialId.None), "nothing to eat behind");
            Assert.IsFalse(VeinJob.CanBridge(stone, MaterialId.None, Access.Air, stone), "air is no foreign material");
            Assert.IsFalse(VeinJob.CanBridge(stone, stone, Access.Allowed, stone), "its own material is no gap");
            Assert.IsFalse(VeinJob.CanBridge(stone, MaterialId.Soil, Access.Protected, stone), "never over a protected cell");
            Assert.IsFalse(VeinJob.CanBridge(stone, MaterialId.Soil, Access.Sealed, stone));
            Assert.IsFalse(VeinJob.CanBridge(stone, MaterialId.PlanetHeart, Access.Allowed, stone), "never over the heart");
        }

        /// <summary>A vein cell with exactly <paramref name="gap"/> solid foreign cells and then the vein material again
        /// along one axis, on the small procedural planet (the test sphere has no such layering).</summary>
        private static bool FindGap(VoxelData terrain, int gap, out Vector3Int start, out Vector3Int face)
        {
            var faces = new[] { Vector3Int.right, Vector3Int.up, new Vector3Int(0, 0, 1) };
            for (int x = -24; x <= 24; x++)
            for (int z = -24; z <= 24; z++)
            for (int y = 60; y >= 15; y--)
            {
                var cell = new Vector3Int(x, y, z);
                var vein = terrain.MaterialAt(cell);
                if (vein == MaterialId.None || vein == MaterialId.PlanetHeart) continue;
                foreach (var f in faces)
                {
                    bool foreign = true;
                    for (int k = 1; k <= gap && foreign; k++)
                    {
                        var m = terrain.MaterialAt(cell + f * k);
                        foreign = m != MaterialId.None && m != vein && m != MaterialId.PlanetHeart;
                    }
                    if (!foreign || terrain.MaterialAt(cell + f * (gap + 1)) != vein) continue;
                    start = cell;
                    face = f;
                    return true;
                }
            }
            start = face = default;
            return false;
        }

        /// <summary>Swarm from <paramref name="start"/> where only the line start … start + face × (gap + 1) is unprotected.</summary>
        private static List<Vector3Int> Swarm(VoxelData terrain, Vector3Int start, Vector3Int face, int gap, bool bridge, HarvestInventory pack)
        {
            var open = new HashSet<Vector3Int>();
            for (int k = 0; k <= gap + 1; k++) open.Add(start + face * k);
            var gate = CellGate.Unrestricted(cell => !open.Contains(cell));
            var job = new VeinJob(start, terrain.MaterialAt(start), pack, 100, 1000, gate, bridge);
            Assert.AreEqual(bridge, job.Bridges);
            return Run(job, terrain);
        }

        [Test]
        public void VeinBridgeJumpsOverOneForeignCell()
        {
            var terrain = new VoxelData(new EarthPlanetField(7219, 48, 10), 16);
            if (!FindGap(terrain, 1, out var start, out var face))
                Assert.Inconclusive("No vein – foreign cell – vein line in the searched part of the small planet.");
            var gapCell = start + face;
            var behind = start + face * 2;
            var vein = terrain.MaterialAt(start);
            TestContext.WriteLine($"{vein} at {start}, {terrain.MaterialAt(gapCell)} between");

            var without = new HarvestInventory(100 * Unit);
            CollectionAssert.AreEqual(new[] { start }, Swarm(terrain, start, face, 1, false, without), "stage 1 stops at the foreign cell");

            var fresh = new VoxelData(new EarthPlanetField(7219, 48, 10), 16);
            var pack = new HarvestInventory(100 * Unit);
            var mined = Swarm(fresh, start, face, 1, true, pack);
            CollectionAssert.AreEquivalent(new[] { start, behind }, mined, "the bridge reaches the vein behind the gap");
            Assert.IsTrue(fresh.IsSolid(gapCell), "the skipped cell stays");
            Assert.AreEqual(2 * Unit, pack.AmountOf(vein), "only the vein material, each cell once");
            Assert.AreEqual(2 * Unit, pack.Amount);
        }

        [Test]
        public void VeinBridgeNeverJumpsTwoCells()
        {
            var terrain = new VoxelData(new EarthPlanetField(7219, 48, 10), 16);
            int gap = 2;
            if (!FindGap(terrain, gap, out var start, out var face))
            {
                // Copper pockets give gaps of three; the rule is the same (the cell behind the first gap cell is foreign).
                gap = 3;
                if (!FindGap(terrain, gap, out start, out face))
                    Assert.Inconclusive("No vein line with a gap of two or three cells in the searched part of the small planet.");
            }
            TestContext.WriteLine($"gap of {gap} after {terrain.MaterialAt(start)} at {start}");
            var pack = new HarvestInventory(100 * Unit);
            var mined = Swarm(terrain, start, face, gap, true, pack);
            CollectionAssert.AreEqual(new[] { start }, mined, "no bridge over more than one cell");
            Assert.IsTrue(terrain.IsSolid(start + face * (gap + 1)), "the vein behind the long gap stays");
            Assert.AreEqual(Unit, pack.Amount);
        }

        // ------------------------------------------------------------------ residue scanner 1 and 3: filter and marks

        /// <summary>Synthetic scanner field: single cells placed by the test, optionally inside a stone ball.</summary>
        private sealed class Field : IOreSource
        {
            private readonly float ball;
            public readonly Dictionary<Vector3Int, MaterialId> Cells = new Dictionary<Vector3Int, MaterialId>();

            public Field(float ball = 0) => this.ball = ball;

            public MaterialId MaterialAt(Vector3Int cell)
            {
                if (Cells.TryGetValue(cell, out var material)) return material;
                return ball > 0 && new Vector3(cell.x + .5f, cell.y + .5f, cell.z + .5f).magnitude <= ball ? MaterialId.Stone : MaterialId.None;
            }
        }

        private static void Finish(ResidueSearch search, Field field)
        {
            for (int guard = 0; search.Running && guard < 100000; guard++) search.Step(field, 4096);
            Assert.IsFalse(search.Running, "the search ends");
        }

        [Test]
        public void ScannerFilterCyclesEveryTerrainMaterialButTheHeart()
        {
            var seen = new List<MaterialId>();
            var filter = MaterialId.None;
            for (int i = 0; i < ResidueScanner.FilterCount; i++)
            {
                filter = ResidueScanner.NextFilter(filter);
                seen.Add(filter);
            }
            Assert.AreEqual(MaterialId.None, filter, "R comes back to everything");
            Assert.AreEqual(seen.Count, seen.Distinct().Count());
            foreach (MaterialId id in System.Enum.GetValues(typeof(MaterialId)))
                if (id != MaterialId.None) Assert.AreEqual(id.IsTerrain(), seen.Contains(id), id.ToString());
            CollectionAssert.DoesNotContain(seen, MaterialId.PlanetHeart);
            Assert.AreEqual(MaterialId.None, ResidueScanner.NextFilter(MaterialId.PlanetHeart), "unknown values start over");
            Assert.IsFalse(ResidueScanner.Matches(MaterialId.PlanetHeart, MaterialId.None));
            Assert.IsFalse(ResidueScanner.Matches(MaterialId.None, MaterialId.None));
            Assert.IsTrue(ResidueScanner.Matches(MaterialId.Gold, MaterialId.None));
            Assert.IsFalse(ResidueScanner.Matches(MaterialId.Stone, MaterialId.Gold));
            Assert.AreEqual(1, ResidueScanner.FilterLevel);
            Assert.AreEqual(3, ResidueScanner.MarkerLevel);
            Assert.AreNotEqual("scanner.filter", Localization.Text("scanner.filter"));
            StringAssert.DoesNotContain("Vorbereitung", Localization.Text("scanner.stage1"));
            StringAssert.DoesNotContain("Vorbereitung", Localization.Text("scanner.stage3"));
        }

        [Test]
        public void FilteredScanFindsOnlyTheChosenMaterial()
        {
            var field = new Field();
            field.Cells[new Vector3Int(1, 0, 0)] = MaterialId.Stone;
            field.Cells[new Vector3Int(0, 0, 3)] = MaterialId.PlanetHeart;
            field.Cells[new Vector3Int(10, 0, 0)] = MaterialId.Gold;
            field.Cells[new Vector3Int(0, 20, 0)] = MaterialId.Gold;
            var search = new ResidueSearch();

            search.Begin(Vector3Int.zero, 30, MaterialId.Gold, 1, false);
            Finish(search, field);
            Assert.AreEqual(1, search.Count);
            Assert.AreEqual(MaterialId.Gold, search.Material(0));
            Assert.AreEqual(new Vector3Int(10, 0, 0), search.Cell(0), "the nearest gold, not the nearer stone");
            Assert.AreEqual(10f, search.Distance(0), 1e-4f);
            Assert.AreEqual(0, search.Rest(0), "no remaining amount below stage 3");

            search.Begin(Vector3Int.zero, 30, MaterialId.None, 1, false);
            Finish(search, field);
            Assert.AreEqual(new Vector3Int(1, 0, 0), search.Cell(0), "without a filter: the nearest solid cell (never the heart)");

            search.Begin(Vector3Int.zero, 12, MaterialId.Titanium, 1, false);
            Finish(search, field);
            Assert.AreEqual(0, search.Count);
            Assert.AreEqual(12, search.Searched, "searched the whole radius");
            Assert.IsFalse(search.Exhausted);
        }

        [Test]
        public void ThreeMarksAreDistinctSortedByDistanceAndCarryTheirRest()
        {
            var field = new Field();
            // Vein A: five gold cells in a row plus one touching it (6 m³), all within the spacing of its nearest cell.
            for (int x = 10; x <= 14; x++) field.Cells[new Vector3Int(x, 0, 0)] = MaterialId.Gold;
            field.Cells[new Vector3Int(11, 1, 0)] = MaterialId.Gold;
            // Vein B: two cells; C: one cell; D: beyond the radius.
            field.Cells[new Vector3Int(0, 20, 0)] = MaterialId.Gold;
            field.Cells[new Vector3Int(0, 21, 0)] = MaterialId.Gold;
            field.Cells[new Vector3Int(0, 0, -25)] = MaterialId.Gold;
            field.Cells[new Vector3Int(0, 0, 40)] = MaterialId.Gold;
            field.Cells[new Vector3Int(5, 0, 0)] = MaterialId.Stone;
            var search = new ResidueSearch();
            search.Begin(Vector3Int.zero, 30, MaterialId.Gold, ResidueSearch.MaxMarkers, true);
            Finish(search, field);
            Assert.AreEqual(3, search.Count);
            CollectionAssert.AreEqual(new[] { new Vector3Int(10, 0, 0), new Vector3Int(0, 20, 0), new Vector3Int(0, 0, -25) },
                new[] { search.Cell(0), search.Cell(1), search.Cell(2) }, "nearest first, one mark per spot");
            CollectionAssert.AreEqual(new[] { 6, 2, 1 }, new[] { search.Rest(0), search.Rest(1), search.Rest(2) }, "connected gold cells");
            for (int i = 0; i < 3; i++)
            {
                Assert.AreEqual(MaterialId.Gold, search.Material(i));
                if (i > 0) Assert.GreaterOrEqual(search.Distance(i), search.Distance(i - 1));
                for (int j = i + 1; j < 3; j++)
                    Assert.GreaterOrEqual((search.Cell(i) - search.Cell(j)).magnitude, ResidueSearch.MarkerSpacing);
            }

            // Without a filter in a stone ball: three different spots, sorted, the rest capped.
            var ball = new Field(20);
            search.Begin(new Vector3Int(0, 26, 0), 40, MaterialId.None, ResidueSearch.MaxMarkers, true);
            Finish(search, ball);
            Assert.AreEqual(3, search.Count);
            for (int i = 0; i < 3; i++)
            {
                Assert.AreEqual(MaterialId.Stone, search.Material(i));
                Assert.AreEqual(ResidueSearch.RestCap, search.Rest(i), "counted up to the cap");
                if (i > 0) Assert.GreaterOrEqual(search.Distance(i), search.Distance(i - 1));
                for (int j = i + 1; j < 3; j++)
                    Assert.GreaterOrEqual((search.Cell(i) - search.Cell(j)).magnitude, ResidueSearch.MarkerSpacing);
            }
            // The first mark is exactly the old single scan's find.
            var sphere = new VoxelData(20);
            Assert.IsTrue(ResidueScanner.TryFindNearest(sphere, new Vector3Int(0, 26, 0), 40, out var nearest, out _));
            Assert.AreEqual((nearest - new Vector3Int(0, 26, 0)).magnitude, search.Distance(0), 1e-4f);
        }
    }
}
