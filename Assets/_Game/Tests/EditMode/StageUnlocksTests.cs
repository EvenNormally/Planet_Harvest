using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Buildings;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using PlanetHarvest.Player;
using PlanetHarvest.Progression;
using PlanetHarvest.Progression.Balancing;
using PlanetHarvest.Vehicles;
using UnityEditor;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// The stage list against the catalogs: every stage unlocks something, no threshold lies behind the last stage, the
    /// gates name the stages of the asset, and no stage asks for what only itself unlocks.
    /// </summary>
    public class StageUnlocksTests
    {
        private static FreightProgram Program() => AssetDatabase
            .LoadAssetAtPath<ElevatorContractSet>("Assets/_Game/ScriptableObjects/ElevatorContracts_Akt1.asset").CreateProgram();

        private static List<StageUnlock> Of(int stage)
        {
            var list = new List<StageUnlock>();
            StageUnlocks.Collect(stage, list);
            return list;
        }

        [Test]
        public void EveryStageUnlocksSomethingNew()
        {
            for (int stage = 1; stage <= StageGate.Count; stage++)
            {
                var list = Of(stage);
                Assert.IsTrue(list.Exists(u => u.IsNewThing), $"stage {stage} ({StageGate.Ids[stage - 1]}) unlocks nothing new");
                Assert.IsNotEmpty(StageUnlocks.Headline(stage), $"stage {stage}");
            }
            Assert.IsEmpty(Of(StageGate.Count + 1), "nothing waits behind the last stage");
        }

        [Test]
        public void EveryStageOpensItsMainPrizeAndNamesItFirst()
        {
            Assert.AreEqual(StageGate.Count, StagePrize.Count);
            for (int stage = 1; stage <= StageGate.Count; stage++)
            {
                int at = stage;
                Assert.AreEqual(1, Of(stage).FindAll(u => StagePrize.Is(at, u)).Count, $"stage {stage}: the prize comes from the catalogues");
                Assert.IsNotEmpty(StageUnlocks.PrizeName(stage), $"stage {stage}");
                StringAssert.StartsWith(StageUnlocks.PrizeName(stage), StageUnlocks.Headline(stage), $"stage {stage}");
            }
            Assert.IsEmpty(StageUnlocks.PrizeName(StageGate.Count + 1));
            Assert.IsEmpty(StageUnlocks.Headline(StageGate.Count + 1));
        }

        [Test]
        public void EveryStageAddsACardToTheBuildPlan()
        {
            for (int stage = 1; stage <= StageGate.Count; stage++)
                Assert.IsTrue(Of(stage).Exists(u => u.IsBuildCard), $"stage {stage}");
        }

        [Test]
        public void FurnitureIsNeverTheMostOfAStage()
        {
            for (int stage = 1; stage <= StageGate.Count; stage++)
            {
                var things = Of(stage).FindAll(u => u.IsNewThing);
                Assert.LessOrEqual(things.FindAll(u => u.IsFurniture).Count * 2, things.Count, $"stage {stage}");
            }
        }

        [Test]
        public void RulesThatGrowWithTheStagesAreNamedToo()
        {
            bool Has(int stage, UnlockKind kind, int level) => Of(stage).Exists(u => u.Kind == kind && u.Level == level);
            Assert.IsTrue(Of(Logistics.BeamNetwork.JunctionContracts).Exists(u => u.Kind == UnlockKind.Junction));
            for (int stage = 1; stage <= StageGate.Count; stage++)
            {
                int lines = LogisticsTiers.LinesPerPort(stage);
                Assert.AreEqual(lines > LogisticsTiers.LinesPerPort(stage - 1), Has(stage, UnlockKind.PortLines, lines), $"stage {stage}: chains per port");
            }
            for (int hardness = 1; hardness <= 5; hardness++)
            {
                int stage = ProgressionBalance.MinimumContracts(hardness);
                if (stage > 0) Assert.IsTrue(Has(stage, UnlockKind.Hardness, hardness), $"hardness {hardness}");
            }
            for (int s = 0; s < SeaPlan.StageIds.Length; s++)
                Assert.IsTrue(Has(System.Array.IndexOf(StageGate.Ids, SeaPlan.StageIds[s]), UnlockKind.Sea, s + 1), SeaPlan.StageIds[s]);
        }

        [Test]
        public void PacksAndMaterialsAreNamedWithTheirCatalogues()
        {
            var program = Program();
            var packs = AssetDatabase.LoadAssetAtPath<ToolUpgradeSet>("Assets/_Game/ScriptableObjects/ToolUpgrades.asset").CreateCatalog();
            var list = new List<StageUnlock>();
            for (int stage = 1; stage <= StageGate.Count; stage++) StageUnlocks.Collect(stage, list, packs, program);
            int gated = 0, waiting = 0;
            for (int level = 1; level <= packs.MaxLevel(UpgradeAxis.Capacity); level++)
                if (packs.Step(UpgradeAxis.Capacity, level).RequiredContracts > 0) gated++;
            foreach (var spec in program.Materials)
            {
                int stage = MaterialUnlocks.Stage(program, spec.Id);
                if (stage >= 1 && stage <= StageGate.Count) waiting++;
            }
            Assert.AreEqual(gated, list.FindAll(u => u.Kind == UnlockKind.Backpack).Count);
            Assert.AreEqual(waiting, list.FindAll(u => u.Kind == UnlockKind.Material).Count);
        }

        [Test]
        public void NoThresholdLiesBehindTheLastStage()
        {
            Assert.LessOrEqual(StageUnlocks.HighestGate(), StageGate.Count);
            var packs = AssetDatabase.LoadAssetAtPath<ToolUpgradeSet>("Assets/_Game/ScriptableObjects/ToolUpgrades.asset").CreateCatalog();
            for (int level = 0; level <= packs.MaxLevel(UpgradeAxis.Capacity); level++)
                Assert.LessOrEqual(packs.Step(UpgradeAxis.Capacity, level).RequiredContracts, StageGate.Count, $"backpack stage {level}");
        }

        [Test]
        public void TheGatesNameTheStagesOfTheAsset()
        {
            var program = Program();
            Assert.AreEqual(StageGate.Count, StageGate.Ids.Length);
            Assert.AreEqual(StageGate.Ids.Length, program.Contracts.Count);
            for (int i = 0; i < StageGate.Ids.Length; i++) Assert.AreEqual(StageGate.Ids[i], program.Contracts[i].Id, $"stage {i + 1}");
        }

        [Test]
        public void TheLogisticsTiersBeginWithTheActs()
        {
            Assert.AreEqual(LogisticsTiers.Count, StageGate.ActStarts.Length);
            for (int act = 0; act < StageGate.ActStarts.Length; act++)
            {
                Assert.AreEqual(act, LogisticsTiers.Tier(StageGate.ActStarts[act]));
                if (act > 0) Assert.AreEqual(act - 1, LogisticsTiers.Tier(StageGate.ActStarts[act] - 1));
            }
        }

        [Test]
        public void TheThemeOfAStageIsWhatItUnlocks()
        {
            bool Has(int stage, UnlockKind kind, int index) => Of(stage).Exists(u => u.Kind == kind && u.Index == index);
            bool Builds(int stage, string id) => Of(stage).Exists(u => u.Kind == UnlockKind.Building && u.Id == id);
            Assert.IsTrue(Has(StageGate.ToolForge, UnlockKind.Tool, (int)MiningTool.ProspectingPick));
            Assert.IsTrue(Has(StageGate.ToolForge, UnlockKind.Tool, (int)MiningTool.Drill));
            Assert.IsTrue(Has(StageGate.Suction, UnlockKind.Tool, (int)MiningTool.SuctionTrunk));
            Assert.IsTrue(Builds(StageGate.Suction, "pump"));
            Assert.IsTrue(Builds(StageGate.Workshop, "workshop"));
            Assert.IsTrue(Has(StageGate.Workshop, UnlockKind.Vehicle, (int)VehicleKind.HoverBike));
            Assert.IsTrue(Builds(StageGate.FirstEbb, "floatpump"));
            Assert.IsTrue(Builds(StageGate.RobotWorks, "robot"));
            Assert.IsTrue(Has(StageGate.Resonator, UnlockKind.Tool, (int)MiningTool.ResonanceFork));
            Assert.IsTrue(Has(StageGate.OpenPit, UnlockKind.Vehicle, (int)VehicleKind.BucketWheel));
            Assert.IsTrue(Builds(StageGate.GreatEbb, "suctiontower"));
            Assert.IsTrue(Has(StageGate.AlloySmelter, UnlockKind.Tool, (int)MiningTool.SingularityLauncher));
            Assert.IsTrue(Builds(StageGate.DrySea, "greatstore"));
            Assert.IsTrue(Has(StageGate.CoreBore, UnlockKind.Vehicle, (int)VehicleKind.Leviathan));
        }

        [Test]
        public void EveryStageCanBeDeliveredWithoutItsOwnUnlock()
        {
            var program = Program();
            for (int completed = 0; completed < program.Contracts.Count; completed++)
            foreach (var need in program.Contracts[completed].Requirements)
            {
                string at = $"stage {completed + 1} ({program.Contracts[completed].Id}): {need.Material}";
                if (need.Material == MaterialId.Water)
                {
                    Assert.LessOrEqual(BuildingCatalog.Get(BuildingKind.ShorePump).UnlockContracts(0), completed, at);
                    continue;
                }
                var layer = ProgressionBalance.PlannedShallowestStratum(need.Material);
                if (layer == Stratum.None) continue; // biomass: every tool clears plants
                Assert.IsTrue(ProgressionBalance.CheapestPath(StrataMap.Hardness(layer), ProgressionBalance.IsBrittle(need.Material), completed, out _), at);
            }
        }

        /// <summary>
        /// The only iron the starting drill reaches near the base is one outcrop of about 25 m³ (measured on the shipped
        /// world); whoever sold it needs the way into the sediment before the tool forge is finished.
        /// </summary>
        [Test]
        public void TheToolForgeStageHasTwoWaysToItsIron()
        {
            long iron = 0;
            foreach (var need in Program().Contracts[StageGate.ToolForge - 1].Requirements)
                if (need.Material == MaterialId.IronOre) iron = need.Volume / HarvestInventory.CubicMetre;
            Assert.That(iron, Is.InRange(1, 12), "half of the outcrop at most");
            Assert.IsTrue(ProgressionBalance.CheapestPath(2, false, StageGate.Landing, out var path));
            Assert.AreEqual("Handbohrer", path.Name, "the starting tool itself reaches H2");
        }

        [Test]
        public void SpecialMaterialConditionsAreMetByTheStagesBefore()
        {
            var program = Program();
            long Delivered(MaterialId material, int stages)
            {
                long sum = 0;
                for (int i = 0; i < stages; i++)
                    foreach (var need in program.Contracts[i].Requirements)
                        if (need.Material == material) sum += need.Volume / HarvestInventory.CubicMetre;
                return sum;
            }
            foreach (var kind in new[] { VehicleKind.CrystalCrawler, VehicleKind.Leviathan })
            {
                var spec = VehicleBay.Spec(kind);
                Assert.Greater(spec.DeliveredCubicMetres, 0, kind.ToString());
                Assert.GreaterOrEqual(Delivered(spec.DeliveredMaterial, spec.RequiredContracts), spec.DeliveredCubicMetres, kind.ToString());
            }
            var launcher = MiningTools.Spec(MiningTool.SingularityLauncher);
            Assert.Greater(launcher.DeliveredCubicMetres, 0);
            Assert.GreaterOrEqual(Delivered(launcher.DeliveredMaterial, launcher.RequiredContracts), launcher.DeliveredCubicMetres, "launcher");
        }
    }
}
