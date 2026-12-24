using NUnit.Framework;
using PlanetHarvest.Mining;
using PlanetHarvest.Vehicles;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>Access by hand to the hold of the hover hauler (ENTSCHEIDUNGEN.md #475).</summary>
    public sealed class HoldAccessTests
    {
        private const long Unit = HarvestInventory.CubicMetre;
        private const MaterialId Stone = MaterialId.Stone, Iron = MaterialId.IronOre;

        private static HarvestInventory Store(long cubicMetres, params (MaterialId material, long amount)[] content)
        {
            var store = new HarvestInventory(cubicMetres * Unit);
            foreach (var (material, amount) in content) Assert.IsTrue(store.TryAdd(material, amount * Unit));
            return store;
        }

        [Test]
        public void OnlyTheHaulerHasAnOpenHold()
        {
            for (int i = 0; i < VehicleBay.Count; i++)
                Assert.AreEqual((VehicleKind)i == VehicleKind.HoverHauler, HoldAccess.Open((VehicleKind)i), ((VehicleKind)i).ToString());
            Assert.IsFalse(HoldAccess.Open((VehicleKind)99));
        }

        [Test]
        public void TheHoldIsReachedFromTheSeatAndFromNextToTheVehicle()
        {
            const VehicleKind hauler = VehicleKind.HoverHauler;
            float reach = VehicleBay.Spec(hauler).MountReach + HoldAccess.ExtraReach;
            Vector3 vehicle = new Vector3(0, 350, 0);
            Assert.IsTrue(HoldAccess.InReach(hauler, false, vehicle + Vector3.right * (reach - .1f), vehicle), "next to it");
            Assert.IsFalse(HoldAccess.InReach(hauler, false, vehicle + Vector3.right * (reach + .1f), vehicle), "too far");
            Assert.IsTrue(HoldAccess.InReach(hauler, true, vehicle + Vector3.right * 500, vehicle), "the rider always reaches it");
            Assert.IsFalse(HoldAccess.InReach(VehicleKind.HoverBike, true, vehicle, vehicle), "no open hold");
        }

        [Test]
        public void StowingAndTakingMoveEveryCubicMetreExactlyOnce()
        {
            var pack = Store(100, (Stone, 40), (Iron, 25));
            var hold = Store(600, (Stone, 10));
            long before = pack.Amount + hold.Amount;

            Assert.AreEqual(25 * Unit, HoldAccess.Stow(pack, hold, Iron), "one material");
            Assert.AreEqual(0, pack.AmountOf(Iron));
            Assert.AreEqual(40 * Unit, pack.AmountOf(Stone), "the rest stays in the backpack");
            Assert.AreEqual(40 * Unit, HoldAccess.Stow(pack, hold), "everything");
            Assert.AreEqual(0, pack.Amount);
            Assert.AreEqual(before, pack.Amount + hold.Amount);

            Assert.AreEqual(50 * Unit, HoldAccess.Take(hold, pack, Stone));
            Assert.AreEqual(50 * Unit, pack.AmountOf(Stone));
            Assert.AreEqual(25 * Unit, HoldAccess.Take(hold, pack), "everything that is left");
            Assert.AreEqual(0, hold.Amount);
            Assert.AreEqual(before, pack.Amount + hold.Amount, "nothing lost, nothing doubled");
        }

        [Test]
        public void AFullHoldAndAFullBackpackTakeOnlyWhatFits()
        {
            var pack = Store(100, (Stone, 80));
            var hold = Store(50, (Iron, 20));
            Assert.AreEqual(30 * Unit, HoldAccess.Stow(pack, hold), "the hold takes what it has room for");
            Assert.AreEqual(50 * Unit, pack.AmountOf(Stone));
            Assert.AreEqual(0, HoldAccess.Stow(pack, hold));
            Assert.AreEqual("hold.full", HoldAccess.ResultKey(0, true, pack, hold));

            var small = Store(10);
            Assert.AreEqual(10 * Unit, HoldAccess.Take(hold, small), "the backpack takes what it has room for");
            Assert.AreEqual(40 * Unit, hold.Amount);
            Assert.AreEqual("hold.packFull", HoldAccess.ResultKey(0, false, small, hold));

            Assert.AreEqual("hold.packEmpty", HoldAccess.ResultKey(0, true, Store(10), hold));
            Assert.AreEqual("hold.empty", HoldAccess.ResultKey(0, false, small, Store(10)));
            Assert.AreEqual("hold.stowed", HoldAccess.ResultKey(Unit, true, pack, hold));
            Assert.AreEqual("hold.taken", HoldAccess.ResultKey(Unit, false, pack, hold));
            Assert.AreEqual(0, HoldAccess.Stow(pack, pack), "never into itself");
            Assert.AreEqual(0, HoldAccess.Stow(null, hold));
        }
    }
}
