using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Buildings;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets.Placement;
using UnityEngine;
using Gate = PlanetHarvest.Progression.StageGate;

namespace PlanetHarvest.Tests
{
    /// <summary>The build panel catalogue (plan §4, test contract) and the per-building tables.</summary>
    public class BuildingCatalogTests
    {
        /// <summary>Ids of <c>Docs/QA/Testvertrag.md</c> and the plan's catalogue.</summary>
        private static readonly string[] ContractIds =
            { "hopper", "robot", "pump", "teleporter", "elevatorBase", "workshop", "sorter", "buffer", "pumphub", "survey" };
        private static readonly string[] PlanIds =
        {
            "route", "hopper", "mast", "hovernode", "workshop", "robot", "survey", "buffer", "silo", "greatstore", "dock", "collector", "teleporter", "depot", "pump", "pumphub", "floatpump",
            "suctiontower", "balltank", "waterbeam", "sweeper", "sorter", "merger", "dronesender", "dronereceiver", "giant", "hangar", "elevatorBase",
            // furniture (#545)
            "bench", "plantpot", "table", "armchair", "lamp", "planttree", "flowerbed", "trampoline", "airhockey", "foosball"
        };

        [Test]
        public void TheCatalogueHasOneEntryPerPanelIdWithItsKeys()
        {
            var seen = new HashSet<string>();
            foreach (var entry in BuildingCatalog.Entries)
            {
                Assert.IsTrue(seen.Add(entry.Id), $"{entry.Id} twice");
                Assert.AreEqual("building." + entry.Id, entry.NameKey);
                Assert.AreEqual("building." + entry.Id + ".purpose", entry.PurposeKey);
                Assert.AreEqual("building." + entry.Id + ".ports", entry.PortsKey);
                Assert.AreEqual(entry.Id != "elevatorBase", entry.Selectable, entry.Id);
            }
            CollectionAssert.AreEquivalent(PlanIds, seen);
            foreach (var id in ContractIds) Assert.IsTrue(BuildingCatalog.TryGet(id, out _), id);
            Assert.IsFalse(BuildingCatalog.TryGet("Workshop", out _), "ids are case-sensitive");
        }

