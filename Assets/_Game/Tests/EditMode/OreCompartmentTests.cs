using System;
using System.IO;
using NUnit.Framework;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using PlanetHarvest.Progression;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Ore compartment (skill "carry.ore", +15 / 30 / 50 %): extra backpack room for non-bulk material only. Invariants:
    /// bulk (soil, stone, regolith, water, biomass) never exceeds the base capacity, the total never exceeds base capacity
    /// plus reserve, and every cubic metre stays booked exactly once through add, transfer, uplink, resize and save.
    /// </summary>
    public class OreCompartmentTests
    {
        private const long Unit = HarvestInventory.CubicMetre;

        private static HarvestInventory Pack(int cubicMetres, float share)
        {
            var pack = new HarvestInventory(cubicMetres * Unit);
            pack.SetOreShare(share);
            return pack;
        }

        private static long Sum(HarvestInventory pack)
        {
            long sum = 0;
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++) sum += pack.AmountOf((MaterialId)m);
            return sum;
        }

        [Test]
        public void BulkIsSoilStoneRegolithWaterAndBiomassOnly()
        {
            foreach (var bulk in new[] { MaterialId.Regolith, MaterialId.Stone, MaterialId.Soil, MaterialId.Water, MaterialId.Biomass })
                Assert.IsTrue(HarvestInventory.IsBulk(bulk), $"{bulk} is bulk");
            foreach (var ore in new[] { MaterialId.IronOre, MaterialId.CopperOre, MaterialId.Quartz, MaterialId.Crystal, MaterialId.Gold,
                         MaterialId.Titanium, MaterialId.AlienAlloy, MaterialId.CoreMaterial })
                Assert.IsFalse(HarvestInventory.IsBulk(ore), $"{ore} is not bulk");
            Assert.IsFalse(HarvestInventory.IsBulk(MaterialId.None));
            Assert.IsFalse(HarvestInventory.IsBulk(MaterialId.PlanetHeart));
        }

        [TestCase(0, 0)]
        [TestCase(1, 3)]
        [TestCase(2, 6)]
        [TestCase(3, 10)]
        public void ReserveFollowsTheSkillStage(int level, int reserveCubicMetres)
        {
            var pack = Pack(20, SkillSet.OreCompartmentShareAt(level));
            Assert.AreEqual(20 * Unit, pack.Capacity, "the base capacity stays");
            Assert.AreEqual(reserveCubicMetres * Unit, pack.OreReserve);
            Assert.AreEqual(reserveCubicMetres * Unit, HarvestInventory.ReserveFor(20 * Unit, SkillSet.OreCompartmentShareAt(level)));
            Assert.AreEqual(20 * Unit, pack.Free, "an empty pack: the bulk room is the base capacity");
            Assert.AreEqual((20 + reserveCubicMetres) * Unit, pack.FreeForOre);
        }

        [Test]
        public void BulkNeverFillsTheReserve()
        {
            var pack = Pack(20, .5f);
            Assert.IsTrue(pack.TryAdd(MaterialId.Soil, 20 * Unit));
            foreach (var bulk in new[] { MaterialId.Soil, MaterialId.Stone, MaterialId.Water, MaterialId.Biomass })
            {
                Assert.AreEqual(0, pack.FreeFor(bulk), $"{bulk}: no room left");
                Assert.IsFalse(pack.TryAdd(bulk, 1), $"{bulk} may not enter the ore compartment");
            }
            Assert.AreEqual(0, pack.Free);
            Assert.AreEqual(20 * Unit, pack.BulkAmount);
            Assert.AreEqual(20 * Unit, pack.Amount);
            Assert.AreEqual(10 * Unit, pack.FreeFor(MaterialId.IronOre), "the ore compartment is still free");
            Assert.AreEqual(0, pack.FreeFor(MaterialId.None), "no room for a non-resource");
            Assert.IsTrue(pack.TryAdd(MaterialId.IronOre, 10 * Unit));
            Assert.AreEqual(30 * Unit, pack.Amount);
            Assert.AreEqual(10 * Unit, pack.OreInReserve);
            Assert.IsFalse(pack.TryAdd(MaterialId.Gold, 1), "base part and reserve are full");
        }

        [Test]
        public void OreFillsTheMainPartFirstThenTheReserve()
        {
            var pack = Pack(20, .5f);
            Assert.IsTrue(pack.TryAdd(MaterialId.IronOre, 20 * Unit));
            Assert.AreEqual(0, pack.OreInReserve, "the main part takes the ore first");
            Assert.AreEqual(10 * Unit, pack.FreeFor(MaterialId.CopperOre));
            Assert.IsTrue(pack.TryAdd(MaterialId.CopperOre, 4 * Unit));
            Assert.AreEqual(4 * Unit, pack.OreInReserve);
            Assert.IsTrue(pack.TryAdd(MaterialId.Quartz, 6 * Unit));
            Assert.AreEqual(10 * Unit, pack.OreInReserve);
            Assert.AreEqual(0, pack.FreeForOre);
            Assert.AreEqual(0, pack.Free);
            Assert.IsFalse(pack.TryAdd(MaterialId.Quartz, 1));
            Assert.IsFalse(pack.TryAdd(MaterialId.Soil, 1), "full pack, nothing fits");
            Assert.AreEqual(30 * Unit, pack.Amount);
            Assert.AreEqual(0, pack.BulkAmount);
            Assert.LessOrEqual(pack.BulkAmount, pack.Capacity);
            Assert.LessOrEqual(pack.Amount, pack.Capacity + pack.OreReserve);
        }

        [Test]
        public void MixedLoadKeepsBothInvariants()
        {
            var pack = Pack(20, .5f);
            Assert.IsTrue(pack.TryAdd(MaterialId.Soil, 15 * Unit));
            Assert.IsTrue(pack.TryAdd(MaterialId.Gold, 12 * Unit));
            // Bulk room: base 20 − bulk 15 = 5, total room 30 − 27 = 3 → 3.
            Assert.AreEqual(3 * Unit, pack.FreeFor(MaterialId.Stone));
            Assert.AreEqual(3 * Unit, pack.FreeFor(MaterialId.Titanium));
            Assert.IsFalse(pack.TryAdd(MaterialId.Stone, 4 * Unit));
            Assert.IsTrue(pack.TryAdd(MaterialId.Stone, 3 * Unit));
            Assert.AreEqual(18 * Unit, pack.BulkAmount);
            Assert.AreEqual(30 * Unit, pack.Amount);
            Assert.AreEqual(Sum(pack), pack.Amount);
        }

        [Test]
        public void TransferToConservesEveryMaterialAndRespectsTheTargetReserve()
        {
            var source = Pack(20, .3f);
            Assert.IsTrue(source.TryAdd(MaterialId.Soil, 12 * Unit));
            Assert.IsTrue(source.TryAdd(MaterialId.Stone, 8 * Unit));
            Assert.IsTrue(source.TryAdd(MaterialId.IronOre, 4 * Unit));
            Assert.IsTrue(source.TryAdd(MaterialId.Quartz, 2 * Unit));
            Assert.AreEqual(26 * Unit, source.Amount, "6 m³ ore sit in the reserve");

            // A target with a full bulk part and a free reserve: bulk stays, ore moves into its reserve.
            var target = Pack(10, .5f);
            Assert.IsTrue(target.TryAdd(MaterialId.Soil, 10 * Unit));
            long before = source.Amount + target.Amount;
            Assert.AreEqual(0, source.TransferTo(target, MaterialId.Stone));
            Assert.AreEqual(8 * Unit, source.AmountOf(MaterialId.Stone), "refused bulk stays in the source");
            Assert.AreEqual(4 * Unit, source.TransferTo(target, MaterialId.IronOre));
            Assert.AreEqual(1 * Unit, source.TransferTo(target, MaterialId.Quartz), "only the free reserve (5 − 4 = 1 m³) is taken");
            Assert.AreEqual(1 * Unit, source.AmountOf(MaterialId.Quartz));
            Assert.AreEqual(before, source.Amount + target.Amount, "no cubic metre lost or doubled");
            Assert.AreEqual(Sum(source), source.Amount);
            Assert.AreEqual(Sum(target), target.Amount);
            Assert.LessOrEqual(target.Amount, target.Capacity + target.OreReserve);
            Assert.LessOrEqual(target.BulkAmount, target.Capacity);

            // Everything else into a plain bin.
            var bin = new HarvestInventory(100 * Unit);
            long total = source.Amount + target.Amount;
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
            {
                source.TransferTo(bin, (MaterialId)m);
                target.TransferTo(bin, (MaterialId)m);
            }
            Assert.AreEqual(0, source.Amount);
            Assert.AreEqual(0, target.Amount);
            Assert.AreEqual(total, bin.Amount);
            Assert.AreEqual(22 * Unit, bin.AmountOf(MaterialId.Soil));
            Assert.AreEqual(8 * Unit, bin.AmountOf(MaterialId.Stone));
            Assert.AreEqual(4 * Unit, bin.AmountOf(MaterialId.IronOre));
            Assert.AreEqual(2 * Unit, bin.AmountOf(MaterialId.Quartz));
        }

        [Test]
        public void UplinkStepConservesTheReserveContents()
        {
            var freight = new EarthFreight(TestFreight.Act1());
            var pack = Pack(20, .5f);
            Assert.IsTrue(pack.TryAdd(MaterialId.Soil, 20 * Unit));
            Assert.IsTrue(pack.TryAdd(MaterialId.IronOre, 10 * Unit));
            long Booked() => pack.Amount + freight.AtDock + freight.InFlight + freight.TotalDelivered;
            long start = Booked();

            long moved = freight.Load(pack, MaterialId.IronOre, 3 * Unit);
            Assert.AreEqual(3 * Unit, moved, "one uplink step out of the reserve");
            Assert.AreEqual(7 * Unit, pack.AmountOf(MaterialId.IronOre));
            Assert.AreEqual(start, Booked());

            // The rest in repeated steps (the iron container holds 4 m³; the remainder stays in the pack).
            for (int i = 0; i < 20; i++)
            {
                freight.Load(pack, MaterialId.IronOre, Unit);
                freight.Load(pack, MaterialId.Soil, Unit);
                if (freight.Flying == MaterialId.None)
                {
                    if (freight.Container(MaterialId.IronOre).Free == 0) freight.Ship(MaterialId.IronOre);
                    else if (freight.Container(MaterialId.Soil).Free == 0) freight.Ship(MaterialId.Soil);
                }
                freight.Advance(EarthFreight.LegSeconds);
                Assert.AreEqual(start, Booked(), $"step {i}");
                Assert.LessOrEqual(pack.BulkAmount, pack.Capacity);
                Assert.LessOrEqual(pack.Amount, pack.Capacity + pack.OreReserve);
            }
            Assert.AreEqual(Sum(pack), pack.Amount);
        }

        [Test]
        public void ShrinkingBelowTheContentsIsRefusedLikeResize()
        {
            var pack = Pack(20, .5f);
            Assert.IsTrue(pack.TryAdd(MaterialId.IronOre, 30 * Unit));
            Assert.Throws<ArgumentOutOfRangeException>(() => pack.SetOreShare(.3f), "20 + 6 m³ cannot hold 30 m³");
            Assert.AreEqual(10 * Unit, pack.OreReserve, "a refused change keeps the reserve");
            Assert.Throws<ArgumentOutOfRangeException>(() => pack.SetOreShare(0));
            Assert.Throws<ArgumentOutOfRangeException>(() => pack.Resize(19 * Unit), "19 + 9 m³ < 30 m³");
            Assert.AreEqual(20 * Unit, pack.Capacity);
            Assert.AreEqual(30 * Unit, pack.Amount);
            pack.Resize(20 * Unit);

            var bulky = Pack(20, .5f);
            Assert.IsTrue(bulky.TryAdd(MaterialId.Stone, 20 * Unit));
            Assert.Throws<ArgumentOutOfRangeException>(() => bulky.Resize(19 * Unit), "bulk may never exceed the base capacity");
            Assert.AreEqual(20 * Unit, bulky.Capacity);

            // Fit never loses content: it keeps the wanted base capacity or the smallest one that still holds the load.
            pack.Fit(20 * Unit, .3f);
            Assert.AreEqual(30 * Unit, pack.Amount);
            Assert.GreaterOrEqual(pack.Capacity, 20 * Unit);
            Assert.Less(pack.Capacity, 30 * Unit, "the reserve still counts");
            Assert.GreaterOrEqual(pack.Capacity + pack.OreReserve, pack.Amount);
            pack.Fit(Unit, 0);
            Assert.AreEqual(30 * Unit, pack.Capacity, "without reserve the base capacity holds everything");
            Assert.AreEqual(0, pack.OreReserve);
            pack.Fit(20 * Unit, 0);
            Assert.AreEqual(30 * Unit, pack.Capacity, "Fit never drops below the contents");
        }

        [Test]
        public void ExpandKeepsTheShareAndTheReserveGrowsWithTheCapacity()
        {
            var pack = Pack(20, .3f);
            Assert.IsTrue(pack.TryAdd(MaterialId.Soil, 20 * Unit));
            Assert.IsTrue(pack.TryAdd(MaterialId.Gold, 6 * Unit));
            pack.Expand(40 * Unit);
            Assert.AreEqual(40 * Unit, pack.Capacity);
            Assert.AreEqual(12 * Unit, pack.OreReserve);
            Assert.AreEqual(20 * Unit, pack.FreeFor(MaterialId.Soil));
            Assert.AreEqual(26 * Unit, pack.FreeFor(MaterialId.Gold));
            Assert.AreEqual(26 * Unit, pack.Amount);
        }

        private static UpgradeCatalog Catalog() =>
            new UpgradeCatalog(new[] { new UpgradeStep(0, 1) }, new[] { new UpgradeStep(0, 1) }, new[] { new UpgradeStep(0, 24) });

        private static int[] OreSkill(int level)
        {
            var skills = new int[SkillCatalog.Count];
            skills[SkillCatalog.CarryOre] = level;
            return skills;
        }

        [Test]
        public void SnapshotWithAFilledReserveRoundTripsAndNeedsTheSkill()
        {
            var catalog = Catalog();
            var upgrades = new ToolUpgrades(catalog);
            upgrades.Skills.Restore(OreSkill(3));
            var pack = new HarvestInventory(upgrades.Capacity);
            pack.SetOreShare(upgrades.Skills.OreCompartmentShare);
            Assert.AreEqual(12 * Unit, pack.OreReserve, "24 m³ + 50 %");
            Assert.IsTrue(pack.TryAdd(MaterialId.Soil, 24 * Unit));
            Assert.IsTrue(pack.TryAdd(MaterialId.IronOre, 12 * Unit));

            var state = MinerSnapshot.Capture(pack, new MiningTools(), upgrades, Vector3.zero, Quaternion.identity, DrillProfile.Bowl);
            Assert.DoesNotThrow(() => state.Validate(catalog), "36 m³ with the ore compartment are a valid load");

            // Loading: Apply restores the amounts, the owner then fits the pack to its base capacity and reserve.
            var loadedPack = new HarvestInventory(24 * Unit);
            var loadedUpgrades = new ToolUpgrades(catalog);
            state.Apply(loadedPack, new MiningTools(), loadedUpgrades);
            loadedPack.Fit(loadedUpgrades.Capacity, loadedUpgrades.Skills.OreCompartmentShare);
            Assert.AreEqual(24 * Unit, loadedPack.Capacity, "the base capacity is not inflated by the reserve");
            Assert.AreEqual(12 * Unit, loadedPack.OreReserve);
            Assert.AreEqual(24 * Unit, loadedPack.AmountOf(MaterialId.Soil));
            Assert.AreEqual(12 * Unit, loadedPack.AmountOf(MaterialId.IronOre));
            Assert.AreEqual(36 * Unit, loadedPack.Amount);
            Assert.AreEqual(0, loadedPack.FreeForOre);

            // Without the skill the same load is too much.
            var withoutSkill = MinerSnapshot.Capture(pack, new MiningTools(), new ToolUpgrades(catalog), Vector3.zero, Quaternion.identity,
                DrillProfile.Bowl);
            Assert.Throws<InvalidDataException>(() => withoutSkill.Validate(catalog));

            // With the skill, but bulk above the base capacity: invalid as well.
            var bulky = MinerSnapshot.Capture(pack, new MiningTools(), upgrades, Vector3.zero, Quaternion.identity, DrillProfile.Bowl);
            bulky.amounts[(int)MaterialId.Soil] = 25 * Unit;
            bulky.amounts[(int)MaterialId.IronOre] = 11 * Unit;
            Assert.Throws<InvalidDataException>(() => bulky.Validate(catalog), "bulk may not use the ore compartment");

            // A lower stage holds less ore.
            var lower = MinerSnapshot.Capture(pack, new MiningTools(), upgrades, Vector3.zero, Quaternion.identity, DrillProfile.Bowl);
            lower.skills = OreSkill(1);
            Assert.Throws<InvalidDataException>(() => lower.Validate(catalog), "24 + 3 m³ cannot hold 36 m³");
        }
    }
}
