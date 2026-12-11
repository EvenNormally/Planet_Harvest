using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using NUnit.Framework;
using PlanetHarvest.Net;

namespace PlanetHarvest.Tests
{
    /// <summary>The TCP crew transport hosts up to three guests on one port; a fourth is turned away.</summary>
    public class TcpCrewTransportTests
    {
        private const int Port = 24798;

        [Test]
        public void HostServesThreeLoopbackGuestsAndRefusesAFourth()
        {
            using var host = new TcpCrewTransport();
            var guests = new List<TcpCrewTransport>();
            var opened = new List<int>();
            var fromGuests = new Dictionary<int, string>();
            var toGuests = new List<string>[4];
            host.PeerOpened += peer => opened.Add(peer);
            host.Received += (peer, json) => fromGuests[peer] = json;
            var clock = Stopwatch.StartNew();
            float Now() => (float)clock.Elapsed.TotalSeconds;
            try
            {
                host.Host(Port);
                for (int i = 0; i < 4; i++)
                {
                    var guest = new TcpCrewTransport();
                    var inbox = toGuests[i] = new List<string>();
                    int index = i;
                    guest.Received += (peer, json) => { Assert.AreEqual(CrewPeers.HostPeer, peer); inbox.Add(json); };
                    guest.PeerOpened += _ => guest.Send(CrewPeers.HostPeer, "{\"guest\":" + index + "}");
                    guests.Add(guest);
                    guest.Join("127.0.0.1", Port, Now());
                    // One after the other, so the first three are the ones that stay.
                    while (opened.Count < System.Math.Min(i + 1, TcpCrewTransport.MaxGuests) && clock.Elapsed.TotalSeconds < 10) Pump(host, guests, Now());
                }
                for (int i = 0; i < 50; i++) Pump(host, guests, Now());
                Assert.AreEqual(TcpCrewTransport.MaxGuests, host.PeerCount, "three guests stay connected");
                Assert.AreEqual(3, opened.Count);
                Assert.AreEqual(3, fromGuests.Count, "every kept guest reached the host");
                host.Broadcast("{\"all\":1}");
                host.Send(opened[1], "{\"one\":1}");
                for (int i = 0; i < 100 && (toGuests[0].Count < 1 || toGuests[1].Count < 2 || toGuests[2].Count < 1); i++) Pump(host, guests, Now());
                CollectionAssert.AreEqual(new[] { "{\"all\":1}" }, toGuests[0]);
                CollectionAssert.AreEqual(new[] { "{\"all\":1}", "{\"one\":1}" }, toGuests[1]);
                CollectionAssert.AreEqual(new[] { "{\"all\":1}" }, toGuests[2]);
                Assert.IsFalse(guests[3].Joined && toGuests[3].Count > 0, "the fourth guest gets nothing");

                // A guest leaves: its seat frees up, the others stay.
                guests[0].Dispose();
                for (int i = 0; i < 200 && host.PeerCount > 2; i++) Pump(host, guests, Now());
                Assert.AreEqual(2, host.PeerCount);
            }
            finally
            {
                foreach (var guest in guests) guest.Dispose();
            }
        }

        private static void Pump(TcpCrewTransport host, List<TcpCrewTransport> guests, float now)
        {
            host.Tick(now);
            foreach (var guest in guests)
            {
                try { guest.Tick(now); }
                catch (System.Exception) { guest.Dispose(); } // the refused fourth guest sees its link close
            }
            Thread.Sleep(2);
        }
    }
}
