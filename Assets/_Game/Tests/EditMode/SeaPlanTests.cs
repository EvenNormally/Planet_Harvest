using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Buildings;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Progression;
using UnityEditor;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>The sea empties in stages of the cannon (ENTSCHEIDUNGEN.md #490).</summary>
    public class SeaPlanTests
    {
        private const long Unit = HarvestInventory.CubicMetre;

        private static FreightProgram Shipped() => AssetDatabase
            .LoadAssetAtPath<ElevatorContractSet>("Assets/_Game/ScriptableObjects/ElevatorContracts_Akt1.asset").CreateProgram();

        private static long SeaVolume() => AssetDatabase
            .LoadAssetAtPath<WaterSettings>("Assets/_Game/ScriptableObjects/WaterAndPump.asset").SeaCubicMetres * Unit;

        private static long Slacked(long volume) => volume + (long)(volume * SeaPlan.Slack);

        private static FreightProgram Small(params (string id, int water)[] stages)
        {
            var contracts = new List<ContractSpec>();
            foreach (var (id, water) in stages)
                contracts.Add(water > 0
                    ? new ContractSpec(id, id, "Akt", 0, new MaterialRequirement(MaterialId.Water, water))
                    : new ContractSpec(id, id, "Akt", 0, new MaterialRequirement(MaterialId.Stone, 5)));
            return new FreightProgram(new[]
            {
                new MaterialSpec(MaterialId.Stone, "Stein", 2600, 2.5f, 12, ContainerKind.Barrel, Color.white),
                new MaterialSpec(MaterialId.Water, "Wasser", 1000, 1, 5, ContainerKind.GlassSphere, Color.white)
            }, contracts);
        }

        [Test]
        public void TheShippedSeaStagesTakeTheWholeSeaInGrowingShares()
        {
            var program = Shipped();
            long sea = SeaVolume(), sum = 0, last = 0;
            int found = 0;
            for (int i = 0; i < program.Contracts.Count; i++)
            {
                var contract = program.Contracts[i];
                if (!SeaPlan.IsSeaStage(contract)) continue;
                long water = SeaPlan.WaterOf(contract);
                Assert.Greater(water, last, contract.Id + " asks for more than the sea stage before it");
                Assert.AreEqual(SeaPlan.StageIds[found], contract.Id, "order of the sea stages");
                last = water;
                sum += water;
                found++;
            }
            Assert.AreEqual(SeaPlan.StageIds.Length, found, "every sea stage is in the program");
            Assert.LessOrEqual(sum, sea, "together they ask for no more than the sea");
            Assert.GreaterOrEqual(sum, sea * 95 / 100, "and for nearly all of it: the sea ends dry");
            // The last stage finds its water even when the slack of the earlier ones was used up.
            long before = SeaPlan.Allowance(program, StageGate.DrySea - 2, sea);
            Assert.GreaterOrEqual(sea - before, last, "the last sea stage is never short");
            Assert.AreEqual(StageGate.FirstEbb - 1, SeaPlan.NextStage(program, 0));
            Assert.AreEqual(StageGate.DrySea - 1, SeaPlan.NextStage(program, StageGate.GreatEbb));
            Assert.AreEqual(-1, SeaPlan.NextStage(program, StageGate.DrySea));
        }

        [Test]
        public void TheSeaIsClosedBeforeItsFirstStageAndOpensStageByStage()
        {
            var program = Shipped();
            long sea = SeaVolume();
            long first = SeaPlan.WaterOf(program.Contracts[StageGate.FirstEbb - 1]);
            long second = SeaPlan.WaterOf(program.Contracts[StageGate.GreatEbb - 1]);
            for (int completed = 0; completed < StageGate.FirstEbb - 1; completed++)
            {
                Assert.AreEqual(0, SeaPlan.Allowance(program, completed, sea), $"nothing before the first ebb ({completed})");
                Assert.AreEqual(sea, SeaPlan.Reserve(program, completed, sea));
            }
            // While the first ebb runs and until the great ebb begins.
            for (int completed = StageGate.FirstEbb - 1; completed < StageGate.GreatEbb - 1; completed++)
                Assert.AreEqual(Slacked(first), SeaPlan.Allowance(program, completed, sea), $"first share ({completed})");
            for (int completed = StageGate.GreatEbb - 1; completed < StageGate.DrySea - 1; completed++)
                Assert.AreEqual(Slacked(first + second), SeaPlan.Allowance(program, completed, sea), $"second share ({completed})");
            // The last sea stage runs: everything, whatever the sums say.
            for (int completed = StageGate.DrySea - 1; completed <= program.Contracts.Count; completed++)
            {
                Assert.AreEqual(sea, SeaPlan.Allowance(program, completed, sea), $"the whole sea ({completed})");
                Assert.AreEqual(0, SeaPlan.Reserve(program, completed, sea));
                Assert.AreEqual(0, SeaPlan.TargetFill(program, completed, sea));
            }
            Assert.AreEqual(1 - (double)Slacked(first) / sea, SeaPlan.TargetFill(program, StageGate.FirstEbb - 1, sea), 1e-9);
        }

        [Test]
        public void AProgramWithoutSeaStagesLeavesTheSeaFree()
        {
            var program = Small(("a", 0), ("b", 20));
            Assert.AreEqual(500 * Unit, SeaPlan.Allowance(program, 0, 500 * Unit));
            Assert.AreEqual(0, SeaPlan.Reserve(program, 0, 500 * Unit));
            Assert.AreEqual(0, SeaPlan.Reserve(null, 3, 500 * Unit));
            Assert.AreEqual(-1, SeaPlan.NextStage(program, 0));
        }

        [Test]
        public void AnAllowanceNeverExceedsTheSea()
        {
            var program = Small((SeaPlan.StageIds[0], 400), (SeaPlan.StageIds[1], 400), (SeaPlan.StageIds[2], 400));
            Assert.AreEqual(Slacked(400 * Unit), SeaPlan.Allowance(program, 0, 500 * Unit));
            Assert.AreEqual(500 * Unit, SeaPlan.Allowance(program, 1, 500 * Unit), "capped at the body");
            Assert.AreEqual(0, SeaPlan.Reserve(program, 1, 500 * Unit));
        }

        /// <summary>A shore pump placed at the test pond (as PumpRulesTests places it), with its empty tank.</summary>
        private static Building PlacedShorePump()
        {
            var pond = new Pond();
            var ground = new SphereGround { Surface = p => pond.GroundRadius(p.normalized) };
            var world = BuildingFixture.World(ground);
            world.Water = pond;
            var ledger = new BuildingLedger();
            int id = BuildRules.Place(BuildingFixture.Query(BuildingKind.ShorePump, BuildingFixture.OnSphere(4), 0), ledger,
                BuildingFixture.Sites(), BuildingFixture.Wallet(StageGate.Count, 1000000), world, BuildingFixture.Evaluator(ground), ground,
                out var check);
            Assert.Greater(id, 0, check.Reason);
            return ledger.Find(id);
        }

        [Test]
        public void APumpStopsAtTheReserveAndSaysSo()
        {
            var works = new WaterWorks(new[] { 100 * Unit });
            var tank = new HarvestInventory(1000 * Unit, MaterialId.Water);
            // A placed pump for the status; the strokes go into a large tank of the test so its own tank never fills.
            var pump = PlacedShorePump();
            var spot = new WaterIntakeSpot { Body = 0, FloorFill = 0 };
            double carry = 0;
            long reserve = 70 * Unit;
            Assert.AreEqual(PumpStatus.Pumping, PumpRules.StatusOf(pump, works, spot, reserve));
            Assert.AreEqual(30 * Unit, PumpRules.Advance(works, 0, 0, tank, 1e9, 100, ref carry, reserve), "down to the reserve");
            Assert.AreEqual(0, PumpRules.Advance(works, 0, 0, tank, 1e9, 100, ref carry, reserve), "and no further");
            Assert.AreEqual(70 * Unit, works.Remaining(0));
            Assert.AreEqual(PumpStatus.Reserved, PumpRules.StatusOf(pump, works, spot, reserve));
            // The next sea stage lowers the reserve: the same pump goes on.
            Assert.AreEqual(PumpStatus.Pumping, PumpRules.StatusOf(pump, works, spot, 20 * Unit));
            Assert.AreEqual(50 * Unit, PumpRules.Advance(works, 0, 0, tank, 1e9, 100, ref carry, 20 * Unit));
            // A pump whose own floor lies above the reserve is out of reach, not reserved.
            var high = new WaterIntakeSpot { Body = 0, FloorFill = .5f };
            Assert.AreEqual(PumpStatus.OutOfReach, PumpRules.StatusOf(pump, works, high, 20 * Unit));
            Assert.AreEqual(0, PumpRules.Advance(works, 0, .5f, tank, 1e9, 100, ref carry, 0));
            Assert.AreEqual(100 * Unit, works.Drawn(0) + works.Remaining(0), "nothing is lost");
            Assert.AreEqual(works.Drawn(0), tank.Amount, "every drawn cm³ is in the tank");
        }

        [Test]
        public void APumpThatWouldLeaveOnlyPuddlesEmptiesTheBody()
        {
            var pond = new Pond();
            // From the rim the lift of a shore pump ends far above the bed: it leaves a real share.
            var rim = WaterIntake.Probe(pond, BuildingFixture.OnSphere(Pond.Offset + Pond.Basin - 2), 24, 6);
            Assert.IsTrue(rim.Found);
            Assert.Greater(rim.FloorFill, WaterIntake.SumpShare, "a pump high on the shore leaves water");
            // A floating pump (no lift limit) that reaches the bed 6 m from the deepest point would leave about 1.5 % of
            // the cone: the puddle rule lets it empty the pond.
            var low = WaterIntake.Probe(pond, BuildingFixture.OnSphere(Pond.Offset + 16), 10, float.PositiveInfinity);
            Assert.IsTrue(low.Found);
            Assert.Greater(low.Bed, pond.Bed(0) + WaterIntake.DeepestTolerance, "it does not reach the deepest point itself");
            Assert.LessOrEqual(pond.FillAt(0, low.Bed + WaterIntake.Margin), WaterIntake.SumpShare, "its floor lies in the puddle range");
            Assert.AreEqual(0, low.FloorFill, "so it leaves nothing");
            Assert.IsTrue(float.IsNegativeInfinity(low.FloorLevel));
        }

        /// <summary>A state of the shipped program after <paramref name="stage"/> stages, nothing loaded.</summary>
        private static FreightSnapshot Saved(FreightProgram program, int stage)
        {
            var state = new EarthFreight(program).Capture();
            state.stage = state.rewardedContracts = stage;
            Assert.IsNull(EarthFreight.Check(program, state));
            return state;
        }

        [Test]
        public void SeaWaterAnOlderSaveSoldCountsForTheSeaStagesAhead()
        {
            var program = Shipped();
            int water = (int)MaterialId.Water;
            long first = SeaPlan.WaterOf(program.Contracts[StageGate.FirstEbb - 1]);
            long second = SeaPlan.WaterOf(program.Contracts[StageGate.GreatEbb - 1]);
            long third = SeaPlan.WaterOf(program.Contracts[StageGate.DrySea - 1]);

            // Before the first ebb: everything drawn waits for the sea stages.
            var early = Saved(program, StageGate.Suction);
            early.CreditSeaWater(program, 30000 * Unit);
            Assert.AreEqual(30000 * Unit, early.seaAdvance);
            Assert.AreEqual(0, early.advanceByMaterial[water], "the running stage asks for no water");
            Assert.IsNull(EarthFreight.Check(program, early));

            // The first ebb runs: it is covered at once, the rest waits for the great ebb.
            var running = Saved(program, StageGate.FirstEbb - 1);
            running.CreditSeaWater(program, 30000 * Unit);
            Assert.AreEqual(first, running.advanceByMaterial[water]);
            Assert.AreEqual(30000 * Unit - first, running.seaAdvance);
            Assert.IsNull(EarthFreight.Check(program, running));

            // The first ebb counts as done (old stages 9 and 10): its share explains that much of the drawn water.
            var later = Saved(program, StageGate.RobotWorks);
            later.CreditSeaWater(program, 30000 * Unit);
            Assert.AreEqual(30000 * Unit - first, later.seaAdvance);
            later = Saved(program, StageGate.RobotWorks);
            later.CreditSeaWater(program, first / 2);
            Assert.AreEqual(0, later.seaAdvance, "less than the finished stages took: nothing to credit");

            // Never more than the stages ahead ask for.
            var drained = Saved(program, StageGate.Start);
            drained.CreditSeaWater(program, SeaVolume());
            Assert.AreEqual(first + second + third, drained.seaAdvance);
            var done = Saved(program, StageGate.CoreBore);
            done.CreditSeaWater(program, SeaVolume());
            Assert.AreEqual(0, done.seaAdvance);
        }

        [Test]
        public void WaterInTheOpenContainerIsNotCreditedTwice()
        {
            var program = Shipped();
            int water = (int)MaterialId.Water;
            long first = SeaPlan.WaterOf(program.Contracts[StageGate.FirstEbb - 1]);
            var state = Saved(program, StageGate.FirstEbb - 1);
            state.loadsByMaterial[water] = 5000 * Unit;
            Assert.IsNull(EarthFreight.Check(program, state));
            state.CreditSeaWater(program, 9000 * Unit);
            Assert.AreEqual(4000 * Unit, state.advanceByMaterial[water], "what the container holds is no advance");
            Assert.AreEqual(0, state.seaAdvance);
            Assert.IsNull(EarthFreight.Check(program, state));
            // A container that the credit would overfill keeps its load; the surplus waits for the next sea stage.
            state = Saved(program, StageGate.FirstEbb - 1);
            state.loadsByMaterial[water] = first - 1000 * Unit;
            state.CreditSeaWater(program, first + 20000 * Unit);
            Assert.AreEqual(1000 * Unit, state.advanceByMaterial[water]);
            Assert.AreEqual(20000 * Unit, state.seaAdvance);
            Assert.IsNull(EarthFreight.Check(program, state));
        }

        [Test]
        public void AWaitingAdvanceShrinksTheSeaStageWhenItBegins()
        {
            var program = Shipped();
            long first = SeaPlan.WaterOf(program.Contracts[StageGate.FirstEbb - 1]);
            // One stage before the first ebb, loaded and fired.
            var state = Saved(program, StageGate.FirstEbb - 2);
            state.seaAdvance = first + 500 * Unit;
            var freight = new EarthFreight(program);
            freight.Restore(state);
            Assert.AreEqual(first + 500 * Unit, freight.SeaAdvance);
            var contract = freight.Contracts.Current;
            foreach (var requirement in contract.Requirements)
            {
                var pack = new HarvestInventory(requirement.Volume);
                Assert.IsTrue(pack.TryAdd(requirement.Material, requirement.Volume));
                Assert.AreEqual(requirement.Volume, freight.Load(pack, requirement.Material));
            }
            long credits = freight.Credits;
            for (int i = 0; i < 4000 && freight.CheckFire() != FireCheck.Ready; i++) freight.Advance(.5f);
            Assert.AreEqual(FireCheck.Ready, freight.CheckFire());
            Assert.IsTrue(freight.Fire());
            for (int i = 0; i < 200 && freight.ShotFlying; i++) freight.Advance(.5f);
            Assert.AreEqual(StageGate.FirstEbb - 1, freight.CompletedContracts);
            Assert.IsTrue(SeaPlan.IsSeaStage(freight.Contracts.Current));
            // The whole water share is covered; nothing was paid for it again.
            Assert.AreEqual(first, freight.StageProgress(MaterialId.Water), "the first ebb's water counts as delivered");
            Assert.AreEqual(500 * Unit, freight.SeaAdvance, "the rest waits for the great ebb");
            Assert.AreEqual(0, freight.Contracts.Delivered(MaterialId.Water), "no water was booked");
            Assert.Greater(freight.Credits, credits, "the fired stage itself was paid");
            Assert.AreEqual(500 * Unit, freight.Capture().seaAdvance, "and it is saved");
        }
    }
}
