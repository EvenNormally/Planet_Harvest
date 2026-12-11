using NUnit.Framework;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using PlanetHarvest.Progression;

namespace PlanetHarvest.Tests
{
    /// <summary>Save version 16 → 17: shared mining boni are refunded once, the backpack never shrinks.</summary>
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
            Assert.AreEqual(23, state.version, "16 → 17 → 18 (no contracts: no workshop grant) → 19 → 20 → 21 → 22 (water bodies) → 23 (crew seats)");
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
    }
}
