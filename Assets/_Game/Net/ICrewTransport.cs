using System;

namespace PlanetHarvest.Net
{
    /// <summary>
    /// Message transport of a crew session (host-authoritative, no dedicated server). The host sees one peer per
    /// connected guest (ids from 1 up); a guest sees exactly one peer, the host, with id <see cref="HostPeer"/>.
    /// Messages are whole JSON frames, delivered reliably and in order per peer. Implementations: TCP (LAN, tests) and
    /// Steam P2P.
    /// </summary>
    public interface ICrewTransport : IDisposable
    {
        /// <summary>This side accepts guests.</summary>
        bool Hosting { get; }
        /// <summary>This side is a guest with an open link to the host.</summary>
        bool Joined { get; }
        /// <summary>A guest link is still being opened.</summary>
        bool Busy { get; }
        /// <summary>Open links: connected guests on the host, 0 or 1 on a guest.</summary>
        int PeerCount { get; }
        /// <summary>Diagnostics: framed bytes queued for sending and bytes read over the whole session.</summary>
        long BytesSent { get; }
        long BytesReceived { get; }

        event Action<int> PeerOpened;
        event Action<int> PeerClosed;
        event Action<int, string> Received;

        /// <summary>Pumps connects, reads and writes; raises the events on the calling (main) thread.</summary>
        void Tick(float now);
        void Send(int peer, string json);
        /// <summary>Sends the same frame to every open peer.</summary>
        void Broadcast(string json);
        void DropPeer(int peer);
        /// <summary>
        /// The identity the transport itself vouches for (Steam: the SteamID of the remote end), or null when it has
        /// none (TCP). The host prefers it over the id a guest claims in its hello.
        /// </summary>
        string RemoteIdOf(int peer);
    }

    public static class CrewPeers
    {
        /// <summary>Peer id of the host as seen from a guest.</summary>
        public const int HostPeer = 0;
    }
}
