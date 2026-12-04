using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using PlanetHarvest.Machines;
using PlanetHarvest.Mining;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    public class DrillRobotTests
    {
        private const long Unit = HarvestInventory.CubicMetre;

        /// <summary>Fake terrain: a set of solid stone cells. Every cut removes the contact and its neighbours.</summary>
        private sealed class FakeTerrain
        {
            public readonly HashSet<Vector3Int> Solid = new HashSet<Vector3Int>();
            public int Removed;

            public int Cut(Vector3Int contact, Vector3 axis, HarvestInventory hopper, System.Predicate<Vector3Int> blocked)
            {
                if (!Solid.Contains(contact)) return 0;
                int count = 0;
                for (int x = -1; x <= 1; x++)
                for (int z = -1; z <= 1; z++)
                {
                    var cell = contact + new Vector3Int(x, 0, z);
                    if (blocked(cell) || !Solid.Contains(cell) || hopper.Free < Unit) continue;
                    Solid.Remove(cell);
                    hopper.TryAdd(MaterialId.Stone, Unit);
                    count++;
                }
                Removed += count;
                return count;
            }
        }

        private static RobotWorkArea Area() => new RobotWorkArea(new Vector3Int(0, 40, 0), 8, 8, 4);

        [Test]
        public void WorkAreaIsExcavatedInTranchesFromTheTop()
        {
            var area = Area();
            Assert.AreEqual(6, area.Tranches);
            Assert.AreEqual(6 * 16, area.Contacts.Count);
            float previous = float.MaxValue;
            for (int layer = 0; layer < area.Tranches; layer++)
            {
                float mean = 0;
                for (int i = 0; i < 16; i++)
                {
                    var contact = area.Contacts[layer * 16 + i];
                    Assert.IsTrue(area.Contains(contact), $"{contact} lies inside the area.");
                    mean += Vector3.Dot((Vector3)(contact - area.Centre), area.Up) / 16;
                }
                Assert.Less(mean, previous, "Each tranche lies below the previous one.");
                previous = mean;
            }
            Assert.IsFalse(area.Contains(area.Centre + Vector3Int.right * 6));
            Assert.IsFalse(area.Contains(area.Centre + Vector3Int.down * 6));
        }

        [Test]
        public void RobotOnlyCutsInsideItsAreaAndNeverProtectedCells()
        {
            var area = Area();
            var terrain = new FakeTerrain();
            for (int x = -8; x <= 8; x++) for (int y = 34; y <= 42; y++) for (int z = -8; z <= 8; z++)
                terrain.Solid.Add(new Vector3Int(x, y, z));
            var shielded = new Vector3Int(1, 40, 1);
            var robot = new DrillRobot(500, .5f, cell => cell == shielded);
            robot.Place(area);
            Assert.AreEqual(RobotState.Stopped, robot.State);
            robot.Advance(10, terrain.Cut);
            Assert.AreEqual(0, terrain.Removed, "A stopped robot does nothing.");
            robot.Toggle();
            robot.Advance(1000, terrain.Cut);
            Assert.AreEqual(RobotState.Finished, robot.State);
            Assert.Greater(terrain.Removed, 0);
            Assert.AreEqual(terrain.Removed * Unit, robot.Hopper.Amount, "Every removed cell is booked once.");
            Assert.IsTrue(terrain.Solid.Contains(shielded));
            Assert.IsTrue(terrain.Solid.Contains(new Vector3Int(8, 40, 8)), "Cells outside the box stay.");
        }

        [Test]
        public void FullHopperPausesUntilUnloadedAndStopKeepsTheCursor()
        {
            var terrain = new FakeTerrain();
            for (int x = -8; x <= 8; x++) for (int y = 34; y <= 42; y++) for (int z = -8; z <= 8; z++)
                terrain.Solid.Add(new Vector3Int(x, y, z));
            // 20 m³: more than one cut of this fake terrain (9 cells), so the stroke after unloading can never fill the
            // hopper again, whatever the exact cell bounds of the work area are (was 6 m³, which only held by geometry).
            var robot = new DrillRobot(20, .5f, _ => false);
            robot.Place(Area());
            robot.Toggle();
            robot.Advance(30, terrain.Cut);
            Assert.AreEqual(RobotState.Full, robot.State);
            int removed = terrain.Removed;
            robot.Advance(30, terrain.Cut);
            Assert.AreEqual(removed, terrain.Removed, "No cutting while full.");
            var pack = new HarvestInventory(100 * Unit);
            robot.Hopper.TransferTo(pack, MaterialId.Stone);
            robot.Advance(.5f, terrain.Cut);
            Assert.AreEqual(RobotState.Working, robot.State);
            int cursor = robot.Cursor;
            robot.Toggle();
            Assert.AreEqual(RobotState.Stopped, robot.State);
            robot.Advance(30, terrain.Cut);
            Assert.AreEqual(cursor, robot.Cursor);
            Assert.AreEqual(terrain.Removed * Unit, robot.Hopper.Amount + pack.Amount);
            Assert.IsFalse(robot.TryRemove(), "A loaded robot cannot be removed.");
        }

        [Test]
        public void SnapshotRoundtripAndValidation()
        {
            var terrain = new FakeTerrain();
            for (int x = -8; x <= 8; x++) for (int y = 34; y <= 42; y++) for (int z = -8; z <= 8; z++)
                terrain.Solid.Add(new Vector3Int(x, y, z));
            var robot = new DrillRobot(40, .5f, _ => false);
            robot.Place(Area());
            robot.Toggle();
            robot.Advance(3.2f, terrain.Cut);
            var json = JsonUtility.ToJson(robot.Capture());
            var state = JsonUtility.FromJson<RobotSnapshot>(json);
            DrillRobot.Validate(state, 40 * Unit, .5f);
            var copy = new DrillRobot(40, .5f, _ => false);
            copy.Restore(state, centre => new RobotWorkArea(centre, 8, 8, 4));
            Assert.AreEqual(robot.Cursor, copy.Cursor);
            Assert.AreEqual(robot.State, copy.State);
            Assert.AreEqual(robot.Hopper.Amount, copy.Hopper.Amount);
            Assert.AreEqual(robot.Hopper.Amount, DrillRobot.Holding(state, MaterialId.Stone));
            state.hopper[(int)MaterialId.Stone] = 41 * Unit;
            Assert.Throws<InvalidDataException>(() => DrillRobot.Validate(state, 40 * Unit, .5f));
            copy.Restore(null, centre => null);
            Assert.IsFalse(copy.Placed);
        }

        private static DrillRobot FullRobot(FakeTerrain terrain, int hopperCubicMetres = 6)
        {
            for (int x = -8; x <= 8; x++) for (int y = 34; y <= 42; y++) for (int z = -8; z <= 8; z++)
                terrain.Solid.Add(new Vector3Int(x, y, z));
            var robot = new DrillRobot(hopperCubicMetres, .5f, _ => false);
            robot.Place(Area());
            robot.Toggle();
            robot.Advance(30, terrain.Cut);
            Assert.AreEqual(RobotState.Full, robot.State);
            return robot;
        }

        [Test]
        public void RemovingALoadedRobotMovesTheWholeHopperIntoTheCatcherFirst()
        {
            var terrain = new FakeTerrain();
            var robot = FullRobot(terrain);
            long load = robot.Hopper.Amount;
            Assert.Greater(load, 0);
            Assert.IsFalse(robot.TryRemove(), "the old rule stays: no removal with load");

            var small = new HarvestInventory(2 * Unit);
            Assert.IsFalse(robot.TryRemove(small), "all or nothing: the catcher is too small");
            Assert.IsTrue(robot.Placed);
            Assert.AreEqual(load, robot.Hopper.Amount);
            Assert.AreEqual(0, small.Amount);

            var ironOnly = new HarvestInventory(100 * Unit, MaterialId.IronOre);
            Assert.IsFalse(robot.TryRemove(ironOnly), "a catcher that refuses the material changes nothing");
            Assert.AreEqual(load, robot.Hopper.Amount);
            Assert.AreEqual(0, ironOnly.Amount);

            var catcher = new HarvestInventory(100 * Unit);
            Assert.IsTrue(robot.TryRemove(catcher));
            Assert.IsFalse(robot.Placed);
            Assert.AreEqual(0, robot.Hopper.Amount);
            Assert.AreEqual(load, catcher.Amount, "every cubic metre moved once");
            Assert.AreEqual(terrain.Removed * Unit, catcher.Amount, "balance: removed cells = catcher");
            Assert.IsFalse(robot.TryRemove(catcher), "nothing left to remove");
        }

        [Test]
        public void NoTakerIsToldApartFromAFullBacklog()
        {
            var robot = FullRobot(new FakeTerrain());
            Assert.AreEqual(MaterialId.Stone, RobotHopper.Untaken(robot.Hopper, m => m == MaterialId.IronOre),
                "only an iron hopper in range: nobody takes the stone");
            Assert.AreEqual(MaterialId.None, RobotHopper.Untaken(robot.Hopper, m => m == MaterialId.Stone));
            Assert.AreEqual(MaterialId.None, RobotHopper.Untaken(new HarvestInventory(Unit), _ => false), "empty hopper");

            robot.NoteTakers(MaterialId.Stone);
            Assert.IsTrue(robot.NoTaker);
            Assert.AreEqual(RobotStatus.NoTaker, robot.Status);
            robot.NoteTakers(MaterialId.None);
            Assert.IsFalse(robot.NoTaker);
            Assert.AreEqual(RobotStatus.Backlog, robot.Status, "a taker in range that is full is a backlog");
            Assert.AreEqual(RobotState.Full, robot.State, "the saved state keeps its values");

            robot.Hopper.TransferTo(new HarvestInventory(100 * Unit), MaterialId.Stone);
            robot.NoteTakers(MaterialId.Stone);
            Assert.IsFalse(robot.NoTaker, "an empty hopper never misses a taker");
            robot.Toggle();
            Assert.AreEqual(RobotStatus.Stopped, robot.Status);
            Assert.AreEqual(RobotStatus.Working, RobotHopper.StatusOf(RobotState.Working, true, false),
                "a working robot keeps working until full");
        }

        [Test]
        public void TooHardCellsMakeFinishedWithRestAndSurviveTheSave()
        {
            var terrain = new FakeTerrain();
            terrain.Solid.Add(new Vector3Int(0, 40, 0));
            var robot = new DrillRobot(40, .5f, _ => false);
            robot.Place(Area());
            robot.NoteRefused(3, 3);
            robot.NoteRefused(2, 2);
            robot.NoteRefused(0, 9);
            Assert.AreEqual(5, robot.RefusedCells);
            Assert.AreEqual(3, robot.HardestRefused);
            robot.Toggle();
            // Stroke-sized steps keep the saved timer below the stroke time (as in the game).
            for (int guard = 0; guard < 1000 && robot.State == RobotState.Working; guard++) robot.Advance(.5f, terrain.Cut);
            Assert.AreEqual(RobotState.Finished, robot.State);
            Assert.IsTrue(robot.FinishedWithRest);
            Assert.AreEqual(RobotStatus.FinishedWithRest, robot.Status);

            var state = JsonUtility.FromJson<RobotSnapshot>(JsonUtility.ToJson(robot.Capture()));
            Assert.AreEqual(5, state.refused);
            Assert.AreEqual(3, state.hardest);
            DrillRobot.Validate(state, 40 * Unit, .5f);
            var copy = new DrillRobot(40, .5f, _ => false);
            copy.Restore(state, centre => new RobotWorkArea(centre, 8, 8, 4));
            Assert.AreEqual(5, copy.RefusedCells);
            Assert.AreEqual(3, copy.HardestRefused);
            Assert.IsTrue(copy.FinishedWithRest);

            state.refused = -1;
            Assert.Throws<InvalidDataException>(() => DrillRobot.Validate(state, 40 * Unit, .5f));
            state.refused = 5;
            state.hardest = RobotHopper.MaxHardness + 1;
            Assert.Throws<InvalidDataException>(() => DrillRobot.Validate(state, 40 * Unit, .5f));

            robot.Place(Area());
            Assert.AreEqual(0, robot.RefusedCells, "a new work area starts without rest");
            Assert.IsFalse(robot.FinishedWithRest);
        }

        [Test]
        public void TheStandFollowsFromTheSavedCentre()
        {
            var area = Area();
            Assert.AreEqual(new Vector3(.5f, 40.5f, .5f), area.Stand);
            Assert.AreEqual(area.Stand, RobotWorkArea.StandOf(area.Centre));
            var state = JsonUtility.FromJson<RobotSnapshot>(JsonUtility.ToJson(new DrillRobot(12, .5f, null).Capture()));
            Assert.AreEqual(0, state.refused, "older saves without the field read as 0");
        }

        [Test]
        public void OlderSavesWithTheShortStrokeStayValid()
        {
            // DrillRobot.asset: 0.8 s → 3.25 s. A timer saved under the old pace is always below 0.8 s.
            var state = new DrillRobot(12, .8f, _ => false).Capture();
            state.timer = .79f;
            Assert.DoesNotThrow(() => DrillRobot.Validate(state, 12 * Unit, 3.25f));
            state.timer = 3.25f;
            Assert.Throws<InvalidDataException>(() => DrillRobot.Validate(state, 12 * Unit, 3.25f));
        }

        [Test]
        public void SavesOfTheFirstReworkWaveStayValidUnderTheShorterStroke()
        {
            // Precision robot (Plan 5.1): 12 m³ every 3 s. A timer saved under the 3.25-s stroke of the first wave stays
            // valid; the robot strokes at once after loading.
            var state = new DrillRobot(12, 3, _ => false).Capture();
            state.timer = 3.2f;
            Assert.DoesNotThrow(() => DrillRobot.Validate(state, 12 * Unit, 3));
            state.timer = DrillRobot.LongestSavedStroke;
            Assert.Throws<InvalidDataException>(() => DrillRobot.Validate(state, 12 * Unit, 3));
        }
    }
}
