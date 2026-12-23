using NUnit.Framework;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using PlanetHarvest.Progression;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Save version 16 → 17 (shared mining boni are refunded once, the backpack never shrinks) and 30 → 31 (the orbital
    /// cannon: totals become a stage with an advance, waiting freight fills the stage containers or is sold).
    /// </summary>
    public class SnapshotMigrationTests
    {
        private const long Unit = HarvestInventory.CubicMetre;
        private static readonly int[] OldPack = { 24, 32, 44, 60 };
        private static readonly int[] NewPack = { 24, 32, 44, 60, 85, 120, 170, 250, 400, 650, 1100, 2000 };

        /// <summary>Catalog as shipped with version 17: one radius and speed step, twelve backpack levels.</summary>
        private static UpgradeCatalog Catalog()
        {
            var capacity = new UpgradeStep[NewPack.Length];
            for (int i = 0; i < capacity.Length; i++) capacity[i] = new UpgradeStep(i * 10, NewPack[i], i / 2);
            return new UpgradeCatalog(new[] { new UpgradeStep(0, 1) }, new[] { new UpgradeStep(0, 1) }, capacity);
        }

        private static int[] Skills(int pack, int remote, int speed, int reach, int radius)
        {
            var skills = new int[13]; // length of the version 16 catalog
            skills[SkillCatalog.CarryPack] = pack;
            skills[SkillCatalog.CarryRemote] = remote;
            skills[SkillCatalog.ToolSpeed] = speed;
            skills[SkillCatalog.ToolReach] = reach;
            skills[SkillCatalog.ToolRadius] = radius;
            return skills;
        }

        private static ExpeditionSnapshot Version16(MinerSnapshot host, long credits)
        {
            var freight = new EarthFreight(TestFreight.Act1()).Capture();
            freight.credits = credits;
            return new ExpeditionSnapshot { version = 16, host = host, guest = new MinerSnapshot(), freight = freight };
        }

        [Test]
        public void Migration_v16_RefundsExactlyOnce()
        {
            var host = new MinerSnapshot { upgrades = new[] { 2, 3, 1 }, skills = Skills(3, 1, 3, 1, 2) };
            var state = Version16(host, 100);
            state.Upgrade(TestFreight.Act1(), Catalog());

            // Radius 25+60, speed 20+50+100, tool.speed 25+75+180, tool.reach 60, tool.radius 90+220, remote 450-350.
            const long expected = 85 + 170 + 280 + 60 + 310 + 100;
            Assert.AreEqual(ExpeditionSnapshot.CurrentVersion, state.version);
            Assert.AreEqual(PlanetHarvest.Core.ExpeditionSnapshot.CurrentVersion, state.version, "every step up to the current version");
            Assert.AreEqual(expected, state.migrationRefund);
            Assert.AreEqual(100 + expected, state.freight.credits);
            Assert.AreEqual(0, host.upgrades[(int)UpgradeAxis.Radius]);
            Assert.AreEqual(0, host.upgrades[(int)UpgradeAxis.Speed]);
            Assert.AreEqual(3, host.upgrades[(int)UpgradeAxis.Capacity], "32 m³ + 24 m³ skill bonus = 56 m³ → 60 m³");
            Assert.AreEqual(0, host.skills[SkillCatalog.CarryPack]);
            Assert.AreEqual(0, host.skills[SkillCatalog.ToolSpeed]);
            Assert.AreEqual(0, host.skills[SkillCatalog.ToolReach]);
            Assert.AreEqual(0, host.skills[SkillCatalog.ToolRadius]);
            Assert.AreEqual(1, host.skills[SkillCatalog.CarryRemote], "the old remote unload is uplink level 1");
            Assert.DoesNotThrow(() => host.Validate(Catalog()));

            // A second pass refunds nothing: the step is bound to version 16.
            state.Upgrade(TestFreight.Act1(), Catalog());
            Assert.AreEqual(100 + expected, state.freight.credits);
            Assert.AreEqual(ExpeditionSnapshot.CurrentVersion, state.version);
        }

        [Test]
        public void Migration_v16_WithoutPurchasesRefundsNothing()
        {
            var state = Version16(new MinerSnapshot(), 40);
            state.Upgrade(TestFreight.Act1());
            Assert.AreEqual(ExpeditionSnapshot.CurrentVersion, state.version);
            Assert.AreEqual(0, state.migrationRefund);
            Assert.AreEqual(40, state.freight.credits);
            Assert.AreEqual(0, state.host.upgrades[(int)UpgradeAxis.Capacity]);
        }

        [Test]
        public void PackTiers_EveryOldCombinationMapsToAtLeastOldCapacity()
        {
            foreach (var catalog in new[] { Catalog(), null })
                for (int level = 0; level < OldPack.Length; level++)
                    for (int skill = 0; skill <= 3; skill++)
                    {
                        var miner = new MinerSnapshot { upgrades = new[] { 0, 0, level }, skills = Skills(skill, 0, 0, 0, 0) };
                        long old = (OldPack[level] + 8 * skill) * Unit;
                        miner.amounts[(int)MaterialId.Stone] = old; // a full old backpack
                        ExpeditionSnapshot.MigrateMinerFromV16(miner, catalog);
                        int mapped = miner.upgrades[(int)UpgradeAxis.Capacity];
                        Assert.GreaterOrEqual(mapped, level);
                        Assert.GreaterOrEqual(NewPack[mapped] * Unit, old, $"level {level} + skill {skill}");
                        if (mapped > level) Assert.Less(NewPack[mapped - 1] * Unit, old, "the smallest level that fits");
                        Assert.DoesNotThrow(() => miner.Validate(Catalog()), $"level {level} + skill {skill}: the full pack still loads");
                    }
            var top = new MinerSnapshot { upgrades = new[] { 0, 0, 3 }, skills = Skills(3, 0, 0, 0, 0) };
            ExpeditionSnapshot.MigrateMinerFromV16(top, Catalog());
            Assert.AreEqual(4, top.upgrades[(int)UpgradeAxis.Capacity], "84 m³ → level 4 (85 m³)");
        }

        [Test]
        public void CapacityLevelsAreGatedByContractsOnPurchaseOnly()
        {
            var catalog = Catalog();
            var upgrades = new ToolUpgrades(catalog);
            var pack = new HarvestInventory(24 * Unit);
            var wallet = new EarthFreight(TestFreight.Act1());
            Assert.AreEqual(0, upgrades.NextRequiredContracts(UpgradeAxis.Capacity));
            Assert.AreEqual(1, catalog.Step(UpgradeAxis.Capacity, 2).RequiredContracts);
            // A saved level above the current contract count stays valid (the gate is a purchase rule).
            Assert.IsTrue(catalog.IsValid(new[] { 0, 0, 11 }));
            upgrades.Restore(new[] { 0, 0, 1 }, pack);
            Assert.AreEqual(1, upgrades.NextRequiredContracts(UpgradeAxis.Capacity));
            Assert.IsFalse(upgrades.NextUnlocked(UpgradeAxis.Capacity, wallet), "level 2 needs one fulfilled contract");
            Assert.IsFalse(upgrades.TryBuy(UpgradeAxis.Capacity, wallet, true, pack));
            Assert.AreEqual(1, upgrades.Level(UpgradeAxis.Capacity));
        }

        // ------------------------------------------------------------------ 30 → 31

        private static readonly MaterialId[] Act1Materials =
            { MaterialId.Soil, MaterialId.Stone, MaterialId.IronOre, MaterialId.CopperOre, MaterialId.Quartz };

        /// <summary>A freight state as version 30 wrote it: no stage, no barrel, containers per material, a cabin.</summary>
        private static FreightSnapshot Version30(long credits, int rewarded, params (MaterialId material, int cubicMetres)[] delivered)
        {
            var freight = new FreightSnapshot
            {
                credits = credits, rewardedContracts = rewarded, unlocked = new EarthFreight(TestFreight.Act1()).Capture().unlocked,
                deliveredByMaterial = new long[HarvestInventory.MaterialSlots], loadsByMaterial = new long[HarvestInventory.MaterialSlots]
            };
            foreach (var (material, amount) in delivered) freight.deliveredByMaterial[(int)material] = amount * Unit;
            return freight;
        }

        private static ExpeditionSnapshot Upgraded(FreightSnapshot freight, FreightProgram program)
        {
            var state = new ExpeditionSnapshot { version = 30, host = new MinerSnapshot(), freight = freight };
            var before = new long[HarvestInventory.MaterialSlots];
            foreach (var material in Act1Materials) before[(int)material] = state.Booked(material);
            state = JsonUtility.FromJson<ExpeditionSnapshot>(JsonUtility.ToJson(state));
            state.Upgrade(program);
            Assert.AreEqual(ExpeditionSnapshot.CurrentVersion, state.version, "every step up to the current version");
            foreach (var material in Act1Materials) Assert.AreEqual(before[(int)material], state.Booked(material), $"{material}: no cm³ lost or doubled");
            Assert.IsNull(EarthFreight.Check(program, state.freight));
            return state;
        }

        [Test]
        public void Migration_v30_TurnsContainersCabinAndProgressIntoTheRunningStage()
        {
            var program = TestFreight.Act1();
            // One contract done; of contract 2 (iron 4, stone 12) 2 m³ iron and 3 m³ stone are up and paid:
            // 20 soil + 15 stone (37) + 2 iron (22) + bonus 10 = 89 Cr.
            var old = Version30(89, 1, (MaterialId.Soil, 20), (MaterialId.Stone, 15), (MaterialId.IronOre, 2));
            old.loadsByMaterial[(int)MaterialId.Stone] = 5 * Unit;
            old.loadsByMaterial[(int)MaterialId.IronOre] = Unit;
            old.loadsByMaterial[(int)MaterialId.CopperOre] = 3 * Unit;
            old.flying = MaterialId.Stone;
            old.progress = .4f;
            old.cabinLoad = 6 * Unit;
            old.queue = new[] { (int)MaterialId.CopperOre };
            old.manualShipping = 1 << (int)MaterialId.Soil;
            var state = Upgraded(old, program);
            var freight = state.freight;

            Assert.AreEqual(1, freight.stage, "the stage is what the old totals had completed");
            Assert.AreEqual(1, freight.rewardedContracts);
            Assert.AreEqual(3 * Unit, freight.advanceByMaterial[(int)MaterialId.Stone]);
            Assert.AreEqual(2 * Unit, freight.advanceByMaterial[(int)MaterialId.IronOre]);
            Assert.AreEqual(0, freight.advanceByMaterial[(int)MaterialId.Soil], "contract 2 asks for no soil");
            // Stone: 5 waiting + 6 in the cabin = 11, the stage still takes 9; 2 are sold (17 instead of 15 m³ in orbit).
            Assert.AreEqual(9 * Unit, freight.loadsByMaterial[(int)MaterialId.Stone]);
            Assert.AreEqual(17 * Unit, freight.deliveredByMaterial[(int)MaterialId.Stone]);
            Assert.AreEqual(Unit, freight.loadsByMaterial[(int)MaterialId.IronOre]);
            Assert.AreEqual(2 * Unit, freight.deliveredByMaterial[(int)MaterialId.IronOre]);
            Assert.AreEqual(0, freight.loadsByMaterial[(int)MaterialId.CopperOre], "not asked for: sold");
            Assert.AreEqual(3 * Unit, freight.deliveredByMaterial[(int)MaterialId.CopperOre]);
            Assert.AreEqual(5 + 36, freight.soldCredits, "2 m³ stone (42 - 37) and 3 m³ copper");
            Assert.AreEqual(5 * Unit, freight.soldVolume);
            Assert.AreEqual(89 + 41, freight.credits, "only the sale is paid by the migration");
            // The cabin is gone, the full stone container waits for the loader arm.
            Assert.AreEqual(MaterialId.None, freight.flying);
            Assert.AreEqual(0, freight.cabinLoad);
            Assert.AreEqual(0f, freight.progress);
            Assert.AreEqual(0, freight.manualShipping);
            Assert.IsFalse(freight.shot);
            CollectionAssert.AreEqual(new[] { (int)MaterialId.Stone }, freight.queue);

            // Upgrading again changes nothing.
            string once = JsonUtility.ToJson(freight);
            state.Upgrade(program);
            Assert.AreEqual(once, JsonUtility.ToJson(state.freight));

            // The rules accept the state and finish the stage with the missing 1 m³ of iron: only what was not paid yet pays.
            var live = new EarthFreight(program);
            live.Restore(freight);
            Assert.AreEqual(1, live.CompletedContracts);
            Assert.AreEqual(12 * Unit, live.StageProgress(MaterialId.Stone));
            Assert.AreEqual(3 * Unit, live.StageProgress(MaterialId.IronOre));
            Assert.AreEqual(Unit, live.NeededForContract(MaterialId.IronOre));
            Assert.AreEqual(CapsuleState.Ready, live.State(MaterialId.Stone));
            TestFreight.Deliver(live, MaterialId.IronOre, 1);
            Assert.AreEqual(2, live.CompletedContracts);
            // Stone 17 → 26 m³ (65 - 42), iron 2 → 4 m³ (45 - 22), bonus 15.
            Assert.AreEqual(130 + 23 + 23 + 15, live.Credits);
            Assert.AreEqual(10 * Unit, live.StageCapacity(MaterialId.Soil), "the advance ends with its stage");
        }

        [Test]
        public void Migration_v30_FillsTheContainersBeforeItSells()
        {
            var program = TestFreight.Act1();
            // Fresh campaign: 25 m³ soil waiting (old container plus pack rest), stone container half full, nothing paid.
            var old = Version30(0, 0);
            old.loadsByMaterial[(int)MaterialId.Soil] = 20 * Unit;
            old.loadsByMaterial[(int)MaterialId.Stone] = 6 * Unit;
            old.flying = MaterialId.Soil;
            old.cabinLoad = 5 * Unit;
            var freight = Upgraded(old, program).freight;
            Assert.AreEqual(0, freight.stage);
            Assert.AreEqual(20 * Unit, freight.loadsByMaterial[(int)MaterialId.Soil]);
            Assert.AreEqual(5 * Unit, freight.deliveredByMaterial[(int)MaterialId.Soil]);
            Assert.AreEqual(6 * Unit, freight.loadsByMaterial[(int)MaterialId.Stone]);
            Assert.AreEqual(5, freight.credits);
            CollectionAssert.AreEqual(new[] { (int)MaterialId.Soil }, freight.queue);
        }

        [Test]
        public void Migration_v30_AReturningCabinIsEmptyAndACompletedCampaignSellsEverything()
        {
            var program = TestFreight.Act1();
            var old = Version30(500, 4, (MaterialId.Soil, 30), (MaterialId.Stone, 24), (MaterialId.IronOre, 4),
                (MaterialId.CopperOre, 7), (MaterialId.Quartz, 3));
            old.flying = MaterialId.Quartz;
            old.returning = true;
            old.progress = .5f;
            old.loadsByMaterial[(int)MaterialId.IronOre] = 2 * Unit;
            var freight = Upgraded(old, program).freight;
            Assert.AreEqual(4, freight.stage);
            Assert.AreEqual(4, freight.rewardedContracts);
            Assert.AreEqual(3 * Unit, freight.deliveredByMaterial[(int)MaterialId.Quartz], "the cabin was empty on its way back");
            Assert.AreEqual(6 * Unit, freight.deliveredByMaterial[(int)MaterialId.IronOre]);
            Assert.AreEqual(500 + 22, freight.credits, "2 m³ iron (67 - 45), no bonus again");
            Assert.IsEmpty(freight.queue);
            var live = new EarthFreight(program);
            live.Restore(freight);
            Assert.IsTrue(live.Contracts.AllComplete);
            Assert.AreEqual(FireCheck.NoStage, live.CheckFire());
        }

        [Test]
        public void Migration_v30_RejectsBrokenFreight()
        {
            var program = TestFreight.Act1();
            var missing = Version30(0, 0);
            missing.loadsByMaterial = new long[3];
            Assert.Throws<System.IO.InvalidDataException>(() => missing.UpgradeToCannon(program));
            var negative = Version30(0, 0);
            negative.loadsByMaterial[(int)MaterialId.Soil] = -Unit;
            Assert.Throws<System.IO.InvalidDataException>(() => negative.UpgradeToCannon(program));
        }
    }
}
