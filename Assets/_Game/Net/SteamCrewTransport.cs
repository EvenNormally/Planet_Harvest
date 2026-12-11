#if UNITY_STANDALONE_WIN || UNITY_STANDALONE_LINUX || UNITY_STANDALONE_OSX
#define PH_STEAM
#endif
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
#if PH_STEAM
using System.Runtime.InteropServices;
using Steamworks;
#endif

namespace PlanetHarvest.Net
{
    /// <summary>
    /// Crew transport over Steam networking sockets (P2P with Valve's relay as fallback, no own server). The host
    /// opens a P2P listen socket; guests connect to the lobby owner's SteamID. Messages are reliable and ordered;
    /// frames larger than Steam's 512 KB limit go out in parts (<see cref="FrameFragments"/>), with the same volume
    /// limit as a TCP link (B-03). A full Steam send buffer is back pressure: the part waits for the next tick.
    /// Like <see cref="TcpCrewTransport"/>, host links fail one by one while guest errors reach the caller of
    /// <see cref="Tick"/>.
    /// </summary>
    public sealed class SteamCrewTransport : ICrewTransport
    {
        public const int VirtualPort = 0;
        /// <summary>Opening a link through Steam can take a while (route finding, relay).</summary>
        public const float JoinSeconds = 20;
        private const int SendBufferBytes = 8 * 1024 * 1024;
        private const int ReceiveBatch = 64;

        private sealed class Link
        {
            public int Peer;
            public ulong Remote;
            public bool Open;
            public readonly FrameFragments.Outbox Outbox = new FrameFragments.Outbox();
            public readonly FrameFragments.Assembler Inbox = new FrameFragments.Assembler();
#if PH_STEAM
            public HSteamNetConnection Connection;
#endif
        }

        private readonly List<Link> links = new List<Link>(TcpCrewTransport.MaxGuests);
        private readonly List<Link> ticking = new List<Link>(TcpCrewTransport.MaxGuests);
        private Link hostLink;
        private bool hosting, joining;
        private float joinDeadline;
        private int nextPeer = 1;
        private long sent, received;

        public bool Hosting => hosting;
        public bool Joined => hostLink != null && hostLink.Open;
        public bool Busy => joining;
        public int PeerCount
        {
            get
            {
                if (hostLink != null) return hostLink.Open ? 1 : 0;
                int open = 0;
                foreach (var link in links) if (link.Open) open++;
                return open;
            }
        }
        public long BytesSent => sent;
        public long BytesReceived => received;

        public event Action<int> PeerOpened;
        public event Action<int> PeerClosed;
        public event Action<int, string> Received;

#if PH_STEAM
        private HSteamListenSocket listen = HSteamListenSocket.Invalid;
        private Callback<SteamNetConnectionStatusChangedCallback_t> statusChanged;
        private readonly Queue<SteamNetConnectionStatusChangedCallback_t> changes = new Queue<SteamNetConnectionStatusChangedCallback_t>();
        private readonly IntPtr[] messages = new IntPtr[ReceiveBatch];
        private readonly byte[] scratch = new byte[FrameFragments.MaxPart];
        private IntPtr sendBuffer;

        private static SteamNetworkingConfigValue_t[] Options() => new[]
        {
            new SteamNetworkingConfigValue_t
            {
                m_eValue = ESteamNetworkingConfigValue.k_ESteamNetworkingConfig_SendBufferSize,
                m_eDataType = ESteamNetworkingConfigDataType.k_ESteamNetworkingConfig_Int32,
                m_val = new SteamNetworkingConfigValue_t.OptionValue { m_int32 = SendBufferBytes }
            }
        };

        private void Begin()
        {
            if (!SteamService.Ready) throw new IOException("Steam läuft nicht.");
            Dispose();
            // Callbacks arrive inside SteamAPI.RunCallbacks; they are queued and handled in Tick.
            statusChanged = Callback<SteamNetConnectionStatusChangedCallback_t>.Create(change => changes.Enqueue(change));
            sendBuffer = Marshal.AllocHGlobal(FrameFragments.MaxPart);
        }

        public void Host()
        {
            Begin();
            var options = Options();
            listen = SteamNetworkingSockets.CreateListenSocketP2P(VirtualPort, options.Length, options);
            if (listen == HSteamListenSocket.Invalid) throw new IOException("Steam-Host konnte nicht starten.");
            hosting = true;
        }