        [Test]
        public void GridBuildingsHaveStableKindsAndFootprintsOfTwoMetreCells()
        {
            // Save and network format: never renumber.
            Assert.AreEqual(1, (int)BuildingKind.Workshop);
            Assert.AreEqual(2, (int)BuildingKind.Survey);
            Assert.AreEqual(3, (int)BuildingKind.Buffer);
            Assert.AreEqual(4, (int)BuildingKind.Teleporter);
            Assert.AreEqual(5, (int)BuildingKind.Depot);
            Assert.AreEqual(6, (int)BuildingKind.PumpHub);
            Assert.AreEqual(7, (int)BuildingKind.Sorter);
            Assert.AreEqual(8, (int)BuildingKind.Hangar);
            Assert.AreEqual(9, (int)BuildingKind.ShorePump);
            Assert.AreEqual(10, (int)BuildingKind.FloatPump);
            Assert.AreEqual(11, (int)BuildingKind.SuctionTower);
            Assert.AreEqual(12, (int)BuildingKind.BallTank);
            Assert.AreEqual(13, (int)BuildingKind.Merger);
            Assert.AreEqual(14, (int)BuildingKind.DroneSender);
            Assert.AreEqual(15, (int)BuildingKind.DroneReceiver);
            Assert.AreEqual(16, (int)BuildingKind.Silo);
            Assert.AreEqual(17, (int)BuildingKind.GreatStore);
            Assert.AreEqual(18, (int)BuildingKind.CargoDock);
            Assert.AreEqual(19, (int)BuildingKind.CollectorStation);
            var cells = new Dictionary<string, Vector2Int>
            {
                ["workshop"] = new Vector2Int(7, 6), ["survey"] = new Vector2Int(2, 2), ["buffer"] = new Vector2Int(2, 2),
                ["teleporter"] = new Vector2Int(2, 2), ["depot"] = new Vector2Int(3, 3), ["pumphub"] = new Vector2Int(2, 2),
                ["sorter"] = new Vector2Int(2, 2), ["hangar"] = new Vector2Int(3, 3), ["pump"] = new Vector2Int(2, 2),
                ["floatpump"] = new Vector2Int(3, 3), ["suctiontower"] = new Vector2Int(3, 3), ["balltank"] = new Vector2Int(2, 2),
                ["merger"] = new Vector2Int(2, 2), ["dronesender"] = new Vector2Int(3, 3), ["dronereceiver"] = new Vector2Int(3, 3),
                ["silo"] = new Vector2Int(2, 2), ["greatstore"] = new Vector2Int(4, 4),
                ["dock"] = new Vector2Int(4, 4), ["collector"] = new Vector2Int(3, 3),
                // Furniture (#545) is the first to stand on a single cell; the air hockey table takes two.
                ["bench"] = new Vector2Int(1, 1), ["plantpot"] = new Vector2Int(1, 1), ["table"] = new Vector2Int(1, 1),
                ["armchair"] = new Vector2Int(1, 1), ["lamp"] = new Vector2Int(1, 1), ["planttree"] = new Vector2Int(1, 1),
                ["flowerbed"] = new Vector2Int(1, 1), ["trampoline"] = new Vector2Int(1, 1), ["airhockey"] = new Vector2Int(1, 2),
                ["foosball"] = new Vector2Int(1, 1)
            };
            foreach (var entry in BuildingCatalog.Entries)
            {
                Assert.AreEqual(cells.ContainsKey(entry.Id), entry.IsGrid, entry.Id);
                if (!entry.IsGrid)
                {
                    Assert.AreEqual(BuildingKind.None, entry.Kind, entry.Id);
                    Assert.IsNull(entry.Footprint, entry.Id);
                    continue;
                }
                Assert.AreSame(entry, BuildingCatalog.Get(entry.Kind));
                Assert.AreEqual(cells[entry.Id], entry.Cells, entry.Id);
                Assert.AreEqual(new Vector2(entry.Cells.x * 2, entry.Cells.y * 2), entry.Footprint.Size, entry.Id);
                Assert.AreEqual(entry.Size, entry.Footprint.Size);
                Assert.AreEqual(FootprintShape.Rectangle, entry.Footprint.Shape);
                Assert.AreEqual(PlacementAlign.PlanetUp, entry.Footprint.Align);
                Assert.AreEqual(UndergroundRule.KeepWithSupports, entry.Footprint.Underground, "grid buildings wait for the player");
                Assert.AreEqual(entry.Kind == BuildingKind.FloatPump ? GroundLoss.Floats : GroundLoss.Pauses, entry.GroundLoss, entry.Id);
                if (entry.Kind == BuildingKind.FloatPump) continue; // stands on the water: no slope, no foundation
                Assert.That(entry.Footprint.MaxSlope, Is.InRange(10f, 30f));
                Assert.That(entry.Footprint.MaxFoundation, Is.InRange(1f, 3f));
            }
            Assert.IsNull(BuildingCatalog.Get(BuildingKind.None));
            Assert.IsNull(BuildingCatalog.Get((BuildingKind)99));
            Assert.AreEqual(30f, BuildingCatalog.Get(BuildingKind.Hangar).Footprint.Clearance, "30 m of free sky");
            var workshop = BuildingCatalog.Get(BuildingKind.Workshop);
            Assert.AreEqual(new Vector2Int(3, 6), workshop.Reserved, "apron 3 × 6 cells");
            Assert.AreEqual(new Vector2(14, 12), workshop.Size, "walk-in hall 14 × 12 m");
            Assert.AreEqual(WorkshopLayout.HallCells, workshop.Cells, "catalogue and hall geometry agree");
            Assert.AreEqual(WorkshopLayout.ApronCells, workshop.Reserved);
            Assert.AreEqual(15f, workshop.Footprint.MaxSlope);
            Assert.AreEqual(2f, workshop.Footprint.MaxFoundation);
            Assert.AreEqual(6f, workshop.Footprint.Clearance);
            Assert.AreEqual(new Vector2Int(WorkshopLayout.ExitDepth, WorkshopLayout.ExitWidth), workshop.Reserved, "old exit constants follow");
        }

