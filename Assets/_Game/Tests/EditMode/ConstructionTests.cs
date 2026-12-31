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
        /// <summary>
        /// Site 0 at the pole and, unless <c>frame</c> is false, a construction frame with the same origin and direction: the
        /// parts of these tests join it, so cells and heights read like those of the site.
        /// </summary>
        private sealed class Setup
        {
            /// <summary>Id of that frame (the first site founded after site 0).</summary>
            public const int FrameId = 1;
            public readonly BuildSites Sites;
            public readonly ModuleLedger Modules = new ModuleLedger();
            public readonly BuildingLedger Buildings = new BuildingLedger();
            public readonly EarthFreight Wallet;
            public ModuleWorld World = new ModuleWorld { CompletedContracts = 16 };

            public Setup(long credits = 100000, float planetRadius = BuildingFixture.PlanetRadius, bool frame = true)
            {
                Sites = new BuildSites(planetRadius);
                Assert.IsTrue(Sites.Reset(Vector3.up * planetRadius, Vector3.forward));
                if (frame)
                {
                    Assert.AreEqual(SiteFounding.Founded, Sites.Found(Vector3.up * planetRadius, Vector3.forward, SiteKind.Frame, out var site));
                    Assert.AreEqual(FrameId, site.Id);
                }
                Main = BuildingFixture.Site(Sites, frame ? FrameId : 0);
                Wallet = BuildingFixture.Wallet(16, credits);
            }

            /// <summary>The site the queries are aimed in: the frame, without one site 0 (older saves).</summary>
            public BuildSite Main { get; }

            /// <summary>
            /// Floor-slot query aimed at the middle of the footprint at <paramref name="cell"/> (stairs and ramps: at their
            /// foot): it snaps exactly there when the cell lies on the module raster (#476) and the place is free.
            /// </summary>
            public ModuleQuery Floor(ModuleKind kind, Vector2Int cell, int turns, int level)
            {
                var site = Main;
                var entry = ConstructionCatalog.Get(kind);
                Vector2 middle = SurfaceGrid.CentrePlane(new GridAddress(site.Id, cell, turns), entry.Cells);
                // Stairs and ramps are aimed at their foot: the middle of the lower edge.
                if (entry.Sloped) middle -= (Vector2)SurfaceGrid.ForwardAxis(turns) * (entry.Cells.y * SurfaceGrid.CellSize * .5f);
                return new ModuleQuery { Kind = kind, Aim = SurfaceGrid.PointOnPlane(site, middle, level), Turns = turns, Level = level };
            }

            /// <summary>Would a floor-slot part at exactly this address cut into a standing module?</summary>
            public bool Taken(ModuleKind kind, Vector2Int cell, int turns, int level) =>
                Modules.Overlaps(kind, new ModuleAddress(Main.Id, cell, turns, level), 0);

            /// <summary>Query aimed at plane coordinates (metres) of <see cref="Main"/>.</summary>
            public ModuleQuery At(ModuleKind kind, Vector2 plane, int level) =>
                new ModuleQuery { Kind = kind, Aim = SurfaceGrid.PointOnPlane(Main, plane, level), Level = level };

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
            Assert.AreEqual(9, (int)ModuleKind.Door);
            Assert.AreEqual(10, (int)ModuleKind.BarDoor);
            Assert.AreEqual(11, (int)ModuleKind.Gate);
            Assert.AreEqual(12, (int)ModuleKind.Window);

            var ids = new HashSet<string>();
            var kinds = new HashSet<ModuleKind>();
            Assert.AreEqual(12, ConstructionCatalog.Entries.Count);
            foreach (var entry in ConstructionCatalog.Entries)
            {
                Assert.IsTrue(ids.Add(entry.Id), $"id {entry.Id} twice");
                Assert.IsTrue(kinds.Add(entry.Kind), $"kind {entry.Kind} twice");
                Assert.AreSame(entry, ConstructionCatalog.Get(entry.Kind));
                Assert.IsTrue(ConstructionCatalog.TryGet(entry.Id, out var byId));
                Assert.AreSame(entry, byId);
                Assert.AreEqual("construct." + entry.Id, entry.NameKey);
                Assert.AreEqual("construct." + entry.Id + ".purpose", entry.PurposeKey);
                int gate = entry.Kind switch
                {
                    ModuleKind.Door or ModuleKind.BarDoor => StageGate.ToolForge,
                    ModuleKind.Gate => StageGate.Workshop,
                    ModuleKind.Window => StageGate.Resonator,
                    _ => StageGate.Landing
                };
                Assert.AreEqual(gate, entry.UnlockContracts, entry.Id);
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
            // Inside site 0, but no construction stands near: the plate founds a frame of its own at the aimed point.
            var setup = new Setup(frame: false);
            Vector3 aim = SurfaceGrid.PointOnPlane(setup.Main, new Vector2(10, 10));
            var check = setup.Check(new ModuleQuery { Kind = ModuleKind.Floor, Aim = aim, Level = 20 });
            Assert.IsTrue(check.Valid, check.Reason);
            Assert.IsTrue(check.FoundsSite);
            Assert.AreEqual(1, check.Site);
            Assert.IsTrue(check.SiteGrid.IsFrame);
            Assert.AreEqual(aim, check.SiteGrid.Origin);
            Assert.AreEqual(10, check.Price);
            Assert.AreEqual(new ModuleAddress(1, new Vector2Int(-1, -1), 0, 20), check.Address, "its middle is the origin");
            Assert.IsTrue(check.HasPose);
            Assert.AreEqual(20f, SurfaceGrid.HeightAbovePlane(check.SiteGrid, check.Position), 1e-3f, "the plate top lies at its level");
            Assert.Less(Vector3.Angle(check.Rotation * Vector3.up, check.SiteGrid.Up), .01f, "flat in its frame");
            Assert.AreEqual(0, setup.Modules.Count, "the check changes nothing");

            int id = ModuleRules.Place(check, ModuleKind.Floor, setup.Modules, setup.Sites, setup.Wallet, out int placed) ? placed : 0;
            Assert.AreEqual(1, id);
            Assert.AreEqual(id, setup.Modules.FloorAt(1, new Vector2Int(0, 0), 20));
            Assert.AreEqual(0, setup.Modules.FloorAt(1, new Vector2Int(0, 0), 19));
            Assert.IsTrue(setup.Modules.FloorCovers(1, new RectInt(-1, -1, 2, 2), 20));
            Assert.IsFalse(setup.Modules.FloorCovers(1, new RectInt(-1, -1, 3, 2), 20));
        }

        [Test]
        public void PlatesBlockTheSameCellsButStackInStoreys()
        {
            var setup = new Setup();
            setup.Place(setup.Floor(ModuleKind.Floor, new Vector2Int(0, 0), 0, 0));
            Assert.IsTrue(setup.Taken(ModuleKind.Floor, new Vector2Int(0, 0), 0, 0));
            Assert.IsTrue(setup.Taken(ModuleKind.Floor, new Vector2Int(1, 1), 0, 0), "partial overlap (only older saves stand like that)");
            Assert.IsTrue(setup.Taken(ModuleKind.Platform, new Vector2Int(-2, -2), 0, 0));
            // Aimed at a taken module the part goes to a free neighbour (see the raster test); with those taken it is refused.
            setup.Place(setup.Floor(ModuleKind.Floor, new Vector2Int(0, 2), 0, 0));
            setup.Place(setup.Floor(ModuleKind.Floor, new Vector2Int(2, 0), 0, 0));
            Assert.AreEqual("place.blocked", setup.Check(setup.Floor(ModuleKind.Floor, new Vector2Int(0, 0), 0, 0)).Reason);

            int upper = setup.Place(setup.Floor(ModuleKind.Floor, new Vector2Int(0, 0), 0, ConstructionCatalog.Storey));
            Assert.AreEqual(upper, setup.Modules.FloorAt(Setup.FrameId, new Vector2Int(1, 1), 4), "second storey");
            Assert.IsTrue(setup.Check(setup.Floor(ModuleKind.Floor, new Vector2Int(2, 2), 0, 0)).Valid, "free neighbour cells");
        }

        [Test]
        public void WallsShareAnEdgeOnlyOnce()
        {
            var setup = new Setup();
            // The module at cells (2, 2) … (4, 4), near its +y side.
            var wall = setup.At(ModuleKind.Wall, new Vector2(6, 7.8f), 0);
            var first = setup.Check(wall);
            Assert.IsTrue(first.Valid, first.Reason);
            Assert.AreEqual(new ModuleAddress(Setup.FrameId, new Vector2Int(2, 4), 0, 0, 2), first.Address, "canonical: the grid line y = 4 from x = 2");
            setup.Place(wall);
            Assert.AreEqual("place.blocked", setup.Check(wall).Reason, "same wall again");

            // The same edge from the neighbouring module, near its −y side.
            var neighbour = setup.Check(setup.At(ModuleKind.Wall, new Vector2(6, 8.2f), 0));
            Assert.AreEqual(first.Address, neighbour.Address);
            Assert.AreEqual("place.blocked", neighbour.Reason);
            Assert.AreEqual("place.blocked", setup.Check(setup.At(ModuleKind.Railing, new Vector2(6, 8.2f), 0)).Reason,
                "a railing on the same edge");

            // Aimed a cell further along the same module side: still that side, never half a module off (#476).
            Assert.AreEqual(first.Address, setup.Check(setup.At(ModuleKind.Wall, new Vector2(7.5f, 7.8f), 0)).Address);
            // The next module, the perpendicular side and the next storey are free.
            Assert.IsTrue(setup.Check(setup.At(ModuleKind.Wall, new Vector2(10, 7.8f), 0)).Valid);
            Assert.IsTrue(setup.Check(setup.At(ModuleKind.DoorFrame, new Vector2(7.8f, 6), 0)).Valid);
            Assert.IsTrue(setup.Check(setup.At(ModuleKind.Wall, new Vector2(6, 7.8f), 4)).Valid, "touching from above");
            // A plate on top of the wall (level 4 over a wall from 0 to 4).
            Assert.IsTrue(setup.Check(setup.Floor(ModuleKind.Floor, new Vector2Int(2, 2), 0, 4)).Valid);

            // Corner posts: one per module corner and level band.
            var corner = setup.At(ModuleKind.Corner, new Vector2(3.9f, 4.1f), 0);
            Assert.AreEqual(new ModuleAddress(Setup.FrameId, new Vector2Int(2, 2), 0, 0), setup.Check(corner).Address);
            setup.Place(corner);
            Assert.AreEqual("place.blocked", setup.Check(setup.At(ModuleKind.Corner, new Vector2(4.2f, 3.8f), 0)).Reason);
            Assert.AreEqual(new ModuleAddress(Setup.FrameId, new Vector2Int(2, 2), 0, 0),
                setup.Check(setup.At(ModuleKind.Corner, new Vector2(5.5f, 5.5f), 0)).Address, "never on the middle of a plate edge");
        }

        [Test]
        public void StairsLeadFromOneDeckToTheNextStorey()
        {
            var setup = new Setup();
            setup.Place(setup.Floor(ModuleKind.Floor, new Vector2Int(0, 0), 0, 0));
            // Forward +y: the upper edge ends on the module line y = 4, the foot stands on the lower plate (#478).
            int stairs = setup.Place(setup.Floor(ModuleKind.Stairs, new Vector2Int(0, 1), 0, 0));
            setup.Place(setup.Floor(ModuleKind.Floor, new Vector2Int(0, 4), 0, 4));

            var module = setup.Modules.Find(stairs);
            Assert.AreEqual(new RectInt(0, 1, 1, 3), module.Cells);
            Assert.AreEqual(0, module.Bottom, 1e-6f, "stairs stand on their level, they do not hang below it");
            Assert.AreEqual(5f, module.Top, 1e-6f, "rise + 1 m of hand rail");
            ModuleRules.Bounds(module.Entry, out Vector3 min, out Vector3 max);
            Assert.AreEqual(0f, min.y, 1e-6f);
            Assert.AreEqual(5f, max.y, 1e-6f);
            Assert.AreEqual(6f, max.z - min.z, 1e-6f, "three cells deep");

            Assert.IsTrue(setup.Taken(ModuleKind.Floor, new Vector2Int(0, 2), 0, 4), "a plate cutting into the stairs");
            Assert.IsTrue(setup.Check(setup.Floor(ModuleKind.Floor, new Vector2Int(0, 2), 0, 8)).Valid, "a storey higher");
            Assert.AreEqual(0, setup.Modules.FloorAt(Setup.FrameId, new Vector2Int(0, 3), 4), "stairs are no deck");
        }

        [Test]
        public void PriceIsBookedOnceAndRefundedOnce()
        {
            var setup = new Setup(1000);
            var plate = setup.Floor(ModuleKind.Floor, new Vector2Int(0, 0), 0, 0);
            int id = setup.Place(plate);
            Assert.AreEqual(990, setup.Wallet.Credits);

            Assert.IsTrue(ModuleRules.Remove(id, setup.Modules, setup.Buildings, setup.Sites, null, setup.Wallet, out int refund,
                out string reason, out _));
            Assert.AreEqual(10, refund);
            Assert.IsNull(reason);
            Assert.AreEqual(1000, setup.Wallet.Credits);
            Assert.IsFalse(setup.Sites.Has(Setup.FrameId), "the frame goes with its last part");
            Assert.IsTrue(setup.Sites.Has(0), "site 0 is never released");

            Assert.IsFalse(ModuleRules.Remove(id, setup.Modules, setup.Buildings, setup.Sites, null, setup.Wallet, out refund, out reason,
                out _), "double removal");
            Assert.AreEqual(0, refund);
            Assert.AreEqual("place.gridChanged", reason);
            Assert.AreEqual(1000, setup.Wallet.Credits);
            Assert.IsFalse(ModuleRules.Remove(77, setup.Modules, setup.Buildings, setup.Sites, null, setup.Wallet, out refund, out reason, out _));
            Assert.AreEqual(1000, setup.Wallet.Credits);

            int next = setup.Place(plate);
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
                new DeckLoad { Site = Setup.FrameId, Cells = new RectInt(0, 0, 2, 2), Level = 0, NameKey = "building.buffer" }
            };

            Assert.AreEqual("construct.carries", ModuleRules.LockReason(carrying, setup.Modules, loads, out object argument));
            Assert.AreEqual("building.buffer", argument);
            Assert.IsNull(ModuleRules.LockReason(free, setup.Modules, loads, out _));
            var higher = new List<DeckLoad> { new DeckLoad { Site = Setup.FrameId, Cells = new RectInt(0, 0, 2, 2), Level = 4, NameKey = "x" } };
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
            Assert.IsTrue(ModuleRules.SiteInUse(Setup.FrameId, setup.Modules));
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
            Vector3 aim = SurfaceGrid.PointOnPlane(setup.Main,
                SurfaceGrid.FrontPlane(new GridAddress(Setup.FrameId, new Vector2Int(6, 6), 0), BuildingCatalog.Get(BuildingKind.Buffer).Cells), 5);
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
        public void GroundAboveTheMuzzleCarriesPartsUpToItsOwnRoom()
        {
            const float radius = 50;
            var setup = new Setup(planetRadius: radius);
            setup.World.TopRadius = radius - 30;
            Assert.AreEqual("place.tooHigh", setup.Check(setup.Floor(ModuleKind.Floor, new Vector2Int(0, 0), 0, 0)).Reason);
            setup.World.SurfaceRadius = _ => radius;
            var ground = setup.Check(setup.Floor(ModuleKind.Floor, new Vector2Int(0, 0), 0, 0));
            Assert.IsTrue(ground.Valid, ground.Reason);
            int room = (int)HeightLimit.GroundRoom;
            Assert.IsTrue(setup.Check(setup.Floor(ModuleKind.Floor, new Vector2Int(0, 0), 0, room - 1)).Valid);
            Assert.AreEqual("place.tooHigh", setup.Check(setup.Floor(ModuleKind.Floor, new Vector2Int(0, 0), 0, room + 1)).Reason,
                "no towers into the sky");
        }

        [Test]
        public void AChangedAddressIsRefused()
        {
            var setup = new Setup();
            var query = setup.Floor(ModuleKind.Floor, new Vector2Int(2, 2), 0, 0);
            query.HasExpected = true;
            query.Expected = new ModuleAddress(Setup.FrameId, new Vector2Int(4, 2), 0, 0);
            Assert.AreEqual("place.gridChanged", setup.Check(query).Reason);
            query.Expected = new ModuleAddress(Setup.FrameId, new Vector2Int(2, 2), 0, 0);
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
            // A building half a module off the raster (buildings snap to 2 m): the module line y = 10 runs through it.
            int offset = BuildRules.Place(BuildingFixture.At(setup.Sites, BuildingKind.Buffer, 0, new Vector2Int(9, 9), 0),
                setup.Buildings, setup.Sites, setup.Wallet, BuildingFixture.World(ground), BuildingFixture.Evaluator(ground), ground,
                out built);
            Assert.Greater(offset, 0, built.Reason);
            Assert.AreEqual("place.blocked", setup.Check(setup.At(ModuleKind.Wall, new Vector2(19, 19.8f), 0)).Reason,
                "a wall through it");

            // The box query for buildings: touching a deck from above is fine, cutting into it is not.
            setup.Place(setup.Floor(ModuleKind.Floor, new Vector2Int(-8, -8), 0, 0));
            Assert.IsFalse(setup.Modules.OverlapsBox(Setup.FrameId, new RectInt(-8, -8, 2, 2), 0, 3, 0));
            Assert.IsTrue(setup.Modules.OverlapsBox(Setup.FrameId, new RectInt(-7, -7, 2, 2), -1, 2, 0));
            Assert.IsFalse(setup.Modules.OverlapsBox(0, new RectInt(-8, -8, 2, 2), -1, 2, 0), "another site");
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
            Assert.IsTrue(ModuleLedger.Validate(packed, setup.Modules.NextId, site => setup.Sites.Has(site), out string problem), problem);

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
            Assert.AreEqual(setup.Modules.FloorAt(Setup.FrameId, new Vector2Int(5, 1), 4), copy.FloorAt(Setup.FrameId, new Vector2Int(5, 1), 4));
            Assert.AreEqual(0, copy.FloorAt(Setup.FrameId, new Vector2Int(-4, -4), 0), "the removed plate stays removed");
            Assert.AreEqual(setup.Modules.NextId, copy.Add(ModuleKind.Floor, new ModuleAddress(Setup.FrameId, new Vector2Int(-4, -4), 0, 0)),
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
            var setup = new Setup(frame: false);
            Vector3 far = BuildingFixture.OnSphere(200);
            var query = new ModuleQuery { Kind = ModuleKind.Floor, Aim = far, Level = 2 };
            var check = setup.Check(query);
            Assert.IsTrue(check.Valid, check.Reason);
            Assert.IsTrue(check.FoundsSite);
            Assert.AreEqual(1, check.Site);
            Assert.IsTrue(check.SiteGrid.IsFrame, "the frame of this construction, no base site");
            Assert.AreEqual(far, check.SiteGrid.Origin, "origin = aimed point");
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
            Vector2 plane = SurfaceGrid.CentrePlane(new GridAddress(1, new Vector2Int(4, 4), 0), ConstructionCatalog.Get(ModuleKind.Floor).Cells);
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
            var setup = new Setup(frame: false);
            var ground = new SphereGround();
            Vector3 far = BuildingFixture.OnSphere(200);
            var check = setup.Check(new ModuleQuery { Kind = ModuleKind.Floor, Aim = far, Level = 12 });
            Assert.IsTrue(check.FoundsSite, check.Reason);
            Assert.IsTrue(ModuleRules.Place(check, ModuleKind.Floor, setup.Modules, setup.Sites, setup.Wallet, out int plate));

            // A buffer on the ground below never joins the plate's frame: it founds a ground site.
            var site1 = BuildingFixture.Site(setup.Sites, 1);
            var world = BuildingFixture.World(ground);
            world.Modules = setup.Modules;
            int below = BuildRules.Place(BuildingFixture.Query(BuildingKind.Buffer, BuildingFixture.OnGround(site1, new Vector2(12, 3)), 0),
                setup.Buildings, setup.Sites, setup.Wallet, world, BuildingFixture.Evaluator(ground), ground, out var built);
            Assert.Greater(below, 0, built.Reason);
            Assert.AreEqual(2, setup.Buildings.Find(below).Address.Site);
            Assert.IsFalse(BuildingFixture.Site(setup.Sites, 2).IsFrame);
            // A second one stands on the plate, in its frame.
            Vector2 front = SurfaceGrid.FrontPlane(new GridAddress(1, new Vector2Int(-1, -1), 0), BuildingCatalog.Get(BuildingKind.Buffer).Cells);
            int building = BuildRules.Place(BuildingFixture.Query(BuildingKind.Buffer, SurfaceGrid.PointOnPlane(site1, front, 12), 0),
                setup.Buildings, setup.Sites, setup.Wallet, world, BuildingFixture.Evaluator(ground), ground, out built);
            Assert.Greater(building, 0, built.Reason);
            Assert.AreEqual(1, setup.Buildings.Find(building).Address.Site);

            Assert.IsTrue(ModuleRules.Remove(plate, setup.Modules, setup.Buildings, setup.Sites, null, setup.Wallet, out _, out _, out _));
            Assert.IsTrue(setup.Sites.Has(1), "the buffer keeps the site");
            Assert.IsTrue(BuildRules.Remove(building, setup.Buildings, setup.Sites, setup.Wallet, null, out _, out _, setup.Modules));
            Assert.IsFalse(setup.Sites.Has(1), "gone with the last building and module");
            Assert.IsTrue(setup.Sites.Has(2), "the ground site of the other buffer stays");
        }

        [Test]
        public void PartsSnapToTheModuleRasterAndTakeItsPhaseFromWhatStands()
        {
            var setup = new Setup();
            // Empty frame: the raster of the origin. Anywhere inside a module the plate covers exactly that module.
            foreach (var aim in new[] { new Vector2(4.1f, 4.1f), new Vector2(6, 6), new Vector2(7.9f, 5) })
                Assert.AreEqual(new ModuleAddress(Setup.FrameId, new Vector2Int(2, 2), 0, 0), setup.Check(setup.At(ModuleKind.Floor, aim, 0)).Address, aim.ToString());
            Assert.AreEqual(new Vector2Int(4, 2), setup.Check(setup.At(ModuleKind.Floor, new Vector2(8.1f, 5), 0)).Address.Cell);
            Assert.AreEqual(new Vector2Int(-2, -2), setup.Check(setup.At(ModuleKind.Floor, new Vector2(-.1f, -.1f), 0)).Address.Cell);
            // The 8 m platform and the ramp start on module lines too.
            Assert.AreEqual(new Vector2Int(2, 2), setup.Check(setup.At(ModuleKind.Platform, new Vector2(7, 9), 0)).Address.Cell);
            var ramp = setup.Check(new ModuleQuery { Kind = ModuleKind.Ramp, Aim = SurfaceGrid.PointOnPlane(setup.Main, new Vector2(1, 9), 0), Turns = 1 });
            Assert.AreEqual(new ModuleAddress(Setup.FrameId, new Vector2Int(0, 4), 1, 0), ramp.Address, "turned a quarter: 8 m along x from its foot, 4 m along y");
            // Stairs: aimed a little off their foot the upper edge still ends on a module line; across they take either half.
            Assert.AreEqual(new ModuleAddress(Setup.FrameId, new Vector2Int(0, 1), 0, 0), setup.Check(setup.At(ModuleKind.Stairs, new Vector2(1, 2.6f), 0)).Address);
            Assert.AreEqual(new Vector2Int(1, 1), setup.Check(setup.At(ModuleKind.Stairs, new Vector2(3.2f, 2), 0)).Address.Cell);

            // An older save: a plate in the ground site, one cell off the raster of the origin. What is built next to it joins
            // it there without a gap.
            var old = new Setup(frame: false);
            old.Modules.Add(ModuleKind.Floor, new ModuleAddress(0, new Vector2Int(3, 5), 0, 0));
            var beside = old.Check(old.At(ModuleKind.Floor, new Vector2(11.5f, 12), 0));
            Assert.IsTrue(beside.Valid, beside.Reason);
            Assert.AreEqual(new Vector2Int(5, 5), beside.Address.Cell, "phase of the standing plate");
            Assert.AreEqual(new Vector2Int(1, 1), beside.Phase);
            var wall = old.Check(old.At(ModuleKind.Wall, new Vector2(8, 10.3f), 0));
            Assert.AreEqual(new ModuleAddress(0, new Vector2Int(3, 5), 0, 0, 2), wall.Address, "the wall covers exactly the edge of that plate");
            Assert.AreEqual(new Vector2Int(3, 5), old.Check(old.At(ModuleKind.Corner, new Vector2(6.4f, 9.7f), 0)).Address.Cell);
            // A second structure nearer to the aim sets its own phase there.
            old.Modules.Add(ModuleKind.Floor, new ModuleAddress(0, new Vector2Int(20, 20), 0, 0));
            Assert.AreEqual(new Vector2Int(22, 20), old.Check(old.At(ModuleKind.Floor, new Vector2(45, 41), 0)).Address.Cell);
            Assert.AreEqual(new Vector2Int(5, 5), old.Check(old.At(ModuleKind.Floor, new Vector2(11.5f, 12), 0)).Address.Cell);
        }

        [Test]
        public void AimedAtATakenModuleThePlateGoesToTheNeighbourOnThatSide()
        {
            var setup = new Setup();
            setup.Place(setup.Floor(ModuleKind.Floor, new Vector2Int(2, 2), 0, 0));
            // Standing on the plate and aiming at its far part extends the deck that way.
            Assert.AreEqual(new Vector2Int(2, 4), setup.Check(setup.At(ModuleKind.Floor, new Vector2(6, 7.5f), 0)).Address.Cell, "+y");
            Assert.AreEqual(new Vector2Int(2, 0), setup.Check(setup.At(ModuleKind.Floor, new Vector2(6, 4.5f), 0)).Address.Cell, "−y");
            Assert.AreEqual(new Vector2Int(4, 2), setup.Check(setup.At(ModuleKind.Floor, new Vector2(7.5f, 6), 0)).Address.Cell, "+x");
            Assert.AreEqual(new Vector2Int(0, 2), setup.Check(setup.At(ModuleKind.Floor, new Vector2(4.5f, 6), 0)).Address.Cell, "−x");
            // That neighbour taken: the one on the other axis.
            setup.Place(setup.Floor(ModuleKind.Floor, new Vector2Int(2, 4), 0, 0));
            var around = setup.Check(setup.At(ModuleKind.Floor, new Vector2(6.5f, 7.5f), 0));
            Assert.IsTrue(around.Valid, around.Reason);
            Assert.AreEqual(new Vector2Int(4, 2), around.Address.Cell);
            // Another level is free where it is aimed.
            Assert.AreEqual(new Vector2Int(2, 2), setup.Check(setup.At(ModuleKind.Floor, new Vector2(6, 7.5f), 4)).Address.Cell);
        }

        [Test]
        public void EdgePartsAreTurnedOverAndOlderWallsKeepTheirSide()
        {
            var setup = new Setup();
            // A line along x (normals ±y): turns 0 and 1 look along +y, 2 and 3 along −y.
            for (int turns = 0; turns < 4; turns++)
            {
                var query = setup.At(ModuleKind.Railing, new Vector2(6, 7.8f), 0);
                query.Turns = turns;
                var check = setup.Check(query);
                Assert.AreEqual(2, check.Address.Edge);
                Assert.AreEqual(turns < 2 ? 0 : 2, check.Address.Turns, $"turns {turns}");
                Assert.AreEqual(new Vector2Int(2, 4), check.Address.Cell, "the same edge either way");
                Vector3 front = check.Rotation * Vector3.forward;
                Assert.Greater(Vector3.Dot(front, SurfaceGrid.Forward(setup.Main, check.Address.Turns)), .999f, "the front looks along its turns");
                // A line along y (normals ±x): turns 0 and 1 look along +x, 2 and 3 along −x.
                query = setup.At(ModuleKind.Railing, new Vector2(7.8f, 6), 0);
                query.Turns = turns;
                check = setup.Check(query);
                Assert.AreEqual(3, check.Address.Edge);
                Assert.AreEqual(turns < 2 ? 1 : 3, check.Address.Turns, $"turns {turns}");
            }
            // Both ways are the same edge: one part only.
            var one = setup.At(ModuleKind.Wall, new Vector2(6, 7.8f), 0);
            setup.Place(one);
            one.Turns = 2;
            Assert.AreEqual("place.blocked", setup.Check(one).Reason);

            // Canonical form: an older save (turns = edge) stays as it is, the turned-over form is kept, nonsense is repaired.
            Assert.AreEqual(2, new ModuleAddress(0, Vector2Int.zero, 2, 0, 2).Canonical(ModuleSlot.Edge).Turns);
            Assert.AreEqual(0, new ModuleAddress(0, Vector2Int.zero, 0, 0, 2).Canonical(ModuleSlot.Edge).Turns);
            Assert.AreEqual(1, new ModuleAddress(0, Vector2Int.zero, 1, 0, 3).Canonical(ModuleSlot.Edge).Turns);
            Assert.AreEqual(3, new ModuleAddress(0, Vector2Int.zero, 0, 0, 3).Canonical(ModuleSlot.Edge).Turns, "a normal across the line is none");
            Assert.IsTrue(new ModuleAddress(0, Vector2Int.zero, 0, 0, 2).IsCanonical(ModuleSlot.Edge));
            Assert.IsFalse(new ModuleAddress(0, Vector2Int.zero, 1, 0, 2).IsCanonical(ModuleSlot.Edge));
            // Named from the neighbouring cell the turned-over wall is the same wall.
            Assert.AreEqual(new ModuleAddress(0, new Vector2Int(4, 5), 0, 0, 2), new ModuleAddress(0, new Vector2Int(4, 4), 0, 0, 0).Canonical(ModuleSlot.Edge));

            // Save and network keep the side.
            var ledger = new ModuleLedger();
            ledger.Add(ModuleKind.Wall, new ModuleAddress(0, new Vector2Int(2, 4), 0, 0, 2));
            ledger.Add(ModuleKind.Wall, new ModuleAddress(0, new Vector2Int(4, 4), 2, 0, 2));
            int[] packed = ledger.Capture();
            Assert.IsTrue(ModuleLedger.Validate(packed, ledger.NextId, null, out string problem), problem);
            var copy = new ModuleLedger();
            copy.Restore(packed, ledger.NextId);
            Assert.AreEqual(0, copy.All[0].Address.Turns);
            Assert.AreEqual(2, copy.All[1].Address.Turns);
        }

        [Test]
        public void StairsAndRampsStandOnAPlateAndRiseAlongTheirTurns()
        {
            var setup = new Setup();
            setup.Place(setup.Floor(ModuleKind.Floor, new Vector2Int(0, 0), 0, 0));
            for (int turns = 0; turns < 4; turns++)
            {
                var query = setup.At(ModuleKind.Stairs, new Vector2(2, 2), 0);
                query.Turns = turns;
                var check = setup.Check(query);
                Assert.IsTrue(check.Valid, $"turns {turns}: {check.Reason}");
                var cells = ModuleLedger.FloorCells(ConstructionCatalog.Get(ModuleKind.Stairs), check.Address);
                Vector2Int forward = SurfaceGrid.ForwardAxis(turns);
                // The upper edge (the end along forward) lies on a module line.
                int head = forward.x > 0 ? cells.xMax : forward.x < 0 ? cells.xMin : forward.y > 0 ? cells.yMax : cells.yMin;
                Assert.AreEqual(0, ModuleLedger.Residue(head), $"turns {turns}: upper edge at {head}");
                // The model rises from −z to +z: the high end points along the turns.
                Vector3 rise = check.Rotation * Vector3.forward;
                Assert.Greater(Vector3.Dot(rise, SurfaceGrid.Forward(setup.Main, turns)), .999f);
                // The foot (the middle of the lower edge) stays at the aimed point, within a cell: the stairs rise away from it.
                Vector2 foot = SurfaceGrid.PlanePoint(setup.Main, check.Position - check.Rotation * Vector3.forward * 3);
                Assert.LessOrEqual(Mathf.Abs(foot.x - 2), 2.001f, $"turns {turns}");
                Assert.LessOrEqual(Mathf.Abs(foot.y - 2), 2.001f, $"turns {turns}");
            }
            var ramp = setup.Check(setup.At(ModuleKind.Ramp, new Vector2(2, 2), 0));
            Assert.IsTrue(ramp.Valid, "a ramp stands on the plate of its level: " + ramp.Reason);
            // Under a deck of the next storey there is no room for them.
            setup.Place(setup.Floor(ModuleKind.Floor, new Vector2Int(0, 0), 0, 4));
            Assert.IsTrue(setup.Taken(ModuleKind.Stairs, new Vector2Int(0, 1), 0, 0));
        }
    }
}
