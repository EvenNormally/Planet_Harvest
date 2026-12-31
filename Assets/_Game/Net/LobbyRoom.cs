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
using UnityEngine.InputSystem;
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

        private CasingWindow lobbyWindow, startWindow;
        private TextMeshProUGUI hint, startSlot, startState;
        private readonly TextMeshProUGUI[] seatNames = new TextMeshProUGUI[CrewRoster.MaxPlayers];
        private readonly Image[] seatLamps = new Image[CrewRoster.MaxPlayers];
        private CasingKey inviteKey, leaveKey, startKey, startBack;
        /// <summary>The slot chosen on the title screen holds a save: the expedition continues instead of starting new.</summary>
        private bool slotUsed;
        private int language = -1, hints = -1;
        private bool pointerFree, startShown;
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
            if (player && console && player.InteractPressed && CrewSession.Hosting && online && !StartOpen
                && (player.transform.position - console.position).sqrMagnitude < ConsoleReach * ConsoleReach)
            {
                SoundBoard.Play(SoundId.LobbyConsole);
                OpenStart(true);
            }
            else if (StartOpen && (Keyboard.current?.escapeKey.wasPressedThisFrame == true || Gamepad.current?.buttonEast.wasPressedThisFrame == true))
                CasingBack.Handle();
            FollowFocus();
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
            var canvas = new GameObject("Lobbyanzeige", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = 1f;
            var screen = (RectTransform)canvas.transform;
            if (!EventSystem.current) new GameObject("Menü-Eingabe", typeof(EventSystem), typeof(InputSystemUIInputModule));

            BuildCard(screen);
            BuildStart(screen);
            if (emotes) canvas.AddComponent<EmoteWheel>().Initialize(() => emotes, screen);
        }

        /// <summary>The card of the room at the upper left: session, seats, what to do next, invite and leave.</summary>
        private void BuildCard(RectTransform screen)
        {
            const float width = 440, inner = width - CasingKit.Pad * 2, seatHeight = 30, seatStep = seatHeight + 4, hintHeight = 64;
            const float glassHeight = CrewRoster.MaxPlayers * seatStep - 4 + CasingKit.Gap * 2, hintTop = glassHeight + CasingKit.Gap,
                keyTop = hintTop + hintHeight + CasingKit.Gap, content = keyTop + CasingKit.KeyHeight;
            var card = (RectTransform)new GameObject("Lobbykarte", typeof(RectTransform)).transform;
            card.SetParent(screen, false);
            card.anchorMin = card.anchorMax = card.pivot = Vector2.up;
            card.anchoredPosition = new Vector2(24, -24);
            card.sizeDelta = new Vector2(width, CasingFrame.FullHead + CasingKit.Gap + content + CasingKit.Pad);
            lobbyWindow = CasingFrame.Dress(card, "Lobbykarte", null, true);

            var glass = CasingKit.Pane(lobbyWindow.Main, "Crew", 0, 0, inner, glassHeight, false).rectTransform;
            for (int i = 0; i < seatNames.Length; i++)
            {
                var seat = CasingKit.Tile(glass, "Platz " + (i + 1), CasingKit.Gap, CasingKit.Gap + i * seatStep, inner - CasingKit.Gap * 2, seatHeight).rectTransform;
                seatLamps[i] = CasingKit.Lamp(seat, "Platzlampe", 11, 8, 14);
                seatNames[i] = CasingKit.Text(seat, "Name", 36, 0, inner - CasingKit.Gap * 2 - 48, seatHeight, 15, CasingKit.Cream, TextRole.Value, true);
            }
            var note = CasingKit.Sunk(lobbyWindow.Main, "Hinweis", 0, hintTop, inner, hintHeight).rectTransform;
            hint = CasingKit.Text(note, "Text", 12, 5, inner - 24, hintHeight - 10, 13, CasingKit.Dim, TextRole.Hint);

            // Steam only: over LAN there is nobody to invite and "leave" takes the whole row.
            bool steam = CrewSession.OverSteam;
            float half = (inner - CasingKit.Gap) * .5f;
            leaveKey = CasingControls.Key(lobbyWindow.Main, "Lobby:Verlassen", 0, keyTop, steam ? half : inner, CasingKit.KeyHeight, CrewSession.Leave,
                KeyLook.Plain, ButtonVoice.Back);
            leaveKey.SetSymbol(IconKit.Get(Icon.ActOpen, CasingKit.Cream));
            inviteKey = CasingControls.Key(lobbyWindow.Main, "Lobby:Einladen", half + CasingKit.Gap, keyTop, half, CasingKit.KeyHeight,
                () => CrewSession.Lobby?.InviteFriends(), KeyLook.Primary);
            inviteKey.SetSymbol(IconKit.Get(Icon.ActLink, CasingKit.OnPrimary));
            inviteKey.Show(steam);
        }

        /// <summary>
        /// The question at the console. The slot was chosen on the title screen: an empty slot starts new, a used one
        /// continues (never overwritten), so there is exactly one way to start.
        /// </summary>
        private void BuildStart(RectTransform screen)
        {
            const float width = 440, inner = width - CasingKit.Pad * 2, half = (inner - CasingKit.Gap) * .5f, glassHeight = 52,
                keyTop = glassHeight + CasingKit.Gap, content = keyTop + CasingKit.KeyHeight;
            slotUsed = Core.SaveSlots.HasSave(Core.SaveSlots.Folder, Core.SaveSlots.Active);
            startWindow = CasingFrame.Window(screen, "Expeditionsstart",
                new Vector2(width, CasingFrame.PlainHead + CasingKit.Gap + content + CasingKit.Pad), WindowPlace.Centre, () => OpenStart(false));
            var glass = CasingKit.Pane(startWindow.Main, "Spielstand", 0, 0, inner, glassHeight, false).rectTransform;
            startSlot = CasingKit.Text(glass, "Platz", 16, 0, 180, glassHeight, 17, CasingKit.Cream, TextRole.Value, true);
            startState = CasingKit.Text(glass, "Zustand", 204, 0, inner - 220, glassHeight, 15, slotUsed ? CasingKit.Readout : CasingKit.LampOk, TextRole.Value,
                true, TextAlignmentOptions.MidlineRight);
            startBack = CasingControls.Key(startWindow.Main, "Expeditionsstart:Zurück", 0, keyTop, half, CasingKit.KeyHeight, () => OpenStart(false),
                KeyLook.Plain, ButtonVoice.Back);
            startBack.SetGlyph(CasingGlyph.Back);
            startKey = CasingControls.Key(startWindow.Main, "Expeditionsstart:Starten", half + CasingKit.Gap, keyTop, half, CasingKit.KeyHeight,
                () => StartGame(slotUsed), KeyLook.Primary, ButtonVoice.None);
            startKey.SetSymbol(IconKit.Get(slotUsed ? Icon.ActUnload : Icon.ActMine, CasingKit.OnPrimary));
            // The selection stays inside the question: the card behind the veil cannot be reached.
            startKey.Button.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = startBack.Button, selectOnUp = startWindow.Close.Button };
            startBack.Button.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnRight = startKey.Button, selectOnUp = startWindow.Close.Button };
            startWindow.Close.Button.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnDown = startKey.Button };
        }

        private bool StartOpen => startWindow != null && startWindow.Root.gameObject.activeSelf;

        private void OpenStart(bool open)
        {
            startWindow.Root.gameObject.SetActive(open);
            if (open)
            {
                CasingBack.Enter(this, () => OpenStart(false), () => this && StartOpen);
                // Texts measure themselves only while they are shown.
                startKey.Refit();
                startBack.Refit();
            }
            else CasingBack.Leave(this);
            if (player) player.SetMenuOpen(open);
        }

        /// <summary>
        /// Keyboard and gamepad stand on a key only while the player does not walk: on the start key while the question is
        /// open, on the first key of the card while the mouse is free. Walking clears the selection, else the jump button of
        /// the gamepad (it confirms in menus) would press "leave".
        /// </summary>
        private void FollowFocus()
        {
            bool free = !player || !player.Captured, shown = StartOpen;
            if (free == pointerFree && shown == startShown) return;
            var events = EventSystem.current;
            if (!events) return;
            pointerFree = free;
            startShown = shown;
            events.SetSelectedGameObject(!free ? null : shown ? startKey.Object : inviteKey.Object.activeSelf ? inviteKey.Object : leaveKey.Object);
        }

        private void RefreshHud(float now)
        {
            nextHud = now + .2f;
            if (language != Localization.Revision || hints != InputHints.Revision)
            {
                language = Localization.Revision;
                hints = InputHints.Revision;
                lobbyWindow.SetTitle(Localization.Text("lobby.title"));
                inviteKey.SetText(Localization.Text("lobby.invite"));
                leaveKey.SetText(Localization.Text("lobby.leave"));
                startWindow.SetTitle(Localization.Text("lobby.startTitle"));
                startSlot.text = Localization.Format("title.slotName", Core.SaveSlots.Active + 1);
                startState.text = Localization.Text(slotUsed ? "lobby.slotUsed" : "title.slotEmpty");
                startKey.SetText(Localization.Text(slotUsed ? "lobby.load" : "lobby.new"));
                startBack.SetText(Localization.Text("lobby.back"));
                string interact = InputHints.Chip("Player/Interact");
                consoleSign.text = Localization.Format("frame.lobbyConsole", interact);
                // Only the keyboard frees the mouse (RadialPlayer reads Esc directly).
                string free = InputHints.Raw(GuideKey.Pause, InputScheme.KeyboardMouse);
                hint.text = UiText.Keys((CrewSession.Hosting ? Localization.Format("frame.lobbyHost", interact, free)
                    : Localization.Format("frame.lobbyGuest", free)) + Localization.Format("frame.lobbyEmote", InputHints.Raw(GuideKey.Emote)));
            }
            string session = !online ? Localization.Text("lobby.offline")
                : !CrewSession.Hosting ? Localization.Text(CrewSession.OverSteam ? "lobby.guestSteam" : "lobby.guestLan")
                : CrewSession.OverSteam ? Localization.Text("lobby.hostSteam") : Localization.Format("lobby.hostLan", ExpeditionCrew.Port);
            lobbyWindow.SetStatus(session, online ? CasingKit.LampOk : CasingKit.Track, false);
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
            string text = taken ? name : Localization.Text("lobby.empty");
            if (seatNames[seat].text != text) seatNames[seat].text = text;
            seatNames[seat].color = taken ? CasingKit.Cream : CasingKit.Dim;
            CasingKit.SetLamp(seatLamps[seat], taken ? CasingKit.LampOk : CasingKit.Track, false);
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
