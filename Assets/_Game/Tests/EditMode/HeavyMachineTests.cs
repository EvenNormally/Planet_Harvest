using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using PlanetHarvest.Machines;
using PlanetHarvest.Mining;
using PlanetHarvest.Vehicles;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>Giant mining robots and heavy mining vehicles: the pure parts (limits, strokes, booking, saves, catalog).</summary>
    public class HeavyMachineTests
    {
        private const long Unit = HarvestInventory.CubicMetre;

        /// <summary>A giant work area deep inside the stone core of a test sphere (radius 40, stone below 39).</summary>
        private static RobotWorkArea SmallGiantArea() => new RobotWorkArea(new Vector3Int(0, 28, 0), 12, 10, 4, RobotClass.Giant);

        /// <summary>
        /// Ticks the robot and runs every job it starts to the end at once (the scheduler without a budget) until it
        /// stops working (finished, full or stopped).
        /// </summary>
        private static void RunUntilIdle(GiantRobot robot, VoxelData terrain, int maxStrokes = 10000)
        {
            var mined = new List<Vector3Int>();
            for (int i = 0; i < maxStrokes; i++)
            {
                robot.Advance(GiantRobotSpec.StrokePause, job =>
                {
                    while (job.Running) job.Step(terrain, int.MaxValue, mined);
                    return true;
                });
                if (robot.State != RobotState.Working) return;
            }
        }

        [Test]
        public void WorkAreaLimitsArePerRobotClass()
        {
            var centre = new Vector3Int(0, 40, 0);
            Assert.DoesNotThrow(() => new RobotWorkArea(centre, 32, 32, 16));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => new RobotWorkArea(centre, 33, 8, 4), "Drill robot stays at 32 × 32 × 16.");
            Assert.Throws<System.ArgumentOutOfRangeException>(() => new RobotWorkArea(centre, 64, 64, 32, RobotClass.Drill));
            var giant = new RobotWorkArea(centre, 64, 64, 32, RobotClass.Giant);
            Assert.AreEqual(RobotClass.Giant, giant.Class);
            Assert.AreEqual(0, giant.Contacts.Count, "Giant areas are dug by strokes, not by contacts.");
            Assert.Throws<System.ArgumentOutOfRangeException>(() => new RobotWorkArea(centre, 65, 64, 32, RobotClass.Giant));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => new RobotWorkArea(centre, 64, 64, 33, RobotClass.Giant));
            var drill = new RobotWorkArea(centre, 8, 8, 4);
            Assert.AreEqual(RobotClass.Drill, drill.Class);
            Assert.AreEqual(6 * 16, drill.Contacts.Count, "The drill robot keeps its contact plan.");
            Assert.AreEqual(new RobotClassLimits(64, 64, 32).MaxWidth, RobotClassLimits.Of(RobotClass.Giant).MaxWidth);
        }

        [Test]
        public void GiantStrokesCoverEveryCellOfTheAreaTopLayerFirst()
        {
            var area = SmallGiantArea();
            var strokes = new List<ExcavationShape>();
            GiantRobot.BuildStrokes(area, strokes);
            Assert.Greater(strokes.Count, 0);
            int inside = 0;
            for (int x = -12; x <= 12; x++)
            for (int y = 18; y <= 36; y++)
            for (int z = -12; z <= 12; z++)
            {
                var cell = new Vector3Int(x, y, z);
                if (!area.Contains(cell)) continue;
                inside++;
                bool covered = false;
                foreach (var stroke in strokes) if (stroke.Contains(cell)) { covered = true; break; }
                Assert.IsTrue(covered, $"{cell} lies in no stroke.");
            }
            Assert.Greater(inside, 400);
            float first = Vector3.Dot((strokes[0].From + strokes[0].To) * .5f - (Vector3)area.Centre, area.Up);
            float last = Vector3.Dot((strokes[strokes.Count - 1].From + strokes[strokes.Count - 1].To) * .5f - (Vector3)area.Centre, area.Up);
            Assert.Greater(first, last, "Layers are dug from the top down.");
        }

        [Test]
        public void GiantRobotBooksEveryCellOnceAndNeverDigsOutsideOrProtectedCells()
        {
            var terrain = new VoxelData(40);
            var area = SmallGiantArea();
            var shielded = area.Centre + Vector3Int.down;
            var robot = new GiantRobot(5000, cell => cell == shielded);
            robot.Place(area);
            robot.Advance(10, _ => { Assert.Fail("A stopped robot starts no job."); return false; });
            robot.Toggle();
            Assert.AreEqual(RobotState.Working, robot.State);
            RunUntilIdle(robot, terrain);
            Assert.AreEqual(RobotState.Finished, robot.State);
            Assert.Greater(terrain.RemovedCount, 300);
            Assert.AreEqual(terrain.RemovedCount * Unit, robot.Hopper.Amount, "Every removed cell is booked once.");
            Assert.IsTrue(terrain.IsSolid(shielded), "Protected cells stay.");
            foreach (var cell in terrain.Removed) Assert.IsTrue(area.Contains(cell), $"{cell} lies outside the work area.");
            Assert.AreEqual(robot.StrokeCount, robot.Cursor);
        }

        [Test]
        public void FullHopperWaitsAndTheSameStrokeResumesAfterUnloading()
        {
            var terrain = new VoxelData(40);
            var robot = new GiantRobot(20, null);
            robot.Place(SmallGiantArea());
            robot.Toggle();
            RunUntilIdle(robot, terrain);
            Assert.AreEqual(RobotState.Full, robot.State);
            int cursor = robot.Cursor;
            int removed = terrain.RemovedCount;
            robot.Advance(10, _ => { Assert.Fail("No digging while full."); return false; });
            Assert.AreEqual(removed, terrain.RemovedCount);
            var hopper = new HarvestInventory(100 * Unit);
            robot.Hopper.TransferTo(hopper, MaterialId.Stone);
            RunUntilIdle(robot, terrain);
            Assert.GreaterOrEqual(robot.Cursor, cursor, "The interrupted stroke is resumed, not skipped.");
            Assert.AreEqual(terrain.RemovedCount * Unit, robot.Hopper.Amount + hopper.Amount, "Nothing lost while waiting.");
            Assert.IsFalse(robot.TryRemove(), "A loaded robot cannot be removed.");
        }

        [Test]
        public void ALoadedGiantRobotIsRemovedWithItsWholeHopper()
        {
            var terrain = new VoxelData(40);
            var robot = new GiantRobot(20, null);
            robot.Place(SmallGiantArea());
            robot.Toggle();
            RunUntilIdle(robot, terrain);
            Assert.AreEqual(RobotState.Full, robot.State);
            long load = robot.Hopper.Amount;
            Assert.IsFalse(robot.TryRemove(), "the old rule stays: no removal with load");
            Assert.IsFalse(robot.TryRemove(new HarvestInventory(Unit)), "all or nothing");
            Assert.IsTrue(robot.Placed);
            Assert.AreEqual(load, robot.Hopper.Amount);

            var catcher = new HarvestInventory(100 * Unit);
            Assert.IsTrue(robot.TryRemove(catcher));
            Assert.IsFalse(robot.Placed);
            Assert.IsNull(robot.Job, "no stroke keeps booking into a removed robot");
            Assert.AreEqual(0, robot.Hopper.Amount);
            Assert.AreEqual(terrain.RemovedCount * Unit, catcher.Amount, "every removed cell sits in the catcher once");
        }

        [Test]
        public void GiantRobotsTellNoTakerFromBacklogAndKeepTheirRest()
        {
            var terrain = new VoxelData(40);
            var robot = new GiantRobot(20, null);
            robot.Place(SmallGiantArea());
            robot.Toggle();
            RunUntilIdle(robot, terrain);
            Assert.AreEqual(RobotState.Full, robot.State);
            robot.NoteTakers(MaterialId.Stone);
            Assert.AreEqual(RobotStatus.NoTaker, robot.Status);
            robot.NoteTakers(MaterialId.None);
            Assert.AreEqual(RobotStatus.Backlog, robot.Status);
            Assert.AreEqual(robot.Area.Stand, RobotWorkArea.StandOf(robot.Area.Centre), "unloading is measured from the stand");

            var state = robot.Capture();
            state.state = RobotState.Finished;
            state.refused = 0;
            state.skipped = 2;
            state.hardest = GiantRobotSpec.Hardness + 1;
            Assert.DoesNotThrow(() => GiantRobot.ValidateFleet(new[] { state }, GiantRobotSpec.HopperCapacity));
            var copy = new GiantRobot(GiantRobotSpec.HopperCubicMetres, null);
            copy.Restore(JsonUtility.FromJson<RobotSnapshot>(JsonUtility.ToJson(state)),
                centre => new RobotWorkArea(centre, 12, 10, 4, RobotClass.Giant));
            Assert.AreEqual(2, copy.SkippedStrokes);
            Assert.IsTrue(copy.FinishedWithRest, "fully refused strokes count as rest");
            Assert.AreEqual(RobotStatus.FinishedWithRest, copy.Status);
            state.skipped = -1;
            Assert.Throws<InvalidDataException>(() => GiantRobot.ValidateFleet(new[] { state }, GiantRobotSpec.HopperCapacity));
        }

        [Test]
        public void StoppingCancelsTheRunningStrokeWithoutLosingMaterial()
        {
            var terrain = new VoxelData(40);
            var robot = new GiantRobot(5000, null);
            robot.Place(SmallGiantArea());
            robot.Toggle();
            ExcavationJob started = null;
            robot.Advance(GiantRobotSpec.StrokePause * .5f, _ => { Assert.Fail("The robot waits for its stroke pause."); return false; });
            robot.Advance(GiantRobotSpec.StrokePause, job => { started = job; job.Step(terrain, 400, new List<Vector3Int>()); return true; });
            Assert.IsNotNull(started);
            Assert.AreSame(started, robot.Job);
            robot.Toggle();
            Assert.AreEqual(RobotState.Stopped, robot.State);
            Assert.IsFalse(started.Running);
            Assert.IsNull(robot.Job);
            Assert.AreEqual(0, robot.Cursor, "A cancelled stroke is dug again later.");
            Assert.AreEqual(terrain.RemovedCount * Unit, robot.Hopper.Amount);
        }

        [Test]
        public void FleetSnapshotRoundtripValidationAndBalance()
        {
            var terrain = new VoxelData(40);
            var robot = new GiantRobot(GiantRobotSpec.HopperCubicMetres, null);
            robot.Place(SmallGiantArea(), Vector3.forward);
            robot.Toggle();
            robot.Advance(GiantRobotSpec.StrokePause, job => { while (job.Running) job.Step(terrain, int.MaxValue, new List<Vector3Int>()); return true; });
            var state = JsonUtility.FromJson<RobotSnapshot>(JsonUtility.ToJson(robot.Capture()));
            Assert.AreEqual((int)RobotClass.Giant, state.kind);
            var fleet = new[] { state };
            Assert.DoesNotThrow(() => GiantRobot.ValidateFleet(fleet, GiantRobotSpec.HopperCapacity));
            Assert.AreEqual(robot.Hopper.Amount, GiantRobot.Holding(fleet, MaterialId.Stone));
            Assert.AreEqual(0, GiantRobot.Holding(null, MaterialId.Stone));

            var copy = new GiantRobot(GiantRobotSpec.HopperCubicMetres, null);
            copy.Restore(state, centre => new RobotWorkArea(centre, 12, 10, 4, RobotClass.Giant));
            Assert.AreEqual(robot.Cursor, copy.Cursor);
            Assert.AreEqual(robot.State, copy.State);
            Assert.AreEqual(robot.Hopper.Amount, copy.Hopper.Amount);
            Assert.AreEqual(robot.StrokeCount, copy.StrokeCount);

            var tooMany = new RobotSnapshot[GiantRobotSpec.FleetLimit + 1];
            for (int i = 0; i < tooMany.Length; i++) tooMany[i] = robot.Capture();
            Assert.Throws<InvalidDataException>(() => GiantRobot.ValidateFleet(tooMany, GiantRobotSpec.HopperCapacity));
            var drillKind = robot.Capture();
            drillKind.kind = (int)RobotClass.Drill;
            Assert.Throws<InvalidDataException>(() => GiantRobot.ValidateFleet(new[] { drillKind }, GiantRobotSpec.HopperCapacity));
            var overfull = robot.Capture();
            overfull.hopper[(int)MaterialId.Stone] = GiantRobotSpec.HopperCapacity + Unit;
            Assert.Throws<InvalidDataException>(() => GiantRobot.ValidateFleet(new[] { overfull }, GiantRobotSpec.HopperCapacity));
            var unplaced = new RobotSnapshot { kind = (int)RobotClass.Giant, hopper = new long[HarvestInventory.MaterialSlots] };
            Assert.Throws<InvalidDataException>(() => GiantRobot.ValidateFleet(new[] { unplaced }, GiantRobotSpec.HopperCapacity));
            Assert.DoesNotThrow(() => GiantRobot.ValidateFleet(null, GiantRobotSpec.HopperCapacity));
        }

        [Test]
        public void MiningVehiclesAreHeavyWithBigHoldsAndUnlockLate()
        {
            Assert.AreEqual(2, (int)VehicleKind.GiantDrill, "Vehicle ids are save data: append only.");
            Assert.AreEqual(3, (int)VehicleKind.BucketWheel);
            Assert.AreEqual(System.Enum.GetValues(typeof(VehicleKind)).Length, VehicleBay.Count, "one catalogue entry per vehicle id");
            var drill = VehicleBay.Spec(VehicleKind.GiantDrill);
            var wheel = VehicleBay.Spec(VehicleKind.BucketWheel);
            var hauler = VehicleBay.Spec(VehicleKind.HoverHauler);
            Assert.IsFalse(VehicleBay.Spec(VehicleKind.HoverBike).Heavy);
            Assert.IsFalse(hauler.Heavy);
            // Plan 3.4: the hauler carries 1500 m³ from stage 0 (it had no hold before v17).
            Assert.AreEqual(1500 * Unit, hauler.CargoCapacity);
            Assert.IsTrue(drill.Heavy);
            Assert.IsTrue(wheel.Heavy);
            Assert.AreEqual(VehicleDig.Tunnel, drill.Dig);
            Assert.AreEqual(VehicleDig.Strip, wheel.Dig);
            Assert.AreEqual(1500 * Unit, drill.CargoCapacity);
            // Plan 3.4: the 1:1 excavator holds 6000 m³ at stage 0 (v16: 4000 m³).
            Assert.AreEqual(6000 * Unit, wheel.CargoCapacity);
            Assert.Greater(drill.Price, hauler.Price, "Mid/late game: expensive.");
            Assert.Greater(wheel.Price, drill.Price);
            Assert.Greater(drill.RequiredContracts, VehicleBay.Spec(VehicleKind.HoverBike).RequiredContracts);
            Assert.GreaterOrEqual(drill.CutRadius, 3.5f, "Tunnel of about 8 m.");
            // Plan 3.4: wheel Ø 10 m at stage 0, Ø 13 m from stage 3; the width of the cut comes from the slew.
            Assert.AreEqual(5f, wheel.CutRadius, 1e-4f, "Wheel of 10 m.");
            Assert.AreEqual(6.5f, wheel.CutRadiusAt(3), 1e-4f, "Wheel of 13 m from stage 3.");
            Assert.AreEqual(new Vector2(9, 12), wheel.Footprint, "Tracks 9 x 12 m.");
            Assert.Greater(drill.MountReach, VehicleBay.MountReach, "Big bodies are boarded from further away.");
            Assert.Less(drill.DigSpeed, drill.DriveSpeed);
        }

        [Test]
        public void VehicleCargoIsValidatedAndCountsInTheBalance()
        {
            long[] Cargo(long stone)
            {
                var cargo = new long[HarvestInventory.MaterialSlots];
                cargo[(int)MaterialId.Stone] = stone;
                return cargo;
            }
            var owned = new VehicleSnapshot { owned = true, position = Vector3.up * 100 };
            var vehicles = new[] { new VehicleSnapshot(), new VehicleSnapshot(), owned, new VehicleSnapshot() };
            Assert.DoesNotThrow(() => VehicleBay.Validate(vehicles), "No cargo (older saves) is valid.");
            owned.cargo = new long[0];
            Assert.DoesNotThrow(() => VehicleBay.Validate(vehicles), "An empty array (JSON null) is an empty hold.");
            owned.cargo = Cargo(1500 * Unit);
            Assert.DoesNotThrow(() => VehicleBay.Validate(vehicles));
            Assert.AreEqual(1500 * Unit, VehicleBay.Holding(vehicles, MaterialId.Stone));
            Assert.AreEqual(0, VehicleBay.Holding(vehicles, MaterialId.IronOre));
            Assert.AreEqual(0, VehicleBay.Holding(null, MaterialId.Stone));
            owned.cargo = Cargo(1501 * Unit);
            Assert.Throws<InvalidDataException>(() => VehicleBay.Validate(vehicles), "More than the hold.");
            owned.cargo = Cargo(-Unit);
            Assert.Throws<InvalidDataException>(() => VehicleBay.Validate(vehicles));
            owned.cargo = Cargo(Unit);
            owned.owned = false;
            Assert.Throws<InvalidDataException>(() => VehicleBay.Validate(vehicles), "Cargo without a vehicle.");
            var bike = new VehicleSnapshot { owned = true, position = Vector3.up * 100, cargo = Cargo(Unit) };
            Assert.Throws<InvalidDataException>(() => VehicleBay.Validate(new[] { bike }), "Hover vehicles carry nothing.");
            var roundtrip = JsonUtility.FromJson<VehicleSnapshot>(JsonUtility.ToJson(new VehicleSnapshot { owned = true }));
            Assert.IsTrue(roundtrip.cargo == null || roundtrip.cargo.Length == 0);
        }
    }
}
