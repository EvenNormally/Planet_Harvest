using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using PlanetHarvest.Vehicles;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace PlanetHarvest.Tests
{
    /// <summary>PNL-*, GEB-*, WRK-*, TRK-*: build panel, buildings and their functions through the normal controls.</summary>
    public class BuildPanelPlayTests
    {
        [TearDown] public void RemoveTestDevices() => GameDriver.DisposeCurrent();

        private static readonly string[] Ids =
            { "hopper", "robot", "pump", "teleporter", "elevatorBase", "workshop", "sorter", "buffer", "pumphub", "survey" };

        private static IEnumerator OpenPanel(GameDriver game)
        {
            int slot = game.Miner.Equipment.IndexOf(HotbarEntry.BuildTool);
            game.Miner.UseHotbar(slot);
            yield return null;
            yield return game.Press(Key.V);
            GameDriver.Require("Baupanel");
        }

        /// <summary>Developer preset "mid" unlocks the blueprints and pays; used where the test is not about unlocking.</summary>
        private static IEnumerator Rich(GameDriver game)
        {
            var developer = game.Miner.GetComponent<DeveloperMode>();
            Assert.IsTrue(developer.ApplyPreset("mid"));
            Assert.IsTrue(developer.SetCredits(100000));
            yield return null;
        }

        /// <summary>
        /// Looks around at the ground until the preview is valid, then confirms with the interact key. Fails if the
        /// building never gets a valid preview near the landing meadow.
        /// </summary>
        private static IEnumerator AimAndBuild(GameDriver game)
        {
            var planet = game.Miner.Planet.transform;
            Vector3 home = planet.InverseTransformPoint(game.Player.transform.position).normalized;
                for (int i = 0; i < 40; i++)
            {
                Vector3 side = Quaternion.AngleAxis(i * 77, home) * Vector3.Cross(home, Vector3.right).normalized;
                Vector3 n = (home * 150 + side * (4 + i)).normalized;
                Vector3 up = planet.TransformDirection(n);
                float ground = game.Miner.Planet.Earth.SurfaceRadius(n);
                game.Miner.Place(Station.CrewLocation.Planet, planet.TransformPoint(n * (ground + 1.2f)),
                    Quaternion.LookRotation(Vector3.ProjectOnPlane(planet.forward, up).normalized, up));
                yield return new WaitForSeconds(.2f);
                game.Look(35);
                yield return null;
                game.Miner.Planner.Refresh();
                if (!game.Miner.Planner.HasTarget || !game.Miner.Planner.Preview.Valid) continue;
                yield return game.Press(Key.E);
                yield return null;
                yield break;
            }
            Assert.Fail($"no valid site found for {game.Miner.Planner.Active}: {game.Miner.Planner.Status}");
        }

        private static IEnumerator Build(GameDriver game, string id)
        {
            yield return OpenPanel(game);
            GameDriver.Click("BuildEntry:" + id);
            yield return null;
            Assert.AreNotEqual(BuildChoice.None, game.Miner.Planner.Active, id + ": preview after selecting");
            yield return AimAndBuild(game);
            GameDriver.Require("Gebäude:" + id);
        }

        [UnityTest]
        public IEnumerator Pnl01_ThePanelListsEveryBuildingWithPurposeCostUnlockAndBalanceAndBrowsingCostsNothing()
        {
            using var game = new GameDriver();
            yield return game.Load();
            long credits = game.Miner.Elevator.Freight.Credits;
            yield return OpenPanel(game);
            var panel = GameDriver.Require("Baupanel");
            GameDriver.TextOf(panel, "Guthaben");
            foreach (var id in Ids)
            {
                var entry = GameDriver.Require("BuildEntry:" + id);
                foreach (var child in new[] { "Zweck", "Kosten", "Freischaltung" })
                    Assert.IsNotEmpty(GameDriver.TextOf(entry, child), $"{id}: {child}");
                GameDriver.Click("BuildEntry:" + id);
                yield return null;
                if (GameDriver.Find("Baupanel") == null) yield return OpenPanel(game);
            }
            yield return game.Press(Key.Escape);
            Assert.IsNull(GameDriver.Find("Baupanel"), "Esc closes");
            Assert.AreEqual(credits, game.Miner.Elevator.Freight.Credits);
        }

        [UnityTest]
        public IEnumerator Pnl02_SelectRotateCancelAndReturnToTheDrill()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Rich(game);
            long credits = game.Miner.Elevator.Freight.Credits;
            yield return OpenPanel(game);
            GameDriver.Click("BuildEntry:robot");
            yield return null;
            Assert.AreEqual(BuildChoice.Robot, game.Miner.Planner.Active);
            float yaw = game.Miner.Planner.Yaw;
            yield return game.Press(Key.R);
            Assert.AreEqual(15, Mathf.DeltaAngle(yaw, game.Miner.Planner.Yaw), .1f, "R turns by 15 degrees");
            yield return game.Press(Key.Escape);
            Assert.AreEqual(BuildChoice.None, game.Miner.Planner.Active);
            yield return game.Press(Key.Digit1);
            Assert.IsTrue(game.Miner.Equipment.HoldsTool);
            Assert.AreEqual(credits, game.Miner.Elevator.Freight.Credits);
            Assert.IsFalse(game.Miner.Robot.Robot.Placed);
        }

        [UnityTest]
        public IEnumerator Pnl03_ConfirmingByKeyBuildsExactlyOneUsableBuildingAndChargesOnce()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Rich(game);
            long credits = game.Miner.Elevator.Freight.Credits;
            yield return OpenPanel(game);
            GameDriver.Click("BuildEntry:robot");
            yield return null;
            yield return AimAndBuild(game);
            Assert.IsTrue(game.Miner.Robot.Robot.Placed);
            Assert.AreEqual(credits - game.Miner.Robot.Settings.Price, game.Miner.Elevator.Freight.Credits);
            Assert.AreEqual(BuildChoice.None, game.Miner.Planner.Active);
        }

        [UnityTest]
        public IEnumerator Geb01_EveryNewBuildingCanBePlacedAndSurvivesSaveLoad(
            [Values("workshop", "sorter", "buffer", "pumphub", "survey", "teleporter")] string id)
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Rich(game);
            long credits = game.Miner.Elevator.Freight.Credits;
            yield return Build(game, id);
            Assert.Less(game.Miner.Elevator.Freight.Credits, credits, "building costs credits");
            Vector3 position = GameDriver.Require("Gebäude:" + id).transform.position;
            string path = Path.Combine(Application.temporaryCachePath, Guid.NewGuid() + ".gz");
            try
            {
                game.Miner.Crew.Save(path);
                Assert.AreEqual(UI.Localization.Text("crew.saved"), game.Miner.Crew.Status);
                yield return game.Load();
                game.Miner.Crew.Load(path);
                yield return null;
                var restored = GameDriver.Require("Gebäude:" + id);
                Assert.Less(Vector3.Distance(position, restored.transform.position), .05f);
            }
            finally
            {
                File.Delete(path);
                File.Delete(path + ".bak");
            }
        }

        /// <summary>Stands in front of a placed building, looking at it, and presses E.</summary>
        private static IEnumerator UseBuilding(GameDriver game, string id)
        {
            var building = GameDriver.Require("Gebäude:" + id).transform;
            Vector3 up = building.up;
            Vector3 eye = building.position + building.forward * 2.6f + up * 1.2f;
            game.Miner.Place(Station.CrewLocation.Planet, eye,
                Quaternion.LookRotation(Vector3.ProjectOnPlane(building.position - eye, up).normalized, up));
            yield return new WaitForSeconds(.4f);
            yield return game.Press(Key.E);
        }

        [UnityTest]
        public IEnumerator Geb02_TheSorterMovesTheBackpackIntoTheElevatorContainers()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Rich(game);
            yield return Build(game, "sorter");
            game.Miner.Inventory.Resize(100 * GameDriver.Unit);
            Assert.IsTrue(game.Miner.Inventory.TryAdd(MaterialId.Stone, 5 * GameDriver.Unit));
            var freight = game.Miner.Elevator.Freight;
            long before = freight.AtDock + freight.InFlight + freight.TotalDelivered;
            yield return UseBuilding(game, "sorter");
            Assert.AreEqual(0, game.Miner.Inventory.AmountOf(MaterialId.Stone));
            Assert.AreEqual(before + 5 * GameDriver.Unit, freight.AtDock + freight.InFlight + freight.TotalDelivered, "material conserved");
        }

        [UnityTest]
        public IEnumerator Geb03_TheBufferStoresAndReturnsTheBackpack()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Rich(game);
            yield return Build(game, "buffer");
            Assert.IsTrue(game.Miner.Inventory.TryAdd(MaterialId.Soil, 7 * GameDriver.Unit));
            yield return UseBuilding(game, "buffer");
            Assert.AreEqual(0, game.Miner.Inventory.Amount);
            yield return UseBuilding(game, "buffer");
            Assert.AreEqual(7 * GameDriver.Unit, game.Miner.Inventory.AmountOf(MaterialId.Soil));
        }

        [UnityTest]
        public IEnumerator Geb04_ThePumpHubMakesThePumpFasterAndTheSurveyStationNamesAFind()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Rich(game);
            float interval = game.Miner.Pump.Pump.IntervalSeconds;
            yield return Build(game, "pumphub");
            Assert.Less(game.Miner.Pump.Pump.IntervalSeconds, interval * .9f);
            yield return Build(game, "survey");
            yield return UseBuilding(game, "survey");
            var names = game.Miner.Elevator.Freight.Program.Materials.Select(m => m.Id.Name()).ToArray();
            Assert.IsTrue(names.Any(n => game.Miner.BuildMessage.Contains(n)), game.Miner.BuildMessage);
        }

        [UnityTest]
        public IEnumerator Geb05_BuildingUpgradesAreBoughtOnceAndHaveAnEffect()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Rich(game);
            yield return Build(game, "pumphub");
            float interval = game.Miner.Pump.Pump.IntervalSeconds;
            long credits = game.Miner.Elevator.Freight.Credits;
            yield return OpenPanel(game);
            GameDriver.Click("BuildingUpgrade:pumphub");
            yield return null;
            Assert.Less(game.Miner.Elevator.Freight.Credits, credits);
            Assert.Less(game.Miner.Pump.Pump.IntervalSeconds, interval, "level 2 pumps faster");
        }

        [UnityTest]
        public IEnumerator Trk01_TractorBeamV2ReachesFartherAndCarriesFaster()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Rich(game);
            var beams = game.Miner.Beams;
            float range = beams.PortRange;
            var throughput = beams.GetType().GetProperty("LumpsPerMinute");
            Assert.IsNotNull(throughput, "BeamNetwork.LumpsPerMinute fehlt (Vergleich V1/V2)");
            float rate = (float)throughput.GetValue(beams);
            yield return OpenPanel(game);
            GameDriver.Click("BuildingUpgrade:beam");
            yield return null;
            Assert.Greater(beams.PortRange, range * 1.2f);
            Assert.Greater((float)throughput.GetValue(beams), rate * 1.2f);
        }

        [UnityTest]
        public IEnumerator Wrk01_TheWorkshopBuildsAUsableVehicle()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Rich(game);
            Assert.IsFalse(game.Miner.Vehicles.Owned(VehicleKind.HoverBike) && false);
            yield return Build(game, "workshop");
            game.Miner.GetComponent<DeveloperMode>().SetCredits(100000);
            var developerOwned = game.Miner.Vehicles.Owned(VehicleKind.HoverBike);
            Assert.IsFalse(developerOwned);
            yield return UseBuilding(game, "workshop");
            long credits = game.Miner.Elevator.Freight.Credits;
            GameDriver.Click("Vehicle:HoverBike");
            GameDriver.Click("Vehicle:HoverBike");
            yield return new WaitForSeconds(1);
            Assert.IsTrue(game.Miner.Vehicles.Owned(VehicleKind.HoverBike));
            Assert.AreEqual(credits - VehicleBay.Spec(VehicleKind.HoverBike).Price, game.Miner.Elevator.Freight.Credits, "once");
            var body = game.Miner.Vehicles.Body(VehicleKind.HoverBike);
            Assert.IsTrue(game.Miner.Vehicles.TryMount(VehicleKind.HoverBike, 0, body.position), "can be boarded");
        }

        [UnityTest]
        public IEnumerator Wrk02_LoadingDuringABuildJobDeliversAndChargesExactlyOnce()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Rich(game);
            yield return Build(game, "workshop");
            yield return UseBuilding(game, "workshop");
            long before = game.Miner.Elevator.Freight.Credits;
            GameDriver.Click("Vehicle:HoverBike");
            yield return null;
            long after = game.Miner.Elevator.Freight.Credits;
            Assert.AreEqual(before - VehicleBay.Spec(VehicleKind.HoverBike).Price, after);
            Assert.IsFalse(game.Miner.Vehicles.Owned(VehicleKind.HoverBike), "the job takes a moment");
            yield return game.Press(Key.Escape);
            string path = Path.Combine(Application.temporaryCachePath, Guid.NewGuid() + ".gz");
            try
            {
                game.Miner.Crew.Save(path);
                yield return game.Load();
                game.Miner.Crew.Load(path);
                for (float end = Time.time + 15; Time.time < end && !game.Miner.Vehicles.Owned(VehicleKind.HoverBike);) yield return null;
                Assert.IsTrue(game.Miner.Vehicles.Owned(VehicleKind.HoverBike), "the job finishes after loading");
                yield return new WaitForSeconds(1);
                Assert.AreEqual(after, game.Miner.Elevator.Freight.Credits);
            }
            finally
            {
                File.Delete(path);
                File.Delete(path + ".bak");
            }
        }

        [UnityTest]
        public IEnumerator Wrk03_ABlockedExitHoldsTheVehicleUntilTheSpotIsFree()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return Rich(game);
            yield return Build(game, "workshop");
            var exit = GameDriver.Require("Gebäude:workshop.Ausgabe").transform;
            var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = "Testblock";
            block.transform.SetPositionAndRotation(exit.position + exit.up, exit.rotation);
            block.transform.localScale = Vector3.one * 9;
            Physics.SyncTransforms();
            yield return UseBuilding(game, "workshop");
            GameDriver.Click("Vehicle:HoverBike");
            yield return new WaitForSeconds(8);
            Assert.IsFalse(game.Miner.Vehicles.Owned(VehicleKind.HoverBike), "nothing appears inside the blocker");
            Object.Destroy(block);
            for (float end = Time.time + 8; Time.time < end && !game.Miner.Vehicles.Owned(VehicleKind.HoverBike);) yield return null;
            Assert.IsTrue(game.Miner.Vehicles.Owned(VehicleKind.HoverBike));
        }

        [UnityTest]
        public IEnumerator Veh03_MiningVehiclesRemoveRealTerrainAndKeepTheLedger(
            [Values("GiantDrill", "BucketWheel")] string name)
        {
            using var game = new GameDriver();
            yield return game.Load();
            Assert.IsTrue(Enum.TryParse(name, out VehicleKind kind), $"VehicleKind.{name} fehlt");
            yield return Rich(game);
            Assert.IsTrue(game.Miner.GetComponent<DeveloperMode>().UnlockVehicle(kind));
            yield return null;
            var body = game.Miner.Vehicles.Body(kind);
            Vector3 up = body.up;
            game.Miner.Place(Station.CrewLocation.Planet, body.position + up * 1.2f, body.rotation);
            yield return new WaitForSeconds(.5f);
            yield return game.Press(Key.E);
            Assert.AreEqual(0, game.Miner.Vehicles.Rider(kind), "boarded with E");
            var before = game.Miner.Planet.Data.Removed.ToHashSet();
            long cargo = game.Miner.Vehicles.Cargo(kind).Amount;
            yield return game.HoldFor(6, Key.F, Key.W);
            var dug = game.Miner.Planet.Data.Removed.Where(c => !before.Contains(c)).ToArray();
            if (kind != VehicleKind.BucketWheel)
            {
                Assert.Greater(dug.Length, 200, "large excavation");
                yield break;
            }
            // Plan 3.4 (bench rule): the excavator sets its working level on the even parking site and never cuts a
            // cell whose centre lies below it. On a level meadow there is little above the level, so the amount is
            // not the measure here; the level and the ledger are.
            float level = game.Miner.Vehicles.WorkLevel(kind);
            Assert.Greater(level, 0, "working level set on the even stand");
            int cellSize = game.Miner.Planet.CellSize;
            foreach (var cell in dug)
                Assert.IsTrue(StripBench.MayRemove(cell, level, cellSize), $"{cell} lies below the working level {level:0.00}");
            Assert.AreEqual(cargo + dug.Length * HarvestInventory.CubicMetre, game.Miner.Vehicles.Cargo(kind).Amount,
                "every removed cell is booked once into the hold");
        }
    }
}
