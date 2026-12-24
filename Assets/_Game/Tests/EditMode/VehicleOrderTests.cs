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
            var wallet = HandToolTests.Wallet(StageGate.Workshop, 1000);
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
            var wallet = HandToolTests.Wallet(StageGate.Workshop, 1000);
            var state = new VehicleSnapshot();
            Assert.IsTrue(VehicleOrders.TryOrder(Bike, state, wallet, true, VehicleOrders.Duration(Bike), false));
            Assert.AreEqual(OrderBlock.Pending, VehicleOrders.Check(Bike, state, wallet, true), "buy button locked");
            Assert.IsFalse(VehicleOrders.TryOrder(Bike, state, wallet, true, VehicleOrders.Duration(Bike), false), "double click");
            Assert.IsFalse(VehicleOrders.TryOrder(Bike, state, wallet, true, 0, true), "base order while the workshop builds");
            Assert.AreEqual(1000 - Price, wallet.Credits, "charged exactly once");
            Assert.AreEqual(Price, state.orderPaid);
        }

        [Test]
        public void OrdersNeedTheShopTheUnlockAndTheCredits()
        {
            var state = new VehicleSnapshot();
            var rich = HandToolTests.Wallet(StageGate.Workshop, 1000);
            Assert.AreEqual(OrderBlock.NotAtShop, VehicleOrders.Check(Bike, state, rich, false));
            Assert.IsFalse(VehicleOrders.TryOrder(Bike, state, rich, false, 0, false));
            var early = HandToolTests.Wallet(StageGate.Workshop - 1, 1000);
            Assert.AreEqual(OrderBlock.Locked, VehicleOrders.Check(Bike, state, early, true));
            Assert.IsFalse(VehicleOrders.TryOrder(Bike, state, early, true, 0, false));
            var poor = HandToolTests.Wallet(StageGate.Workshop, Price - 1);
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
            var wallet = HandToolTests.Wallet(StageGate.Workshop, 1000);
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
            var wallet = HandToolTests.Wallet(StageGate.Workshop, 1000);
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
            var wallet = HandToolTests.Wallet(StageGate.Workshop, 1000);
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
            // Version 19 appends Queued = 3; the first unknown state is 4.
            Assert.Throws<InvalidDataException>(() => VehicleBay.Validate(With(new VehicleSnapshot { order = 4 })), "unknown state");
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
        public void TheVersion19OrderFieldsAreValidatedAndCleared()
        {
            VehicleSnapshot[] With(VehicleSnapshot entry)
            {
                var all = Fleet();
                all[(int)Bike] = entry;
                return all;
            }
            VehicleSnapshot Open() => new VehicleSnapshot { order = 1, orderSeconds = 30, orderPaid = 150, orderWorkshop = 7, orderTotal = 45 };

            Assert.AreEqual(3, (int)VehicleOrderState.Queued, "appended, save format");
            Assert.AreEqual(90f, VehicleOrders.MaxTotalSeconds, "the drone assembly cap");
            Assert.AreEqual(AssemblyPhases.MaxSeconds, VehicleOrders.MaxTotalSeconds);
            Assert.DoesNotThrow(() => VehicleBay.Validate(With(Open())), "30 s left of 45 s (beyond the old 8 s)");
            Assert.DoesNotThrow(() => VehicleBay.Validate(With(new VehicleSnapshot { order = 3, orderSeconds = 20, orderPaid = 150, orderTotal = 20 })),
                "a queued order");
            var full = Open();
            full.orderSeconds = full.orderTotal = VehicleOrders.MaxTotalSeconds;
            Assert.DoesNotThrow(() => VehicleBay.Validate(With(full)), "the longest build");

            var placed = Open();
            placed.orderPlaced = true;
            placed.orderPosition = new Vector3(10, 340, -4);
            placed.orderRotation = Quaternion.Euler(0, 90, 0);
            Assert.DoesNotThrow(() => VehicleBay.Validate(With(placed)), "a placed order with a valid pose");
            var copy = JsonUtility.FromJson<VehicleSnapshot>(JsonUtility.ToJson(placed));
            Assert.AreEqual(7, copy.orderWorkshop);
            Assert.AreEqual(45f, copy.orderTotal);
            Assert.IsTrue(copy.orderPlaced);
            Assert.Less(Vector3.Distance(placed.orderPosition, copy.orderPosition), 1e-4f);
            Assert.Less(Quaternion.Angle(placed.orderRotation, copy.orderRotation), .01f);
            Assert.DoesNotThrow(() => VehicleBay.Validate(With(copy)));

            // An older entry without the fields: zeros, and the rotation (0, 0, 0, 0) means "not placed".
            var older = new VehicleSnapshot { order = 1, orderSeconds = .5f, orderPaid = 150 };
            Assert.AreEqual(0, older.orderWorkshop);
            Assert.AreEqual(0f, older.orderTotal);
            Assert.IsFalse(older.orderPlaced);
            Assert.AreEqual(0f, Quaternion.Dot(older.orderRotation, older.orderRotation));
            Assert.DoesNotThrow(() => VehicleBay.Validate(With(older)));

            void Rejects(VehicleSnapshot entry, string because) =>
                Assert.Throws<InvalidDataException>(() => VehicleBay.Validate(With(entry)), because);
            var longer = Open();
            longer.orderTotal = VehicleOrders.MaxTotalSeconds + 1;
            Rejects(longer, "a total beyond 90 s");
            var past = Open();
            past.orderSeconds = 46;
            Rejects(past, "more seconds left than the total");
            var legacy = Open();
            legacy.orderTotal = 0;
            legacy.orderSeconds = VehicleOrders.MaxSeconds + .5f;
            Rejects(legacy, "without a total the old cap of 8 s holds");
            var negativeTotal = Open();
            negativeTotal.orderTotal = -1;
            Rejects(negativeTotal, "negative total");
            var nanTotal = Open();
            nanTotal.orderTotal = float.NaN;
            Rejects(nanTotal, "NaN total");
            var negativeWorkshop = Open();
            negativeWorkshop.orderWorkshop = -2;
            Rejects(negativeWorkshop, "negative workshop id");
            var noRotation = Open();
            noRotation.orderPlaced = true;
            noRotation.orderPosition = new Vector3(10, 340, -4);
            Rejects(noRotation, "placed with the missing rotation (0, 0, 0, 0)");
            var far = Open();
            far.orderPlaced = true;
            far.orderPosition = new Vector3(0, 5000, 0);
            far.orderRotation = Quaternion.identity;
            Rejects(far, "placed beyond the pose bound");
            Rejects(new VehicleSnapshot { orderWorkshop = 3 }, "workshop without an order");
            Rejects(new VehicleSnapshot { orderTotal = 5 }, "total without an order");
            Rejects(new VehicleSnapshot { orderPlaced = true, orderRotation = Quaternion.identity, orderPosition = Vector3.up * 340 },
                "placed without an order");

            // Delivery and cancel clear every order field, so the entry validates as "no order" again.
            var wallet = HandToolTests.Wallet(StageGate.Workshop, 1000);
            var state = new VehicleSnapshot();
            Assert.IsTrue(VehicleOrders.TryOrder(Bike, state, wallet, true, VehicleOrders.Duration(Bike), false));
            state.orderWorkshop = 4;
            state.orderTotal = VehicleOrders.Duration(Bike);
            state.orderPlaced = true;
            state.orderPosition = new Vector3(1, 340, 1);
            state.orderRotation = Quaternion.identity;
            Assert.IsTrue(VehicleOrders.Cancel(state, wallet));
            Assert.AreEqual(0, state.orderWorkshop);
            Assert.AreEqual(0f, state.orderTotal);
            Assert.IsFalse(state.orderPlaced);
            Assert.DoesNotThrow(() => VehicleBay.Validate(With(state)));
        }

        [Test]
        public void ABaseOrderOnAFreeSiteIsOwnedAtOnce()
        {
            var wallet = HandToolTests.Wallet(StageGate.Workshop, 500);
            var state = new VehicleSnapshot();
            var site = new Site();
            // An order with build time 0 at the base parking site (open bank orders of older saves), advanced in the same call.
            Assert.IsTrue(VehicleOrders.TryOrder(Bike, state, wallet, true, 0, true));
            Assert.IsTrue(state.orderAtBase);
            Assert.AreEqual(OrderStep.Delivered, VehicleOrders.Advance(Bike, state, 0, site.At));
            Assert.IsTrue(state.owned, "owned at once, as before the orders");
            Assert.AreEqual(500 - Price, wallet.Credits);
            Assert.IsFalse(state.orderAtBase);

            var blocked = new VehicleSnapshot();
            var other = HandToolTests.Wallet(StageGate.Workshop, 500);
            Assert.IsTrue(VehicleOrders.TryOrder(Bike, blocked, other, true, 0, true));
            Assert.AreEqual(OrderStep.Waiting, VehicleOrders.Advance(Bike, blocked, 0, new Site { Free = false }.At));
            Assert.IsFalse(blocked.owned, "a blocked parking site waits instead of using the fallback pose");
            Assert.AreEqual(500 - Price, other.Credits);
        }
            // ------------------------------------------------------------------ workshop orders (version 19)

        /// <summary>A whole fleet snapshot with <paramref name="entry"/> at the slot of <paramref name="kind"/> (for validation).</summary>
        private static VehicleSnapshot[] Fleet(VehicleSnapshot entry, VehicleKind kind)
        {
            var all = Fleet();
            all[(int)kind] = entry;
            return all;
        }

        private static readonly Pose Place = new Pose(new Vector3(8, 310, 4), Quaternion.Euler(0, 90, 0));

        [Test]
        public void WorkshopBuildTimesDependOnWhereTheVehicleIsBuilt()
        {
            Assert.IsTrue(VehicleOrders.BuiltInBay(VehicleKind.HoverBike));
            Assert.IsTrue(VehicleOrders.BuiltInBay(VehicleKind.HoverHauler));
            Assert.IsTrue(VehicleOrders.BuiltInBay(VehicleKind.DriftCollector));
            foreach (var heavy in new[] { VehicleKind.GiantDrill, VehicleKind.BucketWheel, VehicleKind.CrystalCrawler, VehicleKind.Leviathan })
                Assert.IsFalse(VehicleOrders.BuiltInBay(heavy), heavy + " is assembled by drones in front of the hall");
            Assert.AreEqual(8.15f, VehicleOrders.AssemblyDuration(VehicleKind.HoverBike), 1e-4f);
            Assert.AreEqual(23.6f, VehicleOrders.AssemblyDuration(VehicleKind.GiantDrill), 1e-4f);
            Assert.AreEqual(29.6f, VehicleOrders.AssemblyDuration(VehicleKind.CrystalCrawler), 1e-4f);
            Assert.AreEqual(44f, VehicleOrders.AssemblyDuration(VehicleKind.BucketWheel), 1e-4f);
            Assert.AreEqual(90f, VehicleOrders.AssemblyDuration(VehicleKind.Leviathan), 1e-4f);
        }

        [Test]
        public void AWorkshopOrderQueuesGetsItsPlaceBuildsAndIsReleasedExactlyOnce()
        {
            int price = Price;
            var wallet = HandToolTests.Wallet(StageGate.Workshop, 5000);
            var state = new VehicleSnapshot();
            Assert.AreEqual(OrderBlock.Ok, VehicleOrders.Check(Bike, state, wallet, true), "precondition: unlocked and affordable");
            Assert.IsFalse(VehicleOrders.TryOrderAt(Bike, state, wallet, true, 0), "needs a workshop");
            Assert.IsTrue(VehicleOrders.TryOrderAt(Bike, state, wallet, true, 7));
            Assert.AreEqual(5000 - price, wallet.Credits, "charged at once");
            Assert.IsFalse(VehicleOrders.TryOrderAt(Bike, state, wallet, true, 7), "a second order charges nothing");
            Assert.AreEqual(5000 - price, wallet.Credits);
            Assert.AreEqual(VehicleOrderState.Queued, VehicleOrders.State(state));
            Assert.IsTrue(VehicleOrders.AtWorkshop(state));
            Assert.AreEqual(0f, VehicleOrders.Progress(state));
            float total = VehicleOrders.AssemblyDuration(Bike);
            Assert.AreEqual(total, state.orderTotal, 1e-5f);
            Assert.DoesNotThrow(() => VehicleBay.Validate(Fleet(state, Bike)));

            // Without a place no time runs.
            int asked = 0;
            bool clear = false;
            System.Func<VehicleKind, bool> free = _ => { asked++; return clear; };
            Assert.AreEqual(OrderStep.None, VehicleOrders.AdvancePlaced(Bike, state, 50, free));
            Assert.AreEqual(total, state.orderSeconds, 1e-5f);
            Assert.AreEqual(0, asked);

            Assert.IsTrue(VehicleOrders.Assign(state, Place));
            Assert.IsFalse(VehicleOrders.Assign(state, new Pose(Vector3.one, Quaternion.identity)), "the place stays fixed");
            Assert.AreEqual(VehicleOrderState.Building, VehicleOrders.State(state));
            Assert.AreEqual(Place.position, state.orderPosition);
            Assert.DoesNotThrow(() => VehicleBay.Validate(Fleet(state, Bike)));

            Assert.AreEqual(OrderStep.None, VehicleOrders.AdvancePlaced(Bike, state, total * .5f, free));
            Assert.AreEqual(.5f, VehicleOrders.Progress(state), 1e-4f);
            Assert.AreEqual(AssemblyPhase.Superstructure, AssemblyPhases.PhaseOf(VehicleOrders.Progress(state), out _));
            Assert.IsFalse(state.owned, "owned only after the release");
            Assert.AreEqual(0, asked, "the release is checked only at the end");

            // Finished, but a player stands inside: the order waits and asks again every half second.
            Assert.AreEqual(OrderStep.Waiting, VehicleOrders.AdvancePlaced(Bike, state, total, free));
            Assert.AreEqual(1, asked);
            Assert.AreEqual(1f, VehicleOrders.Progress(state));
            Assert.IsFalse(state.owned);
            Assert.AreEqual(OrderStep.None, VehicleOrders.AdvancePlaced(Bike, state, .2f, free));
            Assert.AreEqual(1, asked);
            Assert.AreEqual(OrderStep.None, VehicleOrders.AdvancePlaced(Bike, state, .3f, free));
            Assert.AreEqual(2, asked);
            Assert.DoesNotThrow(() => VehicleBay.Validate(Fleet(state, Bike)));

            clear = true;
            Assert.AreEqual(OrderStep.Delivered, VehicleOrders.AdvancePlaced(Bike, state, .5f, free));
            Assert.IsTrue(state.owned);
            Assert.AreEqual(Place.position, state.position, "the vehicle stands where it was built");
            Assert.AreEqual(0, state.orderWorkshop);
            Assert.IsFalse(state.orderPlaced);
            Assert.AreEqual(5000 - price, wallet.Credits, "delivery charges nothing");
            Assert.AreEqual(OrderStep.None, VehicleOrders.AdvancePlaced(Bike, state, 100, free), "delivered exactly once");
            Assert.DoesNotThrow(() => VehicleBay.Validate(Fleet(state, Bike)));
        }

        [Test]
        public void CancellingAWorkshopOrderRefundsInFullAtEveryStage()
        {
            foreach (int stage in new[] { 0, 1, 2 })
            {
                var wallet = HandToolTests.Wallet(StageGate.Workshop, 1000);
                var state = new VehicleSnapshot();
                Assert.IsTrue(VehicleOrders.TryOrderAt(Bike, state, wallet, true, 3));
                if (stage >= 1) Assert.IsTrue(VehicleOrders.Assign(state, Place));
                if (stage >= 2) Assert.AreEqual(OrderStep.Waiting, VehicleOrders.AdvancePlaced(Bike, state, 60, _ => false));
                Assert.IsTrue(VehicleOrders.Cancel(state, wallet), "stage " + stage);
                Assert.AreEqual(1000, wallet.Credits, "stage " + stage);
                Assert.IsFalse(state.owned);
                Assert.IsFalse(VehicleOrders.Open(state));
                Assert.DoesNotThrow(() => VehicleBay.Validate(Fleet(state, Bike)));
            }
        }

        [Test]
        public void AnOrderWhoseWorkshopIsGoneFinishesAtTheBase()
        {
            var wallet = HandToolTests.Wallet(StageGate.Workshop, 100000);
            var state = new VehicleSnapshot();
            Assert.IsTrue(VehicleOrders.TryOrderAt(Bike, state, wallet, true, 4));
            long paid = wallet.Credits;
            Assert.IsTrue(VehicleOrders.Assign(state, Place));
            Assert.IsTrue(VehicleOrders.ToBase(state));
            Assert.IsFalse(VehicleOrders.ToBase(state), "only once");
            Assert.IsTrue(state.orderAtBase);
            Assert.IsFalse(VehicleOrders.AtWorkshop(state));
            Assert.IsFalse(state.orderPlaced);
            Assert.LessOrEqual(state.orderSeconds, VehicleOrders.MaxSeconds, "the base builds within the short time");
            Assert.AreEqual(VehicleOrderState.Building, VehicleOrders.State(state));
            Assert.DoesNotThrow(() => VehicleBay.Validate(Fleet(state, Bike)));
            var site = new Site();
            Assert.AreEqual(OrderStep.Delivered, VehicleOrders.Advance(Bike, state, 10, site.At));
            Assert.IsTrue(state.owned);
            Assert.AreEqual(site.Position, state.position);
            Assert.AreEqual(paid, wallet.Credits, "nothing charged or refunded on the way");
        }
    }
}
