using System;
using System.Collections.Generic;
using System.IO;
using PlanetHarvest.Art;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Net;
using PlanetHarvest.Player;
using PlanetHarvest.Voxel;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PlanetHarvest.Core
{
    [Serializable]
    internal sealed class CrewPacket
    {
        public string kind, world;
        public Vector3 position, eye, forward;
        public Quaternion rotation;
        public DrillProfile profile;
        public int choice, epoch;
        /// <summary>Station.CrewLocation of the sender; aboard the station position/rotation are station-local.</summary>
        public int location;
        public Vector3Int contact;
        /// <summary>Placement requests: aimed ground point (planet-local), its normal (planet-local) and yaw in degrees.</summary>
        public Vector3 target, normal;
        public float yaw;
        /// <summary>
        /// Robot orders: "robot_place" and "robot_move" carry the zone address (<see cref="Machines.RobotZone.Packed"/>),
        /// "robot_config" the zone size in <see cref="zone"/>; all three the depth (m, 0 = unlimited) and the material filter.
        /// "build" and "build_air": id, device and outlet of the source a new chain draws from (id 0 = none).
        /// </summary>
        public int zone, depth, filter;
        /// <summary>Host → guest notice: localization key in <see cref="world"/>, argument here.</summary>
        public string text;
        /// <summary>"hello": the guest's save version (<see cref="ExpeditionSnapshot.CurrentVersion"/>); "reject": the host's.</summary>
        public int version;
        /// <summary>"world": the seat the host gave this guest (1–3, <see cref="CrewRoster"/>).</summary>
        public int seat;
        /// <summary>"hello": the guest's id (Steam id as text, empty on LAN) and display name.</summary>
        public string id, name;
        public ExpeditionSnapshot state;
        /// <summary>
        /// "cut": planet-local cells of the use beyond contact and start, at most <see cref="AlienToolRules.ShotPoints"/>:
        /// the bends of an arc strike (plasma lash 3) or the cells marked for a multi grab (gravity grapple 3). Empty for
        /// every other packet; the host checks each point and applies the same rules as for its own use.
        /// </summary>
        public Vector3[] points;
        /// <summary>
        /// Host → guest ("world", "update"): compact display state of every drone (Plan §7), sent only when it changed
        /// (<see cref="droneFrame"/> &gt; 0); otherwise empty and the guest keeps its last list.
        /// </summary>
        public global::PlanetHarvest.Drones.DroneView[] drones;
        /// <summary>Running number of the drone list; 0 = no drone list in this packet (unchanged).</summary>
        public int droneFrame;
        /// <summary>
        /// Host → guest ("world", "update"): number of the beam network's layout. <see cref="beamLayout"/>: the state carries
        /// the whole network; otherwise <see cref="beamContent"/> holds what changed in its chains (empty = nothing).
        /// </summary>
        public int beamStamp;
        public bool beamLayout;
        public string beamContent;
        /// <summary>"pose": what the sender's hands show (<see cref="ExpeditionCrew.ActHolding"/> | <see cref="ExpeditionCrew.ActWorking"/> …).</summary>
        public int act;
        /// <summary>
        /// Host → guest ("update", once a second): states, rates and totals of the logistics overview
        /// (<see cref="PlanetHarvest.Logistics.LogisticsStats.Format"/>, #301); empty in every other update.
        /// </summary>
        public string logisticsStats;
        /// <summary>
        /// Host → guest ("update"): plants that fell since the last update as pairs of sector and index
        /// (<see cref="Planets.Flora.PlantId"/>); empty without one. The whole set travels only with "world".
        /// </summary>
        public int[] felled;
        /// <summary>
        /// Host → guest ("update"): how the ground mined in this update came apart (<see cref="BreakNote"/>), at most
        /// <see cref="GroundBreakQueue.MostNotes"/>. Effect only; cells without a note crumble.
        /// </summary>
        public BreakNote[] breaks;
        /// <summary>
        /// Host → guest ("table"): state of a running game table (<see cref="Fun.ITableGame.Write"/>); the building is in
        /// <see cref="choice"/>, the crew seats of both sides in <see cref="contact"/>, the inputs the host used in
        /// <see cref="target"/> and <see cref="normal"/>. Display only (#547).
        /// </summary>
        public float[] table;
        /// <summary>
        /// Host → guest ("update"): bits of the parts of <see cref="state"/> that were left out because they did not change
        /// since the last update (<see cref="CrewSections"/>); the guest keeps its copy. 0 = everything is carried ("world").
        /// </summary>
        public int same;
        /// <summary>Host → guest ("world", "update"): the crew shut the cupola of the station at its switch. Display only, never saved (#636).</summary>
        public bool cupolaShut;
    }

    /// <summary>Host verdict on a guest's "hello" (<see cref="ExpeditionCrew.CheckHello"/>).</summary>
    public enum HelloVerdict { Accepted, NotHello, OtherVersion, OtherWorld }

    public sealed partial class ExpeditionCrew : MonoBehaviour
    {
        /// <summary>
        /// Pure handshake rule: only a "hello" of the same game version (save and network format) and the same world is
        /// accepted. The version is checked first, so an older build gets the clear version message.
        /// </summary>
        public static HelloVerdict CheckHello(string kind, string guestWorld, int guestVersion, string hostWorld, int hostVersion)
        {
            if (kind != "hello") return HelloVerdict.NotHello;
            if (guestVersion != hostVersion) return HelloVerdict.OtherVersion;
            if (guestWorld != hostWorld) return HelloVerdict.OtherWorld;
            return HelloVerdict.Accepted;
        }

        /// <summary>Seconds the host keeps a refused guest connected so the "reject" packet arrives before it drops.</summary>
        public const float RejectSeconds = 1;
        public const int Port = 24781;
        /// <summary>
        /// Seconds a new link may take until its "hello" (host) or its world (guest). Links of a session that changes scene
        /// (lobby → planet) get <see cref="SessionHandshakeSeconds"/>: the planet loads first on both sides.
        /// </summary>
        public const float HandshakeSeconds = 15, SessionHandshakeSeconds = 60;
        private EarthMining miner;
        /// <summary>Crew transport (TCP for LAN and tests, Steam P2P for sessions); never null after Initialize.</summary>
        private ICrewTransport link;
        /// <summary>Seat book (host and solo): who holds which guest seat, present or away.</summary>
        private readonly CrewRoster roster = new CrewRoster();
        /// <summary>
        /// Every other crew member by seat (index = seat). The host keeps guest seats 1–3 here (index 0 unused); a guest
        /// keeps the host (0) and its fellow guests (its own seat unused).
        /// </summary>
        private readonly CrewMember[] members = new CrewMember[CrewRoster.MaxPlayers];
        /// <summary>Host: open links that did not say "hello" yet (or were refused and wait for their drop).</summary>
        private readonly List<PendingPeer> pendingPeers = new List<PendingPeer>(CrewRoster.MaxPlayers);
        private readonly List<int> peerScratch = new List<int>(CrewRoster.MaxPlayers);

        private sealed class PendingPeer
        {
            public int Peer;
            public float Deadline, DropAt = -1;
            public string Message;
            /// <summary>A guest still in the lobby room was told to load the planet (late join).</summary>
            public bool Started;
        }

        public const float GuestSlack = .05f;
        /// <summary>Seconds a continuous cut of a guest keeps running after the last "suck" intent.</summary>
        public const float SuckTimeout = .3f;
        private readonly List<Vector3Int> pendingCells = new List<Vector3Int>();
        /// <summary>Host: plants that fell since the last update (sector, index, sector, index …).</summary>
        private readonly List<int> pendingPlants = new List<int>();
        private Planets.Flora.FloraState flora;
        /// <summary>Updates with more mined cells than this send them as a chunk delta.</summary>
        public const int BulkCells = 256;
        /// <summary>Guest: chunk groups of the join snapshot received so far.</summary>
        private readonly List<Vector3Int> terrainCells = new List<Vector3Int>();
        private int terrainEpoch = -1, terrainReceived;
        /// <summary>Chunks per terrain packet of the join snapshot.</summary>
        public const int ChunksPerTerrainPacket = 256;
        /// <summary>Diagnostics: bytes of the last join snapshot (terrain packets plus world packet).</summary>
        public long LastWorldBytes { get; private set; }
        /// <summary>
        /// Host: revisions of build sites and salvage capsules the guests have; updates carry them only when changed. All
        /// guests get every update, so one set of revisions serves them all; a join leaves it alone while other guests are
        /// linked (the next update may repeat unchanged parts, which a guest applies as they are).
        /// </summary>
        private int sentSites = -1, sentCapsules = -1;
        /// <summary>Host: layout and content revisions of the buildings the guests have (updates carry them only when changed).</summary>
        private int sentBuildings = -1, sentContent = -1;
        /// <summary>Host: revision of the construction modules the guests have (updates carry them only after a change).</summary>
        private int sentModules = -1;
        /// <summary>Host: revision of the finished excavation sites the guests have.</summary>
        private int sentDigs = -1;
        /// <summary>Layout of the beam network the guests have, and when a further change may be sent.</summary>
        private int sentBeams = -1;
        private float nextBeamLayout;
        /// <summary>Host: drone views of this tick and the list the guests have (updates carry drones only after a change).</summary>
        private readonly List<global::PlanetHarvest.Drones.DroneView> droneViews = new List<global::PlanetHarvest.Drones.DroneView>(12);
        private readonly List<global::PlanetHarvest.Drones.DroneView> sentDroneViews = new List<global::PlanetHarvest.Drones.DroneView>(12);
        /// <summary>Host: running drone list number; next time a moving drone may be resent (state changes go at once).</summary>
        private int droneFrame;
        /// <summary>Next update that carries the logistics statistic (host).</summary>
        private float nextStats;
        private float nextDroneMove;
        /// <summary>Seconds between two drone lists that only carry movement (the guest interpolates in between).</summary>
        public const float DroneMoveSeconds = .2f;
        /// <summary>Host: which parts of the running state the guests hold; guest: its copies of them.</summary>
        private readonly CrewSectionsSent sentSections = new CrewSectionsSent();
        private readonly CrewSectionsHeld heldSections = new CrewSectionsHeld();
        private Material suit;
        private Rigidbody body;
        private RadialPlayer mover;
        private float nextTick;
        /// <summary>Guest: the host's world arrived (this machine plays in the host's expedition).</summary>
        private bool ready;
        private int epoch;
        private float handshakeDeadline;
        private ExpeditionSnapshot priorSolo;
        private bool previousBackground;
        public bool IsGuest => priorSolo != null;
        public bool Hosting => link != null && link.Hosting;
        /// <summary>Linked with a crew: a guest got the host's world, or a host has at least one guest in its world.</summary>
        public bool Paired => IsGuest ? ready : ReadyGuests > 0;
        /// <summary>This machine's crew seat: 0 for host and solo, the seat the host gave for a guest.</summary>
        public int LocalSeat { get; private set; }
        public string LinkStatus => UI.Localization.Text(IsGuest ? "crew.guest" : Hosting ? "crew.host" : "crew.solo");
        private string status = "crew.solo", statusArgument;

        /// <summary>Host: guests in the world right now.</summary>
        public int ReadyGuests
        {
            get
            {
                int count = 0;
                for (int seat = 1; seat < CrewRoster.MaxPlayers; seat++) if (members[seat] != null && members[seat].Ready) count++;
                return count;
            }
        }

        /// <summary>Host: guests in the world right now (alias used by the acceptance tests).</summary>
        public int GuestCount => ReadyGuests;

        /// <summary>Crew members in the world right now, this machine included.</summary>
        public int CrewCount
        {
            get
            {
                int count = 1;
                for (int seat = 0; seat < CrewRoster.MaxPlayers; seat++)
                    if (seat != LocalSeat && members[seat] != null && members[seat].Ready) count++;
                return count;
            }
        }

        /// <summary>
        /// Material in every other crew member's backpack, also of members who are away (their packs stay in the
        /// expedition; seats nobody holds are empty). HUD, menus.
        /// </summary>
        public long PartnerLoad
        {
            get
            {
                long sum = 0;
                for (int seat = 0; seat < CrewRoster.MaxPlayers; seat++)
                    if (seat != LocalSeat && members[seat] != null) sum += members[seat].Pack.Amount;
                return sum;
            }
        }

        /// <summary>Another seat (not this machine's) with a linked member, for crew lists.</summary>
        public bool IsLinked(int seat) => seat != LocalSeat && (uint)seat < CrewRoster.MaxPlayers && members[seat] != null && members[seat].Ready;

        /// <summary>The linked member at another seat, or null (display: what it does is in <see cref="CrewMember.Act"/>).</summary>
        internal CrewMember MemberAt(int seat) => IsLinked(seat) ? members[seat] : null;

        /// <summary>Display name of a seat: the member's name, else "Crew n".</summary>
        public string NameOf(int seat)
        {
            string name = seat == LocalSeat ? CrewIdentity.Name : (uint)seat < CrewRoster.MaxPlayers ? members[seat]?.Name : null;
            return string.IsNullOrEmpty(name) ? UI.Localization.Format("crew.seatName", seat + 1) : name;
        }

        /// <summary>Names of the other linked crew members, comma separated (pause menu).</summary>
        public string CrewNames()
        {
            var names = new System.Text.StringBuilder();
            for (int seat = 0; seat < CrewRoster.MaxPlayers; seat++)
            {
                if (!IsLinked(seat)) continue;
                if (names.Length > 0) names.Append(", ");
                names.Append(NameOf(seat));
            }
            return names.ToString();
        }

        /// <summary>
        /// Host: the pack and world position of the guest at <paramref name="seat"/> while it is linked and on the planet
        /// (drift collector, uplink, workshop bay), else null.
        /// </summary>
        internal HarvestInventory PackOnPlanet(int seat, out Vector3 world)
        {
            world = default;
            if (IsGuest || !CrewRoster.IsGuestSeat(seat)) return null;
            var member = members[seat];
            if (member == null || !member.Ready || member.Location != Station.CrewLocation.Planet) return null;
            world = member.Position;
            return member.Pack;
        }

        /// <summary>Diagnostics for profiling: bytes this side has sent and received on the crew link.</summary>
        public long NetworkBytesSent => link.BytesSent;
        public long NetworkBytesReceived => link.BytesReceived;
        /// <summary>Crew link status in the current language (stored as key and argument, translated on read).</summary>
        public string Status
        {
            get => statusReason != null ? UI.Localization.Format(status, UI.Localization.Text(statusReason))
                : statusArgument == null ? UI.Localization.Text(status) : UI.Localization.Format(status, statusArgument);
            private set { status = value; statusArgument = null; statusReason = null; }
        }

        /// <summary>True if the last save, load or link step failed (the menus show the status instead of success).</summary>
        public bool LastFailed => statusReason != null;

        /// <summary>Localization key of the last failure's reason (B-19), or null.</summary>
        public string FailureReason => statusReason;

        private string statusReason;

        private void SetStatus(string key, object argument)
        {
            status = key;
            statusArgument = argument?.ToString();
            statusReason = null;
        }

        /// <summary>
        /// B-19: a failure shows a localized reason; the exception text (German developer text) goes to the log only.
        /// </summary>
        private void SetFailure(string key, Exception error, LoadErrorText.Context context)
        {
            Debug.LogWarning($"[Crew] {key}: {error}");
            status = key;
            statusArgument = null;
            statusReason = LoadErrorText.KeyFor(error, context);
            if (context == LoadErrorText.Context.Save) Audio.SoundBoard.Play(Audio.SoundId.SaveFailed);
        }
        /// <summary>Manual save and autosave of the active slot (<see cref="SaveSlots"/>; slot 0 = the files before slots).</summary>
        public string SavePath => SaveSlots.SavePath(Folder, SaveSlots.Active);
        private string AutoPath => SaveSlots.AutoPath(Folder, SaveSlots.Active);
        /// <summary>The test world keeps its saves in a folder of its own, away from the player's.</summary>
        private static string Folder => TestGround.Active ? TestGround.SaveFolder : SaveSlots.Folder;

        internal void Initialize(EarthMining mining)
        {
            miner = mining;
            // A world started during a test run never writes the real autosave, also after the run lifts the switch while
            // the scene still runs for a frame (only a test's own path override can write).
            startedSuspended = AutosaveSuspended;
            for (int seat = 0; seat < CrewRoster.MaxPlayers; seat++)
            {
                var member = members[seat] = new CrewMember(seat, miner.Equipment.UpgradeCatalog);
                PlaceAtSpawn(member);
            }
            roster.SetHost(CrewIdentity.Id, CrewIdentity.Name);
            body = GetComponent<Rigidbody>();
            mover = miner.GetComponent<RadialPlayer>();
            Attach(new TcpCrewTransport());
            miner.Planet.CellMined += TrackEdit;
            flora = miner.Flora ? miner.Flora.State : null;
            if (flora != null) flora.Removed += TrackPlant;
            previousBackground = Application.runInBackground;
        }

        /// <summary>A fresh member's pose: beside the spawn point, one step further per seat.</summary>
        private void PlaceAtSpawn(CrewMember member)
        {
            Vector3 spawn = miner.Planet.SpawnPosition();
            member.Position = spawn + miner.Planet.transform.right * (2 * Mathf.Max(1, member.Seat));
            member.Rotation = Quaternion.FromToRotation(Vector3.up, (spawn - miner.Planet.transform.position).normalized);
            member.Location = Station.CrewLocation.Planet;
        }

        /// <summary>The link belongs to a <see cref="CrewSession"/> (lobby → planet): ending it ends the session.</summary>
        private bool sessionOwned, sessionLost;
        public bool InSession => sessionOwned;

        private void Start()
        {
            Characters.CharacterProfile.LookChanged += OnLookChanged;
            var session = CrewSession.Adopt();
            if (session != null)
            {
                AdoptSession(session);
                return;
            }
            var args = Environment.GetCommandLineArgs();
            int port = Port;
            for (int i = 0; i + 1 < args.Length; i++)
                if (args[i] == "-harvestPort" && int.TryParse(args[i + 1], out int custom) && custom > 0 && custom < 65536) port = custom;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-harvestHost") Host(port);
                if (args[i] == "-harvestJoin" && i + 1 < args.Length) Join(args[++i], port);
            }
        }

        /// <summary>Guest: how long a note about mined ground counts (a few updates, so the digging of a machine shows without gaps).</summary>
        private const float BreakNoteSeconds = .35f;

        private void TrackEdit(Vector3Int cell)
        {
            if (link.Hosting && ReadyGuests > 0) pendingCells.Add(cell);
        }

        private void TrackPlant(Planets.Flora.PlantId plant)
        {
            if (!link.Hosting || ReadyGuests == 0) return;
            pendingPlants.Add(plant.Sector);
            pendingPlants.Add(plant.Index);
        }

        /// <summary>Position of the crew member nearest to a world point (which way a plant falls on a guest's screen).</summary>
        internal Vector3 NearestCrew(Vector3 world)
        {
            Vector3 best = miner.transform.position;
            for (int seat = 0; seat < CrewRoster.MaxPlayers; seat++)
            {
                var member = members[seat];
                if (seat == LocalSeat || member == null || !member.Ready || member.Location != Station.CrewLocation.Planet) continue;
                if ((member.Position - world).sqrMagnitude < (best - world).sqrMagnitude) best = member.Position;
            }
            return best;
        }

        /// <summary>
        /// Takes over the transport of the lobby session. The host applies its start choice, then waits up to
        /// <see cref="SessionHandshakeSeconds"/> for every guest's hello; a guest greets the host once its planet is ready.
        /// </summary>
        private void AdoptSession(ICrewTransport transport)
        {
            if (CrewSession.Hosting)
            {
                if (CrewSession.LoadSave) Load();
                Attach(transport);
                sessionOwned = true;
                Application.runInBackground = true;
                foreach (int peer in CrewSession.OpenPeers) AddPending(peer, SessionHandshakeSeconds);
                SetStatus("crew.hostCrew", CrewCount);
                return;
            }
            BecomeGuest();
            Attach(transport);
            sessionOwned = true;
            Status = "crew.connecting";
            if (transport.Joined) GreetHost(SessionHandshakeSeconds);
        }

        /// <summary>Leaves the session's link: back to an idle TCP link, the session (and its Steam lobby) ends.</summary>
        private void LeaveSession()
        {
            if (!sessionOwned) return;
            sessionOwned = false;
            sessionLost = false;
            // Detach first, so closing the session raises no events here.
            Attach(new TcpCrewTransport());
            CrewSession.End();
        }

        /// <summary>An accepted Steam invite: save a solo or host game, then end any session of this scene.</summary>
        public void LeaveForInvite()
        {
            if (!IsGuest) SaveAutomatically();
            StopSession();
        }

        /// <summary>
        /// Pause menu and ending screen "title screen": a solo or host game is saved to the slot's autosave, any session
        /// ends, and the planet scene loads again with the title (the title always stands on an untouched world).
        /// Returns false and stays when the save failed, unless <paramref name="evenUnsaved"/> (the player confirmed).
        /// </summary>
        public bool LeaveToTitle(bool evenUnsaved = false)
        {
            if (!IsGuest)
            {
                SaveAutomatically();
                if (LastFailed && !evenUnsaved) return false;
            }
            StopSession();
            Time.timeScale = 1;
            GameBoot.ShowTitle = true;
            UnityEngine.SceneManagement.SceneManager.LoadScene(GameBoot.PlanetScene);
            return true;
        }

        public void Host() => Host(Port);

        /// <summary>Hosts on another TCP port (command line <c>-harvestPort</c>, tests).</summary>
        public void Host(int port)
        {
            if (Hosting || IsGuest) return;
            try
            {
                var tcp = new TcpCrewTransport();
                tcp.Host(port);
                Attach(tcp);
                Application.runInBackground = true;
                SetStatus("crew.waiting", port);
            }
            catch (Exception e) { SetFailure("crew.hostFailed", e, LoadErrorText.Context.Network); }
        }

        public void Join(string address) => Join(address, Port);

        /// <summary>Joins a host on another TCP port (command line <c>-harvestPort</c>, tests).</summary>
        public void Join(string address, int port)
        {
            if (Hosting || IsGuest || string.IsNullOrWhiteSpace(address)) return;
            try
            {
                BecomeGuest();
                var tcp = new TcpCrewTransport();
                Attach(tcp);
                tcp.Join(address.Trim(), port, Time.unscaledTime);
                Status = "crew.connecting";
            }
            catch (Exception e) { StopSession(); SetFailure("crew.joinFailed", e, LoadErrorText.Context.Network); }
        }

        /// <summary>Keeps the solo world for the way back and turns the shared systems into replicas of the host.</summary>
        private void BecomeGuest()
        {
            saves.Flush();
            priorSolo = Capture(true);
            Application.runInBackground = true;
            miner.Elevator.Replica = true;
            miner.Beams.Replica = true;
            miner.Fleet.Replica = true;
            miner.Precision.Replica = true;
            miner.Sweepers.Replica = true;
            // The bay already counts a guest session as replica (Crew.IsGuest); the flag makes it explicit.
            miner.Vehicles.Replica = true;
        }

        public void StopSession()
        {
            link.Dispose();
            LeaveSession();
            if (priorSolo != null) RestoreSolo();
            for (int seat = 0; seat < CrewRoster.MaxPlayers; seat++) Leave(members[seat]);
            pendingPeers.Clear();
            Application.runInBackground = previousBackground;
            Status = "crew.solo";
        }

        private void RestoreSolo()
        {
            var saved = priorSolo;
            priorSolo = null;
            ready = false;
            LocalSeat = CrewRoster.HostSeat;
            miner.Elevator.Replica = false;
            miner.Beams.Replica = false;
            miner.Fleet.Replica = false;
            miner.Precision.Replica = false;
            miner.Sweepers.Replica = false;
            miner.Hub.Replica = false;
            miner.Vehicles.Replica = false;
            for (int seat = 0; seat < CrewRoster.MaxPlayers; seat++) Leave(members[seat]);
            Apply(saved, true, false);
        }

        /// <summary>Makes <paramref name="transport"/> the crew link; the previous one is closed without events.</summary>
        private void Attach(ICrewTransport transport)
        {
            if (link != null)
            {
                link.PeerOpened -= OnOpen;
                link.PeerClosed -= OnClose;
                link.Received -= OnPacket;
                if (link != transport) link.Dispose();
            }
            link = transport;
            pendingPeers.Clear();
            link.PeerOpened += OnOpen;
            link.PeerClosed += OnClose;
            link.Received += OnPacket;
        }

        private void OnOpen(int peer)
        {
            float seconds = sessionOwned ? SessionHandshakeSeconds : HandshakeSeconds;
            if (link.Hosting)
            {
                // The new link has no seat until its "hello" names it (id, name, version, world).
                AddPending(peer, seconds);
                return;
            }
            GreetHost(seconds);
        }

        private void AddPending(int peer, float seconds)
        {
            foreach (var waiting in pendingPeers) if (waiting.Peer == peer) return;
            pendingPeers.Add(new PendingPeer { Peer = peer, Deadline = Time.unscaledTime + seconds });
        }

        /// <summary>Guest: the link to the host is open; ask for the world with this build's version and identity.</summary>
        private void GreetHost(float seconds)
        {
            ready = false;
            handshakeDeadline = Time.unscaledTime + seconds;
            Send(new CrewPacket
            {
                kind = "hello", world = miner.Planet.WorldKey, version = ExpeditionSnapshot.CurrentVersion,
                id = CrewIdentity.Id, name = CrewIdentity.Name
            });
        }

        private void OnClose(int peer)
        {
            if (!IsGuest)
            {
                // Host (or a host that is just stopping): a guest's link ended.
                RemovePending(peer);
                var member = MemberOfPeer(peer);
                if (member == null) return;
                bool wasLinked = member.Ready;
                Leave(member);
                if (wasLinked) SaveAutomatically(true);
                if (!Hosting) return;
                if (ReadyGuests > 0) SetStatus("crew.hostCrew", CrewCount);
                else Status = "crew.rejoin";
                return;
            }
            // Guest: the host left (or this machine is back to its own world).
            ready = false;
            pendingCells.Clear();
            pendingPlants.Clear();
            // No uplink time carries over into the solo world.
            miner.ResetUplinks();
            if (priorSolo != null) RestoreSolo();
            // Not here: this runs inside the transport's own close loop. Update ends the session.
            sessionLost = sessionOwned;
            Application.runInBackground = previousBackground;
            Status = "crew.lost";
        }

        private CrewMember MemberOfPeer(int peer)
        {
            if (peer < 0) return null;
            for (int seat = 1; seat < CrewRoster.MaxPlayers; seat++)
                if (members[seat] != null && members[seat].Peer == peer) return members[seat];
            return null;
        }

        private void RemovePending(int peer)
        {
            for (int i = pendingPeers.Count - 1; i >= 0; i--) if (pendingPeers[i].Peer == peer) pendingPeers.RemoveAt(i);
        }

        /// <summary>
        /// A member leaves this world: off its vehicle, holds and recharges end, its avatar hides. On the host its seat
        /// stays held with backpack and tools (saved, counted in the balance) until it returns.
        /// </summary>
        private void Leave(CrewMember member)
        {
            if (member == null) return;
            bool host = !IsGuest && CrewRoster.IsGuestSeat(member.Seat);
            if (host && member.Ready && miner.Vehicles && miner.Vehicles.RiddenBy(member.Seat) is { } ridden)
            {
                // The seat of a heavy machine lies inside it: who comes back stands beside it (QA-035 F-13).
                if (miner.Vehicles.Driver(ridden) is { } driver && driver)
                {
                    driver.ExitPose(out var beside, out var facing);
                    member.Position = beside;
                    member.Rotation = facing;
                }
                miner.Vehicles.Dismount(member.Seat, member.Position, member.Rotation);
            }
            if (host) roster.Release(member.Seat);
            member.Ready = false;
            member.Peer = -1;
            member.ResetActions();
            // the next player on this seat brings its own look
            member.Look = null;
            member.Act = 0;
            member.GestureSeen = -1;
            if (member.Figure) member.Figure.Apply(Characters.CharacterLook.Default());
            if (member.Avatar) member.Avatar.gameObject.SetActive(false);
        }

        /// <summary>
        /// Host: seats a guest that said a valid "hello" (<see cref="CrewRoster.Claim"/>): its own seat back, a seat
        /// without id, or a fresh seat with starter equipment. False when the crew is full.
        /// </summary>
        private CrewMember Seat(int peer, string id, string name)
        {
            // Steam vouches for the remote SteamID; a hello cannot claim someone else's seat there.
            string vouched = link?.RemoteIdOf(peer);
            if (!string.IsNullOrEmpty(vouched)) id = vouched;
            int seat = roster.Claim(id, name, out var claim);
            if (seat < 0) return null;
            var member = members[seat];
            if (claim == SeatClaim.Fresh)
            {
                member.ResetToStarter(miner.Equipment.UpgradeCatalog);
                PlaceAtSpawn(member);
            }
            member.Id = roster.IdOf(seat);
            member.Name = roster.NameOf(seat);
            member.Peer = peer;
            member.Ready = true;
            member.ResetActions();
            return member;
        }

        /// <summary>
        /// Sends a full world to one member: the mined cells as chunk-group packets of a new epoch, then the world packet
        /// with everything else (save version 9 layout, terrain left out) and the member's seat.
        /// </summary>
        private void SendWorld(CrewMember member, ExpeditionSnapshot state)
        {
            int next = ++epoch;
            member.Epoch = next;
            var parts = ChunkDeltaCodec.EncodeParts(miner.Planet.Data.CellsPerChunk, miner.Planet.Data.Removed, ChunksPerTerrainPacket);
            long bytes = 0;
            foreach (var part in parts)
            {
                var packet = new CrewPacket { kind = "terrain", epoch = next, text = Convert.ToBase64String(part) };
                bytes += packet.text.Length;
                SendTo(member, packet);
            }
            state.terrain = null;
            state.terrainParts = parts.Count;
            // The world carries every site and capsule. With nobody else linked, updates send them again only after a
            // change; guests already linked keep the shared revisions (they have not seen every change yet).
            bool alone = true;
            for (int seat = 1; seat < CrewRoster.MaxPlayers; seat++)
                if (members[seat] != member && members[seat].Ready) alone = false;
            if (alone)
            {
                sentSites = miner.Sites != null ? miner.Sites.Revision : -1;
                sentCapsules = miner.Capsules.Revision;
                sentBuildings = miner.Buildings.Ledger.Revision;
                sentContent = miner.Buildings.Ledger.ContentRevision;
                sentModules = miner.Modules ? miner.Modules.Revision : -1;
                sentDigs = miner.Digs != null ? miner.Digs.Revision : -1;
                sentBeams = state.beamStamp;
                miner.Beams.ContentSent();
            }
            else sentBeams = -1; // The packed content builds on what was sent before, which this guest does not have.
            var world = new CrewPacket { kind = "world", epoch = next, state = state, seat = member.Seat, beamStamp = state.beamStamp, beamLayout = true,
                cupolaShut = miner.Hub.ShuttersShut };
            AttachDrones(world, true, alone);
            // The next update carries every section again: whoever joined starts from this world, the others from the last update.
            sentSections.Forget();
            string json = JsonUtility.ToJson(world);
            bytes += json.Length;
            LastWorldBytes = bytes;
            link.Send(member.Peer, json);
        }

        /// <summary>
        /// Host: every linked guest gets the whole world again (test world, after a reset put mined ground back, which the
        /// running deltas cannot express).
        /// </summary>
        internal void ResendWorld()
        {
            if (IsGuest || ReadyGuests == 0) return;
            var world = Capture(true);
            pendingCells.Clear();
            pendingPlants.Clear();
            for (int seat = 1; seat < CrewRoster.MaxPlayers; seat++)
                if (members[seat].Ready) SendWorld(members[seat], world);
        }

        internal ExpeditionSnapshot Capture(bool full)
        {
            // Running excavations hold blasted material in their overflow until they end; full snapshots (save, join)
            // finish them first so the material balance closes.
            if (full && miner.Excavations) miner.Excavations.CompleteAll();
            // Version 18: build sites and salvage capsules travel in every full state, in updates only after a change
            // (an update without them leaves the guest's copy as it is).
            bool sitesChanged = full || miner.Sites == null || miner.Sites.Revision != sentSites;
            bool capsulesChanged = full || miner.Capsules.Revision != sentCapsules;
            // Buildings travel after a layout or content change (buffer stores fill continuously); the guest checks them
            // against the sites it has when the update leaves the unchanged sites out.
            var ledger = miner.Buildings.Ledger;
            bool buildingsChanged = full || ledger.Revision != sentBuildings || ledger.ContentRevision != sentContent;
            // Version 19: construction modules in every full state (nextModule = the id counter, always ≥ 1), in updates
            // only after a change (nextModule 0 = unchanged).
            var parts = miner.Modules;
            bool modulesChanged = parts != null && (full || parts.Revision != sentModules);
            // Version 32: the finished excavation sites, in updates only after a change (excavatedSent).
            bool digsChanged = miner.Digs != null && (full || miner.Digs.Revision != sentDigs);
            if (!full)
            {
                if (miner.Sites != null) sentSites = miner.Sites.Revision;
                sentCapsules = miner.Capsules.Revision;
                sentBuildings = ledger.Revision;
                sentContent = ledger.ContentRevision;
                if (parts != null) sentModules = parts.Revision;
                if (miner.Digs != null) sentDigs = miner.Digs.Revision;
            }
            // The beam network: whole in every full state and after a change of its layout (at most every half second, a mast
            // that sinks changes it all the time), otherwise only what its chains carry, packed.
            int beamStamp = miner.Beams.StampLayout();
            bool beamsChanged = full || (beamStamp != sentBeams && Time.unscaledTime >= nextBeamLayout);
            string beamContent = null;
            if (!full && beamsChanged)
            {
                sentBeams = beamStamp;
                nextBeamLayout = Time.unscaledTime + .5f;
                miner.Beams.ContentSent();
            }
            else if (!full && beamStamp == sentBeams) beamContent = miner.Beams.CaptureContent();
            var host = WithLocation(MinerSnapshot.Capture(miner.Inventory, miner.Equipment.Tools, miner.Equipment.Upgrades,
                miner.CrewPosition, miner.CrewRotation, miner.Profile), miner.Location, miner.Equipment.Consumables, miner.Equipment.Pins);
            host.seat = CrewRoster.HostSeat;
            host.id = CrewIdentity.Id;
            host.name = CrewIdentity.Name;
            host.online = true;
            host.act = LocalAct();
            return new ExpeditionSnapshot
            {
                sites = sitesChanged && miner.Sites != null ? miner.Sites.Capture() : Array.Empty<Planets.Placement.BuildSiteSnapshot>(),
                nextSite = miner.Sites != null ? miner.Sites.NextId : 0,
                capsules = capsulesChanged ? miner.Capsules.Capture() : null,
                buildings = buildingsChanged ? ledger.Capture() : null,
                modules = modulesChanged ? parts.Capture() : null,
                nextModule = modulesChanged ? parts.NextId : 0,
                precision = miner.Precision.Capture(),
                sweepers = miner.Sweepers.Capture(),
                // Drones (with their buffers, a balance line) travel in full states only; updates carry the views.
                drones = full && miner.Drones ? miner.Drones.Capture() : null,
                workshopGrant = miner.WorkshopGrant,
                excavated = digsChanged ? miner.Digs.Capture() : Array.Empty<int>(),
                excavatedSent = digsChanged,
                version = ExpeditionSnapshot.CurrentVersion, world = miner.Planet.WorldKey,
                // Large excavations (dynamite, giant machines) travel as a compact chunk delta instead of a cell list
                // (~43 bytes per cell as JSON, QA-001); the guest applies both forms additively.
                removed = full || pendingCells.Count > BulkCells ? Array.Empty<Vector3Int>() : pendingCells.ToArray(),
                terrain = full ? Convert.ToBase64String(miner.Planet.Data.EncodeRemoved())
                    : pendingCells.Count > BulkCells
                        ? Convert.ToBase64String(ChunkDeltaCodec.Encode(miner.Planet.Data.CellsPerChunk, pendingCells)) : null,
                host = host,
                // Version 23: every held guest seat, also of members who are away (their packs stay in the balance).
                guests = CaptureGuests(),
                stationPhase = miner.Hub.Phase,
                // Mid-sink saves and joins use the target depth (loading lands there directly), saves during the warning
                // the current depth: the anchor pillar is not released yet (B-10).
                platformDrop = miner.Elevator.PlatformSavedDrop,
                developer = DeveloperMode.Tainted,
                finaleDone = miner.FinaleDone,
                playSeconds = miner.PlaySeconds,
                vehicles = miner.Vehicles.Capture(full),
                freight = miner.Elevator.Freight.Capture(),
                logistics = beamsChanged ? miner.Beams.Capture() : null,
                beamStamp = beamStamp, beamContent = beamContent,
                fleet = miner.Fleet.Capture(),
                waterWorks = miner.Water.Capture(),
                licenses = miner.Licenses.Capture(),
                // Version 32: the felled plants whole only in a full state; updates carry the new ones (CrewPacket.felled).
                flora = full && flora != null ? flora.Capture() : null,
                plantBiomass = miner.PlantBiomass
            };
        }

        /// <summary>Host and solo: the held guest seats in ascending order.</summary>
        private MinerSnapshot[] CaptureGuests()
        {
            int count = roster.HeldGuests;
            if (count == 0) return Array.Empty<MinerSnapshot>();
            var list = new MinerSnapshot[count];
            int index = 0;
            for (int seat = 1; seat < CrewRoster.MaxPlayers; seat++)
            {
                if (!roster.IsHeld(seat)) continue;
                var member = members[seat];
                var state = WithLocation(MinerSnapshot.Capture(member.Pack, member.Tools, member.Upgrades, member.Position,
                    member.Rotation, member.Profile), member.Location, member.Consumables, member.Pins);
                state.seat = seat;
                state.id = roster.IdOf(seat);
                state.name = roster.NameOf(seat);
                state.online = member.Ready;
                state.act = member.Act;
                list[index++] = state;
            }
            return list;
        }

        /// <summary>
        /// Host: puts the drone views into a packet when they changed since the last list the guests got (a state, target,
        /// count or hangar change goes at once; pure movement at most every <see cref="DroneMoveSeconds"/>). A world
        /// packet always carries them; it only moves the shared baseline when <paramref name="track"/> (nobody else linked).
        /// </summary>
        private void AttachDrones(CrewPacket packet, bool always, bool track = true)
        {
            if (!miner.Drones) return;
            miner.Drones.CaptureViews(droneViews);
            bool changed = always || droneViews.Count != sentDroneViews.Count;
            bool moved = false;
            for (int i = 0; !changed && i < droneViews.Count; i++)
            {
                var now = droneViews[i];
                var sent = sentDroneViews[i];
                if (now.hangar != sent.hangar || now.slot != sent.slot || now.state != sent.state || now.target != sent.target ||
                    (now.aim - sent.aim).sqrMagnitude > .25f)
                    changed = true;
                else if ((now.position - sent.position).sqrMagnitude > .0025f) moved = true;
            }
            if (!changed && !(moved && Time.unscaledTime >= nextDroneMove)) return;
            if (track)
            {
                nextDroneMove = Time.unscaledTime + DroneMoveSeconds;
                sentDroneViews.Clear();
                sentDroneViews.AddRange(droneViews);
            }
            packet.drones = droneViews.ToArray();
            if (++droneFrame <= 0) droneFrame = 1;
            packet.droneFrame = droneFrame;
        }

        private static MinerSnapshot WithLocation(MinerSnapshot state, Station.CrewLocation location, Consumables consumables = null,
            HotbarPins pins = null)
        {
            state.location = (int)location;
            if (consumables != null) state.consumables = consumables.Capture();
            // Version 19: the player's own hotbar pins (null without pins, else one id per slot).
            if (pins != null) state.hotbarPins = pins.Capture();
            return state;
        }

        private void Apply(ExpeditionSnapshot state, bool full, bool guest)
        {
            var program = miner.Elevator.Freight.Program;
            int written = state.version;
            state.Upgrade(program, miner.Rules.Upgrades, miner.Rules.Water.LakeCubicMetres * HarvestInventory.CubicMetre,
                miner.Planet && miner.Planet.Earth != null ? miner.Planet.Earth.SeaIndex : -1);
            // Buildings and modules of an update that leaves the unchanged sites out are checked against the sites this side has.
            if (!full && miner.Sites != null && ((state.buildings != null && state.buildings.nextId > 0) || state.nextModule > 0) &&
                (state.sites == null || state.sites.Length == 0))
                state.knownSites = miner.Sites.Capture();
            state.Validate(miner.Planet, miner.Rules, full);
            var local = guest ? state.GuestAt(LocalSeat) : state.host;
            if (local == null) throw new InvalidDataException("Crewplatz fehlt.");
            // B-12: a full state replaces the world; nothing of the old one may keep running into it.
            if (full) miner.CancelTransientWork();
            var cells = state.Cells(miner.Planet);
            if (full || cells.Length > 0) miner.Planet.ApplyCells(cells, full);
            // Felled plants with the mined ground they stand on and before the sites and buildings that clear their own ground.
            if (full && flora != null) flora.Restore(state.flora);
            miner.PlantBiomass = state.plantBiomass;
            local.Apply(miner.Inventory, miner.Equipment.Tools, miner.Equipment.Upgrades);
            miner.Equipment.Consumables.Restore(local.consumables);
            // Hotbar pins (version 19) are personal: a full state (load, join, back to solo) sets every player's pins; an
            // update leaves them alone (a guest applies its own changes at once, the host only keeps a copy for its save).
            if (full) miner.Equipment.Pins.Restore(local.hotbarPins);
            if (guest) OwnToolOut = (local.act & ActToolOut) != 0;
            if (guest) ApplyCrewView(state, full);
            else if (full) ApplyCrew(state);
            if (guest) { miner.Hub.Replica = true; miner.Hub.FollowPhase(state.stationPhase); if (full) miner.Hub.Snap(); }
            else if (full) { miner.Hub.SetPhase(state.stationPhase); miner.Hub.ShutCupola(false, true); }
            miner.Elevator.Freight.Restore(state.freight);
            if (full) miner.Elevator.SnapContainers();
            if (full || guest) miner.Elevator.RestorePlatform(state.platformDrop, full);
            if (full && state.developer) DeveloperMode.Tainted = true;
            // Ore compartment: MinerSnapshot.Apply grows an over-full pack to its contents; it returns to its base capacity
            // plus reserve (never below the contents, no material is touched).
            miner.RefreshPack();
            // Finished expeditions load (or join) without replaying the cutscene; updates leave it to the "finale" packet.
            if (full) miner.RestoreFinale(state.finaleDone);
            if (full) miner.RestorePlayTime(state.playSeconds);
            if (full || state.logistics != null)
            {
                miner.Beams.Restore(state.logistics);
                if (guest) miner.Beams.LayoutReceived(state.beamStamp);
            }
            else miner.Beams.ApplyContent(state.beamStamp, state.beamContent);
            miner.Fleet.Restore(state.fleet);
            miner.Precision.Restore(state.precision);
            miner.Sweepers.Restore(state.sweepers);
            miner.Water.Restore(state.waterWorks);
            miner.Licenses.Restore(state.licenses);
            miner.Buildings.RefreshWater();
            // A loaded or joined game shows its water lines at once; updates let the surfaces follow smoothly.
            if (full && miner.Landscape) miner.Landscape.SnapWater();
            miner.Vehicles.Restore(state.vehicles, full);
            // Version 18: sites (none = site 0 at the elevator), capsules and the grant. Updates without sites or capsules
            // (unchanged on the host) keep the current copy; a capsule state always has nextId ≥ 1 when it was sent.
            if (full || (state.sites != null && state.sites.Length > 0)) miner.RestoreSites(state.sites, state.nextSite);
            if (full) miner.Capsules.Restore(state.capsules);
            else if (state.capsules != null && state.capsules.nextId > 0) miner.Capsules.Restore(state.capsules);
            // Version 19: construction modules after their sites and before the buildings that stand on their decks. A full
            // state without them (older saves) has none; an update without them (nextModule 0) leaves them as they are.
            if (miner.Modules)
            {
                if (state.nextModule > 0) miner.Modules.Restore(state.modules, state.nextModule);
                else if (full) miner.Modules.Restore(null, 1);
            }
            // Grid buildings after their sites. A save without them (older version 18) has none; an update without them
            // (nextId 0 after JSON) is unchanged; an update with the same layout only replaces the stored material.
            if (full) miner.Buildings.Restore(state.buildings != null && state.buildings.nextId > 0 ? state.buildings : null);
            else if (state.buildings != null && state.buildings.nextId > 0) miner.Buildings.Restore(state.buildings, guest);
            // Drones after the buildings: the host registers the hangars of the ledger first, then the saved drones (a
            // save without drones has none); a guest only shows them. Updates carry the views in the packet instead.
            if (full && miner.Drones) miner.Drones.Restore(state.drones, guest);
            miner.RestoreWorkshopGrant(state.workshopGrant);
            // Finished excavation sites: their ruins stand awake at once. A finish while playing came with its "site" packet.
            if (full || state.excavatedSent) miner.RestoreExcavated(state.excavated, full);
            if (full)
            {
                miner.Profile = local.profile;
                miner.PlaceSaved((Station.CrewLocation)local.location, local.position, local.rotation);
            }
            else if (guest && local.location != (int)miner.Location)
                miner.ArriveAt((Station.CrewLocation)local.location); // the host granted a teleport
            // Tools, consumables and pins of a full state show on the fixed hotbar at once (not one frame later).
            if (full) miner.ComposeHotbar();
            miner.Equipment.Refresh(miner.Inventory);
            if (full) miner.ResetUplinks();
            // Save version 16 → 17 (host and solo): the refund of the old tool levels and boni is shown once; 17 → 18 adds
            // the workshop grant of saves with two contracts (one toast for both).
            if (full && !guest && (state.migrationRefund > 0 || state.migrationGrant > 0))
            {
                string refund = state.migrationRefund > 0 ? UI.Localization.Format("save.migratedRefund", state.migrationRefund) : null;
                string grant = state.migrationGrant > 0 ? UI.Localization.Format("save.migratedGrant", state.migrationGrant) : null;
                miner.Notify(refund != null && grant != null ? refund + "  ·  " + grant : refund ?? grant);
            }
            // Save version 33 → 34 (host and solo): the sea bed carries plants now; what already stands there keeps bare ground.
            if (full && !guest && written < 34) miner.ClearSeabedUnderOldEquipment();
            RefreshAvatars();
        }

        /// <summary>
        /// Host and solo, full state: the saved crew seats and their members. Seats the save does not hold start fresh
        /// (empty pack, starter equipment); nobody is linked afterwards (<see cref="Load(string)"/> seats linked guests again).
        /// </summary>
        private void ApplyCrew(ExpeditionSnapshot state)
        {
            roster.Clear();
            roster.SetHost(CrewIdentity.Id, CrewIdentity.Name);
            for (int seat = 1; seat < CrewRoster.MaxPlayers; seat++)
            {
                var member = members[seat];
                Leave(member);
                var saved = state.GuestAt(seat);
                if (saved == null)
                {
                    member.ResetToStarter(miner.Equipment.UpgradeCatalog);
                    PlaceAtSpawn(member);
                    member.Id = member.Name = string.Empty;
                    continue;
                }
                roster.Restore(seat, saved.id, saved.name);
                ApplyMember(member, saved, true);
            }
        }

        /// <summary>Guest: the host and the fellow guests as the host sees them (packs, poses, who is linked).</summary>
        private void ApplyCrewView(ExpeditionSnapshot state, bool full)
        {
            for (int seat = 0; seat < CrewRoster.MaxPlayers; seat++)
            {
                if (seat == LocalSeat) continue;
                var member = members[seat];
                var shown = seat == CrewRoster.HostSeat ? state.host : state.GuestAt(seat);
                if (shown == null)
                {
                    member.Ready = false;
                    member.Pack.Empty();
                    if (member.Avatar) member.Avatar.gameObject.SetActive(false);
                    continue;
                }
                ApplyMember(member, shown, full);
                member.Ready = seat == CrewRoster.HostSeat || shown.online;
                member.Act = shown.act & ActMask;
            }
        }

        private static void ApplyMember(CrewMember member, MinerSnapshot saved, bool full)
        {
            saved.Apply(member.Pack, member.Tools, member.Upgrades);
            member.Consumables.Restore(saved.consumables);
            if (full) member.Pins.Restore(saved.hotbarPins);
            member.Position = saved.position;
            member.Rotation = saved.rotation;
            member.Profile = saved.profile;
            member.Location = (Station.CrewLocation)saved.location;
            member.Id = saved.id ?? string.Empty;
            member.Name = saved.name ?? string.Empty;
            // Ore compartment of the member's pack: back to its base capacity plus reserve (no material is touched).
            member.Pack.Fit(member.Upgrades.Capacity, member.Upgrades.Skills.OreCompartmentShare);
            if (full) member.ResetActions();
        }

        public void Save()
        {
            Save(SavePath);
            if (status == "crew.saved") Audio.SoundBoard.Play(Audio.SoundId.SaveDone);
        }

        // ---------------------------------------------------------------- autosave (B-11)
        /// <summary>
        /// Tests set this so no PlayMode run writes the real autosave in the editor's save folder; a test that checks the
        /// autosave clears it and points <see cref="AutosavePathOverride"/> at a temporary file.
        /// </summary>
        public static bool AutosaveSuspended
        {
            // An environment variable of the process, not a static field: entering play mode reloads the scripting domain
            // (static fields start over), the process environment stays. Test runs therefore stay suspended in play mode.
            // Read once per domain and kept in a field: the autosave check asks every frame.
            get => suspended ??= Environment.GetEnvironmentVariable(SuspendVariable) == "1";
            set
            {
                Environment.SetEnvironmentVariable(SuspendVariable, value ? "1" : null);
                suspended = value;
            }
        }

        private static bool? suspended;
        private const string SuspendVariable = "PLANET_HARVEST_NO_AUTOSAVE";

        private bool startedSuspended;

        public static string AutosavePathOverride
        {
            // Kept in a field like AutosaveSuspended ("" = read, none set).
            get
            {
                pathOverride ??= Environment.GetEnvironmentVariable(OverrideVariable) ?? string.Empty;
                return pathOverride.Length == 0 ? null : pathOverride;
            }
            set
            {
                Environment.SetEnvironmentVariable(OverrideVariable, string.IsNullOrEmpty(value) ? null : value);
                pathOverride = value ?? string.Empty;
            }
        }

        private static string pathOverride;

        private const string OverrideVariable = "PLANET_HARVEST_AUTOSAVE_PATH";
        public AutosavePolicy Autosave { get; } = new AutosavePolicy();
        private int seenContracts = -1;
        private UI.EarthHud hud;

        private bool AutosaveBlockedByTests => AutosaveSuspended || (startedSuspended && string.IsNullOrEmpty(AutosavePathOverride));

        /// <summary>
        /// Every write to the autosave slot goes through here (interval, contract, guest left, host quits), so a test run
        /// never touches the real file. <paramref name="background"/>: the game goes on while the file is packed and written;
        /// only for callers that neither read the file nor need the result right away.
        /// </summary>
        private void SaveAutomatically(bool background = false, bool announce = false)
        {
            if (AutosaveBlockedByTests || TestGround.Active) return;
            // Under the title screen stands an untouched world, not the slot's expedition: saving it (a Steam invite
            // accepted on the title) would put an empty state in front of the player's save.
            if (miner && miner.TitleOpen) return;
            string path = string.IsNullOrEmpty(AutosavePathOverride) ? AutoPath : AutosavePathOverride;
            if (background && !IsGuest) SaveInBackground(path, announce);
            else Save(path);
        }

        /// <summary>
        /// Autosaves in the making. Every way that reads a save, writes one at once or leaves the scene waits for them first
        /// (<see cref="FlushSaves"/>).
        /// </summary>
        private readonly SaveQueue saves = new SaveQueue();

        /// <summary>Finishes every autosave that is still being written; afterwards the files are complete.</summary>
        public void FlushSaves() => saves.Flush();

        /// <summary>
        /// Captures and checks the state now, then packs and writes it in the background. The captured state shares nothing
        /// with the running game (every system hands out copies). The finished file is swapped in on the main thread, so
        /// the file and the status change together.
        /// </summary>
        private void SaveInBackground(string path, bool announce)
        {
            try
            {
                var state = CaptureSave();
                saves.Enqueue(path, () => ExpeditionSnapshot.WriteTemp(path, state), error =>
                {
                    try
                    {
                        if (error == null) ExpeditionSnapshot.Commit(path);
                    }
                    catch (Exception e) { error = e; }
                    if (error != null) SetFailure("crew.saveFailed", error, LoadErrorText.Context.Save);
                    else if (announce) Status = "crew.autosaved";
                });
                Autosave.Restart();
            }
            catch (Exception e) { SetFailure("crew.saveFailed", e, LoadErrorText.Context.Save); }
        }

        /// <summary>The checked state of a save.</summary>
        private ExpeditionSnapshot CaptureSave()
        {
            var state = Capture(true);
            // #545: who sits is saved standing in front of the seat, so loading never starts inside the furniture.
            if (miner.Fun && miner.Fun.SavePose(out var standing, out var facing))
            {
                state.host.position = standing;
                state.host.rotation = facing;
            }
            foreach (var saved in state.guests)
            {
                if (saved.location != (int)Station.CrewLocation.Planet || Fun.EmoteCode.State(saved.act) != Characters.Emote.SitSeat) continue;
                Fun.FunDriver.StandPoseOf(saved.position, saved.rotation, out var beside, out var heading);
                saved.position = beside;
                saved.rotation = heading;
            }
            // QA-035 F-13: who rides a heavy machine is saved standing beside it (a save parks every vehicle, and the seat
            // lies inside the machine's body).
            if (miner.Vehicles)
            {
                if (miner.Location == Station.CrewLocation.Planet && miner.Vehicles.RiddenBy(miner.RiderId) is { } mine &&
                    miner.Vehicles.Driver(mine) is { } own && own)
                    own.ExitPose(out state.host.position, out state.host.rotation);
                foreach (var saved in state.guests)
                    if (saved.location == (int)Station.CrewLocation.Planet && miner.Vehicles.RiddenBy(saved.seat) is { } theirs &&
                        miner.Vehicles.Driver(theirs) is { } other && other)
                        other.ExitPose(out saved.position, out saved.rotation);
            }
            // B-12: sticks still burning left the stock at the throw; the save keeps them in the thrower's stock.
            AddPendingSticks(state.host, miner.Inventory);
            foreach (var saved in state.guests) AddPendingSticks(saved, members[saved.seat].Pack);
            state.Validate(miner.Planet, miner.Rules, true);
            return state;
        }

        /// <summary>Solo and host: saves through the atomic save path when the policy says so.</summary>
        private void TickAutosave()
        {
            if (!miner || miner.Elevator == null) return;
            if (!hud) hud = miner.GetComponent<UI.EarthHud>();
            if (hud && hud.Settings != null) Autosave.SetInterval(hud.Settings.Settings.autosaveMinutes);
            int contracts = miner.Elevator.Freight.CompletedContracts;
            if (seenContracts >= 0 && contracts > seenContracts) Autosave.ContractCompleted();
            seenContracts = contracts;
            if (AutosaveBlockedByTests) return;
            bool handshake = IsGuest ? link.PeerCount > 0 && !ready : pendingPeers.Count > 0;
            bool blocked = AutosavePolicy.Blocked(IsGuest, miner.Elevator.PlatformAlarm,
                miner.Finale && miner.Finale.Playing,
                miner.TitleOpen || miner.Menu == Mining.FieldMenu.Cutscene || handshake,
                Mining.DynamiteCharge.ActiveCount > 0 || Mining.SingularityCharge.ActiveCount > 0);
            if (!Autosave.Tick(Time.deltaTime, blocked)) return;
            SaveAutomatically(true, true);
        }

        public void Save(string path)
        {
            if (IsGuest) { Status = "crew.hostSaves"; return; }
            if (RefusedOnTestGround("crew.saveFailed", path)) return;
            // This save is written when the call returns; an older autosave must neither overtake it nor share its file.
            saves.Flush();
            try
            {
                ExpeditionSnapshot.Write(path, CaptureSave());
                Status = "crew.saved";
                Autosave.Restart();
            }
            catch (Exception e) { SetFailure("crew.saveFailed", e, LoadErrorText.Context.Save); }
        }

        /// <summary>
        /// The test world (<see cref="TestGround"/>) writes and reads only inside its own folder: the player's saves stay
        /// untouched whatever path is asked for. The refusal shows like a failed save or load with a localized reason.
        /// </summary>
        private bool RefusedOnTestGround(string key, string path)
        {
            if (!TestGround.Active) return false;
            string folder = Path.GetFullPath(TestGround.SaveFolder);
            if (string.Equals(Path.GetDirectoryName(Path.GetFullPath(path)), folder, StringComparison.Ordinal))
            {
                Directory.CreateDirectory(folder);
                return false;
            }
            const string reason = "testworld.foreignSave";
            status = key;
            statusArgument = null;
            statusReason = reason;
            if (miner) miner.Notify(UI.Localization.Text(reason));
            return true;
        }

        private static void AddPendingSticks(MinerSnapshot saved, HarvestInventory pack)
        {
            int pending = Mining.DynamiteCharge.PendingSticks(pack);
            if (pending <= 0 || saved?.consumables == null || saved.consumables.Length <= (int)ConsumableKind.Dynamite) return;
            int slot = (int)ConsumableKind.Dynamite;
            saved.consumables[slot] = Math.Min(Consumables.MaxStack, saved.consumables[slot] + pending);
        }

        public void Load()
        {
            saves.Flush(); // before the times of the two files are compared
            Load(File.Exists(AutoPath) && (!File.Exists(SavePath) ||
                File.GetLastWriteTimeUtc(AutoPath) > File.GetLastWriteTimeUtc(SavePath)) ? AutoPath : SavePath);
        }

        public void Load(string path)
        {
            if (IsGuest) { Status = "crew.hostLoads"; return; }
            if (RefusedOnTestGround("crew.loadFailed", path)) return;
            saves.Flush();
            try
            {
                var state = ExpeditionSnapshot.Read(path);
                // Guests linked right now stay linked: they are seated again in the loaded crew (by id) and get its world.
                var linked = new List<(int peer, string id, string name)>();
                for (int seat = 1; seat < CrewRoster.MaxPlayers; seat++)
                    if (members[seat].Ready) linked.Add((members[seat].Peer, members[seat].Id, members[seat].Name));
                Apply(state, true, false);
                pendingCells.Clear();
                pendingPlants.Clear();
                Autosave.Restart();
                seenContracts = -1;
                foreach (var (peer, id, name) in linked)
                    if (Seat(peer, id, name) == null) Refuse(peer, "crew.full", null);
                if (ReadyGuests > 0)
                {
                    var world = Capture(true);
                    for (int seat = 1; seat < CrewRoster.MaxPlayers; seat++)
                        if (members[seat].Ready) SendWorld(members[seat], world);
                }
                RefreshAvatars();
                if (TestGround.Current) TestGround.Current.Loaded();
                Status = "crew.loaded";
            }
            catch (Exception e) { SetFailure("crew.loadFailed", e, LoadErrorText.Context.Load); }
        }

        public void Request(string kind, int choice, Vector3Int contact = default)
        {
            if (!link.Joined || !ready) return;
            var command = Pose(kind, choice);
            command.contact = contact;
            Send(command);
        }

        /// <summary>
        /// Guest tool use ("cut") with the values the stage needs: <paramref name="value"/> is the heat at the break (charge
        /// tools) or the planned length (phase splitter), <paramref name="start"/> the cell aimed at the press of a sweep,
        /// <paramref name="axis"/> the planet-local axis of a planned tunnel, <paramref name="points"/> the arc bends or
        /// multi grab marks (first <paramref name="pointCount"/>). The host recomputes or clamps every value.
        /// </summary>
        public void RequestTool(Vector3Int contact, float value, bool hasStart, Vector3Int start, Vector3 axis,
            Vector3Int[] points = null, int pointCount = 0)
        {
            if (!link.Joined || !ready) return;
            var command = Pose("cut", hasStart ? 1 : 0);
            command.contact = contact;
            command.yaw = value;
            command.target = start;
            command.normal = axis;
            int count = points == null ? 0 : Mathf.Min(pointCount, Mathf.Min(points.Length, AlienToolRules.ShotPoints));
            if (count > 0)
            {
                // One small array per use (not per frame), like the JSON text of the packet itself.
                command.points = new Vector3[count];
                for (int i = 0; i < count; i++) command.points[i] = points[i];
            }
            Send(command);
        }

        /// <summary>
        /// Guest build request with the full pose: the host checks the same planet-local target, normal and yaw with
        /// the same placement call the guest preview used, and answers with a notice. <paramref name="part"/> says funnel or
        /// mast, <paramref name="source"/> what a new chain draws from, <paramref name="port"/> or <paramref name="endpoint"/>
        /// the target the guest aims at.
        /// </summary>
        public void RequestPlacement(string kind, Vector3 worldTarget, float yaw, Vector3 worldNormal, int port = 0,
            BeamPart part = BeamPart.Auto, BeamLinkRef source = default, int endpoint = 0)
        {
            if (!link.Joined || !ready) return;
            var command = Pose(kind);
            command.choice = port;
            command.target = miner.Planet.transform.InverseTransformPoint(worldTarget);
            command.normal = miner.Planet.transform.InverseTransformDirection(worldNormal);
            command.yaw = yaw;
            // Hopper and mast get the crew's licensed tier from the host (#560); contact.x = Mk IV asks for a hover node (#565).
            // contact.y: bit 0 = a chain started now is a water line (#239), from bit 1 on the part; contact.z = aimed endpoint.
            if (kind == "build" || kind == "build_air")
            {
                command.contact = new Vector3Int(miner.Beams.BuildTier, (miner.Beams.BuildWater ? 1 : 0) | (int)part << 1, endpoint);
                command.zone = source.id;
                command.depth = source.device;
                command.filter = source.outlet;
            }
            Send(command);
        }

        /// <summary>Host: the chain a guest named (stable id plus the node count it saw), or null when it changed or is gone.</summary>
        private BeamLine LineFor(int id, int nodesSeen)
        {
            var line = miner.Beams.FindLine(id);
            return line != null && line.NodeCount == nodesSeen ? line : null;
        }

        /// <summary>
        /// Guest: an intent on one node of a chain ("beam_remove", "beam_select", "beam_branch", "beam_merge"
        /// with the open chain's id as tier, "beam_rule" with the order of the junction as tier). choice = chain id,
        /// contact = (node, node count seen, tier); the host refuses stale requests (the chain changed meanwhile).
        /// </summary>
        public void RequestBeamNode(string kind, BeamLine line, int node, int tier = -1)
        {
            if (!link.Joined || !ready || line == null) return;
            var command = Pose(kind, line.Id);
            command.contact = new Vector3Int(node, line.NodeCount, tier);
            Send(command);
        }

        /// <summary>Guest: a planned route; the host works it out again and builds all of it or nothing.</summary>
        public void RequestRoute(RouteOrder order)
        {
            if (!link.Joined || !ready || order == null) return;
            var command = Pose("route_build");
            command.text = JsonUtility.ToJson(order);
            Send(command);
        }

        /// <summary>Guest: a name for a route.</summary>
        public void RequestRouteName(BeamLine line, string name)
        {
            if (!link.Joined || !ready || line == null) return;
            var command = Pose("route_name", line.Id);
            command.text = BeamNetwork.CleanName(name);
            Send(command);
        }

        /// <summary>Longest order of a route a guest may send (32 points of three written numbers and the fixed fields).</summary>
        private const int MaxRouteText = 4096;

        /// <summary>Host: a guest's planned route or route name.</summary>
        private void HandleRouteIntent(CrewMember m, CrewPacket p)
        {
            if (p.kind == "route_name")
            {
                var line = miner.Beams.FindLine(p.choice);
                if (line == null) Notice(m, "place.gridChanged");
                else miner.Beams.TryNameRoute(line, p.text);
                return;
            }
            if (string.IsNullOrEmpty(p.text) || p.text.Length > MaxRouteText) return;
            RouteOrder order;
            try { order = JsonUtility.FromJson<RouteOrder>(p.text); }
            catch (ArgumentException) { return; }
            if (order == null) return;
            order.tier = BeamTiers.StandingTier(miner.Beams.License);
            miner.BuildRoute(order, m.Seat);
        }

        /// <summary>
        /// Guest: moving a node ("beam_move") or inserting a mast before it ("beam_insert") with the previewed pose
        /// (planet-local target and normal, yaw). contact = (node, node count seen, the guest's build tier).
        /// </summary>
        public void RequestBeamPlacement(string kind, BeamLine line, int node, Vector3 worldTarget, float yaw, Vector3 worldNormal)
        {
            if (!link.Joined || !ready || line == null) return;
            var command = Pose(kind, line.Id);
            command.contact = new Vector3Int(node, line.NodeCount, miner.Beams.BuildTier);
            command.target = miner.Planet.transform.InverseTransformPoint(worldTarget);
            command.normal = miner.Planet.transform.InverseTransformDirection(worldNormal);
            command.yaw = yaw;
            Send(command);
        }

        /// <summary>
        /// Guest: a link intent of the link mode (#233). choice = chain id, contact = (node count seen, a, b), zone = c:
        /// "link_feed"/"link_unfeed" a = device, b = id, c = outlet; "link_target" a = port, b = endpoint; "link_clear".
        /// </summary>
        public void RequestLink(string kind, BeamLine line, int a, int b, int c)
        {
            if (!link.Joined || !ready || line == null) return;
            var command = Pose(kind, line.Id);
            command.contact = new Vector3Int(line.NodeCount, a, b);
            command.zone = c;
            Send(command);
        }

        /// <summary>
        /// Guest: licence of a building or beam stage ("license_buy"): text = upgrade line, choice = the stage, contact.x =
        /// the stage the guest saw as owned (a repeated click buys nothing).
        /// </summary>
        public void RequestLicense(string line, int level, int seen)
        {
            if (!link.Joined || !ready) return;
            var command = Pose("license_buy", level);
            command.text = line;
            command.contact = new Vector3Int(seen, 0, 0);
            Send(command);
        }

        /// <summary>
        /// Guest: a hotbar pin changed ("hotbar_pin"); choice = slot, text = build entry id (empty removes the pin). The
        /// guest has applied it already; the host checks it with the same rule and keeps it for its save.
        /// </summary>
        public void RequestHotbarPin(int slot, string id)
        {
            if (!link.Joined || !ready) return;
            var command = Pose("hotbar_pin", slot);
            command.text = id ?? string.Empty;
            Send(command);
        }

        /// <summary>Guest: take from salvage capsule <paramref name="id"/> (choice); the host checks the reach.</summary>
        public void RequestCapsuleTake(int id) => Request("capsule_take", id);

        /// <summary>
        /// Guest: build ("building_place", choice = BuildingKind) or move ("building_move", choice = building id) a grid
        /// building with the query of its preview. target = aim, normal = view direction (both planet-local), yaw = quarter
        /// turns, contact = (expected cell x, expected cell y, expected site), points = [site direction (planet-local),
        /// (has expected 0/1, expected turns, 0)]. The host checks with the same rules and refuses a different address with
        /// "place.gridChanged" without booking anything.
        /// </summary>
        public void RequestBuilding(string kind, int choice, in Buildings.BuildQuery query)
        {
            if (!link.Joined || !ready) return;
            var command = Pose(kind, choice);
            command.target = query.Aim;
            command.normal = query.View;
            command.yaw = query.Turns;
            command.contact = new Vector3Int(query.Expected.Cell.x, query.Expected.Cell.y, query.Expected.Site);
            // One small array per request (not per frame), like the JSON text of the packet itself.
            command.points = new[] { query.Direction, new Vector3(query.HasExpected ? 1 : 0, query.Expected.Turns, 0) };
            Send(command);
        }

        /// <summary>
        /// Guest: an action on one grid building ("building_remove", "building_upgrade", "building_lower", "building_store", "building_take",
        /// "building_switch"); choice = building id, contact.x = <paramref name="value"/> (upgrade: the level seen; switch: 1 off, 0 on).
        /// </summary>
        public void RequestBuildingAction(string kind, int id, int value = 0) => Request(kind, id, new Vector3Int(value, 0, 0));

        /// <summary>Guest: new rules of sorter <paramref name="id"/> (#238), sent as text.</summary>
        public void RequestSorterConfig(int id, int[] config)
        {
            if (!link.Joined || !ready || config == null) return;
            var command = Pose("building_sorter", id);
            command.text = Buildings.SorterConfigText.Format(config);
            Send(command);
        }

        /// <summary>Guest: new rules of a store ("building_config", the numbers as text, #297).</summary>
        public void RequestBuildingConfig(int id, int[] config)
        {
            if (!link.Joined || !ready || config == null) return;
            var command = Pose("building_config", id);
            command.text = Buildings.BuildingConfigText.Format(config);
            Send(command);
        }

        /// <summary>Guest: new settings of a drone sender ("building_courier", text "target,mask,start,threshold,enabled", #240).</summary>
        public void RequestCourierConfig(int id, int[] config)
        {
            if (!link.Joined || !ready || config == null) return;
            var command = Pose("building_courier", id);
            command.text = Buildings.CourierRules.Format(config);
            Send(command);
        }

        /// <summary>
        /// Guest: build a construction part ("module_place") with the query of its preview. choice = ModuleKind, target = aim
        /// (planet-local), yaw = absolute quarter turns, contact = (expected cell x, expected cell y, expected site), normal =
        /// (level, expected turns, expected edge). The host rebuilds the query with the expected address and checks it with
        /// the same rule (ModuleRules.Check): a different address is refused with "place.gridChanged", nothing is booked.
        /// </summary>
        public void RequestModule(in Construction.ModuleQuery query, Construction.ModuleAddress expected)
        {
            if (!link.Joined || !ready) return;
            var command = Pose("module_place", (int)query.Kind);
            command.target = query.Aim;
            command.yaw = query.Turns;
            command.contact = new Vector3Int(expected.Cell.x, expected.Cell.y, expected.Site);
            command.normal = new Vector3(query.Level, expected.Turns, expected.Edge);
            Send(command);
        }

        /// <summary>Guest: an action on one construction part ("module_remove"); choice = module id.</summary>
        public void RequestModuleAction(string kind, int id) => Request(kind, id);

        /// <summary>
        /// Guest: an action on one robot ("robot_switch", "robot_remove", "robot_recall"); choice = robot index in its fleet,
        /// contact.y = <see cref="RobotFleet"/>.
        /// </summary>
        public void RequestRobot(string kind, RobotFleet fleet, int index) => Request(kind, index, new Vector3Int(0, (int)fleet, 0));

        /// <summary>Guest: "box_move" of robot <paramref name="index"/>'s box to a world ground point (#237).</summary>
        public void RequestBoxMove(RobotFleet fleet, int index, Vector3 world)
        {
            if (!link.Joined || !ready) return;
            var command = Pose("box_move", index);
            command.contact = new Vector3Int(0, (int)fleet, 0);
            command.target = miner.Planet.transform.InverseTransformPoint(world);
            Send(command);
        }

        /// <summary>
        /// Guest: "robot_remove" from the demolish mode with the number of robots its fleet held when the robot was marked
        /// (contact.x = count + 1; 0 = no expectation, the older form). The host refuses a stale count with
        /// "place.gridChanged", so a repeated request never removes a second robot.
        /// </summary>
        public void RequestRobot(string kind, RobotFleet fleet, int index, int expectedCount) =>
            Request(kind, index, new Vector3Int(Mathf.Max(0, expectedCount) + 1, (int)fleet, 0));

        /// <summary>
        /// Guest: place ("robot_place") or move ("robot_move") a robot of a type with the previewed pose and order; choice =
        /// robot index (move), contact.y = <see cref="RobotFleet"/>, target/normal planet-local, yaw in degrees.
        /// </summary>
        public void RequestRobotPlacement(string kind, RobotFleet fleet, int index, in Machines.RobotOrder order, Vector3 worldTarget,
            float yaw, Vector3 worldNormal)
        {
            if (!link.Joined || !ready) return;
            var command = Pose(kind, index);
            command.contact = new Vector3Int(0, (int)fleet, 0);
            command.zone = order.Zone.Packed;
            command.depth = order.Depth;
            command.filter = order.Filter;
            command.target = miner.Planet.transform.InverseTransformPoint(worldTarget);
            command.normal = miner.Planet.transform.InverseTransformDirection(worldNormal);
            command.yaw = yaw;
            Send(command);
        }

        /// <summary>Guest: new zone size, depth and filter ("robot_config"); choice = index, contact.y = <see cref="RobotFleet"/>.</summary>
        public void RequestRobotConfig(RobotFleet fleet, int index, int side, int depth, int filter)
        {
            if (!link.Joined || !ready) return;
            var command = Pose("robot_config", index);
            command.contact = new Vector3Int(0, (int)fleet, 0);
            command.zone = side;
            command.depth = depth;
            command.filter = filter;
            Send(command);
        }

        /// <summary>
        /// Guest driving a heavy vehicle: steer, throttle and pitch/floor axes plus the flags of
        /// <see cref="Vehicles.HeavyControl.Flags"/> (dig, strafe); the host simulates.
        /// </summary>
        public void RequestDrive(Vector3 axes, int flags)
        {
            if (!link.Joined || !ready) return;
            var command = Pose("vehicle_drive", flags);
            command.target = axes;
            Send(command);
        }

        /// <summary>Host → every linked guest: a notice (localization key); ignored without guests.</summary>
        internal void NoticeGuests(string key, object argument = null)
        {
            if (!link.Hosting || ReadyGuests == 0) return;
            SendToLinked(NoticePacket(key, argument));
        }

        /// <summary>
        /// Host → the crew member at <paramref name="seat"/>: a notice (localization key, arguments joined by '|'). The
        /// local player is told by the caller (EarthMining.NoticeTo); unlinked seats get nothing.
        /// </summary>
        internal void NoticeTo(int seat, string key, object argument = null)
        {
            if (!link.Hosting || !CrewRoster.IsGuestSeat(seat) || !members[seat].Ready) return;
            Notice(members[seat], key, argument);
        }

        /// <summary>Host → the linked guest whose backpack is <paramref name="pack"/> (thrown charges report by pack).</summary>
        internal void NoticePack(HarvestInventory pack, string key, object argument = null)
        {
            for (int seat = 1; seat < CrewRoster.MaxPlayers; seat++)
                if (members[seat].Pack == pack) { NoticeTo(seat, key, argument); return; }
        }

        private static CrewPacket NoticePacket(string key, object argument) => new CrewPacket
        {
            kind = "notice", world = key,
            text = argument is float f ? f.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) : argument?.ToString() ?? string.Empty
        };

        /// <summary>
        /// Host: a guest asks for what hangs at <paramref name="place"/> of the tool wall. True if the offer is open for it
        /// (<see cref="Station.ToolOffer"/> with the guest's own tools and stock); otherwise the guest is told why.
        /// </summary>
        private bool MountOpen(CrewMember member, int place, bool atWall)
        {
            if (!atWall) { Notice(member, "station.deskFar"); return false; }
            var offer = Station.ToolOffer.For(place, member.Tools, member.Consumables, miner.Elevator.Freight);
            if (offer.Possible) return true;
            if (offer.Notice(out string key, out string argument)) Notice(member, key, argument);
            return false;
        }

        private void Notice(CrewMember member, string key, object argument = null)
        {
            var packet = NoticePacket(key, argument);
            packet.epoch = member.Epoch;
            SendTo(member, packet);
        }

        /// <summary>
        /// Guest: text of a host notice. Several arguments travel joined by '|' (EarthMining.NoticeTo, vehicle stages);
        /// "msg.raw" stays whole. A notice whose arguments do not fit its text shows the bare text instead of throwing.
        /// </summary>
        internal static string NoticeText(string key, string argument)
        {
            argument ??= string.Empty;
            if (key == "msg.raw" || argument.IndexOf('|') < 0) return SafeFormat(key, argument);
            return SafeFormat(key, argument.Split('|'));
        }

        private static string SafeFormat(string key, params object[] values)
        {
            try { return UI.Localization.Format(key, values); }
            catch (FormatException) { return UI.Localization.Text(key); }
        }

        /// <summary>Host → one guest: an already composed message (unload result) shown as a toast.</summary>
        private void SendText(CrewMember member, string message) =>
            SendTo(member, new CrewPacket { kind = "notice", epoch = member.Epoch, world = "msg.raw", text = message });

        /// <summary>Host → guests: the finale starts (the guests play the same cutscene; saves carry finaleDone).</summary>
        public void AnnounceFinale()
        {
            if (link.Hosting && ReadyGuests > 0) SendToLinked(new CrewPacket { kind = "finale" });
        }

        /// <summary>
        /// Host → guests: an excavation site was dug free: animation, sound and message, once. Sent before the update with the
        /// new list; whoever joins later gets the ruin awake with the world. choice = site, zone = credits, contact = city
        /// (−1 none), its credits and dynamite.
        /// </summary>
        internal void AnnounceSite(int site, int credits, int city, int cityCredits, int dynamite)
        {
            if (!link.Hosting || ReadyGuests == 0) return;
            SendToLinked(new CrewPacket { kind = "site", choice = site, zone = credits, contact = new Vector3Int(city, cityCredits, dynamite) });
        }

        /// <summary>Host: a gift for every guest seat of the expedition, also of members who are away.</summary>
        internal void GiveConsumables(ConsumableKind kind, int amount)
        {
            if (IsGuest) return;
            for (int seat = 1; seat < CrewRoster.MaxPlayers; seat++)
                if (roster.IsHeld(seat)) members[seat].Consumables.Give(kind, amount);
        }

        /// <summary>
        /// Host → guests: a thrown dynamite charge (world launch point, velocity, blast radius). The guests fly a visual
        /// replica; the crater itself arrives with the mined cells of the next updates.
        /// </summary>
        internal void ShowCharge(Vector3 origin, Vector3 velocity, float radius)
        {
            if (!link.Hosting || ReadyGuests == 0) return;
            SendToLinked(new CrewPacket { kind = "charge", position = origin, forward = velocity, yaw = radius });
        }

        /// <summary>Host → guests: a thrown micro singularity (visual replica; the crater arrives as mined cells).</summary>
        internal void ShowSingularity(Vector3 origin, Vector3 velocity, float radius)
        {
            if (!link.Hosting || ReadyGuests == 0) return;
            SendToLinked(new CrewPacket { kind = "singularity", position = origin, forward = velocity, yaw = radius });
        }

        private CrewPacket Pose(string kind, int choice = 0) => new CrewPacket
        {
            kind = kind, epoch = epoch, position = miner.CrewPosition, rotation = miner.CrewRotation, profile = miner.Profile,
            location = (int)miner.Location,
            forward = miner.View.transform.forward, eye = miner.View.transform.position, choice = choice, act = LocalAct()
        };

        /// <summary>Guest → host.</summary>
        private void Send(CrewPacket packet) => link.Send(CrewPeers.HostPeer, JsonUtility.ToJson(packet));

        /// <summary>Host → one linked guest.</summary>
        private void SendTo(CrewMember member, CrewPacket packet)
        {
            if (member != null && member.Peer >= 0) link.Send(member.Peer, JsonUtility.ToJson(packet));
        }

        /// <summary>Host → every linked guest (serialized once; guests still in their handshake get nothing).</summary>
        private void SendToLinked(CrewPacket packet)
        {
            string json = JsonUtility.ToJson(packet);
            for (int seat = 1; seat < CrewRoster.MaxPlayers; seat++)
                if (members[seat].Ready && members[seat].Peer >= 0) link.Send(members[seat].Peer, json);
        }

        /// <summary>
        /// Host: refuses a link with a reason the guest shows (localization key; the version mismatch names both versions)
        /// and drops it <see cref="RejectSeconds"/> later, so the "reject" packet arrives first.
        /// </summary>
        private void Refuse(int peer, string key, string message)
        {
            link.Send(peer, JsonUtility.ToJson(new CrewPacket { kind = "reject", world = key, version = ExpeditionSnapshot.CurrentVersion }));
            RemovePending(peer);
            pendingPeers.Add(new PendingPeer
            {
                Peer = peer, Deadline = float.MaxValue, DropAt = Time.unscaledTime + RejectSeconds,
                Message = message ?? UI.Localization.Text(key)
            });
            miner.Notify(message ?? UI.Localization.Text(key));
        }

        private void Update()
        {
            var keys = Keyboard.current;
            // No quick save or load on the title screen: the slot is chosen there first.
            bool onTitle = miner && miner.TitleOpen;
            if (!onTitle && keys?.f5Key.wasPressedThisFrame == true) Save();
            if (!onTitle && keys?.f9Key.wasPressedThisFrame == true) Load();
            saves.Poll();
            TickAutosave();
            if (sessionLost) LeaveSession();
            try
            {
                link.Tick(Time.unscaledTime);
                if (link.Hosting) TickHost();
                else TickGuest();
            }
            catch (Exception e)
            {
                // An update may have been lost on its way out: the next one carries everything.
                sentSections.Forget();
                if (IsGuest) link.DropPeer(CrewPeers.HostPeer);
                if (!link.Hosting && sessionOwned)
                {
                    if (priorSolo != null) RestoreSolo();
                    LeaveSession();
                }
                SetFailure("crew.interrupted", e, LoadErrorText.Context.Network);
            }
        }

        private void TickHost()
        {
            float now = Time.unscaledTime;
            for (int i = pendingPeers.Count - 1; i >= 0; i--)
            {
                var waiting = pendingPeers[i];
                if (waiting.DropAt >= 0 && now >= waiting.DropAt)
                {
                    // The refused guest had time to read the "reject" packet.
                    pendingPeers.RemoveAt(i);
                    link.DropPeer(waiting.Peer);
                    if (ReadyGuests == 0) SetStatus("crew.interrupted", waiting.Message);
                }
                else if (waiting.DropAt < 0 && now > waiting.Deadline)
                {
                    pendingPeers.RemoveAt(i);
                    Debug.LogWarning($"[Crew] peer {waiting.Peer} sent no hello in time.");
                    link.DropPeer(waiting.Peer);
                }
            }
            miner.Planet.Breaks.Noting = ReadyGuests > 0;
            if (ReadyGuests == 0) return;
            for (int seat = 1; seat < CrewRoster.MaxPlayers; seat++)
                if (members[seat].Ready) StepMemberCut(members[seat]);
            if (now < nextTick) return;
            nextTick = now + .1f;
            // Discovery unlock for the guests' backpacks too (host decides, replicas follow).
            for (int seat = 1; seat < CrewRoster.MaxPlayers; seat++)
                if (members[seat].Ready) miner.Elevator.Freight.Unlocks.Discover(members[seat].Pack);
            var state = Capture(false);
            var update = new CrewPacket { kind = "update", state = state, beamStamp = state.beamStamp, beamLayout = state.logistics != null, beamContent = state.beamContent,
                cupolaShut = miner.Hub.ShuttersShut };
            AttachDrones(update, false);
            if (now >= nextStats)
            {
                nextStats = now + EarthMining.LogisticsSeconds;
                update.logisticsStats = miner.HostLogistics;
            }
            if (pendingPlants.Count > 0) update.felled = pendingPlants.ToArray();
            update.breaks = miner.Planet.Breaks.TakeNotes();
            // Freight, vehicles, robots, water and backpacks only when they changed.
            update.same = sentSections.Strip(state);
            SendToLinked(update);
            pendingCells.Clear();
            pendingPlants.Clear();
        }

        private void TickGuest()
        {
            if (link.PeerCount > 0 && !ready && Time.unscaledTime > handshakeDeadline) throw new IOException("Keine Antwort der Crew.");
            if (!ready || Time.unscaledTime < nextTick) return;
            nextTick = Time.unscaledTime + .1f;
            Send(Pose("pose"));
        }

        /// <summary>
        /// Host: one frame of a guest's suction trunk or twin rotor with the host's own clock and the same call as the
        /// host's own cut. Stops <see cref="SuckTimeout"/> after the last "suck" intent (the budget drops then).
        /// </summary>
        private void StepMemberCut(CrewMember m)
        {
            if (m.SuckUntil < 0) return;
            var tool = m.Tools.Active;
            if (Time.unscaledTime > m.SuckUntil || m.Location != Station.CrewLocation.Planet || miner.Vehicles.RiddenBy(m.Seat) != null ||
                HandToolCatalog.Input(tool) != ToolInput.Continuous)
            {
                m.Cut.Release();
                m.SuckUntil = -1;
                return;
            }
            var values = HandToolCatalog.Stage(tool, m.Tools.Level(tool));
            bool has = Physics.Raycast(m.Eye, m.Forward, out var hit, values.Reach, Planets.Placement.PhysicsLayers.InteractionMask, QueryTriggerInteraction.Ignore) &&
                hit.collider.GetComponentInParent<Voxel.VoxelPlanet>() == miner.Planet;
            var cell = has ? miner.Planet.CellAt(hit) : default;
            Vector3 up = Planets.RadialGravity.Up(m.Position, miner.Planet.transform.position);
            miner.StepContinuous(m.Cut, m.Pack, m.Tools, m.Profile, m.Eye, m.Forward, m.Position - up * 1.1f,
                has, cell, Time.deltaTime);
        }

        /// <summary>Host: one frame of every guest's backpack uplink (same rule as the host's own, its own skill stage).</summary>
        internal void StepUplinks(float dt, Progression.EarthFreight freight)
        {
            if (IsGuest) return;
            for (int seat = 1; seat < CrewRoster.MaxPlayers; seat++)
            {
                var member = members[seat];
                var pack = PackOnPlanet(seat, out _);
                member.Uplink.Tick(dt, pack != null, pack != null ? member.Upgrades.Skills.UplinkLevel : 0, pack, freight);
            }
        }

        /// <summary>Host: uplink timers of every guest start over (load, back to solo).</summary>
        internal void ResetMemberUplinks()
        {
            for (int seat = 0; seat < CrewRoster.MaxPlayers; seat++) members[seat]?.Uplink.Reset();
        }

        private void OnPacket(int peer, string json)
        {
            var packet = JsonUtility.FromJson<CrewPacket>(json);
            if (packet == null) throw new InvalidDataException("Leeres Paket.");
            if (link.Hosting) OnGuestPacket(peer, packet);
            else OnHostPacket(packet);
        }

        private void OnGuestPacket(int peer, CrewPacket packet)
        {
            var member = MemberOfPeer(peer);
            if (member != null)
            {
                if (packet.kind == LookKind) ReceiveLook(member, packet.text);
                else if (packet.epoch == member.Epoch) HandleIntent(member, packet);
                return;
            }
            PendingPeer waiting = null;
            foreach (var candidate in pendingPeers) if (candidate.Peer == peer) waiting = candidate;
            // Lobby traffic carries no intent. A guest still in the lobby room (late join) is told to load the planet
            // once and then gets the long handshake time for its hello.
            if (packet.kind != null && packet.kind.StartsWith("lobby_", StringComparison.Ordinal))
            {
                if (packet.kind == CrewSession.PoseKind && waiting != null && waiting.DropAt < 0 && !waiting.Started)
                {
                    waiting.Started = true;
                    waiting.Deadline = Time.unscaledTime + SessionHandshakeSeconds;
                    link.Send(peer, JsonUtility.ToJson(new LobbyPacket { kind = CrewSession.StartKind }));
                }
                return;
            }
            if (waiting != null && waiting.DropAt >= 0) return;
            var verdict = CheckHello(packet.kind, packet.world, packet.version, miner.Planet.WorldKey, ExpeditionSnapshot.CurrentVersion);
            if (verdict == HelloVerdict.OtherVersion)
            {
                // Clear refusal: the guest learns both versions, then the host drops it (RejectSeconds later).
                Refuse(peer, "crew.versionMismatch", UI.Localization.Format("crew.versionMismatch", ExpeditionSnapshot.CurrentVersion, packet.version));
                return;
            }
            if (verdict != HelloVerdict.Accepted)
                throw new InvalidDataException("Unterschiedliche Planetenversionen.");
            RemovePending(peer);
            var seated = Seat(peer, packet.id, packet.name);
            if (seated == null)
            {
                Refuse(peer, "crew.full", null);
                return;
            }
            SendWorld(seated, Capture(true));
            SendLooksTo(seated);
            SetStatus("crew.hostCrew", CrewCount);
            RefreshAvatars();
        }

        private void OnHostPacket(CrewPacket packet)
        {
            if (packet.kind == "reject")
            {
                // The host refused this machine (other game version, full crew): leave with a clear message.
                string message = packet.world == "crew.versionMismatch"
                    ? UI.Localization.Format("crew.versionMismatch", packet.version, ExpeditionSnapshot.CurrentVersion)
                    : UI.Localization.Text(string.IsNullOrEmpty(packet.world) ? "crew.full" : packet.world);
                miner.Notify(message);
                throw new InvalidDataException(message);
            }
            if (packet.kind != null && packet.kind.StartsWith("lobby_", StringComparison.Ordinal)) return;
            if (packet.kind == "notice")
            {
                // The host said no to a rule change: the device window shows the known rules again at once.
                // (Too far away and a device that is gone refuse a sorter's rules as well.)
                if (packet.world == "place.invalid" || packet.world == "courier.circle" || packet.world == "place.reach" ||
                    packet.world == "place.gridChanged") miner.RulesRefused();
                if (ready && !string.IsNullOrEmpty(packet.world)) miner.Notify(NoticeText(packet.world, packet.text));
                return;
            }
            if (packet.kind == LookKind)
            {
                ApplyLook(packet.seat, packet.text);
                return;
            }
            if (packet.kind == "finale")
            {
                if (ready) miner.PlayFinaleFromHost();
                return;
            }
            if (ReceiveFun(packet)) return;
            if (packet.kind == "site")
            {
                if (ready) miner.SiteFinishedByHost(packet.choice, packet.zone, packet.contact.x, packet.contact.y, packet.contact.z);
                return;
            }
            if (packet.kind == "charge")
            {
                // Visual replica only (no backpack): flight, fuse, flash and the local knockback.
                if (ready && packet.position.sqrMagnitude < MinerSnapshot.MaxPoseDistance * MinerSnapshot.MaxPoseDistance &&
                    packet.forward.sqrMagnitude < 2500 && packet.yaw > 0 && packet.yaw <= 8)
                    DynamiteCharge.Launch(miner, packet.position, packet.forward, packet.yaw, null);
                return;
            }
            if (packet.kind == "singularity")
            {
                if (ready && packet.position.sqrMagnitude < MinerSnapshot.MaxPoseDistance * MinerSnapshot.MaxPoseDistance &&
                    packet.forward.sqrMagnitude < 2500 && packet.yaw > 0 && packet.yaw <= 40)
                    SingularityCharge.Launch(miner, packet.position, packet.forward, packet.yaw, null);
                return;
            }
            if (packet.kind == "terrain")
            {
                // Join snapshot: chunk groups of the mined world arrive before the world packet of the same epoch.
                if (packet.epoch != terrainEpoch) { terrainEpoch = packet.epoch; terrainCells.Clear(); terrainReceived = 0; }
                byte[] part;
                try { part = Convert.FromBase64String(packet.text ?? string.Empty); }
                catch (FormatException) { throw new InvalidDataException("Ungültige Terraindaten."); }
                terrainCells.AddRange(miner.Planet.Data.DecodeRemoved(part));
                terrainReceived++;
                return;
            }
            bool full = packet.kind == "world";
            if (full && packet.state != null && packet.state.terrainParts > 0)
            {
                if (packet.epoch != terrainEpoch || terrainReceived != packet.state.terrainParts)
                    throw new InvalidDataException("Weltstand unvollständig.");
                packet.state.terrainCells = terrainCells.ToArray();
                terrainCells.Clear();
                terrainReceived = 0;
            }
            if ((!full && (!ready || packet.kind != "update")) || packet.state?.removed == null)
                throw new InvalidDataException("Weltstand fehlt.");
            if (full)
            {
                if (!CrewRoster.IsGuestSeat(packet.seat)) throw new InvalidDataException("Crewplatz fehlt.");
                epoch = packet.epoch;
                LocalSeat = packet.seat;
            }
            packet.state.beamStamp = packet.beamStamp;
            packet.state.beamContent = packet.beamContent;
            // JSON turns the missing network into an empty one: only a packet that says so replaces it.
            if (!packet.beamLayout) packet.state.logistics = null;
            // Sections the host left out are unchanged: the state is complete again before it is checked and applied.
            if (full) heldSections.Clear();
            heldSections.Fill(packet.state, full ? 0 : packet.same);
            // Before the cells they belong to (effect only; the queue checks the values).
            if (!full && packet.breaks != null)
                for (int i = 0; i < packet.breaks.Length && i < GroundBreakQueue.MostNotes; i++)
                    miner.Planet.Breaks.Expect(packet.breaks[i], Time.time + BreakNoteSeconds);
            Apply(packet.state, full, true);
            miner.Hub.ShutCupola(packet.cupolaShut, full);
            if (!full) miner.PlantsFell(packet.felled);
            // Logistics statistic of the host (#301), once a second; the guest's replica measures nothing itself.
            if (!string.IsNullOrEmpty(packet.logisticsStats)) miner.TakeHostLogistics(packet.logisticsStats);
            // Drone views of the host (validated in DroneFleet.ApplyViews); 0 = unchanged since the last list.
            if (packet.droneFrame > 0 && miner.Drones)
            {
                droneViews.Clear();
                if (packet.drones != null) droneViews.AddRange(packet.drones);
                miner.Drones.ApplyViews(droneViews);
            }
            if (!ready)
            {
                ready = true;
                Status = "crew.guestLinked";
                RefreshAvatars();
                SendOwnLook();
            }
        }

        private void HandleIntent(CrewMember m, CrewPacket p)
        {
            if (!MinerSnapshot.ValidPose(p.position, p.rotation) || (uint)p.profile > 2 || (uint)p.location > 1) return;
            if (m.GrantedLocation >= 0)
            {
                // Packets sent before the guest landed still carry the old place.
                if (p.location != m.GrantedLocation && Time.unscaledTime < m.GrantedUntil) return;
                m.GrantedLocation = -1;
            }
            m.Position = p.position;
            m.Rotation = p.rotation;
            m.Profile = p.profile;
            m.Location = (Station.CrewLocation)p.location;
            // Whether a swarm or charge is out is the host's knowledge, never the guest's word.
            m.Act = p.act & ActMask & ~ActToolOut | (miner.ToolOut(m.Seat, m.Pack, m.Tools.Active) ? ActToolOut : 0);
            ShowMember(m);
            if (p.kind == "pose") return;
            bool At(Station.StationDesk desk) => miner.NearDesk(desk, m.Location, p.position);
            if (HandleFunIntent(m, p)) return;
            if (p.kind == "cupola")
            {
                // choice = what the guest wants (1 shut, 0 open): a repeated request changes nothing.
                if (m.Location == Station.CrewLocation.Station && miner.Hub.Layout.NearSwitch(p.position)) miner.Hub.ShutCupola(p.choice != 0);
                return;
            }
            if (p.kind == "vehicle_buy")
            {
                // No vehicle is sold aboard the station any more: the workshop on the planet builds them ("workshop_order").
                Notice(m, "vehicle.buyAtWorkshop");
                return;
            }
            if (p.kind == "workshop_order" || p.kind == "workshop_cancel")
            {
                // choice = vehicle type. Where the guest stands is checked by the same hook as the host's own order
                // (EarthMining.StandsAtWorkshop: a workshop on the planet).
                if ((uint)p.choice >= Vehicles.VehicleBay.Count) return;
                var kind = (Vehicles.VehicleKind)p.choice;
                if (p.kind == "workshop_order") miner.OrderVehicle(kind, m.Location, p.position, m.Seat);
                else miner.CancelVehicleOrder(kind, m.Location, p.position, m.Seat);
                return;
            }
            if (p.kind == "license_buy" || p.kind == "beam_license")
            {
                // text = line, choice = stage, contact.x = the stage the guest saw: a repeated or stale click buys nothing.
                // "beam_license" is the older name for the beam line. Place, gate and price are checked in BuyLicense.
                bool beam = p.kind == "beam_license";
                miner.BuyLicense(beam ? Progression.UpgradeLicenses.BeamLine : p.text, beam ? p.contact.x + 1 : p.choice, p.contact.x,
                    m.Location, p.position, m.Seat);
                return;
            }
            if (p.kind == "vehicle_upgrade")
            {
                // choice = vehicle type, contact.x = the level the guest saw (a stale or repeated request buys nothing).
                if ((uint)p.choice >= Vehicles.VehicleBay.Count) return;
                var kind = (Vehicles.VehicleKind)p.choice;
                if (!At(Station.StationDesk.Vehicles)) { Notice(m, "station.deskFar"); return; }
                if (miner.Vehicles.TryUpgrade(kind, miner.Elevator.Freight, true, p.contact.x))
                {
                    int level = miner.Vehicles.Level(kind);
                    miner.Hub.PlayUpgrade(Station.StationDesk.Vehicles, level, (int)kind);
                    Notice(m, "tool.stageBought", Vehicles.VehicleBay.Spec(kind).Name + "|" + level);
                    return;
                }
                int current = miner.Vehicles.Level(kind);
                var block = miner.Vehicles.UpgradeState(kind, miner.Elevator.Freight, true);
                if (block == Vehicles.UpgradeBlock.Contracts)
                    Notice(m, "vehicle.upgradeLocked", (current + 1) + "|" + Vehicles.VehicleBay.Spec(kind).UpgradeContracts(current));
                else if (block == Vehicles.UpgradeBlock.MaxLevel) Notice(m, "vehicle.upgradeMax");
                return;
            }
            if (p.kind == "vehicle_mount")
            {
                if (m.Location == Station.CrewLocation.Planet && (uint)p.choice < Vehicles.VehicleBay.Count)
                    miner.Vehicles.TryMount((Vehicles.VehicleKind)p.choice, m.Seat, p.position);
                return;
            }
            if (p.kind == "vehicle_stow" || p.kind == "vehicle_take")
            {
                // Backpack ↔ open hold (#475): choice = vehicle, contact.x = material (0 = everything). The host checks reach and room.
                if (m.Location == Station.CrewLocation.Planet && (uint)p.choice < Vehicles.VehicleBay.Count)
                {
                    long moved = miner.Vehicles.MoveHold((Vehicles.VehicleKind)p.choice, m.Seat, m.Pack, p.position, (MaterialId)p.contact.x,
                        p.kind == "vehicle_stow", out string result);
                    Notice(m, result, (moved / HarvestInventory.CubicMetre).ToString());
                }
                return;
            }
            if (p.kind == "vehicle_dismount")
            {
                // Heavy vehicles: E unloads near a beam hopper, otherwise the guest climbs off (same call as the host's E).
                string said = miner.Vehicles.Use(m.Seat, p.position, p.rotation);
                if (!string.IsNullOrEmpty(said)) SendText(m, said);
                return;
            }
            if (p.kind == "vehicle_call")
            {
                if (m.Location == Station.CrewLocation.Planet && !miner.Vehicles.TryCall(m.Seat, p.position, p.rotation))
                    Notice(m, "vehicle.callNone");
                return;
            }
            if (p.kind == "vehicle_drive")
            {
                miner.Vehicles.RemoteDrive(m.Seat, p.target, p.choice);
                return;
            }
            if (p.kind == "vehicle_mode")
            {
                // Heavy vehicles (#254): R (contact.x 0) switches drive and work mode, T (1) the dig pattern; only for the
                // vehicle the guest rides. The driver answers with the same notices as for the host.
                var ridden = miner.Vehicles.RiddenBy(m.Seat);
                if (ridden == null || (int)ridden.Value != p.choice) return;
                var driver = miner.Vehicles.Driver(ridden.Value);
                if (driver == null) return;
                if (p.contact.x == 0) driver.RequestMode(m.Seat);
                else driver.RequestPattern(m.Seat);
                return;
            }
            if (p.kind == "teleport")
            {
                bool onPad = m.Location == Station.CrewLocation.Station ? miner.Hub.OnPad(p.position)
                    : miner.BasePad.Contains(p.position);
                if (!onPad || (uint)p.choice > 1 || p.choice == p.location) return;
                // Nobody travels off a vehicle (the guest's own game says "get off first"; the host says it too, QA-035 F-14).
                if (miner.Vehicles && miner.Vehicles.RiddenBy(m.Seat) != null) { Notice(m, "msg.dismountFirst"); return; }
                m.Location = (Station.CrewLocation)p.choice;
                if (m.Location == Station.CrewLocation.Station)
                {
                    m.Position = miner.Hub.Layout.Arrival;
                    m.Rotation = Quaternion.LookRotation(Vector3.back, Vector3.up);
                }
                else
                {
                    var arrival = miner.BasePad.Arrival(miner.Elevator.transform.position - miner.BasePad.transform.position);
                    m.Position = arrival.position;
                    m.Rotation = arrival.rotation;
                }
                m.GrantedLocation = p.choice;
                m.GrantedUntil = Time.unscaledTime + 3;
                (p.location == 1 ? miner.Hub.Pad : miner.BasePad).Flash();
                ShowMember(m);
                return;
            }
            if (p.kind == "equip")
            {
                if ((uint)p.choice >= MiningTools.Count) return;
                bool owned = m.Tools.Owns((MiningTool)p.choice);
                // A tool that is not owned is bought at its mount on the tool wall (#524): the same offer the guest's look
                // card showed, checked here with the guest's tools, and every refusal answered with its reason.
                if (!owned && !MountOpen(m, p.choice, At(Station.StationDesk.Tools))) return;
                if (m.Tools.Select((MiningTool)p.choice, miner.Elevator.Freight, At(Station.StationDesk.Tools)) && !owned)
                {
                    miner.Hub.PlayUpgrade(Station.StationDesk.Tools, 0);
                    Notice(m, "station.bought", MiningTools.Spec((MiningTool)p.choice).Name);
                }
                return;
            }
            if (p.kind == "hotbar_pin")
            {
                // choice = slot, text = build entry id (empty removes the pin). Same rule as the guest's own check with the
                // guest's tools; personal UI state the host keeps for its save, nothing is booked.
                if (string.IsNullOrEmpty(p.text)) m.Pins.Clear(p.choice);
                else if (!m.Pins.TrySet(p.choice, p.text, m.Tools, out string pinRefused)) Notice(m, pinRefused);
                return;
            }
            if (p.kind == "robot_remove" && p.contact.x > 0 && miner.RobotCount((RobotFleet)p.contact.y) != p.contact.x - 1)
            {
                Notice(m, "place.gridChanged");
                return;
            }
            if (p.kind == "unbuild")
            {
                miner.RemoveLastBeamPart(m.Location == Station.CrewLocation.Planet ? m.Pack : null, m.Seat);
                return;
            }
            if (p.kind == "skill")
            {
                // Skills are personal: the guest's own set, paid from the shared wallet, anywhere.
                if (m.Upgrades.Skills.TryBuy(p.choice, miner.Elevator.Freight))
                {
                    m.Pack.Expand(m.Upgrades.Capacity);
                    // Ore compartment of the guest pack (skill "carry.ore"); a larger share never drops content.
                    m.Pack.Fit(m.Pack.Capacity, m.Upgrades.Skills.OreCompartmentShare);
                }
                return;
            }
            if (p.kind == "upgrade")
            {
                if ((uint)p.choice < UpgradeCatalog.AxisCount &&
                    m.Upgrades.TryBuy((UpgradeAxis)p.choice, miner.Elevator.Freight, At(Station.StationDesk.Pack), m.Pack))
                    miner.Hub.PlayUpgrade(Station.StationDesk.Pack, m.Upgrades.Level((UpgradeAxis)p.choice), p.choice);
                return;
            }
            if (p.kind == "tool_upgrade")
            {
                // Next stage of one owned tool of the guest: same call as the host's own purchase (contract gate, price).
                if ((uint)p.choice < MiningTools.Count && m.Tools.Upgrade((MiningTool)p.choice, miner.Elevator.Freight, At(Station.StationDesk.ToolStages)))
                {
                    miner.Hub.PlayUpgrade(Station.StationDesk.ToolStages, m.Tools.Level((MiningTool)p.choice), p.choice);
                    Notice(m, "tool.stageBoughtGuest", MiningTools.Spec((MiningTool)p.choice).Name + " " + m.Tools.Level((MiningTool)p.choice));
                }
                return;
            }
            if (p.kind == "scanner_upgrade")
            {
                // choice = the stage the guest owns as it saw it: a repeated or late request buys nothing.
                if (p.choice != m.Tools.ScannerLevel || !MountOpen(m, Station.ToolRoom.ScannerPlace, At(Station.StationDesk.Tools))) return;
                if (m.Tools.UpgradeScanner(miner.Elevator.Freight, true))
                {
                    miner.Hub.PlayUpgrade(Station.StationDesk.Tools, m.Tools.ScannerLevel);
                    Notice(m, "station.bought", Station.ToolRoom.NameOf(Station.ToolRoom.ScannerPlace) + " " + m.Tools.ScannerLevel);
                }
                return;
            }
            if (p.kind == "consumable_buy")
            {
                // choice = ConsumableKind for a bundle (tool wall), -1 for the next Sprengladung level (desk of the tool stages).
                if (p.choice < 0)
                {
                    if (!At(Station.StationDesk.ToolStages)) { Notice(m, "station.deskFar"); return; }
                    if (m.Consumables.TryBuyBlast(miner.Elevator.Freight, true))
                        miner.Hub.PlayUpgrade(Station.StationDesk.ToolStages, m.Consumables.BlastLevel);
                    return;
                }
                if ((uint)p.choice >= Consumables.KindCount || !MountOpen(m, Station.ToolRoom.ExplosivePlace, At(Station.StationDesk.Tools))) return;
                if (m.Consumables.TryBuy((ConsumableKind)p.choice, miner.Elevator.Freight, true))
                {
                    miner.Hub.PlayUpgrade(Station.StationDesk.Tools, 0);
                    Notice(m, "station.bought", Station.ToolRoom.NameOf(Station.ToolRoom.ExplosivePlace));
                }
                return;
            }
            // Everything below acts on the planet surface.
            if (m.Location != Station.CrewLocation.Planet) return;
            var elevator = miner.Elevator;
            float toBase = Vector3.Distance(p.position, elevator.transform.position);
            if (p.kind == "fire")
            {
                // The firing console stands on the deck, the loading screen opens at the breech: the guest must be at the cannon.
                if (toBase > elevator.PlatformRadius + 4) return;
                var check = elevator.PlatformAlarm ? Progression.FireCheck.Held : elevator.Freight.CheckFire();
                if (check != Progression.FireCheck.Ready || !elevator.Freight.Fire()) Notice(m, EarthMining.FireKey(check), 0);
                return;
            }
            if (p.kind == "platform_lower")
            {
                // The lowering button sits in the terminal at the tower foot (#255): the guest must be at the elevator.
                if (toBase > elevator.PlatformRadius + 4) return;
                string key = elevator.RequestLower();
                elevator.LowerStatus(out float drop);
                Notice(m, key, drop);
                return;
            }
            if (p.kind == "unload")
            {
                if (Vector3.Distance(p.eye, elevator.IntakePoint) > EarthMining.InteractReach + 1.5f) return;
                SendText(m, miner.UnloadAt(m.Pack));
                return;
            }
            if (!((p.eye - p.position).sqrMagnitude < 4 && p.forward.sqrMagnitude > .98f && p.forward.sqrMagnitude < 1.02f)) return;
            if (p.kind == "capsule_take")
            {
                // choice = capsule id; same reach as the host's own E (small link slack).
                if (miner.InCapsuleReach(p.choice, p.position, GuestReachSlack)) miner.TakeCapsule(p.choice, m.Pack, m.Seat);
                return;
            }
            if (p.kind != null && p.kind.StartsWith("building_", StringComparison.Ordinal))
            {
                HandleBuildingIntent(m, p);
                return;
            }
            if (p.kind == "module_place" || p.kind == "module_remove")
            {
                HandleModuleIntent(m, p);
                return;
            }
            if (p.kind == "robot_switch" || p.kind == "robot_remove" || p.kind == "robot_recall" || p.kind == "robot_config" ||
                p.kind == "robot_move" || p.kind == "robot_place" || p.kind == "box_take" || p.kind == "box_move")
            {
                HandleRobotIntent(m, p);
                return;
            }
            if (p.kind == "route_build" || p.kind == "route_name")
            {
                HandleRouteIntent(m, p);
                return;
            }
            if (p.kind == "beam_remove" || p.kind == "beam_select" || p.kind == "beam_route" ||
                p.kind == "beam_move" || p.kind == "beam_insert" || p.kind == "beam_branch" || p.kind == "beam_merge" || p.kind == "beam_rule" ||
                p.kind == "beam_end")
            {
                HandleBeamIntent(m, p);
                return;
            }
            if (p.kind == "link_feed" || p.kind == "link_unfeed" || p.kind == "link_target" || p.kind == "link_clear")
            {
                HandleLinkIntent(m, p);
                return;
            }
            if (p.kind == "throw")
            {
                // Same rules as the host's own throw: on foot, from the guest's eye, one stick from its own stock.
                if (Time.unscaledTime < m.NextThrow || (uint)p.choice >= Consumables.KindCount || miner.Vehicles.RiddenBy(m.Seat) != null) return;
                m.NextThrow = Time.unscaledTime + EarthMining.ThrowInterval * .8f;
                if (!m.Consumables.TryUse((ConsumableKind)p.choice)) { Notice(m, "dynamite.empty"); return; }
                miner.LaunchDynamite(p.eye, p.forward, m.Pack, m.Consumables.BlastRadius);
                return;
            }
            var guestTool = m.Tools.Active;
            int guestLevel = m.Tools.Level(guestTool);
            var spec = MiningTools.Spec(guestTool);
            var stage = HandToolCatalog.Stage(guestTool, guestLevel);
            if (p.kind == "singularity")
            {
                // Same rules as the host's own throw: on foot, the launcher in hand, its recharge or its detonator.
                if (spec.Action != ToolAction.Singularity || miner.Vehicles.RiddenBy(m.Seat) != null ||
                    m.Location != Station.CrewLocation.Planet) return;
                miner.UseSingularity(m.Pack, m.Tools, m.Cooldowns, Time.unscaledTime, GuestSlack, p.eye, p.forward);
                return;
            }
            if (p.kind == "plant")
            {
                // The guest streams its aim while it holds the tool; the host cuts with its own clock and decides the fall.
                if (miner.Vehicles.RiddenBy(m.Seat) != null || m.Location != Station.CrewLocation.Planet) return;
                miner.CutPlantFor(m, p.eye, p.forward, p.contact);
                return;
            }
            if (p.kind == "suck")
            {
                // Continuous tools: the guest streams its aim; the host cuts with its own clock (StepGuestCut).
                if (HandToolCatalog.Input(guestTool) != ToolInput.Continuous || miner.Vehicles.RiddenBy(m.Seat) != null) return;
                m.Eye = p.eye;
                m.Forward = p.forward;
                m.SuckUntil = Time.unscaledTime + SuckTimeout;
                return;
            }
            if (p.kind == "charge")
            {
                // A charge begins: the host clock bounds the heat the guest may claim at the break.
                if (HandToolCatalog.Input(guestTool) != ToolInput.Charge) return;
                m.ChargeBegan = Time.unscaledTime;
                return;
            }
            if (p.kind == "build" || p.kind == "build_air")
            {
                HandlePlacement(m, p);
                return;
            }
            if (p.kind == "cut" && HandToolCatalog.Input(guestTool) == ToolInput.Plan)
            {
                // Planned tunnel: the armed cell need not be under the current aim, but within reach of the guest's eye.
                HandleGuestPlan(m, p, guestTool, guestLevel, stage);
                return;
            }
            float reach = p.kind == "cut" ? stage.Reach : EarthMining.InteractReach;
            if (!Physics.Raycast(p.eye, p.forward, out var hit, reach, Planets.Placement.PhysicsLayers.InteractionMask, QueryTriggerInteraction.Ignore)) return;
            if (p.kind == "hopper" && hit.collider.TryGetComponent(out BeamHopper hopper)) miner.Beams.LoadHopper(m.Pack, hopper.Line);

            // E at a stage container: only its material, only what it still takes.
            if (p.kind == "load" && hit.collider.TryGetComponent(out StageCapsule bin) && (int)bin.Material == p.choice &&
                miner.Elevator.Freight.NeededForContract(bin.Material) > 0)
                miner.Elevator.Freight.Load(m.Pack, bin.Material, miner.Elevator.Freight.NeededForContract(bin.Material));
            if (p.kind == "cut" && hit.collider.GetComponentInParent<Voxel.VoxelPlanet>() == miner.Planet &&
                miner.Planet.CellAt(hit) == p.contact)
                HandleGuestCut(m, p, guestTool, guestLevel, stage);
        }

        /// <summary>
        /// Host side of a guest's tool use at the aimed cell: the same input rule, recharge, stage values and gate as the
        /// host's own use. Heat is bounded by the host clock since the guest's "charge" intent, a sweep start must lie within
        /// the stage's reach of the guest's eye.
        /// </summary>
        private void HandleGuestCut(CrewMember m, CrewPacket p, MiningTool tool, int level, HandToolStage stage)
        {
            var input = HandToolCatalog.Input(tool);
            if (input == ToolInput.Continuous || input == ToolInput.Throw || input == ToolInput.Plan) return;
            // Same room rule as the host's own strike: room for the aimed material (ore compartment included).
            if (m.Pack.FreeFor(miner.Planet.Data.MaterialAt(p.contact)) < HarvestInventory.CubicMetre ||
                miner.Vehicles.RiddenBy(m.Seat) != null) return;
            var shot = EarthMining.ToolShot.Plain;
            if (input == ToolInput.Charge)
            {
                if (m.ChargeBegan < 0) return;
                float bound = ChargeMeter.HeatAfter(m.HeatStart, Time.unscaledTime - m.ChargeBegan + .15f, stage.ChargeSeconds);
                float claimed = float.IsNaN(p.yaw) ? 0 : Mathf.Clamp01(p.yaw);
                shot.Heat = Mathf.Min(claimed, bound);
                m.ChargeBegan = -1;
                m.HeatStart = stage.Has(ToolFeature.ResidualHeat) ? shot.Heat * HandToolCatalog.ResidualHeat : 0;
                if (tool == MiningTool.GravityGrapple && shot.Heat < 1) return;
            }
            if (input == ToolInput.Sweep && p.choice == 1)
            {
                if (!(p.target.sqrMagnitude < 1e8f)) return;
                var start = Vector3Int.RoundToInt(p.target);
                Vector3 world = miner.Planet.transform.TransformPoint(AlienToolRules.Centre(start));
                if (Vector3.Distance(world, p.eye) > stage.Reach + 1.5f) return;
                shot.HasStart = true;
                shot.Start = start;
            }
            // Arc bends (sweep with a start) and multi grab marks (charge): each within the stage's reach of the guest's
            // eye like the sweep start; count, spacing and total length are checked again by the same rules as the
            // host's own use (AlienToolRules.ArcShapes / GrabTargets), which also ignore them below the stage.
            if (p.points != null && p.points.Length > 0 && (input == ToolInput.Charge || shot.HasStart))
            {
                int count = 0;
                for (int i = 0; i < p.points.Length && count < m.Points.Length; i++)
                {
                    var point = p.points[i];
                    if (!(point.sqrMagnitude < 1e8f)) continue;
                    var cell = Vector3Int.RoundToInt(point);
                    Vector3 world = miner.Planet.transform.TransformPoint(AlienToolRules.Centre(cell));
                    if (Vector3.Distance(world, p.eye) > stage.Reach + 1.5f) continue;
                    m.Points[count++] = cell;
                }
                shot.Points = m.Points;
                shot.PointCount = count;
            }
            shot.Eye = p.eye;
            shot.HasEye = true;
            if (!m.Cooldowns.TryUse(tool, level, Time.unscaledTime, GuestSlack)) return;
            miner.UseTool(m.Pack, m.Tools, p.profile, p.contact, p.forward, m.Seat, shot);
        }

        /// <summary>Host side of a guest's confirmed phase tunnel (armed cell, planned axis and length, all checked here).</summary>
        private void HandleGuestPlan(CrewMember m, CrewPacket p, MiningTool tool, int level, HandToolStage stage)
        {
            if (m.Pack.FreeForOre < HarvestInventory.CubicMetre || miner.Vehicles.RiddenBy(m.Seat) != null) return;
            float axisLength = p.normal.magnitude;
            if (!(axisLength > .9f && axisLength < 1.1f) || float.IsNaN(p.yaw) || Mathf.Abs(p.yaw) > 1000) return;
            Vector3 world = miner.Planet.transform.TransformPoint(AlienToolRules.Centre(p.contact));
            if (Vector3.Distance(world, p.eye) > stage.Reach + 1.5f || !miner.Planet.Data.IsSolid(p.contact)) return;
            if (!m.Cooldowns.TryUse(tool, level, Time.unscaledTime, GuestSlack)) return;
            var shot = new EarthMining.ToolShot { Heat = 1, Length = p.yaw };
            miner.UseTool(m.Pack, m.Tools, p.profile, p.contact, miner.Planet.transform.TransformDirection(p.normal), m.Seat, shot);
        }

        /// <summary>Slack (m) on reach checks of guest intents (pose packets lag a little behind).</summary>
        public const float GuestReachSlack = 1.5f;
        /// <summary>A guest may change or remove a chain node whose foot lies this close to its eye (m).</summary>
        public const float NodeReach = EarthMining.BuildReach + 4;

        /// <summary>
        /// Host side of the guest's chain intents with the same calls as the host's own (EarthMining → BeamNetwork):
        /// choice = chain id, contact = (node, node count the guest saw, tier). A chain that changed meanwhile is
        /// refused ("place.gridChanged": aim again) instead of acting on the wrong node.
        /// </summary>
        private void HandleBeamIntent(CrewMember m, CrewPacket p)
        {
            // The guest left the tool: no node, no reach and no answer, its open chain just stands as it is.
            if (p.kind == "beam_end") { miner.EndBeamLine(p.choice, m.Seat); return; }
            var line = LineFor(p.choice, p.contact.y);
            int node = p.contact.x;
            if (line == null || node < 0 || node >= line.NodeCount) { Notice(m, "place.gridChanged"); return; }
            if (p.kind == "beam_select")
            {
                miner.SelectBeamLine(line, m.Seat);
                return;
            }
            if (p.kind == "beam_remove" || p.kind == "beam_route" || p.kind == "beam_branch" || p.kind == "beam_merge" || p.kind == "beam_rule")
            {
                float distance = Vector3.Distance(miner.Planet.transform.TransformPoint(line.NodeLocal(node)), p.eye);
                if (distance > NodeReach) { Notice(m, "place.reach"); return; }
                if (p.kind == "beam_route") miner.ChangeRoute(line, node, (RouteAction)p.contact.z, m.Pack, m.Seat);
                else if (p.kind == "beam_branch") miner.BranchBeam(line, node, m.Seat);
                else if (p.kind == "beam_rule") miner.SetJunction(line, node, p.contact.z, m.Pack, m.Seat);
                else if (p.kind == "beam_merge")
                {
                    var open = miner.Beams.FindLine(p.contact.z);
                    if (open == null) Notice(m, "place.gridChanged");
                    else miner.MergeBeam(open, line, node, m.Seat);
                }
                else miner.RemoveBeamNode(line, node, m.Pack, m.Seat);
                return;
            }
            // beam_move / beam_insert: the previewed pose through the same placement call (the guest's eye for the reach).
            if (!(p.target.sqrMagnitude < 1e6f) || !(Mathf.Abs(p.yaw) <= 3600) || !(p.normal.sqrMagnitude <= 1.01f)) return;
            var planet = miner.Planet.transform;
            Vector3 world = planet.TransformPoint(p.target);
            Vector3 normal = planet.TransformDirection(p.normal);
            if (p.kind == "beam_move")
            {
                miner.MoveBeamNode(line, node, world, p.yaw, normal, p.eye, m.Seat);
                return;
            }
            int own = miner.Beams.BuildTier;
            TakeBuildTier(p.contact.z);
            try { miner.InsertBeamNode(line, node, world, p.yaw, normal, p.eye, m.Seat); }
            finally { miner.Beams.BuildTier = own; }
        }

        /// <summary>
        /// Host: the kind of node a guest builds: a hover node when it asks for Mk IV (the network clamps to the licence), else the
        /// crew's licensed standing tier (#560, #565). The caller restores the host's own build tier.
        /// </summary>
        private void TakeBuildTier(int asked) =>
            miner.Beams.BuildTier = BeamTiers.Hovers(asked) ? BeamTiers.MkIV : BeamTiers.StandingTier(miner.Beams.License);

        /// <summary>
        /// The guest stands near the chain or the partner it names (the link mode's reach plus the way walked while the
        /// packet travelled); nobody links across the planet.
        /// </summary>
        private bool LinkInReach(BeamLine line, CrewPacket p)
        {
            const float reach = EarthMining.LinkReach + 15;
            var beams = miner.Beams;
            for (int i = 0; i < line.NodeCount; i++)
                if (Vector3.Distance(p.eye, beams.Orb(line, i)) <= reach) return true;
            if (p.kind == "link_target")
                return p.contact.y > 0 ? p.contact.y <= beams.PortCount && Vector3.Distance(p.eye, beams.PortPoint(p.contact.y)) <= reach
                    : beams.FindEndpoint(p.contact.z) is IBeamEndpoint endpoint && Vector3.Distance(p.eye, endpoint.InletPosition) <= reach;
            if (p.kind == "link_clear") return false;
            return beams.FindSource(new BeamLinkRef((BeamDevice)p.contact.y, p.contact.z, p.zone)) is IBeamSource source &&
                Vector3.Distance(p.eye, source.OutletPosition) <= reach;
        }

        /// <summary>
        /// Host side of the guest's link intents (#233) with the same calls as the host's own link mode. A chain that changed
        /// meanwhile is refused ("place.gridChanged"); the rules (reach of the outlet, target range, circles) are the host's.
        /// </summary>
        private void HandleLinkIntent(CrewMember m, CrewPacket p)
        {
            var line = LineFor(p.choice, p.contact.x);
            if (line == null) { Notice(m, "place.gridChanged"); return; }
            if (!LinkInReach(line, p)) { Notice(m, "place.reach"); return; }
            switch (p.kind)
            {
                case "link_feed":
                case "link_unfeed":
                    var source = new BeamLinkRef((BeamDevice)p.contact.y, p.contact.z, p.zone);
                    if (!source.Valid) return;
                    miner.LinkSource(line, source, p.kind == "link_unfeed", m.Seat);
                    break;
                case "link_target":
                    if ((p.contact.y > 0) == (p.contact.z > 0)) return;
                    miner.SetLineTarget(line, Mathf.Max(0, p.contact.y), Mathf.Max(0, p.contact.z), m.Seat);
                    break;
                case "link_clear":
                    miner.SetLineTarget(line, 0, 0, m.Seat);
                    break;
            }
        }

        /// <summary>
        /// Host side of the guest's grid building intents with the same calls as the host's own (BuildingRegistry →
        /// BuildRules). Place and move rebuild the guest's query; a different address than the guest's preview is refused
        /// with "place.gridChanged" by the rules themselves (nothing is booked). Actions on a building need the guest's
        /// eye within build reach of it.
        /// </summary>
        private void HandleBuildingIntent(CrewMember m, CrewPacket p)
        {
            var registry = miner.Buildings;
            if (!registry) return;
            if (p.kind == "building_place" || p.kind == "building_move")
            {
                if (!(p.target.sqrMagnitude < 1e8f) || !(p.normal.sqrMagnitude <= 1.01f) || !(Mathf.Abs(p.yaw) <= 16)) return;
                var query = new Buildings.BuildQuery { Aim = p.target, View = p.normal, Turns = Mathf.RoundToInt(p.yaw) };
                if (p.points != null && p.points.Length >= 2)
                {
                    if (p.points[0].sqrMagnitude <= 1.01f) query.Direction = p.points[0];
                    query.HasExpected = p.points[1].x > .5f;
                    query.Expected = new Planets.Placement.GridAddress(p.contact.z, new Vector2Int(p.contact.x, p.contact.y),
                        Mathf.RoundToInt(p.points[1].y));
                }
                if (p.kind == "building_place")
                {
                    if (!Buildings.BuildingCatalog.IsGridKind((Buildings.BuildingKind)p.choice)) return;
                    query.Kind = (Buildings.BuildingKind)p.choice;
                    registry.PlaceFor(query, p.eye, EarthMining.BuildReach, m.Seat, out _);
                }
                else
                {
                    var moving = registry.Ledger.Find(p.choice);
                    if (moving == null) { Notice(m, "place.gridChanged"); return; }
                    query.Kind = moving.Kind;
                    query.MovingId = p.choice;
                    registry.MoveFor(p.choice, query, p.eye, EarthMining.BuildReach, m.Seat, out _);
                }
                return;
            }
            if (registry.Ledger.Find(p.choice) == null) { Notice(m, "place.gridChanged"); return; }
            if (p.kind == "building_courier")
            {
                // Drone sender settings (#240) come from the sender or from the route menu at the elevator: no reach
                // check; the ledger checks them.
                var courier = Buildings.CourierRules.Parse(p.text);
                if (courier != null) miner.ConfigureCourier(p.choice, courier, m.Seat);
                return;
            }
            if (p.kind == "building_config")
            {
                // Storage rules need no reach either: they can be set from the overview.
                var rules = Buildings.BuildingConfigText.Parse(p.text);
                if (rules != null) miner.ConfigureStorage(p.choice, rules, m.Seat);
                return;
            }
            if (!registry.InReach(p.choice, p.eye, EarthMining.BuildReach + GuestReachSlack)) { Notice(m, "place.reach"); return; }
            switch (p.kind)
            {
                case "building_remove": registry.RemoveFor(p.choice, m.Pack, m.Seat); break;
                case "building_upgrade": registry.UpgradeFor(p.choice, p.contact.x, m.Seat); break;
                case "building_lower": registry.LowerFor(p.choice, m.Seat); break;
                case "building_switch": registry.SwitchFor(p.choice, p.contact.x != 0, m.Seat); break;
                case "building_sorter":
                    // The rules travel as "mode,mask,weight,…" (#238); the ledger checks them.
                    var config = Buildings.SorterConfigText.Parse(p.text);
                    if (config != null) miner.ConfigureSorter(p.choice, config, m.Seat);
                    break;
                case "building_store": registry.StoreFor(p.choice, m.Pack, m.Seat); break;
                case "building_take": registry.TakeFor(p.choice, m.Pack, m.Seat); break;
            }
        }

        /// <summary>Reach of a guest's part placement: build reach plus one cell of side-face snapping and the link slack.</summary>
        private const float ModuleReachSlack = 2 + GuestReachSlack;

        /// <summary>
        /// Host side of the guest's construction intents with the same calls as the host's own (ModuleRegistry →
        /// ModuleRules). "module_place" rebuilds the guest's query with its expected address (a different result: refused
        /// with "place.gridChanged", nothing booked); the aim must lie within build reach of the guest's eye.
        /// "module_remove" needs the guest's eye within build reach of the part; a deck that carries something is refused with
        /// "construct.carries". Every refusal goes back as a notice with its real reason.
        /// </summary>
        private void HandleModuleIntent(CrewMember m, CrewPacket p)
        {
            var registry = miner.Modules;
            if (!registry) return;
            if (p.kind == "module_place")
            {
                if (Construction.ConstructionCatalog.Get((Construction.ModuleKind)p.choice) == null) { Notice(m, "place.invalid"); return; }
                if (!(p.target.sqrMagnitude < 1e8f) || !(Mathf.Abs(p.yaw) <= 16) || !(Mathf.Abs(p.normal.x) <= 1024) ||
                    !(Mathf.Abs(p.normal.y) <= 4) || !(Mathf.Abs(p.normal.z) <= 4))
                    return;
                Vector3 world = miner.Planet.transform.TransformPoint(p.target);
                if (Vector3.Distance(world, p.eye) > EarthMining.BuildReach + ModuleReachSlack) { Notice(m, "place.reach"); return; }
                int level = Mathf.RoundToInt(p.normal.x);
                var query = new Construction.ModuleQuery
                {
                    Kind = (Construction.ModuleKind)p.choice, Aim = p.target, Turns = Mathf.RoundToInt(p.yaw) & 3, Level = level,
                    // The construction the guest saw it join; ignored when none stands there (a new frame: the host plans its own).
                    HasSite = true, Site = p.contact.z,
                    HasExpected = true,
                    Expected = new Construction.ModuleAddress(p.contact.z, new Vector2Int(p.contact.x, p.contact.y),
                        Mathf.RoundToInt(p.normal.y), level, Mathf.RoundToInt(p.normal.z))
                };
                registry.PlaceFor(query, m.Seat, out _);
                return;
            }
            if (registry.Ledger.Find(p.choice) == null) { Notice(m, "place.gridChanged"); return; }
            if (!registry.InReach(p.choice, p.eye, EarthMining.BuildReach + GuestReachSlack)) { Notice(m, "place.reach"); return; }
            registry.RemoveFor(p.choice, m.Seat);
        }

        /// <summary>
        /// Host side of the guest's robot intents for every robot type (contact.y = <see cref="RobotFleet"/>), with the same
        /// calls as the host's own. Actions on a standing robot need the guest within 16 m of its body (up to 9 m wide);
        /// recall and a new order also work from a robot depot (its list). Placing and moving need the new stand in build
        /// reach instead (zones are up to 67 m wide, the next one is far from the old stand).
        /// </summary>
        private void HandleRobotIntent(CrewMember m, CrewPacket p)
        {
            var fleet = (RobotFleet)p.contact.y;
            if (!miner.FleetOf(fleet)) return;
            var planetTransform = miner.Planet.transform;
            if (p.kind == "robot_place" || p.kind == "robot_move")
            {
                if (!(p.target.sqrMagnitude < 1e6f) || !(Mathf.Abs(p.yaw) <= 3600) || !(p.normal.sqrMagnitude <= 1.01f)) return;
                Vector3 world = planetTransform.TransformPoint(p.target);
                Vector3 normal = planetTransform.TransformDirection(p.normal);
                // Zone, depth and filter are checked by the fleet like the host's own (grid address, catalog values, reservation).
                var order = new Machines.RobotOrder(Machines.RobotZone.Unpack(p.zone), p.depth, p.filter);
                if (p.kind == "robot_place") miner.PlaceRobot(fleet, in order, world, p.yaw, normal, p.eye, m.Seat);
                else miner.MoveRobot(fleet, p.choice, in order, world, p.yaw, normal, p.eye, m.Seat);
                return;
            }
            if (p.kind == "box_take")
            {
                // The guest stands at the box (#237).
                var boxFleet = miner.FleetOf(fleet);
                if (!boxFleet || Vector3.Distance(p.position, boxFleet.BoxWorld(p.choice)) > 16) return;
                miner.TakeFromBox(fleet, p.choice, m.Pack, m.Seat);
                return;
            }
            if (p.kind == "box_move")
            {
                if (!(p.target.sqrMagnitude < 1e6f)) return;
                if (!InRobotReach(fleet, p.choice, p.position) && Vector3.Distance(p.eye, planetTransform.TransformPoint(p.target)) > EarthMining.BuildReach + GuestReachSlack) return;
                miner.MoveBox(fleet, p.choice, planetTransform.TransformPoint(p.target), m.Seat);
                return;
            }
            bool listed = p.kind == "robot_config" || p.kind == "robot_recall";
            if (!InRobotReach(fleet, p.choice, p.position) && !(listed && AtDepot(p.eye))) return;
            switch (p.kind)
            {
                case "robot_switch": miner.SwitchRobot(fleet, p.choice, m.Seat); break;
                case "robot_remove": miner.RemoveRobot(fleet, p.choice, m.Pack, m.Seat); break;
                case "robot_recall": miner.RecallRobot(fleet, p.choice, m.Seat); break;
                case "robot_config": miner.ConfigureRobot(fleet, p.choice, p.zone, p.depth, p.filter, m.Seat); break;
            }
        }

        /// <summary>The guest's eye is at a robot depot (its list configures robots anywhere on the planet).</summary>
        private bool AtDepot(Vector3 eye)
        {
            var buildings = miner.Buildings;
            for (int i = 0; buildings && i < buildings.Ledger.Count; i++)
                if (buildings.Ledger[i].Kind == Buildings.BuildingKind.Depot &&
                    buildings.InReach(buildings.Ledger[i].Id, eye, EarthMining.BuildReach + GuestReachSlack)) return true;
            return false;
        }

        private bool InRobotReach(RobotFleet fleet, int index, Vector3 position) =>
            miner.TryRobotStand(fleet, index, out Vector3 stand) && Vector3.Distance(position, stand) < 16;

        /// <summary>Host side of a guest build: same placement call, the guest's eye for the reach test.</summary>
        private void HandlePlacement(CrewMember m, CrewPacket p)
        {
            if (!(p.target.sqrMagnitude < 1e6f) || !(Mathf.Abs(p.yaw) <= 3600) || !(p.normal.sqrMagnitude <= 1.01f)) return;
            var part = (BeamPart)(p.contact.y >> 1);
            var source = p.zone > 0 ? new BeamLinkRef((BeamDevice)p.depth, p.zone, p.filter) : default;
            if (part < BeamPart.Auto || part > BeamPart.Mast || p.zone > 0 && !source.Valid) return;
            var planet = miner.Planet.transform;
            Vector3 world = planet.TransformPoint(p.target);
            Vector3 normal = planet.TransformDirection(p.normal);
            // The host's own build tier and medium are restored afterwards, whatever happens.
            int ownTier = miner.Beams.BuildTier;
            bool ownWater = miner.Beams.BuildWater;
            TakeBuildTier(p.contact.x);
            miner.Beams.BuildWater = (p.contact.y & 1) != 0;
            try
            {
                // Asked here first, so a refusal by the rules reaches the guest as a key in its own language.
                var plan = miner.Beams.Plan(world, p.yaw, normal, p.eye, EarthMining.BuildReach, p.kind == "build_air", part, source);
                if (!plan.Valid) { Notice(m, plan.Reason, plan.Argument); return; }
                // choice = port, contact.z = endpoint the guest aimed at (0 = none): the host connects to it when the mast reaches it.
                miner.BuildBeam(world, p.yaw, normal, p.kind == "build_air", part, source, p.choice, p.contact.z, p.eye, m.Seat);
            }
            finally
            {
                miner.Beams.BuildWater = ownWater;
                miner.Beams.BuildTier = ownTier;
            }
        }

        /// <summary>
        /// The avatar of the crew member at <paramref name="seat"/> (rides vehicles on this machine), or null when that seat
        /// is this machine's own or nobody is linked there.
        /// </summary>
        public Transform AvatarOf(int seat)
        {
            if (seat == LocalSeat || (uint)seat >= CrewRoster.MaxPlayers) return null;
            var member = members[seat];
            return member != null && member.Ready && member.Avatar && member.Avatar.gameObject.activeSelf ? member.Avatar : null;
        }

        /// <summary>Shows every linked member at its pose and hides the others.</summary>
        private void RefreshAvatars()
        {
            for (int seat = 0; seat < CrewRoster.MaxPlayers; seat++)
            {
                var member = members[seat];
                if (member == null) continue;
                bool shown = seat != LocalSeat && member.Ready && (IsGuest ? ready : link.Hosting);
                if (shown) ShowMember(member);
                else if (member.Avatar) member.Avatar.gameObject.SetActive(false);
            }
        }

        private void ShowMember(CrewMember member)
        {
            if (!member.Avatar)
            {
                if (!suit) suit = FieldProps.Finish();
                member.Figure = Characters.CharacterAvatar.Create("Crew " + (member.Seat + 1), miner.Elevator.Models, LookOf(member), suit);
                var avatar = member.Avatar = member.Figure.transform;
                // The host streams terrain round every member too (its intents are checked against colliders there).
                Voxel.VoxelPlanet.AddFocus(avatar);
                member.Tag = CrewNameTag.Create(avatar, 1.55f);
            }
            if (member.Tag) member.Tag.text = NameOf(member.Seat);
            member.Avatar.gameObject.SetActive(true);
            PlaceMember(member);
        }

        // ---------------------------------------------------------------- character looks (cosmetic only)

        /// <summary>Packet kind of a character look: guest → host (own look), host → guests (seat + look).</summary>
        public const string LookKind = "look";
        /// <summary>
        /// Display flags of a pose (cosmetic, network only): a tool is out; the tool is cutting right now; swimming; riding.
        /// Bits 4-5 carry the last one-shot gesture (<see cref="Characters.Gesture"/> Interact, Deliver, Wave as 1-3), bits 6-8
        /// a counter that changes with every new gesture, so a gesture plays once on every other client even though
        /// poses repeat ten times a second. Bit 9 says the feet have no ground (jump, fall, thrust); without it the figure
        /// stands or walks. Bit 10: the tool is held ready (charging, planned tunnel); bit 11, set by the host: the swarm or
        /// the thrown charge of the held tool is still out.
        /// </summary>
        public const int ActHolding = 1, ActWorking = 2, ActSwimming = 4, ActRiding = 8,
            ActGestureShift = 4, ActCounterShift = 6, ActAirborne = 512, ActAiming = 1024, ActToolOut = 2048;
        /// <summary>
        /// Bits 12-15: the emote the member holds (<see cref="Characters.Emote"/>: dancing, sitting, cheering, playing at
        /// a table); bits 16-17: the upper bits of the gesture code, so the wheel's gestures fit (<see cref="Fun.EmoteCode"/>, #543).
        /// </summary>
        public const int ActEmoteShift = Fun.EmoteCode.StateShift, ActGestureHighShift = Fun.EmoteCode.GestureHighShift,
            ActMask = 0xFFF | Fun.EmoteCode.Bits | ActClimbing | ActHanging;
        /// <summary>Bit 18: climbing on rock (instead of the airborne bit); bit 19: under a ceiling (#571).</summary>
        public const int ActClimbing = 1 << 18, ActHanging = 1 << 19;

        /// <summary>Guest: the host says that the own tool's swarm or thrown charge is still out (display only).</summary>
        internal bool OwnToolOut { get; private set; }

        private int gestureCode, gestureCounter;

        /// <summary>The local player did something worth a gesture (unload, use a terminal or building, greet): the
        /// crew sees it on this player's figure.</summary>
        public void ShowGesture(Characters.Gesture gesture)
        {
            if (gesture == Characters.Gesture.Switch) return;
            gestureCode = (int)gesture;
            gestureCounter = (gestureCounter + 1) & 7;
            GestureAt = Time.unscaledTime;
        }

        /// <summary>Last gesture of the local player and when it started (unscaled seconds); the own figure and the
        /// high-five rule read it.</summary>
        public Characters.Gesture LocalGesture => (Characters.Gesture)gestureCode;
        public float GestureAt { get; private set; } = float.NegativeInfinity;
        public int GestureCount => gestureCounter;

        /// <summary>The emote the local player holds (dance, sitting, cheering, playing at a table): the crew sees it on
        /// this player's figure for as long as it is set. Display only.</summary>
        public Characters.Emote LocalEmote { get; private set; }

        public void ShowEmote(Characters.Emote emote) => LocalEmote = emote;
        /// <summary>Host: least time between two accepted looks of one member (the editor sends on "apply" only).</summary>
        public const float LookInterval = .25f;

        private int LocalAct()
        {
            int act = Fun.EmoteCode.GestureBits(gestureCode) | gestureCounter << ActCounterShift;
            if (!miner) return act;
            if (miner.Riding != null) return act | ActRiding;
            if (miner.Swimming) act |= ActSwimming;
            else
            {
                act |= Fun.EmoteCode.StateBits(LocalEmote);
                // A switched-off controller (cutscene) keeps its last value, so it counts as standing.
                if (mover && mover.isActiveAndEnabled && !mover.Seated && !mover.IsGrounded)
                    act |= !mover.Climbing ? ActAirborne : mover.Hanging ? ActClimbing | ActHanging : ActClimbing;
            }
            var equipment = miner.Equipment;
            // Both hands are on the rock, unless the tool is cutting.
            if (equipment && equipment.HoldsTool && (act & ActSwimming) == 0 && ((act & ActClimbing) == 0 || equipment.Working))
                act |= ActHolding | (equipment.Working ? ActWorking : 0) | (equipment.Preparing ? ActAiming : 0) |
                    (equipment.ToolOut ? ActToolOut : 0);
            return act;
        }

        private static Characters.CharacterLook LookOf(CrewMember member) =>
            member.Look != null && Characters.CharacterLook.TryDecode(member.Look, out var look) ? look : Characters.CharacterLook.Default();

        /// <summary>The local look changed in the character screen: the host tells all guests, a guest tells the host.</summary>
        private void OnLookChanged(Characters.CharacterLook look)
        {
            if (IsGuest)
            {
                if (ready) SendOwnLook();
                return;
            }
            var host = members[CrewRoster.HostSeat];
            if (host != null) host.Look = look.Encode();
            if (link != null && link.Hosting && ReadyGuests > 0) SendToLinked(LookPacket(CrewRoster.HostSeat, host?.Look));
        }

        private void SendOwnLook() => Send(new CrewPacket { kind = LookKind, text = Characters.CharacterProfile.Current.Look.Encode() });

        private static CrewPacket LookPacket(int seat, string look) => new CrewPacket { kind = LookKind, seat = seat, text = look };

        /// <summary>Host: a member's own look. Invalid or too frequent looks are dropped; a member can only change its own seat.</summary>
        private void ReceiveLook(CrewMember member, string text)
        {
            if (!Characters.CharacterLook.TryDecode(text, out var look)) return;
            if (Time.unscaledTime - member.LookAt < LookInterval) return;
            member.LookAt = Time.unscaledTime;
            string clean = look.Encode();
            if (clean == member.Look) return;
            member.Look = clean;
            if (member.Figure) member.Figure.Apply(look);
            SendToLinked(LookPacket(member.Seat, clean));
        }

        /// <summary>Host: every known look to a member that just joined (late join, rejoin).</summary>
        private void SendLooksTo(CrewMember joined)
        {
            var host = members[CrewRoster.HostSeat];
            if (host != null) host.Look = Characters.CharacterProfile.Current.Look.Encode();
            for (int seat = 0; seat < CrewRoster.MaxPlayers; seat++)
            {
                var member = members[seat];
                if (member == null || member == joined || member.Look == null) continue;
                if (seat != CrewRoster.HostSeat && !member.Ready) continue;
                SendTo(joined, LookPacket(seat, member.Look));
            }
        }

        /// <summary>Guest: the host relays a member's look (validated again here).</summary>
        private void ApplyLook(int seat, string text)
        {
            if ((uint)seat >= CrewRoster.MaxPlayers || seat == LocalSeat) return;
            if (!Characters.CharacterLook.TryDecode(text, out var look)) return;
            var member = members[seat];
            if (member == null) return;
            member.Look = look.Encode();
            if (member.Figure) member.Figure.Apply(look);
        }

        /// <summary>Feeds a visible member's figure: motion from its poses, held tool, hand action and pack fill.</summary>
        private void DriveFigure(CrewMember member)
        {
            var figure = member.Figure;
            if (!figure) return;
            var rig = figure.Rig;
            if (!rig) return;
            int act = member.Act;
            rig.SetGrounded((act & ActAirborne) == 0);
            rig.Observe(member.Avatar.position, member.Avatar.rotation, Time.time);
            // A held emote (never while riding or swimming) puts the tool away.
            var emote = (act & (ActRiding | ActSwimming)) != 0 ? Characters.Emote.None : Fun.EmoteCode.State(act);
            bool holding = (act & ActHolding) != 0 && emote == Characters.Emote.None;
            rig.SetToolState(member.Tools.Level(member.Tools.Active), (act & ActAiming) != 0, (act & ActToolOut) != 0);
            figure.HoldTool(holding ? (int)member.Tools.Active : -1);
            rig.SetUpper(emote == Characters.Emote.Play ? Characters.UpperAction.Hold : !holding ? Characters.UpperAction.None
                : (act & ActWorking) != 0 ? Characters.UpperAction.Drill : Characters.UpperAction.Hold);
            rig.SetEmote(emote);
            rig.SetMode((act & ActRiding) != 0 ? Characters.BodyMode.Ride
                : (act & ActSwimming) != 0 ? Characters.BodyMode.Swim
                : (act & ActClimbing) == 0 ? Characters.BodyMode.Ground
                : (act & ActHanging) != 0 ? Characters.BodyMode.Hang : Characters.BodyMode.Climb);
            rig.SetPack(member.Pack);
            // one-shot gesture: plays when the counter moves (the first value seen only syncs, so a join replays nothing)
            int counter = act >> ActCounterShift & 7, code = Fun.EmoteCode.Gesture(act);
            if (member.GestureSeen >= 0 && counter != member.GestureSeen && Fun.EmoteCode.Playable(code))
            {
                rig.Play((Characters.Gesture)code);
                member.GestureAt = Time.unscaledTime;
                member.GestureCode = code;
            }
            member.GestureSeen = counter;
        }

        /// <summary>Member pose follows the moving station every frame when the member is aboard.</summary>
        private void PlaceMember(CrewMember member)
        {
            if (!member.Avatar) return;
            // Poses arrive ten times a second; between them the avatar moves on evenly (in the station in its own frame).
            if (member.ShownLocation != (int)member.Location)
            {
                member.Shown.Reset();
                member.ShownLocation = (int)member.Location;
            }
            member.Shown.Follow(member.Position, member.Rotation, Time.unscaledTime, out var position, out var rotation);
            if (member.Location == Station.CrewLocation.Station)
                member.Avatar.SetPositionAndRotation(miner.Hub.ToWorld(position), miner.Hub.ToWorld(rotation));
            // In a closed cab the figure kneels with the machine, not with the view of its player.
            else if ((member.Act & ActRiding) != 0 && miner.Vehicles && miner.Vehicles.RiddenBy(member.Seat) is { } ridden &&
                     miner.Vehicles.Driver(ridden) is { } machine && machine && machine.CabPose(out var place, out var facing))
                member.Avatar.SetPositionAndRotation(place, facing);
            else member.Avatar.SetPositionAndRotation(position, rotation);
            if (member.Figure)
                member.Figure.SitOn((member.Act & ActRiding) != 0 && miner.Vehicles && miner.Vehicles.RiddenBy(member.Seat) is { } hover &&
                                    miner.Vehicles.Saddle(hover, out var saddle) ? saddle : (Vector3?)null);
        }

        private void LateUpdate()
        {
            var view = miner && miner.View ? miner.View.transform : null;
            for (int seat = 0; seat < CrewRoster.MaxPlayers; seat++)
            {
                var member = members[seat];
                if (member == null || !member.Ready || !member.Avatar || !member.Avatar.gameObject.activeSelf) continue;
                PlaceMember(member);
                DriveFigure(member);
                if (member.Tag && view) CrewNameTag.Face(member.Tag.transform, view);
            }
        }

        private void OnApplicationQuit()
        {
            saves.Flush();
            if (Hosting && ReadyGuests > 0) SaveAutomatically();
        }

        private void OnDestroy()
        {
            // The next scene (title, lobby) reads the slots at once.
            saves.Flush();
            if (link != null)
            {
                link.PeerOpened -= OnOpen;
                link.PeerClosed -= OnClose;
                link.Received -= OnPacket;
                // A session's link is closed by the session (a lobby scene load in between keeps it open).
                if (!sessionOwned) link.Dispose();
                else if (CrewSession.Current == CrewSession.Phase.Game) CrewSession.End();
            }
            if (miner && miner.Planet) miner.Planet.CellMined -= TrackEdit;
            if (flora != null) flora.Removed -= TrackPlant;
            foreach (var member in members)
                if (member?.Avatar) Destroy(member.Avatar.gameObject);
            if (suit) Destroy(suit);
            Characters.CharacterProfile.LookChanged -= OnLookChanged;
            Application.runInBackground = previousBackground;
        }
    }
}
