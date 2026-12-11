using NUnit.Framework;
using PlanetHarvest.Core;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    public class WaterTests
    {
        private const long Unit = HarvestInventory.CubicMetre;

        [Test]
        public void WaterIsDeliveredButDoesNotCountAsSolidPlanet()
        {
            var program = new FreightProgram(new[]
            {
                new MaterialSpec(MaterialId.Stone, "Stein", 2600, 2.5f, 12, ContainerKind.Barrel, Color.white),
                new MaterialSpec(MaterialId.Water, "Wasser", 1000, 3, 10, ContainerKind.GlassSphere, Color.blue)
            }, new ContractSpec[0]);
            var freight = new EarthFreight(program);
            var pack = new HarvestInventory(30 * Unit);
            pack.TryAdd(MaterialId.Water, 10 * Unit);
            pack.TryAdd(MaterialId.Stone, 12 * Unit);
            freight.Load(pack, MaterialId.Water);
            freight.Load(pack, MaterialId.Stone);
            freight.Advance(60);
            Assert.AreEqual(30 + 30, freight.Credits);
            var progress = PlanetProgress.Measure(1200, freight, 0);
            Assert.AreEqual(12 * Unit, progress.InOrbit);
            Assert.AreEqual(.01, progress.OrbitFraction, 1e-12);
            Assert.IsFalse(MaterialId.Water.IsTerrain());
            Assert.IsTrue(MaterialId.Quartz.IsTerrain());
        }

        [Test]
        public void VersionThreeArraysArePaddedForWaterAndBiomass()
        {
            var state = new ExpeditionSnapshot
            {
                version = 3, host = new MinerSnapshot { amounts = new long[7] }, guest = new MinerSnapshot { amounts = new long[7] },
                freight = new FreightSnapshot { deliveredByMaterial = new long[7], loadsByMaterial = new long[7] },
                logistics = new BeamNetworkSnapshot { chain = new BeamChainSnapshot { hopper = new long[7], slots = new MaterialId[0] } },
                fleet = new[] { new Machines.RobotSnapshot { hopper = new long[7] } }
            };
            state.freight.deliveredByMaterial[(int)MaterialId.Quartz] = 3 * Unit;
            state.host.amounts[(int)MaterialId.Stone] = Unit;
            state.Upgrade(TestFreight.Act1());
            Assert.AreEqual(ExpeditionSnapshot.CurrentVersion, state.version);
            Assert.AreEqual(HarvestInventory.MaterialSlots, state.host.amounts.Length);
            Assert.AreEqual(HarvestInventory.MaterialSlots, state.GuestAt(1).amounts.Length);
            Assert.AreEqual(HarvestInventory.MaterialSlots, state.freight.loadsByMaterial.Length);
            // Version 10 turns the (hopper-less) single chain into an empty chain list.
            Assert.IsEmpty(state.logistics.lines, "No hopper, no chain");
            Assert.IsNull(state.fleet, "robots before version 21 had other work areas and are not carried over");
            Assert.AreEqual(3 * Unit, state.freight.deliveredByMaterial[(int)MaterialId.Quartz]);
            Assert.AreEqual(Unit, state.host.amounts[(int)MaterialId.Stone]);
            Assert.IsNull(state.water);
        }
    }
}
