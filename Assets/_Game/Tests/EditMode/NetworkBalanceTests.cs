using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Buildings;
using PlanetHarvest.Logistics;
using PlanetHarvest.Machines;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Progression;
using PlanetHarvest.Progression.Balancing;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>Plan LOGISTIKNETZ chapter 11 as tables (ENTSCHEIDUNGEN.md #307): code and tables agree, the drone station meets its table.</summary>
    public sealed class NetworkBalanceTests
    {
        private const long Unit = BuildingFixture.Unit;

        [Test]
        public void TheCatalogHoldsTheTables()
        {
            foreach (var row in NetworkBalance.Stores)
            {
                Assert.IsTrue(BuildingCatalog.TryGet(row.Id, out var entry), row.Id);
                for (int level = 0; level < row.Volumes.Length; level++)
                {
                    Assert.AreEqual(row.Volumes[level], entry.StorageVolume(level) / Unit, row.Id + " volume " + level);
                    Assert.AreEqual(row.Prices[level], entry.Price(level), row.Id + " price " + level);
                    Assert.AreEqual(row.Unlocks[level], entry.UnlockContracts(level), row.Id + " contract " + level);
                }
            }
            for (int level = 0; level < 3; level++)
            {
                Assert.AreEqual(NetworkBalance.DockRates[level], DockRules.Rate(level), "dock rate " + level);
                Assert.AreEqual(NetworkBalance.CollectorDrones[level], CollectorRules.DronesOf(level));
                Assert.AreEqual(NetworkBalance.CollectorLoads[level], CollectorRules.LoadOf(level));
                Assert.AreEqual(NetworkBalance.CollectorRadii[level], CollectorRules.RadiusOf(level));
                Assert.AreEqual(NetworkBalance.CollectorSpeeds[level], CollectorRules.SpeedOf(level));
                Assert.AreEqual(NetworkBalance.CollectorDocking[level], CollectorRules.DockSeconds(level));
            }
            for (int tier = 0; tier < LogisticsTiers.Count; tier++)
            {
                int contracts = 0;
                while (LogisticsTiers.Tier(contracts) < tier) contracts++;
                Assert.AreEqual(NetworkBalance.PortLines[tier], LogisticsTiers.LinesPerPort(contracts), "chains per port at tier " + tier);
            }
        }

        [Test]
        public void TheRatiosOfThePlanHold()
        {
            var buffer = NetworkBalance.Stores[0];
            var silo = NetworkBalance.Stores[1];
            for (int level = 0; level < 3; level++)
            {
                Assert.AreEqual(4, silo.Volumes[level] / buffer.Volumes[level], "a silo holds four buffers");
                Assert.AreEqual(1.6, silo.Prices[level] / (double)buffer.Prices[level], .05, "for about 1.6 times the price");
                double seconds = NetworkBalance.DockSeconds(level);
                Assert.That(seconds, Is.InRange(40, 60), "a dock takes a vehicle load of its time in 40-60 s");
            }
            // E3: one port carries 1 / 1 / 2 / 2 / 3 / 4 chains; the endgame network reaches 4 × Mk IV = 19 200 m³/min.
            Assert.AreEqual(1, LogisticsTiers.LinesPerPort(0));
            Assert.AreEqual(4, LogisticsTiers.LinesPerPort(StageGate.DrySea));
            Assert.AreEqual(19200, NetworkBalance.PortCeiling(StageGate.DrySea), 1);
            Assert.AreEqual(1920, NetworkBalance.PortCeiling(StageGate.GreatEbb) / 3, 1, "three Mk III chains from the great ebb");
        }

        /// <summary>The cannon takes whatever arrives, so the network is measured against what the campaign's acts dig.</summary>
        [Test]
        public void TheNetworkCarriesTheMachinesOfEveryAct()
        {
            var model = CampaignModel.CoastWorld(UnityEditor.AssetDatabase
                .LoadAssetAtPath<ElevatorContractSet>("Assets/_Game/ScriptableObjects/ElevatorContracts_Akt1.asset").CreateProgram());
            for (int i = 0; i < model.Acts.Count; i++)
            {
                var act = model.Acts[i];
                Assert.GreaterOrEqual(NetworkBalance.PortShareOfMachines(model.ContractsBefore(i), act.MachineCubicMetresPerMinute), 1,
                    act.Name + ": one port alone carries the act's large machines (E4 not needed)");
            }

            // Drones clear boxes, the chains carry the mass: a station moves less than the chains of the act it is sold in.
            var collector = NetworkBalance.Stores[4];
            Assert.AreEqual("collector", collector.Id);
            for (int level = 0; level < NetworkBalance.CollectorRates.Length; level++)
            {
                int at = 0;
                while (at + 1 < model.Acts.Count && model.ContractsBefore(at + 1) <= collector.Unlocks[level]) at++;
                double chains = model.Acts[at].Chains * LogisticsBalance.ChainRate(model.ChainTierOf(at));
                Assert.Less(NetworkBalance.CollectorRates[level], chains, $"station level {level + 1} in act {model.Acts[at].Name}");
            }
        }

        [Test]
        public void TheDroneModelMatchesItsTable()
        {
            for (int level = 0; level < 3; level++)
                Assert.AreEqual(NetworkBalance.CollectorRates[level], NetworkBalance.CollectorMeanRate(level), NetworkBalance.CollectorRates[level] * .06,
                    "level " + level);
        }

        /// <summary>
        /// Measurement: a station of each level with six boxes in a ring at two thirds of its radius on a planet of the
        /// game's size, the store emptied as by an outlet; the rate must be the table's within 6 % (plan 16: ± 6 %).
        /// </summary>
        [Test]
        public void TheDroneStationDeliversItsTable([Values(0, 1, 2)] int level)
        {
            // The scene steps the drones once per frame.
            const float planet = 344, step = 1 / 60f, warm = 40, measured = 240;
            var program = BuildingFixture.Program();
            var sites = BuildingFixture.Sites();
            var station = new BuildingSnapshot
            {
                id = 1, kind = (int)BuildingKind.CollectorStation, level = level, address = new GridAddress(0, Vector2Int.zero, 0), foot = -.25f,
                content = new long[HarvestInventory.MaterialSlots], config = CollectorRules.With(null, CollectorRules.ThresholdField, 0)
            };
            var ledger = new BuildingLedger();
            ledger.Restore(new BuildingsSnapshot { nextId = 2, buildings = new[] { station } }, sites.Capture(), program);
            Vector3 pad = Vector3.up * planet;
            float metres = CollectorRules.RadiusOf(level) * 2f / 3;
            var crates = new List<Crate>();
            for (int i = 0; i < 6; i++)
            {
                var axis = Quaternion.AngleAxis(i * 60, Vector3.up) * Vector3.right;
                var hopper = new HarvestInventory(100000 * Unit);
                Assert.IsTrue(hopper.TryAdd(MaterialId.Stone, 90000 * Unit));
                crates.Add(new Crate
                {
                    Key = RobotBox.LinkId(RobotClass.Sweeper, i + 1), Class = RobotClass.Sweeper,
                    Local = Quaternion.AngleAxis(metres / planet * Mathf.Rad2Deg, axis) * Vector3.up * (planet - 4), Hopper = hopper
                });
            }
            var drain = new HarvestInventory(long.MaxValue / 4);
            var store = ledger.Find(1).Content;
            long counted = 0;
            for (float t = 0; t < warm + measured; t += step)
            {
                CollectorRules.Step(ledger, program, crates, id => id == 1 ? pad : (Vector3?)null, step);
                long now = store.AmountOf(MaterialId.Stone);
                if (t >= warm) counted += now;
                store.TransferTo(drain, MaterialId.Stone);
            }
            double rate = counted / (double)Unit * 60 / measured;
            TestContext.WriteLine($"level {level + 1}: {rate:0} m³/min (table {NetworkBalance.CollectorRates[level]})");
            Assert.AreEqual(NetworkBalance.CollectorRates[level], rate, NetworkBalance.CollectorRates[level] * .06);
        }
    }
}
