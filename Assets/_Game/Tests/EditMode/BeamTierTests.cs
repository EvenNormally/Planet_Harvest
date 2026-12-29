using System;
using System.IO;
using NUnit.Framework;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using UnityEngine;
using Object = UnityEngine.Object;
using Gate = PlanetHarvest.Progression.StageGate;

namespace PlanetHarvest.Tests
{
    /// <summary>Tractor-beam tiers Mk I-III, packets with volume, interruptions and the licence (plan section 6).</summary>
    public class BeamTierTests
    {
        private const long Unit = HarvestInventory.CubicMetre;
        /// <summary>
        /// Measured with the pure simulation of the plan's example 6.3 (hand-traced step by step): the 96 m³ hopper is
        /// full after step 23 and the 80 m³ source buffer after step 35 (0.5 s per step).
        /// </summary>
        private const float HopperFullSeconds = 11.5f, SourceFullSeconds = 17.5f;

        private sealed class Sink : IBeamSink
        {
            public readonly HarvestInventory Store = new HarvestInventory(1000000 * Unit);
            public bool Open = true;
            /// <summary>Largest volume taken per call (partial acceptance).</summary>
            public long Limit = long.MaxValue;

            public long Accept(HarvestInventory source, MaterialId material, long volume) =>
                Open ? source.TransferTo(Store, material, Math.Min(volume, Limit)) : 0;
        }

        /// <summary>Chain with one node per tier: index 0 the hopper, then the masts.</summary>
        private static BeamChain Chain(params int[] tiers)
        {
            var chain = new BeamChain(6, 4, .5f);
            Assert.IsTrue(chain.TrySetTier(0, tiers[0]));
            for (int i = 1; i < tiers.Length; i++) chain.AddSegment(tiers[i]);
            return chain;
        }

        private static void AssertSlotsMatchLane(BeamChain chain)
        {
            long sum = 0;
            for (int i = 0; i < chain.SlotCount; i++)
            {
                long volume = chain.SlotVolume(i);
                Assert.AreEqual(chain.Slot(i) == MaterialId.None, volume == 0, $"Slot {i}: material and volume agree");
                Assert.LessOrEqual(volume, BeamTiers.MaxStepVolume);
                sum += volume;
            }
            Assert.AreEqual(chain.Lane.Amount, sum, "The lane holds exactly the slot volumes");
        }

        [Test]
        public void TierTableMatchesThePlanAndMkOneComesFromTheSettings()
        {
            var settings = ScriptableObject.CreateInstance<BeamSettings>();
            try
            {
                Assert.AreEqual(settings.Range, BeamTiers.Range(settings, BeamTiers.MkI));
                Assert.AreEqual(settings.PortRange, BeamTiers.PortRange(settings, BeamTiers.MkI));
                Assert.AreEqual(settings.HopperCubicMetres, BeamTiers.HopperCubicMetres(settings, BeamTiers.MkI));
                Assert.AreEqual(settings.MastPrice, BeamTiers.MastPrice(settings, BeamTiers.MkI));
                Assert.AreEqual(settings.HopperPrice, BeamTiers.HopperPrice(settings, BeamTiers.MkI));
                Assert.AreEqual(Buildings.BuildingCatalog.MastLimit, settings.MaximumMasts);
                // Mk IV (hover node, #197): 40 m³ per step, reach 20 m, hopper and prices × 4, licence with the dry sea (stage 11).
                Assert.AreEqual(4, BeamTiers.Count);
                float[] ranges = { 8, 12, 16, 20 }, portRanges = { 10, 13, 16, 20 };
                int[] hoppers = { 6, 24, 96, 384 }, masts = { 40, 160, 640, 2560 }, hopperPrices = { 30, 120, 480, 1920 };
                int[] amounts = { 1, 4, 16, 40 }, licences = { 0, 600, 6000, 40000 }, contracts = { 0, Gate.FirstEbb, Gate.GreatEbb, Gate.DrySea };
                float[] perMinute = { 120, 480, 1920, 4800 };
                for (int tier = 0; tier < BeamTiers.Count; tier++)
                {
                    Assert.AreEqual(ranges[tier], BeamTiers.Range(settings, tier), $"range Mk {tier + 1}");
                    Assert.AreEqual(portRanges[tier], BeamTiers.PortRange(settings, tier), $"port range Mk {tier + 1}");
                    Assert.AreEqual(hoppers[tier], BeamTiers.HopperCubicMetres(settings, tier));
                    Assert.AreEqual(hoppers[tier] * Unit, BeamTiers.HopperVolume(tier, settings.HopperCubicMetres * Unit));
                    Assert.AreEqual(masts[tier], BeamTiers.MastPrice(settings, tier));
                    Assert.AreEqual(hopperPrices[tier], BeamTiers.HopperPrice(settings, tier));
                    Assert.AreEqual(amounts[tier] * Unit, BeamTiers.StepVolume(tier));
                    Assert.AreEqual(licences[tier], BeamTiers.LicensePrice(tier));
                    Assert.AreEqual(contracts[tier], BeamTiers.LicenseContracts(tier));
                    Assert.AreEqual(perMinute[tier], BeamTiers.CubicMetresPerMinute(tier, settings.StepSeconds), 1e-3);
                }
                Assert.AreEqual(120, BeamTiers.UpgradePrice(settings, false, BeamTiers.MkI, BeamTiers.MkII));
                Assert.AreEqual(480, BeamTiers.UpgradePrice(settings, false, BeamTiers.MkII, BeamTiers.MkIII));
                Assert.AreEqual(90, BeamTiers.UpgradePrice(settings, true, BeamTiers.MkI, BeamTiers.MkII));
                Assert.AreEqual(360, BeamTiers.UpgradePrice(settings, true, BeamTiers.MkII, BeamTiers.MkIII));
                Assert.AreEqual(1920, BeamTiers.UpgradePrice(settings, false, BeamTiers.MkIII, BeamTiers.MkIV));
                Assert.AreEqual(1440, BeamTiers.UpgradePrice(settings, true, BeamTiers.MkIII, BeamTiers.MkIV));
                Assert.AreEqual(40 * Unit, BeamTiers.MaxStepVolume, "Lanes are sized for the biggest packet");
                Assert.AreEqual(BeamChain.Lump, BeamTiers.StepVolume(BeamTiers.MkI), "Mk I moves the former 1 m³ lumps");
            }
            finally { Object.DestroyImmediate(settings); }
        }

