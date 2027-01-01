using System;
using NUnit.Framework;
using PlanetHarvest.Buildings;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Progression;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>Drone sender and receiver (ENTSCHEIDUNGEN.md #240): settings, flights, balance, save state.</summary>
    public sealed class CourierRulesTests
    {
        private const long Unit = BuildingFixture.Unit;
        private const int SenderId = 1, ReceiverId = 2;

        private static BuildingSnapshot Entry(int id, BuildingKind kind, int x, int y)
        {
            var entry = new BuildingSnapshot { id = id, kind = (int)kind, address = new GridAddress(0, new Vector2Int(x, y), 0), foot = -.25f };
            if (BuildingCatalog.Get(kind).HasStorage) entry.content = new long[HarvestInventory.MaterialSlots];
            return entry;
        }

        private static BuildingLedger Stations(FreightProgram program, BuildSites sites, long stone, long iron, int[] config, int level = 0)
        {
            var sender = Entry(SenderId, BuildingKind.DroneSender, -8, 0);
            sender.content[(int)MaterialId.Stone] = stone;
            sender.content[(int)MaterialId.IronOre] = iron;
            sender.config = config;
            sender.level = level;
            var ledger = new BuildingLedger();
            ledger.Restore(new BuildingsSnapshot { nextId = 3, buildings = new[] { sender, Entry(ReceiverId, BuildingKind.DroneReceiver, 4, 0) } },
                sites.Capture(), program);
            return ledger;
        }

        /// <summary>Pads 600 m apart on a 1000 m planet (the pure rules do not care about the grid address).</summary>
        private static Vector3? Pad(int id) =>
            id == SenderId ? Vector3.up * 1000 : id == ReceiverId ? Quaternion.Euler(0, 0, 34.4f) * Vector3.up * 1000 : (Vector3?)null;

        private static int[] Route(CourierStart start = CourierStart.Full, int mask = 0, int threshold = 10) =>
            new[] { ReceiverId, mask, (int)start, threshold, 1 };

        private static long Total(BuildingLedger ledger, MaterialId material) => ledger.Holding(material);

        private static void Fly(BuildingLedger ledger, FreightProgram program, float seconds, float step = .5f)
        {
            for (float t = 0; t < seconds; t += step) CourierRules.Step(ledger, program, Pad, step, t);
        }

        [Test]
        public void TheFinaleSettlesTheLoadOfADroneUnderWayAndTheDroneComesHomeEmpty()
        {
            var program = BuildingFixture.Program();
            var ledger = Stations(program, BuildingFixture.Sites(), 50 * Unit, 0, Route());
            Fly(ledger, program, 8);
            Assert.AreEqual(CourierPhase.Out, ledger.Couriers[0].Phase, "precondition: a load is in the air");
            var catcher = new HarvestInventory(1000 * Unit);
            Assert.AreEqual(50 * Unit, ledger.DrainContents(catcher, program), "sender and drone");
            Assert.AreEqual(50 * Unit, catcher.AmountOf(MaterialId.Stone));
            Assert.AreEqual(0, ledger.Holding(MaterialId.Stone), "nothing stays in the air");
            Assert.AreEqual(0, ledger.DrainContents(catcher, program), "a second run finds nothing");
            Fly(ledger, program, 90);
            Assert.AreEqual(0, ledger.Couriers.Count, "the empty drone landed");
            Assert.AreEqual(0, ledger.Holding(MaterialId.Stone));
        }

        [Test]
        public void SettingsAreCheckedAndTravelAsText()
        {
            Assert.IsTrue(CourierRules.Valid(CourierRules.Default()));
            Assert.IsFalse(CourierRules.Enabled(new[] { 0, 0, 0, 10, 0 }));
            Assert.IsFalse(CourierRules.Valid(new[] { 0, 1, 0, 10, 1 }), "mask names MaterialId.None");
            Assert.IsFalse(CourierRules.Valid(new[] { 0, 0, 3, 10, 1 }), "unknown start rule");
            Assert.IsFalse(CourierRules.Valid(new[] { 0, 0, 0, 601, 1 }), "threshold too high");
            Assert.IsFalse(CourierRules.Valid(new[] { -1, 0, 0, 10, 1 }), "negative receiver");
            Assert.IsFalse(CourierRules.Valid(new[] { 0, 0, 0, 10 }), "too short");
            var route = Route(CourierStart.MinLoad, SorterRules.Bit(MaterialId.Stone), 25);
            CollectionAssert.AreEqual(route, CourierRules.Parse(CourierRules.Format(route)));
            Assert.IsNull(CourierRules.Parse("1,2,3"));
            Assert.IsNull(CourierRules.Parse("2,0,0,10,7"));
            Assert.IsTrue(BuildingLedger.ValidConfig(BuildingKind.DroneSender, route));
            Assert.IsFalse(BuildingLedger.ValidConfig(BuildingKind.DroneReceiver, route), "only senders keep settings");
            Assert.IsFalse(BuildingLedger.ValidConfig(BuildingKind.Sorter, route), "a sorter keeps its own rules");
            var program = BuildingFixture.Program();
            Assert.IsFalse(CourierRules.Carries(program, null, MaterialId.Water), "couriers carry no water");
            Assert.IsTrue(CourierRules.Carries(program, null, MaterialId.Stone), "no choice = everything");
            Assert.IsFalse(CourierRules.Carries(program, route, MaterialId.IronOre));
        }

        [Test]
        public void AFlightCarriesAFullLoadToTheReceiverAndTheBalanceNeverChanges()
        {
            var program = BuildingFixture.Program();
            var sites = BuildingFixture.Sites();
            var ledger = Stations(program, sites, 50 * Unit, 0, Route());
            Assert.Greater(CourierRules.FlightLength(Pad(SenderId).Value, Pad(ReceiverId).Value), 600, "climb, arc and descent");
            Assert.IsTrue(CourierRules.Step(ledger, program, Pad, .5f, 0), "a full drone load waits: the drone starts");
            Assert.AreEqual(1, ledger.Couriers.Count, "level 1: one drone");
            Assert.AreEqual(CourierRules.Capacity(0), ledger.Couriers[0].Cargo.Amount);
            Assert.AreEqual(30 * Unit, ledger.Find(SenderId).Content.Amount, "booked out of the sender at the start");
            Assert.AreEqual(50 * Unit, Total(ledger, MaterialId.Stone), "the drone's load is a balance line");
            float flight = 2 * CourierRules.DockSeconds + CourierRules.FlightLength(Pad(SenderId).Value, Pad(ReceiverId).Value) / CourierRules.Speed;
            for (float t = 0; t < flight + 2; t += .5f)
            {
                CourierRules.Step(ledger, program, Pad, .5f, t);
                Assert.AreEqual(50 * Unit, Total(ledger, MaterialId.Stone), "nothing lost or doubled at " + t);
                var courier = ledger.Couriers.Count > 0 ? ledger.Couriers[0] : null;
                if (courier != null && courier.Phase == CourierPhase.Out)
                {
                    var point = CourierRules.Position(courier, Pad);
                    Assert.IsTrue(point.HasValue);
                    Assert.GreaterOrEqual(point.Value.magnitude, 1000 - .01f, "the flight never dives into the planet");
                }
            }
            Assert.AreEqual(20 * Unit, ledger.Find(ReceiverId).Content.AmountOf(MaterialId.Stone), "the load arrived");
            Fly(ledger, program, 2 * flight + 10);
            Assert.AreEqual(40 * Unit, ledger.Find(ReceiverId).Content.AmountOf(MaterialId.Stone), "second full load flew too");
            Assert.AreEqual(10 * Unit, ledger.Find(SenderId).Content.Amount, "10 m³ wait for a full load");
            Fly(ledger, program, flight * 2);
            Assert.AreEqual(10 * Unit, ledger.Find(SenderId).Content.Amount, "Full start: a part load stays");
            Assert.AreEqual(50 * Unit, Total(ledger, MaterialId.Stone));
        }

        [Test]
        public void MinimumLoadAndMaterialChoiceDecideWhatFlies()
        {
            var program = BuildingFixture.Program();
            var sites = BuildingFixture.Sites();
            var ledger = Stations(program, sites, 6 * Unit, 12 * Unit, Route(CourierStart.MinLoad, SorterRules.Bit(MaterialId.IronOre), 10));
            Assert.AreEqual(12 * Unit, CourierRules.Waiting(ledger.Find(SenderId), program), "only iron counts");
            Assert.IsTrue(CourierRules.Step(ledger, program, Pad, .5f, 0));
            Assert.AreEqual(12 * Unit, ledger.Couriers[0].Cargo.AmountOf(MaterialId.IronOre));
            Assert.AreEqual(0, ledger.Couriers[0].Cargo.AmountOf(MaterialId.Stone), "stone is not chosen");
            var off = Stations(program, sites, 40 * Unit, 0, new[] { ReceiverId, 0, 0, 10, 0 });
            Assert.IsFalse(CourierRules.Step(off, program, Pad, .5f, 0), "switched off");
            Assert.AreEqual("courier.off", CourierRules.Problem(off, off.Find(SenderId)));
            var lost = Stations(program, sites, 40 * Unit, 0, new[] { 9, 0, 0, 10, 1 });
            Assert.AreEqual("courier.noReceiver", CourierRules.Problem(lost, lost.Find(SenderId)));
            Assert.IsFalse(CourierRules.Step(lost, program, Pad, .5f, 0));
            Assert.AreEqual(0, lost.Couriers.Count);
        }

        [Test]
        public void ARemovedReceiverSendsTheDroneHomeAndABusySenderStays()
        {
            var program = BuildingFixture.Program();
            var sites = BuildingFixture.Sites();
            var wallet = BuildingFixture.Wallet(0, 0, program);
            var ledger = Stations(program, sites, 20 * Unit, 0, Route());
            Assert.IsTrue(CourierRules.Step(ledger, program, Pad, .5f, 0));
            // Loaded, and four seconds on its way.
            Fly(ledger, program, CourierRules.DockSeconds + 4);
            Assert.AreEqual(CourierPhase.Out, ledger.Couriers[0].Phase);
            var catcher = new HarvestInventory(1000 * Unit);
            Assert.IsFalse(BuildRules.Remove(SenderId, ledger, sites, wallet, catcher, out _, out string reason));
            Assert.AreEqual("courier.away", reason, "its drones' loads would have nowhere to go");
            Assert.IsTrue(BuildRules.Remove(ReceiverId, ledger, sites, wallet, catcher, out _, out _));
            // Saved or sent to a guest before the rules took the next step: still a valid state (home with the load).
            var between = ledger.Capture();
            Assert.IsTrue(BuildingLedger.Validate(between, sites.Capture(), program, out string error), error);
            Assert.AreEqual(0, between.couriers[0].receiver);
            Assert.AreEqual((int)CourierPhase.Back, between.couriers[0].phase);
            Fly(ledger, program, 4);
            Assert.AreEqual(CourierPhase.Back, ledger.Couriers[0].Phase, "home with the load");
            Assert.AreEqual(0, ledger.Couriers[0].Receiver);
            Assert.AreEqual(20 * Unit, Total(ledger, MaterialId.Stone));
            Fly(ledger, program, 60);
            Assert.AreEqual(0, ledger.Couriers.Count, "landed");
            Assert.AreEqual(20 * Unit, ledger.Find(SenderId).Content.AmountOf(MaterialId.Stone), "the load is back in the sender");
            Assert.IsTrue(BuildRules.Remove(SenderId, ledger, sites, wallet, catcher, out _, out _));
            Assert.AreEqual(20 * Unit, catcher.AmountOf(MaterialId.Stone));
        }

        [Test]
        public void DronesUnderWayAreSavedCheckedAndCountedInTheBalance()
        {
            var program = BuildingFixture.Program();
            var sites = BuildingFixture.Sites();
            var ledger = Stations(program, sites, 30 * Unit, 0, Route());
            Assert.IsTrue(CourierRules.Step(ledger, program, Pad, .5f, 0));
            Fly(ledger, program, 8);
            var state = ledger.Capture();
            Assert.AreEqual(1, state.couriers.Length);
            Assert.AreEqual(30 * Unit, BuildingLedger.Holding(state, MaterialId.Stone), "the saved balance line counts the load");
            Assert.IsTrue(BuildingLedger.Validate(state, sites.Capture(), program, out string error), error);
            var copy = new BuildingLedger();
            copy.Restore(state, sites.Capture(), program);
            Assert.AreEqual(1, copy.Couriers.Count);
            Assert.AreEqual(ledger.Couriers[0].Phase, copy.Couriers[0].Phase);
            Assert.AreEqual(ledger.Couriers[0].Progress, copy.Couriers[0].Progress, 1e-5f);
            Assert.AreEqual(20 * Unit, copy.Couriers[0].Cargo.Amount);
            Assert.IsTrue(copy.SameLayout(state));
            int revision = copy.ContentRevision;
            Assert.IsTrue(copy.RestoreContent(state), "a guest takes the drones with the content");
            Assert.AreNotEqual(revision, copy.ContentRevision);

            var orphan = ledger.Capture();
            orphan.couriers[0].sender = ReceiverId;
            Assert.IsFalse(BuildingLedger.Validate(orphan, sites.Capture(), program, out _), "a courier needs its sender");
            var overloaded = ledger.Capture();
            overloaded.couriers[0].cargo[(int)MaterialId.Stone] = 99 * Unit;
            Assert.IsFalse(BuildingLedger.Validate(overloaded, sites.Capture(), program, out _), "more than a drone carries");
            var stray = ledger.Capture();
            stray.couriers[0].receiver = 0;
            Assert.IsFalse(BuildingLedger.Validate(stray, sites.Capture(), program, out _), "only a drone on its way home has no receiver");
            stray.couriers[0].phase = (int)CourierPhase.Back;
            Assert.IsTrue(BuildingLedger.Validate(stray, sites.Capture(), program, out error), error);
            var twice = ledger.Capture();
            twice.couriers = new[] { twice.couriers[0], twice.couriers[0] };
            Assert.IsFalse(BuildingLedger.Validate(twice, sites.Capture(), program, out _), "one drone flies once");
        }

        [Test]
        public void OneDroneLoadsAtATimeAndTheNextWaitsAboveABusyDeck()
        {
            var program = BuildingFixture.Program();
            var sites = BuildingFixture.Sites();
            var ledger = Stations(program, sites, 200 * Unit, 0, Route(), 2);
            Assert.AreEqual(3, CourierRules.DronesOf(2));
            CourierRules.Step(ledger, program, Pad, .5f, 0);
            Assert.AreEqual(1, ledger.Couriers.Count, "three drones and three loads wait, but the deck takes one");
            float time = .5f;
            for (; time < CourierRules.DockSeconds + 1; time += .5f)
            {
                int loading = 0;
                foreach (var c in ledger.Couriers) if (c.Phase == CourierPhase.Loading) loading++;
                Assert.LessOrEqual(loading, 1, "at " + time);
                CourierRules.Step(ledger, program, Pad, .5f, time);
            }
            Assert.AreEqual(2, ledger.Couriers.Count, "the second one took the deck when the first had left");
            Assert.AreEqual(200 * Unit, Total(ledger, MaterialId.Stone));

            // At the receiver: never two unloading, the later one holds above the deck and never sinks back.
            bool waited = false;
            float flight = CourierRules.FlightLength(Pad(SenderId).Value, Pad(ReceiverId).Value) / CourierRules.Speed;
            var last = new float[3];
            for (float until = time + flight + 6 * CourierRules.DockSeconds; time < until; time += .25f)
            {
                CourierRules.Step(ledger, program, Pad, .25f, time);
                int unloading = 0;
                for (int i = 0; i < ledger.Couriers.Count; i++)
                {
                    var c = ledger.Couriers[i];
                    if (c.Phase == CourierPhase.Unloading) unloading++;
                    if (c.Phase != CourierPhase.Out) { last[c.Drone] = 0; continue; }
                    Assert.GreaterOrEqual(c.Progress, last[c.Drone], "a waiting drone never flies back");
                    last[c.Drone] = c.Progress;
                    if (CourierRules.Ahead(ledger.Couriers, i) > 0 && CourierRules.Remaining(c) <= CourierRules.HoldMetres * 3 + .5f)
                    {
                        waited = true;
                        Assert.GreaterOrEqual(CourierRules.Remaining(c), CourierRules.HoldMetres - .01f, "it holds above the deck");
                    }
                }
                Assert.LessOrEqual(unloading, 1, "one drone on the receiver's deck at " + time);
                Assert.AreEqual(200 * Unit, Total(ledger, MaterialId.Stone), "nothing lost or doubled at " + time);
            }
            Assert.IsTrue(waited, "drones five seconds apart on a deck that takes five seconds: one had to wait");
            Assert.Greater(ledger.Find(ReceiverId).Content.AmountOf(MaterialId.Stone), 2 * CourierRules.Capacity(2) - 1, "and still every load arrived");
        }
    }
}
