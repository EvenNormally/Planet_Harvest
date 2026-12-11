#if UNITY_STANDALONE_WIN || UNITY_STANDALONE_LINUX || UNITY_STANDALONE_OSX
#define PH_STEAM
#endif
using System;
using UnityEngine;
#if PH_STEAM
using Steamworks;
#endif

namespace PlanetHarvest.Net
{
    /// <summary>
    /// The Steam client connection (Steamworks.NET): init, callbacks every frame, shutdown. Started once by the boot
    /// scene or the multiplayer button; never in batch mode, so tests and batch builds run without Steam. Without a
    /// running Steam client (or without the native library) <see cref="Ready"/> stays false and multiplayer shows
    /// "Steam läuft nicht"; nothing else changes. Accepted invites are kept until the crew session takes them.
    /// </summary>
    public static class SteamService
    {
        /// <summary>
        /// The only place of the Steam App ID. 480 is Valve's public test app ("Spacewar") until Planet Harvest has its
        /// own; steam_appid.txt in the project root and next to the player carries the same number.
        /// </summary>
        public const uint AppId = 480;

        public static bool Ready { get; private set; }
        /// <summary>Why Steam is not available (diagnostics, log); empty when <see cref="Ready"/>.</summary>
        public static string Failure { get; private set; } = string.Empty;
        public static ulong LocalId { get; private set; }

        /// <summary>A lobby the player accepted an invite to (overlay or +connect_lobby), 0 when none is waiting.</summary>
        public static ulong PendingInvite { get; private set; }
        /// <summary>Raised on the main thread when an invite is accepted while the game runs.</summary>
        public static event Action<ulong> InviteAccepted;

        private static bool tried;
#if PH_STEAM
        private static Callback<GameLobbyJoinRequested_t> joinRequested;
#endif

        /// <summary>Starts Steam once; later calls return the first result. Returns <see cref="Ready"/>.</summary>
        public static bool Start()
        {
            if (Ready || tried) return Ready;
            tried = true;
#if PH_STEAM
            if (Application.isBatchMode)
            {
                Failure = "batch mode";
                return false;
            }
            try
            {
                var result = SteamAPI.InitEx(out string message);
                if (result != ESteamAPIInitResult.k_ESteamAPIInitResult_OK)
                {
                    Failure = $"{result}: {message}";
                    Debug.Log($"[Steam] not available ({Failure})");
                    return false;
                }
            }
            catch (Exception e)
            {
                // DllNotFoundException and friends: a build without the native library still runs solo and on TCP.
                Failure = e.GetType().Name + ": " + e.Message;
                Debug.LogWarning($"[Steam] init failed ({Failure})");
                return false;
            }
            Ready = true;
            Failure = string.Empty;
            LocalId = SteamUser.GetSteamID().m_SteamID;
            CrewIdentity.Id = LocalId.ToString();
            CrewIdentity.Name = SteamFriends.GetPersonaName();
            SteamNetworkingUtils.InitRelayNetworkAccess();
            joinRequested = Callback<GameLobbyJoinRequested_t>.Create(OnJoinRequested);
            ulong launch = LaunchLobby(Environment.GetCommandLineArgs());
            if (launch != 0) PendingInvite = launch;
            var pump = new GameObject("SteamService") { hideFlags = HideFlags.HideInHierarchy };
            UnityEngine.Object.DontDestroyOnLoad(pump);
            pump.AddComponent<SteamPump>();
            Debug.Log($"[Steam] ready as {CrewIdentity.Name} ({LocalId}), app {AppId}");
            return true;
#else
            Failure = "platform";
            return false;
#endif
        }

        /// <summary>The lobby id of a "+connect_lobby &lt;id&gt;" launch argument (Steam starts the game with it), else 0.</summary>
        public static ulong LaunchLobby(string[] args)
        {
            if (args == null) return 0;
            for (int i = 0; i + 1 < args.Length; i++)
                if (args[i] == "+connect_lobby" && ulong.TryParse(args[i + 1], out ulong lobby)) return lobby;
            return 0;
        }

        /// <summary>Takes the waiting invite (0 when none).</summary>
        public static ulong TakeInvite()
        {
            ulong lobby = PendingInvite;
            PendingInvite = 0;
            return lobby;
        }

        /// <summary>Steam persona name of a user (lobby members), or the id when Steam does not know it yet.</summary>
        public static string NameOf(ulong id)
        {
#if PH_STEAM
            if (!Ready) return id.ToString();
            if (id == LocalId) return SteamFriends.GetPersonaName();
            string name = SteamFriends.GetFriendPersonaName(new CSteamID(id));
            return string.IsNullOrEmpty(name) || name == "[unknown]" ? id.ToString() : name;
#else
            return id.ToString();
#endif
        }

#if PH_STEAM
        private static void OnJoinRequested(GameLobbyJoinRequested_t request)
        {
            PendingInvite = request.m_steamIDLobby.m_SteamID;
            Debug.Log($"[Steam] invite accepted: lobby {PendingInvite} from {request.m_steamIDFriend.m_SteamID}");
            InviteAccepted?.Invoke(PendingInvite);
        }

        internal static void Shutdown()
        {
            if (!Ready) return;
            joinRequested?.Dispose();
            joinRequested = null;
            Ready = false;
            tried = false;
            SteamAPI.Shutdown();
            Debug.Log("[Steam] shut down");
        }

        internal static void RunCallbacks()
        {
            if (Ready) SteamAPI.RunCallbacks();
        }
#endif
    }
}