        [Test]
        public void TheConstructionCategoryIsAppendedAndHoldsNoBuilding()
        {
            // Panel and save numbers stay; the construction kit lives in ConstructionCatalog.
            Assert.AreEqual(0, (int)BuildingCategory.Logistics);
            Assert.AreEqual(1, (int)BuildingCategory.Vehicles);
            Assert.AreEqual(2, (int)BuildingCategory.Robots);
            Assert.AreEqual(3, (int)BuildingCategory.Resources);
            Assert.AreEqual(4, (int)BuildingCategory.Base);
            Assert.AreEqual(5, (int)BuildingCategory.Construction);
            foreach (var entry in BuildingCatalog.Entries)
                Assert.AreNotEqual(BuildingCategory.Construction, entry.Category, entry.Id);
        }

        [Test]
        public void ALegacyWorkshopKeepsItsOldFootprintAndExit()
        {
            var address = new GridAddress(0, new Vector2Int(12, -4), 2);
            Assert.AreEqual(new Vector2Int(4, 5), BuildingCatalog.LegacyWorkshopCells);
            Assert.AreEqual(new Vector2Int(4, 3), BuildingCatalog.LegacyWorkshopReserved);
            Assert.AreEqual(new Vector2Int(4, 5), BuildingCatalog.CellsOf(BuildingKind.Workshop, BuildingFlags.LegacyWorkshop));
            Assert.AreEqual(new Vector2Int(7, 6), BuildingCatalog.CellsOf(BuildingKind.Workshop, BuildingFlags.SwitchedOff));
            Assert.AreEqual(new Vector2Int(2, 2), BuildingCatalog.CellsOf(BuildingKind.Buffer, BuildingFlags.LegacyWorkshop),
                "the flag means nothing on other kinds");
            Assert.AreEqual(new RectInt(16, -3, 4, 3), BuildingCatalog.ReservedCells(BuildingKind.Workshop, address, BuildingFlags.LegacyWorkshop),
                "the exit of version 18");
            Assert.AreEqual(new RectInt(19, -4, 3, 6), BuildingCatalog.ReservedCells(BuildingKind.Workshop, address, BuildingFlags.None));
            Assert.AreEqual(BuildingCatalog.ReservedCells(BuildingKind.Workshop, address),
                BuildingCatalog.ReservedCells(BuildingKind.Workshop, address, BuildingFlags.None));
        }

