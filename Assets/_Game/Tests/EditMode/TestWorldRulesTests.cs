using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PlanetHarvest.Buildings;
using PlanetHarvest.Mining;
using PlanetHarvest.TestWorld;
using PlanetHarvest.UI;

namespace PlanetHarvest.Tests
{
    /// <summary>Pure parts of the test world: report, station account, world balance, limits and the catalogue.</summary>
    public class TestWorldRulesTests
    {
        private const long Unit = HarvestInventory.CubicMetre;

        [Test]
        public void ReportShowsTheWorstRow()
        {
            var report = new StationReport();
            Assert.AreEqual(StationState.Off, report.State);
            report.Info("a", 3);
            Assert.AreEqual(StationState.Info, report.State);
            report.Compare("b", 5, 5);
            Assert.AreEqual(StationState.Ok, report.State);
            report.Reach("c", 5, 4);
            Assert.AreEqual(StationState.Running, report.State, "below the goal it still runs");
            report.Check("d", false, true);
            Assert.AreEqual(StationState.Running, report.State, "pending is not wrong");
            report.Reach("e", 5, 6);
            Assert.AreEqual(StationState.Wrong, report.State, "more than the goal is wrong");
            report.Clear();
            Assert.AreEqual(0, report.Rows.Count);
            Assert.AreEqual(StationState.Off, report.State);
        }

        [Test]
        public void AuditFindsMissingMaterialButAllowsWhatAPlayerAdded()
        {
            var audit = new StationAudit();
            audit.Feed(MaterialId.Stone, 10 * Unit);
            var store = new HarvestInventory(100 * Unit);
            store.TryAdd(MaterialId.Stone, 6 * Unit);
            audit.BeginCount();
            audit.Count(store);
            audit.Count(MaterialId.Stone, 4 * Unit);
            var report = new StationReport();
            audit.Report(report, "balance");
            Assert.AreEqual(StationState.Ok, report.State);
            Assert.AreEqual(0, audit.Missing(MaterialId.Stone));

            audit.BeginCount();
            audit.Count(store);
            report.Clear();
            audit.Report(report, "balance");
            Assert.AreEqual(StationState.Wrong, report.State, "four cubic metres are gone");
            Assert.AreEqual(4 * Unit, audit.Missing(MaterialId.Stone));

            audit.Count(MaterialId.Stone, 9 * Unit);
            report.Clear();
            audit.Report(report, "balance");
            Assert.AreEqual(StationState.Info, report.State, "added by hand");

            audit.Rebase();
            Assert.AreEqual(15 * Unit, audit.Fed(MaterialId.Stone));
            audit.Clear();
            Assert.AreEqual(0, audit.FedTotal);
        }

        [Test]
        public void LedgerBalancesConjuredDiscardedAndRestoredMaterial()
        {
            var ledger = new TestWorldLedger();
            ledger.Rebase(m => m == MaterialId.Stone ? 50 * Unit : 0, m => m == MaterialId.Stone ? 20 * Unit : 0);
            Assert.AreEqual(50 * Unit, ledger.Expected(MaterialId.Stone, 20 * Unit), "the start state is right");
            ledger.Conjure(MaterialId.Stone, 7 * Unit);
            // Five cells mined and booked, then put back by a reset that threw away what the station held.
            Assert.AreEqual(62 * Unit, ledger.Expected(MaterialId.Stone, 25 * Unit));
            ledger.Restore(MaterialId.Stone, 5 * Unit);
            Assert.AreEqual(62 * Unit, ledger.Expected(MaterialId.Stone, 20 * Unit), "putting ground back books nothing");
            var bin = new HarvestInventory(100 * Unit);
            bin.TryAdd(MaterialId.Stone, 12 * Unit);
            ledger.Discard(bin);
            Assert.AreEqual(50 * Unit, ledger.Expected(MaterialId.Stone, 20 * Unit));
        }

        [Test]
        public void AllStationsTogetherStayInTheLimitsOfTheGame()
        {
            var sum = new StationBudget();
            foreach (var station in TestWorldCatalog.Create()) if (!station.OnDemand) sum.Add(station.Budget);
            TestContext.WriteLine($"masts {sum.Masts}, chains {sum.Chains}, " + string.Join(", ", sum.Buildings.Select(b => b.Key + " " + b.Value)));
            Assert.LessOrEqual(sum.Masts, StationBudget.MastLimit);
            foreach (var pair in sum.Buildings)
                Assert.LessOrEqual(pair.Value, BuildingCatalog.Limit(BuildingCatalog.Get(pair.Key), 99, 1), pair.Key.ToString());
        }

        [Test]
        public void PercentilesTakeTheValueThatEnoughFramesStayBelow()
        {
            var frames = new float[100];
            for (int i = 0; i < frames.Length; i++) frames[i] = i + 1;
            Assert.AreEqual(95, TestWorldMeter.Percentile(frames, 100, .95));
            Assert.AreEqual(99, TestWorldMeter.Percentile(frames, 100, .99));
            Assert.AreEqual(100, TestWorldMeter.Percentile(frames, 100, 1));
            Assert.AreEqual(1, TestWorldMeter.Percentile(frames, 1, .95), "only the filled part counts");
            Assert.AreEqual(0, TestWorldMeter.Percentile(frames, 0, .95));
        }

        [Test]
        public void EveryStationHasItsPlaceAndTextsInBothLanguages()
        {
            var texts = Localization.All.ToDictionary(e => e.Key, e => e.Value);
            var ids = new HashSet<string>();
            void Has(string key)
            {
                Assert.IsTrue(texts.TryGetValue(key, out var text), key);
                Assert.IsNotEmpty(text.de, key);
                Assert.IsNotEmpty(text.en, key);
            }
            foreach (var station in TestWorldCatalog.Create())
            {
                Assert.IsTrue(ids.Add(station.Id), station.Id + " is used once");
                Has(station.NameKey);
                Has(station.TipKey);
                Has("testworld.zone." + station.Zone);
                foreach (var scenario in station.Scenarios) Has(scenario.Key);
            }
            foreach (StationUnit unit in System.Enum.GetValues(typeof(StationUnit)))
                if (unit != StationUnit.None && unit != StationUnit.YesNo) Has("testworld.unit." + unit);
        }
    }
}
