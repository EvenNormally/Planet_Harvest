using NUnit.Framework;
using PlanetHarvest.Core;
using PlanetHarvest.Progression;
using PlanetHarvest.UI;

namespace PlanetHarvest.Tests
{
    /// <summary>Elevator comments, missing mass and the visible quota jump on the way to the finale (ENTSCHEIDUNGEN.md #126).</summary>
    public class FinaleCommentaryTests
    {
        /// <summary>Minable cells of the coast world (r 340 m), as in Docs/Balancing/KAMPAGNE.md.</summary>
        private const double CoastCells = 171_600_000;

        [Test]
        public void ThresholdsRiseAndAllLieBelowTheFinaleTrigger()
        {
            var thresholds = FinaleCommentary.Thresholds;
            for (int i = 1; i < thresholds.Length; i++) Assert.Greater(thresholds[i], thresholds[i - 1]);
            Assert.Less(thresholds[thresholds.Length - 1], ExpeditionEnding.MinedThreshold, "The last comment comes before the finale.");
            Assert.Less(ExpeditionEnding.MinedThreshold - thresholds[thresholds.Length - 1], .0001, "The last comment is in the last crumbs.");
            Assert.AreEqual(.95, thresholds[FinaleCommentary.FinalStretch]);
        }

        [Test]
        public void EachThresholdIsCommentedOnceAndBigJumpsGetOnlyTheHighest()
        {
            Assert.AreEqual(-1, FinaleCommentary.Crossed(0, .2499));
            Assert.AreEqual(0, FinaleCommentary.Crossed(.2499, .25));
            Assert.AreEqual(-1, FinaleCommentary.Crossed(.25, .26), "No second comment for the same threshold.");
            Assert.AreEqual(4, FinaleCommentary.Crossed(.1, .96), "A singularity over several thresholds: one comment, the highest.");
            Assert.AreEqual(8, FinaleCommentary.Crossed(.99, .99495));
            Assert.AreEqual(-1, FinaleCommentary.Crossed(.96, .5), "Falling quota (loaded world) never comments.");
            Assert.AreEqual(-1, FinaleCommentary.Crossed(double.NaN, double.NaN));
            Assert.AreEqual(0, FinaleCommentary.Level(double.NaN));
            Assert.AreEqual(FinaleCommentary.Thresholds.Length, FinaleCommentary.Level(1));
        }

        [Test]
        public void MissingMassCountsDownToTheFinaleAndNeverBelowZero()
        {
            Assert.AreEqual(99.5, FinaleCommentary.MissingPercent(0), 1e-9);
            Assert.AreEqual(4.5, FinaleCommentary.MissingPercent(.95), 1e-9);
            Assert.AreEqual(.0001, FinaleCommentary.MissingPercent(.994999), 1e-9);
            Assert.AreEqual(0, FinaleCommentary.MissingPercent(.996));
            Assert.AreEqual(0, FinaleCommentary.MissingPercent(1));
            Assert.AreEqual(99.5, FinaleCommentary.MissingPercent(double.NaN), 1e-9);
        }

        [Test]
        public void SingularityAndLeviathanBitesJumpVisiblyHandToolsDoNot()
        {
            // Volumes in 1-m³ cells on the coast world: a leviathan bite at the smallest maw (r 16 m) and a dynamite crater (r 3.5 m).
            double bite = 4 / 3.0 * System.Math.PI * 16 * 16 * 16 / CoastCells;
            double crater = 4 / 3.0 * System.Math.PI * 3.5 * 3.5 * 3.5 / CoastCells;
            Assert.IsTrue(FinaleCommentary.IsJump(.5, .5 + bite));
            Assert.IsFalse(FinaleCommentary.IsJump(.5, .5 + crater));
            Assert.IsFalse(FinaleCommentary.IsJump(.5, .4), "A falling quota is no jump.");
            Assert.IsFalse(FinaleCommentary.IsJump(double.NaN, .5));
        }

        [Test]
        public void ShakeGrowsOnlyInTheFinalStretch()
        {
            for (int i = 0; i < FinaleCommentary.FinalStretch; i++) Assert.AreEqual(0, FinaleCommentary.ShakePeak(i));
            float previous = 0;
            for (int i = FinaleCommentary.FinalStretch; i < FinaleCommentary.Thresholds.Length; i++)
            {
                Assert.Greater(FinaleCommentary.ShakePeak(i), previous);
                previous = FinaleCommentary.ShakePeak(i);
            }
            Assert.LessOrEqual(previous, .35f, "Not stronger than the singularity's own implosion shake.");
            Assert.AreEqual(0, FinaleCommentary.ShakePeak(-1));
            Assert.AreEqual(0, FinaleCommentary.ShakePeak(FinaleCommentary.Thresholds.Length));
        }

        [Test]
        public void EveryCommentHasBothLanguagesAndNamesTheMissingMass()
        {
            var previous = Localization.Language;
            try
            {
                foreach (var language in new[] { GameLanguage.German, GameLanguage.English })
                {
                    Localization.Language = language;
                    for (int i = 0; i < FinaleCommentary.Thresholds.Length; i++)
                    {
                        string key = FinaleCommentary.Key(i);
                        Assert.AreNotEqual(key, Localization.Text(key), key + " is missing");
                        string line = Localization.Format("finale.commentLine", Localization.Text(key), FinaleCommentary.MissingPercent(.994999));
                        StringAssert.StartsWith(language == GameLanguage.German ? "Kanone: " : "Cannon: ", line);
                        StringAssert.Contains(Localization.Text(key), line);
                        StringAssert.Contains(.0001.ToString("0.####"), line);
                    }
                }
            }
            finally { Localization.Language = previous; }
        }
    }
}
