using System.IO;
using NUnit.Framework;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Progression;
using PlanetHarvest.Vehicles;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Vehicle build orders (Plan 4.1, <see cref="VehicleOrders"/>): charged once, delivered after the build time only on
    /// a free site, cancel refunds in full, and an order survives save and load and delivers exactly once.
    /// </summary>
    public class VehicleOrderTests
    {
        private const VehicleKind Bike = VehicleKind.HoverBike;

        /// <summary>Delivery site of the tests: valid while <see cref="Free"/>, counts how often it was asked.</summary>
        private sealed class Site
        {
            public bool Free = true;
            public int Checks;
            public readonly Vector3 Position = new Vector3(3, 300, -2);

            public PlacementResult At(VehicleKind kind)
            {
                Checks++;
                var result = new PlacementResult { Valid = true, Pose = new Pose(Position, Quaternion.Euler(0, 30, 0)), Contacts = 4 };
                return Free ? result : result.Reject("place.blocked");
            }
        }

        private static VehicleSnapshot[] Fleet()
        {
            var all = new VehicleSnapshot[VehicleBay.Count];
            for (int i = 0; i < all.Length; i++) all[i] = new VehicleSnapshot();
            return all;
        }

        private static int Price => VehicleBay.Spec(Bike).Price;

        [Test]
        public void BuildTimeFollowsThePriceAndIsCapped()
        {
            Assert.AreEqual(.7875f, VehicleOrders.Duration(Bike), 1e-4f, "hover bike 150 Cr: 0.79 s");
            Assert.AreEqual(VehicleOrders.BaseSeconds, VehicleOrders.Duration(0), 1e-6f);
            Assert.AreEqual(1.0f, VehicleOrders.Duration(1000), 1e-5f);
            Assert.AreEqual(VehicleOrders.MaxSeconds, VehicleOrders.Duration(VehicleKind.Leviathan), 1e-6f, "at most 8 s");
            Assert.AreEqual(VehicleOrders.MaxSeconds, VehicleOrders.Duration(int.MaxValue), 1e-6f);
        }

        [Test]
        public void AnOrderChargesOnceAndDeliversAfterTheBuildTime()
        {
            var wallet = HandToolTests.Wallet(2, 1000);
            var state = new VehicleSnapshot();
            var site = new Site();
            Assert.AreEqual(OrderBlock.Ok, VehicleOrders.Check(Bike, state, wallet, true));
            Assert.IsTrue(VehicleOrders.TryOrder(Bike, state, wallet, true, VehicleOrders.Duration(Bike), false));
            Assert.AreEqual(1000 - Price, wallet.Credits, "charged at once");
            Assert.IsFalse(state.owned, "owned only after delivery");
            Assert.AreEqual(VehicleOrderState.Building, VehicleOrders.State(state));
            Assert.AreEqual(VehicleOrders.Duration(Bike), VehicleOrders.Remaining(state), 1e-5f);

            Assert.AreEqual(OrderStep.None, VehicleOrders.Advance(Bike, state, .5f, site.At));
            Assert.IsFalse(state.owned);
            Assert.AreEqual(0, site.Checks, "the site is asked only when the build is done");
            Assert.AreEqual(OrderStep.Delivered, VehicleOrders.Advance(Bike, state, .5f, site.At));
            Assert.IsTrue(state.owned);
            Assert.AreEqual(-1, state.rider);
            Assert.AreEqual(site.Position, state.position, "parked on the delivery site");
            Assert.IsFalse(VehicleOrders.Open(state));
            Assert.AreEqual(0, state.orderPaid);
            Assert.AreEqual(1000 - Price, wallet.Credits, "delivery charges nothing");
            Assert.AreEqual(OrderStep.None, VehicleOrders.Advance(Bike, state, 10, site.At), "delivered exactly once");

            var all = Fleet();
            all[(int)Bike] = state;
            Assert.DoesNotThrow(() => VehicleBay.Validate(all));
            Assert.AreEqual(OrderBlock.Owned, VehicleOrders.Check(Bike, state, wallet, true));
            Assert.IsFalse(VehicleOrders.TryOrder(Bike, state, wallet, true, 0, false), "one vehicle per type");
            Assert.AreEqual(1000 - Price, wallet.Credits);
        }

        [Test]
        public void ASecondOrderWhileOneIsOpenChargesNothing()
        {
            var wallet = HandToolTests.Wallet(2, 1000);
            var state = new VehicleSnapshot();
            Assert.IsTrue(VehicleOrders.TryOrder(Bike, state, wallet, true, VehicleOrders.Duration(Bike), false));
            Assert.AreEqual(OrderBlock.Pending, VehicleOrders.Check(Bike, state, wallet, true), "buy button locked");
            Assert.IsFalse(VehicleOrders.TryOrder(Bike, state, wallet, true, VehicleOrders.Duration(Bike), false), "double click");
            Assert.IsFalse(VehicleOrders.TryOrder(Bike, state, wallet, true, 0, true), "bank while the workshop builds");
            Assert.AreEqual(1000 - Price, wallet.Credits, "charged exactly once");
            Assert.AreEqual(Price, state.orderPaid);
        }

        [Test]
        public void OrdersNeedTheShopTheUnlockAndTheCredits()
        {
            var state = new VehicleSnapshot();
            var rich = HandToolTests.Wallet(2, 1000);
            Assert.AreEqual(OrderBlock.NotAtShop, VehicleOrders.Check(Bike, state, rich, false));
            Assert.IsFalse(VehicleOrders.TryOrder(Bike, state, rich, false, 0, false));
            var early = HandToolTests.Wallet(1, 1000);
            Assert.AreEqual(OrderBlock.Locked, VehicleOrders.Check(Bike, state, early, true));
            Assert.IsFalse(VehicleOrders.TryOrder(Bike, state, early, true, 0, false));
            var poor = HandToolTests.Wallet(2, Price - 1);
            Assert.AreEqual(OrderBlock.Credits, VehicleOrders.Check(Bike, state, poor, true));
            Assert.IsFalse(VehicleOrders.TryOrder(Bike, state, poor, true, 0, false));
            Assert.AreEqual(Price - 1, poor.Credits);
            Assert.AreEqual(1000, rich.Credits);
            Assert.AreEqual(1000, early.Credits);
            Assert.IsFalse(VehicleOrders.Open(state));
            Assert.AreEqual(OrderBlock.Invalid, VehicleOrders.Check((VehicleKind)99, state, rich, true));
        }

        [Test]
        public void ABlockedSiteHoldsTheOrderAndDeliversOnceItIsFree()
        {
            var wallet = HandToolTests.Wallet(2, 1000);
            var state = new VehicleSnapshot();
            var site = new Site { Free = false };
            Assert.IsTrue(VehicleOrders.TryOrder(Bike, state, wallet, true, VehicleOrders.Duration(Bike), false));
            Assert.AreEqual(OrderStep.Waiting, VehicleOrders.Advance(Bike, state, 1, site.At));
            Assert.IsTrue(VehicleOrders.Waiting(state));
            Assert.AreEqual(0, VehicleOrders.Remaining(state), "built, waiting for the exit");
            Assert.IsFalse(state.owned, "nothing appears inside the obstacle");
            Assert.AreEqual(1, site.Checks);
            for (int i = 0; i < 16; i++)
                Assert.AreEqual(OrderStep.None, VehicleOrders.Advance(Bike, state, .5f, site.At));
            Assert.AreEqual(17, site.Checks, "checked again every 0.5 s");
            Assert.IsFalse(state.owned);
            Assert.AreEqual(1000 - Price, wallet.Credits, "waiting charges nothing more");

            site.Free = true;
            Assert.AreEqual(OrderStep.None, VehicleOrders.Advance(Bike, state, .25f, site.At), "next check after 0.5 s");
            Assert.AreEqual(17, site.Checks);
            Assert.AreEqual(OrderStep.Delivered, VehicleOrders.Advance(Bike, state, .25f, site.At));
            Assert.IsTrue(state.owned);
            Assert.AreEqual(1000 - Price, wallet.Credits);
        }

        [Test]
        public void CancellingRefundsInFullUntilDelivery()
        {
            var wallet = HandToolTests.Wallet(2, 1000);
            var state = new VehicleSnapshot();
            var site = new Site { Free = false };
            Assert.IsFalse(VehicleOrders.Cancel(state, wallet), "no order");
            Assert.IsTrue(VehicleOrders.TryOrder(Bike, state, wallet, true, VehicleOrders.Duration(Bike), false));
            VehicleOrders.Advance(Bike, state, 2, site.At);
            Assert.IsTrue(VehicleOrders.Waiting(state));
            Assert.IsTrue(VehicleOrders.Cancel(state, wallet));
            Assert.AreEqual(1000, wallet.Credits, "100 % back");
            Assert.IsFalse(VehicleOrders.Open(state));
            Assert.IsFalse(VehicleOrders.Cancel(state, wallet), "refunded once");
            Assert.AreEqual(1000, wallet.Credits);
            Assert.AreEqual(OrderStep.None, VehicleOrders.Advance(Bike, state, 2, new Site().At), "a cancelled order never delivers");
            Assert.IsFalse(state.owned);

            Assert.IsTrue(VehicleOrders.TryOrder(Bike, state, wallet, true, 0, false));
            Assert.AreEqual(OrderStep.Delivered, VehicleOrders.Advance(Bike, state, 0, new Site().At));
            Assert.IsFalse(VehicleOrders.Cancel(state, wallet), "delivered vehicles are not cancelled");
            Assert.AreEqual(1000 - Price, wallet.Credits);
        }

        [Test]
        public void AnOrderSurvivesSaveAndLoadAndDeliversExactlyOnce()
        {
            var wallet = HandToolTests.Wallet(2, 1000);
            var all = Fleet();
            var site = new Site();
            Assert.IsTrue(VehicleOrders.TryOrder(Bike, all[(int)Bike], wallet, true, VehicleOrders.Duration(Bike), false));
            VehicleOrders.Advance(Bike, all[(int)Bike], .3f, site.At);
            Assert.DoesNotThrow(() => VehicleBay.Validate(all), "an open order is valid save data");

            // Save: JSON of the entry (part of ExpeditionSnapshot.vehicles), then the credits as they were saved.
            var loaded = Fleet();
            loaded[(int)Bike] = JsonUtility.FromJson<VehicleSnapshot>(JsonUtility.ToJson(all[(int)Bike]));
            var savedFunds = JsonUtility.FromJson<FreightSnapshot>(JsonUtility.ToJson(wallet.Capture()));
            Assert.DoesNotThrow(() => VehicleBay.Validate(loaded));
            var bike = loaded[(int)Bike];
            Assert.AreEqual(VehicleOrderState.Building, VehicleOrders.State(bike));
            Assert.AreEqual(Price, bike.orderPaid);
            Assert.AreEqual(VehicleOrders.Duration(Bike) - .3f, VehicleOrders.Remaining(bike), 1e-4f, "the build goes on where it was");

            var reloaded = new EarthFreight(TestFreight.Act1());
            reloaded.Restore(savedFunds);
            Assert.AreEqual(1000 - Price, reloaded.Credits, "loading charges nothing");
            int delivered = 0;
            for (int i = 0; i < 20; i++)
                if (VehicleOrders.Advance(Bike, bike, .1f, site.At) == OrderStep.Delivered) delivered++;
            Assert.AreEqual(1, delivered, "delivered exactly once after loading");
            Assert.IsTrue(bike.owned);
            Assert.AreEqual(1000 - Price, reloaded.Credits);
            Assert.IsFalse(VehicleOrders.Cancel(bike, reloaded));
            Assert.DoesNotThrow(() => VehicleBay.Validate(loaded));
        }

        [Test]
        public void BrokenOrdersAreRejected()
        {
            VehicleSnapshot[] With(VehicleSnapshot entry)
            {
                var all = Fleet();
                all[(int)Bike] = entry;
                return all;
            }
            Assert.DoesNotThrow(() => VehicleBay.Validate(With(new VehicleSnapshot())), "no order (older saves)");
            Assert.DoesNotThrow(() => VehicleBay.Validate(With(new VehicleSnapshot { order = 2, orderSeconds = .5f, orderPaid = 150 })));
            Assert.Throws<InvalidDataException>(() => VehicleBay.Validate(With(new VehicleSnapshot { order = 3 })), "unknown state");
            Assert.Throws<InvalidDataException>(() => VehicleBay.Validate(With(new VehicleSnapshot { order = -1 })));
            Assert.Throws<InvalidDataException>(() => VehicleBay.Validate(With(
                new VehicleSnapshot { owned = true, order = 1, orderSeconds = .5f, orderPaid = 150 })), "owned and ordered");
            Assert.Throws<InvalidDataException>(() => VehicleBay.Validate(With(
                new VehicleSnapshot { order = 1, orderSeconds = -1, orderPaid = 150 })), "negative time");
            Assert.Throws<InvalidDataException>(() => VehicleBay.Validate(With(
                new VehicleSnapshot { order = 1, orderSeconds = float.NaN, orderPaid = 150 })));
            Assert.Throws<InvalidDataException>(() => VehicleBay.Validate(With(
                new VehicleSnapshot { order = 1, orderSeconds = VehicleOrders.MaxSeconds + 1, orderPaid = 150 })), "longer than any build");
            Assert.Throws<InvalidDataException>(() => VehicleBay.Validate(With(
                new VehicleSnapshot { order = 1, orderSeconds = .5f, orderPaid = -150 })), "negative payment");
            Assert.Throws<InvalidDataException>(() => VehicleBay.Validate(With(new VehicleSnapshot { orderPaid = 150 })), "payment without order");
        }

        [Test]
        public void ABankPurchaseOnAFreeSiteIsOwnedAtOnce()
        {
            var wallet = HandToolTests.Wallet(2, 500);
            var state = new VehicleSnapshot();
            var site = new Site();
            // VehicleBay.TryBuy: an order with build time 0 at the base parking site, advanced in the same call.
            Assert.IsTrue(VehicleOrders.TryOrder(Bike, state, wallet, true, 0, true));
            Assert.IsTrue(state.orderAtBase);
            Assert.AreEqual(OrderStep.Delivered, VehicleOrders.Advance(Bike, state, 0, site.At));
            Assert.IsTrue(state.owned, "owned at once, as before the orders");
            Assert.AreEqual(500 - Price, wallet.Credits);
            Assert.IsFalse(state.orderAtBase);

            var blocked = new VehicleSnapshot();
            var other = HandToolTests.Wallet(2, 500);
            Assert.IsTrue(VehicleOrders.TryOrder(Bike, blocked, other, true, 0, true));
            Assert.AreEqual(OrderStep.Waiting, VehicleOrders.Advance(Bike, blocked, 0, new Site { Free = false }.At));
            Assert.IsFalse(blocked.owned, "a blocked parking site waits instead of using the fallback pose");
            Assert.AreEqual(500 - Price, other.Credits);
        }
    }
}
