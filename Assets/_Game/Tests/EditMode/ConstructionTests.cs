using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Buildings;
using PlanetHarvest.Construction;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Progression;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>Rule layer of the construction modules: catalogue, floating placement, storeys, edges, booking, locks, saves.</summary>
    public class ConstructionTests
    {
        private sealed class Setup
        {
            public readonly BuildSites Sites;
            public readonly ModuleLedger Modules = new ModuleLedger();
            public readonly BuildingLedger Buildings = new BuildingLedger();
            public readonly EarthFreight Wallet;
            public ModuleWorld World = new ModuleWorld { CompletedContracts = 16 };

            public Setup(long credits = 100000, float planetRadius = BuildingFixture.PlanetRadius)
            {
                Sites = new BuildSites(planetRadius);
                Assert.IsTrue(Sites.Reset(Vector3.up * planetRadius, Vector3.forward));
                Wallet = BuildingFixture.Wallet(16, credits);
            }

            public BuildSite Site0 => BuildingFixture.Site(Sites);

            /// <summary>Floor-slot query whose aimed point snaps exactly to <paramref name="cell"/>.</summary>
            public ModuleQuery Floor(ModuleKind kind, Vector2Int cell, int turns, int level)
            {
                var site = Site0;
                Vector2 front = SurfaceGrid.FrontPlane(new GridAddress(site.Id, cell, turns), ConstructionCatalog.Get(kind).Cells);
                return new ModuleQuery { Kind = kind, Aim = SurfaceGrid.PointOnPlane(site, front, level), Turns = turns, Level = level };
            }

            /// <summary>Query aimed at plane coordinates (metres) of site 0.</summary>
            public ModuleQuery At(ModuleKind kind, Vector2 plane, int level) =>
                new ModuleQuery { Kind = kind, Aim = SurfaceGrid.PointOnPlane(Site0, plane, level), Level = level };

            public ModuleCheck Check(in ModuleQuery query) => ModuleRules.Check(query, Modules, Buildings, Sites, Wallet, World);

            public int Place(in ModuleQuery query)
            {
                var check = Check(query);
                Assert.IsTrue(check.Valid, $"{query.Kind}: {check.Reason}");
                Assert.IsTrue(ModuleRules.Place(check, query.Kind, Modules, Sites, Wallet, out int id), $"{query.Kind} not placed");
                Assert.Greater(id, 0);
                return id;
            }
        }

        private static int Pack(ModuleKind kind, int turns, int edge) => (int)kind | (turns << 8) | (edge << 10);

        [Test]
        public void CatalogIdsAndKindsAreUniqueWithStableNumbers()
        {
            Assert.AreEqual(0, (int)ModuleKind.None);
            Assert.AreEqual(1, (int)ModuleKind.Floor);
            Assert.AreEqual(2, (int)ModuleKind.Platform);
            Assert.AreEqual(3, (int)ModuleKind.Stairs);
            Assert.AreEqual(4, (int)ModuleKind.Ramp);
            Assert.AreEqual(5, (int)ModuleKind.Wall);
            Assert.AreEqual(6, (int)ModuleKind.DoorFrame);
            Assert.AreEqual(7, (int)ModuleKind.Railing);
            Assert.AreEqual(8, (int)ModuleKind.Corner);

            var ids = new HashSet<string>();
            var kinds = new HashSet<ModuleKind>();
            Assert.AreEqual(8, ConstructionCatalog.Entries.Count);
            foreach (var entry in ConstructionCatalog.Entries)
            {
                Assert.IsTrue(ids.Add(entry.Id), $"id {entry.Id} twice");
                Assert.IsTrue(kinds.Add(entry.Kind), $"kind {entry.Kind} twice");
                Assert.AreSame(entry, ConstructionCatalog.Get(entry.Kind));
                Assert.IsTrue(ConstructionCatalog.TryGet(entry.Id, out var byId));
                Assert.AreSame(entry, byId);
                Assert.AreEqual("construct." + entry.Id, entry.NameKey);
                Assert.AreEqual("construct." + entry.Id + ".purpose", entry.PurposeKey);
                Assert.AreEqual(1, entry.UnlockContracts);
            }
            Assert.IsNull(ConstructionCatalog.Get(ModuleKind.None));
            Assert.IsNull(ConstructionCatalog.Get((ModuleKind)99));
            Assert.IsFalse(ConstructionCatalog.TryGet("tower", out _));

            var floor = ConstructionCatalog.Get(ModuleKind.Floor);
            Assert.AreEqual("floor", floor.Id);
            Assert.AreEqual(ModuleSlot.Floor, floor.Slot);
            Assert.AreEqual(new Vector2Int(2, 2), floor.Cells);
            Assert.AreEqual(10, floor.Price);
            Assert.AreEqual(new Vector2Int(4, 4), ConstructionCatalog.Get(ModuleKind.Platform).Cells);
            Assert.AreEqual(35, ConstructionCatalog.Get(ModuleKind.Platform).Price);
            var stairs = ConstructionCatalog.Get(ModuleKind.Stairs);
            Assert.AreEqual(new Vector2Int(1, 3), stairs.Cells);
            // The rule volume reaches 1 m above the upper landing (hand rails of the Blender stairs up to 4.96 m).
            Assert.AreEqual(5f, stairs.Height);
            Assert.AreEqual(4f, stairs.Rise);
            Assert.AreEqual(5f, ConstructionCatalog.Get(ModuleKind.Ramp).Height);
            Assert.AreEqual(4f, ConstructionCatalog.Get(ModuleKind.Ramp).Rise);
            Assert.AreEqual(25, stairs.Price);
            Assert.AreEqual(new Vector2Int(2, 4), ConstructionCatalog.Get(ModuleKind.Ramp).Cells);
            Assert.AreEqual(40, ConstructionCatalog.Get(ModuleKind.Ramp).Price);
            Assert.AreEqual(ModuleSlot.Edge, ConstructionCatalog.Get(ModuleKind.Wall).Slot);
            Assert.AreEqual(8, ConstructionCatalog.Get(ModuleKind.Wall).Price);
            Assert.AreEqual(10, ConstructionCatalog.Get(ModuleKind.DoorFrame).Price);
            Assert.AreEqual(1.1f, ConstructionCatalog.Get(ModuleKind.Railing).Height);
            Assert.AreEqual(4, ConstructionCatalog.Get(ModuleKind.Railing).Price);
            Assert.AreEqual(ModuleSlot.Vertex, ConstructionCatalog.Get(ModuleKind.Corner).Slot);
            Assert.AreEqual(3, ConstructionCatalog.Get(ModuleKind.Corner).Price);
            Assert.IsTrue(floor.IsDeck);
            Assert.IsFalse(stairs.IsDeck);
        }

        [Test]
        public void AFloatingPlateNeedsNoGround()
        {
            var setup = new Setup();
            var check = setup.Check(setup.Floor(ModuleKind.Floor, new Vector2Int(3, 3), 0, 20));
            Assert.IsTrue(check.Valid, check.Reason);
            Assert.IsFalse(check.FoundsSite);
            Assert.AreEqual(0, check.Site);
            Assert.AreEqual(10, check.Price);
            Assert.AreEqual(new ModuleAddress(0, new Vector2Int(3, 3), 0, 20), check.Address);
            Assert.IsTrue(check.HasPose);
            Assert.AreEqual(20f, SurfaceGrid.HeightAbovePlane(setup.Site0, check.Position), 1e-3f, "the plate top lies at its level");
            Assert.Less(Vector3.Angle(check.Rotation * Vector3.up, setup.Site0.Up), .01f, "flat in the site frame");
            Assert.AreEqual(0, setup.Modules.Count, "the check changes nothing");

            int id = ModuleRules.Place(check, ModuleKind.Floor, setup.Modules, setup.Sites, setup.Wallet, out int placed) ? placed : 0;
            Assert.AreEqual(1, id);
            Assert.AreEqual(id, setup.Modules.FloorAt(0, new Vector2Int(4, 4), 20));
            Assert.AreEqual(0, setup.Modules.FloorAt(0, new Vector2Int(4, 4), 19));
            Assert.IsTrue(setup.Modules.FloorCovers(0, new RectInt(3, 3, 2, 2), 20));
            Assert.IsFalse(setup.Modules.FloorCovers(0, new RectInt(3, 3, 3, 2), 20));
        }

        [Test]
        public void PlatesBlockTheSameCellsButStackInStoreys()
        {
            var setup = new Setup();
            setup.Place(setup.Floor(ModuleKind.Floor, new Vector2Int(0, 0), 0, 0));
            Assert.AreEqual("place.blocked", setup.Check(setup.Floor(ModuleKind.Floor, new Vector2Int(0, 0), 0, 0)).Reason);
            Assert.AreEqual("place.blocked", setup.Check(setup.Floor(ModuleKind.Floor, new Vector2Int(1, 1), 0, 0)).Reason,
                "partial overlap");
            Assert.AreEqual("place.blocked", setup.Check(setup.Floor(ModuleKind.Platform, new Vector2Int(-1, -1), 0, 0)).Reason);

            int upper = setup.Place(setup.Floor(ModuleKind.Floor, new Vector2Int(0, 0), 0, ConstructionCatalog.Storey));
            Assert.AreEqual(upper, setup.Modules.FloorAt(0, new Vector2Int(1, 1), 4), "second storey");
            Assert.IsTrue(setup.Check(setup.Floor(ModuleKind.Floor, new Vector2Int(2, 0), 0, 0)).Valid, "free neighbour cells");
        }

        [Test]
        public void WallsShareAnEdgeOnlyOnce()
        {
            var setup = new Setup();
            // Cell (2, 2), near its +y side.
            var wall = setup.At(ModuleKind.Wall, new Vector2(5, 5.9f), 0);
            var first = setup.Check(wall);
            Assert.IsTrue(first.Valid, first.Reason);
            Assert.AreEqual(new ModuleAddress(0, new Vector2Int(2, 3), 2, 0, 2), first.Address, "canonical: the −y side of cell (2, 3)");
            setup.Place(wall);
            Assert.AreEqual("place.blocked", setup.Check(wall).Reason, "same wall again");

            // The same edge from the neighbouring cell (2, 3), near its −y side.
            var neighbour = setup.Check(setup.At(ModuleKind.Wall, new Vector2(5, 6.1f), 0));
            Assert.AreEqual(first.Address, neighbour.Address);
            Assert.AreEqual("place.blocked", neighbour.Reason);
            Assert.AreEqual("place.blocked", setup.Check(setup.At(ModuleKind.Railing, new Vector2(5, 6.1f), 0)).Reason,
                "a railing on the same edge");

            // Shifted by one cell: shares one unit segment.
            Assert.AreEqual("place.blocked", setup.Check(setup.At(ModuleKind.Wall, new Vector2(7, 5.9f), 0)).Reason);
            // Two cells further, the perpendicular side and the next storey are free.
            Assert.IsTrue(setup.Check(setup.At(ModuleKind.Wall, new Vector2(9, 5.9f), 0)).Valid);
            Assert.IsTrue(setup.Check(setup.At(ModuleKind.DoorFrame, new Vector2(5.9f, 5), 0)).Valid);
            Assert.IsTrue(setup.Check(setup.At(ModuleKind.Wall, new Vector2(5, 5.9f), 4)).Valid, "touching from above");
            // A plate on top of the wall (level 4 over a wall from 0 to 4).
            Assert.IsTrue(setup.Check(setup.Floor(ModuleKind.Floor, new Vector2Int(2, 2), 0, 4)).Valid);

            // Corner posts: one per vertex and level band.
            var corner = setup.At(ModuleKind.Corner, new Vector2(3.9f, 4.1f), 0);
            Assert.AreEqual(new ModuleAddress(0, new Vector2Int(2, 2), 0, 0), setup.Check(corner).Address);
            setup.Place(corner);
            Assert.AreEqual("place.blocked", setup.Check(setup.At(ModuleKind.Corner, new Vector2(4.2f, 3.8f), 0)).Reason);
        }

        [Test]
        public void StairsLeadFromOneDeckToTheNextStorey()
        {
            var setup = new Setup();
            setup.Place(setup.Floor(ModuleKind.Floor, new Vector2Int(0, 0), 0, 0));
            int stairs = setup.Place(setup.Floor(ModuleKind.Stairs, new Vector2Int(0, 2), 0, 0));
            setup.Place(setup.Floor(ModuleKind.Floor, new Vector2Int(0, 5), 0, 4));

            var module = setup.Modules.Find(stairs);
            Assert.AreEqual(new RectInt(0, 2, 1, 3), module.Cells);
            Assert.AreEqual(-ConstructionCatalog.PlateThickness, module.Bottom, 1e-6f);
            Assert.AreEqual(5f, module.Top, 1e-6f, "rise + 1 m of hand rail");
            ModuleRules.Bounds(module.Entry, out Vector3 min, out Vector3 max);
            Assert.AreEqual(5f, max.y, 1e-6f);
            Assert.AreEqual(6f, max.z - min.z, 1e-6f, "three cells deep");

            Assert.AreEqual("place.blocked", setup.Check(setup.Floor(ModuleKind.Floor, new Vector2Int(0, 3), 0, 4)).Reason,
                "a plate cutting into the stairs");
            Assert.IsTrue(setup.Check(setup.Floor(ModuleKind.Floor, new Vector2Int(0, 3), 0, 8)).Valid, "a storey higher");
            Assert.AreEqual(0, setup.Modules.FloorAt(0, new Vector2Int(0, 3), 4), "stairs are no deck");
        }

        [Test]
        public void PriceIsBookedOnceAndRefundedOnce()
        {
            var setup = new Setup(1000);
            int id = setup.Place(setup.Floor(ModuleKind.Floor, new Vector2Int(0, 0), 0, 0));
            Assert.AreEqual(990, setup.Wallet.Credits);

            Assert.IsTrue(ModuleRules.Remove(id, setup.Modules, setup.Buildings, setup.Sites, null, setup.Wallet, out int refund,
                out string reason, out _));
            Assert.AreEqual(10, refund);
            Assert.IsNull(reason);
            Assert.AreEqual(1000, setup.Wallet.Credits);
            Assert.IsTrue(setup.Sites.Has(0), "site 0 is never released");

            Assert.IsFalse(ModuleRules.Remove(id, setup.Modules, setup.Buildings, setup.Sites, null, setup.Wallet, out refund, out reason,
                out _), "double removal");
            Assert.AreEqual(0, refund);
            Assert.AreEqual("place.gridChanged", reason);
            Assert.AreEqual(1000, setup.Wallet.Credits);
            Assert.IsFalse(ModuleRules.Remove(77, setup.Modules, setup.Buildings, setup.Sites, null, setup.Wallet, out refund, out reason, out _));
            Assert.AreEqual(1000, setup.Wallet.Credits);

            int next = setup.Place(setup.Floor(ModuleKind.Floor, new Vector2Int(0, 0), 0, 0));
            Assert.AreEqual(id + 1, next, "ids are never reused");
        }

        [Test]
        public void TooFewCreditsOrContractsAreNamed()
        {
            var poor = new Setup(5);
            var check = poor.Check(poor.Floor(ModuleKind.Floor, new Vector2Int(0, 0), 0, 0));
            Assert.AreEqual("place.credits", check.Reason);
            Assert.AreEqual(10, check.Argument);
            Assert.IsTrue(check.HasPose, "the ghost still has its pose");
            Assert.IsFalse(ModuleRules.Place(check, ModuleKind.Floor, poor.Modules, poor.Sites, poor.Wallet, out _));
            Assert.AreEqual(5, poor.Wallet.Credits);

            var locked = new Setup();
            locked.World.CompletedContracts = 0;
            var lockedCheck = ModuleRules.Check(locked.Floor(ModuleKind.Floor, new Vector2Int(0, 0), 0, 0), locked.Modules,
                locked.Buildings, locked.Sites, BuildingFixture.Wallet(0, 1000), locked.World);
            Assert.AreEqual("place.lockedAfter", lockedCheck.Reason);
            Assert.AreEqual(1, lockedCheck.Argument);

            var setup = new Setup();
            Assert.AreEqual("place.invalid", setup.Check(new ModuleQuery { Kind = ModuleKind.None, Aim = Vector3.up * 340 }).Reason);
            Assert.AreEqual("place.invalid", setup.Check(setup.Floor(ModuleKind.Floor, new Vector2Int(0, 0), 0, 300)).Reason,
                "level out of range");
        }

        [Test]
        public void ALoadedDeckIsLockedButItsFreeNeighbourCanGo()
        {
            var setup = new Setup(1000);
            int carrying = setup.Place(setup.Floor(ModuleKind.Floor, new Vector2Int(0, 0), 0, 0));
            int free = setup.Place(setup.Floor(ModuleKind.Floor, new Vector2Int(2, 0), 0, 0));
            long credits = setup.Wallet.Credits;
            var loads = new List<DeckLoad>
            {
                new DeckLoad { Site = 0, Cells = new RectInt(0, 0, 2, 2), Level = 0, NameKey = "building.buffer" }
            };

            Assert.AreEqual("construct.carries", ModuleRules.LockReason(carrying, setup.Modules, loads, out object argument));
            Assert.AreEqual("building.buffer", argument);
            Assert.IsNull(ModuleRules.LockReason(free, setup.Modules, loads, out _));
            var higher = new List<DeckLoad> { new DeckLoad { Site = 0, Cells = new RectInt(0, 0, 2, 2), Level = 4, NameKey = "x" } };
            Assert.IsNull(ModuleRules.LockReason(carrying, setup.Modules, higher, out _), "the load stands on another level");

            Assert.IsFalse(ModuleRules.Remove(carrying, setup.Modules, setup.Buildings, setup.Sites, loads, setup.Wallet, out int refund,
                out string reason, out argument));
            Assert.AreEqual("construct.carries", reason);
            Assert.AreEqual("building.buffer", argument);
            Assert.AreEqual(0, refund);
            Assert.AreEqual(credits, setup.Wallet.Credits);

            Assert.IsTrue(ModuleRules.Remove(free, setup.Modules, setup.Buildings, setup.Sites, loads, setup.Wallet, out refund, out reason,
                out _));
            Assert.AreEqual(10, refund);
            Assert.AreEqual(1, setup.Modules.Count);
            Assert.IsNotNull(setup.Modules.Find(carrying), "the carrying deck stays");
            Assert.IsTrue(ModuleRules.SiteInUse(0, setup.Modules));
        }

        [Test]
        public void ThePlateUnderABuildingOnItsDeckIsLockedAndAFreeRailingIsNot()
        {
            var setup = new Setup(1000000);
            int plate = setup.Place(setup.Floor(ModuleKind.Floor, new Vector2Int(6, 6), 0, 5));
            // A free railing a few cells away (modules float: it needs no floor).
            int railing = setup.Place(setup.At(ModuleKind.Railing, new Vector2(21, 12.1f), 5));
            var ground = new SphereGround();
            var world = BuildingFixture.World(ground);
            world.Modules = setup.Modules;
            Vector3 aim = SurfaceGrid.PointOnPlane(setup.Site0,
                SurfaceGrid.FrontPlane(new GridAddress(0, new Vector2Int(6, 6), 0), BuildingCatalog.Get(BuildingKind.Buffer).Cells), 5);
            int id = BuildRules.Place(BuildingFixture.Query(BuildingKind.Buffer, aim, 0), setup.Buildings, setup.Sites, setup.Wallet,
                world, BuildingFixture.Evaluator(ground), ground, out var built);
            Assert.Greater(id, 0, built.Reason);
            var building = setup.Buildings.Find(id);
            Assert.IsTrue(building.OnDeck);

            // The scene builds this list from the buildings on decks (ModuleRegistry.Loads).
            var loads = new List<DeckLoad>
            {
                new DeckLoad { Site = building.Address.Site, Cells = building.Occupied, Level = building.DeckLevel, NameKey = building.Entry.NameKey }
            };
            Assert.AreEqual("construct.carries", ModuleRules.LockReason(plate, setup.Modules, loads, out object argument));
            Assert.AreEqual(building.Entry.NameKey, argument);
            Assert.IsNull(ModuleRules.LockReason(railing, setup.Modules, loads, out _), "the railing carries nothing");

            long credits = setup.Wallet.Credits;
            Assert.IsFalse(ModuleRules.Remove(plate, setup.Modules, setup.Buildings, setup.Sites, loads, setup.Wallet, out int refund,
                out string reason, out _));
            Assert.AreEqual("construct.carries", reason);
            Assert.AreEqual(0, refund);
            Assert.AreEqual(credits, setup.Wallet.Credits, "nothing booked for a refused removal");

            Assert.IsTrue(ModuleRules.Remove(railing, setup.Modules, setup.Buildings, setup.Sites, loads, setup.Wallet, out refund,
                out reason, out _), reason);
            Assert.AreEqual(ConstructionCatalog.Get(ModuleKind.Railing).Price, refund);
            Assert.AreEqual(credits + refund, setup.Wallet.Credits, "exactly one refund");
            Assert.IsFalse(ModuleRules.Remove(railing, setup.Modules, setup.Buildings, setup.Sites, loads, setup.Wallet, out refund,
                out _, out _), "a second removal finds nothing");
            Assert.AreEqual(0, refund);
            Assert.AreEqual(credits + ConstructionCatalog.Get(ModuleKind.Railing).Price, setup.Wallet.Credits);
        }

        [Test]
        public void TheTooHighArgumentIsRoundedAndReused()
        {
            Assert.AreEqual(.5f, (float)ModuleRules.TooHighArgument(.46f), 1e-6f);
            Assert.AreSame(ModuleRules.TooHighArgument(.46f), ModuleRules.TooHighArgument(.54f), "same tenth, same boxed value");
            Assert.AreEqual(.1f, (float)ModuleRules.TooHighArgument(.012f), 1e-6f, "never shown as 0.0");
            // A box at the pole: its top 2 m above radius 100.
            var min = new Vector3(-.5f, 0, -.5f);
            var max = new Vector3(.5f, 2, .5f);
            Vector3 centre = new Vector3(0, 100, 0);
            float highest = HeightLimit.HighestRadius(centre, Quaternion.identity, min, max);
            Assert.IsNull(ModuleRules.TooHigh(centre, Quaternion.identity, min, max, highest + .5f, out object none));
            Assert.IsNull(none);
            Assert.AreEqual("place.tooHigh", ModuleRules.TooHigh(centre, Quaternion.identity, min, max, highest - .5f, out object over));
            Assert.AreEqual(.5f, (float)over, 1e-6f);
            Assert.IsNull(ModuleRules.TooHigh(centre, Quaternion.identity, min, max, 0, out _), "0 = no limit");
        }

        [Test]
        public void TheHeightLimitRefusesJustAboveAndAllowsJustBelow()
        {
            const float radius = 50, top = 60;
            var setup = new Setup(planetRadius: radius);
            setup.World.TopRadius = top;
            // A 4 × 4 m plate at cells (0, 0): its farthest top corner lies at plane (4, 4) and the level's height.
            var below = setup.Check(setup.Floor(ModuleKind.Floor, new Vector2Int(0, 0), 0, 9));
            Assert.IsTrue(below.Valid, below.Reason);

            var above = setup.Check(setup.Floor(ModuleKind.Floor, new Vector2Int(0, 0), 0, 10));
            Assert.AreEqual("place.tooHigh", above.Reason);
            Assert.IsInstanceOf<float>(above.Argument);
            // The argument is the overshoot rounded to one decimal (shown as "x.y m"; boxed once per value, not per frame).
            float expected = Mathf.Sqrt((radius + 10) * (radius + 10) + 32) - top;
            Assert.AreEqual(expected, (float)above.Argument, .051f);
            Assert.AreEqual(Mathf.Round((float)above.Argument * 10), (float)above.Argument * 10, 1e-3f, "one decimal");
            Assert.AreSame(above.Argument, setup.Check(setup.Floor(ModuleKind.Floor, new Vector2Int(0, 0), 0, 10)).Argument,
                "the same overshoot reuses its boxed value");

            setup.World.TopRadius = 0;
            Assert.IsTrue(setup.Check(setup.Floor(ModuleKind.Floor, new Vector2Int(0, 0), 0, 10)).Valid, "0 = no limit");
        }

        [Test]
        public void AChangedAddressIsRefused()
        {
            var setup = new Setup();
            var query = setup.Floor(ModuleKind.Floor, new Vector2Int(1, 1), 0, 0);
            query.HasExpected = true;
            query.Expected = new ModuleAddress(0, new Vector2Int(2, 1), 0, 0);
            Assert.AreEqual("place.gridChanged", setup.Check(query).Reason);
            query.Expected = new ModuleAddress(0, new Vector2Int(1, 1), 0, 0);
            Assert.IsTrue(setup.Check(query).Valid);
        }

        [Test]
        public void ModulesRespectBuildingsAndBuildingsSeeModules()
        {
            var setup = new Setup();
            var ground = new SphereGround();
            int building = BuildRules.Place(BuildingFixture.At(setup.Sites, BuildingKind.Buffer, 0, new Vector2Int(4, 4), 0),
                setup.Buildings, setup.Sites, setup.Wallet, BuildingFixture.World(ground), BuildingFixture.Evaluator(ground), ground,
                out var built);
            Assert.Greater(building, 0, built.Reason);

            Assert.AreEqual("place.blocked", setup.Check(setup.Floor(ModuleKind.Floor, new Vector2Int(4, 4), 0, 0)).Reason);
            Assert.IsTrue(setup.Check(setup.Floor(ModuleKind.Floor, new Vector2Int(4, 4), 0, 8)).Valid, "a deck above its roof");
            Assert.IsTrue(setup.Check(setup.At(ModuleKind.Wall, new Vector2(9, 8.1f), 0)).Valid, "a wall along its outline");
            Assert.AreEqual("place.blocked", setup.Check(setup.At(ModuleKind.Wall, new Vector2(9, 9.9f), 0)).Reason,
                "a wall through it");

            // The box query for buildings: touching a deck from above is fine, cutting into it is not.
            setup.Place(setup.Floor(ModuleKind.Floor, new Vector2Int(10, 10), 0, 0));
            Assert.IsFalse(setup.Modules.OverlapsBox(0, new RectInt(10, 10, 2, 2), 0, 3, 0));
            Assert.IsTrue(setup.Modules.OverlapsBox(0, new RectInt(11, 11, 2, 2), -1, 2, 0));
            Assert.IsFalse(setup.Modules.OverlapsBox(1, new RectInt(10, 10, 2, 2), -1, 2, 0), "another site");
        }

        [Test]
        public void TheBoxQueryAgreesWithABruteForceScan()
        {
            var ledger = new ModuleLedger();
            var removed = new List<int>();
            for (int i = 0; i < 12; i++)
            {
                int plate = ledger.Add(ModuleKind.Floor, new ModuleAddress(0, new Vector2Int(i * 2, 0), 0, 0));
                ledger.Add(ModuleKind.Wall, new ModuleAddress(0, new Vector2Int(i * 2, 1), 2, 0, 2));
                ledger.Add(ModuleKind.Wall, new ModuleAddress(0, new Vector2Int(i * 2 + 1, -2), 3, 0, 3));
                ledger.Add(ModuleKind.Corner, new ModuleAddress(0, new Vector2Int(i * 2 + 1, 1), 0, 0));
                if (i % 4 == 1) removed.Add(plate);
            }
            Assert.AreEqual(48, ledger.Count);
            Assert.AreEqual(48, ledger.CountInSite(0));

            void Compare(string stage)
            {
                // Rectangles up to 3 × 3 cells use the slot index (area × 4 < module count); compare with every module.
                float[] bottoms = { -1, 0, 4 };
                for (int x = -2; x < 25; x++)
                for (int y = -4; y < 5; y++)
                for (int w = 1; w <= 3; w++)
                for (int h = 1; h <= 3; h++)
                    foreach (float bottom in bottoms)
                    {
                        var rect = new RectInt(x, y, w, h);
                        bool expected = false;
                        foreach (var module in ledger.All)
                            expected |= ModuleLedger.ConflictsWithBox(module.Entry, module.Address, rect, bottom, bottom + 3);
                        Assert.AreEqual(expected, ledger.OverlapsBox(0, rect, bottom, bottom + 3, 0), $"{stage}: {rect} from {bottom}");
                    }
            }

            Compare("all");
            foreach (int id in removed) Assert.IsTrue(ledger.Remove(id));
            Assert.IsFalse(ledger.Remove(removed[0]));
            Assert.AreEqual(45, ledger.Count);
            Assert.AreEqual(0, ledger.FloorAt(0, new Vector2Int(2, 0), 0));
            Assert.AreNotEqual(0, ledger.FloorAt(0, new Vector2Int(0, 0), 0));
            Compare("after removal");
        }

        [Test]
        public void CaptureRestoreAndValidateRoundTrip()
        {
            var setup = new Setup();
            setup.Place(setup.Floor(ModuleKind.Floor, new Vector2Int(0, 0), 0, 0));
            setup.Place(setup.Floor(ModuleKind.Platform, new Vector2Int(4, 0), 1, 4));
            int gone = setup.Place(setup.Floor(ModuleKind.Floor, new Vector2Int(-4, -4), 0, 0));
            setup.Place(setup.Floor(ModuleKind.Stairs, new Vector2Int(0, 2), 2, 0));
            setup.Place(setup.At(ModuleKind.Wall, new Vector2(1, 1.9f), 0));
            setup.Place(setup.At(ModuleKind.Corner, new Vector2(4, 4), -3));
            Assert.IsTrue(ModuleRules.Remove(gone, setup.Modules, setup.Buildings, setup.Sites, null, setup.Wallet, out _, out _, out _));

            int[] packed = setup.Modules.Capture();
            Assert.AreEqual(setup.Modules.Count * ModuleLedger.PackedStride, packed.Length);
            Assert.IsTrue(ModuleLedger.Validate(packed, setup.Modules.NextId, site => site == 0, out string problem), problem);

            var copy = new ModuleLedger();
            int revision = copy.Revision;
            copy.Restore(packed, setup.Modules.NextId);
            Assert.AreNotEqual(revision, copy.Revision);
            Assert.AreEqual(setup.Modules.NextId, copy.NextId);
            Assert.AreEqual(setup.Modules.Count, copy.Count);
            for (int i = 0; i < copy.Count; i++)
            {
                Assert.AreEqual(setup.Modules.All[i].Id, copy.All[i].Id);
                Assert.AreEqual(setup.Modules.All[i].Kind, copy.All[i].Kind);
                Assert.AreEqual(setup.Modules.All[i].Address, copy.All[i].Address);
            }
            CollectionAssert.AreEqual(packed, copy.Capture());
            Assert.AreEqual(setup.Modules.FloorAt(0, new Vector2Int(5, 1), 4), copy.FloorAt(0, new Vector2Int(5, 1), 4));
            Assert.AreEqual(0, copy.FloorAt(0, new Vector2Int(-4, -4), 0), "the removed plate stays removed");
            Assert.AreEqual(setup.Modules.NextId, copy.Add(ModuleKind.Floor, new ModuleAddress(0, new Vector2Int(-4, -4), 0, 0)),
                "the restored counter continues");

            int floor = Pack(ModuleKind.Floor, 0, 0);
            Assert.IsTrue(ModuleLedger.Validate(null, 0, null, out _));
            Assert.IsTrue(ModuleLedger.Validate(new[] { 1, floor, 0, 0, 0, 0, 2, floor, 0, 0, 0, 4 }, 3, null, out problem), problem);
            var broken = new Dictionary<string, (int[] data, int next)>
            {
                ["overlap"] = (new[] { 1, floor, 0, 0, 0, 0, 2, floor, 0, 1, 1, 0 }, 3),
                ["reused id"] = (new[] { 1, floor, 0, 0, 0, 0, 1, floor, 0, 0, 0, 4 }, 3),
                ["falling id"] = (new[] { 2, floor, 0, 0, 0, 0, 1, floor, 0, 0, 0, 4 }, 3),
                ["id at the counter"] = (new[] { 3, floor, 0, 0, 0, 0 }, 3),
                ["zero id"] = (new[] { 0, floor, 0, 0, 0, 0 }, 3),
                ["unknown kind"] = (new[] { 1, 99, 0, 0, 0, 0 }, 3),
                ["kind none"] = (new[] { 1, 0, 0, 0, 0, 0 }, 3),
                ["unknown bits"] = (new[] { 1, floor | (1 << 12), 0, 0, 0, 0 }, 3),
                ["length"] = (new[] { 1, floor, 0, 0, 0 }, 3),
                ["level"] = (new[] { 1, floor, 0, 0, 0, 300 }, 3),
                ["missing site"] = (new[] { 1, floor, 3, 0, 0, 0 }, 3),
                ["edge not canonical"] = (new[] { 1, Pack(ModuleKind.Wall, 0, 0), 0, 0, 0, 0 }, 3),
                ["floor with an edge"] = (new[] { 1, Pack(ModuleKind.Floor, 0, 2), 0, 0, 0, 0 }, 3),
                ["same wall twice"] = (new[] { 1, Pack(ModuleKind.Wall, 2, 2), 0, 0, 0, 0, 2, Pack(ModuleKind.Wall, 2, 2), 0, 1, 0, 2 }, 3)
            };
            foreach (var pair in broken)
            {
                Assert.IsFalse(ModuleLedger.Validate(pair.Value.data, pair.Value.next, site => site == 0, out problem), pair.Key);
                Assert.IsNotNull(problem, pair.Key);
            }
            var untouched = new ModuleLedger();
            Assert.Throws<ArgumentException>(() => untouched.Restore(broken["overlap"].data, 3));
            Assert.AreEqual(0, untouched.Count);
        }

        [Test]
        public void AModuleFarFromEverySiteFoundsOne()
        {
            var setup = new Setup();
            Vector3 far = BuildingFixture.OnSphere(200);
            var query = new ModuleQuery { Kind = ModuleKind.Floor, Aim = far, Level = 2 };
            var check = setup.Check(query);
            Assert.IsTrue(check.Valid, check.Reason);
            Assert.IsTrue(check.FoundsSite);
            Assert.AreEqual(1, check.Site);
            Assert.AreEqual(far, check.SiteGrid.Origin, "far from every site: origin = aimed point");
            Assert.AreEqual(1, setup.Sites.Count, "the check founds nothing");

            long credits = setup.Wallet.Credits;
            Assert.IsTrue(ModuleRules.Place(check, ModuleKind.Floor, setup.Modules, setup.Sites, setup.Wallet, out int id));
            Assert.AreEqual(2, setup.Sites.Count);
            Assert.IsTrue(setup.Sites.Has(1));
            Assert.AreEqual(1, setup.Modules.Find(id).Address.Site);
            Assert.AreEqual(credits - 10, setup.Wallet.Credits);
            Assert.IsTrue(ModuleRules.SiteInUse(1, setup.Modules));
            Assert.IsFalse(ModuleRules.SiteInUse(0, setup.Modules));
            Assert.IsFalse(ModuleRules.Place(check, ModuleKind.Floor, setup.Modules, setup.Sites, setup.Wallet, out _),
                "a stale founding check is refused");
            Assert.AreEqual(credits - 10, setup.Wallet.Credits);

            // A second module on the new site: the site stays until its last module goes.
            var site1 = BuildingFixture.Site(setup.Sites, 1);
            Vector2 plane = SurfaceGrid.FrontPlane(new GridAddress(1, new Vector2Int(4, 4), 0), ConstructionCatalog.Get(ModuleKind.Floor).Cells);
            var second = setup.Check(new ModuleQuery { Kind = ModuleKind.Floor, Aim = SurfaceGrid.PointOnPlane(site1, plane, 2), Level = 2 });
            Assert.IsTrue(second.Valid, second.Reason);
            Assert.AreEqual(1, second.Site);
            Assert.IsFalse(second.FoundsSite);
            Assert.IsTrue(ModuleRules.Place(second, ModuleKind.Floor, setup.Modules, setup.Sites, setup.Wallet, out int other));
            Assert.IsTrue(ModuleRules.Remove(id, setup.Modules, setup.Buildings, setup.Sites, null, setup.Wallet, out _, out _, out _));
            Assert.IsTrue(setup.Sites.Has(1), "one module still stands");
            // Without the building ledger the rules cannot know whether a building stands there: nothing is released.
            Assert.IsTrue(ModuleRules.Remove(other, setup.Modules, null, setup.Sites, null, setup.Wallet, out _, out _, out _));
            Assert.IsTrue(setup.Sites.Has(1));
            Assert.AreEqual(1, BuildRules.PruneSites(setup.Buildings, setup.Sites, setup.Modules), "an empty site is pruned");
            Assert.IsFalse(setup.Sites.Has(1));
        }

        [Test]
        public void TheLastModuleReleasesItsSiteUnlessABuildingStandsThere()
        {
            var setup = new Setup();
            var ground = new SphereGround();
            Vector3 far = BuildingFixture.OnSphere(200);
            var check = setup.Check(new ModuleQuery { Kind = ModuleKind.Floor, Aim = far, Level = 12 });
            Assert.IsTrue(check.FoundsSite, check.Reason);
            Assert.IsTrue(ModuleRules.Place(check, ModuleKind.Floor, setup.Modules, setup.Sites, setup.Wallet, out int plate));

            // A buffer joins the module's site on the ground below.
            var site1 = BuildingFixture.Site(setup.Sites, 1);
            int building = BuildRules.Place(BuildingFixture.Query(BuildingKind.Buffer, BuildingFixture.OnGround(site1, new Vector2(12, 3)), 0),
                setup.Buildings, setup.Sites, setup.Wallet, BuildingFixture.World(ground), BuildingFixture.Evaluator(ground), ground, out var built);
            Assert.Greater(building, 0, built.Reason);
            Assert.AreEqual(1, setup.Buildings.Find(building).Address.Site);

            Assert.IsTrue(ModuleRules.Remove(plate, setup.Modules, setup.Buildings, setup.Sites, null, setup.Wallet, out _, out _, out _));
            Assert.IsTrue(setup.Sites.Has(1), "the buffer keeps the site");
            Assert.IsTrue(BuildRules.Remove(building, setup.Buildings, setup.Sites, setup.Wallet, null, out _, out _, setup.Modules));
            Assert.IsFalse(setup.Sites.Has(1), "gone with the last building and module");
        }
    }
}
