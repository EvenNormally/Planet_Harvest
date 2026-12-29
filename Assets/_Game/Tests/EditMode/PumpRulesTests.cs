using System;
using NUnit.Framework;
using PlanetHarvest.Buildings;
using PlanetHarvest.Core;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Progression;
using UnityEditor;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// A cone-shaped pond on the test sphere (<see cref="BuildingFixture.PlanetRadius"/>): its centre lies
    /// <see cref="Offset"/> metres (plane distance, +x) from the north pole, the basin is <see cref="Basin"/> metres wide
    /// and <see cref="Depth"/> deep at the centre, the full water line stands one metre below the rim.
    /// </summary>
    internal sealed class Pond : IWaterBodies
    {
        public const float Offset = 40, Basin = 30, Depth = 11;
        public readonly float PlanetRadius = BuildingFixture.PlanetRadius;
        public readonly Vector3 Centre = BuildingFixture.OnSphere(Offset).normalized;
        public float Line;

        public Pond() => Line = Top(0);

        private float Distance(Vector3 direction) => (direction.normalized - Centre).magnitude * PlanetRadius;
        public int BodyAt(Vector3 direction) => Distance(direction) < Basin ? 0 : -1;
        public float GroundRadius(Vector3 direction) =>
            Mathf.Lerp(PlanetRadius - Depth, PlanetRadius, Mathf.Clamp01(Distance(direction) / Basin));
        public float Top(int body) => PlanetRadius - 1;
        public float Bed(int body) => PlanetRadius - Depth;
        public float Level(int body) => Line;
        public float FillAt(int body, float waterLine)
        {
            float share = Mathf.Clamp01((waterLine - Bed(body)) / (Top(body) - Bed(body)));
            return share * share * share;
        }

        /// <summary>Ground point at a plane distance (+x) from the pole.</summary>
        public Vector3 Ground(float planeDistance)
        {
            Vector3 direction = BuildingFixture.OnSphere(planeDistance).normalized;
            return direction * GroundRadius(direction);
        }
    }

    /// <summary>Pumps as grid buildings (ENTSCHEIDUNGEN.md #208 ff.): rates, intake, bookkeeping, placement, save migration.</summary>
    public class PumpRulesTests
    {
        private const long Unit = HarvestInventory.CubicMetre;

        private static WaterWorks Works(params int[] cubicMetres)
        {
            var capacities = new long[cubicMetres.Length];
            for (int i = 0; i < capacities.Length; i++) capacities[i] = cubicMetres[i] * Unit;
            return new WaterWorks(capacities);
        }

        [Test]
        public void RatesFollowKindLevelAndThePumpHub()
        {
            Assert.AreEqual(100, PumpRules.CubicMetresPerMinute(BuildingKind.ShorePump, 0));
            Assert.AreEqual(260, PumpRules.CubicMetresPerMinute(BuildingKind.FloatPump, 0));
            Assert.AreEqual(520, PumpRules.CubicMetresPerMinute(BuildingKind.FloatPump, 1));
            Assert.AreEqual(600, PumpRules.CubicMetresPerMinute(BuildingKind.SuctionTower, 0));
            Assert.AreEqual(1000, PumpRules.CubicMetresPerMinute(BuildingKind.SuctionTower, 1));
            Assert.AreEqual(0, PumpRules.CubicMetresPerMinute(BuildingKind.BallTank, 0));
            Assert.AreEqual(0, PumpRules.CubicMetresPerMinute(BuildingKind.Buffer, 0));
            // The hub: ×1.5 and ×2.5.
            Assert.AreEqual(1f, PumpHubRules.Factor(-1));
            Assert.AreEqual(100f, PumpRules.CubicMetresPerMinute(BuildingKind.ShorePump, 0, -1), 1e-3f);
            Assert.AreEqual(150f, PumpRules.CubicMetresPerMinute(BuildingKind.ShorePump, 0, 0), 1e-3f);
            Assert.AreEqual(250f, PumpRules.CubicMetresPerMinute(BuildingKind.ShorePump, 0, 1), 1e-3f);
            Assert.AreEqual(250f, PumpRules.CubicMetresPerMinute(BuildingKind.ShorePump, 0, 5), 1e-3f, "no level beyond 2");
            Assert.AreEqual(2500f, PumpRules.CubicMetresPerMinute(BuildingKind.SuctionTower, 1, 1), 1e-3f);
            Assert.AreEqual(100.0 * Unit / 60, PumpRules.Rate(BuildingKind.ShorePump, 0, -1), 1e-3);

            Assert.AreEqual(1, PumpRules.ShoreLimit(0));
            Assert.AreEqual(1, PumpRules.ShoreLimit(StageGate.Workshop - 1));
            Assert.AreEqual(2, PumpRules.ShoreLimit(StageGate.Workshop), "two before the first ebb asks for its water");
            Assert.AreEqual(2, PumpRules.ShoreLimit(StageGate.GreatEbb - 1));
            Assert.AreEqual(4, PumpRules.ShoreLimit(StageGate.GreatEbb));
            Assert.IsTrue(PumpRules.IsPump(BuildingKind.FloatPump));
            Assert.IsFalse(PumpRules.IsPump(BuildingKind.BallTank));
            Assert.IsTrue(PumpRules.HoldsWater(BuildingKind.BallTank));
            Assert.IsFalse(PumpRules.HoldsWater(BuildingKind.PumpHub));
        }

        [Test]
        public void APumpMovesRateTimesTimeAndNeverCreatesOrLosesWater()
        {
            var works = Works(5);
            var tank = new HarvestInventory(3 * Unit, MaterialId.Water);
            double rate = PumpRules.Rate(BuildingKind.ShorePump, 0, -1), carry = 0;
            long moved = 0;
            for (int i = 0; i < 24; i++) moved += PumpRules.Advance(works, 0, 0, tank, rate, .05f, ref carry);
            // 1.2 s at 100 m³/min = 2 m³; the fraction of a cm³ waits in the carry.
            Assert.AreEqual(2 * Unit, moved, 2);
            Assert.AreEqual(moved, tank.Amount);
            Assert.AreEqual(moved, works.Drawn(0));

            for (int i = 0; i < 200; i++) PumpRules.Advance(works, 0, 0, tank, rate, .05f, ref carry);
            Assert.AreEqual(3 * Unit, tank.Amount, "the tank stops the pump");
            Assert.AreEqual(3 * Unit, works.Drawn(0));
            Assert.AreEqual(0, carry, "a waiting pump stores no strokes");

            var pack = new HarvestInventory(10 * Unit);
            Assert.AreEqual(3 * Unit, tank.TransferTo(pack, MaterialId.Water));
            for (int i = 0; i < 400; i++) PumpRules.Advance(works, 0, 0, tank, rate, .05f, ref carry);
            Assert.AreEqual(0, works.Remaining(0), "the body is finite");
            Assert.AreEqual(works.Capacity(0), pack.Amount + tank.Amount, "nothing is created or lost");
            Assert.AreEqual(0, PumpRules.Advance(works, 0, 0, tank, rate, 10, ref carry));

            // One long step never moves more than the tank takes.
            var big = Works(1000);
            var small = new HarvestInventory(10 * Unit, MaterialId.Water);
            carry = 0;
            Assert.AreEqual(10 * Unit, PumpRules.Advance(big, 0, 0, small, rate, 3600, ref carry));
            Assert.AreEqual(990 * Unit, big.Remaining(0));
        }

        [Test]
        public void APumpLeavesWhatLiesBelowItsIntake()
        {
            var works = Works(10);
            var tank = new HarvestInventory(100 * Unit, MaterialId.Water);
            double carry = 0;
            PumpRules.Advance(works, 0, .5f, tank, 1e9, 100, ref carry);
            Assert.AreEqual(5 * Unit, works.Remaining(0), "half of the body lies below the intake");
            Assert.AreEqual(5 * Unit, tank.Amount);
            Assert.AreEqual(0, PumpRules.Advance(works, 0, .5f, tank, 1e9, 100, ref carry));
            Assert.AreEqual(10 * Unit, PumpRules.FloorVolume(10 * Unit, 1));
            Assert.AreEqual(0, PumpRules.FloorVolume(10 * Unit, 0));
            // Another pump that reaches the deepest point empties it.
            PumpRules.Advance(works, 0, 0, tank, 1e9, 100, ref carry);
            Assert.AreEqual(0, works.Remaining(0));
        }

        [Test]
        public void TheIntakeFindsTheNearestBodyAndTheLowestBedInReach()
        {
            var pond = new Pond();
            // The wet edge lies where the cone meets the full line: 30 m × 10/11 from the centre, 12.7 m from the pole.
            Vector3 shore = pond.Ground(8);
            var spot = WaterIntake.Probe(pond, shore, PumpRules.Reach(BuildingKind.ShorePump), PumpRules.Lift(BuildingKind.ShorePump));
            Assert.IsTrue(spot.Found);
            Assert.AreEqual(0, spot.Body);
            Assert.Less(spot.Bed, pond.Top(0) - 4, "24 m of reach get well below the full line");
            Assert.Greater(spot.Bed, pond.Bed(0) + WaterIntake.DeepestTolerance, "but not to the centre");
            // The lift (6 m below the foot) binds before the reached bed does.
            Assert.AreEqual(Mathf.Max(spot.Bed + WaterIntake.Margin, shore.magnitude - 6), spot.FloorLevel, 1e-3f);
            Assert.AreEqual(pond.FillAt(0, spot.FloorLevel), spot.FloorFill, 1e-6f);
            Assert.Greater(spot.FloorFill, 0);
            Assert.Less(spot.FloorFill, .5f);
            Assert.IsTrue(WaterIntake.Reaches(pond, spot));
            pond.Line = spot.FloorLevel - .01f;
            Assert.IsFalse(WaterIntake.Reaches(pond, spot), "the line sank below the intake");

            // Too far from any water.
            var dry = WaterIntake.Probe(pond, BuildingFixture.OnSphere(-30), 24, 6);
            Assert.IsFalse(dry.Found);
            Assert.AreEqual(-1, dry.Body);
            Assert.IsFalse(WaterIntake.Reaches(pond, dry));

            // The suction tower reaches the centre from the same place and lifts far enough: it can empty the pond.
            var tower = WaterIntake.Probe(pond, shore, PumpRules.Reach(BuildingKind.SuctionTower), PumpRules.Lift(BuildingKind.SuctionTower));
            Assert.IsTrue(tower.Found);
            Assert.LessOrEqual(tower.Bed, pond.Bed(0) + WaterIntake.DeepestTolerance);
            Assert.AreEqual(0, tower.FloorFill);
            Assert.IsFalse(WaterIntake.Probe(null, shore, 24, 6).Found);
        }

        [Test]
        public void AFloatingPumpNeedsDeepWaterUnderEveryCorner()
        {
            var pond = new Pond();
            Vector3 centre = pond.Ground(Pond.Offset);
            Vector3 up = centre.normalized, forward = Vector3.forward, right = Vector3.Cross(up, forward).normalized;
            Assert.AreEqual(0, WaterIntake.FloatBody(pond, centre, right, forward, 3, 3, PumpRules.FloatMinDepth));
            // At the wet edge the outer corners stand on dry ground.
            Vector3 edge = pond.Ground(13.5f);
            Assert.AreEqual(-1, WaterIntake.FloatBody(pond, edge, right, forward, 3, 3, PumpRules.FloatMinDepth));
            // The line sinks: the same place in the middle runs dry.
            pond.Line = pond.Bed(0) + 1;
            Assert.AreEqual(-1, WaterIntake.FloatBody(pond, centre, right, forward, 3, 3, PumpRules.FloatMinDepth));
            Assert.AreEqual(-1, WaterIntake.FloatBody(null, centre, right, forward, 3, 3, PumpRules.FloatMinDepth));
            // Riding height: the line minus the draft, never below the bed.
            Assert.AreEqual(5 - PumpRules.FloatDraft, PumpRules.FloatLift(105, 100), 1e-5f);
            Assert.AreEqual(0, PumpRules.FloatLift(100.1f, 100));
            Assert.AreEqual(0, PumpRules.FloatLift(90, 100));
        }

        private sealed class Shore
        {
            public readonly Pond Pond = new Pond();
            public readonly SphereGround Ground = new SphereGround();
            public readonly BuildSites Sites = BuildingFixture.Sites();
            public readonly BuildingLedger Ledger = new BuildingLedger();
            public readonly Func<PlacementRequest, PlacementResult> Evaluate;
            public readonly EarthFreight Wallet;

            public Shore(int contracts = 16, long credits = 1000000)
            {
                Ground.Surface = p => Pond.GroundRadius(p.normalized);
                Evaluate = BuildingFixture.Evaluator(Ground);
                Wallet = BuildingFixture.Wallet(contracts, credits);
            }

            public BuildWorld World
            {
                get
                {
                    var world = BuildingFixture.World(Ground);
                    world.Water = Pond;
                    return world;
                }
            }

            public BuildCheck Check(BuildingKind kind, Vector3 aim) =>
                BuildRules.Check(BuildingFixture.Query(kind, aim, 0), Ledger, Sites, Wallet, World, Evaluate);

            public int Place(BuildingKind kind, Vector3 aim, out BuildCheck check) =>
                BuildRules.Place(BuildingFixture.Query(kind, aim, 0), Ledger, Sites, Wallet, World, Evaluate, Ground, out check);
        }

        [Test]
        public void PumpsAreBuiltWhereTheirIntakeReachesWater()
        {
            var shore = new Shore();
            // Flat ground 4 m from the pole, 8.7 m from the wet edge: the shore pump reaches the pond.
            int pump = shore.Place(BuildingKind.ShorePump, BuildingFixture.OnSphere(4), out var built);
            Assert.Greater(pump, 0, built.Reason);
            Assert.IsTrue(built.Intake.Found);
            var building = shore.Ledger.Find(pump);
            Assert.AreEqual(10 * Unit, building.Content.Capacity, "its tank is the building's content");
            Assert.AreEqual(0, building.Content.FreeFor(MaterialId.Stone), "water only");
            Assert.AreEqual(10 * Unit, building.Content.FreeFor(MaterialId.Water));
            Assert.AreEqual(1000000 - 60, shore.Wallet.Credits);

            // The same pump without water in reach, and without any water in the world.
            var far = shore.Check(BuildingKind.ShorePump, BuildingFixture.OnSphere(-30));
            Assert.AreEqual("place.needsWater", far.Reason);
            Assert.IsTrue(far.HasPose, "the ghost still shows");
            var world = BuildingFixture.World(shore.Ground);
            var none = BuildRules.Check(BuildingFixture.Query(BuildingKind.SuctionTower, BuildingFixture.OnSphere(-30), 0), shore.Ledger,
                shore.Sites, shore.Wallet, world, shore.Evaluate);
            Assert.AreEqual("place.needsWater", none.Reason);

            // The line sank below what a shore pump lifts: refused here, the tower still reaches.
            shore.Pond.Line = shore.Pond.Top(0) - 7;
            Assert.AreEqual("place.waterTooDeep", shore.Check(BuildingKind.ShorePump, BuildingFixture.OnSphere(-6)).Reason);
            Assert.IsTrue(shore.Check(BuildingKind.SuctionTower, BuildingFixture.OnSphere(-6)).Valid);
            // The ball tank needs no water.
            Assert.IsTrue(shore.Check(BuildingKind.BallTank, BuildingFixture.OnSphere(-30)).Valid);
        }

        [Test]
        public void TheFloatingPumpStandsOnTheWaterAndItsFootIsTheBed()
        {
            var shore = new Shore();
            Vector3 middle = shore.Pond.Ground(Pond.Offset);
            int id = shore.Place(BuildingKind.FloatPump, middle, out var check);
            Assert.Greater(id, 0, check.Reason);
            var pump = shore.Ledger.Find(id);
            Assert.IsTrue(shore.Sites.TryGet(pump.Address.Site, out var site));
            Vector3 foot = SurfaceGrid.Centre(site, pump.Address, pump.Cells, pump.Foot);
            Assert.AreEqual(shore.Pond.GroundRadius(foot.normalized), foot.magnitude, .25f, "saved at the bed");
            Assert.Greater(check.FloatLift, 5, "rides high above the bed");
            Assert.AreEqual(shore.Pond.Line - PumpRules.FloatDraft, check.Pose.position.magnitude, .15f, "shown on the water line (lifted along the site's up)");
            Assert.AreEqual(0ul, pump.Baseline, "no support baseline: it follows the water");
            Assert.AreEqual(SupportState.Carries, BuildRules.Support(id, shore.Ledger, shore.Sites, Matrix4x4.identity, shore.Ground, out _));
            Assert.IsTrue(check.Intake.Found);
            Assert.AreEqual(0, check.Intake.FloorFill, "in the middle it reaches the deepest point");

            // On land and in the shallows it is refused.
            Assert.AreEqual("place.needsDeepWater", shore.Check(BuildingKind.FloatPump, BuildingFixture.OnSphere(-30)).Reason);
            Assert.AreEqual("place.needsDeepWater", shore.Check(BuildingKind.FloatPump, shore.Pond.Ground(14)).Reason);
        }

        [Test]
        public void StatusAndUseFollowTheSavedState()
        {
            var shore = new Shore();
            int id = shore.Place(BuildingKind.ShorePump, BuildingFixture.OnSphere(4), out var check);
            var pump = shore.Ledger.Find(id);
            var works = Works(50);
            var spot = check.Intake;
            Assert.AreEqual(PumpStatus.Pumping, PumpRules.StatusOf(pump, works, spot));
            Assert.AreEqual(PumpStatus.NoWater, PumpRules.StatusOf(pump, works, new WaterIntakeSpot { Body = -1 }));
            double carry = 0;
            PumpRules.Advance(works, spot.Body, spot.FloorFill, pump.Content, 1e9, 10, ref carry);
            Assert.AreEqual(PumpStatus.Full, PumpRules.StatusOf(pump, works, spot));

            var pack = new HarvestInventory(4 * Unit);
            Assert.AreEqual(4 * Unit, BufferRules.Take(pump.Content, pack), "taking fills the backpack");
            Assert.AreEqual(6 * Unit, pump.Content.Amount);
            Assert.AreEqual(0, PumpRules.Store(pump, pack), "a pump never takes water back");
            Assert.AreEqual(PumpStatus.Pumping, PumpRules.StatusOf(pump, works, spot));

            shore.Ledger.SetSwitchedOff(id, true);
            Assert.AreEqual(PumpStatus.Paused, PumpRules.StatusOf(pump, works, spot));
            shore.Ledger.SetSwitchedOff(id, false);

            // Down to the pump's floor, then out of reach; an emptied body reads empty.
            var store = new HarvestInventory(1000 * Unit, MaterialId.Water);
            for (int i = 0; i < 20; i++)
            {
                PumpRules.Advance(works, spot.Body, spot.FloorFill, pump.Content, 1e9, 10, ref carry);
                pump.Content.TransferTo(store, MaterialId.Water);
            }
            Assert.AreEqual(PumpRules.FloorVolume(works.Capacity(0), spot.FloorFill), works.Remaining(0));
            Assert.AreEqual(PumpStatus.OutOfReach, PumpRules.StatusOf(pump, works, spot));
            works.Draw(0, long.MaxValue / 4);
            Assert.AreEqual(PumpStatus.Empty, PumpRules.StatusOf(pump, works, spot));

            // Ball tank: takes a water line (#239), gives to the backpack, takes backpack water when it is empty.
            int tankId = shore.Place(BuildingKind.BallTank, BuildingFixture.OnSphere(-10), out var tankCheck);
            Assert.Greater(tankId, 0, tankCheck.Reason);
            var tank = shore.Ledger.Find(tankId);
            var endpoint = new BuildingEndpoint(shore.Ledger, tankId, BuildingFixture.Wallet(0, 0));
            Assert.IsTrue(endpoint.Water && endpoint.Takes(MaterialId.Water));
            Assert.IsFalse(endpoint.Takes(MaterialId.Soil), "a ball tank takes water only");
            Assert.AreEqual(PumpRules.TankInputs, endpoint.MaxInputs);
            pump.Content.TryAdd(MaterialId.Water, 6 * Unit);
            Assert.AreEqual(6 * Unit, endpoint.Accept(pump.Content, MaterialId.Water, 6 * Unit));
            Assert.AreEqual(0, pump.Content.Amount);
            Assert.AreEqual(0, new WaterSource(shore.Ledger, id).Supply(new HarvestInventory(Unit), MaterialId.Water, Unit), "nothing left");
            Assert.IsTrue(new WaterSource(shore.Ledger, id).Water, "pumps feed water lines");
            var empty = new HarvestInventory(4 * Unit);
            Assert.AreEqual(4 * Unit, BufferRules.Take(tank.Content, empty));
            tank.Content.TransferTo(store, MaterialId.Water);
            Assert.AreEqual(4 * Unit, PumpRules.Store(tank, empty), "a tank takes the backpack's water");
            Assert.AreEqual(4 * Unit, tank.Content.Amount);
        }

        [Test]
        public void TanksAreABalanceLineAndHoldWaterOnly()
        {
            var shore = new Shore();
            int id = shore.Place(BuildingKind.ShorePump, BuildingFixture.OnSphere(4), out _);
            shore.Ledger.Find(id).Content.TryAdd(MaterialId.Water, 7 * Unit);
            var state = shore.Ledger.Capture();
            var sites = shore.Sites.Capture();
            Assert.AreEqual(7 * Unit, BuildingLedger.Holding(state, MaterialId.Water));
            Assert.IsTrue(BuildingLedger.Validate(state, sites, null, out string error), error);
            var copy = new BuildingLedger();
            copy.Restore(state, sites, null);
            Assert.AreEqual(7 * Unit, copy.Find(id).Content.AmountOf(MaterialId.Water));
            Assert.AreEqual(0, copy.Find(id).Content.FreeFor(MaterialId.Stone));

            state.buildings[0].content[(int)MaterialId.Water] = 0;
            state.buildings[0].content[(int)MaterialId.Stone] = Unit;
            Assert.IsFalse(BuildingLedger.Validate(state, sites, null, out _), "stone in a pump tank");
            state.buildings[0].content[(int)MaterialId.Stone] = 0;
            state.buildings[0].content[(int)MaterialId.Water] = 11 * Unit;
            Assert.IsFalse(BuildingLedger.Validate(state, sites, null, out _), "more than the tank holds");
        }

        [Test]
        public void TanksFeedChainHoppersWithWaterOnly()
        {
            var shore = new Shore();
            int id = shore.Place(BuildingKind.BallTank, BuildingFixture.OnSphere(-10), out var check);
            Assert.Greater(id, 0, check.Reason);
            var tank = shore.Ledger.Find(id);
            var source = new WaterSource(shore.Ledger, id) { OutletPosition = new Vector3(1, 2, 3) };
            Assert.AreEqual(id, source.SourceId);
            Assert.AreEqual(PumpRules.SupplyRange, source.SupplyRange);
            Assert.IsFalse(source.Available, "an empty tank feeds nothing");
            tank.Content.TryAdd(MaterialId.Water, 30 * Unit);
            Assert.IsTrue(source.Available);
            Assert.IsTrue(source.Holds(MaterialId.Water));
            Assert.IsFalse(source.Holds(MaterialId.Stone));
            var hopper = new HarvestInventory(10 * Unit);
            Assert.AreEqual(0, source.Supply(hopper, MaterialId.Stone, long.MaxValue));
            Assert.AreEqual(10 * Unit, source.Supply(hopper, MaterialId.Water, long.MaxValue), "what fits");
            Assert.AreEqual(20 * Unit, tank.Content.Amount, "moved, never copied");
            Assert.AreEqual(2 * Unit, source.Supply(new HarvestInventory(10 * Unit), MaterialId.Water, 2 * Unit));
            // A switched-off tank still hands out what it holds; a moving one does not.
            Assert.IsTrue(shore.Ledger.SetSwitchedOff(id, true));
            Assert.IsTrue(source.Available);
            shore.Ledger.Restore(new BuildingsSnapshot { nextId = id + 1 }, shore.Sites.Capture(), null);
            Assert.IsNull(source.Current, "gone with its building");
            Assert.AreEqual(0, source.Supply(new HarvestInventory(10 * Unit), MaterialId.Water, long.MaxValue));
        }

        [Test]
        public void ShorePumpsAreLimitedByContracts()
        {
            var entry = BuildingCatalog.Get(BuildingKind.ShorePump);
            Assert.AreEqual("pump", entry.Id, "the entry keeps its id (hotbar pins, texts, icon)");
            Assert.IsTrue(entry.IsGrid);
            Assert.AreEqual(1, BuildingCatalog.Limit(entry, StageGate.Suction, -1));
            Assert.AreEqual(2, BuildingCatalog.Limit(entry, StageGate.Workshop, -1));
            Assert.AreEqual(4, BuildingCatalog.Limit(entry, StageGate.GreatEbb, -1));
            Assert.AreEqual(4, BuildingCatalog.MaxLimit(entry));
            var shore = new Shore(StageGate.Suction);
            Assert.Greater(shore.Place(BuildingKind.ShorePump, BuildingFixture.OnSphere(4), out _), 0);
            Assert.AreEqual(0, shore.Place(BuildingKind.ShorePump, BuildingFixture.OnSphere(4, 8), out var second));
            Assert.AreEqual("place.limit", second.Reason);
            Assert.AreEqual(1, second.Argument);
            Assert.AreEqual("place.lockedAfter", shore.Check(BuildingKind.FloatPump, shore.Pond.Ground(Pond.Offset)).Reason);
        }

        [Test]
        public void FullExpansionEmptiesTheSeaInAboutHalfAnHour()
        {
            var water = AssetDatabase.LoadAssetAtPath<WaterSettings>("Assets/_Game/ScriptableObjects/WaterAndPump.asset");
            Assert.NotNull(water);
            float perMinute = 0;
            foreach (var kind in new[] { BuildingKind.ShorePump, BuildingKind.FloatPump, BuildingKind.SuctionTower })
            {
                var entry = BuildingCatalog.Get(kind);
                perMinute += BuildingCatalog.MaxLimit(entry) * PumpRules.CubicMetresPerMinute(kind, entry.Tiers - 1, 1);
            }
            Assert.AreEqual(9900, perMinute, 1e-2f, "4 shore pumps, 3 floating pumps, 2 towers, hub level 2");
            float minutes = water.SeaCubicMetres / perMinute;
            Assert.GreaterOrEqual(minutes, 20);
            Assert.LessOrEqual(minutes, 35);
            Assert.GreaterOrEqual(BeamTiers.CubicMetresPerMinute(BeamTiers.MkIV, .5f, true), perMinute, "one Mk IV water line carries all of it");
            // The mountain lake with the first pump alone: four minutes.
            Assert.AreEqual(4, water.LakeCubicMetres / (float)PumpRules.CubicMetresPerMinute(BuildingKind.ShorePump, 0), 1e-3f);
        }

        [Test]
        public void Version21MovesTheOldPumpIntoCreditsAndItsTankBackIntoTheLake()
        {
            int slots = HarvestInventory.MaterialSlots;
            ExpeditionSnapshot Old(WaterSnapshot water) => new ExpeditionSnapshot
            {
                version = 21, host = new MinerSnapshot { amounts = new long[slots] }, guest = new MinerSnapshot { amounts = new long[slots] },
                freight = new FreightSnapshot { deliveredByMaterial = new long[slots], loadsByMaterial = new long[slots], credits = 100 },
                water = water
            };
            // 20 m³ drawn: 13 delivered, 7 still in the tank. The tank flows back, so 13 stay drawn.
            var state = Old(new WaterSnapshot { reservoirRemaining = 380 * Unit, pump = PumpState.Pumping, tank = 7 * Unit, timer = .4f });
            state.freight.deliveredByMaterial[(int)MaterialId.Water] = 13 * Unit;
            long before = state.Booked(MaterialId.Water);
            state.Upgrade(TestFreight.Act1());
            Assert.AreEqual(ExpeditionSnapshot.CurrentVersion, state.version);
            Assert.AreEqual(37, ExpeditionSnapshot.CurrentVersion, "21 → 22 (water bodies) → 23 (crew seats) → 24 (linked logistics) → 25 (water lines) → 26 (vehicle modes) → 27 (chain ids) → 28 (storage rules) → 29 (cargo dock) → 30 (mast starts) → 31 (orbital cannon) → 32 (excavation sites, flora) → 33 (stage list, sea plan, licences) → 34 (sorter modes, sea bed) → 35 (construction frames) → 36 (furniture, doors) → 37 (wider construction frames)");
            Assert.IsNull(state.water);
            Assert.AreEqual(13 * Unit, WaterWorks.Drawn(state.waterWorks));
            Assert.AreEqual(before, 13 * Unit, "the old tank was never a booked line of its own here");
            Assert.AreEqual(WaterWorks.Drawn(state.waterWorks), state.Booked(MaterialId.Water), "drawn = booked: the balance holds");
            Assert.AreEqual(160, state.freight.credits, "the pump's 60 credits come back");

            // No pump built: nothing to refund. An untouched lake: no water state at all.
            var unbuilt = Old(new WaterSnapshot { reservoirRemaining = 400 * Unit, pump = PumpState.NotBuilt });
            unbuilt.Upgrade(TestFreight.Act1());
            Assert.AreEqual(100, unbuilt.freight.credits);
            Assert.AreEqual(0, WaterWorks.Drawn(unbuilt.waterWorks));
            var untouched = Old(null);
            untouched.Upgrade(TestFreight.Act1());
            Assert.IsNull(untouched.waterWorks);
            Assert.AreEqual(100, untouched.freight.credits);

            // A retuned lake volume: the running game's value decides, never below zero.
            var retuned = Old(new WaterSnapshot { reservoirRemaining = 380 * Unit, pump = PumpState.Stopped });
            retuned.Upgrade(TestFreight.Act1(), null, 300 * Unit);
            Assert.AreEqual(0, WaterWorks.Drawn(retuned.waterWorks));
            Assert.DoesNotThrow(() => WaterWorks.Validate(state.waterWorks, new[] { 400 * Unit, 250 * Unit, 240000 * Unit }));
        }
    }
}
