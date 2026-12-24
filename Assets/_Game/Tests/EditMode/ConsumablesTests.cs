using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using PlanetHarvest.Progression;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    public class ConsumablesTests
    {
        private const long Unit = HarvestInventory.CubicMetre;

        /// <summary>Wallet with 60 credits from the landing contract (one contract: dynamite is not sold yet).</summary>
        private static EarthFreight Wallet()
        {
            var freight = new EarthFreight(TestFreight.Act1());
            TestFreight.Deliver(freight, MaterialId.Soil, 20);
            TestFreight.Deliver(freight, MaterialId.Stone, 12);
            Assert.AreEqual(60, freight.Credits);
            return freight;
        }

        /// <summary>Wallet past the dynamite gate (the workshop stage) holding exactly <paramref name="credits"/>.</summary>
        private static EarthFreight OpenWallet(long credits) => HandToolTests.Wallet(Consumables.DynamiteContracts, credits);

        private static UpgradeCatalog Catalog() => new UpgradeCatalog(
            new[] { new UpgradeStep(0, 1), new UpgradeStep(25, 1.2f) },
            new[] { new UpgradeStep(0, 1), new UpgradeStep(20, 2) },
            new[] { new UpgradeStep(0, 24), new UpgradeStep(20, 32) });

        [Test]
        public void ExpeditionsStartWithoutSticksAndThrowsUseUpTheStock()
        {
            var stock = new Consumables();
            Assert.AreEqual(0, Consumables.StarterDynamite, "Plan 3.3: dynamite is bought from the workshop stage on");
            Assert.AreEqual(0, stock.Count(ConsumableKind.Dynamite));
            Assert.AreEqual(3.5f, stock.BlastRadius);
            stock.Restore(new[] { 5, 0 });
            int revision = stock.Revision;
            for (int i = 0; i < 5; i++) Assert.IsTrue(stock.TryUse(ConsumableKind.Dynamite));
            Assert.IsFalse(stock.TryUse(ConsumableKind.Dynamite), "No stick left.");
            Assert.AreEqual(0, stock.Count(ConsumableKind.Dynamite));
            Assert.AreNotEqual(revision, stock.Revision);
            Assert.IsFalse(stock.TryUse((ConsumableKind)7), "Unknown kinds have no stock.");
            stock.Refund(ConsumableKind.Dynamite);
            Assert.AreEqual(1, stock.Count(ConsumableKind.Dynamite));
        }

        [Test]
        public void BundlesAreBoughtAtTheBankWithSharedCreditsUpToTheStackLimit()
        {
            var wallet = OpenWallet(200);
            var stock = new Consumables();
            Assert.IsFalse(stock.TryBuy(ConsumableKind.Dynamite, wallet, false), "Only at the bank.");
            Assert.AreEqual(200, wallet.Credits);
            int bundle = Consumables.BundleSize * Consumables.DynamitePrice;
            Assert.AreEqual(60, bundle, "Plan 3.3: 12 credits per stick");
            Assert.AreEqual(bundle, stock.NextBundlePrice(ConsumableKind.Dynamite));
            Assert.IsTrue(stock.TryBuy(ConsumableKind.Dynamite, wallet, true));
            Assert.AreEqual(Consumables.StarterDynamite + Consumables.BundleSize, stock.Count(ConsumableKind.Dynamite));
            Assert.AreEqual(200 - bundle, wallet.Credits);
            while (stock.NextBundle(ConsumableKind.Dynamite) > 0 && wallet.Credits >= stock.NextBundlePrice(ConsumableKind.Dynamite))
                Assert.IsTrue(stock.TryBuy(ConsumableKind.Dynamite, wallet, true));
            Assert.LessOrEqual(stock.Count(ConsumableKind.Dynamite), Consumables.MaxStack);
            // A nearly full stack only takes (and charges) what still fits.
            var full = new Consumables();
            full.Restore(new[] { Consumables.MaxStack - 2, 0 });
            Assert.AreEqual(2, full.NextBundle(ConsumableKind.Dynamite));
            var rich = OpenWallet(60);
            Assert.IsTrue(full.TryBuy(ConsumableKind.Dynamite, rich, true));
            Assert.AreEqual(Consumables.MaxStack, full.Count(ConsumableKind.Dynamite));
            Assert.AreEqual(60 - 2 * Consumables.DynamitePrice, rich.Credits);
            Assert.IsFalse(full.TryBuy(ConsumableKind.Dynamite, rich, true), "Stack full.");
            Assert.AreEqual(60 - 2 * Consumables.DynamitePrice, rich.Credits);
        }

        [Test]
        public void BlastChargeWidensTheCraterAndCostsCredits()
        {
            var early = Wallet();
            Assert.IsFalse(new Consumables().TryBuyBlast(early, true), "Plan 3.3: no blast charge before dynamite is sold");
            Assert.AreEqual(60, early.Credits);
            var wallet = OpenWallet(60);
            var stock = new Consumables();
            Assert.IsFalse(stock.TryBuyBlast(wallet, false));
            Assert.IsTrue(stock.TryBuyBlast(wallet, true));
            Assert.AreEqual(1, stock.BlastLevel);
            Assert.AreEqual(4.5f, stock.BlastRadius);
            Assert.AreEqual(0, wallet.Credits);
            Assert.IsFalse(stock.TryBuyBlast(wallet, true), "Not enough credits for the next level.");
            Assert.AreEqual(5.5f, Consumables.BlastRadiusAt(Consumables.MaxBlastLevel));
            Assert.AreEqual(5.5f, Consumables.BlastRadiusAt(99), "Levels are clamped.");
        }

        [Test]
        public void StockSurvivesSaveRoundtripAndOldSavesGetTheStarterStock()
        {
            var stock = new Consumables();
            stock.Restore(new[] { 5, 0 });
            stock.TryUse(ConsumableKind.Dynamite);
            stock.TryUse(ConsumableKind.Dynamite);
            var saved = stock.Capture();
            Assert.AreEqual(Consumables.SlotCount, saved.Length);
            var copy = new Consumables();
            copy.Restore(saved);
            Assert.AreEqual(3, copy.Count(ConsumableKind.Dynamite));
            int revision = copy.Revision;
            copy.Restore(saved);
            Assert.AreEqual(revision, copy.Revision, "Unchanged network updates do not rebuild the hotbar.");
            copy.Restore(null);
            Assert.AreEqual(Consumables.StarterDynamite, copy.Count(ConsumableKind.Dynamite));
            Assert.AreEqual(0, copy.BlastLevel);
        }

        [Test]
        public void MalformedConsumablesAreRejected()
        {
            Assert.DoesNotThrow(() => Consumables.Validate(null));
            Assert.DoesNotThrow(() => Consumables.Validate(new[] { Consumables.MaxStack, Consumables.MaxBlastLevel }));
            Assert.Throws<InvalidDataException>(() => Consumables.Validate(new int[Consumables.SlotCount + 1]));
            // JsonUtility writes a missing array as []: it means "nothing saved yet" (starter stock), not a broken save.
            Assert.DoesNotThrow(() => Consumables.Validate(new int[0]));
            Assert.Throws<InvalidDataException>(() => Consumables.Validate(new[] { -1, 0 }));
            Assert.Throws<InvalidDataException>(() => Consumables.Validate(new[] { Consumables.MaxStack + 1, 0 }));
            Assert.Throws<InvalidDataException>(() => Consumables.Validate(new[] { 3, Consumables.MaxBlastLevel + 1 }));
            var stock = new Consumables();
            Assert.Throws<InvalidDataException>(() => stock.Restore(new[] { 99, 0 }));
            Assert.AreEqual(Consumables.StarterDynamite, stock.Count(ConsumableKind.Dynamite), "A rejected save changes nothing.");
        }

        [Test]
        public void MinerSnapshotValidatesConsumablesAndMigratesOlderSaves()
        {
            var catalog = Catalog();
            var state = MinerSnapshot.Capture(new HarvestInventory(24 * Unit), new MiningTools(), new ToolUpgrades(catalog),
                Vector3.zero, Quaternion.identity, DrillProfile.Bowl);
            Assert.DoesNotThrow(() => state.Validate(catalog), "null = starter stock");
            state.consumables = new[] { 7, 1 };
            Assert.DoesNotThrow(() => state.Validate(catalog));
            state.consumables = new[] { 21, 0 };
            Assert.Throws<InvalidDataException>(() => state.Validate(catalog));
            state.consumables = new[] { 1 };
            Assert.Throws<InvalidDataException>(() => state.Validate(catalog));

            var old = new ExpeditionSnapshot
            {
                version = 14, host = new MinerSnapshot { consumables = new[] { 2, 0 } }, guest = new MinerSnapshot(),
                freight = new EarthFreight(TestFreight.Act1()).Capture()
            };
            old.Upgrade(TestFreight.Act1());
            Assert.AreEqual(ExpeditionSnapshot.CurrentVersion, old.version);
            Assert.IsNull(old.host.consumables, "Older saves start with the starter stock.");
        }

        [Test]
        public void HotbarShowsDynamiteAfterTheBuildToolWhileInStock()
        {
            var tools = new MiningTools();
            var stock = new Consumables();
            var entries = new List<HotbarEntry>();
            // Fixed slots (ENTSCHEIDUNGEN.md #174): the dynamite takes the first free slot behind the build plan (key 8).
            const int dynamite = Hotbar.BuildPlanSlot + 1;
            Hotbar.ComposeFixed(tools, stock, false, null, entries);
            Assert.AreEqual(Hotbar.MaxSlots, entries.Count, "always ten fixed slots");
            foreach (var entry in entries) Assert.AreNotEqual(HotbarKind.Consumable, entry.Kind, "Plan 3.3: no starter sticks, no tile");
            stock.Restore(new[] { 5, 0 });
            Hotbar.ComposeFixed(tools, stock, false, null, entries);
            Assert.AreEqual(Hotbar.MaxSlots, entries.Count);
            Assert.AreEqual(HotbarKind.BuildTool, entries[Hotbar.BuildPlanSlot].Kind);
            Assert.AreEqual(HotbarKind.Consumable, entries[dynamite].Kind);
            Assert.AreEqual(ConsumableKind.Dynamite, entries[dynamite].Consumable);
            Assert.AreEqual(5, entries[dynamite].Count);
            var before = entries[dynamite];
            stock.TryUse(ConsumableKind.Dynamite);
            Hotbar.ComposeFixed(tools, stock, false, null, entries);
            Assert.IsTrue(entries[dynamite].Same(before), "Same tile, so the selection stays.");
            Assert.IsFalse(entries[dynamite].SameCount(before), "The count changes the tile.");
            while (stock.TryUse(ConsumableKind.Dynamite)) { }
            Hotbar.ComposeFixed(tools, stock, false, null, entries);
            Assert.AreEqual(HotbarKind.Empty, entries[dynamite].Kind, "No tile without stock, the slot stays empty.");

            // Every tool owned: the six tool tiles never push the build plan or the dynamite; buildings get no tile.
            stock.Restore(new[] { 5, 0 });
            tools.Restore(MiningTools.AllOwned, MiningTool.Drill);
            Hotbar.ComposeFixed(tools, stock, true, null, entries);
            Assert.AreEqual(Hotbar.MaxSlots, entries.Count);
            Assert.AreEqual(HotbarKind.BuildTool, entries[Hotbar.BuildPlanSlot].Kind);
            Assert.AreEqual(HotbarKind.Consumable, entries[dynamite].Kind, "behind the build plan");
            Assert.AreEqual(HotbarKind.Scanner, entries[dynamite + 1].Kind, "the scanner follows the dynamite");
            foreach (var entry in entries) Assert.AreNotEqual(HotbarKind.Building, entry.Kind);
            // Without consumables the scanner moves up to the dynamite's slot.
            Hotbar.ComposeFixed(tools, null, true, null, entries);
            Assert.AreEqual(HotbarKind.Scanner, entries[dynamite].Kind);
        }

        [Test]
        public void OverflowCapacityHoldsTheWholeBlastSphere()
        {
            foreach (float radius in new[] { 3.5f, 4.5f, 5.5f })
            {
                long sphere = (long)(4f / 3f * Mathf.PI * radius * radius * radius * 1.3f) * Unit;
                Assert.GreaterOrEqual(DynamiteCharge.OverflowCapacity(radius), sphere, radius.ToString());
            }
        }
    }
}
