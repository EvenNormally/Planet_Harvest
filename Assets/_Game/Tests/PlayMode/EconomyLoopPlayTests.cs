using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using PlanetHarvest.Progression;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// ECO-01 (Docs/QA/Gameplay-Abnahme.md): a fresh, regular (no cheats) expedition mines, unloads at the cannon
    /// (the stage keeps what it needs, the rest is sold) and buys an upgrade with the earned credits. The material balance check of the save stays active.
    /// </summary>
    public class EconomyLoopPlayTests
    {
        private const long Unit = HarvestInventory.CubicMetre;

        [UnityTest]
        public IEnumerator Eco01_FreshExpeditionSellsItsSurplusAndBuysAnUpgradeOnce()
        {
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            yield return null;
            var miner = Object.FindFirstObjectByType<EarthMining>();
            var freight = miner.Elevator.Freight;
            Assert.AreEqual(0, freight.Credits);
            // The landing stage asks for 8 m³ of stone: a smaller load only fills its container.
            EarthEquipmentTests.Harvest(miner.Planet, miner.Inventory, MaterialId.Stone, 5);
            var unloaded = freight.Unload(miner.Inventory);
            Assert.AreEqual(5 * Unit, unloaded.Stored, "into the stone container of the stage");
            Assert.AreEqual(0, unloaded.Sold);
            Assert.AreEqual(0, freight.Credits, "a container pays nothing before the shot");
            Assert.AreEqual(0, freight.Unload(miner.Inventory).Moved, "pressing again moves nothing");
            Assert.IsFalse(miner.RequestFire(), "a stage without its containers does not fire");
            // 15 m³ more: 3 complete the container, 12 are sold on the spot.
            EarthEquipmentTests.Harvest(miner.Planet, miner.Inventory, MaterialId.Stone, 15);
            unloaded = freight.Unload(miner.Inventory);
            Assert.AreEqual(3 * Unit, unloaded.Stored);
            Assert.AreEqual(12 * Unit, unloaded.Sold);
            long credits = freight.Credits;
            Assert.AreEqual(freight.Program.Material(MaterialId.Stone).CreditsFor(12 * Unit), credits, "paid at once");
            Assert.AreEqual(unloaded.Credits, credits);
            Assert.AreEqual(12 * Unit, freight.TotalDelivered);
            Assert.AreEqual(MaterialId.Stone, freight.Flying, "the loader fetches the full container");
            Assert.IsFalse(miner.RequestFire(), "soil is still missing");
            yield return null;
            Assert.AreEqual(credits, freight.Credits);

            // Plan 3.3: the first upgrade is the hand drill's stage 1 (per-tool stages replace the shared tempo boni).
            var tools = miner.Equipment.Tools;
            int price = tools.UpgradePrice(MiningTool.Pick);
            Assert.Greater(price, 0);
            Assert.GreaterOrEqual(credits, price, "the first surplus would pay for the first upgrade");
            int cellsBefore = HandToolCatalog.PatternCells(tools.Current(MiningTool.Pick).Pattern, tools.Current(MiningTool.Pick).Cells);
            yield return EarthEquipmentTests.TeleportToBank(miner, Station.StationDesk.ToolStages);
            miner.OpenDesk(Station.StationDesk.ToolStages);
            Assert.IsFalse(miner.ChooseToolLevel(MiningTool.Pick), "but it is sold only after the landing contract");
            Assert.AreEqual(credits, freight.Credits);
            CannonDriver.CompleteStage(miner);
            Assert.AreEqual(1, freight.CompletedContracts);
            Assert.AreEqual(credits + freight.LastArrival.credits, freight.Credits, "the shot pays the stage");
            credits = freight.Credits;
            long delivered = freight.TotalDelivered;
            Assert.IsTrue(miner.ChooseToolLevel(MiningTool.Pick));
            Assert.AreEqual(credits - price, freight.Credits, "charged exactly once");
            Assert.AreEqual(1, tools.Level(MiningTool.Pick));
            Assert.Greater(HandToolCatalog.PatternCells(tools.Current(MiningTool.Pick).Pattern, tools.Current(MiningTool.Pick).Cells),
                cellsBefore, "the drill cuts more per strike");
            long left = freight.Credits;
            if (left < tools.UpgradePrice(MiningTool.Pick)) Assert.IsFalse(miner.ChooseToolLevel(MiningTool.Pick));
            Assert.AreEqual(left, freight.Credits);
            miner.CloseMenu();
            miner.ArriveAt(Station.CrewLocation.Planet);
            yield return null;

            string path = Path.Combine(Application.temporaryCachePath, Guid.NewGuid() + ".gz");
            try
            {
                miner.Crew.Save(path);
                Assert.AreEqual(UI.Localization.Text("crew.saved"), miner.Crew.Status, "balance check passes");
                Assert.IsFalse(ExpeditionSnapshot.Read(path).developer);
                for (int i = 0; i < 2; i++)
                {
                    miner.Crew.Load(path);
                    yield return null;
                    Assert.AreEqual(left, freight.Credits, "reload neither pays nor charges again");
                    Assert.AreEqual(delivered, freight.TotalDelivered);
                    Assert.AreEqual(1, freight.CompletedContracts);
                    Assert.AreEqual(20 * Unit, CannonDriver.Arrived(freight, MaterialId.Stone), "8 m³ in the shot, 12 sold");
                    Assert.AreEqual(1, miner.Equipment.Tools.Level(MiningTool.Pick));
                    Assert.AreEqual(0, miner.Inventory.Amount);
                }
            }
            finally
            {
                File.Delete(path);
                File.Delete(path + ".bak");
            }
        }
    }
}