        [Test]
        public void VolumeIsConservedOverManyStepsWithMixedTiers()
        {
            var random = new System.Random(20261204);
            var chain = Chain(BeamTiers.MkIII, BeamTiers.MkI, BeamTiers.MkII, BeamTiers.MkIII, BeamTiers.MkI);
            var sink = new Sink();
            var materials = new[] { MaterialId.Stone, MaterialId.Soil, MaterialId.IronOre };
            long fed = 0;
            for (int step = 0; step < 2000; step++)
            {
                var material = materials[random.Next(materials.Length)];
                long amount = Math.Min(random.Next(0, 9) * Unit / 2 + random.Next(0, 1000), chain.Hopper.FreeFor(material));
                if (amount > 0 && chain.Hopper.TryAdd(material, amount)) fed += amount;
                sink.Open = random.Next(5) != 0;
                sink.Limit = random.Next(3) == 0 ? Unit / 3 : long.MaxValue;
                if (random.Next(40) == 0) chain.SetLinkOpen(random.Next(chain.NodeCount), random.Next(2) == 0);
                chain.Advance(.5f, sink);
                Assert.AreEqual(fed, chain.Hopper.Amount + chain.Lane.Amount + sink.Store.Amount, $"Step {step}: nothing appears or vanishes");
                if (step % 37 == 0) AssertSlotsMatchLane(chain);
            }
            for (int k = 0; k < chain.NodeCount; k++) chain.SetLinkOpen(k, true);
            sink.Open = true;
            sink.Limit = long.MaxValue;
            chain.Advance(600, sink);
            AssertSlotsMatchLane(chain);
            Assert.AreEqual(0, chain.Lane.Amount);
            Assert.AreEqual(0, chain.Hopper.Amount);
            Assert.AreEqual(fed, sink.Store.Amount);
            Assert.AreEqual(fed, chain.Delivered);
        }

        [Test]
        public void MixedChainMkThreeMkOneMkTwoDeliversOneHundredTwentyAndBacksUp()
        {
            // Plan 6.3: hopper Mk III (96 m³) → mast 1 Mk I → mast 2 Mk II → target. The source digs 900 m³/min
            // (7.5 m³ per 0.5 s step) into an 80 m³ buffer and unloads into the hopper whatever fits.
            var chain = Chain(BeamTiers.MkIII, BeamTiers.MkI, BeamTiers.MkII);
            Assert.AreEqual(96 * Unit, chain.Hopper.Capacity);
            var sink = new Sink();
            var source = new HarvestInventory(80 * Unit);
            long perStep = 15 * Unit / 2, mined = 0;
            int hopperFull = -1, sourceFull = -1;
            for (int step = 1; step <= 600; step++)
            {
                long dig = Math.Min(perStep, source.Free);
                if (dig > 0)
                {
                    Assert.IsTrue(source.TryAdd(MaterialId.Stone, dig));
                    mined += dig;
                }
                if (sourceFull < 0 && source.Free == 0) sourceFull = step;
                source.TransferTo(chain.Hopper, MaterialId.Stone);
                chain.Advance(.5f, sink);
                if (hopperFull < 0 && chain.Hopper.Free == 0) hopperFull = step;
                Assert.AreEqual(mined, source.Amount + chain.Hopper.Amount + chain.Lane.Amount + sink.Store.Amount, $"Step {step}: no volume lost");
            }
            Assert.AreEqual(HopperFullSeconds, hopperFull * .5f, 1f, "Hopper full (measured target value)");
            Assert.AreEqual(SourceFullSeconds, sourceFull * .5f, 1f, "Source buffer full: robot reports backlog");
            Assert.AreEqual(120f, chain.CubicMetresPerMinute, .01f, "Throughput = smallest piece (Mk I)");
            Assert.AreEqual(BeamBottleneck.Section, chain.FindBottleneck(out int node));
            Assert.AreEqual(1, node, "Bottleneck is mast 1");
            Assert.AreEqual(BeamTiers.MkI, chain.NodeTier(node));
            for (int i = 0; i < chain.SlotsPerSegment; i++)
                Assert.AreNotEqual(MaterialId.None, chain.Slot(i), "The Mk III segment stands full");
            Assert.AreEqual(chain.Hopper.Capacity, chain.Hopper.Amount, "The hopper stands full");
            Assert.AreEqual(0, source.Free, "The source stays full");
            Assert.That(chain.Backlog, Is.InRange(96 * Unit + 48 * Unit, 96 * Unit + 64 * Unit), "Backlog = hopper + Mk III segment");
            AssertSlotsMatchLane(chain);
        }

