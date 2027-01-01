using NUnit.Framework;
using PlanetHarvest.Progression;

namespace PlanetHarvest.Tests
{
    /// <summary>The ten stages after the last contract.</summary>
    public sealed class DismantlePlanTests
    {
        private const long Planet = 170800000;

        [TestCase(0, 1, 10)]
        [TestCase(.0999, 1, 10)]
        [TestCase(.1, 2, 20)]
        [TestCase(.3, 4, 40)]
        [TestCase(.55, 6, 60)]
        [TestCase(.7, 8, 80)]
        [TestCase(.9, 10, 99)]
        [TestCase(.98, 10, 99)]
        [TestCase(1, 10, 99)]
        public void EveryTenPerCentIsAStageAndTheLastEndsWithTheFinale(double mined, int stage, int target)
        {
            var plan = DismantlePlan.At(mined, Planet);
            Assert.IsTrue(plan.Runs);
            Assert.AreEqual(stage, plan.Stage);
            Assert.AreEqual(target, plan.TargetPercent);
            Assert.AreEqual(stage == DismantlePlan.StageCount, plan.IsLast);
            Assert.That(plan.Share, Is.InRange(0f, 1f));
        }

        [Test]
        public void ShareAndRestFollowTheMinedPlanet()
        {
            var plan = DismantlePlan.At(.25, Planet);
            Assert.AreEqual(.5f, plan.Share, 1e-4f);
            Assert.AreEqual(Planet * .05, plan.Remaining, 2);
            Assert.AreEqual(86, plan.Tenths, "8.54 million, rounded up");
            var last = DismantlePlan.At(ExpeditionEnding.MinedThreshold, Planet);
            Assert.AreEqual(1f, last.Share, 1e-4f);
            Assert.LessOrEqual(last.Remaining, 1);
        }

        [Test]
        public void TheNextPremiumComesFromTheMarks()
        {
            var marks = new PlanetMarks(Planet);
            var plan = DismantlePlan.At(.31, Planet, marks);
            Assert.AreEqual(35, plan.NextPercent);
            Assert.AreEqual(DismantlePlan.FivePercentCredits, plan.NextCredits);
            plan = DismantlePlan.At(.36, Planet, marks);
            Assert.AreEqual(40, plan.NextPercent);
            Assert.AreEqual(DismantlePlan.TenPercentCredits, plan.NextCredits);
            Assert.AreEqual(10, DismantlePlan.At(.02, Planet, marks).NextPercent, "5 % still counts in cubic metres");
            Assert.AreEqual(0, DismantlePlan.At(.96, Planet, marks).NextPercent, "only the finale is left");
        }

        [Test]
        public void NothingRunsWithoutAPlanAndTheSignatureTellsStagesApart()
        {
            Assert.IsFalse(default(DismantlePlan).Runs);
            Assert.AreEqual(0, default(DismantlePlan).Signature);
            Assert.AreNotEqual(DismantlePlan.At(.15, Planet).Signature, DismantlePlan.At(.25, Planet).Signature);
            Assert.AreEqual(DismantlePlan.At(.15, Planet).Signature, DismantlePlan.At(.15, Planet).Signature);
        }
    }
}
