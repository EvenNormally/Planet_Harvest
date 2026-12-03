using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using NUnit.Framework;
using PlanetHarvest.Core;

namespace PlanetHarvest.Tests
{
    /// <summary>B-03: a join snapshot of a heavily mined world is hundreds of packets; none may be refused or reordered.</summary>
    public class CrewConnectionTests
    {
        private const int Port = 24799;

        [Test]
        public void HundredsOfQueuedPacketsArriveCompleteAndInOrder()
        {
            using var host = new CrewConnection();
            using var guest = new CrewConnection();
            var received = new List<string>();
            guest.Received += json => received.Add(json);
            host.Host(Port);
            var clock = Stopwatch.StartNew();
            float Now() => (float)clock.Elapsed.TotalSeconds;
            guest.Join("127.0.0.1", Port, Now());
            while (!(host.Connected && guest.Connected) && clock.Elapsed.TotalSeconds < 10)
            {
                host.Tick(Now());
                guest.Tick(Now());
                Thread.Sleep(1);
            }
            Assert.IsTrue(host.Connected && guest.Connected, "loopback pair");
            // 600 terrain-sized packets in one frame, as the join snapshot sends them (the old limit was 128 waiting).
            const int Packets = 600;
            string payload = new string('x', 16 * 1024);
            Assert.DoesNotThrow(() => { for (int i = 0; i < Packets; i++) host.Send("{\"n\":" + i + ",\"p\":\"" + payload + "\"}"); });
            while (received.Count < Packets && clock.Elapsed.TotalSeconds < 30)
            {
                host.Tick(Now());
                // The guest's main thread is slow: one tick per two host ticks, so the reader has to wait (back pressure).
                if (clock.ElapsedMilliseconds % 2 == 0) guest.Tick(Now());
                Thread.Sleep(1);
            }
            Assert.AreEqual(Packets, received.Count, "every packet arrives");
            for (int i = 0; i < Packets; i++) StringAssert.StartsWith("{\"n\":" + i + ",", received[i], "in order");
            Assert.IsTrue(guest.Connected, "the guest is still connected");
        }

        [Test]
        public void HelloAcceptsOnlyTheSameVersionAndWorld()
        {
            int v = ExpeditionSnapshot.CurrentVersion;
            Assert.AreEqual(HelloVerdict.Accepted, ExpeditionCrew.CheckHello("hello", "welt", v, "welt", v));
            Assert.AreEqual(HelloVerdict.OtherVersion, ExpeditionCrew.CheckHello("hello", "welt", v - 1, "welt", v), "older build");
            Assert.AreEqual(HelloVerdict.OtherVersion, ExpeditionCrew.CheckHello("hello", "welt", 0, "welt", v), "build without version field");
            Assert.AreEqual(HelloVerdict.OtherVersion, ExpeditionCrew.CheckHello("hello", "andere", v + 1, "welt", v),
                "the version is checked before the world, so the guest gets the clear message");
            Assert.AreEqual(HelloVerdict.OtherWorld, ExpeditionCrew.CheckHello("hello", "andere", v, "welt", v));
            Assert.AreEqual(HelloVerdict.NotHello, ExpeditionCrew.CheckHello("pose", "welt", v, "welt", v));
        }

        [Test]
        public void VersionMismatchTextNamesBothVersions()
        {
            var previous = UI.Localization.Language;
            try
            {
                UI.Localization.Language = GameLanguage.German;
                StringAssert.Contains("Host v17, Gast v16", UI.Localization.Format("crew.versionMismatch", 17, 16));
                UI.Localization.Language = GameLanguage.English;
                StringAssert.Contains("host v17, guest v16", UI.Localization.Format("crew.versionMismatch", 17, 16));
            }
            finally { UI.Localization.Language = previous; }
        }
    }
}
