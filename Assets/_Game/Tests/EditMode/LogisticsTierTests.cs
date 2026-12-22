using System.IO;
using NUnit.Framework;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using PlanetHarvest.Progression;
using PlanetHarvest.Progression.Balancing;
using UnityEditor;

namespace PlanetHarvest.Tests
{
    /// <summary>Logistics tiers (B-02), acts 5 and 6, tool deliveries without volume credits (B-06) and the coast-world model.</summary>
    public class LogisticsTierTests
    {
        private const long Unit = HarvestInventory.CubicMetre;

        [Test]
        public void TiersFollowTheFinishedActs()
        {
            int[] factors = { 1, 1, 1, 1, 4, 4, 10, 10, 10, 25, 25, 25, 100, 100, 100, 250, 250, 250, 250 };
            for (int completed = 0; completed < factors.Length; completed++)
                Assert.AreEqual(factors[completed], LogisticsTiers.Factor(completed), $"after {completed} contracts");
            Assert.AreEqual(4, LogisticsTiers.NextAfter(0));
            Assert.AreEqual(-1, LogisticsTiers.NextAfter(15), "top tier");
            Assert.AreEqual(LogisticsTiers.Count - 1, LogisticsTiers.Tier(99));
        }

        [Test]
        public void StageContainersFollowTheContractWhateverTheLogisticsTier()
        {
            // Four small contracts (act 1), then one far beyond any former elevator container.
            var contracts = new ContractSpec[5];
            for (int i = 0; i < contracts.Length; i++)
                contracts[i] = new ContractSpec("c" + i, "Auftrag " + i, "Akt", 0, new MaterialRequirement(MaterialId.Stone, i < 4 ? 1 : 5000));
            var program = new FreightProgram(TestFreight.Act1().Materials, contracts);
            var freight = new EarthFreight(program);
            Assert.AreEqual(0, freight.LogisticsTier);
            Assert.AreEqual(Unit, freight.StageCapacity(MaterialId.Stone));
            TestFreight.Complete(freight, 4);
            Assert.AreEqual(1, freight.LogisticsTier, "the tier still follows the finished contracts");
            Assert.AreEqual(5000 * Unit, freight.StageCapacity(MaterialId.Stone), "one container for the whole requirement");
            var pack = new HarvestInventory(5000 * Unit);
            Assert.IsTrue(pack.TryAdd(MaterialId.Stone, pack.Capacity));
            Assert.AreEqual(5000 * Unit, freight.Load(pack, MaterialId.Stone));
            Assert.AreEqual(5000 * Unit, freight.CabinLoad, "the arm carries it in one way");
            var copy = TestFreight.Reload(freight);
            Assert.AreEqual(1, copy.LogisticsTier);
            Assert.AreEqual(5000 * Unit, copy.CabinLoad);
            TestFreight.Settle(copy);
            Assert.IsTrue(copy.Contracts.AllComplete);
        }

        [Test]
        public void ToolDeliveriesCountForContractsButPayNoVolumeCredits()
        {
            var freight = new EarthFreight(TestFreight.Act1());
            Assert.AreEqual(0, freight.DeliverDirect(MaterialId.Stone, 10 * Unit, false), "no volume credits (B-06)");
            Assert.AreEqual(10 * Unit, freight.StageProgress(MaterialId.Stone), "the stage counts it");
            Assert.AreEqual(0, freight.DeliverDirect(MaterialId.Stone, 3 * Unit, false));
            Assert.AreEqual(Unit, freight.Delivered(MaterialId.Stone), "the quota counts what the stage does not need");
            Assert.AreEqual(0, freight.DeliverDirect(MaterialId.Soil, 20 * Unit, false));
            TestFreight.Settle(freight);
            Assert.AreEqual(1, freight.CompletedContracts);
            Assert.AreEqual(freight.Program.Contracts[0].BonusCredits, freight.Credits, "only the contract bonus");
            Assert.AreEqual(13 * Unit, freight.Delivered(MaterialId.Stone));
            var paid = new EarthFreight(TestFreight.Act1());
            paid.DeliverDirect(MaterialId.Stone, 12 * Unit);
            paid.DeliverDirect(MaterialId.Soil, 20 * Unit);
            TestFreight.Settle(paid);
            Assert.AreEqual(60, paid.Credits, "the platform anchor still pays in full");
        }

