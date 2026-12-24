using NUnit.Framework;
using PlanetHarvest.Logistics;
using PlanetHarvest.Machines;
using PlanetHarvest.Progression;
using PlanetHarvest.Progression.Balancing;
using UnityEditor;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Robots through beam chains (plan sections 5.2, 6.3 and 9.2): field clearance times, mixed chains and the opt-in
    /// rule of the campaign model. Plan values are checked with ± 2 %.
    /// </summary>
    public class LogisticsBalanceTests
    {
        private static FreightProgram Program() => UnityEditor.AssetDatabase
            .LoadAssetAtPath<ElevatorContractSet>("Assets/_Game/ScriptableObjects/ElevatorContracts_Akt1.asset").CreateProgram();

        private const string BeamPath = "Assets/_Game/ScriptableObjects/TractorBeam.asset";
        /// <summary>Feld B of plan section 5.2: 32 × 32 × 2 m of soil.</summary>
        private const double FieldB = 32 * 32 * 2;
        /// <summary>Precision area used on Feld B (8 × 8 × 2 m).</summary>
        private const double PrecisionArea = 8 * 8 * 2;

        private static void AssertWithin(double expected, double actual, string message) =>
            Assert.AreEqual(expected, actual, expected * .02, message);

        [Test]
        public void StepAndTierRatesMatchTheAssetAndTheTierTable()
        {
            var settings = AssetDatabase.LoadAssetAtPath<BeamSettings>(BeamPath);
            Assert.IsNotNull(settings, BeamPath);
            Assert.AreEqual(settings.StepSeconds, LogisticsBalance.StepSeconds, 1e-6, "Model step = TractorBeam.asset");
            Assert.AreEqual(120, LogisticsBalance.ChainRate(BeamTiers.MkI), 1e-6);
            Assert.AreEqual(480, LogisticsBalance.ChainRate(BeamTiers.MkII), 1e-6);
            Assert.AreEqual(1920, LogisticsBalance.ChainRate(BeamTiers.MkIII), 1e-6);
            Assert.AreEqual(CampaignModel.ChainCubicMetresPerMinute, LogisticsBalance.ChainRate(BeamTiers.MkI), 1e-6,
                "The old model's chain is a Mk I chain");
        }

        [Test]
        public void LicenceFollowsTheContracts()
        {
            Assert.AreEqual(BeamTiers.MkI, LogisticsBalance.LicensedTier(0));
            Assert.AreEqual(BeamTiers.MkI, LogisticsBalance.LicensedTier(StageGate.FirstEbb - 1));
            Assert.AreEqual(BeamTiers.MkII, LogisticsBalance.LicensedTier(StageGate.FirstEbb));
            Assert.AreEqual(BeamTiers.MkII, LogisticsBalance.LicensedTier(StageGate.GreatEbb - 1));
            Assert.AreEqual(BeamTiers.MkIII, LogisticsBalance.LicensedTier(StageGate.GreatEbb));
            Assert.AreEqual(BeamTiers.MkIII, LogisticsBalance.LicensedTier(StageGate.DrySea - 1));
            Assert.AreEqual(BeamTiers.MkIV, LogisticsBalance.LicensedTier(StageGate.DrySea), "Mk IV (hover node) with the dry sea, #197");
            Assert.AreEqual(BeamTiers.MkIV, LogisticsBalance.LicensedTier(StageGate.Count));
        }

        [Test]
        public void RobotRatesComeFromTheCatalog()
        {
            Assert.AreEqual(240, LogisticsBalance.RobotRate(RobotClass.Precision), 1e-3);
            Assert.AreEqual(900, LogisticsBalance.RobotRate(RobotClass.Sweeper), 1e-3);
            Assert.AreEqual(6100, LogisticsBalance.RobotRate(RobotClass.Giant), 1e-3);
        }

        [Test]
        public void FieldB_SweeperTimesMatchThePlan()
        {
            var mk1 = LogisticsBalance.Clear(FieldB, RobotClass.Sweeper, BeamTiers.MkI);
            AssertWithin(17.1, mk1.Minutes, "Flächenräumer Mk I");
            Assert.AreEqual(LogisticsLimit.Chain, mk1.Limit);

            var mk2 = LogisticsBalance.Clear(FieldB, RobotClass.Sweeper, BeamTiers.MkII);
            AssertWithin(4.3, mk2.Minutes, "Flächenräumer Mk II");
            Assert.AreEqual(LogisticsLimit.Chain, mk2.Limit);

            var mk3 = LogisticsBalance.Clear(FieldB, RobotClass.Sweeper, BeamTiers.MkIII);
            AssertWithin(2.3, mk3.Minutes, "Flächenräumer Mk III");
            Assert.AreEqual(LogisticsLimit.Robot, mk3.Limit);
            Assert.AreEqual(1, mk3.RobotUtilisation, 1e-9);
        }

        [Test]
        public void FieldB_PrecisionTimesIncludeSixteenRelocations()
        {
            int relocations = LogisticsBalance.Areas(FieldB, PrecisionArea);
            Assert.AreEqual(16, relocations, "2 048 m³ in 8 × 8 × 2 areas");

            var mk2 = LogisticsBalance.Clear(FieldB, RobotClass.Precision, BeamTiers.MkII, relocations);
            AssertWithin(13.8, mk2.Minutes, "Präzision Mk II inkl. 16-mal Umsetzen");
            Assert.AreEqual(16 * 20 / 60.0, mk2.RelocationMinutes, 1e-9, "16 × 20 s");
            Assert.AreEqual(LogisticsLimit.Robot, mk2.Limit);

            var mk1 = LogisticsBalance.Clear(FieldB, RobotClass.Precision, BeamTiers.MkI, relocations);
            AssertWithin(22.4, mk1.Minutes, "Präzision Mk I inkl. 16-mal Umsetzen");
            Assert.AreEqual(LogisticsLimit.Chain, mk1.Limit);
        }

        [Test]
        public void FieldB_BufferStoreFreesTheSweeperEarlier()
        {
            var plain = LogisticsBalance.Clear(FieldB, RobotClass.Sweeper, BeamTiers.MkI);
            var buffered = LogisticsBalance.Clear(FieldB, RobotClass.Sweeper, BeamTiers.MkI, 0, 400);
            AssertWithin(17.1, buffered.Minutes, "Geliefert wie ohne Puffer");
            AssertWithin(13.1, buffered.RobotFreeMinutes, "Roboter frei nach (2 048 − 400 − 80) / 120");
            Assert.Less(buffered.RobotFreeMinutes, plain.RobotFreeMinutes);
            Assert.AreEqual(plain.Minutes, buffered.Minutes, 1e-9, "The store does not speed up the delivery");
        }

        [Test]
        public void FieldB_TheLicensedChainOfItsTimeCapsTheSweeper()
        {
            // The sweeper comes with the robot works: the cannon takes everything, so the best licensed chain (Mk II,
            // 480 m³/min) limits it. The plan's 2.3 min need Mk III, which is on sale from the great ebb on.
            int tier = LogisticsBalance.LicensedTier(StageGate.RobotWorks);
            Assert.AreEqual(BeamTiers.MkII, tier);
            var best = LogisticsBalance.Clear(FieldB, RobotClass.Sweeper, tier);
            Assert.AreEqual(LogisticsLimit.Chain, best.Limit);
            Assert.AreEqual(480, best.Rate, 1e-9);
            Assert.AreEqual(FieldB / 480, best.Minutes, 1e-9);
        }

        [Test]
        public void MixedChainOfPlanSixThreeIsLimitedByItsMkOneMast()
        {
            int[] chain = { BeamTiers.MkIII, BeamTiers.MkI, BeamTiers.MkII };
            Assert.AreEqual(120, LogisticsBalance.ChainRate(chain), 1e-6);
            Assert.AreEqual(1, LogisticsBalance.BottleneckNode(chain), "Mast 1 (Mk I) is the bottleneck");
            double sweeper = LogisticsBalance.RobotRate(RobotClass.Sweeper);
            double rate = LogisticsBalance.Throughput(sweeper, LogisticsBalance.ChainRate(chain), out var limit);
            Assert.AreEqual(LogisticsLimit.Chain, limit);
            Assert.AreEqual(.133, rate / sweeper, .001, "Robot works at 13 % of its raw rate");

            int[] fixedOne = { BeamTiers.MkIII, BeamTiers.MkII, BeamTiers.MkII };
            Assert.AreEqual(.533, LogisticsBalance.ChainRate(fixedOne) / sweeper, .001, "Mast 1 on Mk II: 53 %");

            int[] fixedAll = { BeamTiers.MkIII, BeamTiers.MkIII, BeamTiers.MkIII };
            LogisticsBalance.Throughput(sweeper, LogisticsBalance.ChainRate(fixedAll), out limit);
            Assert.AreEqual(LogisticsLimit.Robot, limit, "All Mk III: the robot limits");
            Assert.AreEqual(0.0, LogisticsBalance.ChainRate(new int[0]), 1e-9);
            Assert.AreEqual(-1, LogisticsBalance.BottleneckNode(null));
        }

        [Test]
        public void ChainedAutomationNeverExceedsTheChains()
        {
            Assert.AreEqual(360, LogisticsBalance.ChainedAutomation(3, BeamTiers.MkI, 600), 1e-9, "Mk I chains cap the machines");
            Assert.AreEqual(600, LogisticsBalance.ChainedAutomation(3, BeamTiers.MkII, 600), 1e-9, "Mk II chains carry them");
            Assert.AreEqual(360, LogisticsBalance.ChainedAutomation(3, BeamTiers.MkIII, 0), 1e-9, "Without machines as before");
            Assert.AreEqual(0, LogisticsBalance.ChainedAutomation(0, BeamTiers.MkIII, 6000), 1e-9, "No chain, no machine output");
            Assert.AreEqual(960, LogisticsBalance.BesideAutomation(3, 600), 1e-9, "Old rule: beside the chains");
        }

        [Test]
        public void CampaignModelRuleIsOptInAndBoundedByTheChains()
        {
            var model = CampaignModel.CoastWorld(Program());
            Assert.IsFalse(model.MachinesThroughChains, "Off by default: the corridor tests keep the old rule");
            var beside = model.Estimate(CampaignModel.CoastWorldRadius, 1, CampaignModel.CoastWorldCubicMetres);
            for (int i = 0; i < model.Acts.Count; i++)
            {
                var act = model.Acts[i];
                Assert.IsTrue(double.IsNaN(beside.Acts[i].ChainCapacity), act.Name);
                Assert.AreEqual(act.Chains * 120 + act.MachineCubicMetresPerMinute, beside.Acts[i].Automated, 1e-6, act.Name);
            }

            model.MachinesThroughChains = true;
            var through = model.Estimate(CampaignModel.CoastWorldRadius, 1, CampaignModel.CoastWorldCubicMetres);
            for (int i = 0; i < model.Acts.Count; i++)
            {
                var act = model.Acts[i];
                // A step runs with the licence the stages before it opened: Mk II with the first ebb, Mk III with the great
                // ebb, Mk IV with the dry sea (#197).
                int before = model.ContractsBefore(i);
                int tier = before >= StageGate.DrySea ? BeamTiers.MkIV : before >= StageGate.GreatEbb ? BeamTiers.MkIII
                    : before >= StageGate.FirstEbb ? BeamTiers.MkII : BeamTiers.MkI;
                Assert.AreEqual(tier, model.ChainTierOf(i), act.Name);
                Assert.AreEqual(tier, through.Acts[i].ChainTier, act.Name);
                Assert.AreEqual(act.Chains * LogisticsBalance.ChainRate(tier), through.Acts[i].ChainCapacity, 1e-6, act.Name);
                Assert.LessOrEqual(through.Acts[i].Automated, through.Acts[i].ChainCapacity + 1e-6, act.Name);
                Assert.LessOrEqual(through.Acts[i].Automated, beside.Acts[i].Automated + 1e-6, act.Name);
            }

            model.Acts[8].ChainTier = BeamTiers.MkI;
            Assert.AreEqual(BeamTiers.MkI, model.ChainTierOf(8), "a step may pin its tier");
        }

        [Test]
        public void ComparisonTableRestoresTheFlag()
        {
            var model = CampaignModel.CoastWorld(Program());
            string table = LogisticsBalance.ActComparisonTable(model, CampaignModel.CoastWorldRadius, 1);
            StringAssert.Contains("Mk III", table);
            StringAssert.Contains("über Ketten", table);
            Assert.IsFalse(model.MachinesThroughChains);
        }
    }
}
