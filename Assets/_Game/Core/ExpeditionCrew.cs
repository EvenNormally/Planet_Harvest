using System;
using System.Collections.Generic;
using System.IO;
using PlanetHarvest.Art;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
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
        /// <summary>Host → guest notice: localization key in <see cref="world"/>, argument here.</summary>
        public string text;
        /// <summary>"hello": the guest's save version (<see cref="ExpeditionSnapshot.CurrentVersion"/>); "reject": the host's.</summary>
        public int version;
        public ExpeditionSnapshot state;
        /// <summary>
        /// "cut": planet-local cells of the use beyond contact and start, at most <see cref="AlienToolRules.ShotPoints"/>:
        /// the bends of an arc strike (plasma lash 3) or the cells marked for a multi grab (gravity grapple 3). Empty for
        /// every other packet; the host checks each point and applies the same rules as for its own use.
        /// </summary>
        public Vector3[] points;
    }

    /// <summary>Host verdict on a guest's "hello" (<see cref="ExpeditionCrew.CheckHello"/>).</summary>
    public enum HelloVerdict { Accepted, NotHello, OtherVersion, OtherWorld }

    public sealed class ExpeditionCrew : MonoBehaviour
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
        private float rejectDropAt = -1;
        private string rejectMessage;
        public const int Port = 24781;
        private EarthMining miner;
        private readonly CrewConnection link = new CrewConnection();
        private readonly HarvestInventory otherPack = new HarvestInventory(EarthMining.PackCapacity);
        private readonly MiningTools otherTools = new MiningTools();
        private ToolUpgrades otherUpgrades;
        /// <summary>The partner's consumables (dynamite stock, blast level), kept by the host.</summary>
        private readonly Consumables otherConsumables = new Consumables();
        private float nextGuestThrow;
        /// <summary>Host: the guest's tool recharge, checked with the same rules as the host's own (small link slack).</summary>
        private readonly ToolCooldowns guestCooldowns = new ToolCooldowns();
        public const float GuestSlack = .05f;
        /// <summary>Host: the guest's continuous cut, stepped with the host's own clock while "suck" intents arrive.</summary>
        private readonly ContinuousCut guestCut = new ContinuousCut();
        private float guestSuckUntil = -1;
        /// <summary>Host: when the guest's charge began (host clock, -1 none) and the heat it started from.</summary>
        private float guestChargeBegan = -1, guestHeatStart;
        /// <summary>Seconds a continuous cut of the guest keeps running after the last "suck" intent.</summary>
        public const float SuckTimeout = .3f;
        /// <summary>Host: checked arc bends or multi grab marks of the guest's last "cut" (reused buffer).</summary>
        private readonly Vector3Int[] guestPoints = new Vector3Int[AlienToolRules.ShotPoints];
        private readonly List<Vector3Int> pendingCells = new List<Vector3Int>();
        /// <summary>Updates with more mined cells than this send them as a chunk delta.</summary>
        public const int BulkCells = 256;
        /// <summary>Guest: chunk groups of the join snapshot received so far.</summary>
        private readonly List<Vector3Int> terrainCells = new List<Vector3Int>();
        private int terrainEpoch = -1, terrainReceived;
        /// <summary>Chunks per terrain packet of the join snapshot.</summary>
        public const int ChunksPerTerrainPacket = 256;
        /// <summary>Diagnostics: bytes of the last join snapshot (terrain packets plus world packet).</summary>
        public long LastWorldBytes { get; private set; }
        private Transform avatar;
        private Material suit;
        private Rigidbody body;
        private Vector3 otherPosition;
        private Quaternion otherRotation = Quaternion.identity;
        private Station.CrewLocation otherLocation;
        /// <summary>Teleport the host granted the guest; stale pose packets from before it are ignored until it lands.</summary>
        private int grantedLocation = -1;
        private float grantedUntil;
        private DrillProfile otherProfile;
        private float nextTick, nextGuestCut;
        private bool ready;
        private int epoch;
        private float handshakeDeadline;
        private ExpeditionSnapshot priorSolo;
        private bool previousBackground;
        public bool IsGuest => priorSolo != null;
        public bool Hosting => link.Hosting;
        public bool Paired => ready;
        public string LinkStatus => UI.Localization.Text(IsGuest ? "crew.guest" : Hosting ? "crew.host" : "crew.solo");
        private string status = "crew.solo", statusArgument;
        public long PartnerLoad => otherPack.Amount;

        /// <summary>Host: the guest's pack and world position while the guest is on the planet (drift collector), else null.</summary>
        internal HarvestInventory PartnerPackOnPlanet(out Vector3 world)
        {
            world = otherPosition;
            return !IsGuest && ready && otherLocation == Station.CrewLocation.Planet ? otherPack : null;
        }

        /// <summary>Host: the guest's backpack uplink stage (its own skill set, Plan 3.2).</summary>
        internal int PartnerUplinkLevel => otherUpgrades != null ? otherUpgrades.Skills.UplinkLevel : 0;
        /// <summary>Diagnostics for profiling: bytes this side has sent and received on the crew link.</summary>
        public long NetworkBytesSent => link.BytesSent;
        public long NetworkBytesReceived => link.BytesReceived;
        /// <summary>Crew link status in the current language (stored as key and argument, translated on read).</summary>
        public string Status
        {
            get => statusArgument == null ? UI.Localization.Text(status) : UI.Localization.Format(status, statusArgument);
            private set { status = value; statusArgument = null; }
        }

        private void SetStatus(string key, object argument)
        {
            status = key;
            statusArgument = argument?.ToString();
        }
        private string SaveDirectory => Application.isBatchMode ? Application.temporaryCachePath : Application.persistentDataPath;
        public string SavePath => Path.Combine(SaveDirectory, "expedition-v1.json.gz");
        private string AutoPath => Path.Combine(SaveDirectory, "expedition-crew-auto.json.gz");

        internal void Initialize(EarthMining mining)
        {
            miner = mining;
            otherUpgrades = new ToolUpgrades(miner.Equipment.UpgradeCatalog);
            otherPack.Resize(otherUpgrades.Capacity);
            body = GetComponent<Rigidbody>();
            Vector3 spawn = miner.Planet.SpawnPosition();
            otherPosition = spawn + miner.Planet.transform.right * 2;
            otherRotation = Quaternion.FromToRotation(Vector3.up, (spawn - miner.Planet.transform.position).normalized);
            link.Opened += OnOpen;
            link.Closed += OnClose;
            link.Received += OnPacket;
            miner.Planet.CellMined += TrackEdit;
            previousBackground = Application.runInBackground;
        }

        private void Start()
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-harvestHost") Host();
                if (args[i] == "-harvestJoin" && i + 1 < args.Length) Join(args[++i]);
            }
        }

        private void TrackEdit(Vector3Int cell)
        {
            if (ready && link.Hosting) pendingCells.Add(cell);
        }

        public void Host()
        {
            if (Hosting || IsGuest) return;
            try
            {
                link.Host(Port);
                Application.runInBackground = true;
                SetStatus("crew.waiting", Port);
            }
            catch (Exception e) { SetStatus("crew.hostFailed", e.Message); }
        }

        public void Join(string address)
        {
            if (Hosting || IsGuest || string.IsNullOrWhiteSpace(address)) return;
            try
            {
                priorSolo = Capture(true);
                link.Join(address.Trim(), Port, Time.unscaledTime);
                Application.runInBackground = true;
                miner.Elevator.Replica = true;
                miner.Beams.Replica = true;
                miner.Robot.Replica = true;
                miner.Fleet.Replica = true;
                miner.Pump.Replica = true;
                Status = "crew.connecting";
            }
            catch (Exception e) { StopSession(); SetStatus("crew.joinFailed", e.Message); }
        }

        public void StopSession()
        {
            link.Dispose();
            if (priorSolo != null) RestoreSolo();
            Application.runInBackground = previousBackground;
            Status = "crew.solo";
        }

        private void RestoreSolo()
        {
            var saved = priorSolo;
            priorSolo = null;
            miner.Elevator.Replica = false;
            miner.Beams.Replica = false;
            miner.Robot.Replica = false;
            miner.Fleet.Replica = false;
            miner.Pump.Replica = false;
            miner.Hub.Replica = false;
            Apply(saved, true, false);
        }

        private void OnOpen()
        {
            ready = false;
            rejectDropAt = -1;
            handshakeDeadline = Time.unscaledTime + 15;
            if (link.Joined)
                Send(new CrewPacket { kind = "hello", world = miner.Planet.WorldKey, version = ExpeditionSnapshot.CurrentVersion });
        }

        private void OnClose()
        {
            bool wasHost = ready && priorSolo == null;
            if (wasHost) Save(AutoPath);
            ready = false;
            rejectDropAt = -1;
            pendingCells.Clear();
            // The guest's pack left (or this machine is back to its own world): no uplink time carries over.
            miner.ResetUplinks();
            if (avatar) avatar.gameObject.SetActive(false);
            if (priorSolo != null) RestoreSolo();
            if (!Hosting) Application.runInBackground = previousBackground;
            Status = Hosting ? "crew.rejoin" : "crew.lost";
        }

        /// <summary>
        /// Sends a full world: the mined cells as chunk-group packets of the same epoch, then the world packet with
        /// everything else (save version 9 layout, terrain left out).
        /// </summary>
        private void SendWorld(ExpeditionSnapshot state)
        {
            int next = ++epoch;
            var parts = ChunkDeltaCodec.EncodeParts(miner.Planet.Data.CellsPerChunk, miner.Planet.Data.Removed, ChunksPerTerrainPacket);
            long bytes = 0;
            foreach (var part in parts)
            {
                var packet = new CrewPacket { kind = "terrain", epoch = next, text = Convert.ToBase64String(part) };
                bytes += packet.text.Length;
                Send(packet);
            }
            state.terrain = null;
            state.terrainParts = parts.Count;
            var world = new CrewPacket { kind = "world", epoch = next, state = state };
            bytes += JsonUtility.ToJson(world).Length;
            LastWorldBytes = bytes;
            Send(world);
        }

        private ExpeditionSnapshot Capture(bool full)
        {
            // Running excavations hold blasted material in their overflow until they end; full snapshots (save, join)
            // finish them first so the material balance closes.
            if (full && miner.Excavations) miner.Excavations.CompleteAll();
            return new ExpeditionSnapshot
            {
                version = ExpeditionSnapshot.CurrentVersion, world = miner.Planet.WorldKey,
                // Large excavations (dynamite, giant machines) travel as a compact chunk delta instead of a cell list
                // (~43 bytes per cell as JSON, QA-001); the guest applies both forms additively.
                removed = full || pendingCells.Count > BulkCells ? Array.Empty<Vector3Int>() : pendingCells.ToArray(),
                terrain = full ? Convert.ToBase64String(miner.Planet.Data.EncodeRemoved())
                    : pendingCells.Count > BulkCells
                        ? Convert.ToBase64String(ChunkDeltaCodec.Encode(miner.Planet.Data.CellsPerChunk, pendingCells)) : null,
                host = WithLocation(MinerSnapshot.Capture(miner.Inventory, miner.Equipment.Tools, miner.Equipment.Upgrades,
                    miner.CrewPosition, miner.CrewRotation, miner.Profile), miner.Location, miner.Equipment.Consumables),
                guest = WithLocation(MinerSnapshot.Capture(otherPack, otherTools, otherUpgrades, otherPosition, otherRotation, otherProfile),
                    otherLocation, otherConsumables),
                stationPhase = miner.Hub.Phase,
                // Mid-sink saves and joins use the target depth (loading lands there directly), saves during the warning
                // the current depth: the anchor pillar is not released yet (B-10).
                platformDrop = miner.Elevator.PlatformSavedDrop,
                developer = DeveloperMode.Tainted,
                finaleDone = miner.FinaleDone,
                playSeconds = miner.PlaySeconds,
                vehicles = miner.Vehicles.Capture(full),
                freight = miner.Elevator.Freight.Capture(),
                logistics = miner.Beams.Capture(),
                robot = miner.Robot.Capture(),
                fleet = miner.Fleet.Capture(),
                water = miner.Pump.Pump.Capture(),
                plants = new List<Vector3Int>(miner.Landscape.Harvested).ToArray()
            };
        }

        private static MinerSnapshot WithLocation(MinerSnapshot state, Station.CrewLocation location, Consumables consumables = null)
        {
            state.location = (int)location;
            if (consumables != null) state.consumables = consumables.Capture();
            return state;
        }

        private void Apply(ExpeditionSnapshot state, bool full, bool guest)
        {
            var program = miner.Elevator.Freight.Program;
            state.Upgrade(program, miner.Rules.Upgrades);
            state.Validate(miner.Planet, miner.Rules, full);
            var cells = state.Cells(miner.Planet);
            if (full || cells.Length > 0) miner.Planet.ApplyCells(cells, full);
            var local = guest ? state.guest : state.host;
            var remote = guest ? state.host : state.guest;
            local.Apply(miner.Inventory, miner.Equipment.Tools, miner.Equipment.Upgrades);
            remote.Apply(otherPack, otherTools, otherUpgrades);
            miner.Equipment.Consumables.Restore(local.consumables);
            otherConsumables.Restore(remote.consumables);
            otherPosition = remote.position;
            otherRotation = remote.rotation;
            otherProfile = remote.profile;
            otherLocation = (Station.CrewLocation)remote.location;
            if (guest) { miner.Hub.Replica = true; miner.Hub.FollowPhase(state.stationPhase); if (full) miner.Hub.Snap(); }
            else if (full) miner.Hub.SetPhase(state.stationPhase);
            miner.Elevator.Freight.Restore(state.freight);
            if (full) miner.Elevator.SnapContainers();
            if (full || guest) miner.Elevator.RestorePlatform(state.platformDrop, full);
            if (full && state.developer) DeveloperMode.Tainted = true;
            // Ore compartment: MinerSnapshot.Apply grows an over-full pack to its contents; both packs return to their base
            // capacity plus reserve (never below the contents, no material is touched).
            miner.RefreshPack();
            otherPack.Fit(otherUpgrades.Capacity, otherUpgrades.Skills.OreCompartmentShare);
            // Finished expeditions load (or join) without replaying the cutscene; updates leave it to the "finale" packet.
            if (full) miner.RestoreFinale(state.finaleDone);
            if (full) miner.RestorePlayTime(state.playSeconds);
            miner.Beams.Restore(state.logistics);
            miner.Robot.Restore(state.robot);
            miner.Fleet.Restore(state.fleet);
            miner.Pump.Pump.Restore(state.water);
            miner.Vehicles.Restore(state.vehicles, full);
            if (full || state.plants.Length != miner.Landscape.HarvestedCount) miner.Landscape.ApplyHarvested(state.plants);
            if (full)
            {
                miner.Profile = local.profile;
                miner.PlaceSaved((Station.CrewLocation)local.location, local.position, local.rotation);
            }
            else if (guest && local.location != (int)miner.Location)
                miner.ArriveAt((Station.CrewLocation)local.location); // the host granted a teleport
            miner.Equipment.Refresh(miner.Inventory);
            if (full)
            {
                // A loaded world starts without running tool holds or recharges of the partner.
                guestCooldowns.Reset();
                guestCut.Release();
                guestSuckUntil = -1;
                guestChargeBegan = -1;
                guestHeatStart = 0;
                miner.ResetUplinks();
            }
            // Save version 16 → 17 (host and solo): the refund of the old tool levels and boni is shown once.
            if (full && !guest && state.migrationRefund > 0)
                miner.Notify(UI.Localization.Format("save.migratedRefund", state.migrationRefund));
            if (ready) ShowPartner();
        }

        public void Save() => Save(SavePath);

        public void Save(string path)
        {
            if (IsGuest) { Status = "crew.hostSaves"; return; }
            try
            {
                var state = Capture(true);
                state.Validate(miner.Planet, miner.Rules, true);
                ExpeditionSnapshot.Write(path, state);
                Status = "crew.saved";
            }
            catch (Exception e) { SetStatus("crew.saveFailed", e.Message); }
        }

        public void Load() => Load(File.Exists(AutoPath) && (!File.Exists(SavePath) ||
            File.GetLastWriteTimeUtc(AutoPath) > File.GetLastWriteTimeUtc(SavePath)) ? AutoPath : SavePath);

        public void Load(string path)
        {
            if (IsGuest) { Status = "crew.hostLoads"; return; }
            try
            {
                var state = ExpeditionSnapshot.Read(path);
                Apply(state, true, false);
                pendingCells.Clear();
                if (ready) SendWorld(Capture(true));
                Status = "crew.loaded";
            }
            catch (Exception e) { SetStatus("crew.loadFailed", e.Message); }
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
        /// the same placement call the guest preview used, and answers with a notice.
        /// </summary>
        public void RequestPlacement(string kind, Vector3 worldTarget, float yaw, Vector3 worldNormal, int port = 0)
        {
            if (!link.Joined || !ready) return;
            var command = Pose(kind);
            command.choice = port;
            command.target = miner.Planet.transform.InverseTransformPoint(worldTarget);
            command.normal = miner.Planet.transform.InverseTransformDirection(worldNormal);
            command.yaw = yaw;
            Send(command);
        }

        /// <summary>Guest driving a heavy vehicle: steer, throttle and pitch/floor axes plus the dig flag; the host simulates.</summary>
        public void RequestDrive(Vector3 axes, bool dig)
        {
            if (!link.Joined || !ready) return;
            var command = Pose("vehicle_drive", dig ? 1 : 0);
            command.target = axes;
            Send(command);
        }

        /// <summary>Host → guest: a notice (localization key) for the guest only; ignored without a linked guest.</summary>
        internal void NoticeGuest(string key, object argument = null)
        {
            if (ready && link.Hosting) Notice(key, argument);
        }

        private void Notice(string key, object argument = null) => Send(new CrewPacket
        {
            kind = "notice", epoch = epoch, world = key,
            text = argument is float f ? f.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) : argument?.ToString() ?? string.Empty
        });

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

        /// <summary>Host → guest: an already composed message (unload result) shown as a toast.</summary>
        private void SendText(string message) => Send(new CrewPacket { kind = "notice", epoch = epoch, world = "msg.raw", text = message });

        /// <summary>Host → guest: the finale starts (the guest plays the same cutscene; saves carry finaleDone).</summary>
        public void AnnounceFinale()
        {
            if (ready && link.Hosting) Send(new CrewPacket { kind = "finale", epoch = epoch });
        }

        /// <summary>
        /// Host → guest: a thrown dynamite charge (world launch point, velocity, blast radius). The guest flies a visual
        /// replica; the crater itself arrives with the mined cells of the next updates.
        /// </summary>
        internal void ShowCharge(Vector3 origin, Vector3 velocity, float radius)
        {
            if (!ready || !link.Hosting) return;
            Send(new CrewPacket { kind = "charge", epoch = epoch, position = origin, forward = velocity, yaw = radius });
        }

        /// <summary>Host → guest: a thrown micro singularity (visual replica; the crater arrives as mined cells).</summary>
        internal void ShowSingularity(Vector3 origin, Vector3 velocity, float radius)
        {
            if (!ready || !link.Hosting) return;
            Send(new CrewPacket { kind = "singularity", epoch = epoch, position = origin, forward = velocity, yaw = radius });
        }

        private CrewPacket Pose(string kind, int choice = 0) => new CrewPacket
        {
            kind = kind, epoch = epoch, position = miner.CrewPosition, rotation = miner.CrewRotation, profile = miner.Profile,
            location = (int)miner.Location,
            forward = miner.View.transform.forward, eye = miner.View.transform.position, choice = choice
        };

        private void Send(CrewPacket packet) => link.Send(JsonUtility.ToJson(packet));

        private void Update()
        {
            var keys = Keyboard.current;
            if (keys?.f5Key.wasPressedThisFrame == true) Save();
            if (keys?.f9Key.wasPressedThisFrame == true) Load();
            try
            {
                link.Tick(Time.unscaledTime);
                if (rejectDropAt >= 0 && Time.unscaledTime >= rejectDropAt)
                {
                    // Host: the refused guest had time to read the "reject" packet.
                    rejectDropAt = -1;
                    link.DropPeer();
                    SetStatus("crew.interrupted", rejectMessage);
                    return;
                }
                if (link.Connected && !ready && Time.unscaledTime > handshakeDeadline) throw new IOException("Keine Antwort der Crew.");
                if (ready && link.Hosting) StepGuestCut();
                if (!ready || Time.unscaledTime < nextTick) return;
                nextTick = Time.unscaledTime + .1f;
                if (link.Hosting)
                {
                    // Discovery unlock for the guest's backpack too (host decides, replicas follow).
                    miner.Elevator.Freight.Unlocks.Discover(otherPack);
                    Send(new CrewPacket { kind = "update", state = Capture(false) });
                    pendingCells.Clear();
                }
                else Send(Pose("pose"));
            }
            catch (Exception e)
            {
                link.DropPeer();
                SetStatus("crew.interrupted", e.Message);
            }
        }

        private Vector3 guestEye, guestForward;

        /// <summary>
        /// Host: one frame of the guest's suction trunk or twin rotor with the host's own clock and the same call as the
        /// host's own cut. Stops <see cref="SuckTimeout"/> after the last "suck" intent (the budget drops then).
        /// </summary>
        private void StepGuestCut()
        {
            if (guestSuckUntil < 0) return;
            var tool = otherTools.Active;
            if (Time.unscaledTime > guestSuckUntil || otherLocation != Station.CrewLocation.Planet || miner.Vehicles.RiddenBy(1) != null ||
                HandToolCatalog.Input(tool) != ToolInput.Continuous)
            {
                guestCut.Release();
                guestSuckUntil = -1;
                return;
            }
            var values = HandToolCatalog.Stage(tool, otherTools.Level(tool));
            bool has = Physics.Raycast(guestEye, guestForward, out var hit, values.Reach, ~0, QueryTriggerInteraction.Ignore) &&
                hit.collider.GetComponentInParent<Voxel.VoxelPlanet>() == miner.Planet;
            var cell = has ? miner.Planet.CellAt(hit) : default;
            Vector3 up = Planets.RadialGravity.Up(otherPosition, miner.Planet.transform.position);
            miner.StepContinuous(guestCut, otherPack, otherTools, otherProfile, guestEye, guestForward, otherPosition - up * 1.1f,
                has, cell, Time.deltaTime);
        }

        private void OnPacket(string json)
        {
            var packet = JsonUtility.FromJson<CrewPacket>(json);
            if (packet == null) throw new InvalidDataException("Leeres Paket.");
            if (link.Hosting)
            {
                if (!ready)
                {
                    if (rejectDropAt >= 0) return;
                    var verdict = CheckHello(packet.kind, packet.world, packet.version, miner.Planet.WorldKey, ExpeditionSnapshot.CurrentVersion);
                    if (verdict == HelloVerdict.OtherVersion)
                    {
                        // Clear refusal: the guest learns both versions, then the host drops it (RejectSeconds later).
                        Send(new CrewPacket { kind = "reject", world = "crew.versionMismatch", version = ExpeditionSnapshot.CurrentVersion });
                        rejectMessage = UI.Localization.Format("crew.versionMismatch", ExpeditionSnapshot.CurrentVersion, packet.version);
                        rejectDropAt = Time.unscaledTime + RejectSeconds;
                        miner.Notify(rejectMessage);
                        return;
                    }
                    if (verdict != HelloVerdict.Accepted)
                        throw new InvalidDataException("Unterschiedliche Planetenversionen.");
                    SendWorld(Capture(true));
                    ready = true;
                    Status = "crew.hostLinked";
                    ShowPartner();
                    return;
                }
                if (packet.epoch == epoch) HandleIntent(packet);
            }
            else
            {
                if (packet.kind == "reject")
                {
                    // The host refused this build (other game version): leave with a clear message.
                    string message = UI.Localization.Format("crew.versionMismatch", packet.version, ExpeditionSnapshot.CurrentVersion);
                    miner.Notify(message);
                    throw new InvalidDataException(message);
                }
                if (packet.kind == "notice")
                {
                    if (ready && !string.IsNullOrEmpty(packet.world)) miner.Notify(NoticeText(packet.world, packet.text));
                    return;
                }
                if (packet.kind == "finale")
                {
                    if (ready) miner.PlayFinaleFromHost();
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
                if (full) epoch = packet.epoch;
                Apply(packet.state, full, true);
                if (!ready) { ready = true; Status = "crew.guestLinked"; ShowPartner(); }
            }
        }

        private void HandleIntent(CrewPacket p)
        {
            if (!MinerSnapshot.ValidPose(p.position, p.rotation) || (uint)p.profile > 2 || (uint)p.location > 1) return;
            if (grantedLocation >= 0)
            {
                // Packets sent before the guest landed still carry the old place.
                if (p.location != grantedLocation && Time.unscaledTime < grantedUntil) return;
                grantedLocation = -1;
            }
            otherPosition = p.position;
            otherRotation = p.rotation;
            otherProfile = p.profile;
            otherLocation = (Station.CrewLocation)p.location;
            ShowPartner();
            if (p.kind == "pose") return;
            bool atBank = otherLocation == Station.CrewLocation.Station && Station.SpaceStationHub.NearBank(p.position);
            if (p.kind == "vehicle_buy")
            {
                // Buys only; stages come with "vehicle_upgrade".
                if ((uint)p.choice < Vehicles.VehicleBay.Count &&
                    miner.Vehicles.TryBuy((Vehicles.VehicleKind)p.choice, miner.Elevator.Freight, atBank))
                    miner.Hub.Bank.Celebrate();
                return;
            }
            if (p.kind == "vehicle_upgrade")
            {
                // choice = vehicle type, contact.x = the level the guest saw (a stale or repeated request buys nothing).
                if ((uint)p.choice >= Vehicles.VehicleBay.Count) return;
                var kind = (Vehicles.VehicleKind)p.choice;
                if (miner.Vehicles.TryUpgrade(kind, miner.Elevator.Freight, atBank, p.contact.x))
                {
                    miner.Hub.Bank.Celebrate();
                    int level = miner.Vehicles.Level(kind);
                    NoticeGuest("tool.stageBought", Vehicles.VehicleBay.Spec(kind).Name + "|" + level);
                    return;
                }
                if (!atBank) return;
                int current = miner.Vehicles.Level(kind);
                var block = miner.Vehicles.UpgradeState(kind, miner.Elevator.Freight, true);
                if (block == Vehicles.UpgradeBlock.Contracts)
                    NoticeGuest("vehicle.upgradeLocked", (current + 1) + "|" + Vehicles.VehicleBay.Spec(kind).UpgradeContracts(current));
                else if (block == Vehicles.UpgradeBlock.MaxLevel) NoticeGuest("vehicle.upgradeMax");
                return;
            }
            if (p.kind == "vehicle_mount")
            {
                if (otherLocation == Station.CrewLocation.Planet && (uint)p.choice < Vehicles.VehicleBay.Count)
                    miner.Vehicles.TryMount((Vehicles.VehicleKind)p.choice, 1, p.position);
                return;
            }
            if (p.kind == "vehicle_dismount")
            {
                // Heavy vehicles: E unloads near a beam hopper, otherwise the guest climbs off (same call as the host's E).
                string said = miner.Vehicles.Use(1, p.position, p.rotation);
                if (!string.IsNullOrEmpty(said)) SendText(said);
                return;
            }
            if (p.kind == "vehicle_call")
            {
                if (otherLocation == Station.CrewLocation.Planet && !miner.Vehicles.TryCall(1, p.position, p.rotation))
                    NoticeGuest("vehicle.callNone");
                return;
            }
            if (p.kind == "vehicle_drive")
            {
                miner.Vehicles.RemoteDrive(1, p.target, p.choice != 0);
                return;
            }
            if (p.kind == "vehicle_ramp")
            {
                // Tunnel borer stage 1+: R switches tube and ramp profile; only for the vehicle the guest rides.
                var ridden = miner.Vehicles.RiddenBy(1);
                if (ridden == null || (int)ridden.Value != p.choice) return;
                var driver = miner.Vehicles.Driver(ridden.Value);
                if (driver != null && driver.ToggleRamp()) NoticeGuest(driver.RampMode ? "heavy.rampOn" : "heavy.rampOff");
                return;
            }
            if (p.kind == "giant_robot_toggle")
            {
                // Same reach as aiming with E at the big body (the body is up to 9 m wide).
                if (otherLocation == Station.CrewLocation.Planet && (uint)p.choice < (uint)miner.Fleet.Count &&
                    Vector3.Distance(p.position, miner.Fleet.Body(p.choice).position) < 16)
                    SendText(miner.Fleet.Use(p.choice));
                return;
            }
            if (p.kind == "teleport")
            {
                bool onPad = otherLocation == Station.CrewLocation.Station ? Station.SpaceStationHub.OnPad(p.position)
                    : miner.BasePad.Contains(p.position);
                if (!onPad || (uint)p.choice > 1 || p.choice == p.location) return;
                otherLocation = (Station.CrewLocation)p.choice;
                if (otherLocation == Station.CrewLocation.Station)
                {
                    otherPosition = Station.SpaceStationHub.PadLocal + Vector3.up * 1.2f;
                    otherRotation = Quaternion.LookRotation(Vector3.back, Vector3.up);
                }
                else
                {
                    var arrival = miner.BasePad.Arrival(miner.Elevator.transform.position - miner.BasePad.transform.position);
                    otherPosition = arrival.position;
                    otherRotation = arrival.rotation;
                }
                grantedLocation = p.choice;
                grantedUntil = Time.unscaledTime + 3;
                (p.location == 1 ? miner.Hub.Pad : miner.BasePad).Flash();
                ShowPartner();
                return;
            }
            if (p.kind == "equip")
            {
                if ((uint)p.choice < MiningTools.Count) otherTools.Select((MiningTool)p.choice, miner.Elevator.Freight, atBank);
                return;
            }
            if (p.kind == "robot_remove")
            {
                Notice(miner.Robot.TryRemove() ? "build.robotRemoved" : "build.robotNotEmpty");
                return;
            }
            if (p.kind == "unbuild")
            {
                miner.Beams.TryRemoveLast(miner.Elevator.Freight);
                return;
            }
            if (p.kind == "skill")
            {
                // Skills are personal: the guest's own set, paid from the shared wallet, anywhere.
                if (otherUpgrades.Skills.TryBuy(p.choice, miner.Elevator.Freight))
                {
                    otherPack.Expand(otherUpgrades.Capacity);
                    // Ore compartment of the guest pack (skill "carry.ore"); a larger share never drops content.
                    otherPack.Fit(otherPack.Capacity, otherUpgrades.Skills.OreCompartmentShare);
                }
                return;
            }
            if (p.kind == "upgrade")
            {
                if ((uint)p.choice < UpgradeCatalog.AxisCount &&
                    otherUpgrades.TryBuy((UpgradeAxis)p.choice, miner.Elevator.Freight, atBank, otherPack)) miner.Hub.Bank.Celebrate();
                return;
            }
            if (p.kind == "tool_upgrade")
            {
                // Next stage of one owned tool of the guest: same call as the host's own purchase (contract gate, price).
                if ((uint)p.choice < MiningTools.Count && otherTools.Upgrade((MiningTool)p.choice, miner.Elevator.Freight, atBank))
                {
                    miner.Hub.Bank.Celebrate();
                    NoticeGuest("tool.stageBoughtGuest", MiningTools.Spec((MiningTool)p.choice).Name + " " + otherTools.Level((MiningTool)p.choice));
                }
                return;
            }
            if (p.kind == "scanner_upgrade")
            {
                if (otherTools.UpgradeScanner(miner.Elevator.Freight, atBank)) miner.Hub.Bank.Celebrate();
                return;
            }
            if (p.kind == "consumable_buy")
            {
                // choice = ConsumableKind for a bundle, -1 for the next Sprengladung level.
                bool bought = p.choice < 0 ? otherConsumables.TryBuyBlast(miner.Elevator.Freight, atBank)
                    : (uint)p.choice < Consumables.KindCount && otherConsumables.TryBuy((ConsumableKind)p.choice, miner.Elevator.Freight, atBank);
                if (bought) miner.Hub.Bank.Celebrate();
                return;
            }
            // Everything below acts on the planet surface.
            if (otherLocation != Station.CrewLocation.Planet) return;
            var elevator = miner.Elevator;
            float toBase = Vector3.Distance(p.position, elevator.transform.position);
            if (p.kind == "ship" || p.kind == "autoship")
            {
                // The terminal stands at the tower foot; the guest must be at the elevator.
                if (toBase > elevator.PlatformRadius + 4) return;
                if (p.kind == "ship")
                {
                    if (p.choice < 0) Notice(elevator.Freight.ShipContract() > 0 ? "ship.contractSent" : "ship.contractNothing", 1);
                    else if (elevator.Freight.Program.Contains((MaterialId)p.choice))
                        Notice(elevator.Freight.Ship((MaterialId)p.choice) ? "ship.sent" : "ship.tooLittle", ((MaterialId)p.choice).Name());
                }
                else if (elevator.Freight.Program.Contains((MaterialId)(p.choice & 255)))
                    elevator.Freight.SetAutoShip((MaterialId)(p.choice & 255), (p.choice & 256) != 0);
                return;
            }
            if (p.kind == "unload")
            {
                if (Vector3.Distance(p.eye, elevator.IntakePoint) > EarthMining.InteractReach + 1.5f) return;
                SendText(miner.UnloadAt(otherPack));
                return;
            }
            if (!((p.eye - p.position).sqrMagnitude < 4 && p.forward.sqrMagnitude > .98f && p.forward.sqrMagnitude < 1.02f)) return;
            if (p.kind == "throw")
            {
                // Same rules as the host's own throw: on foot, from the guest's eye, one stick from its own stock.
                if (Time.unscaledTime < nextGuestThrow || (uint)p.choice >= Consumables.KindCount || miner.Vehicles.RiddenBy(1) != null) return;
                nextGuestThrow = Time.unscaledTime + EarthMining.ThrowInterval * .8f;
                if (!otherConsumables.TryUse((ConsumableKind)p.choice)) { Notice("dynamite.empty"); return; }
                miner.LaunchDynamite(p.eye, p.forward, otherPack, otherConsumables.BlastRadius);
                return;
            }
            var guestTool = otherTools.Active;
            int guestLevel = otherTools.Level(guestTool);
            var spec = MiningTools.Spec(guestTool);
            var stage = HandToolCatalog.Stage(guestTool, guestLevel);
            if (p.kind == "singularity")
            {
                // Same rules as the host's own throw: on foot, the launcher in hand, its recharge or its detonator.
                if (spec.Action != ToolAction.Singularity || miner.Vehicles.RiddenBy(1) != null ||
                    otherLocation != Station.CrewLocation.Planet) return;
                miner.UseSingularity(otherPack, otherTools, guestCooldowns, Time.unscaledTime, GuestSlack, p.eye, p.forward);
                return;
            }
            if (p.kind == "plant")
            {
                // One plant per press; a short pause guards against floods.
                if (Time.unscaledTime < nextGuestCut) return;
                nextGuestCut = Time.unscaledTime + .2f;
                if (miner.Landscape.TryFindPlant(p.eye, p.forward, Mathf.Max(stage.Reach, EarthMining.InteractReach), out var plant) &&
                    plant == p.contact)
                    miner.HarvestPlant(otherPack, plant);
                return;
            }
            if (p.kind == "suck")
            {
                // Continuous tools: the guest streams its aim; the host cuts with its own clock (StepGuestCut).
                if (HandToolCatalog.Input(guestTool) != ToolInput.Continuous || miner.Vehicles.RiddenBy(1) != null) return;
                guestEye = p.eye;
                guestForward = p.forward;
                guestSuckUntil = Time.unscaledTime + SuckTimeout;
                return;
            }
            if (p.kind == "charge")
            {
                // A charge begins: the host clock bounds the heat the guest may claim at the break.
                if (HandToolCatalog.Input(guestTool) != ToolInput.Charge) return;
                guestChargeBegan = Time.unscaledTime;
                return;
            }
            if (p.kind == "build" || p.kind == "build_air" || p.kind == "robot_place")
            {
                HandlePlacement(p);
                return;
            }
            if (p.kind == "giant_robot_place")
            {
                // Same placement call as the host's build mode, the guest's eye for the reach test.
                if (!(p.target.sqrMagnitude < 1e6f) || !(Mathf.Abs(p.yaw) <= 3600) || !(p.normal.sqrMagnitude <= 1.01f)) return;
                var planetTransform = miner.Planet.transform;
                Notice(miner.Fleet.TryPlace(planetTransform.TransformPoint(p.target), out var refused, p.yaw,
                    planetTransform.TransformDirection(p.normal), p.eye, EarthMining.BuildReach) ? "giant.placed" : "msg.raw",
                    refused ?? string.Empty);
                return;
            }
            if (p.kind == "cut" && HandToolCatalog.Input(guestTool) == ToolInput.Plan)
            {
                // Planned tunnel: the armed cell need not be under the current aim, but within reach of the guest's eye.
                HandleGuestPlan(p, guestTool, guestLevel, stage);
                return;
            }
            float reach = p.kind == "cut" ? stage.Reach : EarthMining.InteractReach;
            if (!Physics.Raycast(p.eye, p.forward, out var hit, reach, ~0, QueryTriggerInteraction.Ignore)) return;
            if (p.kind == "hopper" && hit.collider.TryGetComponent(out BeamHopper hopper)) miner.Beams.LoadHopper(otherPack, hopper.Line);
            if (p.kind == "robot" && hit.collider.TryGetComponent(out Machines.DrillRobotMarker marker)) marker.Unit.Use(otherPack);
            if (p.kind == "pump" && hit.collider.TryGetComponent(out PumpStation pump)) pump.Use(otherPack);

            if (p.kind == "load" && hit.collider.TryGetComponent(out EarthCargoBin bin) && (int)bin.Material == p.choice)
                miner.Elevator.Freight.Load(otherPack, bin.Material);
            if (p.kind == "cut" && hit.collider.GetComponentInParent<Voxel.VoxelPlanet>() == miner.Planet &&
                miner.Planet.CellAt(hit) == p.contact)
                HandleGuestCut(p, guestTool, guestLevel, stage);
        }

        /// <summary>
        /// Host side of a guest's tool use at the aimed cell: the same input rule, recharge, stage values and gate as the
        /// host's own use. Heat is bounded by the host clock since the guest's "charge" intent, a sweep start must lie within
        /// the stage's reach of the guest's eye.
        /// </summary>
        private void HandleGuestCut(CrewPacket p, MiningTool tool, int level, HandToolStage stage)
        {
            var input = HandToolCatalog.Input(tool);
            if (input == ToolInput.Continuous || input == ToolInput.Throw || input == ToolInput.Plan) return;
            // Same room rule as the host's own strike: room for the aimed material (ore compartment included).
            if (otherPack.FreeFor(miner.Planet.Data.MaterialAt(p.contact)) < HarvestInventory.CubicMetre ||
                miner.Vehicles.RiddenBy(1) != null) return;
            var shot = EarthMining.ToolShot.Plain;
            if (input == ToolInput.Charge)
            {
                if (guestChargeBegan < 0) return;
                float bound = ChargeMeter.HeatAfter(guestHeatStart, Time.unscaledTime - guestChargeBegan + .15f, stage.ChargeSeconds);
                float claimed = float.IsNaN(p.yaw) ? 0 : Mathf.Clamp01(p.yaw);
                shot.Heat = Mathf.Min(claimed, bound);
                guestChargeBegan = -1;
                guestHeatStart = stage.Has(ToolFeature.ResidualHeat) ? shot.Heat * HandToolCatalog.ResidualHeat : 0;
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
                for (int i = 0; i < p.points.Length && count < guestPoints.Length; i++)
                {
                    var point = p.points[i];
                    if (!(point.sqrMagnitude < 1e8f)) continue;
                    var cell = Vector3Int.RoundToInt(point);
                    Vector3 world = miner.Planet.transform.TransformPoint(AlienToolRules.Centre(cell));
                    if (Vector3.Distance(world, p.eye) > stage.Reach + 1.5f) continue;
                    guestPoints[count++] = cell;
                }
                shot.Points = guestPoints;
                shot.PointCount = count;
            }
            shot.Eye = p.eye;
            shot.HasEye = true;
            if (!guestCooldowns.TryUse(tool, level, Time.unscaledTime, GuestSlack)) return;
            miner.UseTool(otherPack, otherTools, p.profile, p.contact, p.forward, 1, shot);
        }

        /// <summary>Host side of a guest's confirmed phase tunnel (armed cell, planned axis and length, all checked here).</summary>
        private void HandleGuestPlan(CrewPacket p, MiningTool tool, int level, HandToolStage stage)
        {
            if (otherPack.FreeForOre < HarvestInventory.CubicMetre || miner.Vehicles.RiddenBy(1) != null) return;
            float axisLength = p.normal.magnitude;
            if (!(axisLength > .9f && axisLength < 1.1f) || float.IsNaN(p.yaw) || Mathf.Abs(p.yaw) > 1000) return;
            Vector3 world = miner.Planet.transform.TransformPoint(AlienToolRules.Centre(p.contact));
            if (Vector3.Distance(world, p.eye) > stage.Reach + 1.5f || !miner.Planet.Data.IsSolid(p.contact)) return;
            if (!guestCooldowns.TryUse(tool, level, Time.unscaledTime, GuestSlack)) return;
            var shot = new EarthMining.ToolShot { Heat = 1, Length = p.yaw };
            miner.UseTool(otherPack, otherTools, p.profile, p.contact, miner.Planet.transform.TransformDirection(p.normal), 1, shot);
        }

        /// <summary>Host side of a guest build: same placement call, the guest's eye for the reach test.</summary>
        private void HandlePlacement(CrewPacket p)
        {
            if (!(p.target.sqrMagnitude < 1e6f) || !(Mathf.Abs(p.yaw) <= 3600) || !(p.normal.sqrMagnitude <= 1.01f)) return;
            var planet = miner.Planet.transform;
            Vector3 world = planet.TransformPoint(p.target);
            Vector3 normal = planet.TransformDirection(p.normal);
            bool robot = p.kind == "robot_place";
            var plan = robot ? miner.Robot.Plan(world, p.yaw, normal, p.eye, EarthMining.BuildReach)
                : miner.Beams.Plan(world, p.yaw, normal, p.eye, EarthMining.BuildReach, p.kind == "build_air");
            if (!plan.Valid) { Notice(plan.Reason, plan.Argument); return; }
            int mast = miner.Beams.MastCount + 1;
            bool hopper = !miner.Beams.HasHopper;
            var line = miner.Beams.Active;
            // choice = port the guest aimed at (0 = none): the host connects to it when the mast reaches it.
            bool built = robot ? miner.Robot.TryPlace(world, out _, p.yaw, normal, p.eye, EarthMining.BuildReach)
                : miner.Beams.TryBuild(world, miner.Elevator.Freight, out _, p.yaw, normal, p.eye, EarthMining.BuildReach, p.kind == "build_air", p.choice);
            if (!built) Notice("place.credits", robot ? miner.Robot.Settings.Price : miner.Beams.NextPrice);
            else if (robot) Notice("build.robotPlaced");
            else if (line != null && line.Port > 0 && miner.Beams.IsConnected(line))
                Notice("build.portConnected", miner.Beams.PortMaterial(line.Port).Name());
            else Notice("build.built", hopper ? UI.Localization.Text("build.hopper") : UI.Localization.Format("build.mast", mast));
        }

        /// <summary>The partner's avatar (rides vehicles on this machine), or null before pairing.</summary>
        public Transform PartnerAvatar => ready && avatar && avatar.gameObject.activeSelf ? avatar : null;

        private void ShowPartner()
        {
            if (!avatar)
            {
                avatar = new GameObject("Alien · Crew").transform;
                // The host streams terrain round the partner too (its intents are checked against colliders there).
                Voxel.VoxelPlanet.AddFocus(avatar);
                suit = FieldProps.Finish();
                if (miner.Elevator.Models && miner.Elevator.Models.Spawn(GameModel.AlienCrew, avatar, suit))
                {
                    avatar.gameObject.SetActive(true);
                    PlacePartner();
                    return;
                }
                Color green = new Color(.47f,.88f,.62f);
                FieldProps.Part(avatar,"Anzug",PrimitiveType.Capsule,Vector3.down*.18f,new Vector3(.62f,.67f,.58f),new Color(.98f,.6f,.16f),suit);
                FieldProps.Part(avatar,"Kopf",PrimitiveType.Sphere,Vector3.up*.66f,new Vector3(.8f,.74f,.68f),green,suit);
                FieldProps.Part(avatar,"Rucksack",PrimitiveType.Cube,new Vector3(0,0,-.32f),new Vector3(.5f,.64f,.27f),new Color(.38f,.29f,.55f),suit);
                foreach (int side in new[] { -1,1 })
                    FieldProps.Part(avatar,"Auge",PrimitiveType.Sphere,new Vector3(side*.18f,.73f,.26f),
                        new Vector3(.16f,.22f,.12f),new Color(.11f,.14f,.20f),suit);
            }
            avatar.gameObject.SetActive(true);
            PlacePartner();
        }

        /// <summary>Partner pose follows the moving station every frame when the partner is aboard.</summary>
        private void PlacePartner()
        {
            if (!avatar) return;
            if (otherLocation == Station.CrewLocation.Station)
                avatar.SetPositionAndRotation(miner.Hub.ToWorld(otherPosition), miner.Hub.ToWorld(otherRotation));
            else avatar.SetPositionAndRotation(otherPosition, otherRotation);
        }

        private void LateUpdate()
        {
            if (ready && avatar && avatar.gameObject.activeSelf) PlacePartner();
        }

        private void OnApplicationQuit()
        {
            if (Hosting && ready) Save(AutoPath);
        }

        private void OnDestroy()
        {
            link.Closed -= OnClose;
            link.Dispose();
            if (miner && miner.Planet) miner.Planet.CellMined -= TrackEdit;
            if (avatar) Destroy(avatar.gameObject);
            if (suit) Destroy(suit);
            Application.runInBackground = previousBackground;
        }
    }
}
