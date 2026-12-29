using NUnit.Framework;
using PlanetHarvest.Progression;

namespace PlanetHarvest.Tests
{
    public class OnboardingTests
    {
        // The step list moved to Progression/Tutorial (TutorialTests); what the first purchase is stays here.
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
    }
}