        [Test]
        public void TheContractAssetHasActsFiveAndSixWithTheEndgameMaterials()
        {
            var program = AssetDatabase.LoadAssetAtPath<ElevatorContractSet>("Assets/_Game/ScriptableObjects/ElevatorContracts_Akt1.asset").CreateProgram();
            Assert.AreEqual(18, program.Contracts.Count);
            Assert.AreEqual("Akt 5", program.Contracts[12].AuthoredAct);
            Assert.AreEqual("Akt 6", program.Contracts[17].AuthoredAct);
            bool core = false, alloy = false;
            for (int i = 12; i < 18; i++)
                foreach (var need in program.Contracts[i].Requirements)
                {
                    core |= need.Material == MaterialId.CoreMaterial;
                    alloy |= need.Material == MaterialId.AlienAlloy;
                    Assert.LessOrEqual(need.Volume, LogisticsTiers.Capacity(program.Material(need.Material), i) * 2000,
                        $"{program.Contracts[i].Id}: at most 2000 container loads of the former tier per material");
                }
            Assert.IsTrue(core && alloy, "the endgame asks for core material and alien alloy");
            Assert.GreaterOrEqual(program.Contracts.Count, MiningTools.Spec(MiningTool.SingularityLauncher).RequiredContracts,
                "the singularity launcher can be unlocked");
        }

        [Test]
        public void SavesRejectAContainerFullerThanTheStageAsksFor()
        {
            var freight = new EarthFreight(TestFreight.Act1());
            var state = freight.Capture();
            state.loadsByMaterial[(int)MaterialId.Stone] = 12 * Unit;
            Assert.DoesNotThrow(() => new EarthFreight(TestFreight.Act1()).Restore(state));
            state.loadsByMaterial[(int)MaterialId.Stone] = 48 * Unit;
            Assert.Throws<System.ArgumentException>(() => new EarthFreight(TestFreight.Act1()).Restore(state),
                "the landing contract asks for 12 m³: rejected instead of dropping the rest");
        }

        [Test]
        public void TheCoastWorldCampaignReachesTheFinaleInFifteenToThirtyHours()
        {
            var program = AssetDatabase.LoadAssetAtPath<ElevatorContractSet>("Assets/_Game/ScriptableObjects/ElevatorContracts_Akt1.asset").CreateProgram();
            var model = CampaignModel.CoastWorld(program);
            var solo = model.Estimate(CampaignModel.CoastWorldRadius, 1, CampaignModel.CoastWorldCubicMetres);
            var crew = model.Estimate(CampaignModel.CoastWorldRadius, 4, CampaignModel.CoastWorldCubicMetres);
            UnityEngine.Debug.Log("[QA] " + CampaignModel.Table(solo) + "\n" + CampaignModel.Table(crew));
            Assert.That(solo.TotalHours, Is.InRange(15.0, 30.0), CampaignModel.Table(solo));
            Assert.Less(crew.TotalHours, solo.TotalHours);
            // Plan "Gameplay, Abbau und Progression" section 4: first purchase (hand drill stage 1, 15 Cr) after the first
            // sale beyond a full stage container, 1.5-3 active minutes (before the overhaul: 10-15 minutes including the onboarding).
            Assert.That(solo.FirstUpgradeMinutes, Is.InRange(1.5, 3.0), CampaignModel.Table(solo));
            double shipped = 0;
            foreach (var act in solo.Acts) shipped += act.CubicMetres;
            Assert.AreEqual(CampaignModel.FinaleShare * CampaignModel.CoastWorldCubicMetres, shipped, 1);
            var last = solo.Acts[solo.Acts.Count - 1];
            Assert.Greater(last.CubicMetres / shipped, .9, "the endgame devices carry the planet");
            Assert.GreaterOrEqual(last.Throughput, 1000 * solo.Acts[0].Throughput, "endgame is three orders faster than the landing");
            for (int i = 1; i < solo.Acts.Count; i++)
                Assert.Greater(solo.Acts[i].Throughput, solo.Acts[i - 1].Throughput, $"{solo.Acts[i].Name} is faster than the act before");
            string folder = System.Environment.GetEnvironmentVariable("PLANET_HARVEST_BALANCING_REPORT");
            if (!string.IsNullOrEmpty(folder))
            {
                Directory.CreateDirectory(folder);
                File.WriteAllText(Path.Combine(folder, "KAMPAGNE_KUESTENWELT.md"), model.EquipmentTable(CampaignModel.CoastWorldRadius) + "\n"
                    + CampaignModel.Table(solo) + "\n" + CampaignModel.Table(crew), new System.Text.UTF8Encoding(false));
            }
        }
    }
}
