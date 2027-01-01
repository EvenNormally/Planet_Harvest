using System.Collections;
using NUnit.Framework;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using PlanetHarvest.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    /// <summary>A finished stage lays out its unlocks and marks them in the menus; a loaded world stays silent.</summary>
    public class UnlockShowPlayTests
    {
        [TearDown]
        public void PutBack()
        {
            Time.timeScale = 1;
            GameDriver.DisposeCurrent();
            UnlockMemory.Reset();
        }

        [UnityTest]
        public IEnumerator AFinishedStageShowsItsCardsAndALoadedOneNothing()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var show = game.Miner.GetComponent<UnlockShow>();
            Assert.IsNotNull(show);
            Assert.IsFalse(show.Running, "nothing after loading");
            Assert.AreEqual(0, UnlockMemory.Current.Count);

            int stage = game.Miner.Elevator.Freight.CompletedContracts + 1;
            Assert.IsTrue(game.Miner.GetComponent<DeveloperMode>().SetCampaignStage(stage));
            yield return Until(() => show.CardsShown > 0);
            Assert.AreEqual(stage, show.Stage);
            Assert.IsTrue(StagePrize.Is(stage, show.Cards[0].Unlock), "the prize comes first");
            Assert.IsTrue(UnlockMemory.Current.IsNew(UnlockFeed.Key(show.Cards[0].Unlock)));
            yield return Until(() => show.CardsShown == Mathf.Min(show.Cards.Count, UnlockTimeline.MaxCards));
            yield return GameDriver.Evidence("freischaltung", 1);

            // A window has the screen: the plate waits and goes on afterwards.
            yield return game.Press(Key.V);
            yield return null;
            Assert.IsFalse(show.Visible, "hidden behind the build plan");
            Assert.IsTrue(show.Running);
            yield return game.Press(Key.Escape);
            yield return Until(() => show.Visible);
            yield return Until(() => !show.Running);
            Assert.IsFalse(show.Visible);

            // A world state that arrives with a later stage (load, join: RestoreFinale ends each of them) is old news.
            int marks = UnlockMemory.Current.Count;
            Assert.IsTrue(game.Miner.GetComponent<DeveloperMode>().SetCampaignStage(stage + 1));
            game.Miner.RestoreFinale(false);
            yield return new WaitForSeconds(UnlockTimeline.StartDelay + .5f);
            Assert.IsFalse(show.Running);
            Assert.AreEqual(marks, UnlockMemory.Current.Count);
        }

        [UnityTest]
        public IEnumerator TheBuildPlanCountsWhatIsNewUntilThePageIsLeft()
        {
            using var game = new GameDriver();
            yield return game.Load();
            int stage = game.Miner.Elevator.Freight.CompletedContracts + 1;
            Assert.IsTrue(game.Miner.GetComponent<DeveloperMode>().SetCampaignStage(stage));
            yield return null;
            yield return null;
            string id = null;
            var cards = new System.Collections.Generic.List<StageUnlock>();
            StageUnlocks.Collect(stage, cards);
            foreach (var unlock in cards)
                if (unlock.IsBuildCard && UnlockMemory.Current.IsNew(UnlockFeed.BuildKey(unlock.Id))) { id = unlock.Id; break; }
            Assert.IsNotNull(id, "the stage adds a card to the plan");
            int category = UI.BuildPanel.CategoryOf(id);

            yield return game.Press(Key.V);
            GameDriver.Require("Baupanel");
            // The click scrolls the card into view; only what was in view counts as seen.
            GameDriver.SelectBuild(id);
            yield return new WaitForSeconds(1.5f);
            var pill = GameDriver.Require("BuildCategory:" + UI.BuildPanel.CategoryId(category));
            Assert.IsTrue(GameDriver.Child(pill, "Neu").GetComponent<CasingBadge>().Shown, "number on the tab");
            Assert.IsTrue(GameDriver.Child(GameDriver.Require("BuildEntry:" + id), "Neu").GetComponent<CasingBadge>().Shown, "word on the card");
            yield return GameDriver.Evidence("bauplan_neu", .2f);

            GameDriver.BuildPanel.ShowCategory(category + 1);
            yield return null;
            Assert.IsFalse(UnlockMemory.Current.IsNew(UnlockFeed.BuildKey(id)), "seen");
            GameDriver.BuildPanel.ShowCategory(category);
            yield return new WaitForSeconds(.4f);
            Assert.IsFalse(GameDriver.Child(GameDriver.Require("BuildEntry:" + id), "Neu").GetComponent<CasingBadge>().Shown);
        }

        private static IEnumerator Until(System.Func<bool> done)
        {
            for (float limit = Time.realtimeSinceStartup + 20; Time.realtimeSinceStartup < limit && !done();) yield return null;
            Assert.IsTrue(done(), "Took too long.");
        }
    }
}
