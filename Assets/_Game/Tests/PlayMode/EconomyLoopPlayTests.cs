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
    /// ECO-01 (Docs/QA/Gameplay-Abnahme.md): a fresh, regular (no cheats) expedition mines, sorts, ships a partial
    /// load and buys an upgrade with the earned credits. The material balance check of the save stays active.
    /// </summary>
    public class EconomyLoopPlayTests
    {
        private const long Unit = HarvestInventory.CubicMetre;

        [UnityTest]
        public IEnumerator Eco01_FreshExpeditionShipsAPartialLoadAndBuysAnUpgradeOnce()
        {
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            yield return null;
            var miner = Object.FindFirstObjectByType<EarthMining>();
            var freight = miner.Elevator.Freight;
            Assert.AreEqual(0, freight.Credits);
            EarthEquipmentTests.Harvest(miner.Planet, miner.Inventory, MaterialId.Stone, 10);
            var unloaded = freight.Unload(miner.Inventory);
            Assert.AreEqual(10 * Unit, unloaded.Moved, "sorted into the stone container");
            Assert.AreEqual(0, freight.Unload(miner.Inventory).Moved, "pressing again moves nothing");
            Assert.IsTrue(miner.RequestShip(MaterialId.Stone), "partial container");
            miner.RequestShip(MaterialId.Stone);
            float limit = Time.time + 30;
            while (freight.TotalDelivered < 10 * Unit && Time.time < limit) yield return null;
            Assert.AreEqual(10 * Unit, freight.TotalDelivered);
            long credits = freight.Credits;

            var upgrades = miner.Equipment.Upgrades;
            int price = upgrades.NextPrice(UpgradeAxis.Speed);
            Assert.GreaterOrEqual(credits, price, "the first partial load pays for the first upgrade");
            float repeat = upgrades.RepeatSeconds(1);
            miner.OpenMenu(FieldMenu.Workshop);
            Assert.IsTrue(miner.ChooseUpgrade(UpgradeAxis.Speed));
            Assert.AreEqual(credits - price, freight.Credits, "charged exactly once");
            Assert.AreEqual(1, upgrades.Level(UpgradeAxis.Speed));
            Assert.Less(upgrades.RepeatSeconds(1), repeat, "the drill strikes faster");
            long left = freight.Credits;
            if (left < upgrades.NextPrice(UpgradeAxis.Speed)) Assert.IsFalse(miner.ChooseUpgrade(UpgradeAxis.Speed));
            Assert.AreEqual(left, freight.Credits);
            miner.CloseMenu();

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
                    Assert.AreEqual(10 * Unit, freight.TotalDelivered);
                    Assert.AreEqual(1, upgrades.Level(UpgradeAxis.Speed));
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
