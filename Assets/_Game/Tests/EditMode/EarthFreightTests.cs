using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Player;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>Act 1 program built in code so the rules are tested independently of the asset.</summary>
    internal static class TestFreight
    {
        public static FreightProgram Act1(int landingBonus = 10) => new FreightProgram(
            new[]
            {
                new MaterialSpec(MaterialId.Soil, "Erde", 1500, 1, 20, ContainerKind.PressTub, Color.white),
                new MaterialSpec(MaterialId.Stone, "Stein", 2600, 2.5f, 12, ContainerKind.Barrel, Color.white),
                new MaterialSpec(MaterialId.IronOre, "Eisenerz", 5000, 11.25f, 4, ContainerKind.MagneticBin, Color.white),
                new MaterialSpec(MaterialId.CopperOre, "Kupfererz", 4200, 12, 5, ContainerKind.OreHopper, Color.white),
                new MaterialSpec(MaterialId.Quartz, "Quarz", 2650, 26.67f, 3, ContainerKind.PrismBox, Color.white)
            },
            new[]
            {
                new ContractSpec("landevertrag", "Landevertrag", "Akt 1", landingBonus,
                    new MaterialRequirement(MaterialId.Soil, 20), new MaterialRequirement(MaterialId.Stone, 12)),
                new ContractSpec("tragwerk", "Tragwerk", "Akt 1", 15,
                    new MaterialRequirement(MaterialId.IronOre, 4), new MaterialRequirement(MaterialId.Stone, 12)),
                new ContractSpec("stromleitungen", "Stromleitungen", "Akt 1", 20,
                    new MaterialRequirement(MaterialId.CopperOre, 5), new MaterialRequirement(MaterialId.Soil, 10)),
                new ContractSpec("orbitalsensoren", "Orbitalsensoren", "Akt 1", 30,
                    new MaterialRequirement(MaterialId.Quartz, 3), new MaterialRequirement(MaterialId.CopperOre, 2))
            });

        /// <summary>
        /// Hands over a material from a fresh pack (stage container first, the rest is sold on the spot), then lets loader
        /// and cannon finish (<see cref="Settle"/>). Delivering every requirement of a stage one after the other completes it.
        /// </summary>
        public static void Deliver(EarthFreight freight, MaterialId material, int cubicMetres)
        {
            var pack = new HarvestInventory(cubicMetres * HarvestInventory.CubicMetre);
            Assert.IsTrue(pack.TryAdd(material, pack.Capacity));
            Assert.AreEqual(pack.Capacity, freight.Load(pack, material), "The cannon never refuses a program material.");
            Settle(freight);
        }

        /// <summary>
        /// Lets the loader bring up every full container, fires as soon as the cannon is ready and waits for the shot to
        /// arrive; repeats until nothing changes any more. Under <see cref="EarthFreight.Hold"/> it stops with the arm at rest.
        /// </summary>
        public static void Settle(EarthFreight freight)
        {
            for (int round = 0; round < 1000; round++)
            {
                int revision = freight.Revision;
                while (freight.Flying != MaterialId.None) freight.Advance(EarthFreight.LiftSeconds);
                if (freight.CheckFire() == FireCheck.Ready) Assert.IsTrue(freight.Fire());
                if (freight.ShotFlying) freight.Advance(EarthFreight.ShotSeconds);
                if (freight.Revision == revision) return;
            }
            Assert.Fail("The freight never came to rest.");
        }

        /// <summary>Fills and fires the next <paramref name="stages"/> stages with real loads.</summary>
        public static void Complete(EarthFreight freight, int stages)
        {
            for (int i = 0; i < stages; i++)
            {
                int before = freight.CompletedContracts;
                var contract = freight.Contracts.Current;
                Assert.NotNull(contract, "No stage left to complete.");
                foreach (var requirement in contract.Requirements)
                {
                    long need = freight.NeededForContract(requirement.Material);
                    if (need == 0) continue;
                    var pack = new HarvestInventory(need);
                    Assert.IsTrue(pack.TryAdd(requirement.Material, need));
                    Assert.AreEqual(need, freight.Load(pack, requirement.Material));
                }
                Settle(freight);
                Assert.AreEqual(before + 1, freight.CompletedContracts, contract.Id);
            }
        }

        /// <summary>Everything the freight holds: containers, loader arm, barrel (with the flying shot) and orbit.</summary>
        public static long Booked(EarthFreight freight) => freight.AtDock + freight.InFlight + freight.TotalDelivered;

        /// <summary>The same state after a trip through the save format.</summary>
        public static EarthFreight Reload(EarthFreight freight)
        {
            var state = JsonUtility.FromJson<FreightSnapshot>(JsonUtility.ToJson(freight.Capture()));
            Assert.IsNull(EarthFreight.Check(freight.Program, state));
            var copy = new EarthFreight(freight.Program);
            copy.Restore(state);
            return copy;
        }
    }

    /// <summary>
    /// Rules of the orbital cannon: stage containers, sale on the spot, loader arm, firing, arrival, hold, device
    /// deliveries, save state and material balance.
    /// </summary>
    public class EarthFreightTests
    {
        private const long Unit = HarvestInventory.CubicMetre;

        private static HarvestInventory Pack(params (MaterialId material, int cubicMetres)[] contents)
        {
            var pack = new HarvestInventory(1000 * Unit);
            foreach (var (material, amount) in contents) Assert.IsTrue(pack.TryAdd(material, amount * Unit));
            return pack;
        }

        /// <summary>Landing contract fully loaded: soil on the arm, stone waiting in its container.</summary>
        private static EarthFreight LoadedLanding(int landingBonus = 10)
        {
            var freight = new EarthFreight(TestFreight.Act1(landingBonus));
            freight.Unload(Pack((MaterialId.Soil, 20), (MaterialId.Stone, 12)));
            Assert.AreEqual(MaterialId.Soil, freight.Flying);
            CollectionAssert.AreEqual(new[] { MaterialId.Stone }, freight.Queue);
            return freight;
        }

        [Test]
        public void EveryStageHasOneContainerPerRequirementExactlyAsLargeAsTheNeed()
        {
            var freight = new EarthFreight(TestFreight.Act1());
            foreach (var contract in freight.Program.Contracts)
            {
                Assert.AreSame(contract, freight.Contracts.Current);
                foreach (var material in freight.Program.Materials)
                {
                    long need = 0;
                    foreach (var requirement in contract.Requirements)
                        if (requirement.Material == material.Id) need = requirement.Volume;
                    Assert.AreEqual(need, freight.StageRequired(material.Id), $"{contract.Id}: {material.Id}");
                    Assert.AreEqual(need, freight.StageCapacity(material.Id), $"{contract.Id}: {material.Id}");
                    Assert.AreEqual(need, freight.NeededForContract(material.Id), $"{contract.Id}: {material.Id}");
                    Assert.AreEqual(0, freight.StageLoad(material.Id), $"{contract.Id}: {material.Id}");
                    Assert.AreEqual(need > 0 ? CapsuleState.Filling : CapsuleState.None, freight.State(material.Id));
                }
                TestFreight.Complete(freight, 1);
            }
            Assert.IsNull(freight.Contracts.Current);
            foreach (var material in freight.Program.Materials) Assert.AreEqual(0, freight.StageCapacity(material.Id));
        }

        [Test]
        public void SurplusAndForeignMaterialAreSoldOnTheSpot()
        {
            var freight = new EarthFreight(TestFreight.Act1());
            var pack = Pack((MaterialId.Soil, 7), (MaterialId.Stone, 15), (MaterialId.IronOre, 2));
            Assert.AreEqual(7 * Unit, freight.Load(pack, MaterialId.Soil));
            Assert.AreEqual(7 * Unit, freight.StageLoad(MaterialId.Soil));
            Assert.AreEqual(13 * Unit, freight.NeededForContract(MaterialId.Soil));
            Assert.AreEqual(CapsuleState.Filling, freight.State(MaterialId.Soil));
            Assert.AreEqual(0, freight.Credits, "Material in a stage container pays only with the shot.");
            Assert.AreEqual(MaterialId.None, freight.Flying);

            Assert.AreEqual(15 * Unit, freight.Load(pack, MaterialId.Stone), "Nothing is refused.");
            Assert.AreEqual(MaterialId.Stone, freight.Flying, "The full container is fetched at once.");
            Assert.AreEqual(12 * Unit, freight.CabinLoad);
            Assert.AreEqual(0, freight.StageLoad(MaterialId.Stone));
            Assert.AreEqual(0, freight.NeededForContract(MaterialId.Stone));
            Assert.AreEqual(3 * Unit, freight.SoldVolume);
            Assert.AreEqual(7, freight.Credits, "3 m³ stone of surplus at 2.5, rounded down.");
            Assert.AreEqual(MaterialId.Stone, freight.LastSale);

            Assert.AreEqual(2 * Unit, freight.Load(pack, MaterialId.IronOre), "The landing contract does not ask for iron.");
            Assert.AreEqual(7 + 22, freight.Credits);
            Assert.AreEqual(7 + 22, freight.SoldCredits);
            Assert.AreEqual(5 * Unit, freight.SoldVolume);
            Assert.AreEqual(MaterialId.IronOre, freight.LastSale);
            Assert.AreEqual(2 * Unit, freight.Delivered(MaterialId.IronOre), "A sale is in orbit at once.");
            Assert.AreEqual(3 * Unit, freight.Delivered(MaterialId.Stone));
            Assert.AreEqual(0, pack.Amount);

            // Material outside the program is no freight at all.
            Assert.Throws<ArgumentOutOfRangeException>(() => freight.Load(pack, MaterialId.Gold));
        }

        [Test]
        public void TheLimitOfALoadIsSplitBetweenContainerAndSale()
        {
            var freight = new EarthFreight(TestFreight.Act1());
            var pack = Pack((MaterialId.Stone, 40));
            Assert.AreEqual(10 * Unit, freight.Load(pack, MaterialId.Stone, 10 * Unit));
            Assert.AreEqual(10 * Unit, freight.StageLoad(MaterialId.Stone));
            Assert.AreEqual(5 * Unit, freight.Load(pack, MaterialId.Stone, 5 * Unit));
            Assert.AreEqual(12 * Unit, freight.CabinLoad);
            Assert.AreEqual(3 * Unit, freight.SoldVolume);
            Assert.AreEqual(25 * Unit, pack.Amount, "Never more than the limit.");
            Assert.AreEqual(0, freight.Load(pack, MaterialId.Stone, 0));
            Assert.AreEqual(25 * Unit, pack.Amount);
        }

        [Test]
        public void LandingContractNeedsBothSoilAndStoneAndPaysItsBonusOnce()
        {
            var freight = new EarthFreight(TestFreight.Act1());
            TestFreight.Deliver(freight, MaterialId.Soil, 20);
            Assert.AreEqual(0, freight.CompletedContracts, "Soil alone must not fulfil the landing contract.");
            Assert.AreEqual(0, freight.Credits, "The stage pays with its shot.");
            Assert.AreEqual(20 * Unit, freight.Chambered(MaterialId.Soil));
            Assert.AreEqual(CapsuleState.Chambered, freight.State(MaterialId.Soil));
            Assert.AreEqual(20 * Unit, freight.StageProgress(MaterialId.Soil));
            Assert.AreEqual(0, freight.StageProgress(MaterialId.Stone));
            Assert.AreEqual(20 * Unit, freight.StageProgressTotal);
            TestFreight.Deliver(freight, MaterialId.Stone, 12);
            Assert.AreEqual(1, freight.CompletedContracts);
            Assert.AreEqual(20 + 30 + 10, freight.Credits);
            Assert.AreEqual("tragwerk", freight.Contracts.Current.Id);
            Assert.AreEqual(0, freight.StageProgressTotal);
            // Later deliveries pay volume credits but never the landing bonus again.
            TestFreight.Deliver(freight, MaterialId.Soil, 1);
            Assert.AreEqual(61, freight.Credits);
            Assert.AreEqual(1, freight.Contracts.Rewarded);
        }

        [Test]
        public void EarlyMaterialIsSoldAndNeverCountsForALaterStage()
        {
            var freight = new EarthFreight(TestFreight.Act1());
            TestFreight.Deliver(freight, MaterialId.IronOre, 4);
            Assert.AreEqual(45, freight.Credits, "Iron for contract 2 is sold while contract 1 runs.");
            TestFreight.Complete(freight, 1);
            Assert.AreEqual(45 + 60, freight.Credits);
            Assert.AreEqual("tragwerk", freight.Contracts.Current.Id);
            Assert.AreEqual(0, freight.StageProgress(MaterialId.IronOre), "Nothing carries over.");
            Assert.AreEqual(4 * Unit, freight.NeededForContract(MaterialId.IronOre));
            TestFreight.Deliver(freight, MaterialId.Stone, 12);
            Assert.AreEqual(1, freight.CompletedContracts);
            TestFreight.Deliver(freight, MaterialId.IronOre, 4);
            Assert.AreEqual(2, freight.CompletedContracts);
            Assert.AreEqual(45 + 60 + 30 + 45 + 15, freight.Credits);
        }

        [Test]
        public void AllAct1ContractsCompleteAndOwnedToolsCanBeReequipped()
        {
            var freight = new EarthFreight(TestFreight.Act1());
            var tools = new MiningTools();
            Assert.IsFalse(tools.Select(MiningTool.ProspectingPick, freight, true));
            foreach (var contract in freight.Program.Contracts)
            {
                Assert.AreSame(contract, freight.Contracts.Current);
                foreach (var requirement in contract.Requirements)
                    TestFreight.Deliver(freight, requirement.Material, requirement.CubicMetres);
            }
            Assert.IsTrue(freight.Contracts.AllComplete);
            Assert.IsNull(freight.Contracts.Current);
            Assert.AreEqual(4, freight.Arrivals, "One shot per stage.");
            // 20+10 soil, 24 stone, 4 iron, 7 copper, 3 quartz + four bonuses.
            long expected = 30 + 60 + 45 + 84 + 80 + 10 + 15 + 20 + 30;
            Assert.AreEqual(expected, freight.Credits);
            Assert.IsFalse(tools.Select(MiningTool.Drill, freight, false));
            Assert.IsTrue(tools.Select(MiningTool.Drill, freight, true));
            Assert.IsTrue(tools.Select(MiningTool.Pick, freight, false));
            Assert.IsTrue(tools.Select(MiningTool.Drill, freight, false));
            Assert.AreEqual(expected - MiningTools.Spec(MiningTool.Drill).Price, freight.Credits);
        }

        [Test]
        public void SplitDeliveriesEarnTheSameAsFullContainers()
        {
            var freight = new EarthFreight(TestFreight.Act1(landingBonus: 0));
            for (int i = 1; i <= 12; i++)
            {
                TestFreight.Deliver(freight, MaterialId.Stone, 1);
                Assert.AreEqual(i < 12 ? i * Unit : 0, freight.StageLoad(MaterialId.Stone), "Only the full container leaves the deck.");
                Assert.AreEqual(i < 12 ? 0 : 12 * Unit, freight.Chambered(MaterialId.Stone));
            }
            TestFreight.Deliver(freight, MaterialId.Soil, 12);
            Assert.AreEqual(0, freight.CompletedContracts);
            Assert.AreEqual(0, freight.Credits);
            TestFreight.Deliver(freight, MaterialId.Soil, 8);
            Assert.AreEqual(1, freight.CompletedContracts);
            Assert.AreEqual(50, freight.Credits);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void TheLoaderFetchesFullContainersInOrderWithItsTimes(bool soilFirst)
        {
            var freight = new EarthFreight(TestFreight.Act1());
            var pack = Pack((MaterialId.Soil, 20), (MaterialId.Stone, 12));
            var first = soilFirst ? MaterialId.Soil : MaterialId.Stone;
            var second = soilFirst ? MaterialId.Stone : MaterialId.Soil;
            long volume = freight.StageCapacity(first);
            freight.Load(pack, first);
            freight.Load(pack, second);
            Assert.AreEqual(first, freight.Flying);
            Assert.AreEqual(CapsuleState.Lifting, freight.State(first));
            Assert.AreEqual(CapsuleState.Ready, freight.State(second));
            Assert.IsTrue(freight.IsQueued(second));
            Assert.IsFalse(freight.IsQueued(first), "The container on the arm is no longer waiting.");
            Assert.AreEqual(EarthFreight.LiftSeconds + EarthFreight.ReturnSeconds, freight.TripRemaining, 1e-4f);

            freight.Advance(EarthFreight.LiftSeconds / 2);
            Assert.AreEqual(.5f, freight.LegProgress, 1e-5f);
            Assert.AreEqual(volume, freight.InFlight);
            Assert.AreEqual(0, freight.Chambered(first));
            freight.Advance(EarthFreight.LiftSeconds / 2);
            Assert.IsTrue(freight.Returning);
            Assert.AreEqual(volume, freight.Chambered(first), "Dropped into the barrel at the end of the way up.");
            Assert.AreEqual(CapsuleState.Chambered, freight.State(first));
            Assert.AreEqual(0, freight.CabinLoad);
            Assert.AreEqual(volume, freight.InFlight, "In the barrel is not yet in orbit.");
            Assert.AreEqual(0, freight.TotalDelivered);
            Assert.AreEqual(EarthFreight.ReturnSeconds, freight.TripRemaining, 1e-4f);

            freight.Advance(EarthFreight.ReturnSeconds);
            Assert.AreEqual(second, freight.Flying, "The arm takes the next one as soon as it is down.");
            Assert.IsFalse(freight.Returning);
            Assert.AreEqual(0, freight.Queue.Count);
            freight.Advance(EarthFreight.LiftSeconds + EarthFreight.ReturnSeconds);
            Assert.AreEqual(MaterialId.None, freight.Flying);
            Assert.AreEqual(0, freight.TripRemaining);
            Assert.AreEqual(0, freight.CompletedContracts, "Nobody has fired yet.");
            Assert.AreEqual(0, freight.Credits);
            Assert.AreEqual(FireCheck.Ready, freight.CheckFire());
        }

        [Test]
        public void TheLoaderKeepsTheOrderInWhichContainersBecameFull()
        {
            var materials = TestFreight.Act1().Materials;
            var program = new FreightProgram(materials, new[]
            {
                new ContractSpec("drei", "Drei", "", 0, new MaterialRequirement(MaterialId.Soil, 2),
                    new MaterialRequirement(MaterialId.Stone, 2), new MaterialRequirement(MaterialId.IronOre, 2))
            });
            var freight = new EarthFreight(program);
            var pack = Pack((MaterialId.Soil, 2), (MaterialId.Stone, 2), (MaterialId.IronOre, 2));
            freight.Load(pack, MaterialId.Stone);
            freight.Load(pack, MaterialId.IronOre);
            freight.Load(pack, MaterialId.Soil);
            Assert.AreEqual(MaterialId.Stone, freight.Flying);
            CollectionAssert.AreEqual(new[] { MaterialId.IronOre, MaterialId.Soil }, freight.Queue);
            const float trip = EarthFreight.LiftSeconds + EarthFreight.ReturnSeconds;
            freight.Advance(trip);
            Assert.AreEqual(MaterialId.IronOre, freight.Flying);
            CollectionAssert.AreEqual(new[] { MaterialId.Soil }, freight.Queue);
            freight.Advance(trip);
            Assert.AreEqual(MaterialId.Soil, freight.Flying);
            freight.Advance(trip);
            Assert.AreEqual(MaterialId.None, freight.Flying);
            Assert.AreEqual(6 * Unit, freight.InFlight);
        }

        [Test]
        public void TheFiringButtonAnswersWithEveryReason()
        {
            var freight = new EarthFreight(TestFreight.Act1());
            Assert.AreEqual(FireCheck.Loading, freight.CheckFire(), "Nothing loaded.");
            freight.Unload(Pack((MaterialId.Soil, 20), (MaterialId.Stone, 12)));
            freight.Advance(EarthFreight.LiftSeconds);
            Assert.AreEqual(FireCheck.Loading, freight.CheckFire(), "One of two containers is in the barrel.");
            Assert.IsFalse(freight.Fire());
            freight.Advance(EarthFreight.ReturnSeconds);
            freight.Advance(EarthFreight.LiftSeconds);
            Assert.AreEqual(FireCheck.Arm, freight.CheckFire(), "Both are in, the arm is still over the muzzle.");
            Assert.IsFalse(freight.Fire());
            freight.Advance(EarthFreight.ReturnSeconds * EarthFreight.MuzzleClear);
            Assert.AreEqual(FireCheck.Ready, freight.CheckFire(), "The arm need not be down, only off the muzzle.");
            Assert.AreEqual(MaterialId.Stone, freight.Flying);
            freight.Hold = true;
            Assert.AreEqual(FireCheck.Held, freight.CheckFire());
            Assert.IsFalse(freight.Fire());
            Assert.IsFalse(freight.ShotFlying);
            freight.Hold = false;
            Assert.IsTrue(freight.Fire());
            Assert.AreEqual(FireCheck.InFlight, freight.CheckFire());
            freight.Advance(EarthFreight.ShotSeconds);
            Assert.AreEqual(FireCheck.Loading, freight.CheckFire(), "The next stage is empty.");
            TestFreight.Complete(freight, 3);
            Assert.AreEqual(FireCheck.NoStage, freight.CheckFire());
            Assert.IsFalse(freight.Fire());
        }

        [Test]
        public void OneShotPerStagePaysOnArrivalAndOpensTheNextStage()
        {
            var freight = LoadedLanding();
            var rewarded = new List<int>();
            freight.ContractsRewarded += rewarded.Add;
            freight.Advance(2 * (EarthFreight.LiftSeconds + EarthFreight.ReturnSeconds));
            Assert.AreEqual(20, freight.ValueOf(MaterialId.Soil));
            Assert.AreEqual(30, freight.ValueOf(MaterialId.Stone));
            Assert.IsTrue(freight.Fire());
            Assert.IsFalse(freight.Fire(), "One shot per stage.");
            freight.Advance(EarthFreight.ShotSeconds / 2);
            Assert.AreEqual(.5f, freight.ShotProgress, 1e-5f);
            Assert.IsFalse(freight.Fire());
            Assert.AreEqual(0, freight.Credits, "Nothing is paid before the arrival.");
            Assert.AreEqual(32 * Unit, freight.InFlight);
            Assert.AreEqual(0, freight.Arrivals);
            // The stage is closed while the shot flies: more soil is a sale.
            Assert.AreEqual(Unit, freight.Load(Pack((MaterialId.Soil, 1)), MaterialId.Soil));
            Assert.AreEqual(1, freight.Credits);
            freight.Advance(EarthFreight.ShotSeconds / 2);
            Assert.IsFalse(freight.ShotFlying);
            Assert.AreEqual(1, freight.Arrivals);
            Assert.AreEqual((MaterialId.Soil, 32 * Unit, 60L), freight.LastArrival);
            Assert.AreEqual(61, freight.Credits);
            Assert.AreEqual(1, freight.CompletedContracts);
            CollectionAssert.AreEqual(new[] { 1 }, rewarded);
            Assert.AreEqual(0, freight.InFlight);
            Assert.AreEqual(33 * Unit, freight.TotalDelivered);
            Assert.AreEqual(4 * Unit, freight.StageCapacity(MaterialId.IronOre));
            Assert.AreEqual(0, freight.StageCapacity(MaterialId.Soil));
            Assert.IsTrue(freight.Unlocks.IsUnlocked(MaterialId.IronOre));
            Assert.IsFalse(freight.Fire(), "The next stage needs its own load.");
            freight.Advance(60);
            Assert.AreEqual(1, freight.Arrivals);
            Assert.AreEqual(61, freight.Credits);
        }

        [Test]
        public void TheStageTakesAsLongAsTheBalancingModelSays()
        {
            var freight = LoadedLanding();
            float expected = EarthFreight.StageLaunchSeconds(2), time = 0;
            Assert.AreEqual(12 + 7 + 12 + 1.75f + EarthFreight.ShotSeconds, expected, 1e-4f, "Two ways up, one back, a quarter of the second, the shot.");
            const float step = 1 / 64f;
            while (freight.CompletedContracts == 0 && time < 60)
            {
                freight.Fire();
                freight.Advance(step);
                time += step;
            }
            Assert.AreEqual(expected, time, 3 * step);
        }

        [Test]
        public void TheFiringSequenceComesBeforeTheFlightAndNothingStopsIt()
        {
            var freight = LoadedLanding();
            freight.Advance(2 * (EarthFreight.LiftSeconds + EarthFreight.ReturnSeconds));
            Assert.IsFalse(freight.Igniting);
            Assert.AreEqual(0, freight.ShotRemaining);
            Assert.IsTrue(freight.Fire());
            Assert.IsTrue(freight.Igniting);
            Assert.AreEqual(EarthFreight.IgnitionSeconds, freight.ShotRemaining, 1e-4f);
            freight.Hold = true;
            freight.Advance(EarthFreight.IgnitionSeconds - .5f);
            Assert.IsTrue(freight.Igniting, "A held cannon (platform about to sink) finishes its shot.");
            Assert.AreEqual(.5f, freight.ShotRemaining, 1e-3f);
            freight.Advance(1);
            Assert.IsFalse(freight.Igniting);
            Assert.IsTrue(freight.ShotFlying);
            Assert.AreEqual(EarthFreight.FlightSeconds - .5f, freight.ShotRemaining, 1e-3f);
            Assert.AreEqual(0, freight.CompletedContracts, "The stage counts on arrival.");
            freight.Advance(EarthFreight.FlightSeconds);
            Assert.AreEqual(1, freight.CompletedContracts);
            Assert.AreEqual(0, freight.ShotRemaining);
        }

        [Test]
        public void HoldStopsTheNextFetchAndTheShotButNotTheContainerOnTheArm()
        {
            var freight = new EarthFreight(TestFreight.Act1()) { Hold = true };
            freight.Load(Pack((MaterialId.Soil, 20)), MaterialId.Soil);
            freight.Advance(30);
            Assert.AreEqual(MaterialId.None, freight.Flying, "Held: the full container waits.");
            Assert.AreEqual(CapsuleState.Ready, freight.State(MaterialId.Soil));
            Assert.AreEqual(20 * Unit, freight.StageLoad(MaterialId.Soil));
            CollectionAssert.AreEqual(new[] { MaterialId.Soil }, freight.Queue);
            freight.Load(Pack((MaterialId.Soil, 3)), MaterialId.Soil);
            Assert.AreEqual(3, freight.Credits, "Sales go on, the container is full.");

            freight.Hold = false;
            Assert.AreEqual(MaterialId.Soil, freight.Flying, "Released: fetched at once.");
            freight.Advance(1);
            freight.Hold = true;
            freight.Load(Pack((MaterialId.Stone, 12)), MaterialId.Stone);
            freight.Advance(60);
            Assert.AreEqual(20 * Unit, freight.Chambered(MaterialId.Soil), "What hung on the arm was still brought up.");
            Assert.AreEqual(MaterialId.None, freight.Flying);
            Assert.AreEqual(12 * Unit, freight.StageLoad(MaterialId.Stone));

            freight.Hold = false;
            Assert.AreEqual(MaterialId.Stone, freight.Flying);
            freight.Advance(1);
            freight.Hold = true;
            freight.Advance(60);
            Assert.AreEqual(FireCheck.Held, freight.CheckFire());
            Assert.IsFalse(freight.Fire());
            freight.Hold = false;
            Assert.IsTrue(freight.Fire());
        }

        [Test]
        public void DeviceDeliveriesFillTheStageFirstAndSellTheRest()
        {
            var freight = new EarthFreight(TestFreight.Act1());
            Assert.AreEqual(0, freight.DeliverDirect(MaterialId.Soil, 15 * Unit));
            Assert.AreEqual(15 * Unit, freight.StageLoad(MaterialId.Soil));
            Assert.AreEqual(5, freight.DeliverDirect(MaterialId.Soil, 10 * Unit), "5 m³ fill the container, 5 m³ are sold.");
            Assert.AreEqual(MaterialId.Soil, freight.Flying);
            Assert.AreEqual(5 * Unit, freight.Delivered(MaterialId.Soil));
            Assert.AreEqual(5 * Unit, freight.SoldVolume);
            Assert.AreEqual(26, freight.DeliverDirect(MaterialId.Quartz, Unit));
            Assert.AreEqual(0, freight.DeliverDirect(MaterialId.Gold, Unit), "Not in the program.");
            Assert.AreEqual(0, freight.DeliverDirect(MaterialId.Soil, 0));
            TestFreight.Deliver(freight, MaterialId.Stone, 12);
            Assert.AreEqual(5 + 26 + 60, freight.Credits);
            Assert.AreEqual(38 * Unit, TestFreight.Booked(freight));
        }

        [Test]
        public void UnpaidDeviceVolumePaysNoVolumeCreditsNeitherNowNorWithTheShot()
        {
            var freight = new EarthFreight(TestFreight.Act1());
            Assert.AreEqual(0, freight.DeliverDirect(MaterialId.Quartz, Unit, false));
            Assert.AreEqual(Unit, freight.Delivered(MaterialId.Quartz), "Counts for the totals.");
            Assert.AreEqual(0, freight.Credits);
            Assert.AreEqual(0, freight.SoldCredits);
            Assert.AreEqual(0, freight.DeliverDirect(MaterialId.Soil, 20 * Unit, false));
            Assert.AreEqual(0, freight.ValueOf(MaterialId.Soil));
            // Mixed container: 4 m³ from a device, 8 m³ carried by hand.
            Assert.AreEqual(0, freight.DeliverDirect(MaterialId.Stone, 4 * Unit, false));
            Assert.AreEqual(8 * Unit, freight.Load(Pack((MaterialId.Stone, 8)), MaterialId.Stone));
            Assert.AreEqual(20, freight.ValueOf(MaterialId.Stone));
            freight = TestFreight.Reload(freight);
            Assert.AreEqual(20, freight.ValueOf(MaterialId.Stone), "The save remembers what is unpaid.");
            TestFreight.Settle(freight);
            Assert.AreEqual(1, freight.CompletedContracts, "Device volume counts for the stage.");
            Assert.AreEqual(20 + 10, freight.Credits, "8 m³ stone and the bonus.");
            Assert.AreEqual((MaterialId.Soil, 32 * Unit, 30L), freight.LastArrival);
            // The marker ends with its stage: the next stone container pays in full (12 m³ -> 24 m³ in orbit).
            TestFreight.Deliver(freight, MaterialId.Stone, 12);
            TestFreight.Deliver(freight, MaterialId.IronOre, 4);
            Assert.AreEqual(30 + 30 + 45 + 15, freight.Credits);
        }

        [Test]
        public void SavingWhileTheArmRidesUpLosesNothing()
        {
            var freight = LoadedLanding();
            freight.Advance(EarthFreight.LiftSeconds / 2);
            var copy = TestFreight.Reload(freight);
            Assert.AreEqual(MaterialId.Soil, copy.Flying);
            Assert.IsFalse(copy.Returning);
            Assert.AreEqual(.5f, copy.LegProgress, 1e-5f);
            Assert.AreEqual(20 * Unit, copy.CabinLoad);
            Assert.AreEqual(12 * Unit, copy.StageLoad(MaterialId.Stone));
            CollectionAssert.AreEqual(new[] { MaterialId.Stone }, copy.Queue);
            Assert.AreEqual(CapsuleState.Lifting, copy.State(MaterialId.Soil));
            Assert.AreEqual(0, copy.NeededForContract(MaterialId.Soil), "The fetched container takes nothing more.");
            Assert.AreEqual(freight.TripRemaining, copy.TripRemaining, 1e-4f);
            TestFreight.Settle(copy);
            Assert.AreEqual(1, copy.CompletedContracts);
            Assert.AreEqual(60, copy.Credits);
            Assert.AreEqual(32 * Unit, copy.TotalDelivered);
        }

        [Test]
        public void SavingWhileTheShotFliesLosesNothingAndPaysOnce()
        {
            var freight = LoadedLanding();
            freight.Advance(2 * (EarthFreight.LiftSeconds + EarthFreight.ReturnSeconds));
            Assert.IsTrue(freight.Fire());
            freight.Advance(EarthFreight.ShotSeconds / 2);
            var copy = TestFreight.Reload(freight);
            Assert.IsTrue(copy.ShotFlying);
            Assert.AreEqual(.5f, copy.ShotProgress, 1e-5f);
            Assert.AreEqual(32 * Unit, copy.InFlight);
            Assert.AreEqual(0, copy.Credits);
            Assert.AreEqual(FireCheck.InFlight, copy.CheckFire());
            copy.Advance(EarthFreight.ShotSeconds / 2 + .01f);
            Assert.AreEqual(60, copy.Credits);
            Assert.AreEqual(1, copy.Arrivals);
            var after = TestFreight.Reload(copy);
            Assert.AreEqual(1, after.CompletedContracts);
            Assert.AreEqual(1, after.Contracts.Rewarded);
            Assert.AreEqual(copy.LastArrival, after.LastArrival);
            after.Advance(60);
            Assert.AreEqual(60, after.Credits, "The stage is never paid again.");
        }

        [Test]
        public void MaterialBalanceHoldsAtEveryMomentAcrossSaves()
        {
            var freight = new EarthFreight(TestFreight.Act1());
            long handedOver = 0;
            var stages = new[]
            {
                new[] { (MaterialId.Soil, 23), (MaterialId.Stone, 12), (MaterialId.Quartz, 1) },
                new[] { (MaterialId.IronOre, 5), (MaterialId.Stone, 14) }
            };
            foreach (var stage in stages)
            {
                foreach (var (material, amount) in stage)
                {
                    Assert.AreEqual(amount * Unit, freight.Load(Pack((material, amount)), material));
                    handedOver += amount * Unit;
                    Assert.AreEqual(handedOver, TestFreight.Booked(freight), $"{amount} m³ {material} handed over");
                }
                // Two containers at 19 s each and 21 s of firing sequence and flight fit into 120 steps of 0.7 s.
                for (int step = 0; step < 120; step++)
                {
                    freight.Advance(.7f);
                    freight.Fire();
                    Assert.AreEqual(handedOver, TestFreight.Booked(freight), $"step {step}");
                    freight = TestFreight.Reload(freight);
                    Assert.AreEqual(handedOver, TestFreight.Booked(freight), $"step {step}, reloaded");
                }
            }
            Assert.AreEqual(2, freight.CompletedContracts);
            Assert.AreEqual(2, freight.Arrivals);
            Assert.AreEqual(handedOver, freight.TotalDelivered);
            // 23 soil, 26 stone, 5 iron, 1 quartz: every m³ is paid once, plus two bonuses.
            Assert.AreEqual(23 + 65 + 56 + 26 + 10 + 15, freight.Credits);
        }

        /// <summary>Soil half way up on the arm, full stone container queued on the deck.</summary>
        private static FreightSnapshot Lifting()
        {
            var freight = LoadedLanding();
            freight.Advance(EarthFreight.LiftSeconds / 2);
            return freight.Capture();
        }

        [Test]
        public void CheckAcceptsEveryStateTheRulesProduce()
        {
            var program = TestFreight.Act1();
            Assert.IsNull(EarthFreight.Check(program, new EarthFreight(program).Capture()));
            Assert.IsNull(EarthFreight.Check(program, Lifting()));
            var done = new EarthFreight(program);
            TestFreight.Complete(done, 4);
            Assert.IsNull(EarthFreight.Check(program, done.Capture()));
            Assert.AreEqual("Ungültiger Frachtzustand.", EarthFreight.Check(program, null));
            Assert.Throws<ArgumentNullException>(() => EarthFreight.Check(null, Lifting()));
        }

        [Test]
        public void CheckRejectsBrokenStates()
        {
            const int soil = (int)MaterialId.Soil, stone = (int)MaterialId.Stone, iron = (int)MaterialId.IronOre, gold = (int)MaterialId.Gold;
            const string state = "Ungültiger Frachtzustand.", contract = "Ungültiger Auftragsstand.", loader = "Ungültiger Lader.",
                stock = "Ungültiger Frachtbestand.", shot = "Ungültiger Schuss.", queue = "Ungültige Warteschlange.";
            var cases = new (string name, string error, Action<FreightSnapshot> breakIt)[]
            {
                ("no barrel array", state, s => s.chamberByMaterial = null),
                ("short load array", state, s => s.loadsByMaterial = new long[3]),
                ("negative credits", state, s => s.credits = -1),
                ("progress above 1", state, s => s.progress = 1.5f),
                ("progress not a number", state, s => s.progress = float.NaN),
                ("stage beyond the program", contract, s => s.stage = 5),
                ("bonus paid for an open stage", contract, s => s.rewardedContracts = 1),
                ("loader on its way up without a load", loader, s => s.cabinLoad = 0),
                ("load without a loader", loader, s => s.flying = MaterialId.None),
                ("loader on its way back with a load", loader, s => s.returning = true),
                ("loader with a foreign material", loader, s => s.flying = MaterialId.Gold),
                ("container on the arm and in the barrel", stock, s => s.chamberByMaterial[soil] = 20 * Unit),
                ("container on the arm and on the deck", stock, s => s.loadsByMaterial[soil] = Unit),
                ("container on the deck and in the barrel", stock, s => s.chamberByMaterial[stone] = 12 * Unit),
                ("half container on the arm", stock, s => s.cabinLoad = 19 * Unit),
                ("half container in the barrel", stock, s => { s.loadsByMaterial[stone] = 0; s.chamberByMaterial[stone] = 6 * Unit; }),
                ("container fuller than the need", stock, s => s.loadsByMaterial[stone] = 13 * Unit),
                ("container the stage does not have", stock, s => s.loadsByMaterial[iron] = Unit),
                ("advance above the need", stock, s => s.advanceByMaterial[soil] = 21 * Unit),
                ("advance for a material the stage does not need", stock, s => s.advanceByMaterial[iron] = Unit),
                ("more unpaid than loaded", stock, s => s.unpaidByMaterial[stone] = 13 * Unit),
                ("negative delivery", stock, s => s.deliveredByMaterial[soil] = -1),
                ("delivery outside the program", stock, s => s.deliveredByMaterial[gold] = Unit),
                ("shot without the whole stage", shot, s => s.shot = true),
                ("flight progress without a shot", shot, s => s.shotProgress = .5f),
                ("container queued twice", queue, s => s.queue = new[] { stone, stone }),
                ("foreign material queued", queue, s => s.queue = new[] { gold }),
                ("foreign material unlocked", "Ungültige Freischaltungen.", s => s.unlocked |= 1 << gold)
            };
            var program = TestFreight.Act1();
            var freight = new EarthFreight(program);
            foreach (var (name, error, breakIt) in cases)
            {
                var broken = Lifting();
                breakIt(broken);
                Assert.AreEqual(error, EarthFreight.Check(program, broken), name);
                Assert.Throws<ArgumentException>(() => freight.Restore(broken), name);
                Assert.AreEqual(0, TestFreight.Booked(freight), $"{name}: a rejected state changes nothing");
            }
        }
    }
}