        /// <summary>Connects to the host's SteamID (the lobby owner).</summary>
        public void Join(ulong host, float now)
        {
            Begin();
            var identity = new SteamNetworkingIdentity();
            identity.SetSteamID(new CSteamID(host));
            var options = Options();
            var connection = SteamNetworkingSockets.ConnectP2P(ref identity, VirtualPort, options.Length, options);
            if (connection == HSteamNetConnection.Invalid) throw new IOException("Steam-Verbindung fehlgeschlagen.");
            hostLink = new Link { Peer = CrewPeers.HostPeer, Remote = host, Connection = connection };
            joining = true;
            joinDeadline = now + JoinSeconds;
        }

        public void Tick(float now)
        {
            while (changes.Count > 0) OnStatus(changes.Dequeue());
            if (hostLink != null)
            {
                if (joining && now > joinDeadline)
                {
                    Close(hostLink.Connection, "join timeout");
                    hostLink = null;
                    joining = false;
                    throw new IOException("Zeitüberschreitung beim Beitritt.");
                }
                // Guest: errors (broken link, bad data) go to the caller, which shows them and returns to solo.
                if (hostLink.Open) Pump(hostLink);
                return;
            }
            ticking.Clear();
            ticking.AddRange(links);
            foreach (var link in ticking)
            {
                if (!link.Open) continue;
                try { Pump(link); }
                catch (Exception e)
                {
                    Debug.LogWarning($"[Crew] Steam guest {link.Peer} dropped: {e.Message}");
                    DropPeer(link.Peer);
                }
            }
        }

        private void OnStatus(SteamNetConnectionStatusChangedCallback_t change)
        {
            var connection = change.m_hConn;
            var state = change.m_info.m_eState;
            if (hosting && state == ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_Connecting
                        && change.m_info.m_hListenSocket == listen)
            {
                if (links.Count >= TcpCrewTransport.MaxGuests)
                {
                    Close(connection, "crew full");
                    return;
                }
                if (SteamNetworkingSockets.AcceptConnection(connection) != EResult.k_EResultOK)
                {
                    Close(connection, "accept failed");
                    return;
                }
                links.Add(new Link { Peer = nextPeer++, Remote = change.m_info.m_identityRemote.GetSteamID64(), Connection = connection });
                return;
            }
            var link = Find(connection);
            if (link == null) return;
            if (state == ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_Connected && !link.Open)
            {
                link.Open = true;
                if (link == hostLink) joining = false;
                PeerOpened?.Invoke(link.Peer);
                return;
            }
            if (state == ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_ClosedByPeer
                || state == ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_ProblemDetectedLocally)
            {
                string reason = change.m_info.m_szEndDebug;
                Debug.Log($"[Crew] Steam link {link.Peer} closed: {state} {reason}");
                bool wasOpen = link.Open;
                Forget(link);
                if (link == hostLink && !wasOpen)
                    throw new IOException("Steam-Verbindung fehlgeschlagen: " + (string.IsNullOrEmpty(reason) ? state.ToString() : reason));
                if (wasOpen) PeerClosed?.Invoke(link.Peer);
            }
        }

        private Link Find(HSteamNetConnection connection)
        {
            if (hostLink != null && hostLink.Connection == connection) return hostLink;
            foreach (var link in links) if (link.Connection == connection) return link;
            return null;
        }

        /// <summary>Closes the connection and removes the link without raising events.</summary>
        private void Forget(Link link)
        {
            Close(link.Connection, null);
            link.Open = false;
            link.Outbox.Clear();
            link.Inbox.Clear();
            if (link == hostLink)
            {
                hostLink = null;
                joining = false;
            }
            else links.Remove(link);
        }

        private static void Close(HSteamNetConnection connection, string reason) =>
            SteamNetworkingSockets.CloseConnection(connection, 0, reason, false);

