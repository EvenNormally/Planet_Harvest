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
    public class ContractLedgerTests
    {
        private const long Unit = HarvestInventory.CubicMetre;
        private const string ContractAsset = "Assets/_Game/ScriptableObjects/ElevatorContracts_Akt1.asset";

        private static long[] Volumes(params (MaterialId material, int cubicMetres)[] contents)
        {
            var volumes = new long[HarvestInventory.MaterialSlots];
            foreach (var (material, amount) in contents) volumes[(int)material] = amount * Unit;
            return volumes;
        }

        [Test]
        public void SalesCountForTheTotalsButNeverForAStage()
        {
            var ledger = new ContractLedger(TestFreight.Act1());
            ledger.RecordSale(MaterialId.Soil, 500 * Unit);
            ledger.RecordSale(MaterialId.Stone, 500 * Unit);
            ledger.RecordSale(MaterialId.Stone, Unit);
            ledger.RecordSale(MaterialId.Quartz, 0);
            Assert.AreEqual(0, ledger.Completed, "Only a shot completes a stage.");
            Assert.AreEqual("landevertrag", ledger.Current.Id);
            Assert.AreEqual(501 * Unit, ledger.Delivered(MaterialId.Stone));
            Assert.AreEqual(1001 * Unit, ledger.TotalDelivered);
            Assert.Throws<ArgumentOutOfRangeException>(() => ledger.RecordSale(MaterialId.Regolith, Unit));
            Assert.Throws<ArgumentOutOfRangeException>(() => ledger.RecordSale(MaterialId.Soil, -1));
            Assert.AreEqual(1001 * Unit, ledger.TotalDelivered);
        }

        [Test]
        public void EveryShotCompletesExactlyOneStageAndPaysItsBonusOnce()
        {
            var ledger = new ContractLedger(TestFreight.Act1());
            var bonuses = new[] { 10, 15, 20, 30 };
            var ids = new[] { "landevertrag", "tragwerk", "stromleitungen", "orbitalsensoren" };
            for (int i = 0; i < 4; i++)
            {
                Assert.AreEqual(ids[i], ledger.Current.Id);
                // Far more than two stages need: still one stage per shot.
                Assert.AreEqual(bonuses[i], ledger.CompleteStage(Volumes((MaterialId.Soil, 100), (MaterialId.Stone, 100))));
                Assert.AreEqual(i + 1, ledger.Completed);
                Assert.AreEqual(i + 1, ledger.Rewarded);
            }
            Assert.AreEqual(400 * Unit, ledger.Delivered(MaterialId.Soil));
            Assert.AreEqual(800 * Unit, ledger.TotalDelivered);
            Assert.IsTrue(ledger.AllComplete);
            Assert.IsNull(ledger.Current);
            Assert.Throws<InvalidOperationException>(() => ledger.CompleteStage(Volumes()));
        }


        [Test]
        public void ABrokenShotLoadIsRejected()
        {
            var ledger = new ContractLedger(TestFreight.Act1());
            Assert.Throws<ArgumentException>(() => ledger.CompleteStage(null));
            Assert.Throws<ArgumentException>(() => ledger.CompleteStage(new long[3]));
            var negative = Volumes();
            negative[(int)MaterialId.Soil] = -1;
            Assert.Throws<ArgumentOutOfRangeException>(() => ledger.CompleteStage(negative));
            Assert.AreEqual(0, ledger.Completed);
            Assert.AreEqual(0, ledger.TotalDelivered);
        }

        [Test]
        public void LegacyCountAssignsEveryCubicMetreToOneContractAndReportsTheRest()
        {
            var program = TestFreight.Act1();
            var rest = new long[HarvestInventory.MaterialSlots];
            Assert.AreEqual(0, ContractLedger.LegacyCount(program, Volumes((MaterialId.Stone, 30)), rest), "No contract without soil.");
            Assert.AreEqual(30 * Unit, rest[(int)MaterialId.Stone]);

            // 30 stone: 12 consumed by the landing contract, 18 left; Tragwerk still lacks its iron.
            var totals = Volumes((MaterialId.Soil, 20), (MaterialId.Stone, 30));
            Assert.AreEqual(1, ContractLedger.LegacyCount(program, totals, rest));
            Assert.AreEqual(18 * Unit, rest[(int)MaterialId.Stone]);
            Assert.AreEqual(0, rest[(int)MaterialId.Soil]);
            Assert.AreEqual(30 * Unit, totals[(int)MaterialId.Stone], "The totals themselves stay untouched.");

            totals = Volumes((MaterialId.Soil, 20), (MaterialId.Stone, 130), (MaterialId.IronOre, 4));
            Assert.AreEqual(2, ContractLedger.LegacyCount(program, totals, rest), "Left-over stone completes nothing later.");
            Assert.AreEqual(106 * Unit, rest[(int)MaterialId.Stone]);
            Assert.AreEqual(0, rest[(int)MaterialId.IronOre]);

            // One stone short of contract 1, whatever later contracts already have; one more finishes one, twelve more three.
            totals = Volumes((MaterialId.Soil, 30), (MaterialId.Stone, 11), (MaterialId.IronOre, 4), (MaterialId.CopperOre, 5));
            Assert.AreEqual(0, ContractLedger.CountCompleted(program, totals));
            totals[(int)MaterialId.Stone] = 12 * Unit;
            Assert.AreEqual(1, ContractLedger.CountCompleted(program, totals));
            totals[(int)MaterialId.Stone] = 24 * Unit;
            Assert.AreEqual(3, ContractLedger.CountCompleted(program, totals));
            Assert.AreEqual(3, ContractLedger.LegacyCount(program, totals, null), "The buffer is optional.");
            Assert.AreEqual(4, ContractLedger.CountCompleted(program, Volumes((MaterialId.Soil, 99), (MaterialId.Stone, 99),
                (MaterialId.IronOre, 99), (MaterialId.CopperOre, 99), (MaterialId.Quartz, 99))));

            Assert.Throws<ArgumentException>(() => ContractLedger.CountCompleted(program, new long[3]));
            Assert.Throws<ArgumentException>(() => ContractLedger.LegacyCount(program, totals, new long[3]));
            var negative = Volumes();
            negative[(int)MaterialId.Soil] = -1;
            Assert.Throws<ArgumentOutOfRangeException>(() => ContractLedger.CountCompleted(program, negative));
        }

        [Test]
        public void RestoreKeepsStageAndBonusesAndRejectsImpossibleCounts()
        {
            var source = new ContractLedger(TestFreight.Act1());
            source.CompleteStage(Volumes((MaterialId.Soil, 20), (MaterialId.Stone, 12)));
            source.RecordSale(MaterialId.Quartz, 7 * Unit);
            var copy = new ContractLedger(TestFreight.Act1());
            copy.Restore(source.CaptureDelivered(), source.Completed, source.Rewarded);
            Assert.AreEqual(1, copy.Completed);
            Assert.AreEqual(1, copy.Rewarded);
            Assert.AreEqual(39 * Unit, copy.TotalDelivered);
            Assert.AreEqual(15, copy.CompleteStage(Volumes()), "Only the bonus of the second stage, never the first again.");
            // The stage is state of its own: large totals do not complete anything.
            copy.Restore(Volumes((MaterialId.Soil, 500), (MaterialId.Stone, 500), (MaterialId.IronOre, 500)), 0, 0);
            Assert.AreEqual(0, copy.Completed);
            // Bonuses still owed (rewarded behind the stage) are paid with the next shot.
            copy.Restore(Volumes(), 2, 1);
            Assert.AreEqual(15 + 20, copy.CompleteStage(Volumes()));
            Assert.AreEqual(3, copy.Rewarded);

            Assert.Throws<ArgumentOutOfRangeException>(() => copy.Restore(source.CaptureDelivered(), 1, 2));
            Assert.Throws<ArgumentOutOfRangeException>(() => copy.Restore(source.CaptureDelivered(), 5, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => copy.Restore(source.CaptureDelivered(), -1, 0));
            Assert.Throws<ArgumentException>(() => copy.Restore(new long[3], 0, 0));
            Assert.Throws<ArgumentException>(() => copy.Restore(null, 0, 0));
        }

        [Test]
        public void FreightSnapshotRoundtripPreservesContractsCreditsAndFlight()
        {
            var freight = new EarthFreight(TestFreight.Act1());
            TestFreight.Deliver(freight, MaterialId.Soil, 20);
            TestFreight.Deliver(freight, MaterialId.Stone, 12);
            var pack = new HarvestInventory(20 * Unit);
            pack.TryAdd(MaterialId.Stone, 12 * Unit);
            freight.Load(pack, MaterialId.Stone);
            freight.Advance(EarthFreight.LiftSeconds / 2);
            var json = JsonUtility.ToJson(freight.Capture());
            var restored = new EarthFreight(TestFreight.Act1());
            restored.Restore(JsonUtility.FromJson<FreightSnapshot>(json));
            Assert.AreEqual(freight.Credits, restored.Credits);
            Assert.AreEqual(1, restored.CompletedContracts);
            Assert.AreEqual(MaterialId.Stone, restored.Flying);
            Assert.AreEqual(12 * Unit, restored.InFlight);
            TestFreight.Deliver(restored, MaterialId.IronOre, 4);
            TestFreight.Deliver(freight, MaterialId.IronOre, 4);
            Assert.AreEqual(60 + 30 + 45 + 15, restored.Credits);
            Assert.AreEqual(freight.Credits, restored.Credits);
            Assert.AreEqual(2, restored.CompletedContracts);
            Assert.AreEqual(freight.CompletedContracts, restored.CompletedContracts);
            Assert.AreEqual(24 * Unit, restored.Delivered(MaterialId.Stone));
            Assert.AreEqual(freight.Contracts.Rewarded, restored.Contracts.Rewarded);
        }

        [Test]
        public void VersionOneSaveMigratesWithoutRetroactiveBonus()
        {
            // Literal version 1 layout as written by the previous build (arrays per order index).
            const string legacy = "{\"version\":1,\"world\":\"earth\",\"removed\":[],\"freight\":{\"credits\":57," +
                "\"delivered\":[22000000,12000000,0,0,0],\"loads\":[3000000,0,0,0,1000000],\"flying\":0,\"returning\":false,\"progress\":0.0}}";
            string path = Path.Combine(Application.temporaryCachePath, Guid.NewGuid() + ".json.gz");
            try
            {
                var file = JsonUtility.FromJson<ExpeditionSnapshot>(legacy);
                ExpeditionSnapshot.Write(path, file);
                var state = ExpeditionSnapshot.Read(path);
                var program = TestFreight.Act1();
                state.Upgrade(program);
                Assert.AreEqual(ExpeditionSnapshot.CurrentVersion, state.version);
                Assert.IsNull(state.freight.delivered);
                // Contract 2 asks for neither soil nor quartz: what waited in the containers is sold by the migration to 31.
                Assert.AreEqual(1, state.freight.stage);
                Assert.AreEqual(25 * Unit, state.freight.deliveredByMaterial[(int)MaterialId.Soil]);
                Assert.AreEqual(Unit, state.freight.deliveredByMaterial[(int)MaterialId.Quartz]);
                Assert.AreEqual(0, state.freight.loadsByMaterial[(int)MaterialId.Soil]);
                Assert.AreEqual(0, state.freight.loadsByMaterial[(int)MaterialId.Quartz]);
                Assert.AreEqual(1, state.freight.rewardedContracts);
                var freight = new EarthFreight(program);
                freight.Restore(state.freight);
                Assert.AreEqual(57 + 3 + 26, freight.Credits, "3 m³ soil and 1 m³ quartz sold, no bonus paid afterwards.");
                Assert.AreEqual(1, freight.CompletedContracts);
                // The second stage pays its own load and bonus; the landing bonus counts as already settled.
                TestFreight.Deliver(freight, MaterialId.Stone, 12);
                Assert.AreEqual(86, freight.Credits);
                TestFreight.Deliver(freight, MaterialId.IronOre, 4);
                Assert.AreEqual(86 + 30 + 45 + 15, freight.Credits);
                state.Upgrade(program);
                Assert.AreEqual(ExpeditionSnapshot.CurrentVersion, state.version, "Upgrading twice is a no-op.");
            }
            finally { File.Delete(path); }
        }

        [Test]
        public void PlanetProgressCountsOnlyOrbitArrivals()
        {
            var freight = new EarthFreight(TestFreight.Act1());
            var pack = new HarvestInventory(40 * Unit);
            pack.TryAdd(MaterialId.Soil, 25 * Unit);
            Assert.AreEqual(19 * Unit, freight.Load(pack, MaterialId.Soil, 19 * Unit));
            var waiting = PlanetProgress.Measure(1000, freight, pack.Amount);
            Assert.AreEqual(19 * Unit, waiting.AtElevator);
            Assert.AreEqual(6 * Unit, waiting.Carried);
            Assert.AreEqual(0, waiting.InOrbit);
            Assert.AreEqual(6 * Unit, freight.Load(pack, MaterialId.Soil), "1 m³ fills the container, 5 m³ are sold.");
            var climbing = PlanetProgress.Measure(1000, freight, pack.Amount);
            Assert.AreEqual(20 * Unit, climbing.InFlight);
            Assert.AreEqual(0, climbing.AtElevator);
            Assert.AreEqual(0, climbing.Carried);
            Assert.AreEqual(5 * Unit, climbing.InOrbit, "A sale is in orbit at once.");
            Assert.AreEqual(.005, climbing.OrbitFraction, 1e-12);
            freight.Advance(EarthFreight.LiftSeconds);
            Assert.AreEqual(20 * Unit, PlanetProgress.Measure(1000, freight, 0).InFlight, "The barrel is not orbit.");
            TestFreight.Deliver(freight, MaterialId.Stone, 12);
            var arrived = PlanetProgress.Measure(1000, freight, 0);
            Assert.AreEqual(37 * Unit, arrived.InOrbit);
            Assert.AreEqual(0, arrived.InFlight);
            Assert.AreEqual(0, arrived.AtElevator);
            Assert.AreEqual(.037, arrived.OrbitFraction, 1e-12);
        }

        [Test]
        public void ProgramRejectsInconsistentDefinitions()
        {
            var soil = new MaterialSpec(MaterialId.Soil, "Erde", 1500, 1, 20, ContainerKind.PressTub, Color.white);
            Assert.Throws<ArgumentException>(() => new FreightProgram(new[] { soil, soil }, new ContractSpec[0]));
            Assert.Throws<ArgumentException>(() => new FreightProgram(new[] { soil },
                new[] { new ContractSpec("x", "X", "", 0, new MaterialRequirement(MaterialId.Stone, 1)) }));
            Assert.Throws<ArgumentException>(() => new ContractSpec("y", "Y", "", 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new MaterialRequirement(MaterialId.Soil, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new MaterialSpec(MaterialId.None, "Luft", 1, 1, 1, ContainerKind.Barrel, Color.white));
            Assert.AreEqual(1500, soil.MassKg(Unit), 1e-9);
            Assert.AreEqual("Erde", new MaterialSpec(MaterialId.Soil, "", 1500, 1, 20, ContainerKind.PressTub, Color.white).Name);
        }

        [Test]
        public void ConfiguredAct1AssetKeepsTheLandingContract()
        {
            var set = AssetDatabase.LoadAssetAtPath<ElevatorContractSet>(ContractAsset);
            Assert.NotNull(set, ContractAsset);
            var program = set.CreateProgram();
            var landing = program.Contracts[0];
            Assert.AreEqual("landevertrag", landing.Id);
            Assert.AreEqual(2, landing.Requirements.Count);
            Assert.AreEqual(MaterialId.Soil, landing.Requirements[0].Material);
            Assert.AreEqual(20, landing.Requirements[0].CubicMetres);
            Assert.AreEqual(MaterialId.Stone, landing.Requirements[1].Material);
            Assert.AreEqual(12, landing.Requirements[1].CubicMetres);
            Assert.GreaterOrEqual(program.Contracts.Count, 2);
            foreach (var material in program.Materials)
            {
                Assert.Greater(material.DensityKgPerCubicMetre, 0, material.Name);
                Assert.Greater(material.ContainerCubicMetres, 0, material.Name);
            }
            Assert.AreEqual(2600, program.Material(MaterialId.Stone).MassKg(Unit), 1e-6);
            Assert.AreEqual(80, program.Material(MaterialId.Quartz).CreditsFor(3 * Unit));
        }
    }
}
