#if UNITY_STANDALONE_WIN || UNITY_STANDALONE_LINUX || UNITY_STANDALONE_OSX
#define PH_STEAM
#endif
using System;
using System.Collections.Generic;
using PlanetHarvest.Core;
using UnityEngine;
#if PH_STEAM
using Steamworks;
#endif

namespace PlanetHarvest.Net
{
    /// <summary>
    /// One Steam lobby (friends only, four players): create, join by invite, member list, lobby data and the version
    /// check before anyone connects. The lobby only finds the players; the game itself runs over
    /// <see cref="SteamCrewTransport"/> to the lobby owner. Needs <see cref="SteamService.Ready"/>.
    /// </summary>
    public sealed class SteamLobby : IDisposable
    {
        public const string GameKey = "game", GameValue = "planetharvest", VersionKey = "version", StateKey = "state";
        public const string StateLobby = "lobby", StateIngame = "ingame";

        /// <summary>The lobby this player is in, 0 when none.</summary>
        public ulong Id { get; private set; }
        public bool InLobby => Id != 0;
        public bool Creating { get; private set; }
        public bool Joining { get; private set; }

        /// <summary>Entered (created or joined) and checked.</summary>
        public event Action Entered;
        /// <summary>Create or join failed, or the version did not match: a localization key and its argument text.</summary>
        public event Action<string, string> Failed;
        /// <summary>Someone entered or left, or the lobby data changed.</summary>
        public event Action Changed;

#if PH_STEAM
        private readonly CallResult<LobbyCreated_t> created = new CallResult<LobbyCreated_t>();
        private readonly CallResult<LobbyEnter_t> entered = new CallResult<LobbyEnter_t>();
        private readonly Callback<LobbyChatUpdate_t> chatUpdate;
        private readonly Callback<LobbyDataUpdate_t> dataUpdate;

        public SteamLobby()
        {
            chatUpdate = Callback<LobbyChatUpdate_t>.Create(update =>
            {
                if (update.m_ulSteamIDLobby == Id) Changed?.Invoke();
            });
            dataUpdate = Callback<LobbyDataUpdate_t>.Create(update =>
            {
                if (update.m_ulSteamIDLobby == Id) Changed?.Invoke();
            });
        }

        public bool IsOwner => InLobby && SteamMatchmaking.GetLobbyOwner(new CSteamID(Id)).m_SteamID == SteamService.LocalId;
        public ulong OwnerId => InLobby ? SteamMatchmaking.GetLobbyOwner(new CSteamID(Id)).m_SteamID : 0;
        public string State => Data(StateKey);

        public void Create()
        {
            if (InLobby || Creating || Joining) return;
            Creating = true;
            created.Set(SteamMatchmaking.CreateLobby(ELobbyType.k_ELobbyTypeFriendsOnly, CrewRoster.MaxPlayers), OnCreated);
        }

        private void OnCreated(LobbyCreated_t result, bool ioFailure)
        {
            Creating = false;
            if (ioFailure || result.m_eResult != EResult.k_EResultOK)
            {
                Failed?.Invoke("lobby.createFailed", ioFailure ? "IO" : result.m_eResult.ToString());
                return;
            }
            Id = result.m_ulSteamIDLobby;
            var lobby = new CSteamID(Id);
            SteamMatchmaking.SetLobbyData(lobby, GameKey, GameValue);
            SteamMatchmaking.SetLobbyData(lobby, VersionKey, ExpeditionSnapshot.CurrentVersion.ToString());
            SteamMatchmaking.SetLobbyData(lobby, StateKey, StateLobby);
            Debug.Log($"[Steam] lobby {Id} created");
            Entered?.Invoke();
        }

        public void Join(ulong lobby)
        {
            if (lobby == 0 || Creating || Joining) return;
            if (InLobby) Leave();
            Joining = true;
            entered.Set(SteamMatchmaking.JoinLobby(new CSteamID(lobby)), OnEntered);
        }

        private void OnEntered(LobbyEnter_t result, bool ioFailure)
        {
            Joining = false;
            if (ioFailure || result.m_EChatRoomEnterResponse != (uint)EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess)
            {
                Failed?.Invoke("lobby.joinFailed", ioFailure ? "IO" : ((EChatRoomEnterResponse)result.m_EChatRoomEnterResponse).ToString());
                return;
            }
            Id = result.m_ulSteamIDLobby;
            // The version check happens before anyone connects: a different game build never reaches the host.
            if (Data(GameKey) != GameValue)
            {
                Leave();
                Failed?.Invoke("lobby.notOurs", string.Empty);
                return;
            }
            string version = Data(VersionKey);
            if (version != ExpeditionSnapshot.CurrentVersion.ToString())
            {
                Leave();
                Failed?.Invoke("crew.versionMismatch", UI.Localization.Format("crew.versionMismatch", version, ExpeditionSnapshot.CurrentVersion));
                return;
            }
            Debug.Log($"[Steam] joined lobby {Id} (owner {OwnerId})");
            Entered?.Invoke();
        }

        public void Leave()
        {
            if (!InLobby) return;
            if (SteamService.Ready) SteamMatchmaking.LeaveLobby(new CSteamID(Id));
            Debug.Log($"[Steam] left lobby {Id}");
            Id = 0;
        }

        /// <summary>Opens the Steam overlay to invite friends into this lobby.</summary>
        public void InviteFriends()
        {
            if (InLobby) SteamFriends.ActivateGameOverlayInviteDialog(new CSteamID(Id));
        }

        /// <summary>Owner only: <see cref="StateLobby"/> or <see cref="StateIngame"/> (late joiners go straight to the planet).</summary>
        public void SetState(string state)
        {
            if (IsOwner) SteamMatchmaking.SetLobbyData(new CSteamID(Id), StateKey, state);
        }

        /// <summary>Owner only: whether friends can still join (false while the crew is full).</summary>
        public void SetJoinable(bool joinable)
        {
            if (IsOwner) SteamMatchmaking.SetLobbyJoinable(new CSteamID(Id), joinable);
        }

        /// <summary>Fills <paramref name="members"/> with the Steam ids in the lobby (owner included).</summary>
        public void Members(List<ulong> members)
        {
            members.Clear();
            if (!InLobby) return;
            var lobby = new CSteamID(Id);
            int count = SteamMatchmaking.GetNumLobbyMembers(lobby);
            for (int i = 0; i < count; i++) members.Add(SteamMatchmaking.GetLobbyMemberByIndex(lobby, i).m_SteamID);
        }

        private string Data(string key) => InLobby ? SteamMatchmaking.GetLobbyData(new CSteamID(Id), key) : string.Empty;

        public void Dispose()
        {
            Leave();
            created.Dispose();
            entered.Dispose();
            chatUpdate.Dispose();
            dataUpdate.Dispose();
        }
#else
        public bool IsOwner => false;
        public ulong OwnerId => 0;
        public string State => string.Empty;
        public void Create() => Failed?.Invoke("lobby.noSteam", string.Empty);
        public void Join(ulong lobby) => Failed?.Invoke("lobby.noSteam", string.Empty);
        public void Leave() => Id = 0;
        public void InviteFriends() { }
        public void SetState(string state) { }
        public void SetJoinable(bool joinable) { }
        public void Members(List<ulong> members) => members.Clear();
        public void Dispose() { }
        private void Unused() { Entered?.Invoke(); Changed?.Invoke(); }
#endif
    }
}