        [Test]
        public void APacketSplitBetweenContainerAndSaleLeavesTheSlotFreeAndKeepsTheBalance()
        {
            var freight = new EarthFreight(TestFreight.Act1());
            var pack = new HarvestInventory(12 * Unit);
            Assert.IsTrue(pack.TryAdd(MaterialId.Stone, 21 * Unit / 2));
            Assert.AreEqual(21 * Unit / 2, freight.Load(pack, MaterialId.Stone), "The stage's stone container (12 m³) holds 10.5 m³");
            var chain = Chain(BeamTiers.MkII, BeamTiers.MkII);
            Assert.IsTrue(chain.Hopper.TryAdd(MaterialId.Stone, 4 * Unit));
            var port = new PortSink(freight) { Material = MaterialId.Stone };
            long total = 29 * Unit / 2;
            chain.Advance(.5f * 4, port);
            Assert.AreEqual(4 * Unit, chain.SlotVolume(3), "One 4 m³ packet waits at the last mast");
            Assert.AreEqual(total, TestFreight.Booked(freight) + chain.Lane.Amount + chain.Hopper.Amount);
            chain.Advance(.5f, port);
            // The container takes 1.5 m³ and leaves on the loader arm; the other 2.5 m³ are sold.
            Assert.AreEqual(12 * Unit, freight.CabinLoad);
            Assert.AreEqual(5 * Unit / 2, freight.SoldVolume);
            Assert.AreEqual(6, freight.Credits, "2.5 m³ at 2.5, rounded down");
            Assert.AreEqual(0, chain.SlotVolume(3));
            Assert.AreEqual(MaterialId.None, chain.Slot(3), "A slot is free once its volume is 0");
            Assert.IsFalse(chain.Blocked);
            Assert.AreNotEqual(BeamBottleneck.Target, chain.FindBottleneck(out _), "The cannon never holds a chain up");
            Assert.AreEqual(0, chain.Lane.Amount + chain.Hopper.Amount);
            Assert.AreEqual(0, BeamChain.Holding(chain.Capture(), MaterialId.Stone));
            Assert.AreEqual(total, TestFreight.Booked(freight));
        }

        [Test]
        public void FractionsTravelAndArriveWithoutLoss()
        {
            var chain = Chain(BeamTiers.MkI, BeamTiers.MkI);
            var sink = new Sink { Limit = 3 * Unit / 10 };
            long fed = 2 * Unit + 400000;
            Assert.IsTrue(chain.Hopper.TryAdd(MaterialId.Stone, fed));
            for (int step = 0; step < 60; step++)
            {
                chain.Advance(.5f, sink);
                AssertSlotsMatchLane(chain);
                Assert.AreEqual(chain.Lane.Amount + chain.Hopper.Amount, BeamChain.Holding(chain.Capture(), MaterialId.Stone));
                Assert.AreEqual(fed, chain.Hopper.Amount + chain.Lane.Amount + sink.Store.Amount);
            }
            Assert.AreEqual(fed, sink.Store.Amount, "The 0.4 m³ rest leaves the hopper as well");
            Assert.AreEqual(0, chain.Hopper.Amount);
        }

