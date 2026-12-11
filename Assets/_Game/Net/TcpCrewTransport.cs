using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using PlanetHarvest.Core;
using UnityEngine;

namespace PlanetHarvest.Net
{
    /// <summary>
    /// Crew transport over TCP (LAN, tests on 127.0.0.1). The host keeps the listener and up to
    /// <see cref="MaxGuests"/> links, each with the framing and back pressure of <see cref="CrewConnection"/> (B-03);
    /// further connections are closed at once. A failing guest link only drops that guest. The guest side keeps one
    /// link to the host (peer <see cref="CrewPeers.HostPeer"/>); its errors reach the caller of <see cref="Tick"/>.
    /// </summary>
    public sealed class TcpCrewTransport : ICrewTransport
    {
        /// <summary>Guests one host accepts (crew of four with the host).</summary>
        public const int MaxGuests = 3;

        private TcpListener listener;
        private CrewConnection joinLink;
        private readonly List<(int peer, CrewConnection link)> links = new List<(int, CrewConnection)>(MaxGuests);
        private readonly List<(int peer, CrewConnection link)> ticking = new List<(int, CrewConnection)>(MaxGuests);
        private int nextPeer = 1;
        private long sentClosed, receivedClosed;

        public bool Hosting => listener != null;
        public bool Joined => joinLink != null && joinLink.Connected;
        public bool Busy => joinLink != null && joinLink.Busy;
        public int PeerCount => Hosting ? links.Count : Joined ? 1 : 0;

        public long BytesSent
        {
            get
            {
                long sum = sentClosed + (joinLink?.BytesSent ?? 0);
                foreach (var (_, link) in links) sum += link.BytesSent;
                return sum;
            }
        }

        public long BytesReceived
        {
            get
            {
                long sum = receivedClosed + (joinLink?.BytesReceived ?? 0);
                foreach (var (_, link) in links) sum += link.BytesReceived;
                return sum;
            }
        }

        public event Action<int> PeerOpened;
        public event Action<int> PeerClosed;
        public event Action<int, string> Received;

        public void Host(int port)
        {
            Dispose();
            var server = new TcpListener(IPAddress.Any, port);
            server.Start(MaxGuests);
            SocketHandles.KeepPrivate(server.Server);
            listener = server;
            Debug.Log($"[Crew] TCP host listens on port {port}");
        }

        public void Join(string address, int port, float now)
        {
            Dispose();
            joinLink = NewLink(CrewPeers.HostPeer, false);
            joinLink.Join(address, port, now);
        }

        private CrewConnection NewLink(int peer, bool listed)
        {
            var link = new CrewConnection();
            link.Opened += () => PeerOpened?.Invoke(peer);
            link.Received += json => Received?.Invoke(peer, json);
            link.Closed += () =>
            {
                if (listed && Remove(peer))
                {
                    sentClosed += link.BytesSent;
                    receivedClosed += link.BytesReceived;
                }
                PeerClosed?.Invoke(peer);
            };
            return link;
        }

        private bool Remove(int peer)
        {
            for (int i = 0; i < links.Count; i++)
                if (links[i].peer == peer) { links.RemoveAt(i); return true; }
            return false;
        }

        public void Tick(float now)
        {
            while (listener != null && listener.Pending())
            {
                var candidate = listener.AcceptTcpClient();
                if (links.Count >= MaxGuests) { candidate.Close(); continue; }
                int peer = nextPeer++;
                var link = NewLink(peer, true);
                links.Add((peer, link));
                try { link.Adopt(candidate); }
                catch (Exception e)
                {
                    Debug.LogWarning($"[Crew] TCP guest {peer} could not open: {e.Message}");
                    link.DropPeer();
                }
            }
            if (joinLink != null)
            {
                // Guest: errors (timeout, broken stream) go to the caller, which shows them and returns to solo.
                joinLink.Tick(now);
                return;
            }
            // Host: a copy, since events of one link may drop another.
            ticking.Clear();
            ticking.AddRange(links);
            foreach (var (peer, link) in ticking)
            {
                if (!link.Connected) continue;
                try { link.Tick(now); }
                catch (Exception e)
                {
                    Debug.LogWarning($"[Crew] TCP guest {peer} dropped: {e.Message}");
                    link.DropPeer();
                }
            }
        }

        public void Send(int peer, string json)
        {
            if (joinLink != null)
            {
                if (peer == CrewPeers.HostPeer) joinLink.Send(json);
                return;
            }
            foreach (var (id, link) in links)
                if (id == peer) { link.Send(json); return; }
        }

        public void Broadcast(string json)
        {
            if (joinLink != null) { joinLink.Send(json); return; }
            foreach (var (_, link) in links) link.Send(json);
        }

        public void DropPeer(int peer)
        {
            if (joinLink != null)
            {
                if (peer == CrewPeers.HostPeer) joinLink.DropPeer();
                return;
            }
            foreach (var (id, link) in links)
                if (id == peer) { link.DropPeer(); return; }
        }

        /// <summary>TCP knows no player identity; the hello's id stands.</summary>
        public string RemoteIdOf(int peer) => null;

        public void Dispose()
        {
            if (listener != null)
            {
                listener.Stop();
                Debug.Log($"[Crew] TCP host closed ({links.Count} links)");
            }
            listener = null;
            // A local copy: a PeerClosed handler may dispose this transport again.
            var closing = links.ToArray();
            links.Clear();
            foreach (var (_, link) in closing)
            {
                link.Dispose();
                sentClosed += link.BytesSent;
                receivedClosed += link.BytesReceived;
            }
            var guest = joinLink;
            joinLink = null;
            if (guest == null) return;
            guest.Dispose();
            sentClosed += guest.BytesSent;
            receivedClosed += guest.BytesReceived;
        }
    }
}
