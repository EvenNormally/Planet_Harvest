using System.Collections.Generic;
using System.IO;
using System.Text;
using NUnit.Framework;
using PlanetHarvest.Net;

namespace PlanetHarvest.Tests
{
    /// <summary>Steam message parts: split under Steam's 512 KB limit, joined in order, volume limit like TCP (B-03).</summary>
    public class FrameFragmentsTests
    {
        [Test]
        public void AFrameOfSeveralMegabytesArrivesWholeFromPartsUnderTheSteamLimit()
        {
            var text = new StringBuilder();
            for (int i = 0; text.Length < 3 * 1024 * 1024; i++) text.Append("{\"chunk\":").Append(i).Append(",\"ä\":\"ö\"}");
            string frame = text.ToString();
            var parts = new Queue<byte[]>();
            FrameFragments.Split(frame, parts);
            Assert.Greater(parts.Count, 10);
            var assembler = new FrameFragments.Assembler();
            string joined = null;
            int index = 0, total = parts.Count;
            while (parts.Count > 0)
            {
                byte[] part = parts.Dequeue();
                Assert.LessOrEqual(part.Length, 512 * 1024, "Steam sends at most 512 KB per message");
                bool done = assembler.Add(part, part.Length, out string json);
                Assert.AreEqual(++index == total, done, "only the last part completes the frame");
                if (done) joined = json;
            }
            Assert.AreEqual(frame, joined);
            Assert.AreEqual(0, assembler.Pending);
        }

        [Test]
        public void SmallFramesStayOnePartAndFollowEachOtherInOrder()
        {
            var outbox = new FrameFragments.Outbox();
            outbox.Enqueue("{\"kind\":\"hello\"}");
            outbox.Enqueue("{\"kind\":\"update\"}");
            Assert.AreEqual(2, outbox.Count);
            var assembler = new FrameFragments.Assembler();
            var frames = new List<string>();
            while (outbox.Count > 0)
            {
                byte[] part = outbox.Peek();
                if (assembler.Add(part, part.Length, out string json)) frames.Add(json);
                outbox.Dequeue();
            }
            CollectionAssert.AreEqual(new[] { "{\"kind\":\"hello\"}", "{\"kind\":\"update\"}" }, frames);
            Assert.AreEqual(0, outbox.QueuedBytes);
        }

        [Test]
        public void BrokenPartsAreRefused()
        {
            var assembler = new FrameFragments.Assembler();
            Assert.Throws<InvalidDataException>(() => assembler.Add(new byte[] { 7, 65 }, 2, out _), "unknown marker");
            Assert.Throws<InvalidDataException>(() => assembler.Add(new byte[] { FrameFragments.Last }, 1, out _), "empty part");
            Assert.Throws<InvalidDataException>(() => assembler.Add(new byte[FrameFragments.MaxPart + 1], FrameFragments.MaxPart + 1, out _));
        }

        [Test]
        public void AnOverloadedLinkFailsInsteadOfGrowingWithoutLimit()
        {
            var outbox = new FrameFragments.Outbox();
            string frame = new string('x', 8 * 1024 * 1024);
            Assert.Throws<IOException>(() =>
            {
                for (int i = 0; i < 100; i++) outbox.Enqueue(frame);
            });
            Assert.LessOrEqual(outbox.QueuedBytes, FrameFragments.MaxQueuedBytes);
            Assert.AreEqual(1, SteamService.LaunchLobby(new[] { "game.exe", "+connect_lobby", "1" }), "Steam launch argument");
            Assert.AreEqual(0, SteamService.LaunchLobby(new[] { "game.exe", "-harvestHost" }));
        }
    }
}
