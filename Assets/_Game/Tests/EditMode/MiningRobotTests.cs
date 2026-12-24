using System;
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
    /// <summary>Robots on test planets without a scene: runs their jobs like the scheduler, without its frame budget.</summary>
    internal static class RobotRun
    {
        public const long Unit = HarvestInventory.CubicMetre;
        public const float Tick = .05f;

        /// <summary>Solid test sphere of 200 m with a core shell at 30 m: bands 30–60, 60–120 and 120–240 m.</summary>
        public static ZoneGrid Grid() => new ZoneGrid(EarthPlanetField.CoreRadiusFor(200));

        public static HarvestInventory Sink() => new HarvestInventory(10000000 * Unit);

        /// <summary>Takes a cell away before the robots come (an older pit).</summary>
        public static void Remove(VoxelData terrain, Vector3Int cell) => DrillStroke.CutPattern(terrain, new HarvestInventory(Unit), cell,
            Vector3.down, StrokePattern.Single, 1, CellGate.Unrestricted(null), new List<Vector3Int>());

        public static void Drain(HarvestInventory from, HarvestInventory to)
        {
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++) from.TransferTo(to, (MaterialId)m);
        }

        public static void Step(MiningRobot robot, VoxelData terrain, List<Vector3Int> mined, float seconds = Tick)
        {
            robot.Advance(job => true);
            var job = robot.Job;
            if (job == null) return;
            job.Tick(seconds);
            while (job.Running && job.Step(terrain, int.MaxValue, mined) > 0) { }
        }

        /// <summary>Ticks robots until none works any more; the sink takes their load every tick. Returns the seconds passed.</summary>
        public static float Until(VoxelData terrain, HarvestInventory sink, List<Vector3Int> mined, Func<bool> done, params MiningRobot[] robots)
        {
            float seconds = 0;
            while (!done())
            {
                foreach (var robot in robots)
                {
                    Step(robot, terrain, mined);
                    if (sink != null) Drain(robot.Hopper, sink);
                }
                seconds += Tick;
                if (seconds > 20000) Assert.Fail("a robot does not come to an end: " + string.Join(", ", Array.ConvertAll(robots, r => $"{r.State} {r.Zone} S{r.Shell}/{r.Piece}")));
            }
            return seconds;
        }

        public static float UntilFinished(VoxelData terrain, HarvestInventory sink, List<Vector3Int> mined, params MiningRobot[] robots) =>
            Until(terrain, sink, mined, () => Array.TrueForAll(robots, r => r.State == RobotState.Finished), robots);

        public static HashSet<Vector3Int> Cells(ZoneGrid grid, in RobotZone zone, float bottom, float top, Predicate<Vector3Int> where = null)
        {
            var cells = new HashSet<Vector3Int>();
            var block = grid.Block(in zone, bottom, top);
            for (int x = block.Min.x; x <= block.Max.x; x++)
            for (int y = block.Min.y; y <= block.Max.y; y++)
            for (int z = block.Min.z; z <= block.Max.z; z++)
            {
                var cell = new Vector3Int(x, y, z);
                if (block.Contains(cell) && (where == null || where(cell))) cells.Add(cell);
            }
            return cells;
        }

        /// <summary>A robot placed on the surface of a sphere above <paramref name="direction"/>.</summary>
        public static MiningRobot Place(RobotSpec spec, ZoneGrid grid, VoxelData terrain, Vector3 direction, int side, int depth,
            int filter = MaterialFilter.All, StrataMap strata = null, Predicate<Vector3Int> protectedCell = null)
        {
            var robot = new MiningRobot(spec, grid, terrain, strata, protectedCell);
            Vector3 stand = direction.normalized * terrain.Radius;
            robot.Place(ZoneSnap.Under(grid, spec, stand, side), depth, stand, Vector3.forward, filter);
            return robot;
        }
    }

    /// <summary>
    /// The shared mining robot (ENTSCHEIDUNGEN.md #202): its column is cleared completely and only there, every cubic metre is
    /// booked once, it goes on below the band border, stops at the depth, hard rock and the core shell, and saves exactly.
    /// </summary>
    public class MiningRobotTests
    {
        private const long Unit = RobotRun.Unit;
        private static readonly Vector3 Place = new Vector3(.2f, 1, .1f);

        private static void AssertCleared(HashSet<Vector3Int> wanted, VoxelData terrain, string what)
        {
            Assert.AreEqual(wanted.Count, terrain.RemovedCount, $"{what}: every cell once, nothing else");
            foreach (var cell in terrain.Removed) Assert.IsTrue(wanted.Contains(cell), $"{what}: {cell} lies outside");
        }

        [Test]
        public void EveryTypeClearsItsColumnCompletelyAndOnlyThere()
        {
            var grid = RobotRun.Grid();
            foreach (var spec in new[] { RobotCatalog.Precision, RobotCatalog.Sweeper, RobotCatalog.Giant })
            foreach (int side in spec.Sides)
            {
                var terrain = new VoxelData(200);
                var robot = RobotRun.Place(spec, grid, terrain, Place, side, spec.Depths[0]);
                Assert.AreEqual(RobotState.Working, robot.State, "a placed robot starts at once");
                var zone = robot.Zone;
                var wanted = RobotRun.Cells(grid, in zone, 200 - spec.Depths[0], 300, terrain.IsSolid);
                Assert.Greater(wanted.Count, 100);
                var sink = RobotRun.Sink();
                var mined = new List<Vector3Int>();
                float seconds = RobotRun.UntilFinished(terrain, sink, mined, robot);
                AssertCleared(wanted, terrain, $"{spec.Class} ×{side}");
                Assert.AreEqual(wanted.Count, mined.Count);
                Assert.AreEqual(wanted.Count * Unit, sink.Amount + robot.Hopper.Amount, "booked once");
                Assert.AreEqual((RobotEnd.Depth, RobotStatus.Finished), (robot.End, robot.Status));
                Assert.AreEqual(1, robot.Progress);
                float target = wanted.Count * spec.SecondsPerCubicMetre;
                Debug.Log($"[QA] {spec.Class} ×{side}, {spec.Depths[0]} m tief: {wanted.Count} m³ in {seconds:0} s (Nennleistung {target:0} s)");
                Assert.That(seconds, Is.InRange(target * .95f, target * 1.15f + 3), $"{spec.Class} ×{side}: works at its catalog rate");
            }
        }

        [Test]
        public void NeighboursClearABlockWithoutDoubleOrForgottenCells()
        {
            // Also across an edge of the cube: the zones there belong to different faces.
            foreach (var direction in new[] { Place, new Vector3(1, 1, .1f), new Vector3(1, 1, 1) })
            {
                var grid = RobotRun.Grid();
                var terrain = new VoxelData(200);
                var ledger = new ZoneLedger();
                var robots = new List<MiningRobot>();
                var first = RobotRun.Place(RobotCatalog.Precision, grid, terrain, direction, 2, 8);
                var wanted = new HashSet<Vector3Int>();
                int cells = 0;
                var zones = new HashSet<RobotZone>();
                for (int u = -1; u <= 1; u++)
                for (int v = -1; v <= 1; v++) zones.Add(grid.Neighbour(first.Zone, u, v));
                foreach (var zone in zones)
                {
                    var robot = new MiningRobot(RobotCatalog.Precision, grid, terrain);
                    robot.Place(in zone, 8, grid.Centre(in zone) * 200, Vector3.forward);
                    Assert.IsTrue(ledger.TryReserve(robot, in zone), $"{zone}: flush zones do not overlap");
                    robots.Add(robot);
                    var own = RobotRun.Cells(grid, in zone, 192, 300, terrain.IsSolid);
                    cells += own.Count;
                    wanted.UnionWith(own);
                }
                Assert.AreEqual(cells, wanted.Count, "no cell in two zones");
                var sink = RobotRun.Sink();
                var mined = new List<Vector3Int>();
                RobotRun.UntilFinished(terrain, sink, mined, robots.ToArray());
                AssertCleared(wanted, terrain, $"{zones.Count} zones");
                Assert.AreEqual(mined.Count, new HashSet<Vector3Int>(mined).Count, "no cell mined twice");
                // Nothing stands between the zones: the middle of every common edge is open down to the floor.
                foreach (var zone in zones)
                    for (float radius = 193; radius < 199; radius++)
                        Assert.IsFalse(terrain.IsSolid(Vector3Int.FloorToInt(grid.Centre(in zone) * radius)));
            }
        }

        [Test]
        public void TheLastRobotGoesOnInTheWiderZoneBelowTheBorder()
        {
            var grid = RobotRun.Grid();
            var terrain = new VoxelData(200);
            var ledger = new ZoneLedger();
            // Two of the four zones above one zone below 120 m. The surface starts at 130 m here: the rest is dug away first.
            var first = grid.ZoneAt(Place.normalized * 130, 2);
            var below = grid.Below(in first);
            var second = first;
            for (int u = -1; u <= 1 && second == first; u++)
            for (int v = -1; v <= 1 && second == first; v++)
            {
                var next = grid.Neighbour(in first, u, v);
                if (next != first && grid.Below(in next) == below) second = next;
            }
            Assert.AreNotEqual(first, second);
            foreach (var cell in RobotRun.Cells(grid, in first, 128, 300, terrain.IsSolid)) RobotRun.Remove(terrain, cell);
            foreach (var cell in RobotRun.Cells(grid, in second, 124, 300, terrain.IsSolid)) RobotRun.Remove(terrain, cell);
            int before = terrain.RemovedCount;

            MiningRobot Robot(RobotZone zone, float stand)
            {
                var robot = new MiningRobot(RobotCatalog.Precision, grid, terrain) { MayDescend = (r, next) => ledger.MayDescend(r, in next) };
                robot.Place(in zone, 16, grid.Centre(in zone) * stand, Vector3.forward);
                Assert.IsTrue(ledger.TryReserve(robot, in zone));
                return robot;
            }
            var slow = Robot(first, 128);
            var fast = Robot(second, 124);
            var sink = RobotRun.Sink();
            var mined = new List<Vector3Int>();
            RobotRun.Until(terrain, sink, mined, () =>
            {
                foreach (var robot in new[] { slow, fast }) ledger.Track(robot, robot.Zone, robot.Reserves);
                return slow.State == RobotState.Finished && fast.State == RobotState.Finished;
            }, slow, fast);
            Assert.AreEqual((RobotEnd.Shared, RobotStatus.Shared), (fast.End, fast.Status), "its layer is done, the other one still digs");
            Assert.AreEqual(second, fast.Zone);
            Assert.AreEqual((RobotEnd.Depth, 0), (slow.End, ledger.Count));
            Assert.AreEqual(below, slow.Zone, "the last robot of the column continues in the zone below");
            Assert.AreEqual(112, slow.Floor);
            var wanted = RobotRun.Cells(grid, in first, 120, 128);
            wanted.UnionWith(RobotRun.Cells(grid, in second, 120, 124));
            wanted.UnionWith(RobotRun.Cells(grid, in below, 112, 120));
            Assert.AreEqual(wanted.Count, terrain.RemovedCount - before);
            foreach (var cell in mined) Assert.IsTrue(wanted.Contains(cell), $"{cell} lies outside");
            Assert.AreEqual(mined.Count * Unit, sink.Amount + slow.Hopper.Amount + fast.Hopper.Amount);
        }

        /// <summary>Two neighbouring precision zones over one wider zone, both robots a few metres above the border at 120 m.</summary>
        private static (MiningRobot first, MiningRobot second, RobotZone below, ZoneLedger ledger, VoxelData terrain) Pair(int firstDepth, int secondDepth)
        {
            var grid = RobotRun.Grid();
            var terrain = new VoxelData(200);
            var ledger = new ZoneLedger();
            var zone = grid.ZoneAt(Place.normalized * 130, 2);
            var below = grid.Below(in zone);
            var other = zone;
            for (int u = -1; u <= 1 && other == zone; u++)
            for (int v = -1; v <= 1 && other == zone; v++)
            {
                var next = grid.Neighbour(in zone, u, v);
                if (next != zone && grid.Below(in next) == below) other = next;
            }
            Assert.AreNotEqual(zone, other);
            MiningRobot Robot(RobotZone where, int depth)
            {
                foreach (var cell in RobotRun.Cells(grid, in where, 124, 300, terrain.IsSolid)) RobotRun.Remove(terrain, cell);
                var robot = new MiningRobot(RobotCatalog.Precision, grid, terrain) { MayDescend = (r, next) => ledger.MayDescend(r, in next) };
                robot.Place(in where, depth, grid.Centre(in where) * 124, Vector3.forward);
                Assert.IsTrue(ledger.TryReserve(robot, in where));
                return robot;
            }
            return (Robot(zone, firstDepth), Robot(other, secondDepth), below, ledger, terrain);
        }

        [Test]
        public void ANeighbourThatWillNotGoBelowDoesNotHoldARobotUp()
        {
            foreach (bool stopped in new[] { true, false })
            {
                var (robot, neighbour, below, ledger, terrain) = Pair(16, 16);
                if (stopped) neighbour.Toggle();
                else Assert.IsTrue(neighbour.Configure(neighbour.Zone, 4, 0), "ends at the border");
                Assert.AreEqual(!stopped, neighbour.State == RobotState.Working);
                Assert.IsFalse(neighbour.DigsInto(below.Band));
                RobotRun.Until(terrain, RobotRun.Sink(), new List<Vector3Int>(), () =>
                {
                    ledger.Track(robot, robot.Zone, robot.Reserves);
                    return robot.State == RobotState.Finished;
                }, robot);
                Assert.AreEqual((RobotEnd.Depth, below), (robot.End, robot.Zone), stopped ? "neighbour stopped" : "neighbour ends above");
            }
        }

        [Test]
        public void ARobotThatWaitedGoesOnWhenTheOtherOneLeaves()
        {
            var (robot, neighbour, below, ledger, terrain) = Pair(16, 16);
            var sink = RobotRun.Sink();
            var mined = new List<Vector3Int>();
            RobotRun.UntilFinished(terrain, sink, mined, robot);
            ledger.Track(robot, robot.Zone, robot.Reserves);
            Assert.AreEqual(RobotEnd.Shared, robot.End);
            Assert.IsFalse(robot.ContinueBelow(), "the neighbour is still on its way");
            ledger.Release(neighbour);
            Assert.IsTrue(robot.ContinueBelow());
            Assert.IsTrue(ledger.TryReserve(robot, robot.Zone));
            Assert.AreEqual((RobotState.Working, RobotEnd.None, below), (robot.State, robot.End, robot.Zone));
            Assert.IsFalse(robot.ContinueBelow(), "only once");
            RobotRun.UntilFinished(terrain, sink, mined, robot);
            Assert.AreEqual(RobotEnd.Depth, robot.End);
            Assert.IsEmpty(RobotRun.Cells(robot.Grid, in below, 108, 120, terrain.IsSolid), "cleared down to its depth");
            Assert.IsTrue(robot.Recall() == false && !robot.ContinueBelow(), "an order that reached its depth stays ended");
        }

        [Test]
        public void AThickShellAcrossTheBorderIsClearedOnBothSides()
        {
            // Borders at 62 and 124 m as on the real planet (61, 122): the giant's 4 m shells do not end there.
            var grid = new ZoneGrid(31);
            var terrain = new VoxelData(200);
            var spec = RobotCatalog.Giant;
            var zone = grid.ZoneAt(Place.normalized * 70, spec.Sides[0]);
            var below = grid.Below(in zone);
            foreach (var cell in RobotRun.Cells(grid, in zone, 76, 300, terrain.IsSolid)) RobotRun.Remove(terrain, cell);
            var robot = new MiningRobot(spec, grid, terrain);
            robot.Place(in zone, 16, grid.Centre(in zone) * 76, Vector3.forward);
            Assert.AreEqual(60, robot.Floor);
            RobotRun.UntilFinished(terrain, RobotRun.Sink(), new List<Vector3Int>(), robot);
            Assert.AreEqual((RobotEnd.Depth, below), (robot.End, robot.Zone));
            Assert.IsEmpty(RobotRun.Cells(grid, in below, 60, 62, terrain.IsSolid), "the last two metres are gone as well");
        }

        [Test]
        public void UnlimitedDepthEndsAtTheCoreShell()
        {
            var grid = RobotRun.Grid();
            var terrain = new VoxelData(200);
            var zone = grid.ZoneAt(Place.normalized * 40, 2);
            var robot = new MiningRobot(RobotCatalog.Precision, grid, terrain);
            robot.Place(in zone, RobotSpec.Unlimited, grid.Centre(in zone) * 40, Vector3.forward);
            Assert.AreEqual((0, RobotSpec.Unlimited), (robot.Floor, robot.ChosenDepth));
            var sink = RobotRun.Sink();
            RobotRun.UntilFinished(terrain, sink, new List<Vector3Int>(), robot);
            Assert.AreEqual((RobotEnd.Core, RobotStatus.AtCore), (robot.End, robot.Status));
            AssertCleared(RobotRun.Cells(grid, in zone, 30, 60), terrain, "down to the core shell");
        }

        [Test]
        public void ARobotUnderACeilingStartsThereAndLeavesTheRoof()
        {
            var grid = RobotRun.Grid();
            var terrain = new VoxelData(200);
            var zone = grid.ZoneAt(Place.normalized * 180, 2);
            foreach (var cell in RobotRun.Cells(grid, in zone, 180, 184)) RobotRun.Remove(terrain, cell);
            int cave = terrain.RemovedCount;
            var robot = new MiningRobot(RobotCatalog.Precision, grid, terrain);
            robot.Place(in zone, 8, grid.Centre(in zone) * 180, Vector3.forward, MaterialFilter.All, 184);
            RobotRun.UntilFinished(terrain, RobotRun.Sink(), new List<Vector3Int>(), robot);
            Assert.AreEqual(RobotRun.Cells(grid, in zone, 172, 180).Count, terrain.RemovedCount - cave, "floor only");
            Assert.IsTrue(terrain.IsSolid(Vector3Int.FloorToInt(grid.Centre(in zone) * 186)), "the roof stays");
        }

        [Test]
        public void ProtectedCellsStayAndTheRestIsCleared()
        {
            var grid = RobotRun.Grid();
            var terrain = new VoxelData(200);
            Predicate<Vector3Int> anchor = cell => (cell.x & 3) == 0;
            var robot = RobotRun.Place(RobotCatalog.Sweeper, grid, terrain, Place, 4, 4, protectedCell: anchor);
            var zone = robot.Zone;
            var wanted = RobotRun.Cells(grid, in zone, 196, 300, cell => terrain.IsSolid(cell) && !anchor(cell));
            RobotRun.UntilFinished(terrain, RobotRun.Sink(), new List<Vector3Int>(), robot);
            AssertCleared(wanted, terrain, "around the anchor");
            Assert.AreEqual(0, robot.RefusedCells, "protected is not 'too hard'");
        }

        [Test]
        public void TheFilterTakesOneMaterialAndLeavesTheRestStanding()
        {
            var grid = RobotRun.Grid();
            var terrain = new VoxelData(200);
            var robot = RobotRun.Place(RobotCatalog.Precision, grid, terrain, Place, 2, 8, MaterialFilter.Only(MaterialId.Regolith));
            var zone = robot.Zone;
            var wanted = RobotRun.Cells(grid, in zone, 192, 300, cell => terrain.MaterialAt(cell) == MaterialId.Regolith);
            Assert.Greater(wanted.Count, 30);
            var sink = RobotRun.Sink();
            RobotRun.UntilFinished(terrain, sink, new List<Vector3Int>(), robot);
            AssertCleared(wanted, terrain, "regolith only");
            Assert.AreEqual(wanted.Count * Unit, sink.AmountOf(MaterialId.Regolith) + robot.Hopper.AmountOf(MaterialId.Regolith));
            Assert.AreEqual(0, robot.RefusedCells, "filtered cells are not 'too hard'");
            Assert.AreEqual(RobotStatus.Finished, robot.Status);
        }

        [Test]
        public void HardRockStaysIsCountedAndEndsTheOrder()
        {
            // Sediment (H2) down to 13 m, basalt (H3) below.
            var grid = RobotRun.Grid();
            var strata = new StrataMap(200, 1);
            var terrain = new VoxelData(200);
            var robot = RobotRun.Place(RobotCatalog.Precision, grid, terrain, Place, 2, 32, strata: strata);
            var zone = robot.Zone;
            var soft = RobotRun.Cells(grid, in zone, 168, 300, cell => terrain.IsSolid(cell) && StrataMap.Hardness(strata.At(cell)) <= 2);
            RobotRun.UntilFinished(terrain, RobotRun.Sink(), new List<Vector3Int>(), robot);
            Assert.AreEqual((RobotEnd.TooHard, RobotStatus.FinishedWithRest), (robot.End, robot.Status));
            Assert.AreEqual(3, robot.HardestRefused);
            Assert.Greater(robot.RefusedCells, 0);
            AssertCleared(soft, terrain, "everything up to H2");

            // Depot stage 2 with the crystal resonator: the robot also takes the H3 rest it left standing in the mixed shells above.
            robot.Hardness = RobotCatalog.HardnessFor(RobotClass.Precision, 2, Progression.StageGate.Resonator);
            Assert.AreEqual(3, robot.Hardness);
            Assert.IsTrue(robot.Configure(robot.Zone, 32, MaterialFilter.All));
            Assert.AreEqual(RobotState.Working, robot.State);
            RobotRun.UntilFinished(terrain, RobotRun.Sink(), new List<Vector3Int>(), robot);
            Assert.AreEqual(RobotEnd.Depth, robot.End);
            AssertCleared(RobotRun.Cells(grid, in zone, 168, 300, cell => terrain.IsRemoved(cell) || terrain.IsSolid(cell)), terrain, "down to the chosen depth");
        }

        [Test]
        public void AFullHopperWaitsAndGoesOnWithTheSamePiece()
        {
            var grid = RobotRun.Grid();
            var terrain = new VoxelData(200);
            var robot = RobotRun.Place(RobotCatalog.Precision, grid, terrain, Place, 2, 8);
            var zone = robot.Zone;
            int all = RobotRun.Cells(grid, in zone, 192, 300, terrain.IsSolid).Count;
            var mined = new List<Vector3Int>();
            RobotRun.Until(terrain, null, mined, () => robot.State == RobotState.Full, robot);
            Assert.AreEqual(robot.Hopper.Capacity, robot.Hopper.Amount, "full to the last cubic metre");
            Assert.AreEqual(terrain.RemovedCount * Unit, robot.Hopper.Amount);
            robot.NoteTakers(MaterialId.Stone);
            Assert.AreEqual(RobotStatus.NoTaker, robot.Status);
            robot.NoteTakers(MaterialId.None);
            Assert.AreEqual(RobotStatus.Backlog, robot.Status);

            // A single cubic metre of room does not start the machine again.
            int shell = robot.Shell, piece = robot.Piece;
            var sink = RobotRun.Sink();
            var held = RobotHopper.Largest(robot.Hopper);
            robot.Hopper.TransferTo(sink, held, Unit);
            for (int i = 0; i < 20; i++) RobotRun.Step(robot, terrain, mined);
            Assert.AreEqual(RobotState.Full, robot.State);
            Assert.AreEqual((shell, piece), (robot.Shell, robot.Piece));
            RobotRun.Drain(robot.Hopper, sink);
            RobotRun.Step(robot, terrain, mined);
            Assert.AreEqual(RobotState.Working, robot.State);
            Assert.AreEqual((shell, piece), (robot.Shell, robot.CurrentPiece), "goes on with the unfinished piece");
            RobotRun.UntilFinished(terrain, sink, mined, robot);
            Assert.AreEqual(all, terrain.RemovedCount);
            Assert.AreEqual(all * Unit, sink.Amount + robot.Hopper.Amount);
        }

        [Test]
        public void StoppingRecallingMovingAndRemovingKeepEveryUnit()
        {
            var grid = RobotRun.Grid();
            var terrain = new VoxelData(200);
            var robot = RobotRun.Place(RobotCatalog.Sweeper, grid, terrain, Place, 4, 8);
            var mined = new List<Vector3Int>();
            RobotRun.Until(terrain, null, mined, () => robot.Hopper.Amount > 30 * Unit, robot);
            robot.Advance(job => true);
            robot.Toggle();
            Assert.AreEqual((RobotState.Stopped, true), (robot.State, robot.Reserves));
            Assert.IsNull(robot.Job, "stopping ends the running job");
            long load = robot.Hopper.Amount;
            for (int i = 0; i < 20; i++) RobotRun.Step(robot, terrain, mined);
            Assert.AreEqual(load, robot.Hopper.Amount);
            Assert.AreEqual(terrain.RemovedCount * Unit, load);

            // Another size for a stopped robot: set, but still stopped, the load stays.
            var small = robot.Zone;
            var wide = grid.ZoneIn(small.Band, grid.Centre(in small), 8);
            Assert.IsTrue(robot.Configure(in wide, 4, MaterialFilter.All));
            Assert.AreEqual((RobotState.Stopped, 8, 4), (robot.State, robot.Zone.Side, robot.ChosenDepth));
            Assert.IsFalse(robot.Configure(in wide, 4, MaterialFilter.Only(MaterialId.Stone)), "sweepers take no filter");
            Assert.IsFalse(robot.Configure(new RobotZone(9, 0, 8, 0, 0), 4, MaterialFilter.All), "no zone of this planet");
            robot.Toggle();
            Assert.AreEqual(RobotState.Working, robot.State);
            Assert.IsTrue(robot.Recall());
            Assert.IsFalse(robot.Recall());
            Assert.AreEqual((RobotState.Finished, RobotEnd.Recalled, false), (robot.State, robot.End, robot.Reserves));

            // Moving: a new stand and zone, the load travels along and the robot starts at once.
            Vector3 stand = new Vector3(-.4f, .2f, 1).normalized * 200;
            robot.Place(ZoneSnap.Under(grid, robot.Spec, stand, 4), 8, stand, Vector3.up);
            Assert.AreEqual((RobotState.Working, RobotEnd.None), (robot.State, robot.End));
            Assert.AreEqual(load, robot.Hopper.Amount);

            Assert.IsFalse(robot.TryRemove(), "not with a load");
            Assert.IsFalse(robot.TryRemove(new HarvestInventory(10 * Unit)), "all or nothing");
            Assert.AreEqual(load, robot.Hopper.Amount);
            var catcher = new HarvestInventory(1000 * Unit);
            Assert.IsTrue(robot.TryRemove(catcher));
            Assert.AreEqual(terrain.RemovedCount * Unit, catcher.Amount, "balance: removed cells = catcher");
            Assert.IsFalse(robot.Placed);
        }

        [Test]
        public void ClaimedGroundIsTheRestOfTheColumn()
        {
            var grid = RobotRun.Grid();
            var terrain = new VoxelData(200);
            var robot = RobotRun.Place(RobotCatalog.Precision, grid, terrain, Place, 2, 16);
            var zone = robot.Zone;
            Vector3 middle = grid.Centre(in zone);
            RobotRun.Until(terrain, RobotRun.Sink(), new List<Vector3Int>(), () => robot.Shell <= 190, robot);
            Assert.IsTrue(robot.Claims(Vector3Int.FloorToInt(middle * 188)));
            Assert.IsFalse(robot.Claims(Vector3Int.FloorToInt(middle * 197)), "already dug");
            Assert.IsFalse(robot.Claims(Vector3Int.FloorToInt(middle * 180)), "below the chosen depth");
            Assert.IsTrue(robot.ClaimsNear(middle * 192, 3));
            Assert.IsFalse(robot.ClaimsNear(middle * 198, 3));
            robot.Recall();
            Assert.IsFalse(robot.Claims(Vector3Int.FloorToInt(middle * 188)), "a recalled robot claims nothing");
        }

        [Test]
        public void ARunningRobotDoesNotAllocatePerTick()
        {
            var grid = RobotRun.Grid();
            var terrain = new VoxelData(200);
            var robot = RobotRun.Place(RobotCatalog.Precision, grid, terrain, Place, 2, 8);
            var mined = new List<Vector3Int>(4096);
            Func<IExcavation, bool> take = job => true;
            for (int i = 0; i < 100 && robot.Job == null; i++) robot.Advance(take);
            var running = robot.Job;
            Assert.NotNull(running);
            // First ticks: caches of the terrain.
            running.Tick(.01f);
            running.Step(terrain, 5000, mined);
            int allocated = 0;
            for (int round = 0; round < 3; round++)
            {
                var probe = AllocationProbe.Begin();
                for (int i = 0; i < 10; i++)
                {
                    robot.Advance(take);
                    running.Tick(.0001f);
                    running.Step(terrain, 5000, mined);
                }
                allocated = AllocationProbe.End(probe);
            }
            Assert.AreEqual(0, allocated);
            Assert.AreSame(running, robot.Job, "still the same row");
        }

        // ------------------------------------------------------------------ save and network

        private static RobotSnapshot Copy(RobotSnapshot state) => JsonUtility.FromJson<RobotSnapshot>(JsonUtility.ToJson(state));

        [Test]
        public void ASavedRobotGoesOnWhereItWas()
        {
            var grid = RobotRun.Grid();
            var terrain = new VoxelData(200);
            var robot = RobotRun.Place(RobotCatalog.Precision, grid, terrain, Place, 2, 8);
            var zone = robot.Zone;
            int all = RobotRun.Cells(grid, in zone, 192, 300, terrain.IsSolid).Count;
            var sink = RobotRun.Sink();
            var mined = new List<Vector3Int>();
            RobotRun.Until(terrain, null, mined, () => robot.Hopper.Amount > 40 * Unit, robot);
            var state = Copy(robot.Capture());
            Assert.DoesNotThrow(() => MiningRobot.Validate(state, RobotCatalog.Precision, grid));
            var copy = new MiningRobot(RobotCatalog.Precision, grid, terrain);
            copy.Restore(state);
            Assert.AreEqual((robot.Zone, robot.Shell, robot.CurrentPiece, robot.Floor, robot.Filter), (copy.Zone, copy.Shell, copy.CurrentPiece, copy.Floor, copy.Filter));
            Assert.AreEqual((robot.State, robot.Stand, robot.Facing), (copy.State, copy.Stand, copy.Facing));
            Assert.AreEqual(robot.Hopper.Amount, copy.Hopper.Amount);
            RobotRun.UntilFinished(terrain, sink, mined, copy);
            Assert.AreEqual(all, terrain.RemovedCount, "nothing forgotten, nothing dug twice");
            Assert.AreEqual(all * Unit, sink.Amount + copy.Hopper.Amount);
            Assert.AreEqual(RobotEnd.Depth, copy.End);

            copy.Restore(null);
            Assert.IsFalse(copy.Placed, "an empty update removes the robot");
        }

        [Test]
        public void BrokenRobotSavesAreRefusedBeforeAnythingIsApplied()
        {
            var grid = RobotRun.Grid();
            var spec = RobotCatalog.Precision;
            var valid = RobotRun.Place(spec, grid, new VoxelData(200), Place, 2, 8, MaterialFilter.Only(MaterialId.IronOre)).Capture();
            Assert.DoesNotThrow(() => MiningRobot.Validate(Copy(valid), spec, grid));
            Assert.Throws<InvalidDataException>(() => MiningRobot.Validate(null, spec, grid));
            void Broken(string what, Action<RobotSnapshot> change)
            {
                var state = Copy(valid);
                change(state);
                Assert.Throws<InvalidDataException>(() => MiningRobot.Validate(state, spec, grid), what);
            }
            Broken("type", s => s.kind = 1);
            Broken("face", s => s.face = 6);
            Broken("band", s => s.band = -1);
            Broken("side", s => s.side = 3);
            Broken("no zone", s => s.side = 0);
            Broken("tile", s => s.u = 1000);
            Broken("shell above the band", s => s.shell = 900);
            Broken("shell below the band", s => s.shell = 10);
            Broken("piece", s => s.piece = 5);
            Broken("floor", s => s.floor = -1);
            Broken("roof", s => s.roof = -1);
            Broken("state", s => s.state = (RobotState)9);
            Broken("finished without a reason", s => s.state = RobotState.Finished);
            Broken("a reason while working", s => s.end = RobotEnd.Depth);
            Broken("stand at the centre", s => s.stand = Vector3.zero);
            Broken("no number", s => s.stand = new Vector3(float.NaN, 1, 1));
            Broken("facing", s => s.facing = new Vector3(0, float.PositiveInfinity, 0));
            Broken("filter on water", s => s.filter = MaterialFilter.Bit(MaterialId.Water));
            Broken("refused", s => s.refused = -1);
            Broken("hopper missing", s => s.hopper = null);
            Broken("hopper overfull", s => s.hopper[(int)MaterialId.Stone] = spec.HopperCapacity + 1);
            Broken("negative load", s => s.hopper[(int)MaterialId.Stone] = -1);
            Broken("air in the hopper", s => s.hopper[0] = 1);
        }

        [Test]
        public void FleetsRespectTheirLimitAndNeverShareAZone()
        {
            var grid = RobotRun.Grid();
            var terrain = new VoxelData(200);
            var states = new List<RobotSnapshot>();
            for (int i = 0; i < 6; i++)
            {
                var entry = RobotRun.Place(RobotCatalog.Precision, grid, terrain, new Vector3(.2f * i, 1, .1f), 2, 8).Capture();
                entry.hopper[(int)MaterialId.Stone] = (i + 1) * Unit;
                states.Add(entry);
            }
            Assert.DoesNotThrow(() => MiningRobot.ValidateFleet(null, RobotCatalog.Precision, grid));
            var five = states.GetRange(0, 5).ToArray();
            Assert.DoesNotThrow(() => MiningRobot.ValidateFleet(five, RobotCatalog.Precision, grid));
            Assert.Throws<InvalidDataException>(() => MiningRobot.ValidateFleet(states.ToArray(), RobotCatalog.Precision, grid), "at most five");
            Assert.AreEqual(15 * Unit, MiningRobot.Holding(five, MaterialId.Stone));
            Assert.AreEqual(0, MiningRobot.Holding(null, MaterialId.Stone));

            // A sweeper over a precision robot: the zones overlap although their sizes differ.
            var sweeper = RobotRun.Place(RobotCatalog.Sweeper, grid, terrain, new Vector3(.2f, 1, .1f), 8, 8).Capture();
            Assert.DoesNotThrow(() => MiningRobot.ValidateZones(five, null));
            Assert.Throws<InvalidDataException>(() => MiningRobot.ValidateZones(five, new[] { sweeper }));
            sweeper.state = RobotState.Finished;
            sweeper.end = RobotEnd.Recalled;
            Assert.DoesNotThrow(() => MiningRobot.ValidateZones(five, new[] { sweeper }), "a finished robot holds no zone");
        }

        [Test]
        public void LoadsWithoutATakerAreFoundByMaterial()
        {
            var hopper = new HarvestInventory(100 * Unit);
            Assert.AreEqual(MaterialId.None, RobotHopper.Largest(hopper));
            hopper.TryAdd(MaterialId.Stone, 5 * Unit);
            hopper.TryAdd(MaterialId.IronOre, 8 * Unit);
            hopper.TryAdd(MaterialId.Soil, 2 * Unit);
            Assert.AreEqual(MaterialId.IronOre, RobotHopper.Largest(hopper));
            Assert.AreNotEqual(MaterialId.None, RobotHopper.Untaken(hopper, m => m == MaterialId.IronOre, out long volume));
            Assert.AreEqual(7 * Unit, volume, "stone and soil have no taker");
            Assert.AreEqual(MaterialId.None, RobotHopper.Untaken(hopper, m => true, out volume));
            Assert.AreEqual(0, volume);
        }
    }
}
