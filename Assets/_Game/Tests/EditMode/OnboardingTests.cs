using NUnit.Framework;
using PlanetHarvest.Progression;

namespace PlanetHarvest.Tests
{
    public class OnboardingTests
    {
        private Core.GameLanguage previous;

        // The texts are localized; these checks read the German wording.
        [SetUp] public void German() { previous = UI.Localization.Language; UI.Localization.Language = Core.GameLanguage.German; }
        [TearDown] public void Restore() => UI.Localization.Language = previous;
        private static string Step(long carried = 0, long lift = 0, long delivered = 0, int contracts = 0, long credits = 0,
            int upgrades = 0, bool beam = false, bool chain = false, bool stageFull = false) =>
            Onboarding.NextStep(new OnboardingState(carried, lift, delivered, contracts, credits, 20, upgrades, beam, chain, stageFull: stageFull));

        [Test]
        public void FirstStepSaysClickNotHold()
        {
            // Plan 3.3: a click is one cut; holding mines continuously only with the suction trunk.
            StringAssert.Contains("LMB", Step());
            StringAssert.DoesNotContain("Halte LMB", Step());
            StringAssert.Contains("Saugrüssel", Step());
        }

        [Test]
        public void FirstPurchasePointsAtTheCheapestToolStage()
        {
            var tools = new Player.MiningTools();
            Assert.AreEqual(long.MaxValue, Onboarding.CheapestToolStage(tools, HandToolTests.Wallet(0, 1000)), "nothing is on sale before the first shot");
            long cheapest = Onboarding.CheapestToolStage(tools, HandToolTests.Wallet(StageGate.Landing, 0));
            Assert.AreEqual(Player.MiningTools.StagePrice(Player.MiningTool.Pick, 1), cheapest, "hand drill stage 1 after the landing contract");
            Assert.Greater(cheapest, 0);
            Assert.AreEqual(0, Onboarding.ToolStagesBought(tools));
            Assert.IsTrue(tools.Upgrade(Player.MiningTool.Pick, HandToolTests.Wallet(StageGate.Landing, cheapest), true));
            Assert.AreEqual(1, Onboarding.ToolStagesBought(tools), "a bought tool stage counts as the first upgrade");
        }

        [Test]
        public void GuidesThroughTheCoreLoopInOrder()
        {
            StringAssert.Contains("LMB", Step());
            StringAssert.Contains("Annahme-Trichter", Step(carried: 3));
            string fill = Step(lift: 5);
            StringAssert.Contains("Kapseln", fill, "first fill the stage");
            StringAssert.Contains("Landevertrag", fill);
            Assert.AreEqual(fill, Step(delivered: 10), "a sale does not replace the stage");
            Assert.AreEqual(fill, Step(delivered: 10, credits: 500), "no shop tip before the first shot");
            StringAssert.Contains("Feuerpult", Step(lift: 32, stageFull: true), "every capsule full: fire");
            StringAssert.Contains("Sammle Credits", Step(delivered: 32, contracts: 1, credits: 5, stageFull: true), "only the first shot is explained");
            StringAssert.Contains("Sammle Credits", Step(delivered: 32, contracts: 1, credits: 5));
            StringAssert.Contains("Teleportiere zur Station", Step(delivered: 32, contracts: 1, credits: 25));
            string beam = Step(delivered: 32, contracts: 1, upgrades: 1, beam: true);
            StringAssert.Contains("Quelle", beam, "a chain starts at a source");
            StringAssert.Contains("Port", beam, "and ends at the elevator");
            Assert.IsNull(Step(delivered: 32, contracts: 1, upgrades: 1, beam: true, chain: true), "Basics done: no more nagging");
        }

        [Test]
        public void TheFirstBuildingIsExplainedUntilItsWindowWasOpened()
        {
            Assert.AreEqual(UI.Localization.Text("tip.building"),
                Onboarding.NextStep(new OnboardingState(0, 0, 50, 3, 10, 20, 1, false, false, true)));
            Assert.IsNull(Onboarding.NextStep(new OnboardingState(0, 0, 50, 3, 10, 20, 1, false, false)));
        }
    }
}