        [Test]
        public void UpgradeKeepsThePacketsAndTheSlotsTakeMoreAfterwards()
        {
            var chain = Chain(BeamTiers.MkI, BeamTiers.MkI, BeamTiers.MkI);
            var sink = new Sink { Open = false };
            Assert.IsTrue(chain.Hopper.TryAdd(MaterialId.Stone, 6 * Unit));
            chain.Advance(10, sink);
            var before = chain.Capture();
            Assert.IsTrue(chain.TrySetTier(0, BeamTiers.MkIII));
            Assert.IsTrue(chain.TrySetTier(1, BeamTiers.MkII));
            Assert.IsTrue(chain.TrySetTier(2, BeamTiers.MkII));
            for (int i = 0; i < chain.SlotCount; i++)
            {
                Assert.AreEqual(before.slots[i], chain.Slot(i), "Packets stay in their slots");
                Assert.AreEqual(before.volumes[i], chain.SlotVolume(i));
            }
            Assert.AreEqual(96 * Unit, chain.Hopper.Capacity);
            Assert.AreEqual(4 * Unit, chain.SlotCapacity(4), "Segment 1 is sent by mast 1 (Mk II)");
            Assert.IsTrue(chain.Hopper.TryAdd(MaterialId.Stone, 40 * Unit));
            Assert.IsFalse(chain.TrySetTier(0, BeamTiers.MkI), "A smaller hopper would not hold its content");
            Assert.IsFalse(chain.TrySetTier(0, BeamTiers.Count), "No tier beyond Mk IV");
            sink.Open = true;
            chain.Advance(60, sink);
            Assert.AreEqual(46 * Unit, sink.Store.Amount);
            Assert.AreEqual(0, chain.Lane.Amount + chain.Hopper.Amount);
        }

        [Test]
        public void RemovingAnOccupiedMastMovesItsSegmentIntoTheCatchContainer()
        {
            var chain = Chain(BeamTiers.MkI, BeamTiers.MkII, BeamTiers.MkIII, BeamTiers.MkI);
            var sink = new Sink { Open = false };
            for (int round = 0; round < 6; round++)
            {
                chain.Hopper.TryAdd(MaterialId.Stone, chain.Hopper.FreeFor(MaterialId.Stone));
                chain.Advance(10, sink);
            }
            for (int i = 0; i < chain.SlotCount; i++) Assert.AreNotEqual(MaterialId.None, chain.Slot(i), "The chain stands full");
            long total = chain.Lane.Amount + chain.Hopper.Amount;
            long segment = 0;
            for (int i = 4; i < 8; i++) segment += chain.SlotVolume(i);
            var small = new HarvestInventory(segment - 1);
            Assert.IsFalse(chain.TryRemoveNode(1, small), "Does not fit: nothing happens");
            Assert.IsFalse(chain.TryRemoveNode(1, null));
            Assert.AreEqual(0, small.Amount);
            Assert.AreEqual(12, chain.SlotCount);
            var spill = new HarvestInventory(1000 * Unit);
            Assert.IsTrue(chain.TryRemoveNode(1, spill));
            Assert.AreEqual(segment, spill.Amount, "Segment 1 (sent by mast 1) went into the catch container");
            Assert.AreEqual(8, chain.SlotCount);
            Assert.AreEqual(3, chain.NodeCount);
            Assert.AreEqual(BeamTiers.MkI, chain.NodeTier(0));
            Assert.AreEqual(BeamTiers.MkIII, chain.NodeTier(1), "The tiers follow their nodes");
            Assert.AreEqual(BeamTiers.MkI, chain.NodeTier(2));
            Assert.AreEqual(total, chain.Lane.Amount + chain.Hopper.Amount + spill.Amount);
            AssertSlotsMatchLane(chain);
            // The last mast takes the segment it receives with it.
            long last = 0;
            for (int i = 4; i < 8; i++) last += chain.SlotVolume(i);
            Assert.IsTrue(chain.TryRemoveNode(chain.Segments, spill));
            Assert.AreEqual(segment + last, spill.Amount);
            Assert.AreEqual(4, chain.SlotCount);
            Assert.AreEqual(total, chain.Lane.Amount + chain.Hopper.Amount + spill.Amount);
            Assert.IsFalse(chain.TryRemoveNode(0, spill), "The hopper is not a mast");
            long hopper = chain.Hopper.Amount;
            Assert.IsTrue(chain.TrySpillHopper(spill));
            Assert.AreEqual(segment + last + hopper, spill.Amount);
            Assert.AreEqual(total, chain.Lane.Amount + spill.Amount);
        }

        [Test]
        public void InsertedMastKeepsThePacketsBeforeIt()
        {
            var chain = Chain(BeamTiers.MkI, BeamTiers.MkI, BeamTiers.MkI);
            var sink = new Sink { Open = false };
            Assert.IsTrue(chain.Hopper.TryAdd(MaterialId.Stone, 6 * Unit));
            chain.Advance(10, sink);
            var before = chain.Capture();
            chain.InsertNode(1, BeamTiers.MkII);
            Assert.AreEqual(12, chain.SlotCount);
            Assert.AreEqual(BeamTiers.MkII, chain.NodeTier(1));
            for (int i = 0; i < 4; i++) Assert.AreEqual(before.volumes[i], chain.SlotVolume(i), "Segment 0 keeps its packets");
            for (int i = 4; i < 8; i++) Assert.AreEqual(0, chain.SlotVolume(i), "The new mast sends an empty segment");
            for (int i = 4; i < 8; i++) Assert.AreEqual(before.volumes[i], chain.SlotVolume(i + 4), "The old segment 1 moved on");
            AssertSlotsMatchLane(chain);
            sink.Open = true;
            chain.Advance(30, sink);
            Assert.AreEqual(6 * Unit, sink.Store.Amount);
        }

