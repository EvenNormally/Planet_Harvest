using System.IO;
using NUnit.Framework;
using PlanetHarvest.Buildings;
using PlanetHarvest.Core;
using PlanetHarvest.Drones;
using PlanetHarvest.Logistics;
using PlanetHarvest.Machines;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Progression;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Save version 17 → 18 (build mode and logistics, Plan 9.3): build sites and salvage capsules are new, saves with two
    /// fulfilled contracts get the workshop grant exactly once, capsule content is part of the material balance, broken
    /// sites and capsules are refused.
    /// </summary>
    public class SnapshotV18Tests
    {
        private const long Unit = HarvestInventory.CubicMetre;
        private const float Radius = 500;

        private static ExpeditionSnapshot Version17(long credits, params (MaterialId material, long cubicMetres)[] delivered)
        {
            var freight = new EarthFreight(TestFreight.Act1()).Capture();
            freight.credits = credits;
            foreach (var (material, cubicMetres) in delivered) freight.deliveredByMaterial[(int)material] = cubicMetres * Unit;
            return new ExpeditionSnapshot { version = 17, host = new MinerSnapshot(), guest = new MinerSnapshot(), freight = freight };
        }

        private static BuildSiteSnapshot Site(int id, Vector3 origin, Vector3 tangent) =>
            new BuildSiteSnapshot { id = id, origin = origin, tangent = tangent };

        private static SalvageCapsuleSnapshot Capsule(int id, Vector3 position, MaterialId material, long cubicMetres)
        {
            var content = new long[HarvestInventory.MaterialSlots];
            content[(int)material] = cubicMetres * Unit;
            return new SalvageCapsuleSnapshot { id = id, position = position, content = content };
        }

        [Test]
        public void Version17LoadsAsVersion18WithoutSitesAndCapsules()
        {
            var state = Version17(40);
            state.sites = new[] { Site(3, new Vector3(0, Radius, 0), Vector3.right) }; // stray data of a newer branch
            state.capsules = new SalvageCapsulesSnapshot { nextId = 2, capsules = new[] { Capsule(1, Vector3.up * Radius, MaterialId.Stone, 1) } };
            state.Upgrade(TestFreight.Act1());

            Assert.AreEqual(PlanetHarvest.Core.ExpeditionSnapshot.CurrentVersion, state.version, "every step up to the current version");
            Assert.AreEqual(ExpeditionSnapshot.CurrentVersion, state.version);
            Assert.IsNull(state.sites, "site 0 is created at the elevator on load");
            Assert.IsNull(state.capsules, "no capsules before version 18");
            Assert.IsFalse(state.workshopGrant);
            Assert.AreEqual(0, state.migrationGrant);
            Assert.AreEqual(40, state.freight.credits);
            Assert.DoesNotThrow(() => state.ValidateBuildState(Radius, TestFreight.Act1()));

            // JSON round trip of the new fields (save file and network use JsonUtility).
            state.sites = new[] { Site(0, new Vector3(0, Radius, 0), Vector3.right) };
            state.capsules = new SalvageCapsulesSnapshot { nextId = 5, capsules = new[] { Capsule(4, Vector3.up * Radius, MaterialId.Soil, 2) } };
            state.workshopGrant = true;
            var copy = JsonUtility.FromJson<ExpeditionSnapshot>(JsonUtility.ToJson(state));
            Assert.AreEqual(1, copy.sites.Length);
            Assert.AreEqual(Vector3.right, copy.sites[0].tangent);
            Assert.AreEqual(5, copy.capsules.nextId);
            Assert.AreEqual(2 * Unit, SalvageCapsules.Holding(copy.capsules, MaterialId.Soil));
            Assert.IsTrue(copy.workshopGrant);
            Assert.AreEqual(0, copy.migrationGrant, "the notice amount is not saved");
        }

        [Test]
        public void WorkshopGrantIsPaidExactlyOnceWithTwoContracts()
        {
            var program = TestFreight.Act1();
            var state = Version17(50, (MaterialId.Soil, 40), (MaterialId.Stone, 40), (MaterialId.IronOre, 10));
            Assert.AreEqual(2, ContractLedger.CountCompleted(program, state.freight.deliveredByMaterial), "precondition");

            state.Upgrade(program);
            Assert.AreEqual(ExpeditionSnapshot.CurrentVersion, state.version);
            Assert.IsTrue(state.workshopGrant);
            Assert.AreEqual(ExpeditionSnapshot.WorkshopGrantCredits, state.migrationGrant);
            Assert.AreEqual(50 + ExpeditionSnapshot.WorkshopGrantCredits, state.freight.credits);

            // A second pass pays nothing: the step is bound to version 17.
            state.Upgrade(program);
            Assert.AreEqual(50 + ExpeditionSnapshot.WorkshopGrantCredits, state.freight.credits);
            Assert.IsTrue(state.workshopGrant);
        }

        [Test]
        public void NoWorkshopGrantBelowTwoContracts()
        {
            var program = TestFreight.Act1();
            foreach (var state in new[]
                     {
                         Version17(50),
                         Version17(50, (MaterialId.Soil, 40), (MaterialId.Stone, 40))
                     })
            {
                Assert.Less(ContractLedger.CountCompleted(program, state.freight.deliveredByMaterial), 2, "precondition");
                state.Upgrade(program);
                Assert.AreEqual(ExpeditionSnapshot.CurrentVersion, state.version);
                Assert.IsFalse(state.workshopGrant);
                Assert.AreEqual(0, state.migrationGrant);
                Assert.AreEqual(50, state.freight.credits);
            }
        }

        [Test]
        public void CapsuleContentCountsInTheMaterialBalance()
        {
            var program = TestFreight.Act1();
            var state = Version17(0);
            state.Upgrade(program);
            state.host.amounts[(int)MaterialId.Stone] = 5 * Unit;
            // A removed robot's load: part in the backpack, the rest in a capsule (built through the real capsule logic).
            var leftover = new HarvestInventory(10 * Unit);
            Assert.IsTrue(leftover.TryAdd(MaterialId.Stone, 3 * Unit));
            Assert.IsTrue(leftover.TryAdd(MaterialId.Soil, 2 * Unit));
            var capsules = new SalvageCapsules();
            Assert.GreaterOrEqual(capsules.Drop(new Vector3(0, Radius, 0), leftover), 1);
            Assert.AreEqual(0, leftover.Amount);
            state.capsules = capsules.Capture();

            var extracted = new long[HarvestInventory.MaterialSlots];
            extracted[(int)MaterialId.Stone] = 8 * Unit;
            extracted[(int)MaterialId.Soil] = 2 * Unit;
            Assert.AreEqual(8 * Unit, state.Booked(MaterialId.Stone));
            Assert.AreEqual(2 * Unit, state.Booked(MaterialId.Soil));
            Assert.DoesNotThrow(() => state.ValidateBuildState(Radius, program));
            Assert.DoesNotThrow(() => state.ValidateBalance(program, extracted), "the capsule closes the balance");

            state.capsules = null;
            Assert.Throws<InvalidDataException>(() => state.ValidateBalance(program, extracted), "without the capsule material is missing");
        }

        [Test]
        public void BrokenSitesAndCapsulesAreRejected()
        {
            var program = TestFreight.Act1();
            var state = Version17(0);
            state.Upgrade(program);
            var up = new Vector3(0, Radius, 0);
            var side = new Vector3(Radius, 0, 0);
            state.sites = new[] { Site(0, up, Vector3.right) };
            state.capsules = new SalvageCapsulesSnapshot { nextId = 2, capsules = new[] { Capsule(1, up, MaterialId.Stone, 1) } };
            Assert.DoesNotThrow(() => state.ValidateBuildState(Radius, program), "valid reference state");

            void Rejects(string because) => Assert.Throws<InvalidDataException>(() => state.ValidateBuildState(Radius, program), because);

            state.sites = new[] { Site(1, side, Vector3.up) };
            Rejects("build site 0 is missing");
            state.sites = new[] { Site(0, up, Vector3.up) };
            Rejects("tangent along up");
            state.sites = new[] { Site(0, up, Vector3.right * 2) };
            Rejects("tangent not normalised");
            state.sites = new[] { Site(0, up * 3, Vector3.right) };
            Rejects("origin beyond twice the radius");
            state.sites = new[] { Site(0, up, Vector3.right), Site(0, side, Vector3.up) };
            Rejects("duplicate id");
            state.sites = new[] { Site(0, new Vector3(float.NaN, 0, 0), Vector3.right) };
            Rejects("non-finite origin");
            state.sites = new[] { Site(0, up, Vector3.right), null };
            Rejects("missing entry");
            state.sites = new[] { Site(0, up, Vector3.right) };

            state.capsules = new SalvageCapsulesSnapshot { nextId = 3, capsules = new[] { Capsule(1, up, MaterialId.Stone, 1), Capsule(1, side, MaterialId.Soil, 1) } };
            Rejects("duplicate capsule id");
            state.capsules = new SalvageCapsulesSnapshot { nextId = 2, capsules = new[] { Capsule(0, up, MaterialId.Stone, 1) } };
            Rejects("capsule id must be positive");
            state.capsules = new SalvageCapsulesSnapshot { nextId = 2, capsules = new[] { Capsule(1, up, MaterialId.Stone, -1) } };
            Rejects("negative content");
            state.capsules = new SalvageCapsulesSnapshot { nextId = 2, capsules = new[] { Capsule(1, up, MaterialId.Crystal, 1) } };
            Rejects("material outside the freight program");
            state.capsules = new SalvageCapsulesSnapshot { nextId = 2, capsules = new[] { Capsule(1, new Vector3(0, float.PositiveInfinity, 0), MaterialId.Stone, 1) } };
            Rejects("non-finite position");
            state.capsules = new SalvageCapsulesSnapshot
            {
                nextId = 2, capsules = new[] { new SalvageCapsuleSnapshot { id = 1, position = up, content = new long[3] } }
            };
            Rejects("content array of the wrong length");
            state.capsules = new SalvageCapsulesSnapshot { nextId = -1, capsules = new SalvageCapsuleSnapshot[0] };
            Rejects("negative id counter");
            var many = new SalvageCapsuleSnapshot[SalvageCapsules.Limit + 1];
            for (int i = 0; i < many.Length; i++) many[i] = Capsule(i + 1, up, MaterialId.Stone, 1);
            state.capsules = new SalvageCapsulesSnapshot { nextId = many.Length + 1, capsules = many };
            Rejects("more capsules than the limit");
        }

        // ------------------------------------------------------------------ grid buildings and the new robot fleets

        /// <summary>Site 0 of a planet with <see cref="Radius"/>, oriented like the building fixture (tangent forward).</summary>
        private static BuildSiteSnapshot[] GridSites()
        {
            var sites = new BuildSites(Radius);
            Assert.IsTrue(sites.Reset(Vector3.up * Radius, Vector3.forward));
            return sites.Capture();
        }

        private static BuildingSnapshot GridBuilding(int id, BuildingKind kind, int x, int y)
        {
            var entry = new BuildingSnapshot { id = id, kind = (int)kind, address = new GridAddress(0, new Vector2Int(x, y), 0), foot = -.25f };
            if (kind == BuildingKind.Buffer) entry.content = new long[HarvestInventory.MaterialSlots];
            return entry;
        }

        private static readonly ZoneGrid Zones = new ZoneGrid(EarthPlanetField.CoreRadiusFor(Radius));

        private static RobotSnapshot FleetRobot(RobotClass kind, MaterialId material, long cubicMetres)
        {
            var hopper = new long[HarvestInventory.MaterialSlots];
            hopper[(int)material] = cubicMetres * Unit;
            var spec = RobotCatalog.Spec(kind);
            Vector3 stand = new Vector3(kind == RobotClass.Sweeper ? 60 : 0, Radius, 0).normalized * Radius;
            var zone = ZoneSnap.Under(Zones, spec, stand, spec.DefaultSide);
            return new RobotSnapshot
            {
                kind = (int)kind, face = zone.Face, band = zone.Band, side = zone.Side, u = zone.U, v = zone.V,
                shell = spec.Plan.ShellAt(Radius), stand = stand, facing = Vector3.forward, hopper = hopper
            };
        }

        /// <summary>A version 18 state with a filled buffer store, a sorter, one more precision robot and one sweeper.</summary>
        private static ExpeditionSnapshot WithBuildings(FreightProgram program)
        {
            var state = Version17(0);
            state.Upgrade(program);
            state.sites = GridSites();
            state.nextSite = 4;
            var buffer = GridBuilding(1, BuildingKind.Buffer, 4, 4);
            buffer.content[(int)MaterialId.Stone] = 30 * Unit;
            buffer.content[(int)MaterialId.IronOre] = 5 * Unit;
            state.buildings = new BuildingsSnapshot { nextId = 3, buildings = new[] { buffer, GridBuilding(2, BuildingKind.Sorter, -6, 4) } };
            state.precision = new[] { FleetRobot(RobotClass.Precision, MaterialId.Stone, 4) };
            state.sweepers = new[] { FleetRobot(RobotClass.Sweeper, MaterialId.Soil, 20) };
            return state;
        }

        [Test]
        public void BuildingsAndNewFleetsSurviveJsonAndCloseTheBalance()
        {
            var program = TestFreight.Act1();
            var state = WithBuildings(program);
            Assert.DoesNotThrow(() => state.ValidateBuildState(Radius, program), "valid reference state");
            Assert.DoesNotThrow(() => MiningRobot.ValidateFleet(state.precision, RobotCatalog.Precision, Zones));
            Assert.DoesNotThrow(() => MiningRobot.ValidateFleet(state.sweepers, RobotCatalog.Sweeper, Zones));

            // Save file and network use JsonUtility.
            var copy = JsonUtility.FromJson<ExpeditionSnapshot>(JsonUtility.ToJson(state));
            Assert.AreEqual(4, copy.nextSite);
            Assert.AreEqual(3, copy.buildings.nextId);
            Assert.AreEqual(2, copy.buildings.buildings.Length);
            Assert.AreEqual(1, copy.precision.Length);
            Assert.AreEqual(1, copy.sweepers.Length);
            Assert.DoesNotThrow(() => copy.ValidateBuildState(Radius, program));
            var ledger = new BuildingLedger();
            ledger.Restore(copy.buildings, copy.sites, program);
            Assert.AreEqual(30 * Unit, ledger.Find(1).Content.AmountOf(MaterialId.Stone));
            Assert.AreEqual(BuildingKind.Sorter, ledger.Find(2).Kind);
            Assert.AreEqual(3, ledger.NextId);

            // Every cubic metre once: buffer content and both fleets are lines of the balance.
            Assert.AreEqual(34 * Unit, copy.Booked(MaterialId.Stone));
            Assert.AreEqual(5 * Unit, copy.Booked(MaterialId.IronOre));
            Assert.AreEqual(20 * Unit, copy.Booked(MaterialId.Soil));
            var extracted = new long[HarvestInventory.MaterialSlots];
            extracted[(int)MaterialId.Stone] = 34 * Unit;
            extracted[(int)MaterialId.IronOre] = 5 * Unit;
            extracted[(int)MaterialId.Soil] = 20 * Unit;
            Assert.DoesNotThrow(() => copy.ValidateBalance(program, extracted));
            copy.buildings = null;
            Assert.Throws<InvalidDataException>(() => copy.ValidateBalance(program, extracted), "without the buffer material is missing");
            copy.buildings = state.buildings;
            copy.sweepers = null;
            Assert.Throws<InvalidDataException>(() => copy.ValidateBalance(program, extracted), "without the sweeper material is missing");
            copy.sweepers = state.sweepers;
            copy.precision = null;
            Assert.Throws<InvalidDataException>(() => copy.ValidateBalance(program, extracted), "without the precision robot material is missing");
        }

        [Test]
        public void MissingBuildingsLoadAsNone()
        {
            var program = TestFreight.Act1();
            var state = Version17(0);
            state.buildings = new BuildingsSnapshot { nextId = 2, buildings = new[] { GridBuilding(1, BuildingKind.Survey, 0, 0) } };
            state.precision = new[] { FleetRobot(RobotClass.Precision, MaterialId.Stone, 1) };
            state.sweepers = new[] { FleetRobot(RobotClass.Sweeper, MaterialId.Stone, 1) };
            state.nextSite = 7;
            state.Upgrade(program);
            Assert.IsNull(state.buildings, "no buildings before version 18");
            Assert.IsNull(state.precision);
            Assert.IsNull(state.sweepers);
            Assert.AreEqual(0, state.nextSite);

            // An older version 18 save without the new fields: JsonUtility fills empty values, which mean "none".
            var older = JsonUtility.FromJson<ExpeditionSnapshot>(JsonUtility.ToJson(Version17(0)));
            older.version = 18;
            Assert.IsTrue(older.buildings == null || older.buildings.nextId == 0);
            Assert.DoesNotThrow(() => older.ValidateBuildState(Radius, program));
            Assert.AreEqual(0, older.Booked(MaterialId.Stone));
        }

        [Test]
        public void BrokenBuildingsAreRejected()
        {
            var program = TestFreight.Act1();
            var state = WithBuildings(program);
            Assert.DoesNotThrow(() => state.ValidateBuildState(Radius, program), "valid reference state");

            void Rejects(string because) => Assert.Throws<InvalidDataException>(() => state.ValidateBuildState(Radius, program), because);
            BuildingsSnapshot Single(BuildingSnapshot entry, int nextId = 9) => new BuildingsSnapshot { nextId = nextId, buildings = new[] { entry } };

            var missingSite = GridBuilding(1, BuildingKind.Workshop, 0, 0);
            missingSite.address = new GridAddress(5, Vector2Int.zero, 0);
            state.buildings = Single(missingSite);
            Rejects("building on a site that does not exist");
            state.buildings = new BuildingsSnapshot { nextId = 9, buildings = new[] { GridBuilding(1, BuildingKind.Sorter, 0, 0), GridBuilding(2, BuildingKind.Sorter, 0, 0) } };
            Rejects("overlapping buildings");
            state.buildings = new BuildingsSnapshot { nextId = 9, buildings = new[] { GridBuilding(3, BuildingKind.Sorter, 0, 0), GridBuilding(3, BuildingKind.Survey, 12, 12) } };
            Rejects("duplicate building id");
            var overfull = GridBuilding(1, BuildingKind.Buffer, 0, 0);
            overfull.content[(int)MaterialId.Stone] = BuildingCatalog.Get(BuildingKind.Buffer).StorageVolume(0) + Unit;
            state.buildings = Single(overfull);
            Rejects("more content than the store holds");
            var foreign = GridBuilding(1, BuildingKind.Buffer, 0, 0);
            foreign.content[(int)MaterialId.Crystal] = Unit;
            state.buildings = Single(foreign);
            Rejects("material outside the freight program");
            var stored = GridBuilding(1, BuildingKind.Sorter, 0, 0);
            stored.content = new long[HarvestInventory.MaterialSlots];
            stored.content[(int)MaterialId.Stone] = BuildingCatalog.Get(BuildingKind.Sorter).StorageVolume(0) + Unit;
            state.buildings = Single(stored);
            Rejects("more than the waiting rooms of a sorter");
            var unknown = GridBuilding(1, BuildingKind.Sorter, 0, 0);
            unknown.kind = 999;
            state.buildings = Single(unknown);
            Rejects("unknown kind");
            var level = GridBuilding(1, BuildingKind.Sorter, 0, 0);
            level.level = 9;
            state.buildings = Single(level);
            Rejects("level out of range");
            state.buildings = Single(GridBuilding(1, BuildingKind.Survey, 0, 0), 0);
            Rejects("buildings without an id counter");
            state.buildings = Single(GridBuilding(1, BuildingKind.Survey, 0, 0));
            state.nextSite = -1;
            Rejects("negative site counter");
            state.nextSite = 0;
            Assert.DoesNotThrow(() => state.ValidateBuildState(Radius, program), "valid again");
        }

        // ------------------------------------------------------------------ salvage drones (Plan §7)

        /// <summary>A fleet with one level-1 hangar (two drones) whose first drone holds 3 m³ stone and 1 m³ iron ore.</summary>
        private static DroneFleetState LoadedFleet(int hangar = 7)
        {
            var fleet = new DroneFleetState();
            Assert.IsTrue(fleet.SetHangar(hangar, 0, Vector3.up * (Radius + 4)));
            Assert.AreEqual(2, fleet.Count, "precondition: level 1 carries two drones");
            Assert.IsTrue(fleet[0].Buffer.TryAdd(MaterialId.Stone, 3 * Unit));
            Assert.IsTrue(fleet[0].Buffer.TryAdd(MaterialId.IronOre, Unit));
            return fleet;
        }

        private static DroneSnapshot Drone(int hangar, int slot) =>
            new DroneSnapshot { hangar = hangar, slot = slot, position = Vector3.up * (Radius + 4), home = Vector3.up * (Radius + 4) };

        [Test]
        public void DroneBuffersSurviveJsonAndCloseTheBalance()
        {
            var program = TestFreight.Act1();
            var state = Version17(0);
            state.Upgrade(program);
            state.host.amounts[(int)MaterialId.Stone] = 5 * Unit;
            state.drones = LoadedFleet().Capture(0);
            Assert.DoesNotThrow(() => state.ValidateBuildState(Radius, program), "valid reference state");

            // Save file and network use JsonUtility.
            var copy = JsonUtility.FromJson<ExpeditionSnapshot>(JsonUtility.ToJson(state));
            Assert.AreEqual(2, copy.drones.drones.Length);
            Assert.DoesNotThrow(() => copy.ValidateBuildState(Radius, program));
            Assert.AreEqual(8 * Unit, copy.Booked(MaterialId.Stone), "backpack and drone buffer");
            Assert.AreEqual(Unit, copy.Booked(MaterialId.IronOre));
            var extracted = new long[HarvestInventory.MaterialSlots];
            extracted[(int)MaterialId.Stone] = 8 * Unit;
            extracted[(int)MaterialId.IronOre] = Unit;
            Assert.DoesNotThrow(() => copy.ValidateBalance(program, extracted), "the drone buffer closes the balance");

            // Loading: hangars first, then the drones; the buffer comes back exactly.
            var loaded = new DroneFleetState();
            Assert.IsTrue(loaded.SetHangar(7, 0, Vector3.up * (Radius + 4)));
            loaded.Restore(copy.drones, 0);
            Assert.AreEqual(2, loaded.Count);
            Assert.AreEqual(3 * Unit, loaded.Holding(MaterialId.Stone));
            Assert.AreEqual(Unit, loaded.Holding(MaterialId.IronOre));

            copy.drones = null;
            Assert.Throws<InvalidDataException>(() => copy.ValidateBalance(program, extracted), "without the drones material is missing");
        }

        [Test]
        public void MissingDronesLoadAsNone()
        {
            var program = TestFreight.Act1();
            var state = Version17(0);
            state.drones = LoadedFleet().Capture(0); // stray data of a newer branch
            state.Upgrade(program);
            Assert.IsNull(state.drones, "no drones before version 18");
            Assert.DoesNotThrow(() => state.ValidateBuildState(Radius, program));

            // An older version 18 save without the field: JsonUtility fills an empty fleet, which means "none".
            var older = JsonUtility.FromJson<ExpeditionSnapshot>(JsonUtility.ToJson(Version17(0)));
            older.version = 18;
            Assert.IsTrue(older.drones == null || older.drones.drones == null || older.drones.drones.Length == 0);
            Assert.DoesNotThrow(() => older.ValidateBuildState(Radius, program));
            Assert.AreEqual(0, older.Booked(MaterialId.Stone));
            var fleet = new DroneFleetState();
            fleet.Restore(older.drones, 0);
            Assert.AreEqual(0, fleet.Count);
            Assert.IsFalse(fleet.Stopped);
        }

        [Test]
        public void BrokenDronesAreRejected()
        {
            var program = TestFreight.Act1();
            var state = Version17(0);
            state.Upgrade(program);
            state.drones = LoadedFleet().Capture(0);
            Assert.DoesNotThrow(() => state.ValidateBuildState(Radius, program), "valid reference state");

            void Rejects(string because) => Assert.Throws<InvalidDataException>(() => state.ValidateBuildState(Radius, program), because);
            DroneFleetSnapshot Fleet(params DroneSnapshot[] drones) => new DroneFleetSnapshot { drones = drones, locks = new DroneLockSnapshot[0] };

            state.drones = Fleet(Drone(0, 0));
            Rejects("hangar id must be positive");
            state.drones = Fleet(Drone(7, DroneSettings.MaxDronesPerHangar));
            Rejects("slot beyond the largest hangar");
            state.drones = Fleet(Drone(7, 0), Drone(7, 0));
            Rejects("duplicated slot");
            state.drones = Fleet(Drone(7, 0), Drone(8, 0), Drone(9, 0));
            Rejects("drones of three hangars");
            var unknownState = Drone(7, 0);
            unknownState.state = 42;
            state.drones = Fleet(unknownState);
            Rejects("unknown state");
            var far = Drone(7, 0);
            far.position = Vector3.up * (Radius * 5);
            state.drones = Fleet(far);
            Rejects("position beyond four planet radii");
            var nan = Drone(7, 0);
            nan.hover = new Vector3(float.NaN, 0, 0);
            state.drones = Fleet(nan);
            Rejects("non-finite position");
            var shortContent = Drone(7, 0);
            shortContent.content = new long[3];
            state.drones = Fleet(shortContent);
            Rejects("content array of the wrong length");
            var negative = Drone(7, 0);
            negative.content = new long[HarvestInventory.MaterialSlots];
            negative.content[(int)MaterialId.Stone] = -Unit;
            state.drones = Fleet(negative);
            Rejects("negative content");
            var foreign = Drone(7, 0);
            foreign.content = new long[HarvestInventory.MaterialSlots];
            foreign.content[(int)MaterialId.Crystal] = Unit;
            state.drones = Fleet(foreign);
            Rejects("material outside the freight program");
            var overfull = Drone(7, 0);
            overfull.content = new long[HarvestInventory.MaterialSlots];
            overfull.content[(int)MaterialId.Stone] = DroneSettings.MaxBufferCapacity + Unit;
            state.drones = Fleet(overfull);
            Rejects("more than the largest buffer");
            var many = new DroneSnapshot[HangarTiers.MaxHangars * DroneSettings.MaxDronesPerHangar + 1];
            for (int i = 0; i < many.Length; i++) many[i] = Drone(7 + i % 2, i / 2);
            state.drones = Fleet(many);
            Rejects("more drones than two full hangars");
            state.drones = Fleet(Drone(7, 0));
            state.drones.locks = new[] { new DroneLockSnapshot { target = (int)DroneTargetKind.Island, reason = 99 } };
            Rejects("unknown lock reason");
            state.drones = Fleet(Drone(7, 0), null);
            Rejects("missing entry");

            state.drones = Fleet(Drone(7, 0), Drone(7, 1));
            Assert.DoesNotThrow(() => state.ValidateBuildState(Radius, program), "valid again");
        }
    }
}
