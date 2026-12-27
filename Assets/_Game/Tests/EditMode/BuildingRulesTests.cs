using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Buildings;
using PlanetHarvest.Construction;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Progression;
using UnityEngine;
using Gate = PlanetHarvest.Progression.StageGate;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Artificial sphere ground for the building tests: solid below <see cref="Surface"/> (radius per point; NaN = no
    /// ground in that column). Rays find the first entry into solid from outside, like the colliders.
    /// </summary>
    internal sealed class SphereGround : IPlacementGround
    {
        public float Radius = BuildingFixture.PlanetRadius;
        public Func<Vector3, float> Surface;

        private bool Solid(Vector3 p)
        {
            float surface = Surface != null ? Surface(p) : Radius;
            return !float.IsNaN(surface) && p.magnitude < surface;
        }

        public bool Cast(Vector3 origin, Vector3 direction, float distance, out float hitDistance, out Vector3 normal)
        {
            hitDistance = 0;
            normal = Vector3.zero;
            if (!(distance > 0) || direction.sqrMagnitude < 1e-12f) return false;
            direction.Normalize();
            const float step = .05f;
            bool previous = Solid(origin);
            float last = 0;
            for (float t = step; ; t += step)
            {
                if (t > distance) t = distance;
                bool solid = Solid(origin + direction * t);
                if (solid && !previous)
                {
                    float lo = last, hi = t;
                    for (int i = 0; i < 24; i++)
                    {
                        float mid = (lo + hi) * .5f;
                        if (Solid(origin + direction * mid)) hi = mid;
                        else lo = mid;
                    }
                    hitDistance = hi;
                    normal = (origin + direction * hi).normalized;
                    return true;
                }
                previous = solid;
                last = t;
                if (t >= distance) return false;
            }
        }
    }

    /// <summary>Shared world of the building tests: a 340 m sphere, site 0 at the north pole, a 16-contract program.</summary>
    internal static class BuildingFixture
    {
        public const float PlanetRadius = 340;
        public const long Unit = HarvestInventory.CubicMetre;

        public static FreightProgram Program()
        {
            var contracts = new ContractSpec[16];
            for (int i = 0; i < contracts.Length; i++)
                contracts[i] = new ContractSpec("c" + i, "Auftrag " + i, "Akt 1", 0, new MaterialRequirement(MaterialId.Soil, 1));
            return new FreightProgram(new[]
            {
                new MaterialSpec(MaterialId.Soil, "Erde", 1500, 1, 20, ContainerKind.PressTub, Color.white),
                new MaterialSpec(MaterialId.Stone, "Stein", 2600, 2.5f, 12, ContainerKind.Barrel, Color.white),
                new MaterialSpec(MaterialId.IronOre, "Eisenerz", 5000, 11.25f, 4, ContainerKind.MagneticBin, Color.white),
                new MaterialSpec(MaterialId.CopperOre, "Kupfererz", 4200, 12, 5, ContainerKind.OreHopper, Color.white)
            }, contracts);
        }

        /// <summary>Freight with <paramref name="contracts"/> completed contracts and <paramref name="credits"/>.</summary>
        public static EarthFreight Wallet(int contracts, long credits, FreightProgram program = null)
        {
            var freight = new EarthFreight(program ?? Program());
            var state = freight.Capture();
            state.deliveredByMaterial[(int)MaterialId.Soil] = contracts * Unit;
            state.stage = state.rewardedContracts = contracts;
            state.credits = credits;
            freight.Restore(state);
            Assert.AreEqual(contracts, freight.CompletedContracts);
            Assert.AreEqual(credits, freight.Credits);
            return freight;
        }

        public static BuildSites Sites()
        {
            var sites = new BuildSites(PlanetRadius);
            Assert.IsTrue(sites.Reset(Vector3.up * PlanetRadius, Vector3.forward));
            return sites;
        }

        public static BuildSite Site(BuildSites sites, int id = 0)
        {
            Assert.IsTrue(sites.TryGet(id, out var site));
            return site;
        }

        public static BuildWorld World(IPlacementGround ground) =>
            new BuildWorld { PlanetToWorld = Matrix4x4.identity, Ground = ground };

        public static Func<PlacementRequest, PlacementResult> Evaluator(IPlacementGround ground) =>
            request => PlacementService.Evaluate(request, ground);

        /// <summary>Where the vertical line through plane coordinates of a site meets the sphere.</summary>
        public static Vector3 OnGround(in BuildSite site, Vector2 plane, float radius = PlanetRadius)
        {
            Vector3 origin = SurfaceGrid.PointOnPlane(site, plane, 30);
            Vector3 direction = -site.Up;
            double ox = origin.x, oy = origin.y, oz = origin.z, dx = direction.x, dy = direction.y, dz = direction.z;
            double b = ox * dx + oy * dy + oz * dz, c = ox * ox + oy * oy + oz * oz - (double)radius * radius;
            double t = -b - Math.Sqrt(b * b - c);
            return new Vector3((float)(ox + dx * t), (float)(oy + dy * t), (float)(oz + dz * t));
        }

        /// <summary>Aimed point that snaps to <paramref name="address"/>: the ground under its front-edge middle.</summary>
        public static Vector3 AimFor(in BuildSite site, GridAddress address, BuildingKind kind) =>
            OnGround(site, SurfaceGrid.FrontPlane(address, BuildingCatalog.Get(kind).Cells));

        /// <summary>Point on the sphere at a plane distance towards +x from the north pole.</summary>
        public static Vector3 OnSphere(float planeDistance, float z = 0)
        {
            float y = Mathf.Sqrt(PlanetRadius * PlanetRadius - planeDistance * planeDistance - z * z);
            return new Vector3(planeDistance, y, z);
        }

        public static BuildQuery Query(BuildingKind kind, Vector3 aim, int turns) =>
            new BuildQuery { Kind = kind, Aim = aim, Turns = turns, Direction = Vector3.forward };

        /// <summary>Query that snaps exactly to an address of an existing site.</summary>
        public static BuildQuery At(BuildSites sites, BuildingKind kind, int site, Vector2Int cell, int turns)
        {
            var address = new GridAddress(site, cell, turns);
            return Query(kind, AimFor(Site(sites, site), address, kind), turns);
        }
    }

    /// <summary>Build rules of the grid buildings (plan §3, §4): reasons, booking, moving, removing, sites, layout A.</summary>
    public class BuildingRulesTests
    {
        private const long Unit = BuildingFixture.Unit;

        private sealed class Setup
        {
            public readonly SphereGround Ground = new SphereGround();
            public readonly BuildSites Sites = BuildingFixture.Sites();
            public readonly BuildingLedger Ledger = new BuildingLedger();
            public readonly Func<PlacementRequest, PlacementResult> Evaluate;
            public EarthFreight Wallet;

            public Setup(int contracts = 16, long credits = 1000000)
            {
                Evaluate = BuildingFixture.Evaluator(Ground);
                Wallet = BuildingFixture.Wallet(contracts, credits);
            }

            public BuildWorld World => BuildingFixture.World(Ground);

            public BuildCheck Check(in BuildQuery query) => BuildRules.Check(query, Ledger, Sites, Wallet, World, Evaluate);

            public int Place(in BuildQuery query)
            {
                int id = BuildRules.Place(query, Ledger, Sites, Wallet, World, Evaluate, Ground, out var check);
                Assert.Greater(id, 0, $"{query.Kind}: {check.Reason}");
                return id;
            }

            public int PlaceAt(BuildingKind kind, Vector2Int cell, int turns, int site = 0) =>
                Place(BuildingFixture.At(Sites, kind, site, cell, turns));

            public BuildCheck CheckAt(BuildingKind kind, Vector2Int cell, int turns, int site = 0) =>
                Check(BuildingFixture.At(Sites, kind, site, cell, turns));
        }

        [Test]
        public void CheckNamesTheRightReasonForEveryRejection()
        {
            // Unlock (with the real contract count) comes before the credits.
            var locked = new Setup(1, 0).CheckAt(BuildingKind.Workshop, new Vector2Int(2, 2), 0);
            Assert.AreEqual("place.lockedAfter", locked.Reason);
            Assert.AreEqual(Gate.Workshop, locked.Argument);

            var poor = new Setup(Gate.RobotWorks, 100).CheckAt(BuildingKind.Buffer, new Vector2Int(2, 2), 0);
            Assert.IsFalse(poor.Valid);
            Assert.AreEqual("place.credits", poor.Reason, "credits already in the preview");
            Assert.AreEqual(250, poor.Argument);
            Assert.IsTrue(poor.HasPose, "the ghost still has its pose");
            Assert.AreEqual(new GridAddress(0, new Vector2Int(2, 2), 0), poor.Address);

            // Before the great ebb: one field teleporter (the second comes with it).
            var setup = new Setup(Gate.GreatEbb - 1, 1000000);
            setup.PlaceAt(BuildingKind.Teleporter, new Vector2Int(-6, 6), 0);
            var limit = setup.CheckAt(BuildingKind.Teleporter, new Vector2Int(6, 6), 0);
            Assert.AreEqual("place.limit", limit.Reason);
            Assert.AreEqual(1, limit.Argument);

            // Inside site 0 but the footprint grows over its rim (64 m).
            var site = BuildingFixture.Site(setup.Sites);
            var edge = setup.Check(BuildingFixture.Query(BuildingKind.Workshop, BuildingFixture.OnGround(site, new Vector2(60, 0)), 3));
            Assert.AreEqual("place.siteEdge", edge.Reason);
            Assert.IsFalse(edge.FoundsSite);

            setup.PlaceAt(BuildingKind.Buffer, new Vector2Int(-10, -10), 0);
            Assert.AreEqual("place.blocked", setup.CheckAt(BuildingKind.Buffer, new Vector2Int(-10, -10), 0).Reason);

            var expected = BuildingFixture.At(setup.Sites, BuildingKind.Survey, 0, new Vector2Int(4, -12), 0);
            expected.HasExpected = true;
            expected.Expected = new GridAddress(0, new Vector2Int(5, -12), 0);
            Assert.AreEqual("place.gridChanged", setup.Check(expected).Reason);

            // A hole column: the ground line finds nothing.
            Vector3 hole = BuildingFixture.OnGround(site, new Vector2(-30, 30));
            setup.Ground.Surface = p => Vector3.Angle(p, hole) < 2 ? float.NaN : BuildingFixture.PlanetRadius;
            var noGround = setup.Check(BuildingFixture.Query(BuildingKind.Survey, hole, 0));
            Assert.AreEqual("place.noGround", noGround.Reason);
            Assert.IsTrue(noGround.HasPose, "floating ghost");
            setup.Ground.Surface = null;

            // The evaluator's own reason (scene: zones, overlap) comes through with its pose.
            var zone = BuildRules.Check(BuildingFixture.At(setup.Sites, BuildingKind.Survey, 0, new Vector2Int(8, 8), 0), setup.Ledger,
                setup.Sites, setup.Wallet, setup.World, r =>
                {
                    var result = PlacementService.Evaluate(r, setup.Ground);
                    return result.Valid ? result.Reject("place.protected") : result;
                });
            Assert.AreEqual("place.protected", zone.Reason);
            Assert.IsTrue(zone.HasPose);

            var unknown = setup.Check(new BuildQuery { Kind = (BuildingKind)99, Aim = Vector3.up * BuildingFixture.PlanetRadius });
            Assert.AreEqual("place.invalid", unknown.Reason);
        }

        [Test]
        public void CatalogRulesCoverDepotNeedsAndLimitsOfDevices()
        {
            Assert.IsTrue(BuildingCatalog.TryGet("sweeper", out var sweeper));
            Assert.AreEqual("place.lockedAfter", BuildRules.CatalogProblem(sweeper, 0, Gate.RobotWorks - 1, 100000, 0, -1, out object argument));
            Assert.AreEqual(Gate.RobotWorks, argument);
            Assert.AreEqual("place.needsDepot", BuildRules.CatalogProblem(sweeper, 0, Gate.RobotWorks, 100000, 0, -1, out _),
                "no depot: the limit 0 is reported as the missing depot");
            Assert.IsNull(BuildRules.CatalogProblem(sweeper, 0, Gate.RobotWorks, 100000, 0, 0, out _));
            Assert.AreEqual("place.limit", BuildRules.CatalogProblem(sweeper, 0, Gate.RobotWorks, 100000, 2, 0, out argument));
            Assert.AreEqual(2, argument);
            Assert.AreEqual("place.credits", BuildRules.CatalogProblem(sweeper, 0, Gate.RobotWorks, 599, 0, 0, out argument));
            Assert.AreEqual(600, argument);
            Assert.IsTrue(BuildingCatalog.TryGet("elevatorBase", out var elevator));
            Assert.AreEqual("place.invalid", BuildRules.CatalogProblem(elevator, 0, 16, 100000, 0, -1, out _));
        }

        [Test]
        public void PreviewAndPlaceComeToTheSameResultAndBookOnce()
        {
            var setup = new Setup(Gate.RobotWorks, 1000);
            var site = BuildingFixture.Site(setup.Sites);
            var query = BuildingFixture.Query(BuildingKind.Buffer, BuildingFixture.OnGround(site, new Vector2(10.6f, 21.3f)), 1);
            var preview = setup.Check(query);
            Assert.IsTrue(preview.Valid, preview.Reason);
            Assert.AreEqual(250, preview.Price);
            int id = BuildRules.Place(query, setup.Ledger, setup.Sites, setup.Wallet, setup.World, setup.Evaluate, setup.Ground, out var placed);
            Assert.Greater(id, 0);
            Assert.AreEqual(preview.Address, placed.Address);
            Assert.AreEqual(preview.Foot, placed.Foot);
            Assert.AreEqual(preview.Pose.position, placed.Pose.position);
            Assert.AreEqual(750, setup.Wallet.Credits, "booked exactly once");
            var building = setup.Ledger.Find(id);
            Assert.AreEqual(BuildingKind.Buffer, building.Kind);
            Assert.AreEqual(preview.Address, building.Address);
            Assert.AreEqual(preview.Foot, building.Foot);
            Assert.IsTrue(BuildRules.TryPose(building, setup.Sites, Matrix4x4.identity, out var pose));
            Assert.AreEqual(preview.Pose.position, pose.position, "the pose is recomputed bit for bit");
            Assert.AreEqual(0f, Quaternion.Angle(preview.Pose.rotation, pose.rotation), 1e-3f);
            Assert.AreNotEqual(0UL, building.Baseline, "support baseline stored");
            Assert.AreEqual(SupportState.Carries, BuildRules.Support(id, setup.Ledger, setup.Sites, Matrix4x4.identity, setup.Ground, out float share));
            Assert.AreEqual(1f, share);
            // The same request again: the cells are taken now.
            Assert.AreEqual("place.blocked", setup.Check(query).Reason);
            Assert.AreEqual(0, BuildRules.Place(query, setup.Ledger, setup.Sites, setup.Wallet, setup.World, setup.Evaluate, setup.Ground, out _));
            Assert.AreEqual(750, setup.Wallet.Credits, "a refused build books nothing");
        }

        [Test]
        public void TwoBuildingsOnOneCellTheSecondIsBlocked()
        {
            var setup = new Setup();
            setup.PlaceAt(BuildingKind.Depot, new Vector2Int(0, 0), 0);
            // 3×3 depot covers (0..2, 0..2); a 2×2 survey with its corner on (2, 2) overlaps one cell.
            Assert.AreEqual("place.blocked", setup.CheckAt(BuildingKind.Survey, new Vector2Int(2, 2), 0).Reason);
            Assert.IsTrue(setup.CheckAt(BuildingKind.Survey, new Vector2Int(3, 0), 0).Valid, "directly adjacent is fine");
        }

        [Test]
        public void ABlockedWorkshopExitIsRefused()
        {
            var setup = new Setup();
            // Workshop hall at (12, -4), turned to face south (turns 2): cells x 12..18, y -4..1, apron x 19..21, y -4..1.
            setup.PlaceAt(BuildingKind.Survey, new Vector2Int(20, -2), 0);
            var check = setup.CheckAt(BuildingKind.Workshop, new Vector2Int(12, -4), 2);
            Assert.AreEqual("place.exitBlocked", check.Reason);
            Assert.AreEqual(new RectInt(19, -4, 3, 6), BuildingCatalog.ReservedCells(BuildingKind.Workshop, check.Address));
            Assert.AreEqual(new RectInt(19, -4, WorkshopLayout.ExitDepth, WorkshopLayout.ExitWidth), WorkshopLayout.Exit(check.Address));
            // The other way round: a building in a standing workshop's exit is blocked.
            var other = new Setup();
            other.PlaceAt(BuildingKind.Workshop, new Vector2Int(12, -4), 2);
            Assert.AreEqual("place.blocked", other.CheckAt(BuildingKind.Survey, new Vector2Int(20, -2), 0).Reason);
            Assert.AreEqual("place.blocked", other.CheckAt(BuildingKind.Survey, new Vector2Int(17, -2), 0).Reason, "inside the hall");
            Assert.IsTrue(other.CheckAt(BuildingKind.Survey, new Vector2Int(22, -2), 0).Valid, "next to the exit");
        }

        [Test]
        public void RemovingABufferWithThreeHundredCubicMetresMovesEverythingAndRefundsAll()
        {
            var setup = new Setup(Gate.RobotWorks, 1000);
            int id = setup.PlaceAt(BuildingKind.Buffer, new Vector2Int(4, 4), 0);
            var content = setup.Ledger.Find(id).Content;
            Assert.IsTrue(content.TryAdd(MaterialId.Stone, 250 * Unit));
            Assert.IsTrue(content.TryAdd(MaterialId.IronOre, 50 * Unit));
            Assert.AreEqual(750, setup.Wallet.Credits);

            var small = new HarvestInventory(100 * Unit);
            Assert.IsFalse(BuildRules.Remove(id, setup.Ledger, setup.Sites, setup.Wallet, small, out _, out string reason));
            Assert.AreEqual("building.catchFull", reason);
            Assert.AreEqual(0, small.Amount, "all or nothing");
            Assert.AreEqual(300 * Unit, content.Amount);
            Assert.AreEqual(750, setup.Wallet.Credits);

            var catcher = new HarvestInventory(1000 * Unit);
            Assert.IsTrue(BuildRules.Remove(id, setup.Ledger, setup.Sites, setup.Wallet, catcher, out int refund, out _));
            Assert.AreEqual(250 * Unit, catcher.AmountOf(MaterialId.Stone));
            Assert.AreEqual(50 * Unit, catcher.AmountOf(MaterialId.IronOre));
            Assert.AreEqual(250, refund);
            Assert.AreEqual(1000, setup.Wallet.Credits, "100 % of the invested credits");
            Assert.AreEqual(0, setup.Ledger.Count);
            Assert.AreEqual(1, setup.Sites.Count, "site 0 stays");
            Assert.IsTrue(setup.Sites.Has(0));
        }

        [Test]
        public void RemovingIntoTheBackpackLeavesTheRestInASalvageCapsule()
        {
            // Plan T03: 300 m³ in the buffer, a 24 m³ backpack: 24 m³ in the pack, 276 m³ in a capsule, refund 100 %.
            var setup = new Setup(Gate.RobotWorks, 1000);
            int id = setup.PlaceAt(BuildingKind.Buffer, new Vector2Int(4, 4), 0);
            Assert.IsTrue(setup.Ledger.Find(id).Content.TryAdd(MaterialId.Stone, 300 * Unit));
            var pack = new HarvestInventory(24 * Unit);
            var capsules = new SalvageCapsules();
            Vector3 foot = BuildingFixture.OnGround(BuildingFixture.Site(setup.Sites), new Vector2(10, 10));
            Assert.IsTrue(BuildRules.Remove(id, setup.Ledger, setup.Sites, setup.Wallet, pack, capsules, foot, out int refund, out _));
            Assert.AreEqual(24 * Unit, pack.AmountOf(MaterialId.Stone));
            Assert.AreEqual(276 * Unit, capsules.Holding(MaterialId.Stone));
            Assert.AreEqual(1, capsules.Count);
            Assert.AreEqual(250, refund);
            Assert.AreEqual(1000, setup.Wallet.Credits);
        }

        /// <summary>Every building stage licensed (the licences have their own tests, UpgradeLicensesTests).</summary>
        private static UpgradeLicenses Licensed()
        {
            var licenses = new UpgradeLicenses();
            licenses.GrantAll();
            return licenses;
        }

        [Test]
        public void MovingKeepsContentAndLevelAndFreesTheOldCells()
        {
            var setup = new Setup(Gate.OpenPit, 10000);
            int id = setup.PlaceAt(BuildingKind.Buffer, new Vector2Int(4, 4), 0);
            Assert.IsTrue(BuildRules.Upgrade(id, setup.Ledger, Licensed(), setup.Wallet, out string reason, out _), reason);
            var building = setup.Ledger.Find(id);
            Assert.IsTrue(building.Content.TryAdd(MaterialId.Stone, 300 * Unit));
            long credits = setup.Wallet.Credits;
            setup.Ledger.SetMoving(id, true);
            Assert.IsTrue(building.Paused, "out of operation while moving");

            // One cell further: overlaps its own old cells, which do not count.
            var near = BuildingFixture.At(setup.Sites, BuildingKind.Buffer, 0, new Vector2Int(5, 4), 0);
            Assert.IsTrue(BuildRules.Move(id, near, setup.Ledger, setup.Sites, setup.World, setup.Evaluate, setup.Ground, out var check), check.Reason);
            Assert.AreEqual(new GridAddress(0, new Vector2Int(5, 4), 0), building.Address);
            Assert.IsFalse(building.Moving);

            var far = BuildingFixture.At(setup.Sites, BuildingKind.Buffer, 0, new Vector2Int(-12, 9), 1);
            Assert.IsTrue(BuildRules.Move(id, far, setup.Ledger, setup.Sites, setup.World, setup.Evaluate, setup.Ground, out check), check.Reason);
            Assert.AreSame(building, setup.Ledger.Find(id));
            Assert.AreEqual(1, building.Level);
            Assert.AreEqual(300 * Unit, building.Content.AmountOf(MaterialId.Stone));
            Assert.AreEqual(1600 * Unit, building.Content.Capacity);
            Assert.AreEqual(credits, setup.Wallet.Credits, "moving is free");
            Assert.AreEqual(1, setup.Ledger.Count);
            Assert.IsTrue(setup.CheckAt(BuildingKind.Buffer, new Vector2Int(4, 4), 0).Valid, "the old cells are free");

            int other = setup.PlaceAt(BuildingKind.Survey, new Vector2Int(0, -14), 0);
            var onto = BuildingFixture.At(setup.Sites, BuildingKind.Buffer, 0, new Vector2Int(1, -14), 0);
            Assert.IsFalse(BuildRules.Move(id, onto, setup.Ledger, setup.Sites, setup.World, setup.Evaluate, setup.Ground, out check));
            Assert.AreEqual("place.blocked", check.Reason);
            Assert.AreNotEqual(0, other);
        }

        [Test]
        public void ASiteAppearsWithTheFirstBuildingOutsideAndVanishesWithTheLast()
        {
            var setup = new Setup();
            Vector3 far = BuildingFixture.OnSphere(200);
            var preview = setup.Check(BuildingFixture.Query(BuildingKind.Buffer, far, 0));
            Assert.IsTrue(preview.Valid, preview.Reason);
            Assert.IsTrue(preview.FoundsSite);
            Assert.AreEqual(1, preview.Site.Id);
            Assert.AreEqual(far, preview.Site.Origin, "far from every site: origin = aimed point");
            Assert.AreEqual(1, setup.Sites.Count, "the preview founds nothing");

            int first = setup.Place(BuildingFixture.Query(BuildingKind.Buffer, far, 0));
            Assert.AreEqual(2, setup.Sites.Count);
            Assert.AreEqual(1, setup.Ledger.Find(first).Address.Site);
            int second = setup.Place(BuildingFixture.Query(BuildingKind.Survey,
                BuildingFixture.OnGround(BuildingFixture.Site(setup.Sites, 1), new Vector2(12, 3)), 0));
            Assert.AreEqual(1, setup.Ledger.Find(second).Address.Site, "the next building joins the new site");
            Assert.AreEqual(2, setup.Sites.Count);

            Assert.IsTrue(BuildRules.Remove(first, setup.Ledger, setup.Sites, setup.Wallet, null, out _, out _));
            Assert.IsTrue(setup.Sites.Has(1), "one building still stands");
            Assert.IsTrue(BuildRules.Remove(second, setup.Ledger, setup.Sites, setup.Wallet, null, out _, out _));
            Assert.IsFalse(setup.Sites.Has(1), "gone with its last building");

            int home = setup.PlaceAt(BuildingKind.Survey, new Vector2Int(3, 3), 0);
            Assert.IsTrue(BuildRules.Remove(home, setup.Ledger, setup.Sites, setup.Wallet, null, out _, out _));
            Assert.IsTrue(setup.Sites.Has(0), "never site 0");
        }

        [Test]
        public void FoundingAtTheRimPushesTheOriginOutUntilTheCirclesTouch()
        {
            var setup = new Setup();
            var site0 = BuildingFixture.Site(setup.Sites);
            // 75 m from the elevator: outside site 0 (64 m), too close for a site with its origin there (128 m needed).
            Vector3 aim = BuildingFixture.OnSphere(75);
            Assert.AreEqual(-1, setup.Sites.Find(aim));
            Assert.AreEqual(SiteFounding.Overlaps, setup.Sites.Plan(aim, Vector3.forward, out _));
            var check = setup.Check(BuildingFixture.Query(BuildingKind.Buffer, aim, 3));
            Assert.IsTrue(check.Valid, check.Reason);
            Assert.IsTrue(check.FoundsSite);
            float separation = BuildSites.Separation(site0, check.Site);
            Assert.GreaterOrEqual(separation, site0.Radius + check.Site.Radius - 1e-3f);
            Assert.Less(separation, site0.Radius + check.Site.Radius + .5f, "pushed only as far as needed");
            Assert.IsTrue(SurfaceGrid.Contains(check.Site, aim));
            Assert.AreEqual(aim.magnitude, check.Site.Origin.magnitude, 1e-3f, "same distance from the centre");

            int id = setup.Place(BuildingFixture.Query(BuildingKind.Buffer, aim, 3));
            Assert.AreEqual(2, setup.Sites.Count);
            Assert.AreEqual(check.Address, setup.Ledger.Find(id).Address);
            Assert.IsTrue(BuildSites.Validate(setup.Sites.Capture(), BuildingFixture.PlanetRadius, out string error), error);

            // A long workshop growing back towards site 0 does not fit into the pushed circle.
            var other = new Setup();
            var refused = other.Check(BuildingFixture.Query(BuildingKind.Workshop, BuildingFixture.OnSphere(68), 1));
            Assert.AreEqual("place.siteEdge", refused.Reason);
            Assert.AreEqual(1, other.Sites.Count);
        }

        /// <summary>
        /// Plan §4.2, layout A with the walk-in workshop hall (version 19): one character = one 2 m cell, row 0 at the top
        /// (north = +y). W = hall (7 × 6 cells), a = apron in front of the gate (3 × 6 cells).
        /// </summary>
        private static readonly string[] LayoutA =
        {
            "##....................",
            "##...............pppp.",
            "#2..M..M..M..M..TpRpp.",
            "##...............pppp.",
            "##..WWWWWWWaaa...pppp.",
            "##..WWWWWWWaaa........",
            "##..WWWWWWWaaa........",
            "##..WWWWWWWaaa........",
            "##..WWWWWWWaaa........",
            "##..WWWWWWWaaa........",
            "##...................."
        };

        [Test]
        public void LayoutAFromThePlanCanBeBuiltWithTheRules()
        {
            // Column 0 = platform edge, about 16 m from the elevator centre: grid x = column + 8, grid y = 5 - row.
            var setup = new Setup(Gate.Workshop, 120);
            var site = BuildingFixture.Site(setup.Sites);
            var address = new GridAddress(0, new Vector2Int(12, -4), 2);
            Vector3 aim = BuildingFixture.OnGround(site, new Vector2(31, -8));
            var check = setup.Check(BuildingFixture.Query(BuildingKind.Workshop, aim, 2));
            Assert.IsTrue(check.Valid, check.Reason);
            Assert.AreEqual(address, check.Address, "the operating side (south) snaps to the aimed point");
            int id = setup.Place(BuildingFixture.Query(BuildingKind.Workshop, aim, 2));
            Assert.AreEqual(0, setup.Wallet.Credits, "120 Cr");

            var workshop = setup.Ledger.Find(id);
            RectInt occupied = workshop.Occupied, exit = WorkshopLayout.Exit(workshop.Address);
            for (int row = 0; row < LayoutA.Length; row++)
            for (int column = 0; column < LayoutA[row].Length; column++)
            {
                var cell = new Vector2Int(column + 8, 5 - row);
                char c = LayoutA[row][column];
                Assert.AreEqual(c == 'W', occupied.Contains(cell), $"W at row {row} column {column}");
                Assert.AreEqual(c == 'a', exit.Contains(cell), $"a at row {row} column {column}");
            }
            Assert.IsTrue(WorkshopLayout.ExitFree(setup.Ledger, workshop.Address, id));
            Assert.IsTrue(SurfaceGrid.Fits(site, workshop.Address, workshop.Cells));
            Vector2 operating = SurfaceGrid.PlanePoint(site, WorkshopLayout.OperatorPoint(site, workshop.Address, workshop.Foot));
            Assert.AreEqual(31f, operating.x, 1e-3f);
            Assert.AreEqual(-8f, operating.y, 1e-3f, "E on the south side");
            Vector2 delivery = SurfaceGrid.PlanePoint(site, WorkshopLayout.DeliveryPoint(site, workshop.Address, workshop.Foot));
            Assert.AreEqual(41f, delivery.x, 1e-3f, "middle of the apron");
            Assert.AreEqual(-2f, delivery.y, 1e-3f);
            Assert.Less(Vector3.Angle(WorkshopLayout.DeliveryForward(site, workshop.Address), site.Bitangent), .01f, "vehicles leave to the east");
            // The rest of the picture (chain, robot) stays free of grid buildings; the exit stays free as well.
            var later = new Setup(Gate.RobotWorks, 1000);
            later.PlaceAt(BuildingKind.Workshop, new Vector2Int(12, -4), 2);
            Assert.AreEqual("place.blocked", later.CheckAt(BuildingKind.Buffer, new Vector2Int(18, -3), 0).Reason);
            Assert.IsTrue(later.CheckAt(BuildingKind.Buffer, new Vector2Int(18, 4), 0).Valid, "free cells north of the chain (rows 0-1)");
        }

        [Test]
        public void ABuildingWithoutSupportPausesAndIsLoweredToTheNextGround()
        {
            var setup = new Setup(Gate.RobotWorks, 1000);
            int id = setup.PlaceAt(BuildingKind.Buffer, new Vector2Int(-10, -10), 0);
            var building = setup.Ledger.Find(id);
            Assert.AreEqual(SupportState.Carries, BuildRules.Support(id, setup.Ledger, setup.Sites, Matrix4x4.identity, setup.Ground, out _));
            float before = building.Foot;
            Assert.IsTrue(BuildRules.TryPose(building, setup.Sites, Matrix4x4.identity, out var pose));
            Vector3 axis = pose.position;
            setup.Ground.Surface = p => Vector3.Angle(p, axis) < 1.2f ? BuildingFixture.PlanetRadius - 6 : BuildingFixture.PlanetRadius;
            Assert.AreEqual(SupportState.Lost, BuildRules.Support(id, setup.Ledger, setup.Sites, Matrix4x4.identity, setup.Ground, out float share));
            Assert.AreEqual(0f, share);
            Assert.IsTrue(building.Paused);

            Assert.IsTrue(BuildRules.Lower(id, setup.Ledger, setup.Sites, setup.World, setup.Evaluate, setup.Ground, out string reason), reason);
            Assert.AreEqual(before - 6, building.Foot, .3f, "sunk radially to the pit floor of the same cells");
            Assert.AreEqual(new GridAddress(0, new Vector2Int(-10, -10), 0), building.Address);
            Assert.AreEqual(SupportState.Carries, BuildRules.Support(id, setup.Ledger, setup.Sites, Matrix4x4.identity, setup.Ground, out _));
            Assert.IsFalse(building.Paused);
            Assert.IsFalse(BuildRules.Lower(id, setup.Ledger, setup.Sites, setup.World, setup.Evaluate, setup.Ground, out reason));
            Assert.AreEqual("building.lowerNone", reason);
        }

        [Test]
        public void LoweringNeverCutsIntoAConstructionPartBelow()
        {
            // A floor plate laid in the pit under a building without support: the ground ray sees only the terrain
            // below the plate, so lowering would sink the building into it (and the save would refuse the state).
            var setup = new Setup(Gate.RobotWorks, 1000);
            int id = setup.PlaceAt(BuildingKind.Buffer, new Vector2Int(-10, -10), 0);
            var building = setup.Ledger.Find(id);
            float before = building.Foot;
            Assert.IsTrue(BuildRules.TryPose(building, setup.Sites, Matrix4x4.identity, out var pose));
            Vector3 axis = pose.position;
            setup.Ground.Surface = p => Vector3.Angle(p, axis) < 1.2f ? BuildingFixture.PlanetRadius - 6 : BuildingFixture.PlanetRadius;
            Assert.AreEqual(SupportState.Lost, BuildRules.Support(id, setup.Ledger, setup.Sites, Matrix4x4.identity, setup.Ground, out _));
            var modules = new ModuleLedger();
            modules.Add(ModuleKind.Floor, new ModuleAddress(0, new Vector2Int(-10, -10), 0, Mathf.RoundToInt(before) - 3));
            var world = setup.World;
            world.Modules = modules;
            Assert.IsFalse(BuildRules.Lower(id, setup.Ledger, setup.Sites, world, setup.Evaluate, setup.Ground, out string reason));
            Assert.AreEqual("building.lowerNone", reason);
            Assert.AreEqual(before, building.Foot, "it stays where it was");
        }

        [Test]
        public void UpgradesBookTheLevelPriceOnceAndFollowTheirUnlocks()
        {
            var setup = new Setup(Gate.OpenPit, 2000);
            int id = setup.PlaceAt(BuildingKind.Buffer, new Vector2Int(4, 4), 0);
            Assert.AreEqual(id, BuildRules.PanelUpgradeTarget(setup.Ledger, BuildingKind.Buffer));
            var licenses = Licensed();
            Assert.IsTrue(BuildRules.Upgrade(id, setup.Ledger, licenses, setup.Wallet, out _, out _));
            var building = setup.Ledger.Find(id);
            Assert.AreEqual(1, building.Level);
            Assert.AreEqual(250, setup.Wallet.Credits, "1 750 - 1 500");
            Assert.AreEqual(1600 * Unit, building.Content.Capacity);
            Assert.IsFalse(BuildRules.Upgrade(id, setup.Ledger, licenses, setup.Wallet, out string reason, out object argument));
            Assert.AreEqual("place.lockedAfter", reason);
            Assert.AreEqual(Gate.AlloySmelter, argument);
            Assert.IsFalse(BuildRules.Upgrade(id, setup.Ledger, licenses, BuildingFixture.Wallet(Gate.AlloySmelter, 8999), out reason, out argument));
            Assert.AreEqual("place.credits", reason);
            Assert.AreEqual(9000, argument);
            var rich = BuildingFixture.Wallet(Gate.AlloySmelter, 9000);
            Assert.IsTrue(BuildRules.Upgrade(id, setup.Ledger, licenses, rich, out _, out _));
            Assert.AreEqual(0, rich.Credits);
            Assert.AreEqual(0, BuildRules.PanelUpgradeTarget(setup.Ledger, BuildingKind.Buffer), "nothing left to raise");
            Assert.IsFalse(BuildRules.Upgrade(id, setup.Ledger, licenses, BuildingFixture.Wallet(16, 100000), out reason, out _));
            Assert.AreEqual("building.maxLevel", reason);
            Assert.AreEqual(250 + 1500 + 9000, building.Entry.Invested(building.Level), "the refund covers every level");
        }

        [Test]
        public void PruningRemovesEmptySitesButNeverSiteZero()
        {
            var setup = new Setup();
            Assert.AreEqual(SiteFounding.Founded, setup.Sites.Found(BuildingFixture.OnSphere(200), Vector3.forward, out _));
            Assert.AreEqual(1, BuildRules.PruneSites(setup.Ledger, setup.Sites));
            Assert.AreEqual(1, setup.Sites.Count);
            Assert.AreEqual(0, BuildRules.PruneSites(setup.Ledger, setup.Sites));
            Assert.IsTrue(setup.Sites.Has(0));
            var occupied = new List<RectInt>();
            var reserved = new List<RectInt>();
            setup.PlaceAt(BuildingKind.Workshop, new Vector2Int(12, -4), 2);
            setup.Ledger.CellsOf(0, occupied, reserved);
            Assert.AreEqual(1, occupied.Count);
            Assert.AreEqual(new RectInt(12, -4, 7, 6), occupied[0]);
            Assert.AreEqual(new RectInt(19, -4, 3, 6), reserved[0]);
        }

        // ------------------------------------------------------------------ volumes and construction modules (version 19)

        [Test]
        public void ABuildingOnTheSameCellsInAnotherStoreyIsNotBlocked()
        {
            var setup = new Setup();
            setup.PlaceAt(BuildingKind.Buffer, new Vector2Int(4, 4), 0);
            var address = new GridAddress(0, new Vector2Int(4, 4), 0);
            var site = BuildingFixture.Site(setup.Sites);
            Vector2 front = SurfaceGrid.FrontPlane(address, BuildingCatalog.Get(BuildingKind.Survey).Cells);

            // Ground 10 m higher (a stand-in for the deck of a later step): the survey station stands above the buffer.
            setup.Ground.Surface = p => BuildingFixture.PlanetRadius + 10;
            var high = setup.Check(BuildingFixture.Query(BuildingKind.Survey, BuildingFixture.OnGround(site, front, BuildingFixture.PlanetRadius + 10), 0));
            Assert.AreEqual(address, high.Address);
            Assert.Greater(high.Foot, 8f, "precondition: the foot lies above the buffer's roof");
            Assert.IsTrue(high.Valid, high.Reason);

            // Ground 2 m higher: the station would cut into the buffer.
            setup.Ground.Surface = p => BuildingFixture.PlanetRadius + 2;
            var low = setup.Check(BuildingFixture.Query(BuildingKind.Survey, BuildingFixture.OnGround(site, front, BuildingFixture.PlanetRadius + 2), 0));
            Assert.AreEqual(address, low.Address);
            Assert.AreEqual("place.blocked", low.Reason, "overlapping heights");
        }

        [Test]
        public void AModuleInsideTheBuildingVolumeBlocksAndAPlateAboveItsRoofDoesNot()
        {
            var setup = new Setup();
            var modules = new ModuleLedger();
            var world = setup.World;
            world.Modules = modules;
            var query = BuildingFixture.At(setup.Sites, BuildingKind.Buffer, 0, new Vector2Int(4, 4), 0);
            var free = BuildRules.Check(query, setup.Ledger, setup.Sites, setup.Wallet, world, setup.Evaluate);
            Assert.IsTrue(free.Valid, free.Reason);
            BuildVolumes.Interval(BuildingKind.Buffer, free.Foot, out float bottom, out float top);

            // A plate at level 2 hangs inside the 4 m body.
            int inside = modules.Add(ModuleKind.Floor, new ModuleAddress(0, new Vector2Int(4, 4), 0, 2));
            var blocked = BuildRules.Check(query, setup.Ledger, setup.Sites, setup.Wallet, world, setup.Evaluate);
            Assert.AreEqual("place.blocked", blocked.Reason);
            Assert.AreEqual(0, BuildRules.Place(query, setup.Ledger, setup.Sites, setup.Wallet, world, setup.Evaluate, setup.Ground, out _));
            Assert.IsTrue(modules.Remove(inside));

            // The lowest plate level whose underside clears the roof is free; one level lower cuts into the body.
            int clear = Mathf.CeilToInt(top + ConstructionCatalog.PlateThickness);
            int roof = modules.Add(ModuleKind.Floor, new ModuleAddress(0, new Vector2Int(4, 4), 0, clear));
            Assert.IsTrue(BuildRules.Check(query, setup.Ledger, setup.Sites, setup.Wallet, world, setup.Evaluate).Valid, "a plate above the roof");
            Assert.IsTrue(modules.Remove(roof));
            modules.Add(ModuleKind.Floor, new ModuleAddress(0, new Vector2Int(4, 4), 0, clear - 1));
            Assert.AreEqual("place.blocked", BuildRules.Check(query, setup.Ledger, setup.Sites, setup.Wallet, world, setup.Evaluate).Reason);

            // Exactly on top of the body height (plate underside = roof) touches and does not block.
            modules.Add(ModuleKind.Floor, new ModuleAddress(0, new Vector2Int(10, 10), 0, 4));
            BuildVolumes.Interval(BuildingKind.Buffer, 4 - ConstructionCatalog.PlateThickness - BuildingModels.BodyHeight(BuildingKind.Buffer),
                out float b0, out float b1);
            Assert.AreEqual(4 - ConstructionCatalog.PlateThickness, b1, 1e-6f);
            Assert.IsFalse(modules.OverlapsBox(0, new RectInt(10, 10, 2, 2), b0, b1, 0), "touching from below");
            Assert.IsTrue(modules.OverlapsBox(0, new RectInt(10, 10, 2, 2), b0 + .1f, b1 + .1f, 0), "10 cm higher cuts into the plate");
            Assert.AreEqual(0f, bottom - free.Foot, 1e-6f);
        }

        [Test]
        public void ASiteWithModulesOutlivesItsLastBuildingAndGoesWithItsLastModule()
        {
            var setup = new Setup();
            int building = setup.Place(BuildingFixture.Query(BuildingKind.Buffer, BuildingFixture.OnSphere(200), 0));
            Assert.AreEqual(1, setup.Ledger.Find(building).Address.Site);
            var modules = new ModuleLedger();
            int plate = modules.Add(ModuleKind.Floor, new ModuleAddress(1, new Vector2Int(6, 6), 0, 8));
            Assert.IsTrue(BuildRules.SiteUsed(1, setup.Ledger, modules));

            Assert.IsTrue(BuildRules.Remove(building, setup.Ledger, setup.Sites, setup.Wallet, null, out _, out _, modules));
            Assert.IsTrue(setup.Sites.Has(1), "the plate keeps its site");
            Assert.IsTrue(BuildRules.SiteUsed(1, setup.Ledger, modules));
            Assert.AreEqual(0, BuildRules.PruneSites(setup.Ledger, setup.Sites, modules), "pruning keeps sites with modules");
            Assert.IsTrue(setup.Sites.Has(1));

            Assert.IsTrue(ModuleRules.Remove(plate, modules, setup.Ledger, setup.Sites, null, setup.Wallet, out int refund, out _, out _));
            Assert.AreEqual(ConstructionCatalog.Get(ModuleKind.Floor).Price, refund);
            Assert.IsFalse(setup.Sites.Has(1), "gone with its last module");
            Assert.IsTrue(setup.Sites.Has(0), "never site 0");
        }

        // ------------------------------------------------------------------ buildings on decks, height limit (plan §6)

        /// <summary>Aimed point that snaps a building to <paramref name="cell"/> of site 0, <paramref name="height"/> above its plane.</summary>
        private static Vector3 DeckAim(BuildSites sites, BuildingKind kind, Vector2Int cell, int turns, float height) =>
            SurfaceGrid.PointOnPlane(BuildingFixture.Site(sites),
                SurfaceGrid.FrontPlane(new GridAddress(0, cell, turns), BuildingCatalog.Get(kind).Cells), height);

        [Test]
        public void ABuildingOnACoveredDeckStandsUprightAndNeverLosesSupport()
        {
            var setup = new Setup();
            var site = BuildingFixture.Site(setup.Sites);
            var modules = new ModuleLedger();
            modules.Add(ModuleKind.Floor, new ModuleAddress(0, new Vector2Int(6, 6), 0, 5));
            var world = setup.World;
            world.Modules = modules;
            var query = BuildingFixture.Query(BuildingKind.Buffer, DeckAim(setup.Sites, BuildingKind.Buffer, new Vector2Int(6, 6), 0, 5), 0);
            var address = new GridAddress(0, new Vector2Int(6, 6), 0);
            var cells = BuildingCatalog.Get(BuildingKind.Buffer).Cells;

            var check = BuildRules.Check(query, setup.Ledger, setup.Sites, setup.Wallet, world, setup.Evaluate);
            Assert.IsTrue(check.Valid, check.Reason);
            Assert.AreEqual(address, check.Address);
            Assert.IsTrue(check.OnDeck);
            Assert.AreEqual(5, check.DeckLevel);
            Assert.AreEqual(5f, check.Foot, 1e-5f, "the foot is the deck top");
            Assert.AreEqual(0f, check.FoundationDepth, "no foundation on a deck");
            Assert.Less(Vector3.Distance(SurfaceGrid.Centre(site, address, cells, 5), check.Pose.position), 1e-3f);
            // Upright to the site plane, not radial: about 20 m off the site origin radial up tilts by more than 3°.
            Assert.Less(Vector3.Angle(check.Pose.rotation * Vector3.up, site.Up), .01f, "upright on the deck");
            var radial = BuildRules.GridPose(site, address, cells, 5, Matrix4x4.identity);
            Assert.Greater(Vector3.Angle(radial.rotation * Vector3.up, site.Up), 1f, "natural ground keeps the radial pose");
            Assert.AreEqual(radial.position, BuildRules.GridPose(site, address, cells, 5, Matrix4x4.identity, false).position);
            Assert.AreEqual(radial.rotation, BuildRules.GridPose(site, address, cells, 5, Matrix4x4.identity, false).rotation);

            int id = BuildRules.Place(query, setup.Ledger, setup.Sites, setup.Wallet, world, setup.Evaluate, setup.Ground, out var placed);
            Assert.Greater(id, 0, placed.Reason);
            var building = setup.Ledger.Find(id);
            Assert.IsTrue(building.OnDeck);
            Assert.AreEqual(5, building.DeckLevel);
            Assert.IsTrue(BuildRules.TryPose(building, setup.Sites, Matrix4x4.identity, out var pose));
            Assert.Less(Vector3.Angle(pose.rotation * Vector3.up, site.Up), .01f, "the standing pose is upright as well");

            // All terrain gone: the deck still carries it, it never pauses and there is nothing to lower it to.
            setup.Ground.Surface = p => float.NaN;
            Assert.AreEqual(SupportState.Carries, BuildRules.Support(id, setup.Ledger, setup.Sites, Matrix4x4.identity, setup.Ground,
                out float share));
            Assert.AreEqual(1f, share);
            Assert.IsFalse(building.Paused);
            Assert.IsFalse(BuildRules.Lower(id, setup.Ledger, setup.Sites, world, setup.Evaluate, setup.Ground, out string reason));
            Assert.AreEqual("building.lowerNone", reason);
        }

        [Test]
        public void APartlyCoveredDeckAndGroundOnlyKindsAreRefused()
        {
            var setup = new Setup();
            var site = BuildingFixture.Site(setup.Sites);
            var modules = new ModuleLedger();
            modules.Add(ModuleKind.Floor, new ModuleAddress(0, new Vector2Int(6, 6), 0, 5));
            var world = setup.World;
            world.Modules = modules;
            var query = BuildingFixture.Query(BuildingKind.Buffer, DeckAim(setup.Sites, BuildingKind.Buffer, new Vector2Int(7, 6), 0, 5), 0);

            // One column of the buffer hangs over the edge of the plate.
            var partial = BuildRules.Check(query, setup.Ledger, setup.Sites, setup.Wallet, world, setup.Evaluate);
            Assert.AreEqual("place.deckPartial", partial.Reason);
            Assert.IsTrue(partial.OnDeck);
            Assert.IsTrue(partial.HasPose, "the ghost still shows where");
            // A plate on another level does not complete the floor.
            modules.Add(ModuleKind.Floor, new ModuleAddress(0, new Vector2Int(8, 6), 0, 1));
            Assert.AreEqual("place.deckPartial", BuildRules.Check(query, setup.Ledger, setup.Sites, setup.Wallet, world, setup.Evaluate).Reason);
            // Two plates on one level carry it together.
            modules.Add(ModuleKind.Floor, new ModuleAddress(0, new Vector2Int(8, 6), 0, 5));
            var covered = BuildRules.Check(query, setup.Ledger, setup.Sites, setup.Wallet, world, setup.Evaluate);
            Assert.IsTrue(covered.Valid, covered.Reason);
            Assert.AreEqual(5, covered.DeckLevel);

            // The workshop needs natural ground, whatever the deck covers.
            var workshopAddress = new GridAddress(0, new Vector2Int(12, -4), 2);
            var workshopCells = BuildingCatalog.Get(BuildingKind.Workshop).Cells;
            RectInt under = SurfaceGrid.Cells(workshopAddress, workshopCells);
            modules.Add(ModuleKind.Floor, new ModuleAddress(0, new Vector2Int(under.xMin, under.yMin), 0, 5));
            var workshop = BuildRules.Check(BuildingFixture.Query(BuildingKind.Workshop,
                SurfaceGrid.PointOnPlane(site, SurfaceGrid.FrontPlane(workshopAddress, workshopCells), 5), 2),
                setup.Ledger, setup.Sites, setup.Wallet, world, setup.Evaluate);
            Assert.AreEqual(workshopAddress, workshop.Address);
            Assert.AreEqual("place.deckOnly", workshop.Reason);

            foreach (var kind in new[] { BuildingKind.Buffer, BuildingKind.Sorter, BuildingKind.Teleporter })
                Assert.IsTrue(BuildRules.AllowedOnDeck(kind), kind.ToString());
            Assert.IsFalse(BuildRules.AllowedOnDeck(BuildingKind.Workshop));
        }

        [Test]
        public void DecksElsewhereLeaveNaturalGroundBitIdentical()
        {
            var setup = new Setup();
            var query = BuildingFixture.At(setup.Sites, BuildingKind.Buffer, 0, new Vector2Int(-6, -6), 0);
            var plain = setup.Check(query);
            Assert.IsTrue(plain.Valid, plain.Reason);

            var modules = new ModuleLedger();
            modules.Add(ModuleKind.Floor, new ModuleAddress(0, new Vector2Int(6, 6), 0, 5));
            modules.Add(ModuleKind.Floor, new ModuleAddress(0, new Vector2Int(-6, -6), 0, 12));
            var world = setup.World;
            world.Modules = modules;
            var withDecks = BuildRules.Check(query, setup.Ledger, setup.Sites, setup.Wallet, world, setup.Evaluate);
            Assert.IsTrue(withDecks.Valid, withDecks.Reason);
            Assert.IsFalse(withDecks.OnDeck, "the aim lies on the terrain, far below the deck above it");
            Assert.AreEqual(plain.Foot, withDecks.Foot);
            Assert.AreEqual(plain.FoundationDepth, withDecks.FoundationDepth);
            Assert.AreEqual(plain.Pose.position, withDecks.Pose.position);
            Assert.AreEqual(plain.Pose.rotation, withDecks.Pose.rotation);
        }

        [Test]
        public void TheHeightLimitRefusesNewAndMovedBuildingsButKeepsStandingOnes()
        {
            var setup = new Setup();
            var query = BuildingFixture.At(setup.Sites, BuildingKind.Buffer, 0, new Vector2Int(2, 2), 0);
            var free = setup.Check(query);
            Assert.IsTrue(free.Valid, free.Reason);
            float half = BuildingCatalog.Get(BuildingKind.Buffer).Cells.x * SurfaceGrid.CellSize * .5f;
            float highest = HeightLimit.HighestRadius(free.Pose.position, free.Pose.rotation, new Vector3(-half, 0, -half),
                new Vector3(half, BuildingModels.BodyHeight(BuildingKind.Buffer), half));

            var world = setup.World;
            world.TopRadius = highest + .5f;
            Assert.IsTrue(BuildRules.Check(query, setup.Ledger, setup.Sites, setup.Wallet, world, setup.Evaluate).Valid, "0.5 m below");
            world.TopRadius = highest - .5f;
            var high = BuildRules.Check(query, setup.Ledger, setup.Sites, setup.Wallet, world, setup.Evaluate);
            Assert.AreEqual("place.tooHigh", high.Reason);
            Assert.IsInstanceOf<float>(high.Argument);
            Assert.AreEqual(.5f, (float)high.Argument, .051f, "metres above, one decimal");
            Assert.IsTrue(high.HasPose, "the red ghost still shows where");
            world.TopRadius = 0;
            Assert.IsTrue(BuildRules.Check(query, setup.Ledger, setup.Sites, setup.Wallet, world, setup.Evaluate).Valid, "0 = unknown, no limit");

            // Ground above the muzzle (#542): the original surface at the place gives room of its own.
            world.TopRadius = highest - 40;
            world.SurfaceRadius = local => local.magnitude;
            var peak = BuildRules.Check(query, setup.Ledger, setup.Sites, setup.Wallet, world, setup.Evaluate);
            Assert.IsTrue(peak.Valid, peak.Reason);
            world.SurfaceRadius = local => local.magnitude - HeightLimit.GroundRoom;
            Assert.AreEqual("place.tooHigh", BuildRules.Check(query, setup.Ledger, setup.Sites, setup.Wallet, world, setup.Evaluate).Reason);
            world.SurfaceRadius = null;

            // A building that stands above the limit stays, works and can be removed; it cannot be moved above the limit.
            int id = setup.Place(query);
            world.TopRadius = highest - .5f;
            Assert.AreEqual(SupportState.Carries, BuildRules.Support(id, setup.Ledger, setup.Sites, Matrix4x4.identity, setup.Ground, out _));
            Assert.IsFalse(setup.Ledger.Find(id).Paused);
            var next = BuildingFixture.At(setup.Sites, BuildingKind.Buffer, 0, new Vector2Int(3, 2), 0);
            Assert.IsFalse(BuildRules.Move(id, next, setup.Ledger, setup.Sites, world, setup.Evaluate, setup.Ground, out var moved));
            Assert.AreEqual("place.tooHigh", moved.Reason);
            Assert.AreEqual(new GridAddress(0, new Vector2Int(2, 2), 0), setup.Ledger.Find(id).Address, "it stays where it was");
            Assert.IsTrue(BuildRules.Remove(id, setup.Ledger, setup.Sites, setup.Wallet, null, out int refund, out string reason), reason);
            Assert.Greater(refund, 0);
        }

        private static BuildingSnapshot Saved(int id, BuildingKind kind, int x, int y, int turns, BuildingFlags flags = 0)
        {
            var entry = new BuildingSnapshot
            {
                id = id, kind = (int)kind, address = new GridAddress(0, new Vector2Int(x, y), turns), foot = -.25f, level = 0, flags = (int)flags
            };
            if (kind == BuildingKind.Buffer) entry.content = new long[HarvestInventory.MaterialSlots];
            return entry;
        }

        [Test]
        public void AnOldWorkshopIsRebuiltInPlaceWhenTheNewHallFitsAndRefusedBesideANeighbour()
        {
            // Plan §4, saves before version 19: the old 4 × 5 workshop at cell (12, −4), turned twice. The new hall takes
            // 7 × 6 cells from the same address (x 12..18, y −4..1) plus its apron.
            var free = new Setup(16, 0);
            var program = BuildingFixture.Program();
            free.Ledger.Restore(new BuildingsSnapshot
            {
                nextId = 6, buildings = new[] { Saved(5, BuildingKind.Workshop, 12, -4, 2, BuildingFlags.LegacyWorkshop) }
            }, free.Sites.Capture(), program);
            var old = free.Ledger.Find(5);
            Assert.IsTrue(old.Legacy);
            var address = old.Address;
            var query = BuildRules.InPlace(old, BuildingFixture.Site(free.Sites));
            Assert.AreEqual(5, query.MovingId);
            Assert.IsTrue(query.HasExpected);
            Assert.AreEqual(address, query.Expected);
            Assert.IsTrue(BuildRules.Move(5, query, free.Ledger, free.Sites, free.World, free.Evaluate, free.Ground, out var check), check.Reason);
            Assert.AreEqual(address, old.Address, "the same address: rebuilt in place");
            Assert.IsFalse(old.Legacy, "it now counts with the hall's footprint");
            Assert.AreEqual(BuildingCatalog.Get(BuildingKind.Workshop).Cells, old.Cells);
            Assert.AreEqual(0, free.Wallet.Credits, "rebuilding is free");
            Assert.AreEqual(1, free.Ledger.Count);

            // A buffer stands where the larger hall would reach (y 1): refused, nothing changes, nothing is built over.
            var tight = new Setup(16, 0);
            tight.Ledger.Restore(new BuildingsSnapshot
            {
                nextId = 6,
                buildings = new[]
                {
                    Saved(1, BuildingKind.Buffer, 12, 1, 0), Saved(5, BuildingKind.Workshop, 12, -4, 2, BuildingFlags.LegacyWorkshop)
                }
            }, tight.Sites.Capture(), program);
            var blocked = tight.Ledger.Find(5);
            Assert.IsFalse(BuildRules.Move(5, BuildRules.InPlace(blocked, BuildingFixture.Site(tight.Sites)), tight.Ledger, tight.Sites,
                tight.World, tight.Evaluate, tight.Ground, out var refused));
            Assert.IsNotNull(refused.Reason, "the reason is named");
            Assert.IsTrue(blocked.Legacy, "the old workshop stays as it was until it is refunded");
            Assert.AreEqual(BuildingCatalog.LegacyWorkshopCells, blocked.Cells);
            Assert.AreEqual(address, blocked.Address);

            // The refund path of the registry: dismantling returns the whole price.
            int price = BuildingCatalog.Get(BuildingKind.Workshop).Price(0);
            Assert.IsTrue(BuildRules.Remove(5, tight.Ledger, tight.Sites, tight.Wallet, null, out int refund, out string reason), reason);
            Assert.AreEqual(price, refund, "100 % back");
            Assert.AreEqual(price, tight.Wallet.Credits);
            Assert.IsNotNull(tight.Ledger.Find(1), "the neighbour is untouched");
        }
    }
}