        [Test]
        public void PricesUnlocksAndStorageFollowThePlan()
        {
            void Levels(string id, int[] prices, int[] unlocks)
            {
                Assert.IsTrue(BuildingCatalog.TryGet(id, out var entry), id);
                Assert.AreEqual(prices.Length, entry.Tiers, id);
                for (int i = 0; i < prices.Length; i++)
                {
                    Assert.AreEqual(prices[i], entry.Price(i), $"{id} level {i + 1}");
                    Assert.AreEqual(unlocks[i], entry.UnlockContracts(i), $"{id} level {i + 1}");
                }
            }
            Levels("hopper", new[] { 30, 120, 480, 1920 }, new[] { Gate.Landing, Gate.FirstEbb, Gate.GreatEbb, Gate.DrySea });
            Levels("mast", new[] { 40, 160, 640, 2560 }, new[] { Gate.Landing, Gate.FirstEbb, Gate.GreatEbb, Gate.DrySea });
            Levels("hovernode", new[] { 2560 }, new[] { Gate.DrySea });
            Levels("workshop", new[] { 120 }, new[] { Gate.Workshop });
            Levels("robot", new[] { 300 }, new[] { Gate.RobotWorks });
            Levels("survey", new[] { 350, 2500 }, new[] { Gate.RobotWorks, Gate.GreatEbb });
            Levels("buffer", new[] { 250, 1500, 9000 }, new[] { Gate.RobotWorks, Gate.OpenPit, Gate.AlloySmelter });
            Levels("teleporter", new[] { 500 }, new[] { Gate.Workshop });
            Levels("depot", new[] { 400, 4000 }, new[] { Gate.Workshop, Gate.OpenPit });
            Levels("pump", new[] { 60 }, new[] { Gate.Suction });
            Levels("pumphub", new[] { 300, 1200 }, new[] { Gate.FirstEbb, Gate.GreatEbb });
            Levels("floatpump", new[] { 1500, 8000 }, new[] { Gate.FirstEbb, Gate.GreatEbb });
            Levels("suctiontower", new[] { 12000, 45000 }, new[] { Gate.GreatEbb, Gate.DrySea });
            Levels("balltank", new[] { 200, 1500 }, new[] { Gate.Suction, Gate.FirstEbb });
            Levels("sweeper", new[] { 600 }, new[] { Gate.RobotWorks });
            Levels("sorter", new[] { 600 }, new[] { Gate.RobotWorks });
            Levels("giant", new[] { 3000 }, new[] { Gate.RobotWorks });
            Levels("hangar", new[] { 6000, 40000, 150000 }, new[] { Gate.GreatEbb, Gate.DrySea, Gate.CoreBore });
            Assert.IsTrue(BuildingCatalog.TryGet("sweeper", out var sweeper));
            Assert.IsTrue(sweeper.NeedsDepot);
            var buffer = BuildingCatalog.Get(BuildingKind.Buffer);
            Assert.AreEqual(400 * HarvestInventory.CubicMetre, buffer.StorageVolume(0));
            Assert.AreEqual(1600 * HarvestInventory.CubicMetre, buffer.StorageVolume(1));
            Assert.AreEqual(6400 * HarvestInventory.CubicMetre, buffer.StorageVolume(2));
            Assert.AreEqual(250 + 1500, buffer.Invested(1));
            Assert.AreEqual(SorterRules.StorageCubicMetres * HarvestInventory.CubicMetre, BuildingCatalog.Get(BuildingKind.Sorter).StorageVolume(0),
                "waiting room for every material at once");
        }

        [Test]
        public void UpgradeLinesCoverTheBeamLicenceAndEveryBuildingWithLevels()
        {
            var lines = new List<string>(BuildingCatalog.UpgradeLines);
            Assert.Contains("beam", lines, "BuildingUpgrade:beam (Trk01)");
            Assert.Contains("pumphub", lines, "BuildingUpgrade:pumphub (Geb05)");
            foreach (var entry in BuildingCatalog.Entries)
                Assert.AreEqual(entry.Upgradeable, lines.Contains(entry.Id), entry.Id);
            foreach (var line in lines)
                if (line != "beam") Assert.IsTrue(BuildingCatalog.TryGet(line, out var entry) && entry.Upgradeable, line);
        }

