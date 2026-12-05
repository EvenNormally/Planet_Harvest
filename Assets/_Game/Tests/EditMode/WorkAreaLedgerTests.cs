using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Machines;
using PlanetHarvest.Mining;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>Reservation of robot work areas (Plan 5.3): exact cell overlap, release on finish, recall and removal.</summary>
    public class WorkAreaLedgerTests
    {
        private const long Unit = HarvestInventory.CubicMetre;

        private static bool BruteForce(RobotWorkArea a, RobotWorkArea b)
        {
            var cells = new List<Vector3Int>();
            a.Cells(cells);
            foreach (var cell in cells) if (b.Contains(cell)) return true;
            return false;
        }

        [Test]
        public void ExactBoxesHoldTheirCellCount()
        {
            var cells = new List<Vector3Int>();
            new RobotWorkArea(new Vector3Int(0, 100, 0), 8, 8, 4).Cells(cells);
            Assert.AreEqual(8 * 8 * (4 + 2), cells.Count, "D layers below the stand plus two above");
            cells.Clear();
            new RobotWorkArea(new Vector3Int(0, 100, 0), 24, 16, 2, RobotClass.Sweeper).Cells(cells);
            Assert.AreEqual(24 * 16 * (2 + 2), cells.Count);
        }

        [Test]
        public void StackedAreasOverlapOnlyWhenTheyShareALayer()
        {
            var upper = new RobotWorkArea(new Vector3Int(0, 100, 0), 8, 8, 4);
            // The upper area reaches down to y = 97; an area whose top layer is y = 96 touches it without a shared cell.
            var touching = new RobotWorkArea(new Vector3Int(0, 94, 0), 8, 8, 2);
            var sharing = new RobotWorkArea(new Vector3Int(0, 95, 0), 8, 8, 2);
            Assert.IsFalse(WorkAreaLedger.Intersect(upper, touching, out _));
            Assert.IsFalse(BruteForce(upper, touching));
            Assert.IsTrue(WorkAreaLedger.Intersect(upper, sharing, out var cell));
            Assert.IsTrue(upper.Contains(cell) && sharing.Contains(cell), "the reported cell lies in both");
            Assert.AreEqual(97, cell.y);
        }

        [Test]
        public void RotatedAreasAgreeWithACellByCellCheck()
        {
            // Centres on a sphere of radius 100 in different directions: every pair has its own frame.
            var centres = new[]
            {
                new Vector3Int(0, 100, 0), new Vector3Int(-14, 99, 0), new Vector3Int(9, 99, 9), new Vector3Int(0, 99, -12),
                new Vector3Int(-40, 91, 0), new Vector3Int(70, 70, 10), new Vector3Int(66, 74, 18)
            };
            var areas = new List<RobotWorkArea>();
            foreach (var centre in centres)
            {
                areas.Add(new RobotWorkArea(centre, 8, 6, 4));
                areas.Add(new RobotWorkArea(centre, 24, 32, 3, RobotClass.Sweeper));
                areas.Add(new RobotWorkArea(centre, 32, 32, 16, RobotClass.Giant));
            }
            int overlapping = 0, apart = 0;
            for (int i = 0; i < areas.Count; i++)
            for (int j = i + 1; j < areas.Count; j++)
            {
                bool expected = BruteForce(areas[i], areas[j]);
                Assert.AreEqual(expected, WorkAreaLedger.Intersect(areas[i], areas[j], out _), $"pair {i}/{j}");
                Assert.AreEqual(expected, WorkAreaLedger.Intersect(areas[j], areas[i], out _), $"pair {j}/{i}");
                if (expected) overlapping++;
                else apart++;
            }
            Assert.Greater(overlapping, 10);
            Assert.Greater(apart, 10);
        }

        [Test]
        public void OverlappingAreaIsRefusedAndFreeAfterFinishing()
        {
            var terrain = new VoxelData(200);
            var ledger = new WorkAreaLedger();
            var robot = new GiantRobot(RobotCatalog.Precision, null);
            var area = new RobotWorkArea(new Vector3Int(0, 199, 0), 4, 4, 2);
            robot.Place(area);
            Assert.IsTrue(ledger.TryReserve(robot, robot.Area));
            ledger.Track(robot, robot.Area, robot.Reserves);
            Assert.AreEqual(1, ledger.Count);

            var neighbour = new RobotWorkArea(new Vector3Int(2, 199, 0), 4, 4, 2);
            var far = new RobotWorkArea(new Vector3Int(12, 199, 0), 4, 4, 2);
            Assert.IsTrue(ledger.Overlaps(neighbour), "a shared cell refuses the area (place.areaTaken)");
            Assert.IsTrue(ledger.Overlaps(neighbour, null, out var taken, out var cell));
            Assert.AreSame(area, taken);
            Assert.AreSame(area, ledger.Conflict);
            Assert.IsTrue(neighbour.Contains(cell) && area.Contains(cell));
            Assert.IsFalse(ledger.Overlaps(far));
            Assert.IsFalse(ledger.Overlaps(neighbour, robot), "the robot itself never blocks its own new area");
            Assert.IsFalse(ledger.TryReserve(new object(), neighbour));

            robot.Toggle();
            var sink = new HarvestInventory(10000 * Unit);
            var mined = new List<Vector3Int>();
            for (int i = 0; i < 100000 && robot.State != RobotState.Finished; i++)
            {
                robot.Advance(.05f, job => { while (job.Running) job.Step(terrain, int.MaxValue, mined); return true; });
                for (int m = 1; m < HarvestInventory.MaterialSlots; m++) robot.Hopper.TransferTo(sink, (MaterialId)m);
                ledger.Track(robot, robot.Area, robot.Reserves);
            }
            Assert.AreEqual(RobotState.Finished, robot.State);
            Assert.IsFalse(ledger.IsReserved(robot), "the reservation ends with 'finished'");
            Assert.IsFalse(ledger.Overlaps(neighbour));
            Assert.AreEqual(terrain.RemovedCount * Unit, sink.Amount + robot.Hopper.Amount);
        }

        [Test]
        public void RecallAndRemovalReleaseTheReservation()
        {
            var ledger = new WorkAreaLedger();
            var giant = new GiantRobot(RobotCatalog.Sweeper, null);
            giant.Place(new RobotWorkArea(new Vector3Int(0, 199, 0), 16, 16, 1, RobotClass.Sweeper));
            ledger.Track(giant, giant.Area, giant.Reserves);
            Assert.IsTrue(ledger.IsReserved(giant));
            giant.Toggle();
            Assert.IsTrue(giant.Recall());
            Assert.IsTrue(giant.Recalled);
            Assert.IsFalse(giant.Recall(), "nothing to recall twice");
            ledger.Track(giant, giant.Area, giant.Reserves);
            Assert.IsFalse(ledger.IsReserved(giant), "recall ends the reservation");

            var drill = new DrillRobot(12, 3, null);
            drill.Place(new RobotWorkArea(new Vector3Int(0, 199, 0), 8, 8, 4));
            ledger.Track(drill, drill.Area, drill.Reserves);
            Assert.IsTrue(ledger.IsReserved(drill));
            Assert.IsTrue(drill.TryRemove());
            ledger.Track(drill, drill.Area, drill.Reserves);
            Assert.IsFalse(ledger.IsReserved(drill), "removal ends the reservation");
            Assert.AreEqual(0, ledger.Count);

            ledger.Reserve(drill, new RobotWorkArea(new Vector3Int(0, 199, 0), 8, 8, 4));
            Assert.IsTrue(ledger.Release(drill));
            Assert.IsFalse(ledger.Release(drill));
        }
    }
}