        [Test]
        public void ClosedSegmentFreezesItsPacketsAndTheChainResumes()
        {
            var chain = Chain(BeamTiers.MkI, BeamTiers.MkI, BeamTiers.MkI, BeamTiers.MkI);
            var sink = new Sink();
            Assert.IsTrue(chain.Hopper.TryAdd(MaterialId.Stone, 6 * Unit));
            chain.Advance(.5f * 9, sink);
            // Packets in slots 3 … 8.
            chain.SetLinkOpen(1, false);
            var frozen = chain.Capture();
            chain.Advance(10, sink);
            for (int i = 4; i < 8; i++)
            {
                Assert.AreEqual(frozen.slots[i], chain.Slot(i), "Packets in the broken segment freeze");
                Assert.AreEqual(frozen.volumes[i], chain.SlotVolume(i));
            }
            for (int i = 8; i < 12; i++) Assert.AreEqual(MaterialId.None, chain.Slot(i), "The part behind the break runs empty");
            Assert.AreEqual(Unit, sink.Store.Amount);
            Assert.AreEqual(MaterialId.Stone, chain.Slot(3), "The part before the break backs up");
            Assert.AreEqual(1, chain.FirstClosedLink);
            Assert.AreEqual(BeamBottleneck.Interrupted, chain.FindBottleneck(out int node));
            Assert.AreEqual(1, node);
            Assert.AreEqual(5 * Unit, chain.Backlog, "Waiting: segment 0 and the frozen segment");
            chain.SetLinkOpen(1, true);
            chain.Advance(20, sink);
            Assert.AreEqual(6 * Unit, sink.Store.Amount, "Runs again by itself once the link is open");
            Assert.AreEqual(-1, chain.FirstClosedLink);
            Assert.AreEqual(BeamBottleneck.NoInflow, chain.FindBottleneck(out _));
        }

        [Test]
        public void SnapshotRoundtripKeepsVolumesAndTiers()
        {
            var chain = Chain(BeamTiers.MkIII, BeamTiers.MkI, BeamTiers.MkII);
            Assert.IsTrue(chain.Hopper.TryAdd(MaterialId.Stone, 30 * Unit + 123));
            Assert.IsTrue(chain.Hopper.TryAdd(MaterialId.Soil, 10 * Unit));
            chain.Advance(3.7f, null);
            var json = JsonUtility.ToJson(chain.Capture());
            var copy = new BeamChain(6, 4, .5f);
            copy.Restore(JsonUtility.FromJson<BeamChainSnapshot>(json));
            Assert.AreEqual(chain.SlotCount, copy.SlotCount);
            Assert.AreEqual(chain.NodeCount, copy.NodeCount);
            for (int node = 0; node < chain.NodeCount; node++) Assert.AreEqual(chain.NodeTier(node), copy.NodeTier(node));
            for (int i = 0; i < chain.SlotCount; i++)
            {
                Assert.AreEqual(chain.Slot(i), copy.Slot(i));
                Assert.AreEqual(chain.SlotVolume(i), copy.SlotVolume(i));
            }
            Assert.AreEqual(96 * Unit, copy.Hopper.Capacity);
            Assert.AreEqual(chain.Hopper.AmountOf(MaterialId.Stone), copy.Hopper.AmountOf(MaterialId.Stone));
            Assert.AreEqual(chain.Hopper.AmountOf(MaterialId.Soil), copy.Hopper.AmountOf(MaterialId.Soil));
            Assert.AreEqual(chain.Lane.Amount, copy.Lane.Amount);
            Assert.AreEqual(chain.StepProgress, copy.StepProgress, 1e-6);
            var state = chain.Capture();
            Assert.AreEqual(40 * Unit + 123, BeamChain.Holding(state, MaterialId.Stone) + BeamChain.Holding(state, MaterialId.Soil));
            // Both run on identically.
            var a = new Sink();
            var b = new Sink();
            chain.Advance(20, a);
            copy.Advance(20, b);
            Assert.AreEqual(a.Store.AmountOf(MaterialId.Stone), b.Store.AmountOf(MaterialId.Stone));
            Assert.AreEqual(a.Store.AmountOf(MaterialId.Soil), b.Store.AmountOf(MaterialId.Soil));
        }

