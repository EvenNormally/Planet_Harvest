using NUnit.Framework;
using PlanetHarvest.Buildings;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Progression;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>Sorter rules (filter, shares, rest) and the merger (ENTSCHEIDUNGEN.md #238).</summary>
    public sealed class SorterRulesTests
    {
        private const long Unit = BuildingFixture.Unit;

        private static BuildingSnapshot Entry(int id, BuildingKind kind, int x, int y)
        {
            var entry = new BuildingSnapshot { id = id, kind = (int)kind, address = new GridAddress(0, new Vector2Int(x, y), 0), foot = -.25f };
            if (BuildingCatalog.Get(kind).HasStorage) entry.content = new long[HarvestInventory.MaterialSlots];
            return entry;
        }

        private static BuildingLedger Ledger(FreightProgram program, params BuildingSnapshot[] buildings)
        {
            var ledger = new BuildingLedger();
            ledger.Restore(new BuildingsSnapshot { nextId = 1, buildings = buildings }, BuildingFixture.Sites().Capture(), program);
            return ledger;
        }

        private static int[] Rules(SorterMode a, int maskA, int weightA, SorterMode b, int maskB, int weightB, SorterMode c = SorterMode.Off) =>
            new[] { (int)a, maskA, weightA, (int)b, maskB, weightB, (int)c, 0, 1 };

        [Test]
        public void TheDefaultSendsEverythingToOutletAAndOldSavesGetIt()
        {
            var rules = SorterRules.Default();
            Assert.IsTrue(SorterRules.Valid(rules));
            Assert.AreEqual(1, SorterRules.Candidates(rules, MaterialId.Stone));
            Assert.AreEqual(1, SorterRules.Candidates(null, MaterialId.IronOre), "no rules (save before version 24) = the default");
            Assert.AreEqual(SorterMode.Rest, SorterRules.Mode(new int[0], 0));
            Assert.IsFalse(SorterRules.Valid(new[] { 9, 0, 1, 0, 0, 1, 0, 0, 1 }), "unknown mode");
            Assert.IsFalse(SorterRules.Valid(new[] { 1, 1, 1, 0, 0, 1, 0, 0, 1 }), "mask names MaterialId.None");
            Assert.IsFalse(SorterRules.Valid(new[] { 2, 0, 0, 0, 0, 1, 0, 0, 1 }), "weight 0");
            Assert.IsFalse(SorterRules.Valid(new[] { 2, 0, 10, 0, 0, 1, 0, 0, 1 }), "weight above 9");
        }

        [Test]
        public void FiltersComeFirstThenSharesThenTheRest()
        {
            int stone = SorterRules.Bit(MaterialId.Stone), iron = SorterRules.Bit(MaterialId.IronOre);
            var rules = Rules(SorterMode.Filter, stone | iron, 1, SorterMode.Rest, 0, 1, SorterMode.Filter);
            rules[7] = iron;
            Assert.AreEqual(1, SorterRules.Candidates(rules, MaterialId.Stone), "stone: filter A");
            Assert.AreEqual(1 | 4, SorterRules.Candidates(rules, MaterialId.IronOre), "iron: filters A and C");
            Assert.AreEqual(2, SorterRules.Candidates(rules, MaterialId.Soil), "soil: the rest outlet B");
            var shares = Rules(SorterMode.Filter, stone, 1, SorterMode.Share, 0, 1, SorterMode.Share);
            Assert.AreEqual(2 | 4, SorterRules.Candidates(shares, MaterialId.Soil), "shares come before nothing");
            var onlyFilter = Rules(SorterMode.Filter, stone, 1, SorterMode.Off, 0, 1);
            Assert.AreEqual(0, SorterRules.Candidates(onlyFilter, MaterialId.Soil));
            var program = BuildingFixture.Program();
            Assert.IsFalse(SorterRules.Takes(program, onlyFilter, MaterialId.Soil), "the inlet refuses what no outlet hands out");
            Assert.IsTrue(SorterRules.Takes(program, onlyFilter, MaterialId.Stone));
            Assert.IsFalse(SorterRules.Takes(program, SorterRules.Default(), MaterialId.Gold), "not in the freight program");
        }

        [Test]
        public void ConfigTextRoundTripsAndRefusesGarbage()
        {
            var rules = Rules(SorterMode.Share, 0, 2, SorterMode.Filter, SorterRules.Bit(MaterialId.CopperOre), 1);
            CollectionAssert.AreEqual(rules, SorterConfigText.Parse(SorterConfigText.Format(rules)));
            Assert.IsNull(SorterConfigText.Parse("1,2,3"));
            Assert.IsNull(SorterConfigText.Parse("a,0,1,0,0,1,0,0,1"));
            Assert.IsNull(SorterConfigText.Parse("2,0,99,0,0,1,0,0,1"));
            Assert.IsNull(SorterConfigText.Parse(null));
        }

        [Test]
        public void TheSorterWaitsOnlyForWhatItHandsOutAndTakesOneChain()
        {
            var program = BuildingFixture.Program();
            var freight = BuildingFixture.Wallet(0, 0, program);
            var ledger = Ledger(program, Entry(2, BuildingKind.Sorter, -6, 4));
            var endpoint = new BuildingEndpoint(ledger, 2, freight);
            Assert.IsTrue(endpoint.Available, "no reserve port needed any more");
            Assert.IsTrue(endpoint.Sorts);
            Assert.AreEqual(1, endpoint.MaxInputs);
            Assert.IsTrue(ledger.SetConfig(2, Rules(SorterMode.Filter, SorterRules.Bit(MaterialId.Stone), 1, SorterMode.Off, 0, 1)));
            Assert.IsFalse(ledger.SetConfig(2, new[] { 1 }), "invalid rules are refused");
            Assert.IsTrue(endpoint.Takes(MaterialId.Stone));
            Assert.IsFalse(endpoint.Takes(MaterialId.Soil));
            var packet = new HarvestInventory(1000 * Unit);
            Assert.IsTrue(packet.TryAdd(MaterialId.Stone, 300 * Unit));
            Assert.IsTrue(packet.TryAdd(MaterialId.Soil, 5 * Unit));
            Assert.AreEqual(SorterRules.BufferCubicMetres * Unit, endpoint.Room(MaterialId.Stone));
            Assert.AreEqual(SorterRules.BufferCubicMetres * Unit, endpoint.Accept(packet, MaterialId.Stone, 300 * Unit), "up to the waiting room");
            Assert.AreEqual(0, endpoint.Room(MaterialId.Stone));
            Assert.AreEqual(0, endpoint.Accept(packet, MaterialId.Soil, 5 * Unit), "no outlet hands out soil");
            Assert.AreEqual(SorterRules.BufferCubicMetres * Unit, ledger.Holding(MaterialId.Stone), "a line of the material balance");

            // The rules are saved; a save without them reads as the default.
            var saved = ledger.Capture();
            Assert.AreEqual(SorterRules.ConfigLength, saved.buildings[0].config.Length);
            var back = JsonUtility.FromJson<BuildingsSnapshot>(JsonUtility.ToJson(saved));
            var restored = Ledger(program, back.buildings);
            Assert.IsFalse(new BuildingEndpoint(restored, 2, freight).Takes(MaterialId.Soil), "rules came back");
            var old = JsonUtility.FromJson<BuildingsSnapshot>(JsonUtility.ToJson(saved).Replace("\"config\"", "\"unused\""));
            Assert.IsTrue(new BuildingEndpoint(Ledger(program, old.buildings), 2, freight).Takes(MaterialId.Soil), "older save: everything to A");
        }

        [Test]
        public void OutletsHandOutOnlyTheirMaterialsAndNothingIsLost()
        {
            var program = BuildingFixture.Program();
            var freight = BuildingFixture.Wallet(0, 0, program);
            var ledger = Ledger(program, Entry(2, BuildingKind.Sorter, -6, 4));
            Assert.IsTrue(ledger.SetConfig(2, Rules(SorterMode.Filter, SorterRules.Bit(MaterialId.IronOre), 1, SorterMode.Rest, 0, 1)));
            var endpoint = new BuildingEndpoint(ledger, 2, freight);
            var packet = new HarvestInventory(100 * Unit);
            Assert.IsTrue(packet.TryAdd(MaterialId.IronOre, 10 * Unit));
            Assert.IsTrue(packet.TryAdd(MaterialId.Soil, 6 * Unit));
            endpoint.Accept(packet, MaterialId.IronOre, 10 * Unit);
            endpoint.Accept(packet, MaterialId.Soil, 6 * Unit);
            float now = 0;
            var a = new BufferSource(ledger, 2, program, 0, () => now);
            var b = new BufferSource(ledger, 2, program, 1, () => now);
            var hopperA = new HarvestInventory(100 * Unit);
            var hopperB = new HarvestInventory(100 * Unit);
            Assert.IsFalse(a.Holds(MaterialId.Soil), "soil is not A's");
            Assert.IsFalse(b.Holds(MaterialId.IronOre), "iron is not B's");
            for (int step = 0; step < 20; step++, now += .25f)
                for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
                {
                    var material = (MaterialId)m;
                    if (a.Holds(material)) a.Supply(hopperA, material, 100 * Unit);
                    if (b.Holds(material)) b.Supply(hopperB, material, 100 * Unit);
                }
            Assert.AreEqual(10 * Unit, hopperA.AmountOf(MaterialId.IronOre));
            Assert.AreEqual(0, hopperA.AmountOf(MaterialId.Soil));
            Assert.AreEqual(6 * Unit, hopperB.AmountOf(MaterialId.Soil));
            Assert.AreEqual(0, ledger.Find(2).Content.Amount, "the sorter is empty");
            Assert.IsNotNull(new BufferSource(ledger, 2, program, 2).Current, "the sorter has outlet C");
        }

        [Test]
        public void TwoSharesOfWeightOneSplitFiftyFiftyAndABlockedOneDoesNotStopTheOther()
        {
            var program = BuildingFixture.Program();
            var ledger = Ledger(program, Entry(2, BuildingKind.Sorter, -6, 4));
            Assert.IsTrue(ledger.SetConfig(2, Rules(SorterMode.Share, 0, 1, SorterMode.Share, 0, 1)));
            var content = ledger.Find(2).Content;
            Assert.IsTrue(content.TryAdd(MaterialId.Stone, 100 * Unit));
            float now = 0;
            var a = new BufferSource(ledger, 2, program, 0, () => now);
            var b = new BufferSource(ledger, 2, program, 1, () => now);
            var hopperA = new HarvestInventory(1000 * Unit);
            var hopperB = new HarvestInventory(1000 * Unit);
            for (int step = 0; step < 400 && content.Amount > 0; step++, now += .1f)
            {
                // A asks first every time: the split must still be even.
                if (a.Holds(MaterialId.Stone)) a.Supply(hopperA, MaterialId.Stone, 6 * Unit);
                if (b.Holds(MaterialId.Stone)) b.Supply(hopperB, MaterialId.Stone, 6 * Unit);
            }
            Assert.AreEqual(100 * Unit, hopperA.Amount + hopperB.Amount);
            Assert.That(Mathf.Abs(hopperA.Amount - hopperB.Amount), Is.LessThanOrEqualTo(4 * Unit), "50/50 within one step");

            // B's chain stops asking (full, unlinked): A goes on alone.
            Assert.IsTrue(content.TryAdd(MaterialId.Stone, 20 * Unit));
            for (int step = 0; step < 200 && content.Amount > 0; step++, now += .1f)
                if (a.Holds(MaterialId.Stone)) a.Supply(hopperA, MaterialId.Stone, 6 * Unit);
            Assert.AreEqual(0, content.Amount, "a blocked share never stops the sorter");

            // Weights 2:1.
            Assert.IsTrue(ledger.SetConfig(2, Rules(SorterMode.Share, 0, 2, SorterMode.Share, 0, 1)));
            hopperA = new HarvestInventory(1000 * Unit);
            hopperB = new HarvestInventory(1000 * Unit);
            Assert.IsTrue(content.TryAdd(MaterialId.Stone, 90 * Unit));
            for (int step = 0; step < 600 && content.Amount > 0; step++, now += .1f)
            {
                if (b.Holds(MaterialId.Stone)) b.Supply(hopperB, MaterialId.Stone, 6 * Unit);
                if (a.Holds(MaterialId.Stone)) a.Supply(hopperA, MaterialId.Stone, 6 * Unit);
            }
            Assert.AreEqual(90 * Unit, hopperA.Amount + hopperB.Amount);
            Assert.That(Mathf.Abs(hopperA.Amount - 60 * Unit), Is.LessThanOrEqualTo(6 * Unit), "two thirds to A");
        }

        [Test]
        public void TheMergerTakesFourChainsAndHandsOutLikeAStore()
        {
            Assert.AreEqual(13, (int)BuildingKind.Merger, "save number");
            var program = BuildingFixture.Program();
            var freight = BuildingFixture.Wallet(0, 0, program);
            var ledger = Ledger(program, Entry(3, BuildingKind.Merger, -6, 4));
            var endpoint = new BuildingEndpoint(ledger, 3, freight);
            Assert.AreEqual(MergerRules.MaxInputs, endpoint.MaxInputs);
            Assert.IsFalse(endpoint.Sorts);
            Assert.IsTrue(endpoint.Takes(MaterialId.Soil) && endpoint.Takes(MaterialId.IronOre));
            long capacity = BuildingCatalog.Get(BuildingKind.Merger).StorageVolume(0);
            Assert.AreEqual(MergerRules.StorageCubicMetres[0] * Unit, capacity);
            var packet = new HarvestInventory(1000 * Unit);
            Assert.IsTrue(packet.TryAdd(MaterialId.Soil, 100 * Unit));
            Assert.AreEqual(capacity, endpoint.Accept(packet, MaterialId.Soil, 100 * Unit), "partly when full");
            var source = new BufferSource(ledger, 3, program);
            Assert.IsTrue(source.Available && source.Holds(MaterialId.Soil));
            var hopper = new HarvestInventory(6 * Unit);
            Assert.AreEqual(6 * Unit, source.Supply(hopper, MaterialId.Soil, long.MaxValue));
            Assert.IsNull(new BufferSource(ledger, 3, program, 1).Current, "a merger has one outlet");
        }
    }
}
