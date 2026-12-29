using System;
using System.IO;
using NUnit.Framework;
using PlanetHarvest.Buildings;
using PlanetHarvest.Construction;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Progression;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// One frame per construction: the first part stands level at its own place, everything joined to it lies in its plane,
    /// constructions of older saves stay in their ground site, and what stands in different sites never cuts into each other.
    /// </summary>
    public class ConstructionFrameTests
    {
        private const float Radius = BuildingFixture.PlanetRadius;

        /// <summary>A planet with nothing but site 0 at the pole.</summary>
        private sealed class Setup
        {
            public readonly BuildSites Sites = BuildingFixture.Sites();
            public readonly ModuleLedger Modules = new ModuleLedger();
            public readonly BuildingLedger Buildings = new BuildingLedger();
            public readonly EarthFreight Wallet = BuildingFixture.Wallet(16, 1000000);
            public readonly SphereGround Ground = new SphereGround();

            public BuildSite Site(int id) => BuildingFixture.Site(Sites, id);

            public BuildWorld World
            {
                get
                {
                    var world = BuildingFixture.World(Ground);
                    world.Modules = Modules;
                    return world;
                }
            }

            public ModuleCheck Check(in ModuleQuery query) =>
                ModuleRules.Check(query, Modules, Buildings, Sites, Wallet, new ModuleWorld { CompletedContracts = 16 });

            public ModuleCheck Check(ModuleKind kind, Vector3 aim, int level = 0) =>
                Check(new ModuleQuery { Kind = kind, Aim = aim, Level = level });

            public Module Place(ModuleKind kind, Vector3 aim, int level = 0)
            {
                var check = Check(kind, aim, level);
                Assert.IsTrue(check.Valid, $"{kind}: {check.Reason}");
                Assert.IsTrue(ModuleRules.Place(check, kind, Modules, Sites, Wallet, out int id), $"{kind} not placed");
                return Modules.Find(id);
            }

            public BuildCheck Check(in BuildQuery query) =>
                BuildRules.Check(query, Buildings, Sites, Wallet, World, BuildingFixture.Evaluator(Ground));

            public Building Place(in BuildQuery query)
            {
                int id = BuildRules.Place(query, Buildings, Sites, Wallet, World, BuildingFixture.Evaluator(Ground), Ground, out var check);
                Assert.Greater(id, 0, $"{query.Kind}: {check.Reason}");
                return Buildings.Find(id);
            }

            public void PoseOf(Module module, out Vector3 position, out Quaternion rotation) =>
                ModuleRules.Pose(Site(module.Address.Site), module.Address, module.Entry, out position, out rotation);
        }

        private static float Lean(Vector3 position, Quaternion rotation) => Vector3.Angle(rotation * Vector3.up, position);

        // ------------------------------------------------------------------ level and coplanar

        [Test]
        public void TheFirstDeckOfAConstructionIsLevelAtItsOwnPlace([Values(0f, 45f, 60f, 200f)] float distance)
        {
            var setup = new Setup();
            Vector3 aim = BuildingFixture.OnSphere(distance);
            var check = setup.Check(ModuleKind.Floor, aim);
            Assert.IsTrue(check.Valid, check.Reason);
            Assert.IsTrue(check.FoundsSite, "also inside site 0");
            Assert.IsTrue(check.SiteGrid.IsFrame);
            Assert.AreEqual(aim, check.SiteGrid.Origin, "nothing pushes it aside");
            Assert.AreEqual(SurfaceGrid.FrameRadius, check.SiteGrid.Radius, 1e-4f);
            Assert.AreEqual(1, setup.Sites.Count, "the check founds nothing");

            var plate = setup.Place(ModuleKind.Floor, aim);
            setup.PoseOf(plate, out Vector3 position, out Quaternion rotation);
            // The origin is the middle of the plate (#568).
            Assert.Less(Lean(position, rotation), .05f);
            if (distance == 45) Assert.Greater(Vector3.Angle(setup.Site(0).Up, position), 7f, "in the frame of site 0 it would lean visibly");

            // The 8 m platform has the origin in its middle.
            var wide = new Setup();
            wide.PoseOf(wide.Place(ModuleKind.Platform, aim), out position, out rotation);
            Assert.Less(Lean(position, rotation), .05f);
        }

        [Test]
        public void ADeckTwelveMetresAwayJoinsTheFrameAndLiesInItsPlane()
        {
            var setup = new Setup();
            var first = setup.Place(ModuleKind.Floor, BuildingFixture.OnSphere(45));
            var frame = setup.Site(first.Address.Site);
            Assert.IsTrue(frame.IsFrame);

            var check = setup.Check(ModuleKind.Floor, SurfaceGrid.PointOnPlane(frame, new Vector2(-12, 0)));
            Assert.IsTrue(check.Valid, check.Reason);
            Assert.IsFalse(check.FoundsSite);
            Assert.AreEqual(new ModuleAddress(frame.Id, new Vector2Int(-7, -1), 0, 0), check.Address);
            setup.PoseOf(first, out Vector3 a, out Quaternion level);
            Assert.AreEqual(12f, Vector3.Distance(a, check.Position), 1e-2f);
            Assert.AreEqual(level, check.Rotation, "the same up and the same direction");
            Assert.AreEqual(0f, Vector3.Dot(check.Position - a, level * Vector3.up), 1e-3f, "coplanar");
            Assert.Less(Lean(check.Position, check.Rotation), 2.2f);
        }

        [Test]
        public void ADetachedDeckInsideTheCircleOfAnotherConstructionFoundsItsOwnLevelFrame()
        {
            // A second platform 26 m beside the first lies inside the first one's circle (64 m). In its plane it would lean
            // by more than four degrees; standing apart it is a construction of its own and level where it stands.
            var setup = new Setup();
            var first = setup.Place(ModuleKind.Floor, BuildingFixture.OnSphere(45));
            var frame = setup.Site(first.Address.Site);
            Vector3 aim = SurfaceGrid.PointOnPlane(frame, new Vector2(-26, 2)).normalized * Radius;
            Assert.IsTrue(SurfaceGrid.Contains(frame, aim), "precondition: inside the circle of the first");
            Assert.Greater(setup.Modules.GapTo(frame, aim), ModuleRules.JoinReach);
            Assert.AreEqual(-1, ModuleRules.FindSite(setup.Sites, setup.Modules, aim));

            var check = setup.Check(ModuleKind.Floor, aim);
            Assert.IsTrue(check.Valid, check.Reason);
            Assert.IsTrue(check.FoundsSite, "too far from the parts of the first: a frame of its own");
            var second = setup.Place(ModuleKind.Floor, aim);
            Assert.AreNotEqual(first.Address.Site, second.Address.Site);
            setup.PoseOf(second, out Vector3 position, out Quaternion rotation);
            Assert.Less(Lean(position, rotation), .5f, "level at its own place");
            Assert.Greater(Vector3.Angle(frame.Up, position), 4f, "in the plane of the first it would lean visibly");

            // Next to the second one a part joins the second, and one aimed at a part of the first still joins the first.
            var beside = setup.Check(ModuleKind.Floor, SurfaceGrid.PointOnPlane(setup.Site(second.Address.Site), new Vector2(6, 2)));
            Assert.IsFalse(beside.FoundsSite);
            Assert.AreEqual(second.Address.Site, beside.Site);
            Assert.AreEqual(first.Address.Site, ModuleRules.FindSite(setup.Sites, setup.Modules, aim, first.Address.Site),
                "the construction aimed at wins");
        }

        [Test]
        public void TheFrameRunsAlongTheNearestGroundSite()
        {
            var setup = new Setup();
            Vector3 aim = BuildingFixture.OnSphere(30, 20);
            var frame = setup.Check(ModuleKind.Floor, aim).SiteGrid;
            Vector3 carried = BuildSites.Transport(setup.Site(0), aim);
            Assert.Less(Vector3.Distance(carried, frame.Tangent), 1e-5f);
            // A frame in between changes nothing: only ground sites give the direction.
            Assert.AreEqual(SiteFounding.Founded, setup.Sites.Found(BuildingFixture.OnSphere(31, -30), new Vector3(1, 0, 1), SiteKind.Frame, out _));
            Assert.AreEqual(frame.Tangent, setup.Check(ModuleKind.Floor, aim).SiteGrid.Tangent);
        }

        [Test]
        public void AFirstWallStandsAcrossTheAskedDirection()
        {
            var setup = new Setup();
            for (int turns = 0; turns < 4; turns++)
            {
                var check = setup.Check(new ModuleQuery { Kind = ModuleKind.Wall, Aim = BuildingFixture.OnSphere(45), Turns = turns });
                Assert.IsTrue(check.Valid, check.Reason);
                Assert.AreEqual((turns & 1) == 0 ? 2 : 3, check.Address.Edge, $"turns {turns}");
                Assert.AreEqual(turns, check.Address.Turns, "its front looks that way");
            }
        }

        [Test]
        public void AtTheRimThePartAimedAtKeepsItsFrame()
        {
            var setup = new Setup();
            var first = setup.Place(ModuleKind.Floor, BuildingFixture.OnSphere(45));
            var frame = setup.Site(first.Address.Site);
            var query = new ModuleQuery { Kind = ModuleKind.Floor, Aim = SurfaceGrid.PointOnPlane(frame, new Vector2(65, 2)) };
            // Beyond the circle the ground founds a frame of its own; a part of the construction aimed at names its frame.
            Assert.IsTrue(setup.Check(query).FoundsSite);
            query.HasSite = true;
            query.Site = frame.Id;
            var rim = setup.Check(query);
            Assert.AreEqual("construct.frameEdge", rim.Reason);
            Assert.AreEqual(frame.Id, rim.Site);
            // A site without parts is no construction to join (a guest names the frame it expects to found).
            query.Site = 77;
            Assert.IsTrue(setup.Check(query).FoundsSite);
            query.Site = 0;
            Assert.IsTrue(setup.Check(query).FoundsSite);
        }

        // ------------------------------------------------------------------ close to the planet heart

        /// <summary>Metres from the centre: surface, top of the core material, inside it, on the heart; and the widest square deck.</summary>
        [TestCase(340f, 84), TestCase(61f, 36), TestCase(30f, 20), TestCase(20.2f, 12)]
        public void ADeckStandsLevelAndGrowsAtEveryDepth(float distance, int side)
        {
            var setup = new Setup();
            var world = new ModuleWorld { CompletedContracts = 16, HeartRadius = 20 };
            ModuleCheck Look(in ModuleQuery q) => ModuleRules.Check(q, setup.Modules, setup.Buildings, setup.Sites, setup.Wallet, world);
            var check = Look(new ModuleQuery { Kind = ModuleKind.Floor, Aim = new Vector3(.3f, -.8f, .5f).normalized * distance });
            Assert.IsTrue(check.Valid, check.Reason);
            Assert.IsTrue(check.FoundsSite);
            Assert.Less(Lean(check.Position, check.Rotation), .05f);
            Assert.IsTrue(ModuleRules.Place(check, ModuleKind.Floor, setup.Modules, setup.Sites, setup.Wallet, out int id));
            var frame = setup.Site(setup.Modules.Find(id).Address.Site);

            // The corner plate of the square still fits, the one of the next larger square does not.
            float corner = side * .5f - 2;
            ModuleQuery At(float x, int level = 0) => new ModuleQuery
            {
                Kind = ModuleKind.Floor, Aim = SurfaceGrid.PointOnPlane(frame, new Vector2(x, x), level), Level = level, HasSite = true, Site = frame.Id
            };
            var rim = Look(At(corner));
            Assert.IsTrue(rim.Valid, rim.Reason);
            Assert.AreEqual("construct.frameEdge", Look(At(corner + 4)).Reason);
            Assert.Less(Lean(rim.Position, rim.Rotation), 26.6f, "walkable even against the radial pull");
        }

        [Test]
        public void LowLevelsAreNarrowerAndNoneLiesInTheHeart()
        {
            var setup = new Setup();
            var world = new ModuleWorld { CompletedContracts = 16, HeartRadius = 20 };
            ModuleCheck Look(in ModuleQuery q) => ModuleRules.Check(q, setup.Modules, setup.Buildings, setup.Sites, setup.Wallet, world);
            setup.Place(ModuleKind.Floor, Vector3.right * 61);
            var frame = setup.Site(1);
            ModuleQuery At(float x, int level) => new ModuleQuery
            {
                Kind = ModuleKind.Floor, Aim = SurfaceGrid.PointOnPlane(frame, new Vector2(x, 0), level), Level = level, HasSite = true, Site = 1
            };
            Assert.IsTrue(Look(At(16, 0)).Valid);
            Assert.AreEqual("construct.frameEdge", Look(At(16, -40)).Reason, "21 m from the centre the circle is 10.5 m");
            Assert.IsTrue(Look(At(4, -40)).Valid);
            Assert.AreEqual("place.inHeart", Look(At(0, -43)).Reason);
            Assert.AreEqual("place.inHeart", Look(At(0, -62)).Reason, "beyond the centre");
        }

        [Test]
        public void ADeckInTheMineBelowAPlatformIsAConstructionOfItsOwn()
        {
            var setup = new Setup();
            var above = setup.Place(ModuleKind.Platform, BuildingFixture.OnSphere(45));
            Vector3 up = BuildingFixture.OnSphere(45).normalized;
            Assert.AreEqual(above.Address.Site, ModuleRules.FindSite(setup.Sites, setup.Modules, up * (Radius - 16)), "four storeys below: the same house");
            var deep = setup.Check(ModuleKind.Floor, up * (Radius - 100));
            Assert.IsTrue(deep.Valid, deep.Reason);
            Assert.IsTrue(deep.FoundsSite);
            Assert.Less(Vector3.Distance(up * (Radius - 100), deep.Position), .01f, "where it was aimed, not under the platform");
            Assert.AreEqual(above.Address.Site, ModuleRules.FindSite(setup.Sites, setup.Modules, up * (Radius - 100), above.Address.Site),
                "the construction aimed at wins");
        }

        // ------------------------------------------------------------------ sites

        [Test]
        public void FramesOverlapEverythingAndGroundSitesIgnoreThem()
        {
            var sites = BuildingFixture.Sites();
            Vector3 near = BuildingFixture.OnSphere(20), beside = BuildingFixture.OnSphere(30);
            Assert.AreEqual(SiteFounding.Inside, sites.Plan(near, Vector3.forward, out _));
            Assert.AreEqual(SiteFounding.Founded, sites.Found(near, Vector3.forward, SiteKind.Frame, out var a), "inside site 0");
            Assert.AreEqual(SiteFounding.Founded, sites.Found(beside, Vector3.forward, SiteKind.Frame, out var b), "inside another frame");
            Assert.AreEqual(new[] { 1, 2 }, new[] { a.Id, b.Id });
            Assert.AreEqual(beside, b.Origin);
            Assert.AreEqual(1, sites.CountOf(SiteKind.Ground));
            Assert.AreEqual(2, sites.CountOf(SiteKind.Frame));

            // Each kind is asked for on its own.
            Assert.AreEqual(0, sites.Find(near));
            Assert.AreEqual(1, sites.Find(near, SiteKind.Frame));
            Assert.AreEqual(2, sites.Find(BuildingFixture.OnSphere(33), SiteKind.Frame));
            Assert.AreEqual(-1, sites.Find(BuildingFixture.OnSphere(-60), SiteKind.Frame));

            // A ground site is founded as if the frames were not there.
            var plain = BuildingFixture.Sites();
            Vector3 origin = BuildingFixture.OnSphere(200), pushed = BuildingFixture.OnSphere(100);
            Assert.AreEqual(SiteFounding.Founded, sites.Found(BuildingFixture.OnSphere(190), Vector3.right, SiteKind.Frame, out _));
            Assert.AreEqual(SiteFounding.Founded, plain.Plan(origin, Vector3.forward, out var expected));
            Assert.AreEqual(SiteFounding.Founded, sites.Plan(origin, Vector3.forward, out var founded));
            Assert.AreEqual(expected.Origin, founded.Origin);
            Assert.AreEqual(expected.Tangent, founded.Tangent);
            var ground = new SphereGround();
            BuildCheck Buffer(BuildSites on) => BuildRules.Check(BuildingFixture.Query(BuildingKind.Buffer, pushed, 0), new BuildingLedger(), on,
                BuildingFixture.Wallet(16, 1000000), BuildingFixture.World(ground), BuildingFixture.Evaluator(ground));
            Assert.IsTrue(Buffer(plain).FoundsSite, "precondition: pushed out until it touches site 0");
            Assert.AreEqual(Buffer(plain).Site.Origin, Buffer(sites).Site.Origin);
            Assert.IsFalse(Buffer(sites).Site.IsFrame);
        }

        [Test]
        public void EachKindHasItsOwnLimit()
        {
            var sites = BuildingFixture.Sites();
            for (int i = 0; i < BuildSites.MaxFrames; i++)
                Assert.AreEqual(SiteFounding.Founded, sites.Found(BuildingFixture.OnSphere(i), Vector3.forward, SiteKind.Frame, out _));
            Assert.AreEqual(SiteFounding.Limit, sites.Found(BuildingFixture.OnSphere(5), Vector3.forward, SiteKind.Frame, out _));
            Assert.AreEqual(SiteFounding.Founded, sites.Found(Vector3.right * Radius, Vector3.forward, out _), "ground sites count on their own");
            Assert.IsTrue(BuildSites.Validate(sites.Capture(), Radius, out string error), error);

            var check = ModuleRules.Check(new ModuleQuery { Kind = ModuleKind.Floor, Aim = Vector3.left * Radius }, new ModuleLedger(),
                new BuildingLedger(), sites, BuildingFixture.Wallet(16, 1000), new ModuleWorld { CompletedContracts = 16 });
            Assert.AreEqual("place.limit", check.Reason);
            Assert.AreEqual(BuildSites.MaxFrames, check.Argument);
        }

        [Test]
        public void TheKindSurvivesSaveAndNetworkAndBrokenKindsAreRefused()
        {
            var sites = BuildingFixture.Sites();
            Assert.AreEqual(SiteFounding.Founded, sites.Found(BuildingFixture.OnSphere(45), Vector3.forward, SiteKind.Frame, out var frame));
            var state = new ExpeditionSnapshot { sites = sites.Capture() };
            var wire = JsonUtility.FromJson<ExpeditionSnapshot>(JsonUtility.ToJson(state));
            Assert.AreEqual(0, wire.sites[0].kind);
            Assert.AreEqual(1, wire.sites[1].kind);
            var restored = new BuildSites(Radius);
            restored.Restore(wire.sites, 5);
            Assert.AreEqual(5, restored.NextId);
            Assert.IsTrue(restored.TryGet(frame.Id, out var copy));
            Assert.AreEqual(SiteKind.Frame, copy.Kind);
            Assert.AreEqual(frame.Origin, copy.Origin);
            Assert.AreEqual(frame.Tangent, copy.Tangent);
            Assert.AreEqual(frame.Radius, copy.Radius);

            // The same two circles as ground sites would overlap, a frame is never site 0, and other kinds do not exist.
            wire.sites[1].kind = 0;
            Assert.IsFalse(BuildSites.Validate(wire.sites, Radius, out _), "overlapping ground sites");
            wire.sites[1].kind = 2;
            Assert.IsFalse(BuildSites.Validate(wire.sites, Radius, out _), "unknown kind");
            wire.sites[1].kind = 1;
            Assert.IsTrue(BuildSites.Validate(wire.sites, Radius, out string error), error);
            wire.sites[0].kind = 1;
            Assert.IsFalse(BuildSites.Validate(wire.sites, Radius, out _), "site 0 is the ground at the cannon");
        }

        // ------------------------------------------------------------------ older saves

        [Test]
        public void AConstructionOfAnOlderSaveKeepsItsPosesAndGrowsInItsGroundSite()
        {
            var program = TestFreight.Act1();
            var state = new ExpeditionSnapshot
            {
                version = 18, host = new MinerSnapshot(), guest = new MinerSnapshot(), freight = new EarthFreight(program).Capture()
            };
            state.Upgrade(program);
            var old = new ModuleLedger();
            old.Add(ModuleKind.Floor, new ModuleAddress(0, new Vector2Int(10, 10), 0, 1));
            old.Add(ModuleKind.Wall, new ModuleAddress(0, new Vector2Int(10, 12), 0, 1, 2));
            old.Add(ModuleKind.Stairs, new ModuleAddress(0, new Vector2Int(12, 10), 1, 1));
            state.version = 34;
            state.sites = BuildingFixture.Sites().Capture();
            state.nextSite = 1;
            state.modules = old.Capture();
            state.nextModule = old.NextId;
            // A file of version 34 knows no kind.
            string json = JsonUtility.ToJson(state).Replace(",\"kind\":0}", "}");
            var loaded = JsonUtility.FromJson<ExpeditionSnapshot>(json);
            loaded.Upgrade(program);
            Assert.AreEqual(ExpeditionSnapshot.CurrentVersion, loaded.version);
            Assert.AreEqual(0, loaded.sites[0].kind);
            Assert.DoesNotThrow(() => loaded.ValidateBuildState(Radius, program, true));

            var setup = new Setup();
            var before = setup.Site(0);
            setup.Sites.Restore(loaded.sites, loaded.nextSite);
            setup.Modules.Restore(loaded.modules, loaded.nextModule);
            CollectionAssert.AreEqual(old.Capture(), setup.Modules.Capture());
            foreach (var module in old.All)
            {
                ModuleRules.Pose(before, module.Address, module.Entry, out Vector3 position, out Quaternion rotation);
                setup.PoseOf(setup.Modules.Find(module.Id), out Vector3 now, out Quaternion turned);
                Assert.IsTrue(position.Equals(now) && rotation.Equals(turned), $"{module}: bit-identical");
            }

            // Next to it: the old frame. Out of its reach: a frame of its own, level again.
            var site0 = setup.Site(0);
            var beside = setup.Check(ModuleKind.Floor, SurfaceGrid.PointOnPlane(site0, new Vector2(18.5f, 22), 1), 1);
            Assert.IsTrue(beside.Valid, beside.Reason);
            Assert.AreEqual(new ModuleAddress(0, new Vector2Int(8, 10), 0, 1), beside.Address);
            Vector2 edge = new Vector2(20, 22);
            Assert.AreEqual(0, setup.Check(ModuleKind.Floor, SurfaceGrid.PointOnPlane(site0, edge + Vector2.left * (ModuleRules.JoinReach - .5f)), 1).Site);
            var away = setup.Check(ModuleKind.Floor, SurfaceGrid.PointOnPlane(site0, edge + Vector2.left * (ModuleRules.JoinReach + .5f)), 1);
            Assert.IsTrue(away.FoundsSite, away.Reason);
            Assert.IsTrue(away.SiteGrid.IsFrame);
        }

        // ------------------------------------------------------------------ buildings

        [Test]
        public void ABuildingOnADeckTakesItsFrameAndOneOnTheGroundNever()
        {
            var setup = new Setup();
            var deck = setup.Place(ModuleKind.Platform, BuildingFixture.OnSphere(45), 3);
            var frame = setup.Site(deck.Address.Site);
            Vector2 front = SurfaceGrid.FrontPlane(new GridAddress(frame.Id, new Vector2Int(-1, -1), 0), BuildingCatalog.Get(BuildingKind.Buffer).Cells);
            var above = setup.Place(BuildingFixture.Query(BuildingKind.Buffer, SurfaceGrid.PointOnPlane(frame, front, 3), 0));
            Assert.IsTrue(above.OnDeck);
            Assert.AreEqual(new GridAddress(frame.Id, new Vector2Int(-1, -1), 0), above.Address);
            Assert.IsTrue(BuildRules.TryPose(above, setup.Sites, Matrix4x4.identity, out var pose));
            Assert.Less(Vector3.Angle(pose.rotation * Vector3.up, frame.Up), .01f, "upright on the deck");
            Assert.Less(Vector3.Angle(pose.rotation * Vector3.up, pose.position), .5f, "and level");

            // The ground beside the deck lies in the circle of the frame, but the building goes to the grid of the base.
            Vector3 aim = BuildingFixture.OnGround(frame, new Vector2(0, 14));
            Assert.IsTrue(SurfaceGrid.Contains(frame, aim), "precondition");
            var ground = setup.Place(BuildingFixture.Query(BuildingKind.Buffer, aim, 0));
            Assert.IsFalse(ground.OnDeck);
            Assert.AreEqual(0, ground.Address.Site);

            // Outside every ground site it founds one, also inside a frame.
            var far = setup.Place(ModuleKind.Platform, BuildingFixture.OnSphere(200), 3);
            var check = setup.Check(BuildingFixture.Query(BuildingKind.Buffer,
                BuildingFixture.OnGround(setup.Site(far.Address.Site), new Vector2(0, 14)), 0));
            Assert.IsTrue(check.Valid, check.Reason);
            Assert.IsTrue(check.FoundsSite);
            Assert.IsFalse(check.Site.IsFrame);

            // The frame stays while anything stands in it, and goes with the last.
            Assert.IsTrue(ModuleRules.Remove(deck.Id, setup.Modules, setup.Buildings, setup.Sites, null, setup.Wallet, out _, out _, out _));
            Assert.IsTrue(setup.Sites.Has(frame.Id));
            Assert.IsTrue(BuildRules.Remove(above.Id, setup.Buildings, setup.Sites, setup.Wallet, null, out _, out _, setup.Modules));
            Assert.IsFalse(setup.Sites.Has(frame.Id));
        }

        // ------------------------------------------------------------------ nothing cuts into anything

        [Test]
        public void APartThroughABuildingOfAnotherSiteIsRefusedAndTheOtherWayRound()
        {
            var setup = new Setup();
            var query = BuildingFixture.At(setup.Sites, BuildingKind.Buffer, 0, new Vector2Int(14, 4), 0);
            var building = setup.Place(query);
            Vector3 middle = BuildingFixture.OnGround(setup.Site(0), new Vector2(30, 10));
            foreach (var kind in new[] { ModuleKind.Floor, ModuleKind.Platform, ModuleKind.Wall })
            {
                var through = setup.Check(kind, middle, 1);
                Assert.IsTrue(through.SiteGrid.IsFrame);
                Assert.AreEqual("place.blocked", through.Reason, kind.ToString());
                Assert.IsFalse(ModuleRules.Place(through, kind, setup.Modules, setup.Sites, setup.Wallet, out _));
            }
            Assert.IsTrue(setup.Check(ModuleKind.Floor, middle, 6).Valid, "a deck above its roof");
            Assert.IsTrue(setup.Check(ModuleKind.Platform, BuildingFixture.OnGround(setup.Site(0), new Vector2(16, 10)), 1).Valid, "beside it");

            // The other way round: the plate stands first.
            Assert.IsTrue(BuildRules.Remove(building.Id, setup.Buildings, setup.Sites, setup.Wallet, null, out _, out _, setup.Modules));
            var plate = setup.Place(ModuleKind.Floor, middle, 2);
            Assert.AreEqual("place.blocked", setup.Check(query).Reason);
            Assert.IsTrue(ModuleRules.Remove(plate.Id, setup.Modules, setup.Buildings, setup.Sites, null, setup.Wallet, out _, out _, out _));
            Assert.IsTrue(setup.Check(query).Valid);
        }

        [Test]
        public void APartThroughAPartOfAnotherFrameIsRefused()
        {
            var setup = new Setup();
            var first = setup.Place(ModuleKind.Floor, BuildingFixture.OnSphere(45));
            // A second construction whose frame starts 1 m further on; its own plate stands off to the side.
            Assert.AreEqual(SiteFounding.Founded, setup.Sites.Found(BuildingFixture.OnSphere(46), Vector3.forward, SiteKind.Frame, out var second));
            setup.Modules.Add(ModuleKind.Floor, new ModuleAddress(second.Id, new Vector2Int(6, 0), 0, 0));
            ModuleQuery Over(int level) => new ModuleQuery
            {
                Kind = ModuleKind.Floor, Aim = SurfaceGrid.PointOnPlane(second, new Vector2(2, 2), level), Level = level, HasSite = true, Site = second.Id
            };
            var through = setup.Check(Over(0));
            Assert.AreEqual(second.Id, through.Site);
            Assert.AreNotEqual(first.Address.Site, through.Site);
            Assert.AreEqual("place.blocked", through.Reason);
            var above = setup.Check(Over(4));
            Assert.IsTrue(above.Valid, above.Reason);

            // Something got in between check and booking: refused, nothing booked.
            setup.Modules.Add(ModuleKind.Floor, new ModuleAddress(first.Address.Site, first.Address.Cell, 0, 4));
            long credits = setup.Wallet.Credits;
            Assert.IsFalse(ModuleRules.Place(above, ModuleKind.Floor, setup.Modules, setup.Sites, setup.Wallet, out _));
            Assert.AreEqual(credits, setup.Wallet.Credits);
        }

        [Test]
        public void BoxesThatOnlyTouchDoNotOverlap()
        {
            var site = new BuildSite(0, Vector3.up * Radius, Vector3.forward);
            var box = FrameBoxes.Upright(site, 0, 0, 4, 4, 0, 4);
            Assert.IsTrue(FrameBoxes.Overlap(box, box));
            Assert.IsFalse(FrameBoxes.Overlap(box, FrameBoxes.Upright(site, 4, 0, 8, 4, 0, 4)), "side by side");
            Assert.IsFalse(FrameBoxes.Overlap(box, FrameBoxes.Upright(site, 0, 0, 4, 4, 4, 8)), "on top");
            Assert.IsTrue(FrameBoxes.Overlap(box, FrameBoxes.Upright(site, 3.8, 0, 8, 4, 0, 4)));
            // Turned by 45° around the same up: the corner reaches 2.83 m from its middle, not 4.
            var turned = new BuildSite(1, Vector3.up * Radius, new Vector3(1, 0, 1).normalized, SiteKind.Frame);
            Vector2 At(float x, float z) => SurfaceGrid.PlanePoint(turned, new Vector3(x, Radius, z));
            Vector2 clear = At(7, 2), cutting = At(6.6f, 2);
            Assert.IsFalse(FrameBoxes.Overlap(box, FrameBoxes.Upright(turned, clear.x - 2, clear.y - 2, clear.x + 2, clear.y + 2, 0, 4)));
            Assert.IsTrue(FrameBoxes.Overlap(box, FrameBoxes.Upright(turned, cutting.x - 2, cutting.y - 2, cutting.x + 2, cutting.y + 2, 0, 4)));
        }
    }
}