        [Test]
        public void SnapshotWithoutVolumesAndTiersLoadsAsMkOneWithWholeLumps()
        {
            var state = new BeamChainSnapshot
            {
                segments = 2, slots = new MaterialId[8], hopper = new long[HarvestInventory.MaterialSlots], timer = .1f
            };
            state.slots[2] = MaterialId.Stone;
            state.slots[7] = MaterialId.Soil;
            state.hopper[(int)MaterialId.Stone] = 3 * Unit;
            foreach (var old in new[] { state, JsonUtility.FromJson<BeamChainSnapshot>(JsonUtility.ToJson(state)) })
            {
                var chain = new BeamChain(6, 4, .5f);
                chain.Restore(old);
                Assert.AreEqual(3, chain.NodeCount);
                for (int node = 0; node < chain.NodeCount; node++) Assert.AreEqual(BeamTiers.MkI, chain.NodeTier(node));
                for (int i = 0; i < chain.SlotCount; i++)
                    Assert.AreEqual(i == 2 || i == 7 ? Unit : 0, chain.SlotVolume(i));
                Assert.AreEqual(6 * Unit, chain.Hopper.Capacity);
                Assert.AreEqual(2 * Unit, chain.Lane.Amount);
                Assert.AreEqual(4 * Unit, BeamChain.Holding(old, MaterialId.Stone));
                Assert.AreEqual(Unit, BeamChain.Holding(old, MaterialId.Soil));
            }
            state.tiers = new[] { BeamTiers.MkII, BeamTiers.MkI, BeamTiers.MkI };
            var upgraded = new BeamChain(6, 4, .5f);
            upgraded.Restore(state);
            Assert.AreEqual(24 * Unit, upgraded.Hopper.Capacity, "The hopper size follows the tier");
        }

        [Test]
        public void AFunnelTakesAnyAmountKeepsItThroughASaveAndDeliversAllOfIt()
        {
            const long much = 500 * Unit;
            var chain = Chain(BeamTiers.MkI, BeamTiers.MkI);
            var pack = new HarvestInventory(much);
            Assert.IsTrue(pack.TryAdd(MaterialId.Stone, much));
            Assert.AreEqual(much, chain.TakeIn(pack, MaterialId.Stone), "a Mk I funnel takes 500 m³ at once (#559)");
            Assert.AreEqual(0, pack.Amount);
            Assert.AreEqual(0, chain.Hopper.Free, "linked sources hand nothing in while it holds more than its size");

            Assert.IsTrue(chain.TrySetTier(0, BeamTiers.MkII), "an overfull funnel can be upgraded");
            Assert.AreEqual(much, chain.Hopper.Amount);

            var copy = new BeamChain(6, 4, .5f);
            copy.Restore(JsonUtility.FromJson<BeamChainSnapshot>(JsonUtility.ToJson(chain.Capture())));
            Assert.AreEqual(much, copy.Hopper.AmountOf(MaterialId.Stone));
            var sink = new Sink();
            long delivered = 0;
            for (int i = 0; i < 1200 && delivered < much; i++)
            {
                copy.Advance(.5f, sink);
                delivered = copy.Delivered;
                Assert.AreEqual(much, delivered + copy.Hopper.Amount + copy.Lane.Amount, "nothing is lost or doubled");
            }
            Assert.AreEqual(much, delivered);
            Assert.AreEqual(24 * Unit, copy.Hopper.Capacity, "empty again, it has the size of its tier");
        }

        [Test]
        public void WhatTheTargetHasNoRoomForWaitsInTheFunnelAndLetsTheOthersPass()
        {
            var chain = Chain(BeamTiers.MkI, BeamTiers.MkI);
            var pack = new HarvestInventory(40 * Unit);
            Assert.IsTrue(pack.TryAdd(MaterialId.Stone, 20 * Unit) && pack.TryAdd(MaterialId.Soil, 20 * Unit));
            chain.TakeIn(pack, MaterialId.Stone);
            chain.TakeIn(pack, MaterialId.Soil);
            chain.Passage = m => m == MaterialId.Soil ? long.MaxValue : 0;
            var sink = new Sink();
            for (int i = 0; i < 100; i++) chain.Advance(.5f, sink);
            Assert.AreEqual(20 * Unit, chain.Delivered, "the soil passed");
            Assert.AreEqual(20 * Unit, chain.Hopper.AmountOf(MaterialId.Stone), "the stone waits in the funnel");
            Assert.AreEqual(0, chain.Lane.Amount, "and not in the beam");
            Assert.IsTrue(chain.Blocked, "the chain names its target as what it waits for");
        }

        [Test]
        public void ValidationRejectsBrokenVolumesAndTiers()
        {
            BeamChainSnapshot Valid()
            {
                // Mk II hopper (24 m³) with 20 m³; two steps load two 4 m³ packets, 12 m³ stay (more than Mk I holds).
                var chain = Chain(BeamTiers.MkII, BeamTiers.MkI);
                Assert.IsTrue(chain.Hopper.TryAdd(MaterialId.Stone, 20 * Unit));
                chain.Advance(1, null);
                return chain.Capture();
            }
            void Rejects(Action<BeamChainSnapshot> breakIt, string why)
            {
                var state = Valid();
                breakIt(state);
                Assert.Throws<InvalidDataException>(() => BeamChain.Validate(state, 4, .5f), why);
            }
            BeamChain.Validate(Valid(), 4, .5f);
            Rejects(s => s.volumes = new long[3], "volume count");
            Rejects(s => s.volumes[3] = Unit, "volume in an empty slot");
            Rejects(s => s.volumes[0] = 0, "occupied slot without volume");
            Rejects(s => s.volumes[0] = BeamTiers.MaxStepVolume + 1, "packet above 16 m³");
            Rejects(s => s.tiers = new[] { 0, 0, 0 }, "tier count");
            Rejects(s => s.tiers[1] = BeamTiers.Count, "unknown tier");
            Rejects(s => s.hopper[(int)MaterialId.Soil] = -1, "negative hopper content");
            Rejects(s => s.hopper[(int)MaterialId.Soil] = long.MaxValue, "hopper content that overflows");
        }

