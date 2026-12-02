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
    }
}
