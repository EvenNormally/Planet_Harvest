using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PlanetHarvest.Buildings;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Progression;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>Rules of buffer store, silo and industrial store (ENTSCHEIDUNGEN.md #297, #298).</summary>
    public sealed class StorageRulesTests
    {
        private const long Unit = BuildingFixture.Unit;
        private const MaterialId Stone = MaterialId.Stone, Iron = MaterialId.IronOre;
        private FreightProgram program;
        private BuildingLedger ledger;

        [SetUp]
        public void SetUp() => program = BuildingFixture.Program();

        private Building Store(BuildingKind kind, int level = 0, int[] config = null)
        {
            ledger = new BuildingLedger();
            ledger.Restore(new BuildingsSnapshot
            {
                nextId = 2,
                buildings = new[]
                {
                    new BuildingSnapshot
                    {
                        id = 1, kind = (int)kind, level = level, address = new GridAddress(0, new Vector2Int(6, 4), 0), foot = -.25f,
                        content = new long[HarvestInventory.MaterialSlots], config = config
                    }
                }
            }, BuildingFixture.Sites().Capture(), program);
            return ledger.Find(1);
        }

        private static HarvestInventory Pack(MaterialId material, long cubicMetres)
        {
            var pack = new HarvestInventory(1000000 * Unit);
            Assert.IsTrue(pack.TryAdd(material, cubicMetres * Unit));
            return pack;
        }

        [Test]
        public void WithoutRulesAStoreTakesAndHandsOutEverything()
        {
            foreach (var kind in new[] { BuildingKind.Buffer, BuildingKind.GreatStore })
            {
                var store = Store(kind);
                Assert.IsTrue(StorageRules.Takes(store, program, Stone), kind.ToString());
                Assert.AreEqual(long.MaxValue, StorageRules.Room(store, Stone));
                Assert.AreEqual(90 * Unit, StorageRules.Accept(store, program, 7, Pack(Stone, 90), Stone, 90 * Unit, 0));
                Assert.AreEqual(90 * Unit, StorageRules.Offers(store, 0, Stone));
                var hopper = new HarvestInventory(1000 * Unit);
                Assert.AreEqual(90 * Unit, StorageRules.Supply(store, 0, hopper, Stone, long.MaxValue, 0));
                Assert.AreEqual(0, store.Content.Amount);
            }
        }

        /// <summary>Scenario 6 of the plan: 700 m³ into a store with a maximum of 400 leave 400 there and 300 behind the overflow.</summary>
        [Test]
        public void AnOverflowStoreKeepsItsMaximumAndPassesTheRestOn()
        {
            var rules = StorageRules.WithOutlet(StorageRules.WithMax(null, Stone, 400), 0, OutletMode.Overflow, 1, 0, 0);
            var store = Store(BuildingKind.Buffer, 1, rules);
            HarvestInventory source = Pack(Stone, 700), second = new HarvestInventory(1000 * Unit);
            for (int step = 0; step < 200; step++)
            {
                StorageRules.Accept(store, program, 7, source, Stone, 16 * Unit, step * .5f);
                StorageRules.Supply(store, 0, second, Stone, 16 * Unit, step * .5f);
                Assert.LessOrEqual(store.Content.Amount, 400 * Unit + StorageRules.Margin(store.Content.Capacity));
                Assert.AreEqual(700 * Unit, source.Amount + store.Content.Amount + second.Amount, "nothing is lost on the way");
            }
            Assert.AreEqual(400 * Unit, store.Content.Amount);
            Assert.AreEqual(300 * Unit, second.Amount);
        }

        [Test]
        public void WithoutAnOverflowTheMaximumStopsTheChain()
        {
            var store = Store(BuildingKind.Buffer, 1, StorageRules.WithMax(null, Stone, 400));
            var source = Pack(Stone, 700);
            Assert.AreEqual(400 * Unit, StorageRules.Accept(store, program, 7, source, Stone, 700 * Unit, 0));
            Assert.AreEqual(0, StorageRules.Room(store, Stone));
            Assert.AreEqual(300 * Unit, source.Amount);
            Assert.AreEqual(long.MaxValue, StorageRules.Room(store, Iron), "each material has its own maximum");
        }

        /// <summary>Scenario 8 of the plan: with a minimum of 1 000 only 400 of 1 400 m³ leave; hands still reach everything.</summary>
        [Test]
        public void TheMinimumStaysForChainsButNotForHands()
        {
            var store = Store(BuildingKind.Buffer, 1, StorageRules.WithMin(null, Iron, 1000));
            store.Content.TryAdd(Iron, 1400 * Unit);
            var hopper = new HarvestInventory(5000 * Unit);
            Assert.AreEqual(400 * Unit, StorageRules.Supply(store, 0, hopper, Iron, long.MaxValue, 0));
            Assert.AreEqual(0, StorageRules.Supply(store, 0, hopper, Iron, long.MaxValue, 5));
            Assert.AreEqual(1000 * Unit, store.Content.Amount);
            Assert.AreEqual(1000 * Unit, BufferRules.Take(store.Content, new HarvestInventory(5000 * Unit)));
        }

        [Test]
        public void ASiloTakesOnlyItsChosenMaterial()
        {
            var store = Store(BuildingKind.Silo);
            Assert.IsFalse(StorageRules.Takes(store, program, Stone), "nothing before a choice");
            Assert.IsTrue(ledger.SetConfig(1, StorageRules.WithOnly(null, Stone)));
            Assert.IsTrue(StorageRules.Takes(store, program, Stone));
            Assert.IsFalse(StorageRules.Takes(store, program, Iron));
            Assert.AreEqual(5 * Unit, StorageRules.Accept(store, program, 7, Pack(Stone, 5), Stone, 5 * Unit, 0));
            Assert.IsTrue(ledger.SetConfig(1, StorageRules.WithOnly(store.Config, Iron)));
            Assert.IsFalse(StorageRules.Takes(store, program, Iron), "the stone has to leave first");
            Assert.AreEqual(5 * Unit, StorageRules.Offers(store, 0, Stone), "and it may leave");
            BufferRules.Take(store.Content, new HarvestInventory(50 * Unit));
            Assert.IsTrue(StorageRules.Takes(store, program, Iron));
        }

        [Test]
        public void BlockedMaterialsAndClosedPortsMoveNothing()
        {
            var rules = StorageRules.WithInlet(StorageRules.WithAllowed(null, Iron, false), 7, false, 1, 0, new List<int> { 7, 8 });
            rules = StorageRules.WithOutlet(rules, 0, OutletMode.Off, 1, 0, 0);
            var store = Store(BuildingKind.Buffer, 1, rules);
            Assert.AreEqual(0, StorageRules.Accept(store, program, 8, Pack(Iron, 5), Iron, 5 * Unit, 0), "blocked material");
            Assert.AreEqual(0, StorageRules.Accept(store, program, 7, Pack(Stone, 5), Stone, 5 * Unit, 0), "closed inlet");
            Assert.AreEqual(5 * Unit, StorageRules.Accept(store, program, 8, Pack(Stone, 5), Stone, 5 * Unit, 0), "the other inlet is open");
            Assert.IsFalse(StorageRules.Holds(store, 0, Stone, 0), "closed outlet");
            Assert.IsTrue(StorageRules.Holds(store, 1, Stone, 0));
            Assert.IsFalse(StorageRules.Holds(store, 2, Stone, 0), "level 2 has two outlets");
        }

        [Test]
        public void AnOutletWaitsForItsFillLevel()
        {
            var store = Store(BuildingKind.Buffer, 0, StorageRules.WithOutlet(null, 0, OutletMode.Normal, 1, 0, 50));
            store.Content.TryAdd(Stone, 199 * Unit);
            Assert.AreEqual(0, StorageRules.Offers(store, 0, Stone));
            store.Content.TryAdd(Stone, Unit);
            Assert.AreEqual(200 * Unit, StorageRules.Offers(store, 0, Stone));
        }

        [Test]
        public void ALimitPerMinuteHoldsOverTime()
        {
            var store = Store(BuildingKind.Buffer, 2, StorageRules.WithOutlet(null, 0, OutletMode.Normal, 1, 240, 0));
            store.Content.TryAdd(Stone, 6000 * Unit);
            var hopper = new HarvestInventory(6000 * Unit);
            for (int step = 0; step <= 240; step++) StorageRules.Supply(store, 0, hopper, Stone, 100 * Unit, step * .25f);
            Assert.That(hopper.Amount / (double)Unit, Is.EqualTo(240).Within(9), "one minute, plus the volume saved up at the start");
        }

        [Test]
        public void TheMoreImportantOutletIsServedFirst()
        {
            var rules = StorageRules.WithOutlet(null, 1, OutletMode.Normal, 2, 0, 0);
            var store = Store(BuildingKind.Buffer, 1, rules);
            HarvestInventory first = new HarvestInventory(5000 * Unit), second = new HarvestInventory(5000 * Unit);
            for (int step = 0; step < 40; step++)
            {
                store.Content.TryAdd(Stone, 4 * Unit);
                StorageRules.Supply(store, 0, first, Stone, 10 * Unit, step * .5f);
                StorageRules.Supply(store, 1, second, Stone, 10 * Unit, step * .5f);
            }
            Assert.AreEqual(160 * Unit, first.Amount, "the first outlet wants more than there is");
            Assert.AreEqual(0, second.Amount);
            // Once the first one asks no more, the second one gets everything.
            store.Content.TryAdd(Stone, 20 * Unit);
            Assert.AreEqual(20 * Unit, StorageRules.Supply(store, 1, second, Stone, 50 * Unit, 30));
        }

        [Test]
        public void ForeignOrBrokenRulesAreRefused()
        {
            var good = StorageRules.Default();
            Assert.IsTrue(StorageRules.Valid(BuildingKind.Buffer, good));
            Assert.IsFalse(StorageRules.Valid(BuildingKind.Sorter, good));
            Assert.IsFalse(StorageRules.Valid(BuildingKind.Buffer, new int[9]));
            Assert.IsFalse(StorageRules.Valid(BuildingKind.Buffer, StorageRules.WithOnly(good, Stone)), "only a silo keeps one material");
            Assert.IsFalse(StorageRules.Valid(BuildingKind.Silo, StorageRules.WithOnly(good, MaterialId.Water)));
            Assert.IsFalse(StorageRules.Valid(BuildingKind.Buffer, StorageRules.WithMin(good, Stone, -1)));
            Assert.IsFalse(StorageRules.Valid(BuildingKind.Buffer, StorageRules.WithOutlet(good, 0, (OutletMode)3, 1, 0, 0)));
            Assert.IsFalse(StorageRules.Valid(BuildingKind.Buffer, StorageRules.WithOutlet(good, 0, OutletMode.Normal, 5, 0, 0)));
            var pushed = StorageRules.WithMin(StorageRules.WithMax(good, Stone, 400), Stone, 500);
            Assert.AreEqual(500, StorageRules.Max(pushed, Stone), "the maximum follows the minimum");
            Assert.IsTrue(StorageRules.Valid(BuildingKind.Buffer, pushed));
        }

        [Test]
        public void InletRulesFollowTheChainAndForgetChainsThatAreGone()
        {
            var arriving = new List<int> { 11, 12, 13, 14 };
            int[] rules = null;
            foreach (int line in arriving) rules = StorageRules.WithInlet(rules, line, false, 2, 60, arriving);
            Assert.IsTrue(StorageRules.InletOn(rules, 99), "a chain without rules is open");
            rules = StorageRules.WithInlet(rules, 15, true, 3, 120, new List<int> { 12, 13, 15 });
            Assert.IsTrue(StorageRules.InletOn(rules, 11), "chain 11 is gone and forgotten");
            Assert.IsFalse(StorageRules.InletOn(rules, 12));
            Assert.AreEqual(3, StorageRules.InletPriority(rules, 15));
            Assert.AreEqual(120, StorageRules.InletRate(rules, 15));
            Assert.IsTrue(StorageRules.Valid(BuildingKind.GreatStore, rules));
        }

        [Test]
        public void RulesSurviveTextAndSnapshot()
        {
            var rules = StorageRules.WithInlet(StorageRules.WithMax(StorageRules.WithMin(null, Iron, 1000), Iron, 160000), 2000000000, true, 4, 9600, null);
            string text = BuildingConfigText.Format(rules);
            Assert.LessOrEqual(text.Length, BuildingConfigText.MaxLength);
            CollectionAssert.AreEqual(rules, BuildingConfigText.Parse(text));
            Assert.IsNull(BuildingConfigText.Parse("1,x"));
            Assert.IsNull(BuildingConfigText.Parse(new string('1', BuildingConfigText.MaxLength + 1)));
            var store = Store(BuildingKind.GreatStore, 1, rules);
            CollectionAssert.AreEqual(rules, store.Config);
            CollectionAssert.AreEqual(rules, ledger.Capture().buildings[0].config);
        }

        [Test]
        public void PortsAndCapacitiesFollowTheLevel()
        {
            Assert.AreEqual(new[] { 1, 2, 3 }, new[] { 0, 1, 2 }.Select(l => StorageRules.Inputs(BuildingKind.Buffer, l)));
            Assert.AreEqual(new[] { 1, 2, 2 }, new[] { 0, 1, 2 }.Select(l => StorageRules.Outputs(BuildingKind.Silo, l)));
            Assert.AreEqual(4, StorageRules.Outputs(BuildingKind.GreatStore, 0));
            Assert.AreEqual(new long[] { 1600, 6400, 25600 }, new[] { 0, 1, 2 }.Select(l => BuildingCatalog.Get(BuildingKind.Silo).StorageVolume(l) / Unit));
            Assert.AreEqual(new long[] { 40000, 160000 }, new[] { 0, 1 }.Select(l => BuildingCatalog.Get(BuildingKind.GreatStore).StorageVolume(l) / Unit));
        }

        [Test]
        public void ASaveOfVersion27KeepsItsStoresAndGetsNoRules()
        {
            var state = new ExpeditionSnapshot
            {
                version = 27, host = new MinerSnapshot { amounts = new long[HarvestInventory.MaterialSlots] },
                freight = new FreightSnapshot { deliveredByMaterial = new long[HarvestInventory.MaterialSlots], loadsByMaterial = new long[HarvestInventory.MaterialSlots] }
            };
            var store = Store(BuildingKind.Buffer);
            store.Content.TryAdd(Stone, 123 * Unit);
            state.buildings = ledger.Capture();
            long before = state.Booked(Stone);
            state.Upgrade(TestFreight.Act1());
            Assert.AreEqual(ExpeditionSnapshot.CurrentVersion, state.version);
            Assert.AreEqual(before, state.Booked(Stone));
            Assert.AreEqual(123 * Unit, state.buildings.buildings[0].content[(int)Stone]);
        }
    }
}
