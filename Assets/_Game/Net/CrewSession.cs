using System;
using System.Collections.Generic;
using PlanetHarvest.Core;
using PlanetHarvest.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PlanetHarvest.Net
{
    /// <summary>Lobby room traffic (pose, roster, start, refusal); the crew packets ignore every "lobby_" kind.</summary>
    [Serializable]
    public sealed class LobbyPacket
    {
        public string kind, id, name;
        public int version, self;
        public bool load;
        public Vector3 position;
        public Quaternion rotation;
        public LobbyPlayer[] players;
        /// <summary>Pose: the sender's feet have no ground (jump, fall).</summary>
        public bool airborne;
        /// <summary>Pose: the sender's character look (Characters.CharacterLook), only every <c>LobbyRoom.LookInterval</c>.</summary>
        public string look;
        /// <summary>Pose: emote flags of the sender (<c>Fun.LobbyEmotes.Act</c>: gesture, its counter, held emote). Display only.</summary>
        public int act;
    }

    [Serializable]
    public sealed class LobbyPlayer
    {
        public int peer;
        public string id, name;
        public Vector3 position;
        public Quaternion rotation;
        /// <summary>The feet have no ground (<see cref="LobbyPacket.airborne"/>).</summary>
        public bool airborne;
        /// <summary>Character look, only in every <c>LobbyRoom.LookInterval</c>-th roster; empty = unchanged.</summary>
        public string look;
        /// <summary>Emote flags (<see cref="LobbyPacket.act"/>).</summary>
        public int act;
    }

    /// <summary>
    /// A multiplayer session across scenes: it owns the transport (Steam P2P or TCP) and the Steam lobby from the
    /// title screen through the lobby room into the planet scene, where <see cref="ExpeditionCrew"/> adopts the
    /// transport. Phases: connecting, lobby room (this class ticks the transport), loading (nobody ticks: messages wait
    /// in the transport), game (the crew ticks). Failures end the session and return to the title with a notice.
    /// Accepted Steam invites start a join from anywhere, after an autosave of a running game.
    /// </summary>
    public static class CrewSession
    {
        public const string LobbyScene = "PlanetHarvest_Lobby";
        public const string PoseKind = "lobby_pose", RosterKind = "lobby_roster", StartKind = "lobby_start", RejectKind = "lobby_reject";

        public enum Phase { None, Connecting, Lobby, Loading, Game }

        public static Phase Current { get; private set; }
        public static ICrewTransport Transport { get; private set; }
        /// <summary>The Steam lobby of this session; null on LAN (TCP).</summary>
        public static SteamLobby Lobby { get; private set; }
        public static bool Hosting { get; private set; }
        public static bool OverSteam => Lobby != null;
        /// <summary>The host's start choice: load the latest save instead of a new expedition.</summary>
        public static bool LoadSave { get; private set; }
        /// <summary>Open transport peers (guests on the host, the host on a guest).</summary>
        public static readonly List<int> OpenPeers = new List<int>(TcpCrewTransport.MaxGuests);

        /// <summary>Transport events while the lobby room runs.</summary>
        public static event Action<int> PeerOpened, PeerClosed;
        public static event Action<int, string> Received;

        private static string notice;
        private static bool ingameJoin;
        private static GameObject pump;

        /// <summary>Takes a message for the player (failure, closed lobby), null when there is none.</summary>
        public static string TakeNotice()
        {
            string text = notice;
            notice = null;
            return text;
        }

        /// <summary>Creates the per-frame pump once (transport ticks, Steam invites).</summary>
        public static void EnsurePump()
        {
            if (pump) return;
            pump = new GameObject("CrewSession") { hideFlags = HideFlags.HideInHierarchy };
            UnityEngine.Object.DontDestroyOnLoad(pump);
            pump.AddComponent<CrewSessionPump>();
        }

        // ---------------------------------------------------------------- start

        /// <summary>Title "Multiplayer": a friends-only Steam lobby with this player as host. False without Steam.</summary>
        public static bool HostSteam()
        {
            if (!SteamService.Start())
            {
                notice = Localization.Text("lobby.noSteam");
                return false;
            }
            End();
            EnsurePump();
            Hosting = true;
            Current = Phase.Connecting;
            Lobby = NewLobby();
            Lobby.Create();
            return true;
        }

        /// <summary>Joins a Steam lobby (accepted invite or +connect_lobby).</summary>
        public static void JoinSteam(ulong lobby)
        {
            if (!SteamService.Start())
            {
                Fail(Localization.Text("lobby.noSteam"));
                return;
            }
            End();
            EnsurePump();
            Hosting = false;
            Current = Phase.Connecting;
            Lobby = NewLobby();
            Lobby.Join(lobby);
        }

        /// <summary>LAN test path (-harvestLobbyHost): the same lobby room over TCP.</summary>
        public static void HostLan(int port)
        {
            End();
            EnsurePump();
            var tcp = new TcpCrewTransport();
            try { tcp.Host(port); }
            catch (Exception e)
            {
                tcp.Dispose();
                Fail(Localization.Format("crew.hostFailed", e.Message));
                return;
            }
            Use(tcp);
            Hosting = true;
            EnterLobbyRoom();
        }

        /// <summary>LAN test path (-harvestLobbyJoin address).</summary>
        public static void JoinLan(string address, int port)
        {
            End();
            EnsurePump();
            var tcp = new TcpCrewTransport();
            Use(tcp);
            Hosting = false;
            Current = Phase.Connecting;
            try { tcp.Join(address.Trim(), port, Time.unscaledTime); }
            catch (Exception e) { Fail(Localization.Format("crew.joinFailed", e.Message)); }
        }

        /// <summary>Boot arguments of the LAN lobby test path; true when one of them started a session.</summary>
        public static bool StartFromArguments(string[] args)
        {
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-harvestLobbyHost")
                {
                    HostLan(ExpeditionCrew.Port);
                    return true;
                }
                if (args[i] == "-harvestLobbyJoin" && i + 1 < args.Length)
                {
                    JoinLan(args[i + 1], ExpeditionCrew.Port);
                    return true;
                }
            }
            ulong lobby = SteamService.TakeInvite();
            if (lobby == 0) return false;
            JoinSteam(lobby);
            return true;
        }

        private static SteamLobby NewLobby()
        {
            var lobby = new SteamLobby();
            lobby.Entered += OnLobbyEntered;
            // The version mismatch arrives as finished text (both versions); other keys take the Steam result.
            lobby.Failed += (key, argument) => Fail(key == "crew.versionMismatch" ? argument
                : string.IsNullOrEmpty(argument) ? Localization.Text(key) : Localization.Format(key, argument));
            return lobby;
        }

        private static void OnLobbyEntered()
        {
            try
            {
                var steam = new SteamCrewTransport();
                Use(steam);
                if (Hosting)
                {
                    steam.Host();
                    EnterLobbyRoom();
                    return;
                }
                // A lobby already on the planet: straight into the game once the link is open (late join).
                ingameJoin = Lobby.State == SteamLobby.StateIngame;
                steam.Join(Lobby.OwnerId, Time.unscaledTime);
            }
            catch (Exception e) { Fail(Localization.Format(Hosting ? "crew.hostFailed" : "crew.joinFailed", e.Message)); }
        }

        private static void Use(ICrewTransport transport)
        {
            Transport = transport;
            OpenPeers.Clear();
            transport.PeerOpened += OnOpened;
            transport.PeerClosed += OnClosed;
            transport.Received += OnReceived;
        }

        private static void EnterLobbyRoom()
        {
            Current = Phase.Lobby;
            SceneManager.LoadScene(LobbyScene);
        }

        // ---------------------------------------------------------------- transport events

        private static void OnOpened(int peer)
        {
            if (!OpenPeers.Contains(peer)) OpenPeers.Add(peer);
            if (!Hosting && Current == Phase.Connecting)
            {
                if (ingameJoin) BeginLoading();
                else EnterLobbyRoom();
                return;
            }
            if (Current == Phase.Lobby) PeerOpened?.Invoke(peer);
        }

        private static void OnClosed(int peer)
        {
            OpenPeers.Remove(peer);
            if (Current == Phase.Game || Current == Phase.None) return;
            if (!Hosting)
            {
                Fail(Localization.Text("lobby.closed"));
                return;
            }
            if (Current == Phase.Lobby) PeerClosed?.Invoke(peer);
        }

        private static void OnReceived(int peer, string json)
        {
            if (Current != Phase.Lobby) return;
            if (!Hosting && json.IndexOf(StartKind, StringComparison.Ordinal) >= 0)
            {
                var packet = JsonUtility.FromJson<LobbyPacket>(json);
                if (packet != null && packet.kind == StartKind)
                {
                    BeginLoading();
                    return;
                }
            }
            Received?.Invoke(peer, json);
        }

        // ---------------------------------------------------------------- lobby room → planet

        /// <summary>Host at the console: everyone loads the planet; the host starts new or loads the latest save.</summary>
        public static void StartGame(bool loadSave)
        {
            if (!Hosting || Current != Phase.Lobby) return;
            LoadSave = loadSave;
            Transport.Broadcast(JsonUtility.ToJson(new LobbyPacket { kind = StartKind, load = loadSave }));
            // Pushes the start out before the scene load stops the ticks for a moment.
            try { Transport.Tick(Time.unscaledTime); }
            catch (Exception e) { Debug.LogWarning("[Crew] lobby start: " + e.Message); }
            Lobby?.SetState(SteamLobby.StateIngame);
            BeginLoading();
        }

        private static void BeginLoading()
        {
            Current = Phase.Loading;
            GameBoot.ShowTitle = false;
            SceneManager.LoadScene(GameBoot.PlanetScene);
        }

        /// <summary>The planet scene's crew takes the transport over (null when no session is loading).</summary>
        public static ICrewTransport Adopt()
        {
            if (Current != Phase.Loading || Transport == null) return null;
            Current = Phase.Game;
            return Transport;
        }

        // ---------------------------------------------------------------- per frame, end

        internal static void Tick()
        {
            if (SteamService.PendingInvite != 0 && Current != Phase.Connecting && Current != Phase.Loading) AcceptInvite();
            if (Transport == null || (Current != Phase.Connecting && Current != Phase.Lobby)) return;
            try { Transport.Tick(Time.unscaledTime); }
            catch (Exception e) { Fail(Localization.Format("crew.interrupted", e.Message)); }
        }

        private static void AcceptInvite()
        {
            ulong lobby = SteamService.TakeInvite();
            if (lobby == 0 || (Lobby != null && Lobby.Id == lobby)) return;
            // A running game is saved first; a crew session of the planet scene ends there (the crew owns its link).
            var crew = UnityEngine.Object.FindFirstObjectByType<ExpeditionCrew>();
            if (crew) crew.LeaveForInvite();
            var miner = UnityEngine.Object.FindFirstObjectByType<Mining.EarthMining>();
            if (miner) miner.Notify(Localization.Text("lobby.joining"));
            JoinSteam(lobby);
        }

        /// <summary>Ends the session with a message; out of the lobby room it goes back to the title.</summary>
        public static void Fail(string message)
        {
            Debug.LogWarning("[Crew] session: " + message);
            notice = message;
            End();
            if (SceneManager.GetActiveScene().name != GameBoot.PlanetScene) ReturnToTitle();
            else
            {
                var miner = UnityEngine.Object.FindFirstObjectByType<Mining.EarthMining>();
                if (miner && miner.Menu != Mining.FieldMenu.Title) miner.Notify(TakeNotice());
            }
        }

        /// <summary>Leave button of the lobby room: end the session, back to the title.</summary>
        public static void Leave()
        {
            End();
            ReturnToTitle();
        }

        private static void ReturnToTitle()
        {
            GameBoot.ShowTitle = true;
            SceneManager.LoadScene(GameBoot.PlanetScene);
        }

        /// <summary>Closes the transport and leaves the Steam lobby (no events reach the session any more).</summary>
        public static void End()
        {
            var transport = Transport;
            Transport = null;
            if (transport != null)
            {
                transport.PeerOpened -= OnOpened;
                transport.PeerClosed -= OnClosed;
                transport.Received -= OnReceived;
                transport.Dispose();
            }
            var lobby = Lobby;
            Lobby = null;
            lobby?.Dispose();
            OpenPeers.Clear();
            Current = Phase.None;
            Hosting = false;
            ingameJoin = false;
        }
    }
}
