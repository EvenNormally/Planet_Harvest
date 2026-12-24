using NUnit.Framework;
using PlanetHarvest.Buildings;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Progression;
using PlanetHarvest.UI;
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

        /// <summary>Rules as saved between version 28 and the mode of the device: 16 numbers.</summary>
        private static int[] Saved16(int[] nine, int rateB = 0, bool waitsA = false, bool contractFirst = false)
        {
            var saved = new int[SorterRules.OutletLength];
            nine.CopyTo(saved, 0);
            saved[SorterRules.OldLength + 1] = rateB;
            saved[SorterRules.OldLength + SorterRules.Outlets] = waitsA ? 1 : 0;
            saved[SorterRules.OutletLength - 1] = contractFirst ? 1 : 0;
            return saved;
        }

        [Test]
        public void OlderRulesKeepTheirMeaningAndOnlySharesOpenAsASplit()
        {
            Assert.AreEqual(9, SorterRules.OldLength, "save format");
            Assert.AreEqual(16, SorterRules.OutletLength, "save format");
            Assert.AreEqual(20, SorterRules.ConfigLength, "save format");
            int iron = SorterRules.Bit(MaterialId.IronOre);
            var shares = Rules(SorterMode.Share, 0, 1, SorterMode.Share, 0, 2);
            var sorts = new[]
            {
                Rules(SorterMode.Rest, 0, 1, SorterMode.Off, 0, 1), Rules(SorterMode.Filter, iron, 1, SorterMode.Share, 0, 1, SorterMode.Share),
                Rules(SorterMode.Priority, 0, 1, SorterMode.Priority, 0, 2), Rules(SorterMode.Off, 0, 1, SorterMode.Off, 0, 1),
                Rules(SorterMode.Space, 0, 1, SorterMode.Space, 0, 1), Rules(SorterMode.Rest, 0, 1, SorterMode.Overflow, 0, 1)
            };
            foreach (var config in new[] { shares, Saved16(shares), SorterRules.Lift(shares) })
            {
                Assert.IsTrue(SorterRules.Valid(config));
                Assert.IsTrue(SorterRules.Splits(config));
                Assert.AreEqual(1 | 2, SorterRules.Candidates(config, MaterialId.Stone));
                Assert.AreEqual(1, SorterRules.Part(config, 0));
                Assert.AreEqual(2, SorterRules.Part(config, 1), "the exact old ratio, not a rounded one");
                Assert.AreEqual(33, SorterRules.Percent(config, 0));
                Assert.AreEqual(67, SorterRules.Percent(config, 1));
                Assert.AreEqual(0, SorterRules.Percent(config, 2));
            }
            foreach (var nine in sorts)
                foreach (var config in new[] { nine, Saved16(nine), SorterRules.Lift(nine) })
                {
                    Assert.IsTrue(SorterRules.Valid(config));
                    Assert.IsFalse(SorterRules.Splits(config));
                    for (int o = 0; o < SorterRules.Outlets; o++) Assert.AreEqual((SorterMode)nine[o * SorterRules.Fields], SorterRules.Mode(config, o));
                }
            Assert.IsFalse(SorterRules.Splits(null), "a new sorter sorts");
            var lifted = SorterRules.Lift(Saved16(shares, 240, true, true));
            Assert.AreEqual(240, SorterRules.Rate(lifted, 1));
            Assert.IsTrue(SorterRules.Waits(lifted, 0) && SorterRules.ContractFirst(lifted));
            CollectionAssert.AreEqual(Saved16(shares, 240), SorterConfigText.Parse(SorterConfigText.Format(Saved16(shares, 240))), "both lengths still travel");
            Assert.IsNull(SorterConfigText.Parse(SorterConfigText.Format(new int[17])));
        }

        [Test]
        public void TheDeviceSwitchesBetweenSortingAndSplittingAndForgetsNeither()
        {
            int iron = SorterRules.Bit(MaterialId.IronOre);
            var sort = SorterRules.WithWaits(SorterRules.With(SorterRules.With(null, 0, SorterMode.Filter, iron, 1), 1, SorterMode.Rest, 0, 1), 1, true);
            Assert.IsNull(SorterRules.WithDevice(sort, false), "it sorts already");
            var split = SorterRules.WithDevice(sort, true);
            Assert.IsTrue(SorterRules.Splits(split));
            Assert.AreEqual(50, SorterRules.Percent(split, 0));
            Assert.AreEqual(50, SorterRules.Percent(split, 1), "half and half to begin with");
            Assert.AreEqual(1 | 2, SorterRules.Candidates(split, MaterialId.IronOre), "the filter does not count now");
            Assert.AreEqual(SorterMode.Off, SorterRules.Mode(split, 2));
            Assert.IsTrue(SorterRules.Waits(split, 1), "limits and waiting belong to both modes");

            split = SorterRules.WithSplit(split, 70, 0, 30);
            Assert.AreEqual(1 | 4, SorterRules.Candidates(split, MaterialId.Stone), "an outlet at 0 % is off");
            Assert.IsFalse(SorterRules.Serves(split, 1, MaterialId.Stone));
            Assert.AreEqual(1.4, SorterRules.ShareWeight(split, 0), 1e-9);
            Assert.AreEqual(.6, SorterRules.ShareWeight(split, 2), 1e-9);
            CollectionAssert.AreEqual(split, SorterConfigText.Parse(SorterConfigText.Format(split)), "travels as text");

            var back = SorterRules.WithDevice(split, false);
            Assert.IsFalse(SorterRules.Splits(back));
            Assert.AreEqual(1, SorterRules.Candidates(back, MaterialId.IronOre));
            Assert.AreEqual(2, SorterRules.Candidates(back, MaterialId.Stone));
            var again = SorterRules.WithDevice(back, true);
            Assert.AreEqual(70, SorterRules.Percent(again, 0));
            Assert.AreEqual(30, SorterRules.Percent(again, 2));

            // Shares of an older save: sorting starts like a new sorter, and the old ratio comes back.
            var old = Rules(SorterMode.Share, 0, 1, SorterMode.Share, 0, 2);
            var sorting = SorterRules.WithDevice(old, false);
            Assert.IsFalse(SorterRules.Splits(sorting));
            Assert.AreEqual(1, SorterRules.Candidates(sorting, MaterialId.Stone));
            var shares = SorterRules.WithDevice(sorting, true);
            Assert.AreEqual(2 * SorterRules.Part(shares, 0), SorterRules.Part(shares, 1));

            Assert.IsNull(SorterRules.WithSplit(null, 0, 0, 0), "somebody has to take it");
            Assert.IsNull(SorterRules.WithSplit(null, 105, 0, 0));
            Assert.IsNull(SorterRules.WithSplit(null, 105, -5, 0));
            var wrong = SorterRules.Lift(split);
            wrong[SorterRules.OutletLength] = 3;
            Assert.IsFalse(SorterRules.Valid(wrong), "unknown mode of the device");
            Assert.IsNull(SorterConfigText.Parse(SorterConfigText.Format(wrong)), "the host refuses it");
            Assert.IsFalse(SorterRules.Splits(SorterRules.With(split, 0, SorterMode.Priority, 0, 1)), "a rule of one outlet counts again");
        }

        [Test]
        public void PercentagesAlwaysAddUpToAHundred()
        {
            var thirds = SorterRules.WithSplit(null, 1, 1, 1);
            Assert.AreEqual(34, SorterRules.Percent(thirds, 0));
            Assert.AreEqual(33, SorterRules.Percent(thirds, 1));
            Assert.AreEqual(33, SorterRules.Percent(thirds, 2));
            for (int a = 0; a <= 9; a++) for (int b = 0; b <= 9; b++) for (int c = a + b == 0 ? 1 : 0; c <= 9; c++)
            {
                var config = SorterRules.WithSplit(null, a, b, c);
                Assert.AreEqual(100, SorterRules.Percent(config, 0) + SorterRules.Percent(config, 1) + SorterRules.Percent(config, 2), $"{a}:{b}:{c}");
                if (a == 0) Assert.AreEqual(0, SorterRules.Percent(config, 0));
            }
        }

        [Test]
        public void TheSliderSnapsAndItsHandlesNeverPassEachOther()
        {
            Assert.AreEqual(0, RatioSlider.Snap(-.3f));
            Assert.AreEqual(70, RatioSlider.Snap(.71f));
            Assert.AreEqual(75, RatioSlider.Snap(.73f));
            Assert.AreEqual(100, RatioSlider.Snap(1.2f));
            Assert.AreEqual(35, RatioSlider.Next(33, 1), "from an old ratio onto the steps");
            Assert.AreEqual(30, RatioSlider.Next(33, -1));
            Assert.AreEqual(25, RatioSlider.Next(30, -1));
            Assert.AreEqual(35, RatioSlider.Next(30, 1));
            Assert.AreEqual(0, RatioSlider.Next(0, -1));
            Assert.AreEqual(100, RatioSlider.Next(100, 1));

            int first = 50, second = 80;
            RatioSlider.Move(ref first, ref second, 0, 95);
            Assert.AreEqual(80, first, "the second handle stops the first");
            RatioSlider.Move(ref first, ref second, 1, 20);
            Assert.AreEqual(80, second);
            RatioSlider.Move(ref first, ref second, 0, 70);
            RatioSlider.Move(ref first, ref second, 1, 90);
            Assert.AreEqual(70, RatioSlider.Share(first, second, 0));
            Assert.AreEqual(20, RatioSlider.Share(first, second, 1));
            Assert.AreEqual(10, RatioSlider.Share(first, second, 2));

            Assert.AreEqual(0, RatioSlider.Nearest(30, 80, 50));
            Assert.AreEqual(1, RatioSlider.Nearest(30, 80, 60));
            Assert.AreEqual(0, RatioSlider.Nearest(60, 60, 55), "both at one place: the side decides");
            Assert.AreEqual(1, RatioSlider.Nearest(60, 60, 65));
            Assert.AreEqual(-1, RatioSlider.Nearest(60, 60, 61), "right on them the first movement does");
            Assert.AreEqual(0, RatioSlider.Nearest(100, 100, 100), "at the ends only one can move");
            Assert.AreEqual(1, RatioSlider.Nearest(0, 0, 0));
        }

        [Test]
        public void SortingAClickNamesAMaterialAndOneOutletTakesTheRest()
        {
            const MaterialId iron = MaterialId.IronOre, stone = MaterialId.Stone, soil = MaterialId.Soil;
            var rules = SorterRules.WithMaterial(null, 1, iron);
            Assert.AreEqual(2, SorterRules.Candidates(rules, iron), "B names iron");
            Assert.AreEqual(1, SorterRules.Candidates(rules, stone), "A keeps the rest");
            rules = SorterRules.WithMaterial(rules, 2, iron);
            Assert.AreEqual(2 | 4, SorterRules.Candidates(rules, iron), "two outlets may name the same material");
            Assert.IsNull(SorterRules.WithMaterial(rules, 0, stone), "the rest outlet has it already");
            var fetched = SorterRules.WithMaterial(rules, 0, iron);
            Assert.AreEqual(1, SorterRules.Candidates(fetched, iron), "a click on the rest outlet fetches it back");
            Assert.AreEqual(1, SorterRules.Candidates(SorterRules.WithMaterial(SorterRules.WithMaterial(rules, 1, iron), 2, iron), iron), "unnamed again");

            var moved = SorterRules.WithRest(rules, 1);
            Assert.AreEqual(SorterMode.Rest, SorterRules.Mode(moved, 1));
            Assert.AreEqual(SorterMode.Filter, SorterRules.Mode(moved, 0), "only one outlet takes the rest");
            Assert.AreEqual(2, SorterRules.Candidates(moved, soil));
            Assert.AreEqual(4, SorterRules.Candidates(moved, iron));
            var none = SorterRules.WithRest(moved, 1);
            Assert.AreEqual(0, SorterRules.Candidates(none, soil), "without a rest outlet the sorter refuses it");
            Assert.AreEqual(2 | 4, SorterRules.Candidates(none, iron), "B names what it named before");

            // Modes of older saves: a click replaces them, and no old share swallows the rest.
            var old = Rules(SorterMode.Filter, SorterRules.Bit(iron), 1, SorterMode.Share, SorterRules.Bit(stone), 1, SorterMode.Share);
            var rest = SorterRules.WithRest(old, 2);
            Assert.AreEqual(4, SorterRules.Candidates(rest, soil));
            Assert.AreEqual(4, SorterRules.Candidates(rest, stone));
            var named = SorterRules.WithMaterial(old, 1, soil);
            Assert.AreEqual(SorterRules.Bit(soil), SorterRules.Mask(named, 1), "a hidden old choice does not come back");
            var split = SorterRules.WithSplit(null, 50, 50, 0);
            Assert.IsNull(SorterRules.WithMaterial(split, 0, iron), "splitting knows no materials");
            Assert.IsNull(SorterRules.WithRest(split, 0));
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

        [Test]
        public void ARefusedRequestShowsTheKnownRulesAgainAtOnce()
        {
            // A drone route that would close a circle: the host says no, and its state never changes to the request.
            int[] known = CourierRules.OrDefault(null);
            int[] wanted = CourierRules.With(known, CourierRules.EnabledField, CourierRules.Enabled(known) ? 0 : 1);
            var asked = new AskedRules();
            asked.Ask(3, wanted, 5);
            Assert.AreSame(wanted, asked.Over(3, known, 5.2f), "the answer is open");
            asked.Forget();
            Assert.AreSame(known, asked.Over(3, known, 5.3f), "refused: the next click builds on what the host holds");
        }

        [Test]
        public void AGuestsSecondQuickClickBuildsOnTheFirst()
        {
            // The host's copy at the guest: sorting, nothing chosen.
            int[] known = SorterRules.OrDefault(null);
            var asked = new AskedRules();
            Assert.AreSame(known, asked.Over(7, known, 0), "nothing asked: the host's state");

            // Click 1: split 70 / 30. Click 2, before the host answered: wait for a blocked outlet B.
            int[] first = SorterRules.WithSplit(asked.Over(7, known, 10), 70, 30, 0);
            asked.Ask(7, first, 10);
            int[] second = SorterRules.WithWaits(asked.Over(7, known, 10.4f), 1, true);
            asked.Ask(7, second, 10.4f);
            Assert.IsTrue(SorterRules.Splits(second), "the second request still splits");
            Assert.AreEqual(70, SorterRules.Percent(second, 0));
            Assert.IsTrue(SorterRules.Waits(second, 1));

            Assert.AreSame(known, asked.Over(8, known, 10.5f), "another device shows its own state");
            asked.Ask(7, second, 10.4f);
            Assert.AreSame(second, asked.Over(7, known, 11), "the answer is still open");
            Assert.AreSame(second, asked.Over(7, second, 11.2f), "the host's state arrived: nothing is open any more");
            Assert.AreSame(known, asked.Over(7, known, 11.3f), "and a later state of the host counts again");

            asked.Ask(7, first, 20);
            Assert.AreSame(known, asked.Over(7, known, 20 + AskedRules.AnswerSeconds + .1f), "no answer: the host refused, its state stands");
        }
    }
}
