using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;

namespace PlanetHarvest.Tests
{
    /// <summary>Packed beam content for guests (LOGISTIKNETZ_PLAN.md chapter 12): exact, small, and safe against broken data.</summary>
    public class BeamContentTests
    {
        private const long Unit = HarvestInventory.CubicMetre;

        private sealed class Drain : IBeamSink
        {
            public bool Open = true;
            private readonly HarvestInventory taken = new HarvestInventory(long.MaxValue / 8);
            public long Accept(HarvestInventory lane, MaterialId material, long volume) => Open ? lane.TransferTo(taken, material, volume) : 0;
        }

        private static BeamChain Chain(int masts, int tier)
        {
            var chain = new BeamChain(6, 4, .5f);
            chain.TrySetTier(0, tier);
            for (int i = 0; i < masts; i++) chain.AddSegment(tier);
            return chain;
        }

        private static void AssertSame(BeamChain host, BeamChain guest, string when)
        {
            Assert.AreEqual(host.SlotCount, guest.SlotCount);
            for (int i = 0; i < host.SlotCount; i++)
            {
                Assert.AreEqual(host.Slot(i), guest.Slot(i), $"{when}: material of slot {i}");
                Assert.AreEqual(host.SlotVolume(i), guest.SlotVolume(i), $"{when}: volume of slot {i}");
                Assert.AreEqual(host.MovedIn(i), guest.MovedIn(i), $"{when}: movement of slot {i}");
            }
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
            {
                Assert.AreEqual(host.Hopper.AmountOf((MaterialId)m), guest.Hopper.AmountOf((MaterialId)m), when);
                Assert.AreEqual(host.Lane.AmountOf((MaterialId)m), guest.Lane.AmountOf((MaterialId)m), when);
            }
            Assert.AreEqual(host.Blocked, guest.Blocked, when);
            // Only packets on the move show the progress of the step; a resting chain sends nothing.
            for (int i = 0; i < host.SlotCount; i++)
                if (host.MovedIn(i)) { Assert.AreEqual(host.StepProgress, guest.StepProgress, .01f, when); break; }
        }

        [Test]
        public void AGuestHasExactlyTheContentOfTheHostAfterEveryUpdate()
        {
            var random = new Random(4711);
            var host = new[] { Chain(5, BeamTiers.MkI), Chain(12, BeamTiers.MkIII), Chain(1, BeamTiers.MkII) };
            var guest = new[] { Chain(5, BeamTiers.MkI), Chain(12, BeamTiers.MkIII), Chain(1, BeamTiers.MkII) };
            var hostLoops = new[] { new HarvestInventory(64 * Unit) };
            var guestLoops = new[] { new HarvestInventory(64 * Unit) };
            var writer = new BeamContentWriter();
            writer.Reset(host, hostLoops);
            var sink = new Drain();
            for (int tick = 0; tick < 2000; tick++)
            {
                foreach (var chain in host)
                {
                    if (random.Next(4) == 0) chain.Hopper.TryAdd((MaterialId)random.Next(1, 8), random.Next(1, 3_000_000));
                    chain.Advance(.1f, sink);
                }
                if (random.Next(100) == 0) sink.Open = !sink.Open;
                if (random.Next(10) == 0) hostLoops[0].TryAdd(MaterialId.Stone, random.Next(1, 500_000));
                string text = writer.Write(host, hostLoops);
                foreach (var chain in guest) chain.Coast(.1f);
                if (text != null) BeamContentWriter.Read(text, guest, guestLoops);
                for (int c = 0; c < host.Length; c++) AssertSame(host[c], guest[c], $"tick {tick}, chain {c}");
                Assert.AreEqual(hostLoops[0].AmountOf(MaterialId.Stone), guestLoops[0].AmountOf(MaterialId.Stone));
            }
        }

        [Test]
        public void NothingIsSentWhileNothingHappensAndSteadyFlowIsShort()
        {
            var chain = Chain(16, BeamTiers.MkI);
            var network = new[] { chain };
            var none = Array.Empty<HarvestInventory>();
            var writer = new BeamContentWriter();
            writer.Reset(network, none);
            chain.Advance(.5f, null);
            Assert.IsNull(writer.Write(network, none), "an empty beam has nothing to tell");
            var sink = new Drain();
            for (int step = 0; step < 80; step++)
            {
                chain.Hopper.TryAdd(MaterialId.Stone, chain.Hopper.Free);
                chain.Advance(.5f, sink);
                writer.Write(network, none);
            }
            chain.Hopper.TryAdd(MaterialId.Stone, chain.Hopper.Free);
            chain.Advance(.5f, sink);
            string text = writer.Write(network, none);
            Assert.IsNotNull(text, "the packets moved on");
            Assert.LessOrEqual(Convert.FromBase64String(text).Length, 8, "a steady beam is told in a few bytes");
            Assert.IsNull(writer.Write(network, none), "told once");
        }

        [Test]
        public void BrokenContentIsRefused()
        {
            var chain = Chain(2, BeamTiers.MkI);
            var network = new[] { chain };
            var none = Array.Empty<HarvestInventory>();
            var writer = new BeamContentWriter();
            writer.Reset(network, none);
            chain.Hopper.TryAdd(MaterialId.Stone, Unit * 3 / 2);
            chain.Advance(.5f, null);
            byte[] good = Convert.FromBase64String(writer.Write(network, none));
            void Refused(byte[] data, string why) => Assert.Throws<InvalidDataException>(
                () => BeamContentWriter.Read(Convert.ToBase64String(data), new[] { Chain(2, BeamTiers.MkI) }, none), why);

            BeamContentWriter.Read(Convert.ToBase64String(good), new[] { Chain(2, BeamTiers.MkI) }, none);
            Assert.Throws<InvalidDataException>(() => BeamContentWriter.Read("kein Base64!", network, none));
            Refused(new byte[0], "empty");
            for (int length = 1; length < good.Length; length++) Refused(good.Take(length).ToArray(), $"cut after {length}");
            var longer = new List<byte>(good) { 0 };
            Refused(longer.ToArray(), "something behind the end");
            var elsewhere = (byte[])good.Clone();
            elsewhere[1] = 7;
            Refused(elsewhere, "a chain that does not exist");
            // Any single broken byte is either refused or leaves a valid chain; it never crashes with anything else.
            for (int at = 0; at < good.Length; at++)
                for (int value = 0; value < 256; value++)
                {
                    var bent = (byte[])good.Clone();
                    bent[at] = (byte)value;
                    try { BeamContentWriter.Read(Convert.ToBase64String(bent), new[] { Chain(2, BeamTiers.MkI) }, none); }
                    catch (InvalidDataException) { }
                }
        }

        [Test]
        public void AGuestsPacketsGlideOnButNeverBeyondTheStep()
        {
            var chain = Chain(1, BeamTiers.MkI);
            for (int i = 0; i < 100; i++) chain.Coast(.1f);
            Assert.Less(chain.StepProgress, 1);
            Assert.AreEqual(0, chain.Steps, "a guest never simulates");
        }
    }
}