        [Test]
        public void LimitsFollowContractsAndTheDepot()
        {
            int Limit(string id, int contracts, int depot)
            {
                Assert.IsTrue(BuildingCatalog.TryGet(id, out var entry), id);
                return BuildingCatalog.Limit(entry, contracts, depot);
            }
            Assert.AreEqual(1, Limit("teleporter", Gate.GreatEbb - 1, -1));
            Assert.AreEqual(2, Limit("teleporter", Gate.GreatEbb, -1));
            Assert.AreEqual(8, Limit("sorter", 0, -1));
            Assert.AreEqual(2, Limit("hangar", Gate.Count, 1));
            Assert.AreEqual(1024, Limit("mast", 0, -1));
            Assert.AreEqual(1, Limit("robot", 0, -1));
            Assert.AreEqual(3, Limit("robot", 0, 0));
            Assert.AreEqual(5, Limit("robot", 0, 1));
            Assert.AreEqual(0, Limit("sweeper", 9, -1));
            Assert.AreEqual(2, Limit("sweeper", 9, 0));
            Assert.AreEqual(4, Limit("sweeper", 9, 1));
            Assert.AreEqual(6, Limit("giant", 9, -1));
            Assert.AreEqual(6, Limit("giant", 9, 1));
            Assert.AreEqual(2, BuildingCatalog.MaxLimit(BuildingCatalog.Get(BuildingKind.Teleporter)));
            Assert.AreEqual(1, BuildingCatalog.MaxLimit(BuildingCatalog.Get(BuildingKind.PumpHub)));

            Assert.AreEqual(-1, DepotRules.LevelOf(new BuildingLedger()));
        }

        [Test]
        public void HangarLevelsMatchThePlanTable()
        {
            var one = HangarTiers.Tier(0);
            Assert.AreEqual(2, one.Drones);
            Assert.AreEqual(200f, one.SearchRadius);
            Assert.AreEqual(14f, one.FlightSpeed);
            Assert.AreEqual(90f, one.CubicMetresPerMinute);
            Assert.AreEqual(30, one.BufferCubicMetres);
            Assert.AreEqual(3, one.Hardness);
            var two = HangarTiers.Tier(1);
            Assert.AreEqual(4, two.Drones);
            Assert.AreEqual(400f, two.SearchRadius);
            Assert.AreEqual(240f, two.CubicMetresPerMinute);
            Assert.AreEqual(4, two.Hardness);
            var three = HangarTiers.Tier(2);
            Assert.AreEqual(6, three.Drones);
            Assert.IsTrue(float.IsPositiveInfinity(three.SearchRadius), "planet-wide");
            Assert.AreEqual(28f, three.FlightSpeed);
            Assert.AreEqual(600f, three.CubicMetresPerMinute);
            Assert.AreEqual(200, three.BufferCubicMetres);
            Assert.AreEqual(5, three.Hardness);
            Assert.AreEqual(three.Drones, HangarTiers.Tier(7).Drones, "clamped");
            Assert.AreEqual(12, HangarTiers.MaxHangars * HangarTiers.Tier(2).Drones, "at most twelve drones");
        }

        [Test]
        public void KeptFreeCellsLieOnTheLeftSideForEveryTurn()
        {
            var entry = BuildingCatalog.Get(BuildingKind.Workshop);
            for (int turns = 0; turns < 4; turns++)
            {
                var address = new GridAddress(0, new Vector2Int(3, -7), turns);
                RectInt occupied = SurfaceGrid.Cells(address, entry.Cells);
                RectInt exit = BuildingCatalog.ReservedCells(BuildingKind.Workshop, address);
                Assert.AreEqual(18, exit.width * exit.height, $"turns {turns}: 3 × 6 cells");
                Assert.IsFalse(BuildingLedger.Overlaps(occupied, exit), $"turns {turns}");
                Vector2Int right = SurfaceGrid.RightAxis(turns), forward = SurfaceGrid.ForwardAxis(turns);
                Vector2 offset = exit.center - occupied.center;
                Assert.Less(offset.x * right.x + offset.y * right.y, 0, $"turns {turns}: on the left side");
                Assert.AreEqual(0f, offset.x * forward.x + offset.y * forward.y, 1e-4f, $"turns {turns}: centred on the depth");
                // Touching: one cell further towards the building overlaps it.
                var shifted = new RectInt(exit.position + right, exit.size);
                Assert.IsTrue(BuildingLedger.Overlaps(occupied, shifted), $"turns {turns}: adjacent");
            }
            Assert.AreEqual(0, BuildingCatalog.ReservedCells(BuildingKind.Buffer, new GridAddress(0, Vector2Int.zero, 0)).width);
        }
    }
}
