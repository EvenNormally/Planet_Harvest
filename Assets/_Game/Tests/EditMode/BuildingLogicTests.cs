using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Buildings;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Progression;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>Logic of the single buildings (plan §4): buffer, sorter, survey station, pump hub, depot, workshop.</summary>
    public class BuildingLogicTests
    {
        private const long Unit = BuildingFixture.Unit;

        private static BuildingSnapshot Entry(int id, BuildingKind kind, int x, int y, int level = 0)
        {
            var entry = new BuildingSnapshot
            {
                id = id, kind = (int)kind, address = new GridAddress(0, new Vector2Int(x, y), 0), foot = -.25f, level = level
            };
            if (BuildingCatalog.Get(kind).HasStorage) entry.content = new long[HarvestInventory.MaterialSlots];
            return entry;
        }

        /// <summary>Ledger on site 0 with the given buildings (restored through the save path).</summary>
        private static BuildingLedger Ledger(BuildSites sites, FreightProgram program, params BuildingSnapshot[] buildings)
        {
            var ledger = new BuildingLedger();
            ledger.Restore(new BuildingsSnapshot { nextId = 1, buildings = buildings }, sites.Capture(), program);
            return ledger;
        }

        private static long Total(HarvestInventory inventory) => inventory.Amount;

        // ------------------------------------------------------------------ buffer store

        [Test]
        public void BufferCapacitiesFollowItsLevels()
        {
            Assert.AreEqual(400 * Unit, BufferRules.Capacity(0));
            Assert.AreEqual(1600 * Unit, BufferRules.Capacity(1));
            Assert.AreEqual(6400 * Unit, BufferRules.Capacity(2));
            Assert.AreEqual(12f, BufferRules.IntakeRadius);
            Assert.IsTrue(BufferRules.InReach(12, 7));
            Assert.IsFalse(BufferRules.InReach(12.1f, 7));
            Assert.IsTrue(BufferRules.InReach(15, 18), "a robot with a longer range keeps it");
        }

        [Test]
        public void BufferTakesPartlyAndKeepsEveryUnit()
        {
            var program = BuildingFixture.Program();
            var content = new HarvestInventory(BufferRules.Capacity(0));
            Assert.IsTrue(content.TryAdd(MaterialId.Stone, 390 * Unit));
            var packet = new HarvestInventory(100 * Unit);
            Assert.IsTrue(packet.TryAdd(MaterialId.IronOre, 30 * Unit));
            long before = Total(content) + Total(packet);

            long moved = BufferRules.Accept(content, program, packet, MaterialId.IronOre, 30 * Unit);
            Assert.AreEqual(10 * Unit, moved, "only what fits");
            Assert.AreEqual(20 * Unit, packet.AmountOf(MaterialId.IronOre), "the rest stays in the packet");
            Assert.AreEqual(400 * Unit, content.Amount);
            Assert.AreEqual(before, Total(content) + Total(packet), "nothing vanishes");
            Assert.AreEqual(0, BufferRules.Accept(content, program, packet, MaterialId.IronOre, 30 * Unit), "full");

            // Materials outside the freight program are refused.
            var gold = new HarvestInventory(10 * Unit);
            Assert.IsTrue(gold.TryAdd(MaterialId.Gold, Unit));
            Assert.IsFalse(BufferRules.Takes(program, MaterialId.Gold));
            Assert.AreEqual(0, BufferRules.Accept(new HarvestInventory(10 * Unit), program, gold, MaterialId.Gold, Unit));
            Assert.AreEqual(Unit, gold.Amount);
        }

        [Test]
        public void BufferFeedsChainsAndTheBackpackBothWays()
        {
            var program = BuildingFixture.Program();
            var content = new HarvestInventory(BufferRules.Capacity(0));
            var robot = new HarvestInventory(50 * Unit);
            Assert.IsTrue(robot.TryAdd(MaterialId.Stone, 30 * Unit));
            Assert.IsTrue(robot.TryAdd(MaterialId.Gold, 5 * Unit));
            Assert.AreEqual(30 * Unit, BufferRules.Feed(content, program, robot));
            Assert.AreEqual(5 * Unit, robot.Amount, "gold is not a program material and stays");

            // Source of a chain: only the material the chain's target takes, at most what the hopper holds.
            var hopper = new HarvestInventory(6 * Unit);
            Assert.AreEqual(6 * Unit, BufferRules.Supply(content, hopper, MaterialId.Stone));
            Assert.AreEqual(24 * Unit, content.AmountOf(MaterialId.Stone));
            Assert.AreEqual(0, BufferRules.Supply(content, new HarvestInventory(6 * Unit), MaterialId.Stone, 0));

            // E: a backpack with program material stores it; an empty one takes back what fits.
            var pack = new HarvestInventory(10 * Unit);
            Assert.IsTrue(pack.TryAdd(MaterialId.Soil, 4 * Unit));
            Assert.AreEqual(BufferUse.Stored, BufferRules.Use(content, program, pack, out long moved));
            Assert.AreEqual(4 * Unit, moved);
            Assert.AreEqual(BufferUse.Retrieved, BufferRules.Use(content, program, pack, out moved));
            Assert.AreEqual(10 * Unit, moved, "as much as the backpack holds");
            Assert.AreEqual(18 * Unit, content.Amount);
            Assert.AreEqual(28 * Unit, content.Amount + pack.Amount, "24 stone + 4 soil, nothing lost");
            Assert.AreEqual(BufferUse.Nothing, BufferRules.Use(new HarvestInventory(Unit), program, new HarvestInventory(Unit), out moved));
        }

        [Test]
        public void BufferEndpointAndRobotTakerFollowTheBuilding()
        {
            var program = BuildingFixture.Program();
            var sites = BuildingFixture.Sites();
            var freight = BuildingFixture.Wallet(0, 0, program);
            var ledger = Ledger(sites, program, Entry(1, BuildingKind.Buffer, 4, 4));
            var endpoint = new BuildingEndpoint(ledger, 1, freight) { InletPosition = new Vector3(9, 341, 9) };
            Assert.AreEqual(1, endpoint.EndpointId);
            Assert.AreSame(endpoint, endpoint.Sink);
            Assert.IsTrue(endpoint.Available);
            Assert.IsTrue(endpoint.Takes(MaterialId.Stone));
            Assert.IsFalse(endpoint.Takes(MaterialId.Gold));
            var packet = new HarvestInventory(10 * Unit);
            Assert.IsTrue(packet.TryAdd(MaterialId.Stone, 2 * Unit));
            Assert.AreEqual(2 * Unit, endpoint.Accept(packet, MaterialId.Stone, 2 * Unit));
            Assert.AreEqual(2 * Unit, ledger.Holding(MaterialId.Stone));

            ledger.SetMoving(1, true);
            Assert.IsFalse(endpoint.Available, "out of operation while moving");
            Assert.IsTrue(packet.TryAdd(MaterialId.Stone, Unit));
            Assert.AreEqual(0, endpoint.Accept(packet, MaterialId.Stone, Unit));
            ledger.SetMoving(1, false);

            // Robots: the buffer's centre is (10, 339.75, 10) on the identity planet.
            var takers = new BufferTakers(ledger, sites, program);
            Assert.IsTrue(takers.Takes(MaterialId.Stone, new Vector3(10, 345, 15), 7));
            Assert.IsFalse(takers.Takes(MaterialId.Gold, new Vector3(10, 345, 15), 7));
            Assert.IsFalse(takers.Takes(MaterialId.Stone, new Vector3(30, 340, 10), 7), "20 m away");
            var robot = new HarvestInventory(10 * Unit);
            Assert.IsTrue(robot.TryAdd(MaterialId.IronOre, 3 * Unit));
            Assert.AreEqual(3 * Unit, takers.Feed(robot, new Vector3(10, 345, 15), 7));
            Assert.AreEqual(3 * Unit, ledger.Holding(MaterialId.IronOre));
            Assert.AreEqual(0, robot.Amount);

            Assert.IsTrue(BuildRules.Remove(1, ledger, sites, freight, new HarvestInventory(100 * Unit), out _, out _));
            Assert.IsNull(endpoint.Current);
            Assert.IsFalse(endpoint.Available, "gone with the building");
        }

        // ------------------------------------------------------------------ sorter

        [Test]
        public void SorterPassesEveryMaterialToTheElevatorAndKeepsTheRest()
        {
            var program = BuildingFixture.Program();
            var freight = BuildingFixture.Wallet(0, 0, program);
            var packet = new HarvestInventory(20000 * Unit);
            Assert.IsTrue(packet.TryAdd(MaterialId.Stone, 10000 * Unit));
            long accepted = SorterRules.Accept(freight, packet, MaterialId.Stone, 10000 * Unit);
            Assert.Greater(accepted, 0);
            Assert.Less(accepted, 10000 * Unit, "the container takes only what fits");
            Assert.AreEqual(10000 * Unit - accepted, packet.AmountOf(MaterialId.Stone), "the rest stays in the packet");
            Assert.AreEqual(accepted, freight.AtDock + freight.CabinLoad, "every unit is at the elevator");
            Assert.AreEqual(0, SorterRules.Accept(freight, packet, MaterialId.Gold, Unit), "not deliverable");

            // E at the sorter: the backpack is sorted in at once, also uncoupled.
            var pack = new HarvestInventory(10 * Unit);
            Assert.IsTrue(pack.TryAdd(MaterialId.Soil, 3 * Unit));
            Assert.IsTrue(pack.TryAdd(MaterialId.Gold, Unit));
            long dock = freight.AtDock + freight.CabinLoad;
            var result = SorterRules.Sort(freight, pack);
            Assert.AreEqual(3 * Unit, result.Moved);
            Assert.AreEqual(Unit, pack.Amount, "gold stays");
            Assert.AreEqual(dock + 3 * Unit, freight.AtDock + freight.CabinLoad);
        }

        [Test]
        public void SorterEndpointWorksOnlyWhileCoupled()
        {
            var program = BuildingFixture.Program();
            var sites = BuildingFixture.Sites();
            var freight = BuildingFixture.Wallet(0, 0, program);
            var ledger = Ledger(sites, program, Entry(2, BuildingKind.Sorter, -6, 4));
            var endpoint = new BuildingEndpoint(ledger, 2, freight);
            Assert.IsFalse(endpoint.Available, "not coupled");
            Assert.IsTrue(endpoint.Takes(MaterialId.Soil));
            var packet = new HarvestInventory(10 * Unit);
            Assert.IsTrue(packet.TryAdd(MaterialId.Soil, 2 * Unit));
            Assert.AreEqual(0, endpoint.Accept(packet, MaterialId.Soil, 2 * Unit));

            var ports = new List<int> { 7, 3, 5 };
            var points = new List<Vector3> { new Vector3(4, 0, 0), new Vector3(-4, 0, 0), new Vector3(20, 0, 0) };
            int port = SorterRules.Couple(Vector3.zero, ports, points, SorterRules.CouplingRange);
            Assert.AreEqual(3, port, "tie: the lower port number");
            Assert.AreEqual(0, SorterRules.Couple(new Vector3(0, 30, 0), ports, points, SorterRules.CouplingRange), "out of range");
            Assert.AreEqual(5, SorterRules.Couple(new Vector3(18, 0, 0), ports, points, SorterRules.CouplingRange));
            Assert.IsTrue(ledger.SetLink(2, port));
            Assert.IsTrue(endpoint.Available);
            Assert.AreEqual(2 * Unit, endpoint.Accept(packet, MaterialId.Soil, 2 * Unit));
            Assert.AreEqual(2 * Unit, freight.AtDock + freight.CabinLoad);
            Assert.AreEqual(0, ledger.Holding(MaterialId.Soil), "the sorter itself stores nothing");
        }

        // ------------------------------------------------------------------ survey station

        private sealed class OreField : IOreSource
        {
            public readonly Dictionary<Vector3Int, MaterialId> Cells = new Dictionary<Vector3Int, MaterialId>();
            public MaterialId MaterialAt(Vector3Int cell) => Cells.TryGetValue(cell, out var material) ? material : MaterialId.None;

            public void Block(Vector3Int from, Vector3Int size, MaterialId material)
            {
                for (int x = 0; x < size.x; x++)
                for (int y = 0; y < size.y; y++)
                for (int z = 0; z < size.z; z++)
                    Cells[from + new Vector3Int(x, y, z)] = material;
            }
        }

        [Test]
        public void SurveyAnswersAtOnceAndSkipsMinedFinds()
        {
            var field = new OreField();
            field.Block(new Vector3Int(5, 0, 0), new Vector3Int(2, 2, 2), MaterialId.IronOre);
            field.Cells[new Vector3Int(-10, 0, 0)] = MaterialId.CopperOre;
            field.Cells[new Vector3Int(0, -3, 0)] = MaterialId.Stone;
            var finds = new SurveyFinds();
            finds.Configure(Vector3Int.zero, BuildingFixture.Program(), 0);
            Assert.AreEqual(2, finds.TargetCount, "the program's ores, not stone or soil");
            Vector3 from = new Vector3(.5f, .5f, .5f);

            // Before the list exists: the sampled bearing answers at once.
            Assert.IsTrue(finds.TryNearest(field, from, out var first));
            Assert.AreEqual(MaterialId.IronOre, first.Material);
            Assert.AreEqual(8, first.RestCells);

            for (int i = 0; i < 200 && finds.Cycles == 0; i++) finds.Step(field, SurveyFinds.FrameBudget);
            Assert.AreEqual(1, finds.Cycles, "one pass over both ores");
            Assert.AreEqual(2, finds.Count);
            Assert.IsTrue(finds.TryNearest(field, from, out var nearest));
            Assert.AreEqual(MaterialId.IronOre, nearest.Material);
            Assert.AreEqual(new Vector3Int(5, 0, 0), nearest.Cell);
            Assert.AreEqual(8, nearest.RestCells, "remaining amount in m³");
            Assert.AreEqual(5f, nearest.Distance, 1e-4f);
            Assert.Less(Vector3.Angle(nearest.Direction, Vector3.right), .01f);
            Assert.IsFalse(nearest.RestCapped);

            // The stored iron find was mined: the next stored find answers until the list catches up.
            field.Cells.Remove(new Vector3Int(5, 0, 0));
            Assert.IsTrue(finds.TryNearest(field, from, out var next));
            Assert.AreEqual(MaterialId.CopperOre, next.Material);
            Assert.Less(Vector3.Angle(next.Direction, Vector3.left), .01f);
        }

        [Test]
        public void SurveyLevelTwoMarksTheThreeNearestFinds()
        {
            var field = new OreField();
            foreach (var cell in new[] { new Vector3Int(5, 0, 0), new Vector3Int(0, 15, 0), new Vector3Int(0, 0, -30) })
                field.Cells[cell] = MaterialId.IronOre;
            foreach (var cell in new[] { new Vector3Int(-10, 0, 0), new Vector3Int(-10, 0, 20), new Vector3Int(-10, -20, 0) })
                field.Cells[cell] = MaterialId.CopperOre;
            var finds = new SurveyFinds();
            finds.Configure(Vector3Int.zero, BuildingFixture.Program(), 1);
            Assert.AreEqual(SurveyFinds.LevelTwoRadius, finds.Radius);
            finds.Prime(field, 1000000);
            for (int i = 0; i < 2000 && finds.Cycles == 0; i++) finds.Step(field, SurveyFinds.FrameBudget);
            Assert.AreEqual(6, finds.Count, "three per ore");
            var marks = new SurveyFind[SurveyFinds.MaxMarks];
            Assert.AreEqual(3, finds.Marks(field, new Vector3(.5f, .5f, .5f), marks));
            Assert.AreEqual(new Vector3Int(5, 0, 0), marks[0].Cell);
            Assert.AreEqual(new Vector3Int(-10, 0, 0), marks[1].Cell);
            Assert.AreEqual(new Vector3Int(0, 15, 0), marks[2].Cell);
            Assert.LessOrEqual(marks[0].Distance, marks[1].Distance);
            Assert.LessOrEqual(marks[1].Distance, marks[2].Distance);

            var level1 = new SurveyFinds();
            level1.Configure(Vector3Int.zero, BuildingFixture.Program(), 0);
            Assert.AreEqual(SurveyFinds.LevelOneRadius, level1.Radius);
        }

        // ------------------------------------------------------------------ pump hub

        [Test]
        public void PumpHubShortensThePumpIntervalPerLevel()
        {
            Assert.AreEqual(1.5f, PumpHubRules.Interval(-1, 1.5f), "no hub: unchanged");
            Assert.AreEqual(1.0f, PumpHubRules.Interval(0, 1.5f));
            Assert.AreEqual(0.6f, PumpHubRules.Interval(1, 1.5f));
            Assert.AreEqual(0.6f, PumpHubRules.Interval(5, 1.5f));
            Assert.AreEqual(.8f, PumpHubRules.Interval(0, .8f), "never slower than the base");
            Assert.AreEqual(40f, PumpHubRules.CubicMetresPerMinute(1.5f), 1e-3f);
            Assert.AreEqual(60f, PumpHubRules.CubicMetresPerMinute(1.0f), 1e-3f);
            Assert.AreEqual(100f, PumpHubRules.CubicMetresPerMinute(.6f), 1e-3f);

            WaterPump Pump(int hubLevel)
            {
                var pump = new WaterPump(new WaterReservoir(100), 20, 1.5f);
                pump.SetInterval(PumpHubRules.Interval(hubLevel, pump.BaseIntervalSeconds));
                pump.Build();
                pump.Toggle();
                return pump;
            }
            int Pumped(WaterPump pump, float seconds)
            {
                for (float t = 0; t < seconds - 1e-4f; t += .05f) pump.Advance(.05f);
                return (int)(pump.Tank.Amount / Unit);
            }
            Assert.AreEqual(4, Pumped(Pump(-1), 6.1f), "1.5 s");
            Assert.AreEqual(6, Pumped(Pump(0), 6.1f), "1.0 s");
            Assert.AreEqual(10, Pumped(Pump(1), 6.1f), "0.6 s");
        }

        [Test]
        public void PumpIntervalChangesKeepSavesValid()
        {
            var pump = new WaterPump(new WaterReservoir(100), 20, 1.5f);
            Assert.AreEqual(1.5f, pump.IntervalSeconds);
            Assert.AreEqual(1.5f, pump.BaseIntervalSeconds);
            int revision = pump.Revision;
            pump.SetInterval(.6f);
            Assert.AreEqual(.6f, pump.IntervalSeconds);
            Assert.Greater(pump.Revision, revision);
            Assert.Throws<ArgumentOutOfRangeException>(() => pump.SetInterval(2f), "slower than the base");
            Assert.Throws<ArgumentOutOfRangeException>(() => pump.SetInterval(0));
            Assert.Throws<ArgumentOutOfRangeException>(() => pump.SetInterval(float.NaN));
            Assert.AreEqual(.6f, pump.IntervalSeconds);

            pump.Build();
            pump.Toggle();
            pump.Advance(.5f);
            var state = pump.Capture();
            long reservoir = 100 * Unit, tank = 20 * Unit;
            Assert.DoesNotThrow(() => WaterPump.Validate(state, reservoir, tank, pump.BaseIntervalSeconds));

            // A save made without hub (timer up to 1.5 s) restored with a level-2 hub pumps on the next step.
            var slow = new WaterPump(new WaterReservoir(100), 20, 1.5f);
            slow.Build();
            slow.Toggle();
            slow.Advance(1.2f);
            var saved = slow.Capture();
            Assert.DoesNotThrow(() => WaterPump.Validate(saved, reservoir, tank, 1.5f));
            var fast = new WaterPump(new WaterReservoir(100), 20, 1.5f);
            fast.Restore(saved);
            fast.SetInterval(PumpHubRules.Interval(1, fast.BaseIntervalSeconds));
            fast.Advance(.01f);
            Assert.AreEqual(Unit, fast.Tank.Amount);
            pump.SetInterval(pump.BaseIntervalSeconds);
            Assert.AreEqual(1.5f, pump.IntervalSeconds, "back to the base when the hub goes");
        }

        [Test]
        public void PumpHubLevelComesFromWorkingHubsOnly()
        {
            var program = BuildingFixture.Program();
            var sites = BuildingFixture.Sites();
            Assert.AreEqual(-1, PumpHubRules.LevelOf(new BuildingLedger()));
            var ledger = Ledger(sites, program, Entry(3, BuildingKind.PumpHub, 6, 6, 1));
            Assert.AreEqual(1, PumpHubRules.LevelOf(ledger));
            ledger.SetSwitchedOff(3, true);
            Assert.AreEqual(-1, PumpHubRules.LevelOf(ledger), "a paused hub does not count");
        }

        // ------------------------------------------------------------------ robot depot

        [Test]
        public void DepotLevelSetsTheRobotLimits()
        {
            var program = BuildingFixture.Program();
            var sites = BuildingFixture.Sites();
            Assert.AreEqual(1, DepotRules.Limit(DepotRobot.Precision, DepotRules.LevelOf(new BuildingLedger())));
            Assert.AreEqual(0, DepotRules.Limit(DepotRobot.Sweeper, -1));
            var ledger = Ledger(sites, program, Entry(4, BuildingKind.Depot, -12, -12));
            Assert.AreEqual(0, DepotRules.LevelOf(ledger));
            Assert.AreEqual(3, DepotRules.Limit(DepotRobot.Precision, DepotRules.LevelOf(ledger)));
            Assert.AreEqual(2, DepotRules.Limit(DepotRobot.Sweeper, DepotRules.LevelOf(ledger)));
            Assert.AreEqual(6, DepotRules.Limit(DepotRobot.Giant, DepotRules.LevelOf(ledger)));
            ledger = Ledger(sites, program, Entry(4, BuildingKind.Depot, -12, -12, 1));
            Assert.AreEqual(5, DepotRules.Limit(DepotRobot.Precision, DepotRules.LevelOf(ledger)));
            Assert.AreEqual(4, DepotRules.Limit(DepotRobot.Sweeper, DepotRules.LevelOf(ledger)));
            Assert.AreEqual(6, DepotRules.Limit(DepotRobot.Giant, DepotRules.LevelOf(ledger)));
            Assert.AreEqual(1, DepotRules.HardnessBonus(DepotRobot.Precision, DepotRules.LevelOf(ledger)));
            Assert.AreEqual(5, DepotRules.Limit(DepotRobot.Precision, 9), "clamped to level 2");
        }

        // ------------------------------------------------------------------ workshop

        [Test]
        public void WorkshopExitAndHeavyRange()
        {
            var program = BuildingFixture.Program();
            var sites = BuildingFixture.Sites();
            var site = BuildingFixture.Site(sites);
            var address = new GridAddress(0, new Vector2Int(12, -4), 2);
            Assert.AreEqual(new RectInt(16, -3, WorkshopLayout.ExitDepth, WorkshopLayout.ExitWidth), WorkshopLayout.Exit(address));
            Assert.IsTrue(WorkshopLayout.ExitFree(new BuildingLedger(), address, 0));
            var blocked = Ledger(sites, program, Entry(6, BuildingKind.Survey, 18, -2));
            Assert.IsFalse(WorkshopLayout.ExitFree(blocked, address, 0), "a survey station in the exit");

            Vector3 workshop = WorkshopLayout.OperatorPoint(site, address, 0);
            Assert.IsTrue(WorkshopLayout.InHeavyRange(workshop, workshop + Vector3.right * 80));
            Assert.IsFalse(WorkshopLayout.InHeavyRange(workshop, workshop + Vector3.right * 80.5f));
            Vector3 delivery = WorkshopLayout.DeliveryPoint(site, address, 0);
            Assert.AreEqual(0f, SurfaceGrid.HeightAbovePlane(site, delivery), 1e-3f);
            Assert.IsTrue(WorkshopLayout.Exit(address).Contains(SurfaceGrid.CellOf(site, delivery)));
        }
    }
}
