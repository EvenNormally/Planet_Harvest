using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Buildings;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Progression;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>Priority, room, overflow, limits and blocking of the sorter, inlet rules of the merger, measured rates (ENTSCHEIDUNGEN.md #299).</summary>
    public sealed class DistributionRulesTests
    {
        private const long Unit = BuildingFixture.Unit;
        private const MaterialId Stone = MaterialId.Stone, Iron = MaterialId.IronOre, Copper = MaterialId.CopperOre;
        private const float Step = .25f;

        private FreightProgram program;
        private BuildingLedger ledger;
        private Building building;
        private float now;

        private void Place(BuildingKind kind, int[] config)
        {
            program = BuildingFixture.Program();
            now = 100;
            ledger = new BuildingLedger();
            ledger.Restore(new BuildingsSnapshot
            {
                nextId = 2,
                buildings = new[]
                {
                    new BuildingSnapshot
                    {
                        id = 1, kind = (int)kind, address = new GridAddress(0, new Vector2Int(-6, 4), 0), foot = -.25f,
                        content = new long[HarvestInventory.MaterialSlots], config = config
                    }
                }
            }, BuildingFixture.Sites().Capture(), program);
            building = ledger.Find(1);
        }

        private static int[] Rules(SorterMode a, SorterMode b, SorterMode c = SorterMode.Off, int weightA = 1, int weightB = 1, int maskA = 0)
        {
            var rules = SorterRules.With(null, 0, a, maskA, weightA);
            rules = SorterRules.With(rules, 1, b, 0, weightB);
            return SorterRules.With(rules, 2, c, 0, 1);
        }

        /// <summary>A chain behind an outlet: its hopper loses <see cref="Drain"/> per step; <see cref="Room"/> is what its target reports.</summary>
        private sealed class Outlet
        {
            public BufferSource Source;
            public readonly HarvestInventory Hopper = new HarvestInventory(24 * Unit), Target = new HarvestInventory(1000000 * Unit);
            public long Drain = 100 * Unit;
            public Func<long> Room = () => long.MaxValue;
        }

        private Outlet[] Outlets(Func<MaterialId, bool> wanted = null)
        {
            var outlets = new Outlet[SorterRules.Outlets];
            for (int o = 0; o < outlets.Length; o++) outlets[o] = new Outlet { Source = new BufferSource(ledger, 1, program, o, () => now, wanted) };
            return outlets;
        }

        /// <summary>Runs the sorter as the network does: feed, ask every outlet from the last to the first, drain the chains.</summary>
        private void Run(Outlet[] outlets, float seconds, params (MaterialId material, long volume)[] feed)
        {
            var endpoint = new BuildingEndpoint(ledger, 1, BuildingFixture.Wallet(0, 0, program), () => now);
            for (int step = 0; step < Mathf.RoundToInt(seconds / Step); step++, now += Step)
            {
                foreach (var (material, volume) in feed)
                {
                    var packet = new HarvestInventory(1000 * Unit);
                    Assert.IsTrue(packet.TryAdd(material, volume));
                    endpoint.Accept(packet, material, volume);
                }
                for (int o = outlets.Length - 1; o >= 0; o--)
                {
                    var outlet = outlets[o];
                    bool free = outlet.Hopper.FreeForOre > 0;
                    for (int m = 1; free && m < HarvestInventory.MaterialSlots; m++)
                    {
                        long room = outlet.Room();
                        if (room > 0 && outlet.Source.Holds((MaterialId)m))
                            outlet.Source.Supply(outlet.Hopper, (MaterialId)m, room);
                    }
                    long left = outlet.Drain;
                    for (int m = 1; m < HarvestInventory.MaterialSlots && left > 0; m++)
                        left -= outlet.Hopper.TransferTo(outlet.Target, (MaterialId)m, left);
                }
            }
        }

        private static long Got(Outlet outlet, MaterialId material) => outlet.Hopper.AmountOf(material) + outlet.Target.AmountOf(material);

        [Test]
        public void RulesOfOlderSavesGetTodaysLengthAndTheOldBehaviour()
        {
            var old = new[] { 1, SorterRules.Bit(Iron), 1, 3, 0, 1, 0, 0, 1 };
            Place(BuildingKind.Sorter, old);
            Assert.AreEqual(SorterRules.ConfigLength, building.Config.Length);
            for (int i = 0; i < old.Length; i++) Assert.AreEqual(old[i], building.Config[i]);
            for (int o = 0; o < SorterRules.Outlets; o++)
            {
                Assert.AreEqual(0, SorterRules.Rate(building.Config, o), "no limit");
                Assert.IsFalse(SorterRules.Waits(building.Config, o), "a blocked outlet is skipped");
            }
            Assert.IsFalse(SorterRules.ContractFirst(building.Config));
            var rules = SorterRules.WithContractFirst(SorterRules.WithWaits(SorterRules.WithRate(old, 1, 240), 0, true), true);
            var back = SorterConfigText.Parse(SorterConfigText.Format(rules));
            CollectionAssert.AreEqual(rules, back);
            Assert.AreEqual(240, SorterRules.Rate(back, 1));
            Assert.IsTrue(SorterRules.Waits(back, 0) && SorterRules.ContractFirst(back));
            Assert.IsNull(SorterRules.WithRate(old, 0, -1));
            Assert.IsNull(SorterRules.WithRate(old, 0, StorageRules.MaxRate + 1));
        }

        [Test]
        public void PriorityServesTheFirstOutletFullyAndTheNextOneGetsTheRest()
        {
            Place(BuildingKind.Sorter, Rules(SorterMode.Priority, SorterMode.Priority, weightA: 1, weightB: 2));
            var outlets = Outlets();
            outlets[0].Drain = Unit / 2;
            Run(outlets, 60, (Stone, 5 * Unit / 2));
            Assert.That(Got(outlets[0], Stone) / (double)Unit, Is.EqualTo(120 + 24).Within(8), "outlet A runs full (its hopper included)");
            Assert.That(Got(outlets[1], Stone) / (double)Unit, Is.EqualTo(600 - 144).Within(12), "B gets what A cannot carry");

            // Less arrives than A carries: nothing for B.
            Place(BuildingKind.Sorter, Rules(SorterMode.Priority, SorterMode.Priority, weightA: 1, weightB: 2));
            outlets = Outlets();
            Run(outlets, 60, (Stone, Unit));
            Assert.That(Got(outlets[1], Stone) / (double)Unit, Is.LessThanOrEqualTo(4));

            // A carries exactly what arrives and B is asked first in every step: B still gets next to nothing.
            Place(BuildingKind.Sorter, Rules(SorterMode.Priority, SorterMode.Priority, weightA: 1, weightB: 2));
            outlets = Outlets();
            outlets[0].Drain = 2 * Unit;
            Run(outlets, 60, (Stone, 2 * Unit));
            Assert.That(Got(outlets[1], Stone) / (double)Unit, Is.LessThanOrEqualTo(6), "B is served first, but A keeps its share");

            // Back to half and half: what A took in order is no debt of B.
            Assert.IsTrue(ledger.SetConfig(1, Rules(SorterMode.Share, SorterMode.Share)));
            long a = Got(outlets[0], Stone), b = Got(outlets[1], Stone);
            Run(outlets, 30, (Stone, 2 * Unit));
            Assert.That((Got(outlets[0], Stone) - a - (Got(outlets[1], Stone) - b)) / (double)Unit, Is.EqualTo(0).Within(6));
        }

        [Test]
        public void ByRoomTheEmptierTargetGetsMore()
        {
            Place(BuildingKind.Sorter, Rules(SorterMode.Space, SorterMode.Space));
            var outlets = Outlets();
            outlets[0].Room = () => 400 * Unit - Got(outlets[0], Stone);
            outlets[1].Room = () => 100 * Unit - Got(outlets[1], Stone);
            Run(outlets, 60, (Stone, Unit));
            Assert.That(Got(outlets[0], Stone) / (double)Unit, Is.GreaterThan(220), "A has 300 m³ more room");
            Run(outlets, 60, (Stone, Unit));
            Assert.That((outlets[0].Room() - outlets[1].Room()) / (double)Unit, Is.EqualTo(0).Within(8), "then both fill up together");
        }

        [Test]
        public void ByRoomALimitedOutletDoesNotHoldTheOtherOneBack()
        {
            Place(BuildingKind.Sorter, SorterRules.WithRate(Rules(SorterMode.Space, SorterMode.Space), 0, 60));
            var outlets = Outlets();
            outlets[0].Room = () => 4000 * Unit;
            outlets[1].Room = () => 1000 * Unit;
            Run(outlets, 60, (Stone, 2 * Unit));
            Assert.That(Got(outlets[0], Stone) / (double)Unit, Is.EqualTo(60).Within(4));
            Assert.That(Got(outlets[1], Stone) / (double)Unit, Is.GreaterThan(400));
        }

        [Test]
        public void ABlockedFilterHoldsItsMaterialBackUnlessThereIsAnOverflow()
        {
            foreach (bool overflow in new[] { false, true })
            {
                Place(BuildingKind.Sorter, Rules(SorterMode.Filter, SorterMode.Rest, overflow ? SorterMode.Overflow : SorterMode.Off, maskA: SorterRules.Bit(Iron)));
                var outlets = Outlets();
                outlets[0].Room = () => 0;
                Run(outlets, 30, (Iron, Unit), (Copper, Unit));
                Assert.That(Got(outlets[1], Copper) / (double)Unit, Is.GreaterThanOrEqualTo(108), "copper goes on");
                Assert.AreEqual(0, Got(outlets[1], Iron), "never into the wrong outlet");
                if (overflow) Assert.That(Got(outlets[2], Iron) / (double)Unit, Is.GreaterThanOrEqualTo(100));
                else Assert.AreEqual(120 * Unit, building.Content.AmountOf(Iron), "the iron waits");
            }
        }

        [Test]
        public void TheOverflowTakesNothingWhileTheOthersKeepUp()
        {
            Place(BuildingKind.Sorter, Rules(SorterMode.Rest, SorterMode.Overflow));
            var outlets = Outlets();
            Run(outlets, 30, (Stone, Unit));
            Assert.AreEqual(0, Got(outlets[1], Stone));
            Assert.That(Got(outlets[0], Stone) / (double)Unit, Is.GreaterThanOrEqualTo(116));

            // More arrives than A carries: the waiting room fills up, then the rest spills over.
            outlets[0].Drain = Unit / 2;
            Run(outlets, 120, (Stone, 2 * Unit));
            Assert.That(Got(outlets[1], Stone) / (double)Unit, Is.GreaterThan(400));
            Assert.That(building.Content.AmountOf(Stone), Is.GreaterThanOrEqualTo(SorterRules.SpillVolume - 4 * Unit));
        }

        [Test]
        public void TheOthersWaitForABlockedOutletOnlyWhenToldTo()
        {
            foreach (bool waits in new[] { false, true })
            {
                Place(BuildingKind.Sorter, SorterRules.WithWaits(Rules(SorterMode.Share, SorterMode.Share), 1, waits));
                var outlets = Outlets();
                outlets[1].Room = () => 0;
                Run(outlets, 30, (Stone, Unit));
                if (waits) Assert.That(Got(outlets[0], Stone) / (double)Unit, Is.LessThanOrEqualTo(8), "A stops after its lead");
                else Assert.That(Got(outlets[0], Stone) / (double)Unit, Is.GreaterThanOrEqualTo(110));
            }
        }

        [Test]
        public void AnOutletKeepsItsLimitPerMinuteAndTheOtherOneGoesOn()
        {
            Place(BuildingKind.Sorter, SorterRules.WithRate(Rules(SorterMode.Share, SorterMode.Share), 0, 60));
            var outlets = Outlets();
            Run(outlets, 60, (Stone, 2 * Unit));
            Assert.That(Got(outlets[0], Stone) / (double)Unit, Is.EqualTo(60).Within(4));
            Assert.That(Got(outlets[1], Stone) / (double)Unit, Is.GreaterThan(400), "the limit of A does not hold B back");
        }

        [Test]
        public void ContractMaterialLeavesFirst()
        {
            foreach (bool first in new[] { false, true })
            {
                Place(BuildingKind.Sorter, SorterRules.WithContractFirst(null, first));
                Assert.IsTrue(building.Content.TryAdd(Stone, 100 * Unit));
                Assert.IsTrue(building.Content.TryAdd(Iron, 40 * Unit));
                var outlets = Outlets(material => material == Iron);
                outlets[0].Drain = 2 * Unit;
                Run(outlets, 6);
                if (first) Assert.AreEqual(40 * Unit, Got(outlets[0], Iron), "all the iron, whatever its number");
                Run(outlets, 60);
                Assert.AreEqual(140 * Unit, Got(outlets[0], Stone) + Got(outlets[0], Iron), "then everything else");
            }
        }

        private static double Total(Outlet outlet) => (outlet.Hopper.Amount + outlet.Target.Amount) / (double)Unit;

        /// <summary>Runs a splitting sorter for two minutes and compares what each outlet got with the slider.</summary>
        private Outlet[] Split(int a, int b, int c, double tolerance, params (MaterialId material, long volume)[] feed)
        {
            Place(BuildingKind.Sorter, SorterRules.WithSplit(null, a, b, c));
            var outlets = Outlets();
            Run(outlets, 120, feed);
            double all = Total(outlets[0]) + Total(outlets[1]) + Total(outlets[2]);
            Assert.That(all, Is.GreaterThan(900), "the split does not slow the stream down");
            var parts = new[] { a, b, c };
            for (int o = 0; o < outlets.Length; o++)
            {
                string name = a + "/" + b + "/" + c + " outlet " + o;
                if (parts[o] == 0) Assert.AreEqual(0, Total(outlets[o]), name + " hands out nothing");
                else Assert.That(Total(outlets[o]) / all, Is.EqualTo(parts[o] / 100.0).Within(tolerance), name);
            }
            return outlets;
        }

        [Test]
        public void ASplitFollowsTheSlider()
        {
            Split(70, 30, 0, .01, (Stone, 2 * Unit));
            Split(50, 30, 20, .01, (Stone, 2 * Unit));
            Split(95, 5, 0, .01, (Stone, 2 * Unit));
            Split(5, 0, 95, .01, (Stone, 2 * Unit));
            Split(100, 0, 0, 0, (Stone, 2 * Unit));
            for (int a = 0; a <= 100; a += 20) for (int b = 0; a + b <= 100; b += 15) Split(a, b, 100 - a - b, .015, (Stone, 2 * Unit));
        }

        [Test]
        public void ASplitDividesEveryMaterialOfAMixedChain()
        {
            var outlets = Split(70, 30, 0, .015, (Stone, 2 * Unit), (Iron, Unit), (Copper, Unit));
            foreach (var material in new[] { Stone, Iron, Copper })
            {
                double a = Got(outlets[0], material), b = Got(outlets[1], material);
                Assert.That(a / (a + b), Is.EqualTo(.7).Within(.03), material.ToString());
            }
        }

        [Test]
        public void ABlockedOutletOfASplitStopsTheOthersOnlyWhenTheyWait()
        {
            foreach (bool waits in new[] { false, true })
            {
                Place(BuildingKind.Sorter, SorterRules.WithWaits(SorterRules.WithSplit(null, 50, 30, 20), 1, waits));
                Assert.IsTrue(SorterRules.Splits(building.Config));
                var outlets = Outlets();
                outlets[1].Room = () => 0;
                Run(outlets, 60, (Stone, 2 * Unit));
                Assert.AreEqual(0, Total(outlets[1]));
                if (waits)
                {
                    Assert.That(Total(outlets[0]) + Total(outlets[2]), Is.LessThanOrEqualTo(16), "both stop after their lead");
                    continue;
                }
                Assert.That(Total(outlets[0]) + Total(outlets[2]), Is.GreaterThan(460), "the stream goes on");
                Assert.That(Total(outlets[0]) / Total(outlets[2]), Is.EqualTo(2.5).Within(.15), "in the ratio that is left");

                // The blocked one opens again: back to the slider, without catching up first.
                double a = Total(outlets[0]), c = Total(outlets[2]);
                outlets[1].Room = () => long.MaxValue;
                Run(outlets, 120, (Stone, 2 * Unit));
                double all = Total(outlets[0]) - a + Total(outlets[1]) + Total(outlets[2]) - c;
                Assert.That(Total(outlets[1]) / all, Is.EqualTo(.3).Within(.015));
            }
        }

        [Test]
        public void AnOutletWithoutAPartHoldsNobodyBack()
        {
            Place(BuildingKind.Sorter, SorterRules.WithWaits(SorterRules.WithSplit(null, 60, 40, 0), 2, true));
            var outlets = Outlets();
            outlets[2].Room = () => 0;
            Run(outlets, 60, (Stone, 2 * Unit));
            Assert.That(Total(outlets[0]) + Total(outlets[1]), Is.GreaterThan(460), "nobody waits for an outlet at 0 %");
            Assert.That(Total(outlets[0]) / Total(outlets[1]), Is.EqualTo(1.5).Within(.08));
        }

        [Test]
        public void NoModeLosesOrInventsMaterial()
        {
            var modes = new[] { SorterMode.Filter, SorterMode.Share, SorterMode.Rest, SorterMode.Priority, SorterMode.Space, SorterMode.Overflow };
            foreach (var a in modes) foreach (var b in modes) foreach (bool waits in new[] { false, true })
            {
                Place(BuildingKind.Sorter, SorterRules.WithWaits(Rules(a, b, SorterMode.Rest, maskA: SorterRules.Bit(Iron)), 0, waits));
                Assert.IsTrue(building.Content.TryAdd(Stone, 90 * Unit));
                Assert.IsTrue(building.Content.TryAdd(Iron, 90 * Unit));
                var outlets = Outlets();
                Run(outlets, 40);
                foreach (var material in new[] { Stone, Iron })
                {
                    long sum = building.Content.AmountOf(material);
                    foreach (var outlet in outlets) sum += Got(outlet, material);
                    Assert.AreEqual(90 * Unit, sum, a + "/" + b);
                    Assert.AreEqual(0, building.Content.AmountOf(material), a + "/" + b + ": everything asks, nothing gets stuck");
                }
            }
        }

        // ------------------------------------------------------------------ merger

        /// <summary>Every chain brings four m³ per step, four leave: twice as much arrives as fits.</summary>
        private Dictionary<int, long> Merge(int[] config, float seconds, params int[] lines)
        {
            Place(BuildingKind.Merger, config);
            var got = new Dictionary<int, long>();
            foreach (int line in lines) got[line] = 0;
            var gone = new HarvestInventory(1000000 * Unit);
            for (int step = 0; step < Mathf.RoundToInt(seconds / Step); step++, now += Step)
            {
                foreach (int line in lines)
                {
                    var packet = new HarvestInventory(4 * Unit);
                    Assert.IsTrue(packet.TryAdd(Stone, 4 * Unit));
                    long moved = MergerRules.Accept(building, program, line, packet, Stone, 4 * Unit, now);
                    Assert.AreEqual(4 * Unit - moved, packet.Amount, "what does not fit stays in the chain");
                    got[line] += moved;
                }
                building.Content.TransferTo(gone, Stone, 4 * Unit);
            }
            long sum = 0;
            foreach (var pair in got) sum += pair.Value;
            Assert.AreEqual(sum, gone.Amount + building.Content.Amount, "nothing lost");
            return got;
        }

        private static readonly int[] Lines = { 11, 12 };

        private static int[] Inlets(MergerMode mode, int weightA, int weightB, int rateA = 0, bool onA = true) =>
            MergerRules.WithInlet(MergerRules.WithInlet(MergerRules.WithMode(null, mode), 11, onA, weightA, rateA, Lines), 12, true, weightB, 0, Lines);

        [Test]
        public void AMergerServesItsInletsEvenlyByShareOrInOrder()
        {
            var even = Merge(null, 120, 11, 12);
            Assert.That(even[11] / (double)even[12], Is.EqualTo(1).Within(.06));
            var share = Merge(Inlets(MergerMode.Share, 3, 1), 120, 11, 12);
            Assert.That(share[11] / (double)share[12], Is.EqualTo(3).Within(.3));
            var order = Merge(Inlets(MergerMode.Priority, 2, 1), 120, 11, 12);
            Assert.That(order[12] / (double)Unit, Is.EqualTo(1920).Within(40), "the first in the order runs full");
            Assert.That(order[11] / (double)Unit, Is.LessThanOrEqualTo(40), "nothing is left for the other");
        }

        [Test]
        public void AMergerInletCanBeClosedOrLimited()
        {
            var closed = Merge(Inlets(MergerMode.Even, 1, 1, onA: false), 60, 11, 12);
            Assert.AreEqual(0, closed[11]);
            Assert.That(closed[12] / (double)Unit, Is.GreaterThanOrEqualTo(956));
            var limited = Merge(Inlets(MergerMode.Even, 1, 1, rateA: 120), 60, 11, 12);
            Assert.That(limited[11] / (double)Unit, Is.EqualTo(120).Within(8));
            Assert.That(limited[12] / (double)Unit, Is.GreaterThanOrEqualTo(820), "the limited inlet does not hold the other back");
        }

        [Test]
        public void MergerRulesAreCheckedAndForgetChainsThatAreGone()
        {
            Assert.IsTrue(MergerRules.Valid(MergerRules.Default()));
            Assert.IsFalse(MergerRules.Valid(null));
            Assert.IsFalse(MergerRules.Valid(new int[3]));
            Assert.IsTrue(MergerRules.InletOn(null, 5), "a new chain is open");
            var rules = MergerRules.Default();
            for (int line = 1; line <= 4; line++) rules = MergerRules.WithInlet(rules, line, false, line, 0, new[] { 1, 2, 3, 4 });
            Assert.IsTrue(MergerRules.Valid(rules));
            rules = MergerRules.WithInlet(rules, 9, false, 5, 0, new[] { 2, 3, 4, 9 });
            Assert.IsTrue(MergerRules.Valid(rules));
            Assert.IsFalse(MergerRules.InletOn(rules, 9));
            Assert.AreEqual(4, MergerRules.Weight(rules, 4));
            Assert.IsTrue(MergerRules.InletOn(rules, 1), "chain 1 is gone, its place is free");
            CollectionAssert.AreEqual(rules, BuildingConfigText.Parse(BuildingConfigText.Format(rules)), "travels as text");
            Assert.IsFalse(MergerRules.Valid(MergerRules.WithInlet(rules, 9, true, 10, 0, null)), "weight above 9");
        }

        // ------------------------------------------------------------------ measuring

        [Test]
        public void APortMeasuresTheLastTenSecondsAndForgetsOlderOnes()
        {
            var flow = new PortFlow(4);
            Assert.AreEqual(0, flow.Rate(1, 50));
            for (float t = 50; t < 70; t += .5f)
            {
                flow.Count(1, 4 * Unit, t);
                flow.Count(2, Unit, t);
            }
            Assert.That(flow.Rate(1, 70), Is.EqualTo(480).Within(.01));
            Assert.That(flow.Rate(2, 70), Is.EqualTo(120).Within(.01));
            Assert.That(flow.TotalRate(70), Is.EqualTo(600).Within(.01));
            Assert.That(flow.Rate(1, 75), Is.EqualTo(240).Within(.01), "five of the ten seconds were empty");
            Assert.AreEqual(0, flow.Rate(1, 81));
        }

        [Test]
        public void TheRecommendedTierIsTheLowestThatCarriesTheSource()
        {
            Assert.AreEqual(BeamTiers.MkI, BeamTiers.TierFor(120, .5f, false));
            Assert.AreEqual(BeamTiers.MkII, BeamTiers.TierFor(240, .5f, false));
            Assert.AreEqual(BeamTiers.MkIII, BeamTiers.TierFor(900, .5f, false));
            Assert.AreEqual(BeamTiers.MkIV, BeamTiers.TierFor(6100, .5f, false), "nothing carries it: the highest");
            Assert.AreEqual(BeamTiers.MkI, BeamTiers.TierFor(600, .5f, true), "water lines carry five times as much");
        }
    }
}
