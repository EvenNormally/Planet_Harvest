using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using PlanetHarvest.Machines;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Robots on test fields (Plan 5, T05 pure part): chosen work areas are cleared completely and only inside, the
    /// material filter, the clearing times of field B without a chain, rest left for hardness, saves with size and filter,
    /// and that removal and moving keep every cubic metre.
    /// </summary>
    public class RobotFieldTests
    {
        private const long Unit = HarvestInventory.CubicMetre;
        private const float Tick = .05f;

        private static void Drain(HarvestInventory hopper, HarvestInventory sink)
        {
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++) hopper.TransferTo(sink, (MaterialId)m);
        }

        /// <summary>Ticks a stroke robot (jobs run to the end at once) until it finishes; the sink takes its load every tick.</summary>
        private static float RunStrokeRobot(GiantRobot robot, VoxelData terrain, HarvestInventory sink, float limit = 3600)
        {
            var mined = new List<Vector3Int>();
            float seconds = 0;
            while (robot.State != RobotState.Finished && seconds < limit)
            {
                robot.Advance(Tick, job =>
                {
                    while (job.Running) job.Step(terrain, int.MaxValue, mined);
                    return true;
                });
                seconds += Tick;
                if (sink != null) Drain(robot.Hopper, sink);
            }
            return seconds;
        }

        /// <summary>Ticks a precision robot until it finishes; the sink takes its load every tick (a chain without limit).</summary>
        private static float RunDrill(DrillRobot robot, DrillRobot.Cutter cut, HarvestInventory sink, float limit = 3600)
        {
            float seconds = 0;
            while (robot.State != RobotState.Finished && seconds < limit)
            {
                robot.Advance(Tick, cut);
                seconds += Tick;
                if (sink != null) Drain(robot.Hopper, sink);
            }
            return seconds;
        }

        private static DrillRobot PrecisionRobot() => new DrillRobot(RobotCatalog.Precision.HopperCubicMetres, 3, null)
        {
            StrokeCells = 12
        };

        private static void AssertClearedExactly(RobotWorkArea area, VoxelData terrain, List<Vector3Int> expected, string what)
        {
            Assert.AreEqual(expected.Count, terrain.RemovedCount, $"{what}: every cell once, nothing else");
            foreach (var cell in expected) Assert.IsFalse(terrain.IsSolid(cell), $"{what}: {cell} left standing");
            foreach (var cell in terrain.Removed) Assert.IsTrue(area.Contains(cell), $"{what}: {cell} outside the work area");
        }

        [Test]
        public void ChosenAreasAreClearedCompletelyAndOnlyInside()
        {
            foreach (var (w, l, d) in new[] { (4, 4, 2), (8, 8, 8), (6, 4, 4) })
            {
                // Deep inside a solid sphere: every cell of the box is stone, including the two layers above the stand.
                var centre = new Vector3Int(0, 150, 0);
                var area = new RobotWorkArea(centre, w, l, d);
                var expected = new List<Vector3Int>();
                area.Cells(expected);
                Assert.AreEqual(w * l * (d + 2), expected.Count, $"{w}×{l}×{d}: exact box");
                Assert.AreEqual(expected.Count, area.PatchCellCount, "every cell belongs to exactly one contact");

                var terrain = new VoxelData(200);
                var robot = PrecisionRobot();
                var cutter = new PrecisionCutter(robot, terrain);
                robot.Place(area);
                robot.Toggle();
                var sink = new HarvestInventory(100000 * Unit);
                RunDrill(robot, cutter.Cutter, sink);
                Assert.AreEqual(RobotState.Finished, robot.State);
                AssertClearedExactly(area, terrain, expected, $"unit robot {w}×{l}×{d}");
                Assert.AreEqual(terrain.RemovedCount * Unit, sink.Amount + robot.Hopper.Amount, "booked once");

                var fleetTerrain = new VoxelData(200);
                var stroke = new GiantRobot(RobotCatalog.Precision, null);
                var fleetArea = new RobotWorkArea(centre, w, l, d);
                stroke.Place(fleetArea);
                stroke.Toggle();
                var fleetSink = new HarvestInventory(100000 * Unit);
                RunStrokeRobot(stroke, fleetTerrain, fleetSink);
                Assert.AreEqual(RobotState.Finished, stroke.State);
                AssertClearedExactly(fleetArea, fleetTerrain, expected, $"fleet robot {w}×{l}×{d}");
                Assert.AreEqual(fleetTerrain.RemovedCount * Unit, fleetSink.Amount + stroke.Hopper.Amount, "booked once");
            }
        }

        [Test]
        public void IronFilterMinesExactlyTheIronCellsOfAMixedField()
        {
            // Fake mixed field: solid up to y = 100, iron on a regular pattern, stone elsewhere.
            var field = new Dictionary<Vector3Int, MaterialId>();
            for (int x = -8; x <= 8; x++) for (int y = 90; y <= 100; y++) for (int z = -8; z <= 8; z++)
                field[new Vector3Int(x, y, z)] = ((x * 7 + y * 3 + z * 5) & 3) == 0 ? MaterialId.IronOre : MaterialId.Stone;
            var area = new RobotWorkArea(new Vector3Int(0, 100, 0), 8, 8, 4);
            var robot = PrecisionRobot();
            robot.Materials = cell => field.TryGetValue(cell, out var material) ? material : MaterialId.None;
            robot.Place(area, Vector3.zero, MaterialFilter.Only(MaterialId.IronOre));
            var iron = new HashSet<Vector3Int>();
            foreach (var pair in field) if (pair.Value == MaterialId.IronOre && area.Contains(pair.Key)) iron.Add(pair.Key);
            Assert.Greater(iron.Count, 20);

            var removed = new HashSet<Vector3Int>();
            // Cuts the cells of the current contact's patch through the robot's blocked predicate (area, protection, filter).
            int Cut(Vector3Int contact, Vector3 axis, HarvestInventory hopper, System.Predicate<Vector3Int> blocked)
            {
                int cut = 0;
                for (int k = robot.Area.PatchBegin(robot.Cursor); k < robot.Area.PatchEnd(robot.Cursor); k++)
                {
                    if (cut >= robot.StrokeRemaining || hopper.Free < Unit) break;
                    var cell = robot.Area.PatchCell(k);
                    if (!field.TryGetValue(cell, out var material) || blocked(cell)) continue;
                    if (!hopper.TryAdd(material, Unit)) break;
                    field.Remove(cell);
                    removed.Add(cell);
                    cut++;
                }
                return cut;
            }

            robot.Toggle();
            var sink = new HarvestInventory(100000 * Unit);
            float seconds = RunDrill(robot, Cut, sink);
            Assert.AreEqual(RobotState.Finished, robot.State, "finished: no unfiltered cell left in the area");
            CollectionAssert.AreEquivalent(iron, removed, "exactly the iron cells");
            Assert.AreEqual(iron.Count * Unit, sink.AmountOf(MaterialId.IronOre) + robot.Hopper.AmountOf(MaterialId.IronOre));
            Assert.AreEqual(0, sink.AmountOf(MaterialId.Stone) + robot.Hopper.AmountOf(MaterialId.Stone), "stone stays and is not booked");
            Assert.AreEqual(0, robot.RefusedCells, "filtered cells are not 'too hard'");
            Assert.AreEqual(RobotStatus.Finished, robot.Status);
            Debug.Log($"[QA] Filter Eisen: {iron.Count} m³ in {seconds:0.0} s");
        }

        [Test]
        public void MaterialFilterOnRealTerrainKeepsTheOtherLayers()
        {
            // Test sphere radius 200: the outermost cell layer is regolith, stone below. The area's top ground layer
            // (y = 199) is regolith, the three layers below are stone.
            var centre = new Vector3Int(0, 199, 0);
            int filter = MaterialFilter.Only(MaterialId.Regolith);
            {
                var terrain = new VoxelData(200);
                var area = new RobotWorkArea(centre, 8, 8, 4);
                var wanted = Regolith(area, terrain);
                var robot = PrecisionRobot();
                robot.Materials = terrain.MaterialAt;
                var cutter = new PrecisionCutter(robot, terrain);
                robot.Place(area, Vector3.zero, filter);
                robot.Toggle();
                var sink = new HarvestInventory(100000 * Unit);
                RunDrill(robot, cutter.Cutter, sink);
                AssertOnly(wanted, terrain, sink, robot.Hopper, robot.State, robot.RefusedCells, "unit robot");
            }
            {
                var terrain = new VoxelData(200);
                var area = new RobotWorkArea(centre, 8, 8, 4);
                var wanted = Regolith(area, terrain);
                var robot = new GiantRobot(RobotCatalog.Precision, null) { Materials = terrain.MaterialAt };
                robot.Place(area, Vector3.zero, filter);
                robot.Toggle();
                var sink = new HarvestInventory(100000 * Unit);
                RunStrokeRobot(robot, terrain, sink);
                AssertOnly(wanted, terrain, sink, robot.Hopper, robot.State, robot.RefusedCells, "fleet robot");
            }
        }

        private static List<Vector3Int> Regolith(RobotWorkArea area, VoxelData terrain)
        {
            var cells = new List<Vector3Int>();
            area.Cells(cells);
            cells.RemoveAll(cell => terrain.MaterialAt(cell) != MaterialId.Regolith);
            Assert.AreEqual(64, cells.Count, "one full regolith layer");
            return cells;
        }

        private static void AssertOnly(List<Vector3Int> wanted, VoxelData terrain, HarvestInventory sink, HarvestInventory hopper,
            RobotState state, int refused, string what)
        {
            Assert.AreEqual(RobotState.Finished, state, what);
            Assert.AreEqual(wanted.Count, terrain.RemovedCount, $"{what}: only the filtered material");
            foreach (var cell in wanted) Assert.IsFalse(terrain.IsSolid(cell), what);
            Assert.AreEqual(wanted.Count * Unit, sink.AmountOf(MaterialId.Regolith) + hopper.AmountOf(MaterialId.Regolith), what);
            Assert.AreEqual(0, sink.AmountOf(MaterialId.Stone) + hopper.AmountOf(MaterialId.Stone), $"{what}: stone not booked");
            Assert.AreEqual(0, refused, $"{what}: filtered cells are not counted as too hard");
        }

        [Test]
        public void ClearingTimesOfFieldBWithoutAChain()
        {
            // Field B (Plan 5.2): 32 × 32 × 2 m = 2 048 m³ of soil-like bulk. Radius 1000: the field is flat to 0.3 m,
            // so the whole box below the stand is solid and the two layers above are air.
            var sweeperTerrain = new VoxelData(1000);
            var sweeper = new GiantRobot(RobotCatalog.Sweeper, null);
            sweeper.Place(new RobotWorkArea(new Vector3Int(0, 999, 0), 32, 32, 2, RobotClass.Sweeper));
            sweeper.Toggle();
            float sweeperSeconds = RunStrokeRobot(sweeper, sweeperTerrain, new HarvestInventory(100000 * Unit));
            Assert.AreEqual(RobotState.Finished, sweeper.State);
            Assert.AreEqual(2048, sweeperTerrain.RemovedCount, "field B holds 2 048 m³");
            float sweeperTarget = 2048f / RobotCatalog.SweeperRate * 60;
            Assert.AreEqual(sweeperTarget, sweeperSeconds, sweeperTarget * .1f, "sweeper: 2 048 / 900 min ± 10 %");

            // Precision robot with an 8 × 8 × 2 area (one of the 16 areas of field B): 128 / 240 min.
            float precisionTarget = 128f / RobotCatalog.PrecisionRate * 60;
            var unitTerrain = new VoxelData(200);
            var unit = PrecisionRobot();
            var cutter = new PrecisionCutter(unit, unitTerrain);
            unit.Place(new RobotWorkArea(new Vector3Int(0, 199, 0), 8, 8, 2));
            unit.Toggle();
            float unitSeconds = RunDrill(unit, cutter.Cutter, new HarvestInventory(100000 * Unit));
            Assert.AreEqual(128, unitTerrain.RemovedCount);
            Assert.AreEqual(precisionTarget, unitSeconds, precisionTarget * .1f, "unit precision robot: 128 / 240 min ± 10 %");

            var fleetTerrain = new VoxelData(200);
            var fleetRobot = new GiantRobot(RobotCatalog.Precision, null);
            fleetRobot.Place(new RobotWorkArea(new Vector3Int(0, 199, 0), 8, 8, 2));
            fleetRobot.Toggle();
            float fleetSeconds = RunStrokeRobot(fleetRobot, fleetTerrain, new HarvestInventory(100000 * Unit));
            Assert.AreEqual(128, fleetTerrain.RemovedCount);
            Assert.AreEqual(precisionTarget, fleetSeconds, precisionTarget * .1f, "fleet precision robot: 128 / 240 min ± 10 %");

            Assert.Greater(16 * unitSeconds, 3 * sweeperSeconds, "on field B the precision robot is several times slower");
            Debug.Log($"[QA] Feld B ohne Kette: Flächenräumer {sweeperSeconds:0.0} s (Soll {sweeperTarget:0.0} s), " +
                $"Präzision 8×8×2 Einheit {unitSeconds:0.0} s, Flotte {fleetSeconds:0.0} s (Soll {precisionTarget:0.0} s je Fläche, " +
                $"16 Flächen {16 * unitSeconds / 60:0.0} min ohne Umsetzen)");
        }

        [Test]
        public void TooHardLayerStaysAndIsCounted()
        {
            // Radius 200 with absolute layer bounds: sediment (H2) down to 13 m, basalt (H3) below. The 8 × 8 × 8 area
            // around depth 10.5 m reaches into the basalt.
            var strata = new StrataMap(200, 1);
            var area = new RobotWorkArea(new Vector3Int(0, 189, 0), 8, 8, 8);
            var cells = new List<Vector3Int>();
            area.Cells(cells);
            var cuttable = new List<Vector3Int>();
            var hard = new List<Vector3Int>();
            foreach (var cell in cells) (StrataMap.Hardness(strata.At(cell)) <= 2 ? cuttable : hard).Add(cell);
            Assert.Greater(cuttable.Count, 0);
            Assert.Greater(hard.Count, 0);

            var terrain = new VoxelData(200);
            var robot = PrecisionRobot();
            var cutter = new PrecisionCutter(robot, terrain, strata) { Hardness = RobotCatalog.HardnessFor(RobotClass.Drill, 0, 20) };
            robot.Place(area);
            robot.Toggle();
            RunDrill(robot, cutter.Cutter, new HarvestInventory(100000 * Unit));
            Assert.AreEqual(RobotState.Finished, robot.State);
            Assert.AreEqual(cuttable.Count, terrain.RemovedCount, "every cell up to H2 is cut");
            foreach (var cell in hard) Assert.IsTrue(terrain.IsSolid(cell), $"{cell} is basalt and stays");
            Assert.AreEqual(hard.Count, robot.RefusedCells, "each hard cell counted once");
            Assert.AreEqual(3, robot.HardestRefused);
            Assert.IsTrue(robot.FinishedWithRest);
            Assert.AreEqual(RobotStatus.FinishedWithRest, robot.Status);

            var fleetTerrain = new VoxelData(200);
            var stroke = new GiantRobot(RobotCatalog.Precision, null, strata);
            Assert.AreEqual(2, stroke.Hardness);
            stroke.Place(new RobotWorkArea(new Vector3Int(0, 189, 0), 8, 8, 8));
            stroke.Toggle();
            RunStrokeRobot(stroke, fleetTerrain, new HarvestInventory(100000 * Unit));
            Assert.AreEqual(RobotState.Finished, stroke.State);
            Assert.AreEqual(cuttable.Count, fleetTerrain.RemovedCount);
            foreach (var cell in hard) Assert.IsTrue(fleetTerrain.IsSolid(cell));
            Assert.IsTrue(stroke.FinishedWithRest);
            Assert.GreaterOrEqual(stroke.HardestRefused, 3);

            // Depot stage 2 after contract 5: the same area opens to H3.
            var deeper = new GiantRobot(RobotCatalog.Precision, null, strata) { Hardness = RobotCatalog.HardnessFor(RobotClass.Drill, 2, 5) };
            Assert.AreEqual(3, deeper.Hardness);
            var deepTerrain = new VoxelData(200);
            deeper.Place(new RobotWorkArea(new Vector3Int(0, 189, 0), 8, 8, 8));
            deeper.Toggle();
            RunStrokeRobot(deeper, deepTerrain, new HarvestInventory(100000 * Unit));
            Assert.AreEqual(cells.Count, deepTerrain.RemovedCount, "with H3 nothing is left");
            Assert.IsFalse(deeper.FinishedWithRest);
        }

        [Test]
        public void SnapshotRoundtripKeepsSizeAndFilter()
        {
            int iron = MaterialFilter.Only(MaterialId.IronOre);
            var robot = PrecisionRobot();
            robot.Place(new RobotWorkArea(new Vector3Int(0, 199, 0), 6, 4, 2), Vector3.forward, iron);
            var state = JsonUtility.FromJson<RobotSnapshot>(JsonUtility.ToJson(robot.Capture()));
            Assert.AreEqual((6, 4, 2, iron), (state.width, state.length, state.depth, state.filter));
            DrillRobot.Validate(state, 12 * Unit, 3);
            var copy = PrecisionRobot();
            copy.Restore(state, centre => new RobotWorkArea(centre, 8, 8, 4));
            Assert.AreEqual((6, 4, 2), (copy.Area.Width, copy.Area.Length, copy.Area.Depth), "the saved size wins over the default");
            Assert.AreEqual(iron, copy.Filter);
            Assert.AreEqual(robot.Area.Contacts.Count, copy.Area.Contacts.Count);

            var broken = JsonUtility.FromJson<RobotSnapshot>(JsonUtility.ToJson(state));
            broken.width = 0;
            Assert.Throws<InvalidDataException>(() => DrillRobot.Validate(broken, 12 * Unit, 3), "half a size is invalid");
            broken = JsonUtility.FromJson<RobotSnapshot>(JsonUtility.ToJson(state));
            broken.depth = 17;
            Assert.Throws<InvalidDataException>(() => DrillRobot.Validate(broken, 12 * Unit, 3), "beyond the class limits");
            broken = JsonUtility.FromJson<RobotSnapshot>(JsonUtility.ToJson(state));
            broken.filter = MaterialFilter.Bit(MaterialId.Water);
            Assert.Throws<InvalidDataException>(() => DrillRobot.Validate(broken, 12 * Unit, 3), "no filter on water");
            broken = JsonUtility.FromJson<RobotSnapshot>(JsonUtility.ToJson(state));
            broken.kind = 7;
            Assert.Throws<InvalidDataException>(() => DrillRobot.Validate(broken, 12 * Unit, 3), "unknown type");

            // Sweeper fleet entry.
            var sweeper = new GiantRobot(RobotCatalog.Sweeper, null);
            sweeper.Place(new RobotWorkArea(new Vector3Int(0, 199, 0), 16, 24, 3, RobotClass.Sweeper), Vector3.right);
            var entry = JsonUtility.FromJson<RobotSnapshot>(JsonUtility.ToJson(sweeper.Capture()));
            Assert.AreEqual((int)RobotClass.Sweeper, entry.kind);
            Assert.DoesNotThrow(() => GiantRobotFleet.Validate(new[] { entry }, RobotCatalog.Sweeper));
            var restored = new GiantRobot(RobotCatalog.Sweeper, null);
            restored.Restore(entry, centre => new RobotWorkArea(centre, 24, 24, 2, RobotClass.Sweeper));
            Assert.AreEqual((16, 24, 3), (restored.Area.Width, restored.Area.Length, restored.Area.Depth));
            Assert.AreEqual(sweeper.StrokeCount, restored.StrokeCount);
            Assert.Throws<InvalidDataException>(() => GiantRobot.ValidateFleet(new[] { entry }, GiantRobotSpec.HopperCapacity),
                "a sweeper is no giant robot");
            var filtered = JsonUtility.FromJson<RobotSnapshot>(JsonUtility.ToJson(entry));
            filtered.filter = iron;
            Assert.Throws<InvalidDataException>(() => GiantRobot.ValidateFleet(new[] { filtered }, RobotCatalog.Sweeper), "sweepers have no filter");
            var five = new[] { entry, entry, entry, entry, entry };
            Assert.Throws<InvalidDataException>(() => GiantRobot.ValidateFleet(five, RobotCatalog.Sweeper), "at most 4 sweepers");

            // Further precision robots keep their filter.
            var precision = new GiantRobot(RobotCatalog.Precision, null);
            precision.Place(new RobotWorkArea(new Vector3Int(0, 199, 0), 4, 4, 2), Vector3.zero, iron);
            var precisionEntry = JsonUtility.FromJson<RobotSnapshot>(JsonUtility.ToJson(precision.Capture()));
            Assert.AreEqual((int)RobotClass.Drill, precisionEntry.kind);
            Assert.DoesNotThrow(() => GiantRobot.ValidateFleet(new[] { precisionEntry }, RobotCatalog.Precision));
            var precisionCopy = new GiantRobot(RobotCatalog.Precision, null);
            precisionCopy.Restore(precisionEntry, centre => new RobotWorkArea(centre, 8, 8, 4));
            Assert.AreEqual(iron, precisionCopy.Filter);
            Assert.AreEqual((4, 4, 2), (precisionCopy.Area.Width, precisionCopy.Area.Length, precisionCopy.Area.Depth));
            var six = new[] { precisionEntry, precisionEntry, precisionEntry, precisionEntry, precisionEntry, precisionEntry };
            Assert.Throws<InvalidDataException>(() => GiantRobot.ValidateFleet(six, RobotCatalog.Precision), "at most 5 precision robots");
            Assert.AreEqual(0, GiantRobot.Holding(new[] { precisionEntry }, MaterialId.IronOre));
        }

        /// <summary>A snapshot as JSON without the optional fields of this change (size and filter), like a version-17 save.</summary>
        private static string OldJson(RobotSnapshot state) =>
            System.Text.RegularExpressions.Regex.Replace(JsonUtility.ToJson(state), ",\"(width|length|depth|filter)\":-?\\d+", "");

        [Test]
        public void OldSnapshotsWithoutTheNewFieldsLoadWithTheDefaultArea()
        {
            // JSON of a version-17 robot: written by today's capture, then the new fields are cut out.
            var written = PrecisionRobot();
            written.Place(new RobotWorkArea(new Vector3Int(0, 199, 0), 6, 4, 2), Vector3.zero, MaterialFilter.Only(MaterialId.Stone));
            var current = written.Capture();
            current.cursor = 3;
            current.state = RobotState.Working;
            current.timer = .5f;
            string json = OldJson(current);
            StringAssert.DoesNotContain("width", json);
            StringAssert.DoesNotContain("filter", json);
            var old = JsonUtility.FromJson<RobotSnapshot>(json);
            Assert.AreEqual(HarvestInventory.MaterialSlots, old.hopper.Length);
            Assert.IsFalse(DrillRobot.HasSize(old));
            Assert.DoesNotThrow(() => DrillRobot.Validate(old, 12 * Unit, 3));
            var robot = PrecisionRobot();
            robot.Restore(old, centre => new RobotWorkArea(centre, 8, 8, 4));
            Assert.AreEqual((8, 8, 4), (robot.Area.Width, robot.Area.Length, robot.Area.Depth));
            Assert.AreEqual(MaterialFilter.All, robot.Filter);
            Assert.AreEqual(3, robot.Cursor);

            var giantWritten = new GiantRobot(GiantRobotSpec.HopperCubicMetres, null);
            giantWritten.Place(new RobotWorkArea(new Vector3Int(0, 199, 0), 32, 48, 16, RobotClass.Giant));
            var giant = JsonUtility.FromJson<RobotSnapshot>(OldJson(giantWritten.Capture()));
            Assert.IsFalse(DrillRobot.HasSize(giant));
            Assert.DoesNotThrow(() => GiantRobot.ValidateFleet(new[] { giant }, GiantRobotSpec.HopperCapacity));
            var robotOfFleet = new GiantRobot(GiantRobotSpec.HopperCubicMetres, null);
            System.Func<Vector3Int, RobotWorkArea> standard = centre =>
                new RobotWorkArea(centre, GiantRobotSpec.Width, GiantRobotSpec.Length, GiantRobotSpec.Depth, RobotClass.Giant);
            robotOfFleet.Restore(giant, standard);
            Assert.AreEqual((64, 64, 32), (robotOfFleet.Area.Width, robotOfFleet.Area.Length, robotOfFleet.Area.Depth));
            var area = robotOfFleet.Area;
            robotOfFleet.Restore(giant, standard);
            Assert.AreSame(area, robotOfFleet.Area, "repeated updates keep the area and its strokes");
        }

        [Test]
        public void RemovalWithLoadMovingAndConfiguringKeepEveryUnit()
        {
            var terrain = new VoxelData(200);
            var sweeper = new GiantRobot(RobotCatalog.Sweeper, null);
            sweeper.Place(new RobotWorkArea(new Vector3Int(0, 199, 0), 16, 16, 2, RobotClass.Sweeper));
            sweeper.Toggle();
            RunStrokeRobot(sweeper, terrain, null, 60);
            Assert.AreEqual(RobotState.Full, sweeper.State, "nobody unloads: the hopper fills");
            long load = sweeper.Hopper.Amount;
            Assert.AreEqual(terrain.RemovedCount * Unit, load);
            Assert.IsFalse(sweeper.Configurable, "a full robot keeps its order until recalled or stopped");
            Assert.IsFalse(sweeper.Configure(new RobotWorkArea(new Vector3Int(0, 199, 0), 32, 16, 1, RobotClass.Sweeper), 0));

            Assert.IsTrue(sweeper.Recall());
            Assert.IsTrue(sweeper.Configurable);
            Assert.IsFalse(sweeper.Reserves);
            // Moving: a new stand and area, the load travels along.
            var moved = new RobotWorkArea(new Vector3Int(30, 197, 0), 16, 16, 2, RobotClass.Sweeper);
            sweeper.Place(moved, Vector3.forward);
            Assert.AreSame(moved, sweeper.Area);
            Assert.AreEqual(RobotState.Stopped, sweeper.State);
            Assert.AreEqual(load, sweeper.Hopper.Amount, "the load moves with the robot");
            Assert.IsTrue(sweeper.Reserves);
            // Configuring: another size at the same stand.
            Assert.IsTrue(sweeper.Configure(new RobotWorkArea(moved.Centre, 32, 16, 1, RobotClass.Sweeper), MaterialFilter.All));
            Assert.AreEqual((32, 16, 1), (sweeper.Area.Width, sweeper.Area.Length, sweeper.Area.Depth));
            Assert.AreEqual(load, sweeper.Hopper.Amount);
            Assert.IsFalse(sweeper.Configure(new RobotWorkArea(moved.Centre, 16, 16, 1, RobotClass.Sweeper), MaterialFilter.Only(MaterialId.Stone)),
                "sweepers take no filter");
            // Removal with load: all or nothing, then everything in the catcher.
            Assert.IsFalse(sweeper.TryRemove(new HarvestInventory(10 * Unit)));
            Assert.AreEqual(load, sweeper.Hopper.Amount);
            var catcher = new HarvestInventory(1000 * Unit);
            Assert.IsTrue(sweeper.TryRemove(catcher));
            Assert.AreEqual(load, catcher.Amount);
            Assert.AreEqual(terrain.RemovedCount * Unit, catcher.Amount, "balance: removed cells = catcher");

            // The unit precision robot: configure only while not digging, the hopper stays.
            var unitTerrain = new VoxelData(200);
            var robot = PrecisionRobot();
            var cutter = new PrecisionCutter(robot, unitTerrain);
            robot.Place(new RobotWorkArea(new Vector3Int(0, 199, 0), 8, 8, 4));
            robot.Toggle();
            for (int i = 0; i < 70; i++) robot.Advance(Tick, cutter.Cutter);
            Assert.Greater(robot.Hopper.Amount, 0);
            long unitLoad = robot.Hopper.Amount;
            var smaller = new RobotWorkArea(robot.Area.Centre, 4, 4, 2);
            Assert.IsFalse(robot.Configure(smaller, MaterialFilter.All), "not while digging");
            robot.Toggle();
            Assert.IsTrue(robot.Configure(smaller, MaterialFilter.Only(MaterialId.Stone)));
            Assert.AreEqual(0, robot.Cursor);
            Assert.AreEqual(unitLoad, robot.Hopper.Amount);
            Assert.IsTrue(robot.Recall());
            Assert.IsTrue(robot.Recalled);
            Assert.IsFalse(robot.Reserves);
            var catcherOfUnit = new HarvestInventory(100 * Unit);
            Assert.IsTrue(robot.TryRemove(catcherOfUnit));
            Assert.AreEqual(unitTerrain.RemovedCount * Unit, catcherOfUnit.Amount);
        }
    }
}
