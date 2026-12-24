using NUnit.Framework;
using PlanetHarvest.Buildings;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Progression;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>Cargo dock (ENTSCHEIDUNGEN.md #305, plan LOGISTIKNETZ §5.2 and §11.4).</summary>
    public sealed class DockRulesTests
    {
        private const long Unit = BuildingFixture.Unit;
        private const MaterialId Stone = MaterialId.Stone, Iron = MaterialId.IronOre;
        private FreightProgram program;
        private BuildingLedger ledger;

        [SetUp]
        public void SetUp() => program = BuildingFixture.Program();

        private Building Dock(int level = 0, int[] config = null)
        {
            ledger = new BuildingLedger();
            ledger.Restore(new BuildingsSnapshot
            {
                nextId = 2,
                buildings = new[]
                {
                    new BuildingSnapshot
                    {
                        id = 1, kind = (int)BuildingKind.CargoDock, level = level, address = new GridAddress(0, new Vector2Int(8, 8), 0), foot = -.25f,
                        content = new long[HarvestInventory.MaterialSlots], config = config
                    }
                }
            }, BuildingFixture.Sites().Capture(), program);
            var dock = ledger.Find(1);
            Assert.IsNotNull(dock, "the dock and its pad fit the site");
            return dock;
        }

        private static HarvestInventory Hold(long capacity, MaterialId material = MaterialId.None, long cubicMetres = 0)
        {
            var hold = new HarvestInventory(capacity * Unit);
            if (cubicMetres > 0) Assert.IsTrue(hold.TryAdd(material, cubicMetres * Unit));
            return hold;
        }

        [Test]
        public void TheCatalogueFollowsThePlan()
        {
            var entry = BuildingCatalog.Get(BuildingKind.CargoDock);
            Assert.AreEqual("dock", entry.Id);
            Assert.AreEqual(new Vector2Int(4, 4), entry.Cells);
            Assert.AreEqual(new Vector2Int(4, 4), entry.Reserved, "a free 4 × 4 pad");
            Assert.AreEqual(new long[] { 2000, 8000, 30000 }, new[] { entry.StorageVolume(0) / Unit, entry.StorageVolume(1) / Unit, entry.StorageVolume(2) / Unit });
            Assert.AreEqual(new[] { 40f, 150f, 500f }, new[] { DockRules.Rate(0), DockRules.Rate(1), DockRules.Rate(2) });
            Assert.AreEqual(new[] { 1, 2, 3 }, new[] { DockRules.Ports(0), DockRules.Ports(1), DockRules.Ports(2) });
            Assert.AreEqual(4, BuildingCatalog.Limit(entry, 99, 1));
            Assert.IsFalse(BuildRules.AllowedOnDeck(BuildingKind.CargoDock));
        }

        [Test]
        public void SettingsAreCheckedAndKeptByTheLedger()
        {
            Assert.IsTrue(DockRules.Valid(DockRules.Default()));
            Assert.IsFalse(DockRules.Valid(new[] { 2, 0 }), "no third mode");
            Assert.IsFalse(DockRules.Valid(new[] { 0, (int)MaterialId.Water }), "water is no dock material");
            Assert.IsFalse(DockRules.Valid(new[] { 0 }));
            var dock = Dock();
            Assert.AreEqual(DockMode.Unload, DockRules.Mode(dock.Config), "a new dock unloads");
            Assert.IsTrue(ledger.SetConfig(1, DockRules.WithMaterial(DockRules.WithMode(null, DockMode.Load), Iron)));
            Assert.AreEqual(DockMode.Load, DockRules.Mode(dock.Config));
            Assert.AreEqual(Iron, DockRules.Material(dock.Config));
            Assert.IsFalse(ledger.SetConfig(1, new[] { 5, 0 }));
        }

        [Test]
        public void UnloadingMovesTheHoldIntoTheBufferAtTheRateOfTheLevel()
        {
            var dock = Dock();
            var hold = Hold(1500, Stone, 300);
            long before = hold.Amount + dock.Content.Amount;
            Assert.AreEqual(40 * Unit, DockRules.Transfer(dock, hold, program, 1), "level I: 40 m³/s");
            Assert.AreEqual(260 * Unit, hold.Amount);
            Assert.AreEqual(40 * Unit, dock.Content.AmountOf(Stone));
            Assert.AreEqual(before, hold.Amount + dock.Content.Amount, "nothing made, nothing lost");
            for (int i = 0; i < 20; i++) DockRules.Transfer(dock, hold, program, 1);
            Assert.AreEqual(0, hold.Amount);
            Assert.IsTrue(DockRules.Done(dock, hold, program));

            var fast = Dock(2);
            var big = Hold(30000, Stone, 3000);
            Assert.AreEqual(500 * Unit, DockRules.Transfer(fast, big, program, 1), "level III: 500 m³/s");
        }

        [Test]
        public void AFullBufferBlocksUnloadingAndChainsDrawOnlyWhileItUnloads()
        {
            var dock = Dock();
            var hold = Hold(4000, Stone, 3000);
            for (int i = 0; i < 100; i++) DockRules.Transfer(dock, hold, program, 1);
            Assert.AreEqual(2000 * Unit, dock.Content.Amount, "the buffer holds 2 000 m³");
            Assert.AreEqual(1000 * Unit, hold.Amount);
            Assert.IsTrue(DockRules.Blocked(dock, hold, program));
            Assert.IsFalse(DockRules.Done(dock, hold, program));

            var hopper = new HarvestInventory(50 * Unit);
            Assert.AreEqual(0, DockRules.Room(dock, program, Stone), "an unloading dock takes no chain");
            Assert.AreEqual(0, DockRules.Accept(dock, program, Hold(10, Stone, 10), Stone, 10 * Unit));
            Assert.AreEqual(50 * Unit, DockRules.Supply(dock, program, hopper, Stone, 50 * Unit));
            ledger.SetConfig(1, DockRules.WithMode(dock.Config, DockMode.Load));
            Assert.AreEqual(0, DockRules.Supply(dock, program, new HarvestInventory(50 * Unit), Stone, 50 * Unit), "a loading dock hands nothing to chains");
            Assert.AreEqual(1950 * Unit, dock.Content.Amount, "switching the mode keeps the content");
        }

        [Test]
        public void LoadingFillsTheHoldWithTheChosenMaterialOnly()
        {
            var dock = Dock(0, DockRules.WithMaterial(DockRules.WithMode(null, DockMode.Load), Iron));
            Assert.AreEqual(30 * Unit, DockRules.Accept(dock, program, Hold(30, Iron, 30), Iron, 30 * Unit));
            Assert.AreEqual(0, DockRules.Accept(dock, program, Hold(30, Stone, 30), Stone, 30 * Unit), "the filter keeps stone out");
            Assert.AreEqual(0, DockRules.Room(dock, program, Stone));
            Assert.Greater(DockRules.Room(dock, program, Iron), 0);
            Assert.IsTrue(dock.Content.TryAdd(Stone, 10 * Unit), "a rest from unloading");
            var hold = Hold(1500);
            DockRules.Transfer(dock, hold, program, 1);
            Assert.AreEqual(30 * Unit, hold.AmountOf(Iron));
            Assert.AreEqual(0, hold.AmountOf(Stone), "only the chosen material goes aboard");
            Assert.IsTrue(DockRules.Done(dock, hold, program), "no iron left");
            Assert.IsTrue(DockRules.Blocked(dock, hold, program) == false, "stone remains, but it is not to be loaded");

            var small = Hold(20);
            Assert.IsTrue(dock.Content.TryAdd(Iron, 40 * Unit));
            DockRules.Transfer(dock, small, program, 1);
            Assert.AreEqual(20 * Unit, small.Amount, "a full hold takes no more");
            Assert.IsTrue(DockRules.Done(dock, small, program));
        }

        /// <summary>Scenario 13: one dock unloads while another loads; both run on their own and the sum stays.</summary>
        [Test]
        public void TwoDocksUnloadAndLoadAtTheSameTimeIndependently()
        {
            ledger = new BuildingLedger();
            ledger.Restore(new BuildingsSnapshot
            {
                nextId = 3,
                buildings = new[]
                {
                    new BuildingSnapshot { id = 1, kind = (int)BuildingKind.CargoDock, level = 0, address = new GridAddress(0, new Vector2Int(8, 8), 0),
                        foot = -.25f, content = new long[HarvestInventory.MaterialSlots], config = DockRules.Default() },
                    new BuildingSnapshot { id = 2, kind = (int)BuildingKind.CargoDock, level = 1, address = new GridAddress(0, new Vector2Int(8, 18), 0),
                        foot = -.25f, content = new long[HarvestInventory.MaterialSlots], config = DockRules.WithMode(null, DockMode.Load) }
                }
            }, BuildingFixture.Sites().Capture(), program);
            Building unloading = ledger.Find(1), loading = ledger.Find(2);
            Assert.IsNotNull(unloading);
            Assert.IsNotNull(loading);
            Assert.IsTrue(loading.Content.TryAdd(Iron, 900 * Unit));
            HarvestInventory full = Hold(1500, Stone, 500), empty = Hold(4000);
            long sum = full.Amount + empty.Amount + unloading.Content.Amount + loading.Content.Amount;
            for (int step = 0; step < 12; step++)
            {
                DockRules.Transfer(unloading, full, program, DockRules.StepSeconds);
                DockRules.Transfer(loading, empty, program, DockRules.StepSeconds);
                Assert.AreEqual(sum, full.Amount + empty.Amount + unloading.Content.Amount + loading.Content.Amount, "step " + step);
            }
            Assert.AreEqual(120 * Unit, unloading.Content.AmountOf(Stone), "40 m³/s for 3 s");
            Assert.AreEqual(450 * Unit, empty.AmountOf(Iron), "150 m³/s for 3 s");
            Assert.AreEqual(0, empty.AmountOf(Stone), "nothing crosses between the docks");
        }

        [Test]
        public void ASwitchedOffDockMovesNothing()
        {
            var dock = Dock();
            ledger.SetSwitchedOff(1, true);
            Assert.AreEqual(0, DockRules.Transfer(dock, Hold(100, Stone, 50), program, 1));
        }

        [Test]
        public void TheActivityTellsWhatTheDockDoesWithTheHold()
        {
            var dock = Dock();
            Assert.AreEqual(DockActivity.Idle, DockRules.Activity(dock, null, program), "no vehicle");
            var hold = Hold(100, Stone, 60);
            Assert.AreEqual(DockActivity.Unloading, DockRules.Activity(dock, hold, program));
            Assert.IsTrue(DockRules.Runs(DockRules.Activity(dock, hold, program)));
            Assert.AreEqual(Stone, DockRules.Shown(dock, hold, program, MaterialId.None));

            // The activity says exactly whether the next step moves something.
            while (DockRules.Activity(dock, hold, program) == DockActivity.Unloading)
                Assert.Greater(DockRules.Transfer(dock, hold, program, DockRules.StepSeconds), 0);
            Assert.AreEqual(0, hold.Amount);
            Assert.AreEqual(DockActivity.Done, DockRules.Activity(dock, hold, program));
            Assert.AreEqual(MaterialId.None, DockRules.Shown(dock, hold, program, Stone));

            // A full buffer: the rest waits.
            Assert.IsTrue(dock.Content.TryAdd(Iron, dock.Content.Free));
            var second = Hold(100, Stone, 10);
            Assert.AreEqual(DockActivity.Blocked, DockRules.Activity(dock, second, program));
            Assert.AreEqual(0, DockRules.Transfer(dock, second, program, 1));

            ledger.SetSwitchedOff(1, true);
            Assert.AreEqual(DockActivity.Paused, DockRules.Activity(dock, second, program));
        }

        [Test]
        public void LoadingIsShownTheOtherWayAndAMixedHoldShowsItsMaterialsInTurn()
        {
            var dock = Dock(0, DockRules.WithMode(DockRules.Default(), DockMode.Load));
            var hold = Hold(100);
            Assert.AreEqual(DockActivity.Blocked, DockRules.Activity(dock, hold, program), "an empty buffer: the vehicle waits");
            Assert.IsTrue(dock.Content.TryAdd(Stone, 20 * Unit));
            Assert.IsTrue(dock.Content.TryAdd(Iron, 20 * Unit));
            Assert.AreEqual(DockActivity.Loading, DockRules.Activity(dock, hold, program));
            var first = DockRules.Shown(dock, hold, program, MaterialId.None);
            var next = DockRules.Shown(dock, hold, program, first);
            Assert.AreNotEqual(first, next, "both materials are shown");
            Assert.AreEqual(first, DockRules.Shown(dock, hold, program, next), "in turn");

            var full = Hold(10, Stone, 10);
            Assert.AreEqual(DockActivity.Done, DockRules.Activity(dock, full, program), "a full hold is finished");
        }

        [Test]
        public void TheVehicleMustStandOnThePad()
        {
            var pad = new RectInt(10, 20, 4, 4);
            float size = SurfaceGrid.CellSize;
            Assert.IsTrue(DockRules.OnPad(pad, new Vector2(12 * size, 22 * size)), "the middle");
            Assert.IsTrue(DockRules.OnPad(pad, new Vector2(10 * size - 1, 22 * size)), "within the margin");
            Assert.IsFalse(DockRules.OnPad(pad, new Vector2(10 * size - 3, 22 * size)), "beside the pad");
            Assert.IsFalse(DockRules.OnPad(pad, new Vector2(12 * size, 30 * size)));
        }
    }
}
