using System.IO;
using NUnit.Framework;
using PlanetHarvest.Buildings;
using PlanetHarvest.Construction;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Player;
using PlanetHarvest.Progression;
using PlanetHarvest.Vehicles;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Save version 18 → 19 (construction kit, hotbar pins, walk-in workshop hall, assembly orders): workshops keep their old
    /// footprint as legacy workshops, open vehicle orders deliver at the base, nothing else changes; pins, modules, deck
    /// state and the new order fields survive JSON and broken values are refused.
    /// </summary>
    public class SnapshotV19Tests
    {
        private const long Unit = HarvestInventory.CubicMetre;
        private const float Radius = 500;

        private static ExpeditionSnapshot Version18(long credits, params (MaterialId material, long cubicMetres)[] delivered)
        {
            var freight = new EarthFreight(TestFreight.Act1()).Capture();
            freight.credits = credits;
            foreach (var (material, cubicMetres) in delivered) freight.deliveredByMaterial[(int)material] = cubicMetres * Unit;
            return new ExpeditionSnapshot { version = 18, host = new MinerSnapshot(), guest = new MinerSnapshot(), freight = freight };
        }

        /// <summary>Site 0 of a planet with <see cref="Radius"/>, oriented like the building fixture (tangent forward).</summary>
        private static BuildSiteSnapshot[] GridSites()
        {
            var sites = new BuildSites(Radius);
            Assert.IsTrue(sites.Reset(Vector3.up * Radius, Vector3.forward));
            return sites.Capture();
        }

        private static BuildingSnapshot GridBuilding(int id, BuildingKind kind, int x, int y, int turns = 0)
        {
            var entry = new BuildingSnapshot { id = id, kind = (int)kind, address = new GridAddress(0, new Vector2Int(x, y), turns), foot = -.25f };
            if (kind == BuildingKind.Buffer) entry.content = new long[HarvestInventory.MaterialSlots];
            return entry;
        }

        private static VehicleSnapshot[] Fleet()
        {
            var all = new VehicleSnapshot[VehicleBay.Count];
            for (int i = 0; i < all.Length; i++) all[i] = new VehicleSnapshot();
            return all;
        }

        /// <summary>Pin list in save form: one entry per slot, "" = free.</summary>
        private static string[] Pins(params (int slot, string id)[] pins)
        {
            var all = new string[Hotbar.MaxSlots];
            for (int i = 0; i < all.Length; i++) all[i] = "";
            foreach (var (slot, id) in pins) all[slot] = id;
            return all;
        }

        private static UpgradeCatalog Catalog() => new UpgradeCatalog(
            new[] { new UpgradeStep(0, 1), new UpgradeStep(25, 1.2f) },
            new[] { new UpgradeStep(0, 1), new UpgradeStep(20, 2) },
            new[] { new UpgradeStep(0, 24), new UpgradeStep(20, 32) });

        // ------------------------------------------------------------------ migration

        [Test]
        public void Version18LoadsAsVersion19WithLegacyWorkshopsAndBaseOrders()
        {
            var program = TestFreight.Act1();
            var state = Version18(75, (MaterialId.Soil, 40), (MaterialId.Stone, 40), (MaterialId.IronOre, 10));
            Assert.AreEqual(2, ContractLedger.CountCompleted(program, state.freight.deliveredByMaterial), "precondition: workshop unlocked");
            state.sites = GridSites();
            state.nextSite = 1;
            // A version 18 workshop (4 × 5 cells x 12..15, y -4..0, exit x 16..19) with a buffer right next to it, on cells the
            // new 14 × 12 m hall (x 12..18, y -4..1) would cover.
            var workshop = GridBuilding(5, BuildingKind.Workshop, 12, -4, 2);
            workshop.foundation = .6f;
            workshop.baseline = 0x1FF;
            var buffer = GridBuilding(1, BuildingKind.Buffer, 12, 1);
            buffer.content[(int)MaterialId.Stone] = 30 * Unit;
            buffer.baseline = 0x3;
            state.buildings = new BuildingsSnapshot { nextId = 6, buildings = new[] { buffer, workshop } };
            Assert.Throws<InvalidDataException>(() => state.ValidateBuildState(Radius, program),
                "precondition: with the new footprint the buffer would stand inside the hall");

            state.vehicles = Fleet();
            var bike = state.vehicles[(int)VehicleKind.HoverBike];
            bike.order = (int)VehicleOrderState.Building;
            bike.orderSeconds = 3.5f;
            bike.orderPaid = 150;
            var hauler = state.vehicles[(int)VehicleKind.HoverHauler];
            hauler.order = (int)VehicleOrderState.Waiting;
            hauler.orderSeconds = VehicleOrders.RetrySeconds;
            hauler.orderPaid = 400;
            var drill = state.vehicles[(int)VehicleKind.GiantDrill];
            drill.order = (int)VehicleOrderState.Building;
            drill.orderSeconds = 0;
            drill.orderPaid = 900;
            drill.orderAtBase = true;
            var leviathan = state.vehicles[(int)VehicleKind.Leviathan];
            leviathan.owned = true;
            leviathan.position = Vector3.up * Radius;
            Assert.DoesNotThrow(() => VehicleBay.Validate(state.vehicles), "precondition: valid version 18 orders");

            // Stray data of a newer branch.
            state.host.hotbarPins = Pins((Hotbar.BuildPlanSlot + 1, "buffer"));
            state.guest.hotbarPins = Pins((Hotbar.MaxSlots - 1, "floor"));
            state.modules = new[] { 1, (int)ModuleKind.Floor, 0, 10, 10, 4 };
            state.nextModule = 2;

            var deliveredBefore = (long[])state.freight.deliveredByMaterial.Clone();
            int unlockedBefore = state.freight.unlocked;
            string bufferBefore = JsonUtility.ToJson(buffer);
            string leviathanBefore = JsonUtility.ToJson(leviathan);
            long stoneBefore = state.Booked(MaterialId.Stone);
            Assert.AreEqual((40 + 30) * Unit, stoneBefore, "40 m³ delivered plus 30 m³ in the buffer");

            state.Upgrade(program);

            Assert.AreEqual(PlanetHarvest.Core.ExpeditionSnapshot.CurrentVersion, state.version, "every step up to the current version");
            Assert.AreEqual(ExpeditionSnapshot.CurrentVersion, state.version);
            Assert.AreEqual(0, state.migrationGrant, "the workshop grant belongs to version 17");
            Assert.AreEqual(0, state.migrationRefund);
            CollectionAssert.AreEqual(deliveredBefore, state.freight.deliveredByMaterial, "deliveries stay");
            Assert.AreEqual(unlockedBefore, state.freight.unlocked, "and so do the unlocks");
            // Version 31: the stage is what the totals had completed, their rest counts for the running contract (soil 10 m³).
            Assert.AreEqual(2, state.freight.stage);
            Assert.AreEqual(10 * Unit, state.freight.advanceByMaterial[(int)MaterialId.Soil]);
            Assert.AreEqual(0, state.freight.advanceByMaterial[(int)MaterialId.CopperOre]);
            Assert.IsNull(EarthFreight.Check(program, state.freight));
            Assert.AreEqual(75, state.freight.credits);
            Assert.AreEqual(2, ContractLedger.CountCompleted(program, state.freight.deliveredByMaterial));
            Assert.IsNull(state.host.hotbarPins, "nobody has pins yet");
            Assert.IsNull(state.GuestAt(1).hotbarPins);
            Assert.IsNull(state.modules, "no modules before version 19");
            Assert.AreEqual(0, state.nextModule);

            // The workshop keeps its old footprint as a legacy workshop with an empty support baseline.
            var migrated = state.buildings.buildings[1];
            Assert.AreEqual(5, migrated.id);
            Assert.AreEqual((int)BuildingFlags.LegacyWorkshop, migrated.flags);
            Assert.AreEqual(0, migrated.baseline);
            Assert.AreEqual(new GridAddress(0, new Vector2Int(12, -4), 2), migrated.address);
            Assert.AreEqual(.6f, migrated.foundation);
            Assert.AreEqual(-.25f, migrated.foot);
            Assert.IsFalse(migrated.onDeck);
            Assert.AreEqual(0, migrated.deckLevel);
            Assert.AreEqual(new RectInt(12, -4, 4, 5), BuildingLedger.OccupiedCells(migrated));
            Assert.AreEqual(new RectInt(16, -3, 4, 3), BuildingLedger.ReservedCells(migrated));
            Assert.AreEqual(bufferBefore, JsonUtility.ToJson(state.buildings.buildings[0]), "the buffer is untouched");
            Assert.AreEqual(stoneBefore, state.Booked(MaterialId.Stone), "stored material stays in the balance");
            Assert.DoesNotThrow(() => state.ValidateBuildState(Radius, program, true), "the legacy workshop validates with its old cells");
            var ledger = new BuildingLedger();
            ledger.Restore(state.buildings, state.sites, program);
            Assert.IsTrue(ledger.Find(5).Legacy);
            Assert.AreEqual(new RectInt(12, -4, 4, 5), ledger.Find(5).Occupied);
            Assert.IsFalse(ledger.Find(1).Legacy);

            // Open orders deliver at the base parking site with the time they still had as their total.
            Assert.AreEqual((int)VehicleOrderState.Building, bike.order);
            Assert.AreEqual(3.5f, bike.orderSeconds);
            Assert.AreEqual(150, bike.orderPaid);
            Assert.IsTrue(bike.orderAtBase);
            Assert.AreEqual(0, bike.orderWorkshop);
            Assert.AreEqual(3.5f, bike.orderTotal);
            Assert.IsFalse(bike.orderPlaced);
            Assert.AreEqual((int)VehicleOrderState.Waiting, hauler.order);
            Assert.IsTrue(hauler.orderAtBase);
            Assert.AreEqual(VehicleOrders.RetrySeconds, hauler.orderTotal);
            Assert.AreEqual(.01f, drill.orderTotal, "a finished build keeps a positive total");
            Assert.IsTrue(drill.orderAtBase);
            Assert.AreEqual(leviathanBefore, JsonUtility.ToJson(leviathan), "owned vehicles stay as they are");
            Assert.AreEqual(0f, state.vehicles[(int)VehicleKind.BucketWheel].orderTotal, "no order, no total");
            Assert.IsFalse(state.vehicles[(int)VehicleKind.BucketWheel].orderAtBase);
            Assert.DoesNotThrow(() => VehicleBay.Validate(state.vehicles));

            // A second pass changes nothing: the step is bound to version 18.
            string once = JsonUtility.ToJson(state);
            state.Upgrade(program);
            Assert.AreEqual(once, JsonUtility.ToJson(state));
        }

        [Test]
        public void AnOlderVersion19SaveWithoutTheNewFieldsLoadsAsNone()
        {
            var program = TestFreight.Act1();
            var older = JsonUtility.FromJson<ExpeditionSnapshot>(JsonUtility.ToJson(Version18(0)));
            older.version = 19;
            Assert.AreEqual(0, older.nextModule);
            Assert.IsTrue(older.modules == null || older.modules.Length == 0);
            Assert.IsTrue(older.host.hotbarPins == null || older.host.hotbarPins.Length == 0);
            Assert.DoesNotThrow(() => older.ValidateBuildState(Radius, program, true));
            Assert.IsTrue(HotbarPins.Validate(older.host.hotbarPins, out string problem), problem);
            var modules = new ModuleLedger();
            modules.Restore(older.modules, older.nextModule);
            Assert.AreEqual(0, modules.Count);
        }

        // ------------------------------------------------------------------ hotbar pins

        [Test]
        public void HotbarPinsSurviveJsonAndBrokenPinsAreRefused()
        {
            var catalog = Catalog();
            var miner = MinerSnapshot.Capture(new HarvestInventory(24 * Unit), new MiningTools(), new ToolUpgrades(catalog),
                Vector3.zero, Quaternion.identity, DrillProfile.Bowl);
            miner.hotbarPins = null;
            Assert.DoesNotThrow(() => miner.Validate(catalog), "no pins");
            miner.hotbarPins = new string[0];
            Assert.DoesNotThrow(() => miner.Validate(catalog), "an empty list (JSON of null)");

            miner.hotbarPins = Pins((Hotbar.BuildPlanSlot + 1, "buffer"), (Hotbar.MaxSlots - 1, "floor"));
            Assert.DoesNotThrow(() => miner.Validate(catalog), "a building and a construction module");
            var copy = JsonUtility.FromJson<MinerSnapshot>(JsonUtility.ToJson(miner));
            CollectionAssert.AreEqual(miner.hotbarPins, copy.hotbarPins);
            Assert.DoesNotThrow(() => copy.Validate(catalog));
            var pins = new HotbarPins();
            pins.Restore(copy.hotbarPins);
            Assert.AreEqual("buffer", pins.Get(Hotbar.BuildPlanSlot + 1));
            Assert.AreEqual("floor", pins.Get(Hotbar.MaxSlots - 1));
            CollectionAssert.AreEqual(copy.hotbarPins, pins.Capture(), "the save form comes back unchanged");

            void Rejects(string[] broken, string because)
            {
                miner.hotbarPins = broken;
                Assert.Throws<InvalidDataException>(() => miner.Validate(catalog), because);
            }
            Rejects(new[] { "buffer" }, "wrong length");
            Rejects(new string[Hotbar.MaxSlots + 1], "too long, even when empty");
            Rejects(Pins((Hotbar.BuildPlanSlot, "buffer")), "a pin on the build plan slot");
            Rejects(Pins((Hotbar.MaxSlots - 1, "nothing")), "unknown id");
            Rejects(Pins((Hotbar.MaxSlots - 1, "elevatorBase")), "a display-only entry");
            Rejects(Pins((Hotbar.BuildPlanSlot + 1, "buffer"), (Hotbar.MaxSlots - 1, "buffer")), "the same entry twice");
            miner.hotbarPins = Pins((Hotbar.MaxSlots - 1, "workshop"));
            Assert.DoesNotThrow(() => miner.Validate(catalog), "valid again");
        }

        // ------------------------------------------------------------------ construction modules and decks

        /// <summary>A version 19 state with a buffer (cells 4..5, height -0.25..3.75) and a floor at (10, 10) level 4.</summary>
        private static ExpeditionSnapshot WithModules(FreightProgram program, ModuleLedger modules)
        {
            var state = Version18(0);
            state.Upgrade(program);
            state.sites = GridSites();
            state.buildings = new BuildingsSnapshot { nextId = 4, buildings = new[] { GridBuilding(1, BuildingKind.Buffer, 4, 4) } };
            modules.Add(ModuleKind.Floor, new ModuleAddress(0, new Vector2Int(10, 10), 0, 4));
            state.modules = modules.Capture();
            state.nextModule = modules.NextId;
            return state;
        }

        [Test]
        public void ModulesAndDecksSurviveJsonAndAreCheckedAgainstBuildings()
        {
            var program = TestFreight.Act1();
            var modules = new ModuleLedger();
            var state = WithModules(program, modules);
            Assert.DoesNotThrow(() => state.ValidateBuildState(Radius, program, true), "valid reference state");

            // A survey station standing on the floor: its foot on the deck top, all cells covered.
            var onDeck = GridBuilding(2, BuildingKind.Survey, 10, 10);
            onDeck.foot = 4;
            onDeck.onDeck = true;
            onDeck.deckLevel = 4;
            state.buildings.buildings = new[] { state.buildings.buildings[0], onDeck };
            // A plate above the buffer's roof (underside 4.7 m).
            modules.Add(ModuleKind.Floor, new ModuleAddress(0, new Vector2Int(4, 4), 0, 5));
            state.modules = modules.Capture();
            state.nextModule = modules.NextId;
            Assert.DoesNotThrow(() => state.ValidateBuildState(Radius, program, true), "a building on a covering floor");

            var copy = JsonUtility.FromJson<ExpeditionSnapshot>(JsonUtility.ToJson(state));
            CollectionAssert.AreEqual(state.modules, copy.modules);
            Assert.AreEqual(state.nextModule, copy.nextModule);
            Assert.IsTrue(copy.buildings.buildings[1].onDeck);
            Assert.AreEqual(4, copy.buildings.buildings[1].deckLevel);
            Assert.DoesNotThrow(() => copy.ValidateBuildState(Radius, program, true));
            var restored = new ModuleLedger();
            restored.Restore(copy.modules, copy.nextModule);
            Assert.AreEqual(2, restored.Count);
            Assert.IsTrue(restored.FloorCovers(0, new RectInt(10, 10, 2, 2), 4));
        }

        [Test]
        public void BrokenModulesAndDecksAreRejected()
        {
            var program = TestFreight.Act1();
            ExpeditionSnapshot Fresh(out ModuleLedger modules)
            {
                modules = new ModuleLedger();
                return WithModules(program, modules);
            }
            void Rejects(ExpeditionSnapshot s, string because, bool full = true) =>
                Assert.Throws<InvalidDataException>(() => s.ValidateBuildState(Radius, program, full), because);

            // A plate inside the buffer's body (2 m above its foot).
            var state = Fresh(out var ledger);
            ledger.Add(ModuleKind.Floor, new ModuleAddress(0, new Vector2Int(4, 4), 0, 2));
            state.modules = ledger.Capture();
            state.nextModule = ledger.NextId;
            Rejects(state, "a module cuts into a building");
            // A plate resting exactly on the roof would still cut into it (its underside hangs 0.3 m below the level).
            state = Fresh(out ledger);
            ledger.Add(ModuleKind.Floor, new ModuleAddress(0, new Vector2Int(4, 4), 0, 4));
            state.modules = ledger.Capture();
            state.nextModule = ledger.NextId;
            Rejects(state, "the plate's underside reaches into the roof");

            // A building on a deck without a floor under every cell.
            state = Fresh(out _);
            var floating = GridBuilding(2, BuildingKind.Survey, 20, 20);
            floating.foot = 4;
            floating.onDeck = true;
            floating.deckLevel = 4;
            state.buildings.buildings = new[] { state.buildings.buildings[0], floating };
            Rejects(state, "on a deck without a floor");
            floating.address = new GridAddress(0, new Vector2Int(11, 10), 0);
            Rejects(state, "half on the floor");
            floating.address = new GridAddress(0, new Vector2Int(10, 10), 0);
            floating.deckLevel = 5;
            floating.foot = 5;
            Rejects(state, "at another level than the floor");
            floating.deckLevel = 4;
            floating.foot = 4;
            Assert.DoesNotThrow(() => state.ValidateBuildState(Radius, program, true), "valid again");

            // A building on a deck in a state without modules: a save or join is broken, an update leaves them out.
            state.modules = null;
            state.nextModule = 0;
            Rejects(state, "a full state with a deck building but no modules");
            Assert.DoesNotThrow(() => state.ValidateBuildState(Radius, program), "an update without the unchanged modules");

            // Counter and data.
            state = Fresh(out _);
            state.nextModule = 0;
            Rejects(state, "modules without an id counter");
            state = Fresh(out _);
            state.nextModule = -1;
            Rejects(state, "negative id counter");
            state = Fresh(out _);
            state.modules = new[] { 1, (int)ModuleKind.Floor, 3, 0, 0, 0 };
            state.nextModule = 2;
            Rejects(state, "a module on a site that does not exist");
            state = Fresh(out _);
            state.modules = new[] { 1, 99, 0, 0, 0, 0 };
            state.nextModule = 2;
            Rejects(state, "unknown module kind");
            state = Fresh(out _);
            state.modules = new[] { 1, (int)ModuleKind.Floor, 0, 0, 0 };
            Rejects(state, "packed data of the wrong length");
        }

        // ------------------------------------------------------------------ building flags and deck fields

        [Test]
        public void BuildingFlagsAndDeckFieldsAreChecked()
        {
            var program = TestFreight.Act1();
            var state = Version18(0);
            state.Upgrade(program);
            state.sites = GridSites();
            var workshop = GridBuilding(5, BuildingKind.Workshop, 12, -4, 2);
            var buffer = GridBuilding(1, BuildingKind.Buffer, 4, 4);
            state.buildings = new BuildingsSnapshot { nextId = 6, buildings = new[] { buffer, workshop } };
            Assert.DoesNotThrow(() => state.ValidateBuildState(Radius, program, true), "the new hall");
            workshop.flags = (int)BuildingFlags.LegacyWorkshop;
            Assert.DoesNotThrow(() => state.ValidateBuildState(Radius, program, true), "a legacy workshop");
            workshop.flags = (int)(BuildingFlags.LegacyWorkshop | BuildingFlags.SwitchedOff);
            Assert.DoesNotThrow(() => state.ValidateBuildState(Radius, program, true), "legacy and switched off");

            void Rejects(string because) => Assert.Throws<InvalidDataException>(() => state.ValidateBuildState(Radius, program, true), because);
            workshop.flags = 4;
            Rejects("unknown flag bit");
            workshop.flags = 0;
            buffer.flags = (int)BuildingFlags.LegacyWorkshop;
            Rejects("the legacy flag on a buffer");
            buffer.flags = 0;
            buffer.deckLevel = 4;
            Rejects("a deck level without a deck");
            buffer.deckLevel = 0;
            Assert.DoesNotThrow(() => state.ValidateBuildState(Radius, program, true), "valid again");
        }

        // ------------------------------------------------------------------ vehicle orders

        [Test]
        public void TheNewOrderFieldsSurviveJsonAndBrokenValuesAreRefused()
        {
            var state = Version18(0);
            state.Upgrade(TestFreight.Act1());
            state.vehicles = Fleet();
            var bike = state.vehicles[(int)VehicleKind.HoverBike];
            bike.order = (int)VehicleOrderState.Building;
            bike.orderSeconds = 60;
            bike.orderTotal = 75;
            bike.orderPaid = 150;
            bike.orderWorkshop = 5;
            bike.orderPlaced = true;
            bike.orderPosition = new Vector3(20, Radius, -6);
            bike.orderRotation = Quaternion.Euler(0, 180, 0);
            Assert.DoesNotThrow(() => VehicleBay.Validate(state.vehicles), "a placed order at a workshop");

            var copy = JsonUtility.FromJson<ExpeditionSnapshot>(JsonUtility.ToJson(state));
            var loaded = copy.vehicles[(int)VehicleKind.HoverBike];
            Assert.AreEqual(5, loaded.orderWorkshop);
            Assert.AreEqual(75f, loaded.orderTotal);
            Assert.IsTrue(loaded.orderPlaced);
            Assert.Less(Vector3.Distance(bike.orderPosition, loaded.orderPosition), 1e-3f);
            Assert.Less(Quaternion.Angle(bike.orderRotation, loaded.orderRotation), .01f);
            Assert.DoesNotThrow(() => VehicleBay.Validate(copy.vehicles));

            void Rejects(string because) => Assert.Throws<InvalidDataException>(() => VehicleBay.Validate(state.vehicles), because);
            bike.orderRotation = default;
            Rejects("placed without a rotation (missing in JSON = 0, 0, 0, 0)");
            bike.orderRotation = Quaternion.identity;
            bike.orderPosition = Vector3.up * (MinerSnapshot.MaxPoseDistance + 1);
            Rejects("placed beyond the pose bound");
            bike.orderPosition = new Vector3(float.NaN, 0, 0);
            Rejects("placed at a non-finite position");
            bike.orderPlaced = false;
            Assert.DoesNotThrow(() => VehicleBay.Validate(state.vehicles), "not placed: the pose is not used");
            bike.orderPosition = Vector3.zero;
            bike.orderTotal = VehicleOrders.MaxTotalSeconds + 1;
            bike.orderSeconds = 1;
            Rejects("a total beyond 90 s");
            bike.orderTotal = 75;
            bike.orderSeconds = 76;
            Rejects("more time left than the total");
            bike.orderSeconds = 60;
            bike.order = (int)VehicleOrderState.Queued;
            Assert.DoesNotThrow(() => VehicleBay.Validate(state.vehicles), "queued is a known state");
            bike.order = (int)VehicleOrderState.Queued + 1;
            Rejects("unknown state");
        }
    }
}
