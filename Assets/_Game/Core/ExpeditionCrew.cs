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
        public ExpeditionSnapshot state;
    }

    public sealed class ExpeditionCrew : MonoBehaviour
    {
        public const int Port = 24781;
        private EarthMining miner;
        private readonly CrewConnection link = new CrewConnection();
        private readonly HarvestInventory otherPack = new HarvestInventory(EarthMining.PackCapacity);
        private readonly MiningTools otherTools = new MiningTools();
        private ToolUpgrades otherUpgrades;
        private readonly List<Vector3Int> pendingCells = new List<Vector3Int>();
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
            miner.Pump.Replica = false;
            miner.Hub.Replica = false;
            Apply(saved, true, false);
        }

        private void OnOpen()
        {
            ready = false;
            handshakeDeadline = Time.unscaledTime + 15;
            if (link.Joined) Send(new CrewPacket { kind = "hello", world = miner.Planet.WorldKey });
        }

        private void OnClose()
        {
            bool wasHost = ready && priorSolo == null;
            if (wasHost) Save(AutoPath);
            ready = false;
            pendingCells.Clear();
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
            return new ExpeditionSnapshot
            {
                version = ExpeditionSnapshot.CurrentVersion, world = miner.Planet.WorldKey,
                removed = full ? Array.Empty<Vector3Int>() : pendingCells.ToArray(),
                terrain = full ? Convert.ToBase64String(miner.Planet.Data.EncodeRemoved()) : null,
                host = WithLocation(MinerSnapshot.Capture(miner.Inventory, miner.Equipment.Tools, miner.Equipment.Upgrades,
                    miner.CrewPosition, miner.CrewRotation, miner.Profile), miner.Location),
                guest = WithLocation(MinerSnapshot.Capture(otherPack, otherTools, otherUpgrades, otherPosition, otherRotation, otherProfile),
                    otherLocation),
                stationPhase = miner.Hub.Phase,
                // Mid-sink saves and joins use the target depth: loading lands there directly.
                platformDrop = miner.Elevator.PlatformTarget,
                developer = DeveloperMode.Tainted,
                vehicles = miner.Vehicles.Capture(full),
                freight = miner.Elevator.Freight.Capture(),
                logistics = miner.Beams.Capture(),
                robot = miner.Robot.Capture(),
                water = miner.Pump.Pump.Capture(),
                plants = new List<Vector3Int>(miner.Landscape.Harvested).ToArray()
            };
        }

        private static MinerSnapshot WithLocation(MinerSnapshot state, Station.CrewLocation location)
        {
            state.location = (int)location;
            return state;
        }

        private void Apply(ExpeditionSnapshot state, bool full, bool guest)
        {
            var program = miner.Elevator.Freight.Program;
            state.Upgrade(program);
            state.Validate(miner.Planet, miner.Rules, full);
            var cells = state.Cells(miner.Planet);
            if (full || cells.Length > 0) miner.Planet.ApplyCells(cells, full);
            var local = guest ? state.guest : state.host;
            var remote = guest ? state.host : state.guest;
            local.Apply(miner.Inventory, miner.Equipment.Tools, miner.Equipment.Upgrades);
            remote.Apply(otherPack, otherTools, otherUpgrades);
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
            miner.Beams.Restore(state.logistics);
            miner.Robot.Restore(state.robot);
            miner.Pump.Pump.Restore(state.water);
            miner.Vehicles.Restore(state.vehicles);
            if (full || state.plants.Length != miner.Landscape.HarvestedCount) miner.Landscape.ApplyHarvested(state.plants);
            if (full)
            {
                miner.Profile = local.profile;
                miner.PlaceSaved((Station.CrewLocation)local.location, local.position, local.rotation);
            }
            else if (guest && local.location != (int)miner.Location)
                miner.ArriveAt((Station.CrewLocation)local.location); // the host granted a teleport
            miner.Equipment.Refresh(miner.Inventory);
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

        private void Notice(string key, object argument = null) => Send(new CrewPacket
        {
            kind = "notice", epoch = epoch, world = key,
            text = argument is float f ? f.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) : argument?.ToString() ?? string.Empty
        });

        /// <summary>Host → guest: an already composed message (unload result) shown as a toast.</summary>
        private void SendText(string message) => Send(new CrewPacket { kind = "notice", epoch = epoch, world = "msg.raw", text = message });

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
                if (link.Connected && !ready && Time.unscaledTime > handshakeDeadline) throw new IOException("Keine Antwort der Crew.");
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

        private void OnPacket(string json)
        {
            var packet = JsonUtility.FromJson<CrewPacket>(json);
            if (packet == null) throw new InvalidDataException("Leeres Paket.");
            if (link.Hosting)
            {
                if (!ready)
                {
                    if (packet.kind != "hello" || packet.world != miner.Planet.WorldKey)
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
                if (packet.kind == "notice")
                {
                    if (ready && !string.IsNullOrEmpty(packet.world))
                        miner.Notify(UI.Localization.Format(packet.world, packet.text ?? string.Empty));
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
                if ((uint)p.choice < Vehicles.VehicleBay.Count && miner.Vehicles.TryBuy((Vehicles.VehicleKind)p.choice, miner.Elevator.Freight, atBank))
                    miner.Hub.Bank.Celebrate();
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
                miner.Vehicles.Dismount(1, p.position, p.rotation);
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
            if (p.kind == "upgrade")
            {
                if ((uint)p.choice < UpgradeCatalog.AxisCount &&
                    otherUpgrades.TryBuy((UpgradeAxis)p.choice, miner.Elevator.Freight, atBank, otherPack)) miner.Hub.Bank.Celebrate();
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
            var spec = MiningTools.Spec(otherTools.Active);
            if (p.kind == "plant")
            {
                if (Time.unscaledTime < nextGuestCut) return;
                nextGuestCut = Time.unscaledTime + otherUpgrades.RepeatSeconds(spec.RepeatSeconds);
                if (miner.Landscape.TryFindPlant(p.eye, p.forward, spec.Reach, out var plant) && plant == p.contact)
                    miner.HarvestPlant(otherPack, plant);
                return;
            }
            if (p.kind == "build" || p.kind == "build_air" || p.kind == "robot_place")
            {
                HandlePlacement(p);
                return;
            }
            float reach = p.kind == "cut" ? spec.Reach : EarthMining.InteractReach;
            if (!Physics.Raycast(p.eye, p.forward, out var hit, reach, ~0, QueryTriggerInteraction.Ignore)) return;
            if (p.kind == "hopper" && hit.collider.TryGetComponent(out BeamHopper hopper)) miner.Beams.LoadHopper(otherPack, hopper.Line);
            if (p.kind == "robot" && hit.collider.TryGetComponent(out Machines.DrillRobotMarker marker)) marker.Unit.Use(otherPack);
            if (p.kind == "pump" && hit.collider.TryGetComponent(out PumpStation pump)) pump.Use(otherPack);

            if (p.kind == "load" && hit.collider.TryGetComponent(out EarthCargoBin bin) && (int)bin.Material == p.choice)
                miner.Elevator.Freight.Load(otherPack, bin.Material);
            if (p.kind == "cut" && Time.unscaledTime >= nextGuestCut && hit.collider.GetComponentInParent<Voxel.VoxelPlanet>() == miner.Planet)
            {
                nextGuestCut = Time.unscaledTime + otherUpgrades.RepeatSeconds(spec.RepeatSeconds);
                if (miner.Planet.CellAt(hit) == p.contact)
                    miner.Cut(otherPack, otherTools.Active, p.profile, p.contact, p.forward, otherUpgrades.RadiusMultiplier);
            }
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
