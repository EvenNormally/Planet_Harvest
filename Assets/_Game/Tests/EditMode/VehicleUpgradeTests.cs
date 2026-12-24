using System.IO;
using NUnit.Framework;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using PlanetHarvest.Vehicles;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Vehicle stages per type (Plan 3.4): one purchase changes only its type, prices and effects rise, the contract
    /// gate counts at purchase but never when loading, a stale expected level buys nothing, and saves v16 migrate
    /// (alien levels kept, the others back to stage 0, old cargo still valid).
    /// </summary>
    public class VehicleUpgradeTests
    {
        private const long Unit = HarvestInventory.CubicMetre;

        /// <summary>Hold sizes of save v16 per type and level (alien vehicles doubled per level, the others level 0 only).</summary>
        private static readonly int[][] HoldsV16 =
        {
            new[] { 0 },                  // HoverBike
            new[] { 0 },                  // HoverHauler
            new[] { 1500 },               // GiantDrill
            new[] { 4000 },               // BucketWheel
            new[] { 400, 800, 1600 },     // DriftCollector
            new[] { 6000, 12000, 24000 }, // CrystalCrawler
            new[] { 0, 0, 0 }             // Leviathan
        };

        /// <summary>A wallet with <paramref name="contracts"/> fulfilled contracts (each 1 m³ soil) and the given credits.</summary>
        private static EarthFreight Wallet(int contracts, long credits)
        {
            var specs = new ContractSpec[20];
            for (int i = 0; i < specs.Length; i++)
                specs[i] = new ContractSpec("vertrag" + i, "Vertrag " + i, "Akt", 0, new MaterialRequirement(MaterialId.Soil, 1));
            var program = new FreightProgram(
                new[] { new MaterialSpec(MaterialId.Soil, "Erde", 1500, 1, 20, ContainerKind.PressTub, Color.white) }, specs);
            var freight = new EarthFreight(program);
            var state = freight.Capture();
            state.credits = credits;
            state.deliveredByMaterial = new long[HarvestInventory.MaterialSlots];
            state.deliveredByMaterial[(int)MaterialId.Soil] = contracts * Unit;
            state.stage = state.rewardedContracts = contracts;
            freight.Restore(state);
            Assert.AreEqual(contracts, freight.CompletedContracts, "test wallet");
            return freight;
        }

        private static VehicleSnapshot[] Owned()
        {
            var all = new VehicleSnapshot[VehicleBay.Count];
            for (int i = 0; i < all.Length; i++) all[i] = new VehicleSnapshot { owned = true, position = Vector3.up * 100 };
            return all;
        }

        private static long[] Cargo(long cubicMetres)
        {
            var cargo = new long[HarvestInventory.MaterialSlots];
            cargo[(int)MaterialId.Stone] = cubicMetres * Unit;
            return cargo;
        }

        [Test]
        public void VehicleUpgrades_PerTypeOnly()
        {
            Assert.AreEqual(VehicleBay.Count, VehicleUpgrades.Count, "one stage table per vehicle type");
            var all = Owned();
            var wallet = Wallet(20, 10_000_000);
            var excavator = VehicleKind.BucketWheel;
            Assert.IsTrue(VehicleUpgrades.TryPurchase(excavator, all[(int)excavator], wallet, true, 0));
            for (int i = 0; i < all.Length; i++)
                Assert.AreEqual(i == (int)excavator ? 1 : 0, all[i].level, ((VehicleKind)i).ToString());

            for (int k = 0; k < VehicleUpgrades.Count; k++)
            {
                var kind = (VehicleKind)k;
                int max = VehicleUpgrades.MaxLevel(kind);
                Assert.GreaterOrEqual(max, 3, $"{kind}: three or four stages");
                for (int s = 1; s <= max; s++)
                {
                    var before = VehicleUpgrades.Stage(kind, s - 1);
                    var stage = VehicleUpgrades.Stage(kind, s);
                    string at = $"{kind} stage {s}";
                    Assert.Greater(stage.Price, before.Price, $"{at}: price rises");
                    Assert.GreaterOrEqual(stage.RequiredContracts, before.RequiredContracts, $"{at}: contract gate never drops");
                    Assert.GreaterOrEqual(stage.Hardness, before.Hardness, $"{at}: hardness monotone");
                    Assert.GreaterOrEqual(stage.CargoCubicMetres, before.CargoCubicMetres, $"{at}: hold never shrinks");
                    Assert.GreaterOrEqual(stage.CutRadius, before.CutRadius, $"{at}: cut never shrinks");
                    Assert.GreaterOrEqual(stage.SpeedFactor, before.SpeedFactor, at);
                    Assert.GreaterOrEqual(stage.DriveSpeed, before.DriveSpeed, at);
                    Assert.GreaterOrEqual(stage.DigSpeed, before.DigSpeed, at);
                    Assert.GreaterOrEqual(stage.SlewLimit, before.SlewLimit, at);
                    Assert.GreaterOrEqual(stage.SlewRate, before.SlewRate, at);
                    Assert.GreaterOrEqual(stage.CutLength, before.CutLength, at);
                    Assert.GreaterOrEqual(stage.CollectRange, before.CollectRange, at);
                    Assert.LessOrEqual(stage.CollectShare, before.CollectShare, $"{at}: takes packs earlier, never later");
                    Assert.GreaterOrEqual(stage.TransferRate, before.TransferRate, at);
                    bool better = stage.CargoCubicMetres > before.CargoCubicMetres || stage.SpeedFactor > before.SpeedFactor ||
                        stage.SprintFactor > before.SprintFactor || stage.DriveSpeed > before.DriveSpeed || stage.DigSpeed > before.DigSpeed ||
                        stage.CutRadius > before.CutRadius || stage.CutLength > before.CutLength || stage.SlewLimit > before.SlewLimit ||
                        stage.SlewRate > before.SlewRate || stage.Hardness > before.Hardness || stage.CollectShare < before.CollectShare ||
                        stage.CollectRange > before.CollectRange || stage.TransferRate > before.TransferRate ||
                        (stage.PassiveIntake && !before.PassiveIntake) || (stage.RampProfile && !before.RampProfile);
                    Assert.IsTrue(better, $"{at}: every stage improves something");
                }
                var v16 = HoldsV16[k];
                for (int level = 0; level < v16.Length; level++)
                    Assert.GreaterOrEqual(VehicleUpgrades.Stage(kind, level).CargoCubicMetres, v16[level], $"{kind} level {level}: hold at least as in v16");
            }
            // Values of Plan 3.4 that carry the excavator's bench and slew.
            var wheel0 = VehicleUpgrades.Stage(VehicleKind.BucketWheel, 0);
            Assert.AreEqual(35, wheel0.SlewLimit);
            Assert.AreEqual(14, wheel0.SlewRate);
            Assert.AreEqual(5, wheel0.CutRadius);
            Assert.AreEqual(6000, wheel0.CargoCubicMetres);
            Assert.AreEqual(6.5f, VehicleUpgrades.Stage(VehicleKind.BucketWheel, 3).CutRadius);
            Assert.AreEqual(200, VehicleUpgrades.Stage(VehicleKind.BucketWheel, 4).TransferRate);
            Assert.AreEqual(VehicleBay.Spec(VehicleKind.BucketWheel).Price, 6000);
        }

        [Test]
        public void Upgrade_StaleExpectedLevelRejected()
        {
            var all = Owned();
            var kind = VehicleKind.BucketWheel;
            var wallet = Wallet(20, 1_000_000);
            long credits = wallet.Credits;
            Assert.IsTrue(VehicleUpgrades.TryPurchase(kind, all[(int)kind], wallet, true, 0));
            Assert.AreEqual(1, all[(int)kind].level);
            long afterFirst = wallet.Credits;
            Assert.AreEqual(credits - VehicleUpgrades.Stage(kind, 1).Price, afterFirst);
            // The same click again (or a guest request sent before it saw the first purchase) buys nothing.
            Assert.IsFalse(VehicleUpgrades.TryPurchase(kind, all[(int)kind], wallet, true, 0));
            Assert.AreEqual(1, all[(int)kind].level);
            Assert.AreEqual(afterFirst, wallet.Credits, "nothing charged twice");
            Assert.IsFalse(VehicleUpgrades.TryPurchase(kind, all[(int)kind], wallet, true, 2), "a level from the future");
            Assert.IsTrue(VehicleUpgrades.TryPurchase(kind, all[(int)kind], wallet, true, 1));
            Assert.AreEqual(2, all[(int)kind].level);
            Assert.IsFalse(VehicleUpgrades.TryPurchase(kind, all[(int)kind], wallet, false, 2), "only at the vehicle desk of the station");
            var notOwned = new VehicleSnapshot();
            Assert.IsFalse(VehicleUpgrades.TryPurchase(kind, notOwned, wallet, true, 0), "not owned");
            Assert.AreEqual(UpgradeBlock.NotOwned, VehicleUpgrades.Check(kind, notOwned, wallet, true));
            var top = new VehicleSnapshot { owned = true, level = VehicleUpgrades.MaxLevel(kind) };
            Assert.IsFalse(VehicleUpgrades.TryPurchase(kind, top, wallet, true, top.level), "top stage");
            Assert.AreEqual(UpgradeBlock.MaxLevel, VehicleUpgrades.Check(kind, top, wallet, true));
        }

        [Test]
        public void Upgrade_ContractGateBlocksPurchaseNotLoad()
        {
            var kind = VehicleKind.BucketWheel;
            int gate = VehicleUpgrades.Stage(kind, 1).RequiredContracts;
            Assert.AreEqual(9, gate, "stage 1 of the excavator from contract 9");
            var state = new VehicleSnapshot { owned = true };
            var early = Wallet(gate - 1, 1_000_000);
            Assert.AreEqual(UpgradeBlock.Contracts, VehicleUpgrades.Check(kind, state, early, true));
            Assert.IsFalse(VehicleUpgrades.TryPurchase(kind, state, early, true, 0));
            Assert.AreEqual(0, state.level);
            Assert.AreEqual(1_000_000, early.Credits, "a blocked purchase costs nothing");
            var poor = Wallet(gate, 10);
            Assert.AreEqual(UpgradeBlock.Credits, VehicleUpgrades.Check(kind, state, poor, true));
            Assert.IsFalse(VehicleUpgrades.TryPurchase(kind, state, poor, true, 0));
            var ready = Wallet(gate, 1_000_000);
            Assert.AreEqual(UpgradeBlock.Ok, VehicleUpgrades.Check(kind, state, ready, true));
            Assert.IsTrue(VehicleUpgrades.TryPurchase(kind, state, ready, true, 0));

            // Loading never checks contracts: a save with every stage at the top is valid without any wallet.
            var all = Owned();
            for (int i = 0; i < all.Length; i++) all[i].level = VehicleUpgrades.MaxLevel((VehicleKind)i);
            all[(int)VehicleKind.BucketWheel].cargo = Cargo(20000);
            all[(int)VehicleKind.BucketWheel].workLevel = 330.5f;
            all[(int)VehicleKind.HoverBike].cargo = Cargo(120);
            Assert.DoesNotThrow(() => VehicleBay.Validate(all));
        }

        [Test]
        public void Snapshot_MigrateFromV16()
        {
            VehicleBay.MigrateFromV16(null);
            VehicleBay.MigrateFromV16(new VehicleSnapshot[] { null, null });

            var all = Owned();
            all[(int)VehicleKind.HoverBike].level = 1;
            all[(int)VehicleKind.GiantDrill].level = 2;
            all[(int)VehicleKind.GiantDrill].cargo = Cargo(1500);
            all[(int)VehicleKind.BucketWheel].level = 1;
            all[(int)VehicleKind.BucketWheel].cargo = Cargo(4000);
            all[(int)VehicleKind.BucketWheel].workLevel = float.NaN;
            all[(int)VehicleKind.DriftCollector].level = 2;
            all[(int)VehicleKind.DriftCollector].cargo = Cargo(1600);
            all[(int)VehicleKind.CrystalCrawler].level = 2;
            all[(int)VehicleKind.CrystalCrawler].cargo = Cargo(24000);
            all[(int)VehicleKind.Leviathan].level = 2;
            all[(int)VehicleKind.HoverHauler] = null;
            Assert.DoesNotThrow(() => VehicleBay.MigrateFromV16(all));

            Assert.AreEqual(0, all[(int)VehicleKind.HoverBike].level);
            Assert.AreEqual(0, all[(int)VehicleKind.GiantDrill].level);
            Assert.AreEqual(0, all[(int)VehicleKind.BucketWheel].level);
            Assert.AreEqual(2, all[(int)VehicleKind.DriftCollector].level, "alien levels are kept");
            Assert.AreEqual(2, all[(int)VehicleKind.CrystalCrawler].level);
            Assert.AreEqual(2, all[(int)VehicleKind.Leviathan].level);
            Assert.AreEqual(0, all[(int)VehicleKind.BucketWheel].workLevel, "the working level is unset");
            Assert.AreEqual(0, all[(int)VehicleKind.BucketWheel].slew);
            Assert.IsTrue(all[(int)VehicleKind.BucketWheel].migrated, "the host checks the new track footprint after loading");
            Assert.IsFalse(all[(int)VehicleKind.GiantDrill].migrated);
            Assert.DoesNotThrow(() => VehicleBay.Validate(all), "old cargo stays valid");
            Assert.AreEqual(4000 * Unit, VehicleBay.Holding(all, MaterialId.Stone) - (1500 + 1600 + 24000) * Unit, "nothing booked twice");

            // Implausible v17 values are refused by the validation.
            all[(int)VehicleKind.HoverBike].level = VehicleUpgrades.MaxLevel(VehicleKind.HoverBike) + 1;
            Assert.Throws<InvalidDataException>(() => VehicleBay.Validate(all), "level above the type's top stage");
            all[(int)VehicleKind.HoverBike].level = 0;
            foreach (float bad in new[] { float.NaN, -1f, float.PositiveInfinity })
            {
                all[(int)VehicleKind.BucketWheel].workLevel = bad;
                Assert.Throws<InvalidDataException>(() => VehicleBay.Validate(all), $"working level {bad}");
            }
            all[(int)VehicleKind.BucketWheel].workLevel = 0;
            all[(int)VehicleKind.GiantDrill].workLevel = 300;
            Assert.Throws<InvalidDataException>(() => VehicleBay.Validate(all), "only the excavator has a working level");
            all[(int)VehicleKind.GiantDrill].workLevel = 0;
            all[(int)VehicleKind.BucketWheel].slew = float.NaN;
            Assert.Throws<InvalidDataException>(() => VehicleBay.Validate(all), "slew must be a number");
            all[(int)VehicleKind.BucketWheel].slew = 181;
            Assert.Throws<InvalidDataException>(() => VehicleBay.Validate(all), "slew runs in ±180°");
            foreach (float round in new[] { -180f, -120f, 95f, 180f })
            {
                all[(int)VehicleKind.BucketWheel].slew = round;
                Assert.DoesNotThrow(() => VehicleBay.Validate(all), $"the superstructure turns all the way round: {round}°");
            }
            all[(int)VehicleKind.BucketWheel].slew = 0;
            all[(int)VehicleKind.BucketWheel].cargo = Cargo(6001);
            Assert.Throws<InvalidDataException>(() => VehicleBay.Validate(all), "more than the stage-0 hold");
            all[(int)VehicleKind.BucketWheel].cargo = Cargo(6000);
            Assert.DoesNotThrow(() => VehicleBay.Validate(all));

            // The new fields survive JSON (the migration flag does not).
            var roundtrip = JsonUtility.FromJson<VehicleSnapshot>(JsonUtility.ToJson(new VehicleSnapshot
                { owned = true, workLevel = 312.25f, slew = -20, migrated = true }));
            Assert.AreEqual(312.25f, roundtrip.workLevel);
            Assert.AreEqual(-20, roundtrip.slew);
            Assert.IsFalse(roundtrip.migrated);
        }

        [Test]
        public void TransferBeam_KeepsTheBalance()
        {
            var source = new HarvestInventory(6000 * Unit);
            var target = new HarvestInventory(1500 * Unit);
            Assert.IsTrue(source.TryAdd(MaterialId.Stone, 900 * Unit));
            Assert.IsTrue(source.TryAdd(MaterialId.IronOre, 100 * Unit));
            Assert.AreEqual(0, VehicleBay.Transload(source, Vector3.zero, target, Vector3.right * 26, 25, 250, 1), "out of reach");
            long moved = VehicleBay.Transload(source, Vector3.zero, target, Vector3.right * 20, 25, 250, .25f);
            Assert.AreEqual(62 * Unit + Unit / 2, moved, "rate x time");
            for (int i = 0; i < 40; i++) VehicleBay.Transload(source, Vector3.zero, target, Vector3.right * 20, 25, 250, .25f);
            Assert.AreEqual(0, source.Amount);
            Assert.AreEqual(1000 * Unit, target.Amount, "every cubic metre booked once");
            Assert.AreEqual(100 * Unit, target.AmountOf(MaterialId.IronOre), "sorted by material");
        }
    }
}
