using System.IO;
using NUnit.Framework;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using PlanetHarvest.Vehicles;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>Alien vehicles: catalogue, the drift collector's gathering beam, hold levels and save validation.</summary>
    public class AlienVehicleTests
    {
        private const long Unit = HarvestInventory.CubicMetre;

        [Test]
        public void TheAlienVehiclesAreAppendedWithTheirRoles()
        {
            Assert.AreEqual(4, (int)VehicleKind.DriftCollector, "append only: save and network value");
            Assert.AreEqual(5, (int)VehicleKind.CrystalCrawler);
            var collector = VehicleBay.Spec(VehicleKind.DriftCollector);
            Assert.IsFalse(collector.Heavy, "the collector rides like a hover vehicle");
            Assert.IsTrue(collector.Collector);
            Assert.AreEqual(400, collector.CargoCubicMetres);
            Assert.Greater(collector.SpeedFactor, VehicleBay.Spec(VehicleKind.HoverBike).SpeedFactor * .9f);
            var crawler = VehicleBay.Spec(VehicleKind.CrystalCrawler);
            Assert.IsTrue(crawler.Heavy);
            Assert.AreEqual(VehicleDig.Field, crawler.Dig);
            Assert.AreEqual(6000, crawler.CargoCubicMetres);
            Assert.AreEqual(MaterialId.Crystal, crawler.DeliveredMaterial);
            Assert.IsFalse(VehicleBay.Unlocked(VehicleKind.CrystalCrawler, new EarthFreight(TestFreight.Act1())),
                "contracts and delivered crystal first");
        }

        [Test]
        public void TheCollectorTakesNearlyFullPacksWithinItsReachAndKeepsTheBalance()
        {
            var hold = new HarvestInventory(VehicleBay.Spec(VehicleKind.DriftCollector).CargoCapacity);
            var pack = new HarvestInventory(40 * Unit);
            Assert.IsTrue(pack.TryAdd(MaterialId.Stone, 20 * Unit));
            Assert.IsTrue(pack.TryAdd(MaterialId.IronOre, 9 * Unit));
            Assert.AreEqual(0, VehicleBay.Gather(pack, Vector3.zero, Vector3.right * 5, hold), "29 of 40 m³ is not full yet");
            Assert.IsTrue(pack.TryAdd(MaterialId.Soil, 2 * Unit));
            Assert.AreEqual(0, VehicleBay.Gather(pack, Vector3.zero, Vector3.right * (VehicleBay.CollectRange + 1), hold), "out of reach");
            long before = pack.Amount;
            Assert.AreEqual(before, VehicleBay.Gather(pack, Vector3.zero, Vector3.right * 20, hold));
            Assert.AreEqual(0, pack.Amount);
            Assert.AreEqual(before, hold.Amount, "every cubic metre booked once");
            Assert.AreEqual(9 * Unit, hold.AmountOf(MaterialId.IronOre), "sorted by material");
        }

        [Test]
        public void TheBodyShowsAGrowingHoldAsAGulpAndAShrinkingOneAsUnloading()
        {
            var watch = new HoldWatch();
            watch.See(100 * Unit, 0);
            Assert.IsFalse(watch.Gathering(0) || watch.Emptying(0), "the first look (loading, joining) shows nothing");
            Assert.AreEqual(0, watch.Gulp(0));
            watch.See(140 * Unit, 1);
            Assert.IsTrue(watch.Gathering(1.9f));
            Assert.IsFalse(watch.Gathering(2.1f));
            Assert.AreEqual(1, watch.Gulp(1.3f));
            Assert.AreEqual(0, watch.Gulp(1.5f), "a short pulse for the pack");
            Assert.IsFalse(watch.Emptying(1.1f));
            // The next pack one collecting step later is a gulp of its own; the small steps of a dock are not.
            watch.See(180 * Unit, 1 + VehicleBay.CollectInterval);
            Assert.AreEqual(1, watch.Gulp(1.6f));
            for (int i = 1; i <= 8; i++) watch.See((180 + i) * Unit, 1.5f + i * .25f);
            Assert.AreEqual(0, watch.Gulp(3.6f), "a steady stream is not one gulp after the other");
            Assert.IsTrue(watch.Gathering(3.6f));
            watch.See(0, 5);
            Assert.IsTrue(watch.Emptying(6));
            Assert.IsFalse(watch.Emptying(6.3f));
            Assert.IsFalse(watch.Gathering(5));
        }

        [Test]
        public void AFullHoldTakesWhatFitsAndTheRestStaysInThePack()
        {
            var hold = new HarvestInventory(10 * Unit);
            var pack = new HarvestInventory(40 * Unit);
            Assert.IsTrue(pack.TryAdd(MaterialId.Stone, 36 * Unit));
            long moved = VehicleBay.Gather(pack, Vector3.zero, Vector3.zero, hold);
            Assert.AreEqual(10 * Unit, moved);
            Assert.AreEqual(26 * Unit, pack.Amount);
            Assert.AreEqual(36 * Unit, pack.Amount + hold.Amount);
        }

        [Test]
        public void AlienHoldsGrowWithLevelsAndClassicVehiclesHaveNone()
        {
            var collector = VehicleBay.Spec(VehicleKind.DriftCollector);
            Assert.AreEqual(400 * Unit, collector.CargoCapacityAt(0));
            Assert.AreEqual(800 * Unit, collector.CargoCapacityAt(1));
            Assert.AreEqual(1600 * Unit, collector.CargoCapacityAt(2));
            Assert.AreEqual(collector.Price * 3, collector.UpgradePrice(0));
            Assert.AreEqual(collector.Price * 8, collector.UpgradePrice(1));
            // Plan 3.4: every type has its own stages; stages 1–2 of the collector keep their prices, 3–4 follow.
            Assert.AreEqual(4000, collector.UpgradePrice(2));
            Assert.AreEqual(9000, collector.UpgradePrice(3));
            Assert.AreEqual(0, collector.UpgradePrice(4), "top stage");
            Assert.AreEqual(200, VehicleBay.Spec(VehicleKind.HoverBike).UpgradePrice(0));
            Assert.AreEqual(1800, VehicleBay.Spec(VehicleKind.GiantDrill).UpgradePrice(0));
            Assert.AreEqual(0, VehicleBay.Spec(VehicleKind.HoverBike).CargoCapacityAt(1), "saddlebags from stage 2");
            Assert.AreEqual(120 * Unit, VehicleBay.Spec(VehicleKind.HoverBike).CargoCapacityAt(2));
        }

        [Test]
        public void TheLeviathanSwimsWithoutAHoldAndItsMawGrowsWithItsLevel()
        {
            Assert.AreEqual(6, (int)VehicleKind.Leviathan, "append only: save and network value");
            var leviathan = VehicleBay.Spec(VehicleKind.Leviathan);
            Assert.IsTrue(leviathan.Heavy && leviathan.OrbitSuction);
            Assert.AreEqual(VehicleDig.Maw, leviathan.Dig);
            Assert.IsFalse(leviathan.HasCargo, "the maw sends its mass straight to orbit");
            Assert.AreEqual(16, leviathan.CutRadiusAt(0), 1e-4f);
            Assert.AreEqual(20, leviathan.CutRadiusAt(1), 1e-4f);
            Assert.AreEqual(24, leviathan.CutRadiusAt(2), 1e-4f);
            Assert.AreEqual(leviathan.Price * 3, leviathan.UpgradePrice(0));
            Assert.AreEqual(MaterialId.CoreMaterial, leviathan.DeliveredMaterial);
            Assert.AreEqual(VehicleBay.Spec(VehicleKind.CrystalCrawler).CutRadius, VehicleBay.Spec(VehicleKind.CrystalCrawler).CutRadiusAt(2),
                "only the maw grows its cut");
            var freight = new EarthFreight(TestFreight.Act1());
            Assert.IsFalse(VehicleBay.Unlocked(VehicleKind.Leviathan, freight), "act 6 and delivered core material first");
            var all = new VehicleSnapshot[VehicleBay.Count];
            for (int i = 0; i < all.Length; i++) all[i] = new VehicleSnapshot();
            all[(int)VehicleKind.Leviathan] = new VehicleSnapshot { owned = true, level = 2 };
            Assert.DoesNotThrow(() => VehicleBay.Validate(all));
            var cargo = new long[HarvestInventory.MaterialSlots];
            cargo[(int)MaterialId.Stone] = Unit;
            all[(int)VehicleKind.Leviathan].cargo = cargo;
            Assert.Throws<InvalidDataException>(() => VehicleBay.Validate(all), "no hold, no cargo in the save");
        }

        [Test]
        public void SavesCheckHoldsAgainstTheVehicleAndItsLevel()
        {
            VehicleSnapshot[] With(VehicleKind kind, VehicleSnapshot snapshot)
            {
                var all = new VehicleSnapshot[VehicleBay.Count];
                for (int i = 0; i < all.Length; i++) all[i] = new VehicleSnapshot();
                all[(int)kind] = snapshot;
                return all;
            }
            long[] Cargo(long cubicMetres)
            {
                var cargo = new long[HarvestInventory.MaterialSlots];
                cargo[(int)MaterialId.Stone] = cubicMetres * Unit;
                return cargo;
            }
            var levelOne = new VehicleSnapshot { owned = true, level = 1, cargo = Cargo(800) };
            Assert.DoesNotThrow(() => VehicleBay.Validate(With(VehicleKind.DriftCollector, levelOne)));
            Assert.AreEqual(800 * Unit, VehicleBay.Holding(With(VehicleKind.DriftCollector, levelOne), MaterialId.Stone),
                "the collector hold counts in the material balance");
            Assert.Throws<InvalidDataException>(() => VehicleBay.Validate(With(VehicleKind.DriftCollector,
                new VehicleSnapshot { owned = true, level = 0, cargo = Cargo(401) })), "more than the hold at its level");
            Assert.Throws<InvalidDataException>(() => VehicleBay.Validate(With(VehicleKind.HoverBike,
                new VehicleSnapshot { owned = true, cargo = Cargo(1) })), "the hover bike has no hold");
            // Plan 3.4: classic vehicles have stages too, each type up to its own top stage (hover bike: 3).
            Assert.DoesNotThrow(() => VehicleBay.Validate(With(VehicleKind.HoverBike, new VehicleSnapshot { owned = true, level = 1 })));
            Assert.Throws<InvalidDataException>(() => VehicleBay.Validate(With(VehicleKind.HoverBike,
                new VehicleSnapshot { owned = true, level = 4 })), "above the hover bike's top stage");
            Assert.DoesNotThrow(() => VehicleBay.Validate(With(VehicleKind.HoverBike,
                new VehicleSnapshot { owned = true, level = 2, cargo = Cargo(120) })), "saddlebags from stage 2");
        }
    }
}
