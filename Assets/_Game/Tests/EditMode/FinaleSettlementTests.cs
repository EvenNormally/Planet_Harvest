using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Buildings;
using PlanetHarvest.Drones;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Progression;
using PlanetHarvest.Vehicles;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Finale settlement F1 (Plan §8): every buffer of the automation (drones, robots, beam chains, building stores,
    /// salvage capsules, vehicle holds) is delivered once through the direct delivery; material outside the freight
    /// program stays where it is; the material balance holds (before = at the cannon + rest), and a second run books nothing.
    /// </summary>
    public class FinaleSettlementTests
    {
        private const long Unit = HarvestInventory.CubicMetre;
        private const float Radius = 500;

        private static readonly MaterialId[] Checked =
            { MaterialId.Soil, MaterialId.Stone, MaterialId.IronOre, MaterialId.CopperOre, MaterialId.Crystal };

        /// <summary>Every container of the test world.</summary>
        private sealed class World
        {
            public FreightProgram Program;
            public EarthFreight Freight;
            public DroneFleetState Drones;
            public HarvestInventory RobotHopper, VehicleHold, Catcher;
            public BeamChain Chain;
            public BuildingLedger Buildings;
            public SalvageCapsules Capsules;

            public List<HarvestInventory> Buffers()
            {
                var list = new List<HarvestInventory>();
                for (int i = 0; i < Drones.Count; i++) list.Add(Drones[i].Buffer);
                list.Add(RobotHopper);
                list.Add(null); // a missing robot or vehicle is skipped
                list.Add(VehicleHold);
                return list;
            }

            /// <summary>Volume of a material still held in any container (not delivered).</summary>
            public long Held(MaterialId material) =>
                Drones.Holding(material) + RobotHopper.AmountOf(material) + VehicleHold.AmountOf(material) +
                Chain.Hopper.AmountOf(material) + Chain.Lane.AmountOf(material) + Buildings.Holding(material) +
                Capsules.Holding(material) + Catcher.AmountOf(material);

            /// <summary>Volume of a material the cannon holds or has sent up: stage container, arm, barrel, orbit.</summary>
            public long AtCannon(MaterialId material) => Freight.StageLoad(material) + Freight.Chambered(material) +
                (Freight.Flying == material && !Freight.Returning ? Freight.CabinLoad : 0) + Freight.Delivered(material);

            public long Total(MaterialId material) => Held(material) + AtCannon(material);

            /// <summary>The scene order of <see cref="FinaleSettlement.Run"/> without the scene: drain the chain, then settle.</summary>
            public long Settle()
            {
                long delivered = 0;
                long drained = Chain.DrainTo(Catcher, Program);
                delivered += FinaleSettlement.SettleAll(Freight, Buffers(), Catcher, null, Buildings, Capsules);
                Assert.GreaterOrEqual(drained, 0);
                return delivered;
            }
        }

        private static World Build()
        {
            var program = TestFreight.Act1();
            var world = new World
            {
                Program = program,
                Freight = new EarthFreight(program),
                Drones = new DroneFleetState(),
                RobotHopper = new HarvestInventory(20 * Unit),
                VehicleHold = new HarvestInventory(20 * Unit),
                Catcher = new HarvestInventory(1000 * Unit),
                Chain = new BeamChain(6, 4, .5f),
                Buildings = new BuildingLedger(),
                Capsules = new SalvageCapsules()
            };
            // Drones: a level-1 hangar, the first drone holds stone and iron ore.
            Assert.IsTrue(world.Drones.SetHangar(4, 0, Vector3.up * (Radius + 4)));
            Assert.IsTrue(world.Drones[0].Buffer.TryAdd(MaterialId.Stone, 3 * Unit));
            Assert.IsTrue(world.Drones[0].Buffer.TryAdd(MaterialId.IronOre, Unit));
            // Robot hopper with soil and crystal (crystal is outside the act-1 program).
            Assert.IsTrue(world.RobotHopper.TryAdd(MaterialId.Soil, 4 * Unit));
            Assert.IsTrue(world.RobotHopper.TryAdd(MaterialId.Crystal, 2 * Unit));
            // Vehicle hold.
            Assert.IsTrue(world.VehicleHold.TryAdd(MaterialId.Stone, 2 * Unit));
            // Beam chain: packets in the beam and a rest in the hopper, one crystal lump among them.
            world.Chain.AddSegment();
            Assert.IsTrue(world.Chain.Hopper.TryAdd(MaterialId.Stone, 3 * Unit));
            Assert.IsTrue(world.Chain.Hopper.TryAdd(MaterialId.Crystal, Unit));
            world.Chain.Advance(1.5f, null);
            Assert.Greater(world.Chain.Lane.Amount, 0, "precondition: packets travel in the beam");
            // Building store (buffer) with stone and iron ore on site 0.
            var sites = new BuildSites(Radius);
            Assert.IsTrue(sites.Reset(Vector3.up * Radius, Vector3.forward));
            var buffer = new BuildingSnapshot
            {
                id = 1, kind = (int)BuildingKind.Buffer, address = new GridAddress(0, new Vector2Int(4, 4), 0), foot = -.25f,
                content = new long[HarvestInventory.MaterialSlots]
            };
            buffer.content[(int)MaterialId.Stone] = 30 * Unit;
            buffer.content[(int)MaterialId.IronOre] = 5 * Unit;
            world.Buildings.Restore(new BuildingsSnapshot { nextId = 2, buildings = new[] { buffer } }, sites.Capture(), program);
            Assert.AreEqual(30 * Unit, world.Buildings.Holding(MaterialId.Stone), "precondition");
            // Salvage capsule with stone and crystal.
            var leftover = new HarvestInventory(10 * Unit);
            Assert.IsTrue(leftover.TryAdd(MaterialId.Stone, 2 * Unit));
            Assert.IsTrue(leftover.TryAdd(MaterialId.Crystal, Unit));
            Assert.GreaterOrEqual(world.Capsules.Drop(Vector3.up * (Radius + 2), leftover), 1);
            return world;
        }

        [Test]
        public void EveryProgramCubicMetreIsDeliveredOnceAndTheRestStays()
        {
            var world = Build();
            var before = new Dictionary<MaterialId, long>();
            foreach (var material in Checked) before[material] = world.Total(material);
            Assert.AreEqual(3 * Unit + 2 * Unit + 3 * Unit + 30 * Unit + 2 * Unit, before[MaterialId.Stone], "precondition");
            Assert.AreEqual(4 * Unit, before[MaterialId.Crystal], "precondition");

            long delivered = world.Settle();

            // Program material: all of it handed to the cannon, nothing left in any buffer. The running stage takes its
            // part first (12 m³ stone, 4 of 20 m³ soil), the rest is in orbit at once.
            Assert.AreEqual(40 * Unit, world.AtCannon(MaterialId.Stone));
            Assert.AreEqual(28 * Unit, world.Freight.Delivered(MaterialId.Stone));
            Assert.AreEqual(MaterialId.Stone, world.Freight.Flying);
            Assert.AreEqual(12 * Unit, world.Freight.CabinLoad);
            Assert.AreEqual(6 * Unit, world.Freight.Delivered(MaterialId.IronOre));
            Assert.AreEqual(4 * Unit, world.Freight.StageLoad(MaterialId.Soil));
            Assert.AreEqual(0, world.Freight.Delivered(MaterialId.Soil));
            Assert.AreEqual(50 * Unit, delivered);
            Assert.AreEqual(50 * Unit, TestFreight.Booked(world.Freight));
            foreach (var material in new[] { MaterialId.Soil, MaterialId.Stone, MaterialId.IronOre })
                Assert.AreEqual(0, world.Held(material), material + " left in a container");
            // Outside the program: stays booked where it was.
            Assert.AreEqual(0, world.Freight.Delivered(MaterialId.Crystal));
            Assert.AreEqual(2 * Unit, world.RobotHopper.AmountOf(MaterialId.Crystal));
            Assert.AreEqual(Unit, world.Chain.Hopper.AmountOf(MaterialId.Crystal) + world.Chain.Lane.AmountOf(MaterialId.Crystal));
            Assert.AreEqual(Unit, world.Capsules.Holding(MaterialId.Crystal));
            Assert.AreEqual(1, world.Capsules.Count, "the capsule keeps its crystal");
            Assert.AreEqual(0, world.Catcher.Amount, "the catcher passes everything on");
            // Balance: before = at the cannon + rest, per material.
            foreach (var material in Checked) Assert.AreEqual(before[material], world.Total(material), material.ToString());
            Assert.AreEqual(0, world.Freight.Credits, "B-06: device volume pays nothing");
        }

        [Test]
        public void ASecondSettlementBooksNothing()
        {
            var world = Build();
            world.Settle();
            long stone = world.Freight.Delivered(MaterialId.Stone), booked = TestFreight.Booked(world.Freight);
            long credits = world.Freight.Credits;
            Assert.AreEqual(0, world.Settle());
            Assert.AreEqual(stone, world.Freight.Delivered(MaterialId.Stone));
            Assert.AreEqual(booked, TestFreight.Booked(world.Freight));
            Assert.AreEqual(credits, world.Freight.Credits);
        }

        [Test]
        public void SettlementPaysNoVolumeCredits()
        {
            // Neither what goes into the stage container nor what goes straight up pays per volume.
            var program = TestFreight.Act1();
            var freight = new EarthFreight(program);
            long credits = freight.Credits;
            var pack = new HarvestInventory(10 * Unit);
            Assert.IsTrue(pack.TryAdd(MaterialId.Stone, Unit));
            Assert.IsTrue(pack.TryAdd(MaterialId.IronOre, 2 * Unit));
            Assert.AreEqual(3 * Unit, FinaleSettlement.Settle(freight, new[] { pack }));
            Assert.AreEqual(Unit, freight.StageLoad(MaterialId.Stone));
            Assert.AreEqual(0, freight.ValueOf(MaterialId.Stone), "nor will it pay with the shot");
            Assert.AreEqual(2 * Unit, freight.Delivered(MaterialId.IronOre));
            Assert.AreEqual(credits, freight.Credits);
        }

        [Test]
        public void PureSettleSkipsMissingBuffersAndForeignMaterial()
        {
            var freight = new EarthFreight(TestFreight.Act1());
            var pack = new HarvestInventory(10 * Unit);
            Assert.IsTrue(pack.TryAdd(MaterialId.Soil, 2 * Unit));
            Assert.IsTrue(pack.TryAdd(MaterialId.Crystal, Unit));
            Assert.AreEqual(2 * Unit, FinaleSettlement.Settle(freight, new[] { null, pack }));
            Assert.AreEqual(Unit, pack.Amount);
            Assert.AreEqual(Unit, pack.AmountOf(MaterialId.Crystal));
            Assert.AreEqual(0, FinaleSettlement.Settle(freight, new[] { pack }));
            Assert.AreEqual(0, FinaleSettlement.Settle(null, new[] { pack }));
            Assert.AreEqual(0, FinaleSettlement.Settle(freight, null));
        }

        [Test]
        public void ChainDrainKeepsForeignPacketsAndUnblocks()
        {
            var program = TestFreight.Act1();
            var chain = new BeamChain(6, 4, .5f);
            chain.AddSegment();
            Assert.IsTrue(chain.Hopper.TryAdd(MaterialId.Crystal, Unit));
            Assert.IsTrue(chain.Hopper.TryAdd(MaterialId.Soil, 4 * Unit));
            chain.Advance(20, null);
            Assert.IsTrue(chain.Blocked, "precondition: an unconnected chain backs up");
            int revision = chain.Revision;
            var into = new HarvestInventory(100 * Unit);
            Assert.AreEqual(4 * Unit, chain.DrainTo(into, program));
            Assert.AreEqual(4 * Unit, into.AmountOf(MaterialId.Soil));
            Assert.AreEqual(Unit, chain.Hopper.AmountOf(MaterialId.Crystal) + chain.Lane.AmountOf(MaterialId.Crystal));
            Assert.AreEqual(0, chain.Hopper.AmountOf(MaterialId.Soil) + chain.Lane.AmountOf(MaterialId.Soil));
            for (int i = 0; i < chain.SlotCount; i++)
                Assert.IsTrue(chain.SlotVolume(i) == 0 ? chain.Slot(i) == MaterialId.None : chain.Slot(i) == MaterialId.Crystal);
            Assert.AreNotEqual(revision, chain.Revision);
            Assert.AreEqual(0, chain.DrainTo(into, program), "nothing twice");
        }

        [Test]
        public void OpenWorkshopOrderIsDeliveredAtTheFinale()
        {
            var pose = new Pose(new Vector3(3, Radius, 1), Quaternion.identity);
            var order = new VehicleSnapshot { order = (int)VehicleOrderState.Waiting, orderSeconds = VehicleOrders.RetrySeconds, orderPaid = 150 };
            Assert.IsTrue(VehicleOrders.Complete(order, pose));
            Assert.IsTrue(order.owned);
            Assert.AreEqual(pose.position, order.position);
            Assert.IsFalse(VehicleOrders.Open(order));
            Assert.AreEqual(0, order.orderPaid, "nothing is refunded or charged twice");
            Assert.DoesNotThrow(() => VehicleOrders.Validate(order));
            Assert.IsFalse(VehicleOrders.Complete(order, pose), "only once");

            var none = new VehicleSnapshot();
            Assert.IsFalse(VehicleOrders.Complete(none, pose));
            Assert.IsFalse(none.owned);
        }
    }
}
