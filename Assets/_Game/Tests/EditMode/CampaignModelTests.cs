using System;
using System.IO;
using System.Text;
using NUnit.Framework;
using PlanetHarvest.Progression;
using PlanetHarvest.Progression.Balancing;
using UnityEditor;

namespace PlanetHarvest.Tests
{
    public class CampaignModelTests
    {
        /// <summary>Radii the model compares when the world size is chosen (ENTSCHEIDUNGEN.md #67).</summary>
        private static readonly int[] Candidates = { 48, 64, 80, 96, 120, 144, 150, 160 };
        public const int ChosenRadius = 150;

        private static FreightProgram ShippedProgram() => AssetDatabase
            .LoadAssetAtPath<ElevatorContractSet>("Assets/_Game/ScriptableObjects/ElevatorContracts_Akt1.asset").CreateProgram();

        [Test]
        public void SoloCampaignOnTheChosenRadiusLastsFifteenToThirtyHours()
        {
            var solo = CampaignModel.Default().Estimate(ChosenRadius, 1);
            Assert.That(solo.TotalHours, Is.InRange(15.0, 30.0), CampaignModel.Table(solo));
            var crew = CampaignModel.Default().Estimate(ChosenRadius, 4);
            Assert.Less(crew.TotalHours, solo.TotalHours, "Four players are faster.");
            Assert.Greater(crew.TotalHours, solo.TotalHours * .4, "Four players share the chains and the machines.");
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
        public void MilestonesMakeThePlayerWorkForTheTools()
        {
            // The shipped stages on the shipped world: a quick landing contract, then the tools have to be worked for.
            var solo = CampaignModel.CoastWorld(ShippedProgram()).Estimate(CampaignModel.CoastWorldRadius, 1, CampaignModel.CoastWorldCubicMetres);
            Assert.That(solo.FirstUpgradeMinutes, Is.InRange(6.0, 12.0), "first purchase with the landing contract");
            Assert.That(solo.FirstMachineMinutes, Is.InRange(240.0, 330.0), "first larger machine after four to five and a half hours");
        }

        [Test]
        public void ThePumpsRunBesideTheDiggingAndOnlyTheRestIsWaited()
        {
            var model = CampaignModel.CoastWorld(ShippedProgram());
            var plan = model.Acts[StageGate.FirstEbb - 1];
            Assert.AreEqual(12000, plan.WaterCubicMetres, 1e-6);
            Assert.AreEqual(200, plan.PumpCubicMetresPerMinute, 1e-6, "two shore pumps without a hub");
            var act = model.Estimate(CampaignModel.CoastWorldRadius, 1, CampaignModel.CoastWorldCubicMetres).Acts[StageGate.FirstEbb - 1];
            Assert.AreEqual(60, act.WaterMinutes, 1e-6);
            Assert.That(act.WaitMinutes, Is.InRange(0.0, act.WaterMinutes));
            Assert.AreEqual(act.HaulMinutes + act.OtherMinutes + act.WaitMinutes, act.Minutes, 1e-9);
            Assert.Less(act.CubicMetres, plan.WaterCubicMetres, "water is no part of the planet's volume");
            // Twice the pumps halve the run time.
            plan.PumpCubicMetresPerMinute *= 2;
            var faster = model.Estimate(CampaignModel.CoastWorldRadius, 1, CampaignModel.CoastWorldCubicMetres).Acts[StageGate.FirstEbb - 1];
            Assert.AreEqual(30, faster.WaterMinutes, 1e-6);
            Assert.LessOrEqual(faster.Minutes, act.Minutes);
        }

        [Test]
        public void TheCoastWorldRefusesAnotherStageList()
        {
            Assert.Throws<ArgumentNullException>(() => CampaignModel.CoastWorld(null));
            Assert.Throws<ArgumentException>(() => CampaignModel.CoastWorld(TestFreight.Act1()));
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
            // Round trip = fill time C / R + way there and back + unloading (plan section 4); R = 50 m³/min (hand drill).
            Assert.AreEqual(24 / (24 / (50 / 60.0) + 2 * 20 / 4.0 + CampaignModel.UnloadSeconds) * 60,
                CampaignModel.CarryRate(24, 20, 4, 50), 1e-9);
            Assert.Greater(CampaignModel.CarryRate(60, 20, 4, 50), CampaignModel.CarryRate(24, 20, 4, 50));
            Assert.Less(CampaignModel.CarryRate(24, 75, 4, 50), CampaignModel.CarryRate(24, 20, 4, 50));
            Assert.Greater(CampaignModel.CarryRate(24, 20, 4, 350), CampaignModel.CarryRate(24, 20, 4, 50), "a faster tool ships more");
            Assert.Less(CampaignModel.CarryRate(24, 20, 4, 50), 50, "never more than the tool cuts");
        }

        [Test]
        public void UplinkDeliversTheBetterOfStandingAndCommuting()
        {
            // Plan section 4, middle example: R 9 m³/s, C 250 m³, U 5 m³/s, way T = 2·170/10.4 + 1.55 s.
            double way = CampaignModel.WaySeconds(170, 10.4);
            double commuting = 9.0 * 250 / (250 + (9 - 5) * way) * 60;
            Assert.AreEqual(commuting, CampaignModel.DeliveryRate(250, 540, 170, 10.4, 5, out var limit), 1e-9);
            Assert.AreEqual(Bottleneck.Uplink, limit);
            // A small backpack does not pay the way back: standing at the uplink rate is better (C < U·T).
            Assert.AreEqual(5 * 60, CampaignModel.DeliveryRate(20, 540, 170, 10.4, 5, out _), 1e-9);
            // An uplink faster than the tool: the tool's raw rate, the backpack is only a buffer.
            Assert.AreEqual(1320, CampaignModel.DeliveryRate(1100, 1320, 227, 10.4, 40, out limit), 1e-9);
            Assert.AreEqual(Bottleneck.Mining, limit);
            Assert.AreEqual(250 / 4.0, CampaignModel.FillSeconds(250, 540, 5), 1e-9);
            Assert.IsTrue(double.IsPositiveInfinity(CampaignModel.FillSeconds(1100, 1320, 40)));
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
