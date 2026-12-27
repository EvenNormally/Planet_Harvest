using System.Collections.Generic;
using PlanetHarvest.Art;
using PlanetHarvest.Audio;
using PlanetHarvest.Core;
using PlanetHarvest.Planets;
using PlanetHarvest.Player;
using PlanetHarvest.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace PlanetHarvest.Net
{
    /// <summary>
    /// The walkable lobby room: floor, walls, start console, four spawn points and a planet hologram, built at runtime
    /// from simple parts with flat gravity. Teammates appear as alien avatars with their Steam names. The host
    /// collects every guest's pose (<see cref="CrewSession.PoseKind"/>) and sends the roster back ten times a second;
    /// at the console (E) the host starts a new expedition or loads the latest save, and everyone loads the planet.
    /// </summary>
    public sealed class LobbyRoom : MonoBehaviour
    {
        [SerializeField] private RadialPlayer player;
        [SerializeField] private ModelLibrary models;

        public const float SendInterval = .1f, ConsoleReach = 2.6f, RoomHalf = 9, WallHeight = 4;
        /// <summary>Room-local spawn points (host first).</summary>
        public static readonly Vector3[] Spawns =
        {
            new Vector3(-3, 1.2f, -4), new Vector3(-1, 1.2f, -4), new Vector3(1, 1.2f, -4), new Vector3(3, 1.2f, -4)
        };
        private static readonly Vector3 ConsoleSpot = new Vector3(0, 0, 4.5f);

        private sealed class Remote
        {
            public int Peer;
            public string Id = string.Empty, Name = string.Empty;
            public Vector3 Position;
            public Quaternion Rotation = Quaternion.identity;
            public bool Posed, Airborne;
            /// <summary>Emote flags from the wire and the gesture counter last seen (-1: none yet, the first only syncs).</summary>
            public int Act, GestureSeen = -1;
            public string Look;
            public Characters.CharacterAvatar Figure;
            public Transform Avatar;
            public TextMeshPro Tag;
        }

        private readonly List<Remote> remotes = new List<Remote>(TcpCrewTransport.MaxGuests);
        private readonly List<(int peer, float at)> drops = new List<(int, float)>();
        private readonly List<int> scratchPeers = new List<int>(TcpCrewTransport.MaxGuests);
        private Material finish, suit;
        private Transform hologram, console, view;
        private TextMeshPro consoleSign;
        private float nextSend, nextHud, nextLook;
        /// <summary>Looks ride along with poses and rosters this often (seconds), not with every packet.</summary>
        public const float LookInterval = 2;
        private int self = -1;
        private bool online;
        private Fun.LobbyEmotes emotes;

        /// <summary>The local player's emotes in this room (#550).</summary>
        public Fun.LobbyEmotes Emotes => emotes;
        /// <summary>The figure of the <paramref name="index"/>-th other player in the room, null before its first pose (tests).</summary>
        public Characters.CharacterRig RigOf(int index) =>
            index >= 0 && index < remotes.Count && remotes[index].Figure ? remotes[index].Figure.Rig : null;

        private TMP_FontAsset font;
        private TextMeshProUGUI heading, status, hint, startHeading;
        private readonly TextMeshProUGUI[] seatNames = new TextMeshProUGUI[CrewRoster.MaxPlayers];
        private readonly Image[] seatLamps = new Image[CrewRoster.MaxPlayers];
        private Image statusLamp;
        private GameObject inviteButton;
        private RectTransform startDialog;
        private int language = -1, hints = -1;
        /// <summary>Whoever is there when this player enters is no arrival: heard are only those who come later.</summary>
        private bool rosterSeen, roomKnown;

        private void Awake()
        {
            finish = FieldProps.Finish();
            suit = FieldProps.Finish();
            BuildRoom();
            // Down is the room's floor, never world Y.
            if (player) player.Gravity = new FlatGravity(transform);
        }

        private void OnEnable()
        {
            CrewSession.PeerOpened += OnPeerOpened;
            CrewSession.PeerClosed += OnPeerClosed;
            CrewSession.Received += OnReceived;
        }

        private void OnDisable()
        {
            CrewSession.PeerOpened -= OnPeerOpened;
            CrewSession.PeerClosed -= OnPeerClosed;
            CrewSession.Received -= OnReceived;
        }

        private void Start()
        {
            SoundBoard.Open(models ? models.Sounds : null);
            online = CrewSession.Current == CrewSession.Phase.Lobby && CrewSession.Transport != null;
            if (player)
            {
                var camera = player.GetComponentInChildren<Camera>();
                view = camera ? camera.transform : player.transform;
                int spot = online && !CrewSession.Hosting ? 1 : 0;
                player.Teleport(transform.TransformPoint(Spawns[spot]), transform.rotation, new FlatGravity(transform));
            }
            // Key names in the hints (coming from the boot scene nothing has attached the actions yet).
            if (player && player.Actions) InputHints.Attach(player.Actions);
            if (player)
            {
                emotes = player.gameObject.AddComponent<Fun.LobbyEmotes>();
                emotes.Initialize(player, view, models);
            }
            BuildHud();
            if (online && CrewSession.Hosting)
                foreach (int peer in CrewSession.OpenPeers) OnPeerOpened(peer);
        }

        // ---------------------------------------------------------------- room

        private void BuildRoom()
        {
            var floorColor = new Color(.24f, .27f, .42f);
            var wallColor = new Color(.33f, .38f, .62f);
            Solid("Boden", new Vector3(0, -.25f, 0), new Vector3(RoomHalf * 2, .5f, RoomHalf * 2), floorColor);
            Solid("Decke", new Vector3(0, WallHeight + .25f, 0), new Vector3(RoomHalf * 2, .5f, RoomHalf * 2), new Color(.18f, .2f, .34f));
            Solid("Wand Nord", new Vector3(0, WallHeight / 2, RoomHalf), new Vector3(RoomHalf * 2, WallHeight, .4f), wallColor);
            Solid("Wand Süd", new Vector3(0, WallHeight / 2, -RoomHalf), new Vector3(RoomHalf * 2, WallHeight, .4f), wallColor);
            Solid("Wand Ost", new Vector3(RoomHalf, WallHeight / 2, 0), new Vector3(.4f, WallHeight, RoomHalf * 2), wallColor);
            Solid("Wand West", new Vector3(-RoomHalf, WallHeight / 2, 0), new Vector3(.4f, WallHeight, RoomHalf * 2), wallColor);
            // Light strips and spawn pads (no collision).
            for (int i = 0; i < Spawns.Length; i++)
                FieldProps.Part(transform, "Startfeld " + (i + 1), PrimitiveType.Cylinder, new Vector3(Spawns[i].x, .02f, Spawns[i].z),
                    new Vector3(1.2f, .02f, 1.2f), new Color(.5f, .92f, .78f), finish);
            foreach (float x in new[] { -RoomHalf + .25f, RoomHalf - .25f })
                FieldProps.Part(transform, "Lichtleiste", PrimitiveType.Cube, new Vector3(x, WallHeight - .4f, 0),
                    new Vector3(.06f, .12f, RoomHalf * 1.8f), new Color(.6f, 1f, .95f), finish);
            // Start console: pedestal with a glowing top.
            console = new GameObject("Startkonsole").transform;
            console.SetParent(transform, false);
            console.localPosition = ConsoleSpot;
            var pedestal = Solid("Konsole", ConsoleSpot + new Vector3(0, .5f, 0), new Vector3(1.6f, 1f, .8f), new Color(.38f, .29f, .55f));
            pedestal.transform.SetParent(console, true);
            FieldProps.Part(console, "Bildschirm", PrimitiveType.Cube, new Vector3(0, 1.05f, 0), new Vector3(1.4f, .08f, .6f), new Color(.35f, .95f, 1f), finish);
            consoleSign = CrewNameTag.Create(console, 1.9f);
            consoleSign.fontSize = 2.2f;
            // Planet hologram above the console (turns slowly).
            hologram = FieldProps.Part(transform, "Planet-Hologramm", PrimitiveType.Sphere, ConsoleSpot + new Vector3(0, 2.7f, 1.2f),
                Vector3.one * 1.4f, new Color(.35f, .62f, .9f), finish).transform;
            FieldProps.Part(hologram, "Kontinent", PrimitiveType.Sphere, new Vector3(.2f, .18f, -.28f), Vector3.one * .55f, new Color(.45f, .8f, .45f), finish);
            var lamp = new GameObject("Raumlicht").AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.transform.SetParent(transform, false);
            lamp.transform.localPosition = new Vector3(0, WallHeight - .6f, 0);
            lamp.range = 22;
            lamp.intensity = 2.2f;
            lamp.color = new Color(.85f, .9f, 1f);
        }

        private GameObject Solid(string name, Vector3 local, Vector3 size, Color color)
        {
            var part = FieldProps.Part(transform, name, PrimitiveType.Cube, local, size, color, finish);
            part.AddComponent<BoxCollider>();
            return part;
        }

        // ---------------------------------------------------------------- network

        private void OnPeerOpened(int peer)
        {
            if (!CrewSession.Hosting || Find(peer) != null) return;
            remotes.Add(new Remote { Peer = peer });
        }

        private void OnPeerClosed(int peer)
        {
            var remote = Find(peer);
            if (remote == null) return;
            if (remote.Avatar)
            {
                SoundBoard.Play(SoundId.CrewLeave);
                Destroy(remote.Avatar.gameObject);
            }
            remotes.Remove(remote);
        }

        private Remote Find(int peer)
        {
            foreach (var remote in remotes) if (remote.Peer == peer) return remote;
            return null;
        }

        private void OnReceived(int peer, string json)
        {
            var packet = JsonUtility.FromJson<LobbyPacket>(json);
            if (packet == null) return;
            if (CrewSession.Hosting)
            {
                if (packet.kind != CrewSession.PoseKind) return;
                if (packet.version != ExpeditionSnapshot.CurrentVersion)
                {
                    // Clear refusal (LAN; Steam checks the lobby data before connecting), dropped a moment later.
                    CrewSession.Transport.Send(peer, JsonUtility.ToJson(new LobbyPacket
                    {
                        kind = CrewSession.RejectKind, version = ExpeditionSnapshot.CurrentVersion
                    }));
                    drops.Add((peer, Time.unscaledTime + 1));
                    return;
                }
                var remote = Find(peer);
                if (remote == null) return;
                remote.Id = Clip(packet.id);
                remote.Name = Clip(packet.name);
                TakeLook(remote, packet.look);
                if (Sane(packet.position, packet.rotation))
                {
                    remote.Position = packet.position;
                    remote.Rotation = packet.rotation;
                    remote.Airborne = packet.airborne;
                    remote.Act = packet.act & Fun.LobbyEmotes.ActBits;
                    remote.Posed = true;
                }
                return;
            }
            if (packet.kind == CrewSession.RejectKind)
            {
                CrewSession.Fail(Localization.Format("crew.versionMismatch", packet.version, ExpeditionSnapshot.CurrentVersion));
                return;
            }
            if (packet.kind == CrewSession.RosterKind && packet.players != null) ApplyRoster(packet);
        }

        /// <summary>Guest: the host's list of everyone in the room (this guest is <see cref="LobbyPacket.self"/>).</summary>
        private void ApplyRoster(LobbyPacket packet)
        {
            self = packet.self;
            rosterSeen = true;
            scratchPeers.Clear();
            foreach (var entry in packet.players)
            {
                if (entry == null || entry.peer == self) continue;
                scratchPeers.Add(entry.peer);
                var remote = Find(entry.peer);
                if (remote == null) remotes.Add(remote = new Remote { Peer = entry.peer });
                remote.Id = Clip(entry.id);
                remote.Name = Clip(entry.name);
                TakeLook(remote, entry.look);
                if (Sane(entry.position, entry.rotation))
                {
                    remote.Position = entry.position;
                    remote.Rotation = entry.rotation;
                    remote.Airborne = entry.airborne;
                    remote.Act = entry.act & Fun.LobbyEmotes.ActBits;
                    remote.Posed = true;
                }
            }
            for (int i = remotes.Count - 1; i >= 0; i--)
                if (!scratchPeers.Contains(remotes[i].Peer)) OnPeerClosed(remotes[i].Peer);
        }

        /// <summary>A look from the wire: validated, applied only when it changed.</summary>
        private static void TakeLook(Remote remote, string text)
        {
            if (string.IsNullOrEmpty(text) || text == remote.Look) return;
            if (!Characters.CharacterLook.TryDecode(text, out var look)) return;
            remote.Look = text;
            if (remote.Figure) remote.Figure.Apply(look);
        }

        private bool Sane(Vector3 position, Quaternion rotation) =>
            (position - transform.position).sqrMagnitude < 4 * RoomHalf * RoomHalf * 4
            && !float.IsNaN(rotation.x) && Mathf.Abs(Quaternion.Dot(rotation, rotation) - 1) < .1f;

        private static string Clip(string value) =>
            string.IsNullOrEmpty(value) ? string.Empty : value.Length > CrewRoster.MaxText ? value.Substring(0, CrewRoster.MaxText) : value;

        private void Update()
        {
            float now = Time.unscaledTime;
            if (online && CrewSession.Transport != null)
            {
                for (int i = drops.Count - 1; i >= 0; i--)
                    if (now >= drops[i].at)
                    {
                        CrewSession.Transport.DropPeer(drops[i].peer);
                        drops.RemoveAt(i);
                    }
                if (now >= nextSend)
                {
                    nextSend = now + SendInterval;
                    sendLook = now >= nextLook;
                    if (sendLook) nextLook = now + LookInterval;
                    if (CrewSession.Hosting) SendRoster();
                    else SendPose();
                }
            }
            if (player && console && player.InteractPressed && CrewSession.Hosting && online && !startDialog.gameObject.activeSelf
                && (player.transform.position - console.position).sqrMagnitude < ConsoleReach * ConsoleReach)
            {
                SoundBoard.Play(SoundId.LobbyConsole);
                OpenStart(true);
            }
            float blend = 1 - Mathf.Exp(-12 * Time.deltaTime);
            foreach (var remote in remotes)
            {
                if (!remote.Posed) continue;
                if (!remote.Avatar)
                {
                    Characters.CharacterLook.TryDecode(remote.Look, out var look);
                    remote.Figure = Characters.CharacterAvatar.Create("Lobby · " + remote.Name, models, look, suit);
                    remote.Avatar = remote.Figure.transform;
                    remote.Avatar.SetPositionAndRotation(remote.Position, remote.Rotation);
                    remote.Tag = CrewNameTag.Create(remote.Avatar, 1.55f);
                    if (roomKnown) SoundBoard.Play(SoundId.CrewJoin);
                    // who walks in waves once
                    if (remote.Figure.Rig) remote.Figure.Rig.Play(Characters.Gesture.Wave);
                }
                if (remote.Figure && remote.Figure.Rig)
                {
                    // the character rig smooths the 10 Hz poses itself and animates walking from them
                    remote.Avatar.SetPositionAndRotation(remote.Position, remote.Rotation);
                    remote.Figure.Rig.SetGrounded(!remote.Airborne);
                    remote.Figure.Rig.Observe(remote.Position, remote.Rotation, now);
                    ShowEmotes(remote);
                }
                else remote.Avatar.SetPositionAndRotation(Vector3.Lerp(remote.Avatar.position, remote.Position, blend),
                    Quaternion.Slerp(remote.Avatar.rotation, remote.Rotation, blend));
            }
            if (rosterSeen || CrewSession.Hosting) roomKnown = true;
            if (now >= nextHud) RefreshHud(now);
        }

        /// <summary>
        /// What another player does for fun (#550): the held emote for as long as its flag is set, a gesture once when
        /// its counter moves (the first value seen only syncs, so walking in replays nothing).
        /// </summary>
        private static void ShowEmotes(Remote remote)
        {
            var rig = remote.Figure.Rig;
            rig.SetEmote(remote.Airborne ? Characters.Emote.None : Fun.LobbyEmotes.Shown(remote.Act));
            int counter = remote.Act >> Fun.LobbyEmotes.CounterShift & 7, code = Fun.EmoteCode.Gesture(remote.Act);
            if (remote.GestureSeen >= 0 && counter != remote.GestureSeen && Fun.EmoteCode.Playable(code))
            {
                rig.Play((Characters.Gesture)code);
                Fun.FunDriver.GestureSound((Characters.Gesture)code, remote.Position, false);
            }
            remote.GestureSeen = counter;
        }

        private void LateUpdate()
        {
            if (!view) return;
            foreach (var remote in remotes) if (remote.Tag) CrewNameTag.Face(remote.Tag.transform, view);
            if (consoleSign) CrewNameTag.Face(consoleSign.transform, view);
            if (hologram) hologram.Rotate(transform.up, 12 * Time.deltaTime, Space.World);
        }

        private void SendPose()
        {
            if (!player) return;
            CrewSession.Transport.Send(CrewPeers.HostPeer, JsonUtility.ToJson(new LobbyPacket
            {
                kind = CrewSession.PoseKind, version = ExpeditionSnapshot.CurrentVersion, id = CrewIdentity.Id, name = CrewIdentity.Name,
                position = player.transform.position, rotation = player.transform.rotation, airborne = !player.IsGrounded,
                look = sendLook ? Characters.CharacterProfile.Current.Look.Encode() : null, act = emotes ? emotes.Act : 0
            }));
        }

        private bool sendLook;

        private void SendRoster()
        {
            if (remotes.Count == 0) return;
            // Guests appear once their first pose arrived; every guest still learns its own entry id (self).
            int posed = 0;
            foreach (var remote in remotes) if (remote.Posed) posed++;
            var players = new LobbyPlayer[posed + 1];
            players[0] = new LobbyPlayer
            {
                peer = CrewPeers.HostPeer, id = CrewIdentity.Id, name = CrewIdentity.Name,
                position = player ? player.transform.position : transform.position, rotation = player ? player.transform.rotation : transform.rotation,
                airborne = player && !player.IsGrounded,
                look = sendLook ? Characters.CharacterProfile.Current.Look.Encode() : null, act = emotes ? emotes.Act : 0
            };
            int index = 1;
            foreach (var remote in remotes)
                if (remote.Posed)
                    players[index++] = new LobbyPlayer
                    {
                        peer = remote.Peer, id = remote.Id, name = remote.Name, position = remote.Position, rotation = remote.Rotation,
                        airborne = remote.Airborne, look = sendLook ? remote.Look : null, act = remote.Act
                    };
            var packet = new LobbyPacket { kind = CrewSession.RosterKind, players = players };
            foreach (var remote in remotes)
            {
                packet.self = remote.Peer;
                CrewSession.Transport.Send(remote.Peer, JsonUtility.ToJson(packet));
            }
        }

        // ---------------------------------------------------------------- HUD

        private static void StartGame(bool load)
        {
            SoundBoard.Play(SoundId.TitleStart);
            CrewSession.StartGame(load);
        }

        private void BuildHud()
        {
            font = UiKit.Font;
            var canvas = new GameObject("Lobbyanzeige", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = 1f;
            var screen = (RectTransform)canvas.transform;
            if (!EventSystem.current) new GameObject("Menü-Eingabe", typeof(EventSystem), typeof(InputSystemUIInputModule));

            var card = UiKit.Box(screen, 24, 24, 460, 340, UiKit.Deep);
            UiKit.Round(card, 24);
            var panel = card.rectTransform;
            UiKit.Raster(panel);
            heading = UiKit.Label(panel, font, 24, 12, 412, 34, 24, UiKit.Paper, true);
            statusLamp = UiGauges.Lamp(panel, "Sitzungslampe", 24, 54);
            status = UiKit.Label(panel, font, 44, 48, 392, 24, 14, UiKit.Paper);
            for (int i = 0; i < seatNames.Length; i++)
            {
                var seat = UiKit.Box(panel, 24, 80 + i * 32, 412, 28, UiKit.DeepTile);
                seat.name = "Platz " + (i + 1);
                UiKit.Round(seat, 14);
                seatLamps[i] = UiGauges.Lamp(seat.rectTransform, "Platzlampe", 12, 8);
                seatNames[i] = UiKit.Label(seat.rectTransform, font, 34, 1, 366, 26, 15, UiKit.Paper, TextRole.Value, true);
            }
            hint = UiKit.Label(panel, font, 24, 214, 412, 58, 14, UiKit.Muted, TextRole.Hint, false, TextAlignmentOptions.TopLeft);
            var invite = FrameKit.Tile(panel, 24, 282, 202, 40, 15, Icon.ActLink, () => CrewSession.Lobby?.InviteFriends());
            invite.label.text = Localization.Text("lobby.invite");
            inviteButton = invite.button.gameObject;
            inviteButton.SetActive(CrewSession.OverSteam);
            var leave = FrameKit.Tile(panel, 234, 282, 202, 40, 15, Icon.ActOpen, CrewSession.Leave, ButtonVoice.Back);
            leave.label.text = Localization.Text("lobby.leave");

            startDialog = UiKit.Panel(screen, "Expeditionsstart", new Vector2(420, 258), UiKit.Deep);
            UiKit.Raster(startDialog);
            startHeading = UiKit.Label(startDialog, font, 24, 16, 372, 38, 22, UiKit.Paper, true);
            // The slot was chosen on the title screen: an empty slot starts new, a used one continues (never overwritten).
            bool used = Core.SaveSlots.HasSave(Core.SaveSlots.Folder, Core.SaveSlots.Active);
            var fresh = FrameKit.Tile(startDialog, 24, 68, 372, 46, 17, Icon.ActMine, () => StartGame(false), ButtonVoice.None);
            fresh.label.text = Localization.Text("lobby.new");
            fresh.button.interactable = !used;
            var load = FrameKit.Tile(startDialog, 24, 124, 372, 46, 17, Icon.ActUnload, () => StartGame(true), ButtonVoice.None);
            load.label.text = Localization.Text("lobby.load");
            load.button.interactable = used;
            var back = FrameKit.Tile(startDialog, 24, 190, 372, 46, 17, Icon.StateCross, () => OpenStart(false), ButtonVoice.Back);
            back.label.text = Localization.Text("lobby.back");
            startDialog.gameObject.SetActive(false);
            if (emotes) canvas.AddComponent<EmoteWheel>().Initialize(() => emotes, screen);
        }

        private void OpenStart(bool open)
        {
            startDialog.gameObject.SetActive(open);
            if (player) player.SetMenuOpen(open);
        }

        private void RefreshHud(float now)
        {
            nextHud = now + .2f;
            if (language != Localization.Revision || hints != InputHints.Revision)
            {
                language = Localization.Revision;
                hints = InputHints.Revision;
                heading.text = Localization.Text("lobby.title");
                startHeading.text = Localization.Format("title.slotName", Core.SaveSlots.Active + 1) + " · " + Localization.Text("lobby.startTitle");
                string interact = InputHints.Chip("Player/Interact");
                consoleSign.text = Localization.Format("frame.lobbyConsole", interact);
                // Only the keyboard frees the mouse (RadialPlayer reads Esc directly).
                string free = InputHints.Raw(GuideKey.Pause, InputScheme.KeyboardMouse);
                hint.text = UiText.Keys((CrewSession.Hosting ? Localization.Format("frame.lobbyHost", interact, free)
                    : Localization.Format("frame.lobbyGuest", free)) + Localization.Format("frame.lobbyEmote", InputHints.Raw(GuideKey.Emote)));
            }
            UiGauges.SetLamp(statusLamp, online ? UiKit.Mint : UiKit.Steel, false);
            if (!online) status.text = Localization.Text("lobby.offline");
            else if (CrewSession.Hosting)
                status.text = CrewSession.OverSteam ? Localization.Text("lobby.hostSteam") : Localization.Format("lobby.hostLan", ExpeditionCrew.Port);
            else status.text = Localization.Text(CrewSession.OverSteam ? "lobby.guestSteam" : "lobby.guestLan");
            int row = 0;
            bool first = CrewSession.Hosting || !online;
            ShowSeat(row++, Display(first ? CrewIdentity.Name : HostName(), 0) + Localization.Text(first ? "lobby.youHost" : "lobby.hostTag"));
            if (!first) ShowSeat(row, Display(CrewIdentity.Name, row++) + Localization.Text("lobby.you"));
            foreach (var remote in remotes)
            {
                if (remote.Peer == CrewPeers.HostPeer && !CrewSession.Hosting) continue;
                ShowSeat(row, Display(remote.Name, row++));
            }
            while (row < CrewRoster.MaxPlayers) ShowSeat(row++, null);
        }

        /// <summary>One seat of the crew list: lit lamp and name, or an open seat (null).</summary>
        private void ShowSeat(int seat, string name)
        {
            if (seat >= seatNames.Length) return;
            bool taken = name != null;
            seatNames[seat].text = taken ? name : Localization.Text("lobby.empty");
            seatNames[seat].color = taken ? UiKit.Paper : UiKit.Muted;
            UiGauges.SetLamp(seatLamps[seat], taken ? UiKit.Mint : UiKit.Steel, false);
        }

        private string HostName()
        {
            foreach (var remote in remotes) if (remote.Peer == CrewPeers.HostPeer) return remote.Name;
            return string.Empty;
        }

        private static string Display(string name, int index) =>
            string.IsNullOrEmpty(name) ? Localization.Format("crew.seatName", index + 1) : name;

        private void OnDestroy()
        {
            foreach (var remote in remotes) if (remote.Avatar) Destroy(remote.Avatar.gameObject);
            if (finish) Destroy(finish);
            if (suit) Destroy(suit);
        }
    }
}
