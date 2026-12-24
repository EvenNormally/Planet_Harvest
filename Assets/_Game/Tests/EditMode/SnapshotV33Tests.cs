using System;
using System.IO;
using NUnit.Framework;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using UnityEditor;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Save version 32 → 33: the campaign has 12 instead of 18 stages. The stage index moves to the new list, a flying
    /// shot arrives first, the load of the old stage fills the new containers or is sold; no cm³ and no credit is lost or
    /// doubled. Older versions still count with the frozen list of their time.
    /// </summary>
    public class SnapshotV33Tests
    {
        private const long Unit = HarvestInventory.CubicMetre;
        private const string ContractAsset = "Assets/_Game/ScriptableObjects/ElevatorContracts_Akt1.asset";
        /// <summary>Completed stages of the new list by completed stages of the old one, as decided.</summary>
        private static readonly int[] Mapping = { 0, 1, 1, 2, 3, 4, 4, 5, 5, 6, 7, 7, 8, 9, 10, 10, 11, 11, 12 };

        private FreightProgram program, legacy;

        [SetUp]
        public void Load()
        {
            var set = AssetDatabase.LoadAssetAtPath<ElevatorContractSet>(ContractAsset);
            Assert.NotNull(set, ContractAsset);
            program = set.CreateProgram();
            legacy = LegacyProgram.V32(program);
        }

        /// <summary>A running game of the old list with <paramref name="completed"/> stages done and some volume in orbit.</summary>
        private EarthFreight Old(int completed, Action<FreightSnapshot> change = null)
        {
            var state = new EarthFreight(legacy).Capture();
            state.stage = state.rewardedContracts = completed;
            state.credits = 1000;
            foreach (var spec in legacy.Materials) state.deliveredByMaterial[(int)spec.Id] = 7 * Unit + 1234;
            change?.Invoke(state);
            var freight = new EarthFreight(legacy);
            freight.Restore(state);
            return freight;
        }

        private static void Fill(EarthFreight freight, MaterialId material, long volume)
        {
            var pack = new HarvestInventory(volume);
            Assert.IsTrue(pack.TryAdd(material, volume));
            Assert.AreEqual(volume, freight.Load(pack, material));
        }

        /// <summary>Loads the running stage completely; the arm brings everything into the barrel.</summary>
        private static void LoadStage(EarthFreight freight)
        {
            foreach (var requirement in freight.Contracts.Current.Requirements) Fill(freight, requirement.Material, requirement.Volume);
            while (freight.Flying != MaterialId.None) freight.Advance(EarthFreight.LiftSeconds);
        }

        private static ExpeditionSnapshot Save(FreightSnapshot freight, int version = 32) =>
            new ExpeditionSnapshot { version = version, host = new MinerSnapshot(), freight = freight };

        /// <summary>Loads the save as the game does; the balance closes, the running rules accept the freight.</summary>
        private ExpeditionSnapshot Upgraded(ExpeditionSnapshot state, string context = "")
        {
            var extracted = new long[HarvestInventory.MaterialSlots];
            foreach (var spec in program.Materials) extracted[(int)spec.Id] = state.Booked(spec.Id);
            state = JsonUtility.FromJson<ExpeditionSnapshot>(JsonUtility.ToJson(state));
            state.Upgrade(program);
            Assert.AreEqual(ExpeditionSnapshot.CurrentVersion, state.version, context);
            Assert.IsNull(EarthFreight.Check(program, state.freight), context);
            Assert.DoesNotThrow(() => state.ValidateBalance(program, extracted), context);
            Assert.DoesNotThrow(() => new EarthFreight(program).Restore(state.freight), context);
            return state;
        }

        private long Value(MaterialId material, long before, long volume) =>
            program.Material(material).CreditsFor(before + volume) - program.Material(material).CreditsFor(before);

        // ------------------------------------------------------------------ the frozen list

        [Test]
        public void TheOldStageListIsFrozenAndOnlyTheCampaignIsRenumbered()
        {
            Assert.IsTrue(LegacyProgram.IsCampaign(program), "the contract asset is the campaign of version 33");
            Assert.AreEqual(18, legacy.Contracts.Count);
            Assert.AreEqual(18, LegacyProgram.CountV32);
            Assert.AreEqual("landevertrag", legacy.Contracts[0].Id);
            Assert.AreEqual("letzte_lieferung", legacy.Contracts[17].Id);
            long bonus = 0, volume = 0;
            foreach (var contract in legacy.Contracts)
            {
                bonus += contract.BonusCredits;
                volume += contract.RequiredVolume;
            }
            Assert.AreEqual(11735, bonus);
            Assert.AreEqual(632158 * Unit, volume);
            Assert.AreEqual(program.Materials.Count, legacy.Materials.Count);

            var act = TestFreight.Act1();
            Assert.AreSame(act, LegacyProgram.V32(act), "another program was never renumbered");
            Assert.AreSame(legacy, LegacyProgram.V32(legacy));
            Assert.IsNull(LegacyProgram.V32(null));
        }

        [Test]
        public void TheMappingCoversEveryOldStageAndNeverDecreases()
        {
            for (int old = 0; old < Mapping.Length; old++) Assert.AreEqual(Mapping[old], LegacyProgram.StageAfterV32(old), $"old stage {old}");
            Assert.AreEqual(program.Contracts.Count, LegacyProgram.StageAfterV32(LegacyProgram.CountV32), "a finished campaign stays finished");
            Assert.Throws<ArgumentOutOfRangeException>(() => LegacyProgram.StageAfterV32(-1));
            Assert.Throws<ArgumentOutOfRangeException>(() => LegacyProgram.StageAfterV32(19));
        }

        // ------------------------------------------------------------------ 32 → 33

        [Test]
        public void EveryOldStageLoadsAtItsNewStageWithoutCredits()
        {
            for (int old = 0; old <= 18; old++)
            {
                var before = Old(old).Capture();
                var freight = Upgraded(Save(before), $"old stage {old}").freight;
                Assert.AreEqual(Mapping[old], freight.stage, $"old stage {old}");
                Assert.AreEqual(Mapping[old], freight.rewardedContracts, $"old stage {old}");
                Assert.AreEqual(before.credits, freight.credits, $"old stage {old}");
                Assert.AreEqual(before.unlocked, freight.unlocked & before.unlocked, $"old stage {old}: nothing locks again");
                if (freight.stage < program.Contracts.Count)
                    foreach (var requirement in program.Contracts[freight.stage].Requirements)
                        Assert.AreNotEqual(0, freight.unlocked & (1 << (int)requirement.Material), $"old stage {old}: {requirement.Material} is asked for");
            }
        }

        [Test]
        public void OwedBonusesStayBehindTheStage()
        {
            var freight = Upgraded(Save(Old(9, s => s.rewardedContracts = 4).Capture())).freight;
            Assert.AreEqual(6, freight.stage);
            Assert.AreEqual(3, freight.rewardedContracts);
        }

        [Test]
        public void LoadTheNewStageAsksForStaysAndTheRestIsSold()
        {
            // Old stage 5 (60 m³ stone, 8 m³ iron) runs; the save lands before "Werkstatthalle" (iron, copper, quartz).
            var old = Old(4);
            Fill(old, MaterialId.IronOre, 5 * Unit + 7);
            Fill(old, MaterialId.Stone, 40 * Unit);
            var before = old.Capture();
            var state = Upgraded(Save(before));
            var freight = state.freight;
            Assert.AreEqual(3, freight.stage);
            Assert.AreEqual(5 * Unit + 7, freight.loadsByMaterial[(int)MaterialId.IronOre]);
            Assert.AreEqual(0, freight.loadsByMaterial[(int)MaterialId.Stone]);
            Assert.AreEqual(47 * Unit + 1234, freight.deliveredByMaterial[(int)MaterialId.Stone]);
            long earned = Value(MaterialId.Stone, 7 * Unit + 1234, 40 * Unit);
            Assert.Greater(earned, 0);
            Assert.AreEqual(before.credits + earned, freight.credits);
            Assert.AreEqual(before.soldCredits + earned, freight.soldCredits);
            Assert.AreEqual(before.soldVolume + 40 * Unit, freight.soldVolume);
            Assert.IsEmpty(freight.queue, "the larger container is not full");

            // A second pass changes nothing.
            string once = JsonUtility.ToJson(freight);
            state.Upgrade(program);
            Assert.AreEqual(once, JsonUtility.ToJson(state.freight));
        }

        [Test]
        public void BarrelArmAndDeckComeBackToTheContainers()
        {
            // Old stage 12 (12 titanium, 10 iron, 6 copper): one container in the barrel, one on the arm, one half full.
            var old = Old(11);
            Fill(old, MaterialId.Titanium, 12 * Unit);
            old.Advance(EarthFreight.LiftSeconds);
            Fill(old, MaterialId.IronOre, 10 * Unit);
            old.Advance(EarthFreight.ReturnSeconds + 1);
            Fill(old, MaterialId.CopperOre, 4 * Unit);
            var before = old.Capture();
            Assert.AreEqual(12 * Unit, before.chamberByMaterial[(int)MaterialId.Titanium], "precondition: barrel");
            Assert.AreEqual((MaterialId.IronOre, 10 * Unit), (before.flying, before.cabinLoad), "precondition: arm");
            var freight = Upgraded(Save(before)).freight;
            Assert.AreEqual(7, freight.stage);
            Assert.AreEqual(12 * Unit, freight.loadsByMaterial[(int)MaterialId.Titanium]);
            Assert.AreEqual(10 * Unit, freight.loadsByMaterial[(int)MaterialId.IronOre]);
            Assert.AreEqual(4 * Unit, freight.loadsByMaterial[(int)MaterialId.CopperOre]);
            Assert.AreEqual(0, freight.chamberByMaterial[(int)MaterialId.Titanium]);
            Assert.AreEqual(MaterialId.None, freight.flying);
            Assert.AreEqual(0, freight.cabinLoad);
            Assert.AreEqual(0f, freight.progress);
            Assert.AreEqual(before.credits, freight.credits, "nothing sold, nothing paid");
        }

        [Test]
        public void AFullContainerOfTheNewStageWaitsForTheLoader()
        {
            // Old stage 18 (3000 core, 2000 gold, 1200 crystal) → "Kernbohrung" asks for the same core and gold.
            var old = Old(17);
            LoadStage(old);
            Assert.AreEqual(FireCheck.Ready, old.CheckFire(), "precondition: everything in the barrel, not fired");
            var before = old.Capture();
            var freight = Upgraded(Save(before)).freight;
            Assert.AreEqual(11, freight.stage);
            CollectionAssert.AreEquivalent(new[] { (int)MaterialId.Gold, (int)MaterialId.CoreMaterial }, freight.queue);
            Assert.AreEqual(3000 * Unit, freight.loadsByMaterial[(int)MaterialId.CoreMaterial]);
            Assert.AreEqual(before.credits + Value(MaterialId.Crystal, 7 * Unit + 1234, 1200 * Unit), freight.credits);
            var live = new EarthFreight(program);
            live.Restore(freight);
            Assert.AreEqual(CapsuleState.Ready, live.State(MaterialId.Gold));
        }

        [Test]
        public void UnpaidDeviceLoadEarnsNothingWhetherKeptOrSold()
        {
            var old = Old(4);
            old.DeliverDirect(MaterialId.Stone, 10 * Unit, false);
            Fill(old, MaterialId.Stone, 30 * Unit);
            old.DeliverDirect(MaterialId.IronOre, 3 * Unit, false);
            Fill(old, MaterialId.IronOre, 2 * Unit);
            var before = old.Capture();
            Assert.AreEqual(10 * Unit, before.unpaidByMaterial[(int)MaterialId.Stone], "precondition");
            var freight = Upgraded(Save(before)).freight;
            Assert.AreEqual(before.credits + Value(MaterialId.Stone, 7 * Unit + 1234, 30 * Unit), freight.credits, "30 of 40 m³ pay");
            Assert.AreEqual(before.soldVolume + 30 * Unit, freight.soldVolume);
            Assert.AreEqual(47 * Unit + 1234, freight.deliveredByMaterial[(int)MaterialId.Stone], "all 40 m³ are in orbit");
            Assert.AreEqual(0, freight.unpaidByMaterial[(int)MaterialId.Stone]);
            Assert.AreEqual(3 * Unit, freight.unpaidByMaterial[(int)MaterialId.IronOre], "kept load keeps its mark");
            var live = new EarthFreight(program);
            live.Restore(freight);
            Assert.AreEqual(Value(MaterialId.IronOre, 7 * Unit + 1234, 2 * Unit), live.ValueOf(MaterialId.IronOre));
        }

        [Test]
        public void APaidAdvanceCountsForTheNewStageAndIsNeverPaidAgain()
        {
            // Old stage 5 with 6 m³ iron and 20 m³ stone delivered ahead: iron counts on, stone just stays delivered.
            var old = Old(4, s =>
            {
                s.advanceByMaterial[(int)MaterialId.IronOre] = 6 * Unit;
                s.advanceByMaterial[(int)MaterialId.Stone] = 20 * Unit;
            });
            var before = old.Capture();
            var freight = Upgraded(Save(before)).freight;
            Assert.AreEqual(6 * Unit, freight.advanceByMaterial[(int)MaterialId.IronOre]);
            Assert.AreEqual(0, freight.advanceByMaterial[(int)MaterialId.Stone]);
            Assert.AreEqual(before.credits, freight.credits);
            CollectionAssert.AreEqual(before.deliveredByMaterial, freight.deliveredByMaterial);
            var live = new EarthFreight(program);
            live.Restore(freight);
            // The amounts of the new stage come from the shipped list, so tuning it does not break the rule tested here.
            var stage = program.Contracts[3];
            long iron = 0;
            long expected = live.Credits + stage.BonusCredits;
            foreach (var requirement in stage.Requirements)
            {
                long open = requirement.CubicMetres * Unit - (requirement.Material == MaterialId.IronOre ? 6 * Unit : 0);
                if (requirement.Material == MaterialId.IronOre) iron = open;
                expected += Value(requirement.Material, 7 * Unit + 1234, open);
            }
            Assert.Greater(iron, 0, "the new stage asks for iron ore");
            Assert.AreEqual(iron, live.StageCapacity(MaterialId.IronOre), "the advance shortens the stage");
            TestFreight.Complete(live, 1);
            Assert.AreEqual(expected, live.Credits, "only the new load and the bonus of the new stage");
            Assert.AreEqual(4, live.Contracts.Rewarded);
        }

        [Test]
        public void AFlyingShotArrivesBeforeTheStagesAreMapped()
        {
            for (int running = 0; running < 18; running++)
            {
                var old = Old(running);
                LoadStage(old);
                Assert.IsTrue(old.Fire(), $"old stage {running + 1}");
                old.Advance(EarthFreight.IgnitionSeconds + 1);
                var before = old.Capture();
                Assert.IsTrue(before.shot, "precondition");
                old.Advance(EarthFreight.ShotSeconds);
                var arrived = old.Capture();
                Assert.AreEqual(running + 1, arrived.stage, "precondition");

                var freight = Upgraded(Save(before), $"shot of old stage {running + 1}").freight;
                Assert.AreEqual(Mapping[running + 1], freight.stage, $"shot of old stage {running + 1}");
                Assert.AreEqual(Mapping[running + 1], freight.rewardedContracts);
                Assert.AreEqual(arrived.credits, freight.credits, "load and bonus exactly once, as the arrival pays them");
                CollectionAssert.AreEqual(arrived.deliveredByMaterial, freight.deliveredByMaterial);
                Assert.AreEqual(before.arrivals + 1, freight.arrivals);
                Assert.AreEqual((arrived.lastMaterial, arrived.lastVolume, arrived.lastCredits),
                    (freight.lastMaterial, freight.lastVolume, freight.lastCredits));
                Assert.IsFalse(freight.shot);
                Assert.AreEqual(0f, freight.shotProgress);
            }
        }

        [Test]
        public void EveryRunningStageKeepsTheBalanceInEveryLoadingPhase()
        {
            for (int running = 0; running < 18; running++)
                for (int phase = 0; phase < 4; phase++)
                {
                    var old = Old(running);
                    var needs = old.Contracts.Current.Requirements;
                    // 0: containers half full, 1: the first on its way up, 2: the first in the barrel, 3: all in the barrel.
                    for (int i = 0; i < needs.Count; i++)
                        Fill(old, needs[i].Material, phase == 3 || (phase > 0 && i == 0) ? needs[i].Volume : needs[i].Volume / 2 + 1);
                    if (phase == 1) old.Advance(1);
                    if (phase == 2) old.Advance(EarthFreight.LiftSeconds + 1);
                    if (phase == 3) while (old.Flying != MaterialId.None) old.Advance(EarthFreight.LiftSeconds);
                    var before = old.Capture();
                    string context = $"old stage {running + 1}, phase {phase}";
                    var freight = Upgraded(Save(before), context).freight;
                    // What the crew has plus what its stage load is still worth neither grows nor shrinks.
                    var live = new EarthFreight(program);
                    live.Restore(freight);
                    long owned = old.Credits, now = live.Credits;
                    foreach (var spec in program.Materials)
                    {
                        owned += old.ValueOf(spec.Id);
                        now += live.ValueOf(spec.Id);
                    }
                    Assert.AreEqual(owned, now, context);
                }
        }

        [Test]
        public void ADamagedFreightIsRefusedInsteadOfConverted()
        {
            var state = Save(Old(4).Capture());
            state.freight.loadsByMaterial[(int)MaterialId.Stone] = 61 * Unit;
            Assert.Throws<InvalidDataException>(() => state.Upgrade(program), "more than the old container holds");
            state = Save(Old(4).Capture());
            state.freight.stage = 19;
            Assert.Throws<InvalidDataException>(() => state.Upgrade(program));
        }

        // ------------------------------------------------------------------ older versions through the whole chain

        /// <summary>Totals that complete exactly the first <paramref name="count"/> contracts of the old list.</summary>
        private long[] Totals(int count)
        {
            var totals = new long[HarvestInventory.MaterialSlots];
            for (int i = 0; i < count; i++)
                foreach (var requirement in legacy.Contracts[i].Requirements) totals[(int)requirement.Material] += requirement.Volume;
            return totals;
        }

        [Test]
        public void Version30And31SavesCountWithTheOldListBeforeTheyAreMapped()
        {
            for (int completed = 0; completed <= 18; completed++)
            {
                var totals = Totals(completed);
                var freight = new FreightSnapshot
                {
                    credits = 500, rewardedContracts = completed, unlocked = Old(completed).Capture().unlocked,
                    deliveredByMaterial = totals, loadsByMaterial = new long[HarvestInventory.MaterialSlots]
                };
                freight.loadsByMaterial[(int)MaterialId.IronOre] = 3 * Unit;
                var save = Save(freight, 30);
                var upgraded = Upgraded(save, $"version 30, {completed} contracts").freight;
                Assert.AreEqual(Mapping[completed], upgraded.stage, $"version 30, {completed} contracts");
                Assert.AreEqual(Mapping[completed], upgraded.rewardedContracts);

                // The same save as the previous build upgraded it (the old list is its own predecessor), stored as version 31.
                var previous = JsonUtility.FromJson<ExpeditionSnapshot>(JsonUtility.ToJson(save));
                previous.Upgrade(legacy);
                Assert.AreEqual(completed, previous.freight.stage, "precondition: the old build's count");
                previous.version = 31;
                Assert.AreEqual(JsonUtility.ToJson(upgraded), JsonUtility.ToJson(Upgraded(previous, $"version 31, {completed} contracts").freight));
            }
        }

        [Test]
        public void AVersion17SaveGetsTheWorkshopGrantByTheOldRuleAndNeverAgain()
        {
            Assert.AreEqual(StageGate.Workshop, ExpeditionSnapshot.WorkshopGrantContracts);
            foreach (int completed in new[] { 1, 2, 6 })
            {
                var freight = new FreightSnapshot
                {
                    credits = 50, rewardedContracts = completed, unlocked = Old(completed).Capture().unlocked,
                    deliveredByMaterial = Totals(completed), loadsByMaterial = new long[HarvestInventory.MaterialSlots]
                };
                var state = Upgraded(Save(freight, 17), $"{completed} contracts");
                bool paid = completed >= 2;
                Assert.AreEqual(Mapping[completed], state.freight.stage);
                Assert.AreEqual(paid, state.workshopGrant, "the running rule reads this flag and pays only without it");
                Assert.AreEqual(paid ? ExpeditionSnapshot.WorkshopGrantCredits : 0, state.migrationGrant);
                Assert.AreEqual(50 + state.migrationGrant, state.freight.credits);
            }
            var saved = Save(Old(2).Capture());
            saved.workshopGrant = true;
            Assert.IsTrue(Upgraded(saved).workshopGrant, "a paid grant stays paid below the new threshold");
        }
    }
}
