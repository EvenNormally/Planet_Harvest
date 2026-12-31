using System.Collections;
using System.IO;
using NUnit.Framework;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using PlanetHarvest.Progression;
using PlanetHarvest.UI;
using UnityEngine;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    /// <summary>The marks of the planet in the running game: paid once each, never again after a load.</summary>
    public class PlanetMarksPlayTests
    {
        private const long Unit = HarvestInventory.CubicMetre;

        // The other PlayMode tests run without the premiums (AutosaveSuspension); here they are the subject.
        [SetUp]
        public void PayPremiums() => EarthMining.MarkPremiumsSuspended = false;

        [TearDown]
        public void HoldPremiums() => EarthMining.MarkPremiumsSuspended = true;

        [UnityTest, Timeout(600000)]
        public IEnumerator EveryMarkIsPaidExactlyOnceAlsoAfterALoad()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            var freight = miner.Elevator.Freight;
            var marks = miner.Marks;
            Assert.IsNotNull(marks);
            Assert.AreEqual(miner.Planet.Data.InitialCount, marks.InitialCells);
            yield return null;
            Assert.AreEqual(0, miner.MarksPaid);

            int start = marks.Level(miner.Planet.Data.RemovedCount);
            // Over 100, 150 and 200 m³ in one frame: three marks at once.
            var pack = new HarvestInventory(1000 * Unit);
            EarthEquipmentTests.Harvest(miner.Planet, pack, MaterialId.Stone, 210);
            int level = marks.Level(miner.Planet.Data.RemovedCount);
            Assert.GreaterOrEqual(level - start, 3);
            int due = marks.CreditsBetween(start, level);
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
                if (pack.AmountOf((MaterialId)m) > 0) freight.Load(pack, (MaterialId)m);
            long credits = freight.Credits;
            yield return null;
            yield return null;
            Assert.AreEqual(level - start, miner.MarksPaid);
            Assert.AreEqual(due, miner.MarkCreditsPaid);
            Assert.AreEqual(credits + due, freight.Credits);
            yield return new WaitForSeconds(.5f);
            Assert.AreEqual(credits + due, freight.Credits, "not a second time");

            string path = Path.Combine(Application.temporaryCachePath, "ph-marken-test.json");
            try
            {
                miner.Crew.Save(path);
                Assert.IsTrue(File.Exists(path), miner.Crew.Status);
                miner.Crew.Load(path);
                yield return new WaitForSeconds(1);
                Assert.AreEqual(credits + due, miner.Elevator.Freight.Credits, "nothing is paid again after a load: " + miner.Crew.Status);
                Assert.AreEqual(level - start, miner.MarksPaid);
            }
            finally { if (File.Exists(path)) File.Delete(path); }
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator TheLogbookOpensFromThePauseMenuAndShowsEveryPage()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            var hud = Object.FindFirstObjectByType<EarthHud>();
            yield return new WaitForSeconds(1);
            Assert.IsNotNull(hud.Progress.Page, "the logbook knows this expedition");
            Assert.AreNotEqual(0, hud.Progress.Page.biomes, "the start biome is entered without a message");
            miner.OpenMenu(FieldMenu.Pause);
            yield return null;
            GameDriver.Click("Pause:Logbuch");
            yield return null;
            Assert.AreEqual(FieldMenu.Logbook, miner.Menu);
            for (int page = 0; page < Logbook.PageCount; page++)
            {
                hud.LogbookView.Choose((LogPage)page);
                yield return null;
                Assert.AreEqual((LogPage)page, hud.LogbookView.Chosen);
            }
            yield return game.Press(UnityEngine.InputSystem.Key.Escape);
            // Like the guide and the settings opened from the pause menu: Esc leaves into the game (EarthMining.OpenMenu).
            Assert.AreEqual(FieldMenu.Closed, miner.Menu, "Esc closes the logbook");
        }
    }
}