        [Test]
        public void BottleneckAndThroughputFollowTheTiers()
        {
            var sink = new Sink();
            var chain = Chain(BeamTiers.MkII, BeamTiers.MkII, BeamTiers.MkII);
            for (int step = 0; step < 200; step++)
            {
                chain.Hopper.TryAdd(MaterialId.Stone, Math.Min(4 * Unit, chain.Hopper.Free));
                chain.Advance(.5f, sink);
            }
            Assert.AreEqual(480f, chain.CubicMetresPerMinute, .01f, "Mk II carries 480 m³/min");
            Assert.AreEqual(BeamBottleneck.Section, chain.FindBottleneck(out _));
            // Slow last mast: it limits the hand-over.
            var slow = Chain(BeamTiers.MkII, BeamTiers.MkII, BeamTiers.MkI);
            for (int step = 0; step < 200; step++)
            {
                slow.Hopper.TryAdd(MaterialId.Stone, Math.Min(4 * Unit, slow.Hopper.Free));
                slow.Advance(.5f, sink);
            }
            Assert.AreEqual(120f, slow.CubicMetresPerMinute, .01f);
            Assert.AreEqual(BeamBottleneck.Section, slow.FindBottleneck(out int node));
            Assert.AreEqual(2, node, "The Mk I last mast limits the hand-over");
            Assert.Greater(slow.Backlog, 0);
            sink.Open = false;
            slow.Advance(1, sink);
            Assert.AreEqual(BeamBottleneck.Target, slow.FindBottleneck(out node), "A refusing target");
            Assert.AreEqual(2, node);
            var idle = Chain(BeamTiers.MkI, BeamTiers.MkI);
            idle.Advance(5, sink);
            Assert.AreEqual(BeamBottleneck.NoInflow, idle.FindBottleneck(out _));
            Assert.AreEqual(0f, idle.CubicMetresPerMinute);
            Assert.AreEqual(BeamBottleneck.None, new BeamChain(6, 4, .5f).FindBottleneck(out _));
        }

        // ------------------------------------------------------------------ licence and network snapshot
        private static FreightProgram TwelveContracts()
        {
            var contracts = new ContractSpec[13];
            for (int i = 0; i < contracts.Length; i++)
                contracts[i] = new ContractSpec("c" + i, "Auftrag " + i, "Akt 1", 0, new MaterialRequirement(MaterialId.Soil, 1));
            return new FreightProgram(new[] { new MaterialSpec(MaterialId.Soil, "Erde", 1500, 1, 20, ContainerKind.PressTub, Color.white) },
                contracts);
        }

        private static EarthFreight Freight(FreightProgram program, int completed, long credits)
        {
            var freight = new EarthFreight(program);
            var state = freight.Capture();
            state.deliveredByMaterial[(int)MaterialId.Soil] = completed * Unit;
            state.stage = state.rewardedContracts = completed;
            state.credits = credits;
            freight.Restore(state);
            Assert.AreEqual(completed, freight.CompletedContracts);
            Assert.AreEqual(credits, freight.Credits);
            return freight;
        }

