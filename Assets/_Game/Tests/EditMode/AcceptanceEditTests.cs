using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Buildings;
using PlanetHarvest.Core;
using PlanetHarvest.Logistics;
using PlanetHarvest.Machines;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Progression;
using PlanetHarvest.Vehicles;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Acceptance tests of the build-mode and logistics plan (§10, T01-T12), pure part. Only the expectations that the
    /// existing EditMode tests do not cover yet are here:
    /// T02 (guest preview and host decision on two separate replicas), T05 (field B through a Mk II chain) and T12
    /// (a version-17 save with chain and vehicles). Everything else is covered elsewhere or in
    /// <c>AcceptancePlayTests</c>.
    /// </summary>
    public class AcceptanceEditTests
    {
        private const long Unit = HarvestInventory.CubicMetre;
        private const float Tick = .05f;

        // ------------------------------------------------------------------ T02

        /// <summary>One machine of a coop session: its own sites, ledger and wallet on the same test sphere.</summary>
        private sealed class Machine
        {
            public readonly SphereGround Ground = new SphereGround();
            public readonly BuildSites Sites = BuildingFixture.Sites();
            public readonly BuildingLedger Ledger = new BuildingLedger();
            public readonly EarthFreight Wallet = BuildingFixture.Wallet(16, 100000);
            public readonly Func<PlacementRequest, PlacementResult> Evaluate;

            public Machine() => Evaluate = BuildingFixture.Evaluator(Ground);

            public BuildWorld World => BuildingFixture.World(Ground);

            public BuildCheck Check(in BuildQuery query) => BuildRules.Check(query, Ledger, Sites, Wallet, World, Evaluate);

            public int Place(in BuildQuery query, out BuildCheck check) =>
                BuildRules.Place(query, Ledger, Sites, Wallet, World, Evaluate, Ground, out check);
        }

        /// <summary>What the guest sends: its query plus the address its own preview showed (BuildingRegistry.TryPlace).</summary>
        private static BuildQuery Sent(BuildQuery query, in BuildCheck preview)
        {
            query.HasExpected = true;
            query.Expected = preview.Address;
            return query;
        }

        [Test]
        public void T02_GuestPreviewAndHostResultShareTheCellAndAChangedGridBooksNothing()
        {
            var host = new Machine();
            var guest = new Machine();

            // 1. Unchanged grid: inside site 0 and at an aim that founds a new site. The guest previews on its replica,
            // the host decides on its own state with the guest's expected address.
            var aims = new[]
            {
                BuildingFixture.OnGround(BuildingFixture.Site(guest.Sites), new Vector2(10.6f, 21.3f)),
                BuildingFixture.OnSphere(200)
            };
            foreach (var aim in aims)
            {
                var query = BuildingFixture.Query(BuildingKind.Buffer, aim, 1);
                var preview = guest.Check(query);
                Assert.IsTrue(preview.Valid, $"guest preview at {aim}: {preview.Reason}");
                Assert.IsTrue(preview.HasPose, "the green ghost has a pose");
                var sent = Sent(query, preview);
                long credits = host.Wallet.Credits;

                int id = host.Place(sent, out var placed);
                Assert.Greater(id, 0, $"host refused the guest's build at {aim}: {placed.Reason}");
                Assert.AreEqual(preview.Address, placed.Address, "guest preview and host result are the same cell");
                Assert.AreEqual(preview.FoundsSite, placed.FoundsSite, "both agree on founding a site");
                Assert.IsTrue(BuildRules.TryPose(host.Ledger.Find(id), host.Sites, Matrix4x4.identity, out var pose));
                Assert.Less(Vector3.Distance(preview.Pose.position, pose.position), .001f,
                    $"host pose deviates {Vector3.Distance(preview.Pose.position, pose.position) * 1000:F3} mm from the guest's ghost");
                Assert.Less(Quaternion.Angle(preview.Pose.rotation, pose.rotation), .01f, "same orientation as the ghost");
                Assert.AreEqual(credits - preview.Price, host.Wallet.Credits, "booked exactly once on the host");

                // The guest replica receives the same building (state sync); here it applies the same decision.
                Assert.Greater(guest.Place(sent, out var mirrored), 0, mirrored.Reason);
                Assert.AreEqual(placed.Address, mirrored.Address, "the replica stays identical to the host");
            }
            Assert.AreEqual(host.Sites.Count, guest.Sites.Count);
            Assert.AreEqual(host.Ledger.Count, guest.Ledger.Count);

            // 2. Changed grid: the guest previews a founding aim; before its intent arrives, the host founds a site
            // 7 m away with another building. The same aim now snaps into the host's new site at another cell.
            Vector3 hostAim = BuildingFixture.OnSphere(-200);
            Vector3 guestAim = BuildingFixture.OnSphere(-200, 7);
            var guestQuery = BuildingFixture.Query(BuildingKind.Buffer, guestAim, 0);
            var stale = guest.Check(guestQuery);
            Assert.IsTrue(stale.Valid, stale.Reason);
            Assert.IsTrue(stale.FoundsSite, "precondition: the guest's ghost founds a site of its own");

            int hostBuilding = host.Place(BuildingFixture.Query(BuildingKind.Survey, hostAim, 0), out var founded);
            Assert.Greater(hostBuilding, 0, founded.Reason);
            Assert.IsTrue(founded.FoundsSite, "precondition: the host founded a site near the guest's aim");

            long before = host.Wallet.Credits;
            int buildings = host.Ledger.Count, sites = host.Sites.Count;
            var request = Sent(guestQuery, stale);
            var answer = host.Check(request);
            Assert.AreEqual("place.gridChanged", answer.Reason, "the host refuses a result that differs from the guest's ghost");
            Assert.AreNotEqual(stale.Address, answer.Address, "the grid really changed under the aim");
            Assert.AreEqual(0, host.Place(request, out var refused), "nothing is built");
            Assert.AreEqual("place.gridChanged", refused.Reason);
            Assert.AreEqual(before, host.Wallet.Credits, "a refused build books nothing");
            Assert.AreEqual(buildings, host.Ledger.Count);
            Assert.AreEqual(sites, host.Sites.Count, "no site is founded for a refused build");

            // A fresh preview on the updated grid is accepted again.
            var fresh = Sent(guestQuery, host.Check(guestQuery));
            Assert.Greater(host.Place(fresh, out var accepted), 0, accepted.Reason);
        }

        // ------------------------------------------------------------------ T05

        private sealed class Sink : IBeamSink
        {
            public readonly HarvestInventory Store = new HarvestInventory(1000000 * Unit);

            public long Accept(HarvestInventory source, MaterialId material, long volume) => source.TransferTo(Store, material, volume);
        }

        private static BeamChain Chain(params int[] tiers)
        {
            var chain = new BeamChain(6, 4, .5f);
            Assert.IsTrue(chain.TrySetTier(0, tiers[0]));
            for (int i = 1; i < tiers.Length; i++) chain.AddSegment(tiers[i]);
            return chain;
        }

        private static void Unload(HarvestInventory hopper, BeamChain chain)
        {
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++) hopper.TransferTo(chain.Hopper, (MaterialId)m);
        }

        [Test]
        public void T05_AMkTwoChainLimitsTheSweeperAndThePrecisionRobotIsClearlySlower()
        {
            // Plan 5.2: the sweeper digs 900 m³/min, the Mk II chain carries 480 m³/min and is the bottleneck until
            // everything arrived at the target (± 10 %).
            var chain = Chain(BeamTiers.MkII, BeamTiers.MkII, BeamTiers.MkII);
            // BeamChain.CubicMetresPerMinute is the measured delivery (0 before the first step); the capacity is the tier's.
            Assert.AreEqual(480f, BeamTiers.CubicMetresPerMinute(BeamTiers.MkII, .5f), .01f, "precondition: a Mk II chain carries 480 m³/min");
            // Field B of the plan was 32 × 32 × 2 m; a sweeper zone of 8 fields with 4 m depth holds about the same per metre.
            var terrain = new VoxelData(200);
            var grid = RobotRun.Grid();
            var sweeper = RobotRun.Place(RobotCatalog.Sweeper, grid, terrain, Vector3.up, 8, 4);
            int field = RobotRun.Cells(grid, sweeper.Zone, 196, 300, terrain.IsSolid).Count;
            var sink = new Sink();
            var mined = new List<Vector3Int>();
            float seconds = 0;
            bool sawBacklog = false;
            while (sink.Store.Amount < field * Unit && seconds < 3600)
            {
                RobotRun.Step(sweeper, terrain, mined, Tick);
                Unload(sweeper.Hopper, chain);
                chain.Advance(Tick, sink);
                seconds += Tick;
                sawBacklog |= sweeper.State == RobotState.Full;
                Assert.AreEqual(terrain.RemovedCount * Unit, sweeper.Hopper.Amount + chain.Hopper.Amount + chain.Lane.Amount + sink.Store.Amount,
                    $"{seconds:F2} s: every removed cubic metre is booked once");
            }
            Assert.AreEqual(field, terrain.RemovedCount, "the whole field is dug");
            Assert.AreEqual(field * Unit, sink.Store.Amount, "everything arrived at the target");
            float target = field / 480f * 60f;
            Assert.AreEqual(target, seconds, target * .1f, $"sweeper with Mk II: {seconds / 60:F2} min, chain limit {target / 60:F2} min ± 10 %");
            Assert.IsTrue(sawBacklog, "the chain is slower than the sweeper: its hopper backs up");

            // Precision robot through the same chain: its own rate (240 m³/min) is the limit, half as fast as the chain.
            var precisionChain = Chain(BeamTiers.MkII, BeamTiers.MkII, BeamTiers.MkII);
            var precisionSink = new Sink();
            var unitTerrain = new VoxelData(200);
            var unit = RobotRun.Place(RobotCatalog.Precision, grid, unitTerrain, Vector3.up, 2, 8);
            int zone = RobotRun.Cells(grid, unit.Zone, 192, 300, unitTerrain.IsSolid).Count;
            float area = 0;
            while (precisionSink.Store.Amount < zone * Unit && area < 3600)
            {
                RobotRun.Step(unit, unitTerrain, mined, Tick);
                Unload(unit.Hopper, precisionChain);
                precisionChain.Advance(Tick, precisionSink);
                area += Tick;
            }
            Assert.AreEqual(zone * Unit, precisionSink.Store.Amount, "one precision zone arrived completely");
            float own = zone / RobotCatalog.PrecisionRate * 60;
            Assert.AreEqual(own, area, own * .1f + 6, $"precision zone: {area / 60:F2} min at its own rate {own / 60:F2} min");
            Assert.Greater(area / zone, 1.8f * seconds / field, "the precision robot is clearly slower per cubic metre");
            Debug.Log($"[QA] T05 mit Mk II: Flächenräumer {field} m³ in {seconds / 60:F2} min (Kette {target / 60:F2}), Präzision {zone} m³ in {area / 60:F2} min");
        }

        // ------------------------------------------------------------------ T12

        private static long[] Content(params (MaterialId material, long cubicMetres)[] amounts)
        {
            var content = new long[HarvestInventory.MaterialSlots];
            foreach (var (material, cubicMetres) in amounts) content[(int)material] += cubicMetres * Unit;
            return content;
        }

        /// <summary>A version-17 save: two contracts, a chain with packets and hopper load, two vehicles.</summary>
        private static ExpeditionSnapshot Version17WithEquipment(FreightProgram program)
        {
            var freight = new EarthFreight(program).Capture();
            freight.credits = 70;
            freight.deliveredByMaterial[(int)MaterialId.Soil] = 40 * Unit;
            freight.deliveredByMaterial[(int)MaterialId.Stone] = 40 * Unit;
            freight.deliveredByMaterial[(int)MaterialId.IronOre] = 10 * Unit;
            freight.loadsByMaterial[(int)MaterialId.Stone] = 3 * Unit;

            var slots = new MaterialId[2 * 4];
            slots[1] = MaterialId.Stone;
            slots[2] = MaterialId.Stone;
            slots[5] = MaterialId.Soil;
            var line = new BeamLineSnapshot
            {
                nodes = new[] { new Vector3(0, 500, 0), new Vector3(0, 500, 7), new Vector3(0, 500, 14) },
                yaws = new[] { 0f, 15f, 30f },
                foundations = new[] { .2f, .1f, 0f },
                port = 2,
                chain = new BeamChainSnapshot
                {
                    segments = 2, slots = slots, hopper = Content((MaterialId.Stone, 4)), timer = .25f
                }
            };

            var host = new MinerSnapshot();
            host.amounts[(int)MaterialId.Stone] = 5 * Unit;
            return new ExpeditionSnapshot
            {
                version = 17, host = host, guest = new MinerSnapshot(), freight = freight,
                logistics = new BeamNetworkSnapshot { lines = new[] { line }, active = -1, license = 0 },
                vehicles = new[]
                {
                    new VehicleSnapshot { owned = true, position = new Vector3(3, 500, 3), cargo = Content((MaterialId.Stone, 6), (MaterialId.CopperOre, 1)), level = 1 },
                    new VehicleSnapshot { owned = true, position = new Vector3(-3, 500, 3), level = 2 }
                }
            };
        }

        [Test]
        public void T12_AVersion17SaveWithChainAndVehiclesLoadsWithoutLossAndWithTheWorkshopGrant()
        {
            var program = TestFreight.Act1();
            var state = Version17WithEquipment(program);
            Assert.AreEqual(2, ContractLedger.CountCompleted(program, state.freight.deliveredByMaterial), "precondition: two contracts");
            var materials = new[] { MaterialId.Soil, MaterialId.Stone, MaterialId.IronOre, MaterialId.CopperOre, MaterialId.Quartz };
            var extracted = new long[HarvestInventory.MaterialSlots];
            foreach (var material in materials) extracted[(int)material] = state.Booked(material);
            Assert.AreEqual((40 + 3 + 5 + 4 + 2 + 6) * Unit, extracted[(int)MaterialId.Stone], "precondition: stone in every container");
            Assert.DoesNotThrow(() => state.ValidateBalance(program, extracted));

            state.Upgrade(program);

            Assert.AreEqual(PlanetHarvest.Core.ExpeditionSnapshot.CurrentVersion, state.version, "every step up to the current version");
            Assert.AreEqual(ExpeditionSnapshot.CurrentVersion, state.version);
            Assert.IsTrue(state.workshopGrant, "two contracts: the workshop grant is paid");
            Assert.AreEqual(ExpeditionSnapshot.WorkshopGrantCredits, state.migrationGrant);
            // Contract 3 asks for copper and soil: the 3 m³ stone waiting in the container are sold (43 instead of 40 m³ in orbit).
            Assert.AreEqual(70 + 7 + ExpeditionSnapshot.WorkshopGrantCredits, state.freight.credits);
            Assert.AreEqual(2, state.freight.stage);
            Assert.AreEqual(43 * Unit, state.freight.deliveredByMaterial[(int)MaterialId.Stone]);
            Assert.AreEqual(0, state.freight.loadsByMaterial[(int)MaterialId.Stone]);
            Assert.AreEqual(10 * Unit, state.freight.advanceByMaterial[(int)MaterialId.Soil], "20 m³ soil were left over, contract 3 asks for 10");
            Assert.IsNull(EarthFreight.Check(program, state.freight));
            Assert.GreaterOrEqual(state.freight.credits, BuildingCatalog.Get(BuildingKind.Workshop).Price(0),
                "the grant pays for the workshop");
            Assert.DoesNotThrow(() => state.ValidateBuildState(500, program));

            // Save file and network use JsonUtility: the upgraded state survives the round trip without loss.
            var copy = JsonUtility.FromJson<ExpeditionSnapshot>(JsonUtility.ToJson(state));
            foreach (var material in materials)
                Assert.AreEqual(extracted[(int)material], copy.Booked(material), $"{material}: nothing lost in the migration");
            Assert.DoesNotThrow(() => copy.ValidateBalance(program, extracted));

            // Chain: layout, port, packets and hopper; tiers and volumes are absent (= Mk I, 1 m³ per packet).
            Assert.AreEqual(1, copy.logistics.lines.Length);
            var line = copy.logistics.lines[0];
            Assert.AreEqual(3, line.nodes.Length);
            Assert.AreEqual(new Vector3(0, 500, 14), line.nodes[2]);
            Assert.AreEqual(30f, line.yaws[2]);
            Assert.AreEqual(2, line.port);
            Assert.DoesNotThrow(() => BeamChain.Validate(line.chain, 6 * Unit, 4, .5f));
            var restored = new BeamChain(6, 4, .5f);
            restored.Restore(line.chain);
            Assert.AreEqual(3, restored.NodeCount);
            for (int node = 0; node < restored.NodeCount; node++)
                Assert.AreEqual(BeamTiers.MkI, restored.NodeTier(node), $"node {node}: a version-17 chain is Mk I");
            Assert.AreEqual(4 * Unit, restored.Hopper.AmountOf(MaterialId.Stone));
            Assert.AreEqual(2 * Unit, restored.Lane.AmountOf(MaterialId.Stone));
            Assert.AreEqual(Unit, restored.Lane.AmountOf(MaterialId.Soil));
            Assert.AreEqual(3, restored.LumpCount);

            // Robots: worlds of these versions are refused by their world id anyway; their old work areas are not carried over.
            Assert.IsTrue(copy.fleet == null || copy.fleet.Length == 0);
            Assert.IsTrue(copy.precision == null || copy.precision.Length == 0);

            // Vehicles: ownership, level and cargo.
            Assert.AreEqual(2, copy.vehicles.Length);
            Assert.IsTrue(copy.vehicles[0].owned && copy.vehicles[1].owned);
            Assert.AreEqual((1, 2), (copy.vehicles[0].level, copy.vehicles[1].level));
            Assert.AreEqual(6 * Unit, copy.vehicles[0].cargo[(int)MaterialId.Stone]);
            Assert.AreEqual(0, copy.vehicles[0].order, "no build order after the migration");

            // New version-18 content is empty and the grant is not paid twice.
            Assert.IsTrue(copy.buildings == null || copy.buildings.buildings == null || copy.buildings.buildings.Length == 0,
                "no buildings before version 18");
            Assert.AreEqual(0, SalvageCapsules.Holding(copy.capsules, MaterialId.Stone));
            copy.Upgrade(program);
            Assert.AreEqual(70 + 7 + ExpeditionSnapshot.WorkshopGrantCredits, copy.freight.credits, "grant and sale are paid exactly once");
        }
    }
}