        /// <summary>Reads waiting parts (raising <see cref="Received"/> per whole frame), then sends queued parts.</summary>
        private void Pump(Link link)
        {
            for (int round = 0; round < 4 && link.Open; round++)
            {
                int count = SteamNetworkingSockets.ReceiveMessagesOnConnection(link.Connection, messages, ReceiveBatch);
                if (count <= 0) break;
                for (int i = 0; i < count; i++)
                {
                    try
                    {
                        var message = SteamNetworkingMessage_t.FromIntPtr(messages[i]);
                        int size = message.m_cbSize;
                        if (size > 0 && size <= scratch.Length) Marshal.Copy(message.m_pData, scratch, 0, size);
                        SteamNetworkingMessage_t.Release(messages[i]);
                        messages[i] = IntPtr.Zero;
                        if (!link.Open) continue;
                        received += size;
                        if (size > scratch.Length) throw new InvalidDataException("Ungültiges Crew-Paket.");
                        if (link.Inbox.Add(scratch, size, out string json)) Received?.Invoke(link.Peer, json);
                    }
                    catch
                    {
                        // Release the rest of the batch before failing.
                        for (int j = i; j < count; j++)
                            if (messages[j] != IntPtr.Zero) SteamNetworkingMessage_t.Release(messages[j]);
                        Array.Clear(messages, 0, count);
                        throw;
                    }
                }
            }
            while (link.Open && link.Outbox.Count > 0)
            {
                byte[] part = link.Outbox.Peek();
                Marshal.Copy(part, 0, sendBuffer, part.Length);
                var result = SteamNetworkingSockets.SendMessageToConnection(link.Connection, sendBuffer, (uint)part.Length,
                    Constants.k_nSteamNetworkingSend_Reliable, out _);
                if (result == EResult.k_EResultLimitExceeded) break;
                if (result != EResult.k_EResultOK) throw new IOException("Steam-Senden fehlgeschlagen: " + result);
                link.Outbox.Dequeue();
            }
        }

        public void Send(int peer, string json)
        {
            var link = OpenLink(peer);
            if (link != null) sent += link.Outbox.Enqueue(json);
        }

        public void Broadcast(string json)
        {
            if (hostLink != null)
            {
                Send(CrewPeers.HostPeer, json);
                return;
            }
            foreach (var link in links)
                if (link.Open) sent += link.Outbox.Enqueue(json);
        }

        private Link OpenLink(int peer)
        {
            if (hostLink != null) return peer == CrewPeers.HostPeer && hostLink.Open ? hostLink : null;
            foreach (var link in links) if (link.Peer == peer && link.Open) return link;
            return null;
        }

        public void DropPeer(int peer)
        {
            Link link = null;
            if (hostLink != null) { if (peer == CrewPeers.HostPeer) link = hostLink; }
            else foreach (var candidate in links) if (candidate.Peer == peer) { link = candidate; break; }
            if (link == null) return;
            bool wasOpen = link.Open;
            Forget(link);
            if (wasOpen) PeerClosed?.Invoke(peer);
        }

        public string RemoteIdOf(int peer)
        {
            if (hostLink != null) return peer == CrewPeers.HostPeer ? hostLink.Remote.ToString() : null;
            foreach (var link in links) if (link.Peer == peer) return link.Remote.ToString();
            return null;
        }

        public void Dispose()
        {
            // A local copy: a PeerClosed handler may dispose this transport again.
            var closing = new List<Link>(links);
            if (hostLink != null) closing.Add(hostLink);
            foreach (var link in closing)
            {
                bool wasOpen = link.Open;
                if (SteamService.Ready) Forget(link);
                else
                {
                    link.Open = false;
                    links.Remove(link);
                    if (link == hostLink) hostLink = null;
                }
                if (wasOpen) PeerClosed?.Invoke(link.Peer);
            }
            links.Clear();
            hostLink = null;
            joining = false;
            if (listen != HSteamListenSocket.Invalid && SteamService.Ready) SteamNetworkingSockets.CloseListenSocket(listen);
            listen = HSteamListenSocket.Invalid;
            hosting = false;
            statusChanged?.Dispose();
            statusChanged = null;
            changes.Clear();
            if (sendBuffer != IntPtr.Zero) Marshal.FreeHGlobal(sendBuffer);
            sendBuffer = IntPtr.Zero;
        }
#else
        public void Host() => throw new IOException("Steam läuft nicht.");
        public void Join(ulong host, float now) => throw new IOException("Steam läuft nicht.");
        public void Tick(float now) { }
        public void Send(int peer, string json) { }
        public void Broadcast(string json) { }
        public void DropPeer(int peer) { }
        public string RemoteIdOf(int peer) => null;
        public void Dispose() { hosting = joining = false; hostLink = null; links.Clear(); }
        private void Unused()
        {
            PeerOpened?.Invoke(0); PeerClosed?.Invoke(0); Received?.Invoke(0, null);
            sent = received = nextPeer = 0; joinDeadline = 0; ticking.Clear();
        }
#endif
    }
}