        [Test]
        public void LicenceIsBoughtOnceAtItsPriceAfterItsContracts()
        {
            var program = TwelveContracts();
            int license = BeamTiers.MkI;
            var early = Freight(program, Gate.FirstEbb - 1, 10000);
            Assert.IsFalse(BeamTiers.TryBuyLicense(early, ref license, out string problem, out object argument));
            Assert.AreEqual("bank.lockedAfter", problem);
            Assert.AreEqual(Gate.FirstEbb, argument);
            Assert.AreEqual(10000, early.Credits);
            var poor = Freight(program, Gate.FirstEbb, 599);
            Assert.IsFalse(BeamTiers.TryBuyLicense(poor, ref license, out problem, out argument));
            Assert.AreEqual("place.credits", problem);
            Assert.AreEqual(600, argument);
            Assert.AreEqual(599, poor.Credits);
            var wallet = Freight(program, Gate.FirstEbb, 1000);
            Assert.IsTrue(BeamTiers.TryBuyLicense(wallet, ref license, out problem, out _));
            Assert.IsNull(problem);
            Assert.AreEqual(BeamTiers.MkII, license);
            Assert.AreEqual(400, wallet.Credits, "Booked exactly once");
            Assert.IsFalse(BeamTiers.TryBuyLicense(wallet, ref license, out problem, out argument), "Mk III needs the great ebb");
            Assert.AreEqual("bank.lockedAfter", problem);
            Assert.AreEqual(Gate.GreatEbb, argument);
            Assert.AreEqual(400, wallet.Credits);
            var rich = Freight(program, Gate.GreatEbb, 6000);
            Assert.IsTrue(BeamTiers.TryBuyLicense(rich, ref license, out _, out _));
            Assert.AreEqual(BeamTiers.MkIII, license);
            Assert.AreEqual(0, rich.Credits);
            Assert.IsFalse(BeamTiers.TryBuyLicense(rich, ref license, out problem, out argument), "Mk IV needs the dry sea");
            Assert.AreEqual("bank.lockedAfter", problem);
            Assert.AreEqual(Gate.DrySea, argument);
            var richer = Freight(program, Gate.DrySea, 40000);
            Assert.IsTrue(BeamTiers.TryBuyLicense(richer, ref license, out _, out _));
            Assert.AreEqual(BeamTiers.MkIV, license);
            Assert.AreEqual(0, richer.Credits);
            Assert.IsFalse(BeamTiers.TryBuyLicense(richer, ref license, out problem, out _));
            Assert.AreEqual("beam.licenseMax", problem);
            Assert.AreEqual(BeamTiers.MkIV, license);
        }

        [Test]
        public void NetworkLicenceSetsTheBuildTier()
        {
            var host = new GameObject("Strahlnetz-Test");
            try
            {
                var network = host.AddComponent<BeamNetwork>();
                Assert.AreEqual(BeamTiers.MkI, network.License);
                var wallet = Freight(TwelveContracts(), Gate.FirstEbb, 700);
                Assert.IsTrue(network.TryBuyLicense(wallet, out string reason), reason);
                Assert.AreEqual(BeamTiers.MkII, network.License);
                Assert.AreEqual(BeamTiers.MkII, network.BuildTier, "New nodes default to the best licensed tier");
                Assert.AreEqual(100, wallet.Credits);
                network.BuildTier = BeamTiers.MkIII;
                Assert.AreEqual(BeamTiers.MkII, network.BuildTier, "Never above the licence");
                network.BuildTier = BeamTiers.MkI;
                Assert.AreEqual(BeamTiers.MkI, network.BuildTier);
                Assert.IsFalse(network.TryBuyLicense(wallet, out reason));
                Assert.AreEqual(100, wallet.Credits);
            }
            finally { Object.DestroyImmediate(host); }
        }

        [Test]
        public void NetworkSnapshotChecksLicenceAndEndpoints()
        {
            var settings = ScriptableObject.CreateInstance<BeamSettings>();
            try
            {
                BeamLineSnapshot Line(int port, int endpoint) => new BeamLineSnapshot
                {
                    nodes = new[] { Vector3.one, Vector3.one * 2 }, yaws = new float[2], foundations = new float[2], port = port,
                    endpoint = endpoint, chain = Chain(BeamTiers.MkIII, BeamTiers.MkII).Capture()
                };
                var ok = new BeamNetworkSnapshot { lines = new[] { Line(1, 0), Line(0, 7) }, active = -1, license = BeamTiers.MkIII };
                BeamNetwork.Validate(ok, settings, 150, 17);
                var copy = JsonUtility.FromJson<BeamNetworkSnapshot>(JsonUtility.ToJson(ok));
                Assert.AreEqual(BeamTiers.MkIII, copy.license);
                Assert.AreEqual(7, copy.lines[1].endpoint);
                Assert.AreEqual(BeamTiers.MkII, copy.lines[1].chain.tiers[1]);
                BeamNetwork.Validate(copy, settings, 150, 17);
                var older = JsonUtility.FromJson<BeamNetworkSnapshot>("{\"lines\":[],\"active\":-1}");
                Assert.AreEqual(0, older.license, "Older saves: Mk I licence");
                Assert.Throws<InvalidDataException>(() => BeamNetwork.Validate(
                    new BeamNetworkSnapshot { lines = new[] { Line(1, 0) }, active = -1, license = BeamTiers.Count }, settings, 150, 17));
                Assert.Throws<InvalidDataException>(() => BeamNetwork.Validate(
                    new BeamNetworkSnapshot { lines = new[] { Line(1, 7) }, active = -1 }, settings, 150, 17), "Port and endpoint at once");
                Assert.Throws<InvalidDataException>(() => BeamNetwork.Validate(
                    new BeamNetworkSnapshot { lines = new[] { Line(0, 7), Line(0, 7), Line(0, 7), Line(0, 7), Line(0, 7) }, active = -1 },
                    settings, 150, 17), "More chains than any building takes (merger: 4, #238)");
                Assert.AreEqual(0, BeamNetwork.Holding(ok, MaterialId.Stone), "Empty chains hold nothing");
            }
            finally { Object.DestroyImmediate(settings); }
        }
    }
}
