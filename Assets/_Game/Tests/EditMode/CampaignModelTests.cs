using System;
using System.IO;
using System.Text;
using NUnit.Framework;
using PlanetHarvest.Progression.Balancing;

namespace PlanetHarvest.Tests
{
    public class CampaignModelTests
    {
        /// <summary>Radii the model compares when the world size is chosen (ENTSCHEIDUNGEN.md #67).</summary>
        private static readonly int[] Candidates = { 48, 64, 80, 96, 120, 144, 150, 160 };
        public const int ChosenRadius = 150;

        [Test]
        public void SoloCampaignOnTheChosenRadiusLastsFifteenToThirtyHours()
        {
            var solo = CampaignModel.Default().Estimate(ChosenRadius, 1);
            Assert.That(solo.TotalHours, Is.InRange(15.0, 30.0), CampaignModel.Table(solo));
            var crew = CampaignModel.Default().Estimate(ChosenRadius, 4);
            Assert.Less(crew.TotalHours, solo.TotalHours, "Four players are faster.");
            Assert.Greater(crew.TotalHours, solo.TotalHours * .4, "Four players share one elevator and the machines.");
        }

        [Test]
        public void ChosenRadiusIsTheLargestCandidateInsideTheThirtyHourCorridor()
        {
            // ENTSCHEIDUNGEN.md #81: the world grows as far as the solo campaign stays within 15-30 h.
            var model = CampaignModel.Default();
            int chosen = -1;
            foreach (int radius in Candidates)
            {
                double hours = model.Estimate(radius, 1).TotalHours;
                if (hours >= 15 && hours <= 30) chosen = radius;
            }
            Assert.AreEqual(ChosenRadius, chosen);
        }

        [Test]
        public void MilestonesMatchTheDesignDocument()
        {
            var solo = CampaignModel.Default().Estimate(ChosenRadius, 1);
            Assert.That(solo.FirstUpgradeMinutes, Is.InRange(10.0, 15.0), "First upgrade after 10-15 minutes.");
            Assert.That(solo.FirstMachineMinutes, Is.InRange(45.0, 90.0), "First larger machine after 45-90 minutes.");
        }

        [Test]
        public void EndgameAcceleratesAndNoActIsMostlyHandCarrying()
        {
            var solo = CampaignModel.Default().Estimate(ChosenRadius, 1);
            Assert.GreaterOrEqual(solo.Acts[solo.Acts.Count - 1].Throughput, 100 * solo.Acts[0].Throughput,
                "The final act ships at least a hundred times faster than the landing (Spieldesign §8).");
            for (int i = 1; i < solo.Acts.Count; i++)
                Assert.LessOrEqual(solo.Acts[i].ManualShare, .5, $"{solo.Acts[i].Name} would feel like farming.");
            foreach (var act in solo.Acts)
                Assert.LessOrEqual(act.Throughput, CampaignModel.Default().EngineCubicMetresPerMinute + 1e-6);
        }

        [Test]
        public void FinaleShipsTheWholePlanetExactlyOnce()
        {
            var solo = CampaignModel.Default().Estimate(ChosenRadius, 1);
            double shipped = 0;
            foreach (var act in solo.Acts) shipped += act.CubicMetres;
            Assert.AreEqual(CampaignModel.FinaleShare * solo.PlanetCubicMetres, shipped, solo.PlanetCubicMetres * 1e-6);
        }

        [Test]
        public void CarryRateFollowsBackpackAndDistance()
        {
            Assert.AreEqual(24 / (2 * 20 / 4.0 + CampaignModel.HandlingSeconds) * 60, CampaignModel.CarryRate(24, 20, 4), 1e-9);
            Assert.Greater(CampaignModel.CarryRate(60, 20, 4), CampaignModel.CarryRate(24, 20, 4));
            Assert.Less(CampaignModel.CarryRate(24, 75, 4), CampaignModel.CarryRate(24, 20, 4));
        }

        /// <summary>Writes Docs/Balancing/KAMPAGNE.md and .csv when PLANET_HARVEST_BALANCING_REPORT names the folder.</summary>
        [Test]
        public void WritesTheBalancingTableOnRequest()
        {
            var model = CampaignModel.Default();
            var text = new StringBuilder();
            foreach (int radius in Candidates)
                text.AppendLine($"{radius};{model.Estimate(radius, 1).TotalHours:0.0};{model.Estimate(radius, 4).TotalHours:0.0}");
            Assert.IsNotEmpty(text.ToString());
            string folder = Environment.GetEnvironmentVariable("PLANET_HARVEST_BALANCING_REPORT");
            if (string.IsNullOrEmpty(folder)) return;
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "KAMPAGNE_RADIEN.csv"), "radius;solo_h;crew4_h\n" + text, new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(folder, "KAMPAGNE_TABELLE.md"),
                CampaignModel.Table(model.Estimate(ChosenRadius, 1)) + "\n" + CampaignModel.Table(model.Estimate(ChosenRadius, 4)), new UTF8Encoding(false));
        }
    }
}
