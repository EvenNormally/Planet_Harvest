using System.Collections.Generic;
using PlanetHarvest.Core;
using PlanetHarvest.Logistics;
using PlanetHarvest.Planets;
using PlanetHarvest.Player;
using PlanetHarvest.Voxel;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PlanetHarvest.Mining
{
    [DefaultExecutionOrder(-10), RequireComponent(typeof(RadialPlayer))]
    public sealed class EarthMining : MonoBehaviour
    {
        public const float InteractReach = 5f;
        public const float BuildReach = 7f;

        [SerializeField] private VoxelPlanet planet;
        [SerializeField] private Camera view;
        [SerializeField] private FieldEquipment equipmentPrefab;
        [SerializeField] private EarthElevator elevatorPrefab;
        private RadialPlayer player;
        private UI.EarthHud hud;
        private MiningDebris debris;
        private AlienToolFx alienFx;
        private Audio.ExpeditionAudio feedback;
        private EarthLandscape landscape;
        /// <summary>When each tool may strike again: a long cooldown (swarm, singularity) does not block the other tools.</summary>
        private float[] toolReadyAt;
        private ref float NextStrike => ref ReadyAt(Equipment.Tools.Active);
        public FieldEquipment Equipment { get; private set; }
        public EarthElevator Elevator { get; private set; }
        /// <summary>Teleporter pad at the landing base (replaces the former workbench, see DECISIONS.md).</summary>
        public Station.TeleportPad BasePad { get; private set; }
        /// <summary>Ground site where vehicles park (the old pad site beside the base; the pad itself is on the deck).</summary>
        public Transform ParkingAnchor { get; private set; }
        /// <summary>True when the base pad is the teleporter built into the elevator deck (model v5).</summary>
        public bool PadOnDeck { get; private set; }
        /// <summary>The orbital hub with the second pad and the upgrade bank.</summary>
        public Station.SpaceStationHub Hub { get; private set; }
        public Station.CrewLocation Location { get; private set; } = Station.CrewLocation.Planet;
        public global::PlanetHarvest.Vehicles.VehicleBay Vehicles { get; private set; }
        /// <summary>Parked vehicle within reach (HUD hint), or null.</summary>
        public global::PlanetHarvest.Vehicles.VehicleKind? NearVehicle { get; private set; }
        /// <summary>Rider id of this machine in host terms: 0 host/solo, 1 guest.</summary>
        public int RiderId => Crew != null && Crew.IsGuest ? 1 : 0;
        public global::PlanetHarvest.Vehicles.VehicleKind? Riding => Vehicles ? Vehicles.RiddenBy(RiderId) : null;
        /// <summary>True while the player stands on the pad of the current location.</summary>
        public bool AtPad { get; private set; }
        /// <summary>At a grav lift end: 1 on the deck (E rides to the rim), 2 at the rim (E rides up), else 0.</summary>
        public int AtLift { get; private set; }
        /// <summary>Riding a grav lift (no mining, no other interaction).</summary>
        public bool OnLift => lift != null;
        private Logistics.GravLift lift;
        private bool liftFromDeck;
        private float liftDistance;
        private Vector3 liftFrom, liftTo;
        /// <summary>Unscaled time of the last teleport (HUD flash, VFX).</summary>
        public float LastTeleport { get; private set; } = -10;
        public BeamNetwork Beams { get; private set; }
        /// <summary>Shared per-frame budget for large excavations (dynamite, heavy vehicles, giant robots).</summary>
        public ExcavationScheduler Excavations { get; private set; }
        public bool EndingShown { get; private set; }
        private float nextEndingCheck;
        /// <summary>The heart was collected (finale played or loaded as done): the expedition is over, free roam continues.</summary>
        public bool FinaleDone { get; private set; }
        private double playedBefore;
        private float playClockStart;
        /// <summary>Total play time of the expedition (saved since v16, B-16): earlier sessions plus this one.</summary>
        public double PlaySeconds => playedBefore + (Time.timeSinceLevelLoad - playClockStart);

        /// <summary>Loading a save: its play time continues from now.</summary>
        public void RestorePlayTime(double seconds)
        {
            playedBefore = seconds;
            playClockStart = Time.timeSinceLevelLoad;
        }
        /// <summary>Finale cutscene (ship lifts the planet heart, ENTSCHEIDUNGEN.md #104).</summary>
        public UI.FinaleCutscene Finale { get; private set; }
        private int protectedCells, protectedCountedAt = -1;
        private float nextProtectedCount;
        private Transform scanPing;
        private float scanPingUntil;
        public Machines.DrillRobotUnit Robot { get; private set; }
        public Machines.DrillRobotUnit AimedRobot { get; private set; }
        /// <summary>Giant mining robots (fleet, placed with H in the build mode).</summary>
        public Machines.GiantRobotFleet Fleet { get; private set; }
        /// <summary>Fleet index of the aimed giant robot, -1 when none.</summary>
        public int AimedGiant { get; private set; } = -1;
        public PumpStation Pump { get; private set; }
        public bool AtPump { get; private set; }
        public bool AimingAtPlant { get; private set; }
        public EarthLandscape Landscape => landscape;
        private ExpeditionRules rules;
        public ExpeditionRules Rules => rules ??= new ExpeditionRules(Elevator.Freight.Program, Equipment.UpgradeCatalog,
            Elevator.BeamSettings, Elevator.RobotSettings, Elevator.WaterSettings, landscape.IsPlant);
        public bool AtHopper { get; private set; }
        /// <summary>Chain of the aimed hopper (filter, fill), null when not aiming at one.</summary>
        public Logistics.BeamLine AimedHopper { get; private set; }
        /// <summary>Aiming at the elevator intake hopper (E held: unload the whole backpack, sorted).</summary>
        public bool AtIntake { get; private set; }
        /// <summary>Aiming at the shipping terminal at the tower foot (E: shipping menu).</summary>
        public bool AtTerminal { get; private set; }
        /// <summary>Progress of the held E at the intake (0..1, HUD ring).</summary>
        public float UnloadProgress { get; private set; }
        private float unloadHeld;
        private bool unloadDone;
        /// <summary>Feedback of the last build attempt for the HUD.</summary>
        public string BuildMessage { get; private set; } = string.Empty;
        /// <summary>Unscaled time of the last <see cref="BuildMessage"/> change (toast queue in the HUD).</summary>
        public float MessageTime { get; private set; } = -10;
        /// <summary>Shared placement rules of this planet (terrain probe, overlap, protected zones, water).</summary>
        public Planets.Placement.PlanetPlacement Placement { get; private set; }
        public BuildPlanner Planner { get; private set; }

        /// <summary>Shows a short status message (build result, teleport, scanner).</summary>
        public void Notify(string message)
        {
            BuildMessage = message ?? string.Empty;
            MessageTime = Time.unscaledTime;
        }
        public bool AtWorkshop { get; private set; }
        public FieldMenu Menu { get; private set; }
        public EarthCargoBin Bin { get; private set; }
        public const long PackCapacity = 24 * HarvestInventory.CubicMetre;
        public HarvestInventory Inventory { get; } = new HarvestInventory(PackCapacity);
        public DrillProfile Profile { get; internal set; }
        public ExpeditionCrew Crew { get; private set; }
        public VoxelPlanet Planet => planet;
        internal Camera View => view;
        private readonly List<Vector3Int> cut = new List<Vector3Int>(64);
        internal List<Vector3Int> Cut(HarvestInventory pack, MiningTool tool, DrillProfile profile,
            Vector3Int cell, Vector3 forward, float radiusMultiplier)
        {
            // Developer mode "big drill" only enlarges the local player's own cuts.
            float scale = MiningTools.Spec(tool).CutScale * radiusMultiplier * (pack == Inventory ? Core.DeveloperMode.CutBoost : 1);
            DrillStroke.Cut(planet, pack, cell, planet.transform.InverseTransformDirection(forward),
                profile, scale, IsFoundation, cut);
            return cut;
        }

        /// <summary>Seconds between two uses of a tool: stroke tools follow the speed upgrade, alien tools their own pace.</summary>
        public static float ToolInterval(ToolSpec spec, ToolUpgrades upgrades) =>
            spec.Alien || upgrades == null ? spec.RepeatSeconds : upgrades.RepeatSeconds(spec.RepeatSeconds);

        /// <summary>Running nanite swarm per crew member (0 host or solo, 1 guest); host side only.</summary>
        private readonly VeinJob[] swarms = new VeinJob[2];
        public VeinJob Swarm(int owner) => (uint)owner < (uint)swarms.Length ? swarms[owner] : null;

        /// <summary>
        /// Host side of a tool use for every crew member (solo, host, and the host's check of a guest's "cut"): a stroke
        /// tool cuts at once, an alien tool queues its excavation or sends its swarm. True if something started or was cut.
        /// </summary>
        internal bool UseTool(HarvestInventory pack, MiningTools tools, ToolUpgrades upgrades, DrillProfile profile,
            Vector3Int cell, Vector3 forward, int owner)
        {
            var tool = tools.Active;
            var spec = MiningTools.Spec(tool);
            switch (spec.Action)
            {
                case ToolAction.Stroke:
                    return Cut(pack, tool, profile, cell, forward, upgrades != null ? upgrades.RadiusMultiplier : 1).Count > 0;
                case ToolAction.Excavate:
                    return StartExcavation(pack, tool, tools.Level(tool), cell, forward, owner);
                case ToolAction.Swarm:
                    return StartSwarm(pack, tool, tools.Level(tool), cell, owner);
                default:
                    return false;
            }
        }

        private bool StartExcavation(HarvestInventory pack, MiningTool tool, int level, Vector3Int cell, Vector3 forward, int owner)
        {
            if (!Excavations || !planet.Data.IsSolid(cell) || IsFoundation(cell) || pack.Free < HarvestInventory.CubicMetre) return false;
            var shape = AlienToolRules.Shape(tool, level, AlienToolRules.Centre(cell), planet.transform.InverseTransformDirection(forward));
            var job = new ExcavationJob(shape, pack, IsFoundation, null, AlienToolRules.MaterialScale(tool));
            job.Ended += ended => AlienCutEnded(ended, tool, owner);
            if (!Excavations.Enqueue(job)) Excavations.RunNow(job);
            return true;
        }

        private void AlienCutEnded(ExcavationJob job, MiningTool tool, int owner)
        {
            if (job.State == ExcavationState.Full) NoticeTo(owner, "alien.full");
        }

        private bool StartSwarm(HarvestInventory pack, MiningTool tool, int level, Vector3Int cell, int owner)
        {
            if (!Excavations || (uint)owner >= (uint)swarms.Length || IsFoundation(cell)) return false;
            if (swarms[owner] != null && swarms[owner].Running) { NoticeTo(owner, "alien.swarmBusy"); return false; }
            var material = planet.Data.MaterialAt(cell);
            if (material == MaterialId.None || !material.IsTerrain() || pack.Free < HarvestInventory.CubicMetre) return false;
            var spec = MiningTools.Spec(tool);
            var job = new VeinJob(cell, material, pack, MiningTools.SwarmCells(tool, level), spec.Pace, IsFoundation);
            job.Ended += ended => NoticeTo(owner, "alien.swarmDone", $"{ended.Mined}|{ended.Material.Name()}");
            if (!Excavations.Enqueue(job)) return false;
            swarms[owner] = job;
            NoticeTo(owner, "alien.swarmOut", $"{material.Name()}|{job.Limit}");
            return true;
        }

        /// <summary>A notice for one crew member: shown here for the local player, sent to the guest otherwise.</summary>
        private void NoticeTo(int owner, string key, string argument = null)
        {
            string[] parts = argument?.Split('|');
            if (owner == RiderId)
            {
                if (parts == null) Notify(UI.Localization.Text(key));
                else if (parts.Length == 1) Notify(UI.Localization.Format(key, parts[0]));
                else Notify(UI.Localization.Format(key, parts[0], parts[1]));
            }
            else if (Crew) Crew.NoticeGuest(key, argument);
        }

        /// <summary>Local look and sound of a singularity collapsing at <paramref name="world"/> (every client, also replicas).</summary>
        internal void ShowImplosion(Vector3 world, float radius)
        {
            float distance = view ? Vector3.Distance(view.transform.position, world) : float.MaxValue;
            if (alienFx) alienFx.Implosion(world, RadialGravity.Up(world, planet.transform.position), radius, view);
            if (feedback) feedback.Implosion(distance, radius * 8);
        }

        /// <summary>Seconds left before the singularity launcher can throw again (HUD).</summary>
        public float SingularityCooldown => Mathf.Max(0, ReadyAt(MiningTool.SingularityLauncher) - Time.time);

        private ref float ReadyAt(MiningTool tool)
        {
            if (toolReadyAt == null || toolReadyAt.Length != MiningTools.Count) toolReadyAt = new float[MiningTools.Count];
            return ref toolReadyAt[(int)tool];
        }

        /// <summary>Host side for both crew members: throws a micro singularity and shows it to the guest.</summary>
        internal SingularityCharge LaunchSingularity(Vector3 eye, Vector3 forward, HarvestInventory pack, float radius)
        {
            Vector3 origin = eye + forward.normalized * .8f;
            Vector3 velocity = SingularityCharge.ThrowVelocity(forward, RadialGravity.Up(origin, planet.transform.position));
            var charge = SingularityCharge.Launch(this, origin, velocity, radius, pack);
            if (charge && Crew) Crew.ShowSingularity(origin, velocity, radius);
            return charge;
        }

        public bool IsFoundation(Vector3Int cell) => IsProtected(planet.transform.TransformPoint((Vector3)cell + Vector3.one * .5f));

        /// <summary>World point inside the elevator protection or below the base pad (mining and building refused).</summary>
        public bool IsProtected(Vector3 world)
        {
            if (Elevator && Elevator.InFootprint(Elevator.transform.InverseTransformPoint(world))) return true;
            if (!BasePad || PadOnDeck) return false;
            Vector3 pad = BasePad.transform.InverseTransformPoint(world);
            return Mathf.Abs(pad.x) < 1.6f && Mathf.Abs(pad.z) < 1.6f && pad.y < 1.5f && pad.y > -(padFoundation + 1.5f);
        }
        public MaterialId Target { get; private set; }
        private float padFoundation;

        private void Awake() => player = GetComponent<RadialPlayer>();

        private void Start()
        {
            hud = GetComponent<UI.EarthHud>();
            Equipment = Instantiate(equipmentPrefab, view.transform, false);
            Equipment.Select(0, Inventory);
            Inventory.Resize(Equipment.Upgrades.Capacity);
            Elevator = Instantiate(elevatorPrefab, planet.transform.parent);
            Placement = new Planets.Placement.PlanetPlacement(planet, Elevator.PlacementRules);
            Placement.Protect(IsProtected);
            Placement.Keep(world => Elevator.Occupies(world));
            Elevator.Place(planet, Placement);
            Elevator.PlatformNotice += (key, argument) => Notify(UI.Localization.Format(key, argument));
            // B-09: parked vehicles on the deck sink with it (host decides; guests receive the poses).
            System.Func<Vector3, bool> onDeck = Elevator.OnDeck;
            Elevator.PlatformMoved += delta => { if (Vehicles && (Crew == null || !Crew.IsGuest)) Vehicles.ShiftParked(onDeck, delta); };
            BasePad = new GameObject("Teleporter (Basis)").AddComponent<Station.TeleportPad>();
            Vector3 direction = (planet.Earth.SpawnDirection * planet.Earth.Radius + new Vector3(-5,0,5)).normalized;
            padFinish = Art.FieldProps.Finish();
            var padSite = Placement.Site(Planets.Placement.PlaceableKind.TeleportPad, direction, planet.transform.forward, 0, 6);
            var deckPad = Elevator.Rig != null ? Elevator.Rig.Teleporter : null;
            PadOnDeck = deckPad;
            if (PadOnDeck)
            {
                // Model v5: the teleporter is part of the elevator deck (balcony at the outer ring) and sinks with it.
                // Stand surface, interaction centre and return point are the model's SE_Teleporter pivot. The old
                // ground site beside the base stays the vehicle parking area, so vehicles keep the deck access free.
                BasePad.transform.SetParent(deckPad, false);
                BasePad.Assemble(Station.CrewLocation.Planet, Elevator.Models, padFinish, deckPad,
                    Station.TeleportPad.DeckRing, Station.TeleportPad.DeckLamp);
                ParkingAnchor = new GameObject("Fahrzeugstellplatz (Basis)").transform;
                ParkingAnchor.SetParent(planet.transform.parent, false);
                ParkingAnchor.SetPositionAndRotation(padSite.Pose.position, padSite.Pose.rotation);
            }
            else
            {
                BasePad.transform.SetParent(planet.transform.parent, false);
                var padBase = Grounding.Apply(BasePad.transform, padSite, Placement.Catalog.Footprint(Planets.Placement.PlaceableKind.TeleportPad),
                    Elevator.Models, padFinish);
                padFoundation = padBase ? padBase.localScale.y : 0;
                BasePad.Assemble(Station.CrewLocation.Planet, Elevator.Models, padFinish);
                ParkingAnchor = BasePad.transform;
            }
            Hub = new GameObject("Raumstation").AddComponent<Station.SpaceStationHub>();
            Hub.transform.SetParent(planet.transform.parent, false);
            Hub.Initialize(planet, Elevator.transform.up, Elevator.Models, Elevator.Freight);
            Vehicles = new GameObject("Fahrzeuge").AddComponent<global::PlanetHarvest.Vehicles.VehicleBay>();
            Vehicles.transform.SetParent(planet.transform.parent, false);
            Vehicles.Initialize(planet, ParkingAnchor, Elevator.Models, Placement);
            Vehicles.RiderTransform = id => id == RiderId ? transform : Crew ? Crew.PartnerAvatar : null;
            Excavations = planet.gameObject.AddComponent<ExcavationScheduler>();
            Excavations.Initialize(planet);
            Beams = new GameObject("Traktorstrahl").AddComponent<BeamNetwork>();
            Beams.transform.SetParent(planet.transform.parent, false);
            Beams.Initialize(planet, Elevator, Elevator.BeamSettings, Placement, Elevator.Models);
            Robot = new GameObject("Maschinen").AddComponent<Machines.DrillRobotUnit>();
            Robot.transform.SetParent(planet.transform.parent, false);
            Robot.Initialize(planet, Elevator.Freight, Beams, Elevator.RobotSettings, IsFoundation, NearBase, Placement, Elevator.Models);
            Fleet = new GameObject("Großroboter").AddComponent<Machines.GiantRobotFleet>();
            Fleet.transform.SetParent(planet.transform.parent, false);
            Fleet.Initialize(planet, Elevator.Freight, Beams, Excavations, IsFoundation, NearBase, Placement, Elevator.Models);
            Vehicles.Connect(this);
            landscape = new GameObject("Landschaft").AddComponent<EarthLandscape>();
            landscape.transform.SetParent(planet.transform.parent, false);
            landscape.Populate(planet, view, Elevator.Models, Placement);
            Placement.Water = landscape.InLake;
            Pump = new GameObject("Pumpstation").AddComponent<PumpStation>();
            Pump.transform.SetParent(planet.transform.parent, false);
            Pump.Initialize(planet, Elevator.Freight, Beams, Elevator.WaterSettings, landscape.LakeSurface, Placement, Elevator.Models);
            player.Water = landscape.TryWaterDepth;
            Planner = gameObject.AddComponent<BuildPlanner>();
            debris = new GameObject("Abbausplitter").AddComponent<MiningDebris>();
            debris.transform.SetParent(transform, false);
            debris.Prepare(Equipment.GetComponentInChildren<MeshFilter>().sharedMesh);
            alienFx = new GameObject("Alienfunken").AddComponent<AlienToolFx>();
            alienFx.transform.SetParent(transform, false);
            alienFx.Prepare();
            Finale = gameObject.AddComponent<UI.FinaleCutscene>();
            Finale.Initialize(this);
            Crew = gameObject.AddComponent<ExpeditionCrew>();
            Crew.Initialize(this);
            feedback = gameObject.AddComponent<Audio.ExpeditionAudio>();
            feedback.Initialize(this);
            gameObject.AddComponent<Core.DeveloperMode>().Initialize(this);
        }

        private void OnDestroy()
        {
            Time.timeScale = 1;
            if (BasePad) Destroy(BasePad.gameObject);
            if (ParkingAnchor && PadOnDeck) Destroy(ParkingAnchor.gameObject);
            if (Hub) Destroy(Hub.gameObject);
            if (Vehicles) Destroy(Vehicles.gameObject);
            if (padFinish) Destroy(padFinish);
            if (Elevator) Destroy(Elevator.gameObject);
            if (Beams) Destroy(Beams.gameObject);
            if (Robot) Destroy(Robot.gameObject);
            if (Fleet) Destroy(Fleet.gameObject);
            if (Pump) Destroy(Pump.gameObject);
            if (scanPing) Destroy(scanPing.gameObject);
            if (landscape) Destroy(landscape.gameObject);
        }

        public void CloseMenu() => SetMenu(FieldMenu.Closed);

        /// <summary>Opens a menu from UI buttons (pause, title, settings).</summary>
        public void OpenMenu(FieldMenu menu) => SetMenu(menu);

        /// <summary>Solo games freeze while pause or title is open; a connected crew keeps running (design ch. 11).</summary>
        public bool FreezesTime(FieldMenu menu) =>
            (menu == FieldMenu.Pause || menu == FieldMenu.Title) && (Crew == null || !Crew.Paired);

        private void SetMenu(FieldMenu menu)
        {
            Menu = menu;
            Time.timeScale = FreezesTime(menu) ? 0 : 1;
            player.SetMenuOpen(menu != FieldMenu.Closed);
            Equipment.gameObject.SetActive(menu == FieldMenu.Closed);
        }

        public bool ChooseTool(MiningTool tool)
        {
            if (Menu == FieldMenu.Closed) return false;
            return EquipTool(tool);
        }

        /// <summary>Equips a tool: owned tools anywhere (hotbar, inventory), new tools only at the bank.</summary>
        public bool EquipTool(MiningTool tool)
        {
            if (!Equipment.Tools.Owns(tool) && Menu != FieldMenu.Workshop) return false;
            if (Crew.IsGuest) { Crew.Request("equip", (int)tool); return true; }
            if (!Equipment.Tools.Select(tool, Elevator.Freight, Menu == FieldMenu.Workshop)) return false;
            Equipment.Compose(ScannerUnlocked, Beams.Unlocked, Robot.Unlocked);
            Equipment.Select(Equipment.IndexOf(Player.HotbarEntry.ForTool(tool)), Inventory);
            return true;
        }

        private bool ScannerUnlocked => Progression.ResidueScanner.Unlocked(Elevator.Freight, MinedFraction);

        /// <summary>Mined share of the minable planet (campaign goal, ENTSCHEIDUNGEN.md #104); allocation-free.</summary>
        public double MinedFraction => Progression.PlanetProgress.Mined(planet.Data.InitialCount, planet.Data.RemovedCount, ProtectedSolidCells);

        /// <summary>Planet progress with the mined share (HUD, ending check, ending statistics).</summary>
        public Progression.PlanetProgress MeasureProgress(long carried) => Progression.PlanetProgress.Measure(
            planet.Data.InitialCount, planet.Data.RemovedCount, ProtectedSolidCells, Elevator.Freight, carried);

        /// <summary>
        /// Solid cells that can never be mined right now: the elevator keep-out (it sinks with the platform, whose sweep
        /// removes and books the cells it passes) and the teleporter foundation. Recounted at most once a second and only
        /// after the terrain changed, so 99.5 % stays reachable without scanning the planet.
        /// </summary>
        public int ProtectedSolidCells
        {
            get
            {
                if (planet == null || Elevator == null) return 0;
                int removed = planet.Data.RemovedCount;
                if (protectedCountedAt >= 0 && (removed == protectedCountedAt || Time.unscaledTime < nextProtectedCount)) return protectedCells;
                protectedCountedAt = removed;
                nextProtectedCount = Time.unscaledTime + 1;
                protectedCells = CountProtected();
                return protectedCells;
            }
        }

        private int CountProtected()
        {
            var rig = Elevator.Rig;
            float radius = (rig != null ? rig.KeepoutRadius : 3) + 1, bottom = (rig != null ? rig.KeepoutBottom : -8) - 1,
                top = (rig != null ? rig.KeepoutTop : 2) + 1;
            GetCellBox(Elevator.transform, new Vector3(-radius, bottom, -radius), new Vector3(radius, top, radius), out var lowA, out var highA);
            int count = CountProtectedIn(lowA, highA, lowA, lowA - Vector3Int.one);
            if (BasePad && !PadOnDeck)
            {
                GetCellBox(BasePad.transform, new Vector3(-2.6f, -(padFoundation + 2.5f), -2.6f), new Vector3(2.6f, 2.5f, 2.6f), out var lowB, out var highB);
                count += CountProtectedIn(lowB, highB, lowA, highA);
            }
            return count;
        }

        /// <summary>Planet-cell bounds of a box given in the local space of a transform.</summary>
        private void GetCellBox(Transform frame, Vector3 min, Vector3 max, out Vector3Int low, out Vector3Int high)
        {
            Vector3 lo = Vector3.positiveInfinity, hi = Vector3.negativeInfinity;
            for (int corner = 0; corner < 8; corner++)
            {
                var local = new Vector3((corner & 1) == 0 ? min.x : max.x, (corner & 2) == 0 ? min.y : max.y, (corner & 4) == 0 ? min.z : max.z);
                Vector3 p = planet.transform.InverseTransformPoint(frame.TransformPoint(local));
                lo = Vector3.Min(lo, p);
                hi = Vector3.Max(hi, p);
            }
            low = Vector3Int.FloorToInt(lo);
            high = Vector3Int.FloorToInt(hi);
        }

        /// <summary>Protected solid cells in a cell box, skipping cells of an already counted box.</summary>
        private int CountProtectedIn(Vector3Int low, Vector3Int high, Vector3Int skipLow, Vector3Int skipHigh)
        {
            var data = planet.Data;
            int count = 0;
            for (int x = low.x; x <= high.x; x++)
            for (int y = low.y; y <= high.y; y++)
            for (int z = low.z; z <= high.z; z++)
            {
                if (x >= skipLow.x && x <= skipHigh.x && y >= skipLow.y && y <= skipHigh.y && z >= skipLow.z && z <= skipHigh.z) continue;
                var cell = new Vector3Int(x, y, z);
                if (!data.IsSolid(cell) || !IsFoundation(cell)) continue;
                // The indestructible heart is not part of the initial count (VoxelData), so it is not subtracted either.
                if (data.MaterialAt(cell) == MaterialId.PlanetHeart) continue;
                count++;
            }
            return count;
        }

        /// <summary>Hotbar tile chosen: a tool is equipped, the scanner is held (LMB scans), a building opens the build mode.</summary>
        public void UseHotbar(int index)
        {
            if (index < 0 || index >= Equipment.Entries.Count) return;
            var entry = Equipment.Entries[index];
            switch (entry.Kind)
            {
                case Player.HotbarKind.Tool:
                    Planner.Cancel();
                    Equipment.Select(index, Inventory);
                    if (entry.Tool != Equipment.Tools.Active) EquipTool(entry.Tool);
                    break;
                case Player.HotbarKind.Scanner:
                case Player.HotbarKind.Consumable:
                    Planner.Cancel();
                    Equipment.Select(index, Inventory);
                    break;
                case Player.HotbarKind.BuildTool:
                    if (Location != Station.CrewLocation.Planet || Riding != null) return;
                    Equipment.Select(index, Inventory);
                    if (Planner.Active != BuildChoice.None) break;
                    var first = FirstBuildChoice();
                    if (first == BuildChoice.None) Notify(UI.Localization.Text("build.nothingUnlocked"));
                    else Planner.Toggle(first);
                    break;
                default:
                    if (Location != Station.CrewLocation.Planet || Riding != null) return;
                    if (entry.Building == BuildChoice.Robot && Robot.Robot.Placed) { Notify(UI.Localization.Text("place.robotExists")); return; }
                    Equipment.Select(index, Inventory);
                    if (Planner.Active != entry.Building) Planner.Toggle(entry.Building);
                    break;
            }
        }

        /// <summary>Terminal: sends one container (host decides for guests).</summary>
        public bool RequestShip(MaterialId material)
        {
            if (Crew.IsGuest) { Crew.Request("ship", (int)material); return true; }
            bool sent = Elevator.Freight.Ship(material);
            Notify(sent ? UI.Localization.Format("ship.sent", material.Name()) : UI.Localization.Text("ship.tooLittle"));
            return sent;
        }

        /// <summary>Terminal: sends every container the current contract still needs.</summary>
        public int RequestShipContract()
        {
            if (Crew.IsGuest) { Crew.Request("ship", -1); return 0; }
            int sent = Elevator.Freight.ShipContract();
            Notify(sent > 0 ? UI.Localization.Format("ship.contractSent", sent) : UI.Localization.Text("ship.contractNothing"));
            return sent;
        }

        public void RequestAutoShip(MaterialId material, bool on)
        {
            if (Crew.IsGuest) { Crew.Request("autoship", (int)material | (on ? 256 : 0)); return; }
            Elevator.Freight.SetAutoShip(material, on);
        }

        /// <summary>Intake hopper: sorts a backpack into the containers and describes the result. Host side for both crew members.</summary>
        public string UnloadAt(HarvestInventory pack)
        {
            var freight = Elevator.Freight;
            var result = freight.Unload(pack);
            if (result.Moved == 0 && result.Left == 0) return UI.Localization.Text("unload.nothing");
            if (result.Left > 0)
                return UI.Localization.Format("unload.full", result.Moved / HarvestInventory.CubicMetre,
                    freight.Program.Material(result.Full).Name, result.Left / HarvestInventory.CubicMetre);
            return UI.Localization.Format("unload.done", result.Moved / HarvestInventory.CubicMetre);
        }

        private static int DigitPressed(Keyboard keys)
        {
            if (keys == null) return -1;
            for (int i = 0; i < 9; i++) if (keys[Key.Digit1 + i].wasPressedThisFrame) return i;
            if (keys.digit0Key.wasPressedThisFrame) return 9;
            return -1;
        }

        /// <summary>What the build tool offers first: the hopper/mast, otherwise the robot; None while everything is locked.</summary>
        private BuildChoice FirstBuildChoice() => Beams.Unlocked ? BuildChoice.Beam
            : Robot.Unlocked && !Robot.Robot.Placed ? BuildChoice.Robot : BuildChoice.None;

        /// <summary>The hotbar marks the building that the build mode places; the build tool stays selected.</summary>
        private void SyncBuildTile()
        {
            if (Planner.Active == BuildChoice.None || Equipment.Current.Kind == Player.HotbarKind.BuildTool) return;
            int index = Equipment.IndexOf(Player.HotbarEntry.ForBuilding(Planner.Active));
            if (index >= 0 && index != Equipment.Slot) Equipment.Select(index, Inventory);
        }

        /// <summary>Seconds E must be held at the intake: quick for a few m³, under 1.6 s for a full backpack.</summary>
        public float UnloadSeconds => .35f + 1.2f * Mathf.Clamp01(Inventory.Capacity > 0 ? (float)Inventory.Amount / Inventory.Capacity : 0);

        private void HoldToUnload()
        {
            if (!player.InteractHeld) { ResetUnload(); return; }
            if (unloadDone) return;
            if (Inventory.Amount == 0)
            {
                if (player.InteractPressed) Notify(UI.Localization.Text("unload.nothing"));
                unloadDone = true;
                return;
            }
            unloadHeld += Time.deltaTime;
            UnloadProgress = Mathf.Clamp01(unloadHeld / UnloadSeconds);
            if (UnloadProgress < 1) return;
            unloadDone = true;
            if (Crew.IsGuest) { Crew.Request("unload", 0); Notify(UI.Localization.Text("unload.sent")); }
            else Notify(UnloadAt(Inventory));
        }

        private void ResetUnload()
        {
            unloadHeld = 0;
            UnloadProgress = 0;
            unloadDone = false;
        }


        /// <summary>True for points inside the protected zone around elevator and workbench.</summary>
        internal bool NearBase(Vector3 world) =>
            Vector3.Distance(world, Elevator.transform.position) < Elevator.RobotSettings.ProtectedRadius ||
            Vector3.Distance(world, BasePad.transform.position) < Elevator.RobotSettings.ProtectedRadius;

        private Material padFinish;

        /// <summary>Position in save/network convention: world on the planet, station-local aboard the station.</summary>
        public Vector3 CrewPosition => Location == Station.CrewLocation.Station ? Hub.ToLocal(player.transform.position) : player.transform.position;
        public Quaternion CrewRotation => Location == Station.CrewLocation.Station ? Hub.ToLocal(player.transform.rotation) : player.transform.rotation;

        /// <summary>E on a pad: the host teleports at once, a guest asks the host (host-authoritative).</summary>
        public void Travel()
        {
            if (Riding != null) { Notify(UI.Localization.Text("msg.dismountFirst")); return; }
            var target = Location == Station.CrewLocation.Planet ? Station.CrewLocation.Station : Station.CrewLocation.Planet;
            if (Crew.IsGuest) { Crew.Request("teleport", (int)target); Notify(UI.Localization.Text("msg.teleportAsked")); return; }
            ArriveAt(target);
        }

        /// <summary>Moves the player onto the pad of a location (VFX, gravity switch, haze).</summary>
        public void ArriveAt(Station.CrewLocation target)
        {
            (Location == Station.CrewLocation.Station ? Hub.Pad : BasePad).Flash();
            Pose pose = target == Station.CrewLocation.Station
                ? Hub.Pad.Arrival(-Hub.transform.forward)
                : BasePad.Arrival(Elevator.transform.position - BasePad.transform.position);
            Place(target, pose.position, pose.rotation);
            (target == Station.CrewLocation.Station ? Hub.Pad : BasePad).Flash();
            LastTeleport = Time.unscaledTime;
            Notify(UI.Localization.Text(target == Station.CrewLocation.Station ? "msg.welcomeStation" : "msg.backOnPlanet"));
        }

        /// <summary>Places the player in a location at a world pose and switches gravity and haze.</summary>
        public void Place(Station.CrewLocation target, Vector3 world, Quaternion rotation)
        {
            Location = target;
            bool aboard = target == Station.CrewLocation.Station;
            // Streamed worlds: ground, meshes and colliders exist before the player lands there (teleport, load).
            if (!aboard && planet) planet.EnsureLoadedAround(world, 40);
            player.Teleport(world, rotation, aboard ? Hub.Gravity : null);
            // Space has no haze: the planet stays crisp in the panorama windows.
            RenderSettings.fogDensity = aboard ? PlanetAtmosphere.HazeDensity * .2f : PlanetAtmosphere.HazeDensity;
        }

        /// <summary>Restores a saved pose in save convention (station-local aboard the station).</summary>
        public void PlaceSaved(Station.CrewLocation target, Vector3 position, Quaternion rotation)
        {
            if (target == Station.CrewLocation.Station) Place(target, Hub.ToWorld(position), Hub.ToWorld(rotation));
            else Place(target, position, rotation);
        }

        private long BiomassVolume => Elevator.WaterSettings.BiomassPerPlant * HarvestInventory.CubicMetre;

        /// <summary>Takes a plant for good and books its biomass. Host side for both crew members.</summary>
        public bool HarvestPlant(HarvestInventory pack, Vector3Int plant)
        {
            if (pack.Free < BiomassVolume || !landscape.Harvest(plant)) return false;
            pack.TryAdd(MaterialId.Biomass, BiomassVolume);
            return true;
        }

        /// <summary>
        /// Host and solo: starts the finale once when 99.5 % of the minable planet is gone (ENTSCHEIDUNGEN.md #104).
        /// A guest never decides; it plays the cutscene when the host's "finale" packet arrives.
        /// </summary>
        private void CheckEnding()
        {
            if (FinaleDone || Finale == null || Finale.Playing || Time.time < nextEndingCheck || Elevator == null) return;
            if (Crew != null && Crew.IsGuest) return;
            nextEndingCheck = Time.time + 1;
            if (Progression.ExpeditionEnding.IsComplete(MeasureProgress(Inventory.Amount))) StartFinale();
        }

        /// <summary>Host/solo: the heart is collected. Marks the expedition as finished, tells the guest, plays the cutscene.</summary>
        public void StartFinale()
        {
            if (Finale == null || Finale.Playing || (Crew != null && Crew.IsGuest)) return;
            FinaleDone = true;
            Planner.Cancel();
            if (Crew != null) Crew.AnnounceFinale();
            Finale.Play(false);
        }

        /// <summary>Guest: the host started the finale; the same cutscene plays here.</summary>
        public void PlayFinaleFromHost()
        {
            if (Finale == null || Finale.Playing) return;
            FinaleDone = true;
            Planner.Cancel();
            Finale.Play(false);
        }

        /// <summary>Developer test: plays the cutscene without finishing the expedition (no empty heart chamber afterwards).</summary>
        public void RehearseFinale()
        {
            if (Finale == null || Finale.Playing) return;
            Planner.Cancel();
            Finale.Play(true);
        }

        /// <summary>Number of full world states applied (load, join, back to solo); the quota jumps then are no mining.</summary>
        public int WorldLoads { get; private set; }

        /// <summary>Loading or joining: a finished expedition shows the empty heart chamber, the cutscene does not replay.</summary>
        public void RestoreFinale(bool done)
        {
            // Called for every full state (load, join, back to solo): quota watchers reseed instead of commenting the jump.
            WorldLoads++;
            FinaleDone = done;
            EndingShown = done;
            if (Finale != null) Finale.SetAftermath(done);
            if (done) Notify(UI.Localization.Text("finale.loadedDone"));
        }

        public void ShowEnding()
        {
            EndingShown = true;
            SetMenu(FieldMenu.Ending);
        }

        /// <summary>Residue scanner (Z): points at the nearest remaining solid cell once every contract is done or late in the mining.</summary>
        /// <summary>The last <see cref="Scan"/> actually searched (scanner unlocked) / found a residue.</summary>
        public bool ScanRan { get; private set; }
        public bool ScanFound { get; private set; }

        public string Scan()
        {
            ScanRan = ScannerUnlocked;
            ScanFound = false;
            if (!ScannerUnlocked)
                return Say(UI.Localization.Text("finale.scannerLocked"));
            Vector3Int origin = Vector3Int.FloorToInt(planet.transform.InverseTransformPoint(view.transform.position));
            if (!Progression.ResidueScanner.TryFindNearest(planet.Data, origin, planet.Data.Radius * 2, out var cell, out var material))
                return Say(UI.Localization.Text("scanner.none"));
            Vector3 world = planet.transform.TransformPoint((Vector3)cell + Vector3.one * .5f);
            if (!scanPing)
            {
                scanPing = GameObject.CreatePrimitive(PrimitiveType.Sphere).transform;
                scanPing.name = "Restscanner-Markierung";
                Destroy(scanPing.GetComponent<Collider>());
                scanPing.localScale = Vector3.one * .6f;
            }
            scanPing.position = world;
            scanPingUntil = Time.time + 6;
            ScanFound = true;
            return Say(UI.Localization.Format("scanner.found", material.Name(), Vector3.Distance(world, view.transform.position)));
        }

        private string Say(string message)
        {
            Notify(message);
            return message;
        }

        /// <summary>J: removes a placed robot, otherwise opens the build mode for it (placement with preview).</summary>
        private void PlaceRobot()
        {
            if (Robot.Robot.Placed)
            {
                Planner.Cancel();
                if (Crew.IsGuest) { Crew.Request("robot_remove", 0); return; }
                Notify(UI.Localization.Text(Robot.TryRemove() ? "build.robotRemoved" : "build.robotNotEmpty"));
                return;
            }
            Planner.Toggle(BuildChoice.Robot);
        }

        private void RemoveBeam()
        {
            if (Crew.IsGuest) { Crew.Request("unbuild", 0); return; }
            Notify(UI.Localization.Text(Beams.TryRemoveLast(Elevator.Freight) ? "build.removed" : "build.removeBlocked"));
        }

        /// <summary>Buys a vehicle at the station bank (host decides for guests).</summary>
        public bool ChooseVehicle(global::PlanetHarvest.Vehicles.VehicleKind kind)
        {
            if (Menu != FieldMenu.Workshop) return false;
            if (Crew.IsGuest) { Crew.Request("vehicle_buy", (int)kind); return true; }
            bool bought = Vehicles.TryBuy(kind, Elevator.Freight, true);
            if (bought) { Hub.Bank.Celebrate(); Notify(UI.Localization.Format("msg.vehicleParked", global::PlanetHarvest.Vehicles.VehicleBay.Spec(kind).Name)); }
            else if (Vehicles.TryUpgrade(kind, Elevator.Freight, true))
            {
                // Owned alien vehicles: the card buys the next level (bigger hold).
                bought = true;
                Hub.Bank.Celebrate();
                var spec = global::PlanetHarvest.Vehicles.VehicleBay.Spec(kind);
                int level = Vehicles.Level(kind);
                Notify(spec.OrbitSuction ? UI.Localization.Format("vehicle.upgradedMaw", spec.Name, level, spec.CutRadiusAt(level).ToString("0"))
                    : UI.Localization.Format("vehicle.upgraded", spec.Name, level, spec.CargoCapacityAt(level) / HarvestInventory.CubicMetre));
            }
            return bought;
        }

        /// <summary>Skill tree purchase with the shared credits (the host decides for a guest).</summary>
        public bool ChooseSkill(int index)
        {
            if (Menu != FieldMenu.Skills) return false;
            if (Crew.IsGuest) { Crew.Request("skill", index); return true; }
            if (!Equipment.Upgrades.Skills.TryBuy(index, Elevator.Freight)) return false;
            Inventory.Expand(Equipment.Upgrades.Capacity);
            Notify(UI.Localization.Format("skill.bought", UI.Localization.Text("skill." + Progression.SkillCatalog.Nodes[index].Id)));
            return true;
        }

        /// <summary>Applies the bought skills to movement, swimming and the backpack.</summary>
        private void ApplySkills()
        {
            var skills = Equipment.Upgrades.Skills;
            if (appliedSkills == skills.Revision) return;
            appliedSkills = skills.Revision;
            player.WalkFactor = skills.WalkFactor;
            player.SprintBonus = skills.SprintBonus;
            player.JumpFactor = skills.JumpFactor;
            player.AirJumps = skills.AirJumps;
            player.SwimFactor = skills.SwimFactor;
            player.DiveFactor = skills.DiveFactor;
            Inventory.Resize(System.Math.Max(Inventory.Amount, System.Math.Max(Equipment.Upgrades.Capacity,
                Core.DeveloperMode.Tainted ? Inventory.Capacity : 0)));
        }
        private int appliedSkills = -1;

        /// <summary>Skill actions: U unloads from anywhere, X pings the nearest ore.</summary>
        private void SkillActions(Keyboard keys)
        {
            if (keys == null) return;
            var skills = Equipment.Upgrades.Skills;
            if (keys.uKey.wasPressedThisFrame && skills.RemoteUnload)
            {
                if (Crew.IsGuest) Crew.Request("skill_unload", 0);
                else Notify(UnloadAt(Inventory));
            }
            if (keys.xKey.wasPressedThisFrame && skills.Sonar) Notify(Sonar(skills.SonarRange));
        }

        /// <summary>Nearest ore cell around the player within the sonar range (2 m sampling).</summary>
        public string Sonar(float range)
        {
            var data = Planet.Data;
            Vector3 here = Planet.transform.InverseTransformPoint(transform.position);
            var centre = Vector3Int.FloorToInt(here);
            int r = Mathf.CeilToInt(range);
            float best = range * range;
            var found = MaterialId.None;
            for (int x = -r; x <= r; x += 2)
            for (int y = -r; y <= r; y += 2)
            for (int z = -r; z <= r; z += 2)
            {
                var cell = centre + new Vector3Int(x, y, z);
                float d = ((Vector3)cell - here).sqrMagnitude;
                if (d >= best || !data.IsSolid(cell)) continue;
                var material = data.MaterialAt(cell);
                if (material == MaterialId.Stone || material == MaterialId.Soil || material == MaterialId.Regolith) continue;
                best = d;
                found = material;
            }
            return found == MaterialId.None ? UI.Localization.Text("skill.sonarNothing")
                : UI.Localization.Format("skill.sonarFound", found.Name(), Mathf.Sqrt(best));
        }

        public bool ChooseUpgrade(UpgradeAxis axis)
        {
            if (Menu != FieldMenu.Workshop) return false;
            if (Crew.IsGuest) { Crew.Request("upgrade", (int)axis); return true; }
            bool bought = Equipment.Upgrades.TryBuy(axis, Elevator.Freight, true, Inventory);
            if (bought) Hub.Bank.Celebrate();
            return bought;
        }

        /// <summary>Bank: next level of an owned alien tool (host decides for guests).</summary>
        public bool ChooseToolLevel(MiningTool tool)
        {
            if (Menu != FieldMenu.Workshop) return false;
            if (Crew.IsGuest) { Crew.Request("tool_upgrade", (int)tool); return true; }
            bool bought = Equipment.Tools.Upgrade(tool, Elevator.Freight, true);
            if (bought) Hub.Bank.Celebrate();
            return bought;
        }

        /// <summary>Bank: buys a bundle of a consumable (host decides for guests).</summary>
        public bool ChooseConsumable(ConsumableKind kind)
        {
            if (Menu != FieldMenu.Workshop) return false;
            if (Crew.IsGuest) { Crew.Request("consumable_buy", (int)kind); return true; }
            bool bought = Equipment.Consumables.TryBuy(kind, Elevator.Freight, true);
            if (bought) Hub.Bank.Celebrate();
            return bought;
        }

        /// <summary>Bank: next Sprengladung level, a bigger dynamite crater (host decides for guests).</summary>
        public bool ChooseBlastUpgrade()
        {
            if (Menu != FieldMenu.Workshop) return false;
            if (Crew.IsGuest) { Crew.Request("consumable_buy", -1); return true; }
            bool bought = Equipment.Consumables.TryBuyBlast(Elevator.Freight, true);
            if (bought) Hub.Bank.Celebrate();
            return bought;
        }

        /// <summary>Seconds between two throws of the same player.</summary>
        public const float ThrowInterval = .6f;
        private float nextThrow;

        /// <summary>Left click with a consumable tile, or G: throws a dynamite stick along the view (host decides for guests).</summary>
        public void ThrowConsumable(ConsumableKind kind)
        {
            if (Time.time < nextThrow || Location != Station.CrewLocation.Planet || Riding != null) return;
            if (!Equipment.Consumables.Has(kind)) { Notify(UI.Localization.Text("dynamite.empty")); return; }
            nextThrow = Time.time + ThrowInterval;
            Equipment.Swing();
            if (Crew.IsGuest) { Crew.Request("throw", (int)kind); return; }
            if (!Equipment.Consumables.TryUse(kind)) return;
            LaunchDynamite(view.transform.position, view.transform.forward, Inventory, Equipment.Consumables.BlastRadius);
        }

        /// <summary>
        /// Host side for both crew members: spawns a charge from an eye position along a view direction and shows it to
        /// the guest. The blasted material goes into <paramref name="pack"/>.
        /// </summary>
        internal DynamiteCharge LaunchDynamite(Vector3 eye, Vector3 forward, HarvestInventory pack, float radius)
        {
            Vector3 origin = eye + forward.normalized * .6f;
            Vector3 velocity = DynamiteCharge.ThrowVelocity(forward, RadialGravity.Up(origin, planet.transform.position));
            var charge = DynamiteCharge.Launch(this, origin, velocity, radius, pack);
            if (charge && Crew) Crew.ShowCharge(origin, velocity, radius);
            return charge;
        }

        /// <summary>
        /// Starts a grav lift ride (ENTSCHEIDUNGEN.md #117): the body rides kinematically like a vehicle seat. Each
        /// client moves its own player; the lift itself follows from depth and terrain, so no intent goes to the host.
        /// </summary>
        public void StartLift(Logistics.GravLift ride, bool fromDeck)
        {
            if (ride == null || !ride.Active || lift != null) return;
            lift = ride;
            liftFromDeck = fromDeck;
            liftDistance = 0;
            liftFrom = transform.position;
            liftTo = fromDeck ? ride.GroundEnd : ride.DeckEnd;
            player.Seated = true;
            if (Equipment) Equipment.gameObject.SetActive(false);
        }

        /// <summary>Moves a riding player along the lift path; the live ends follow a still sinking platform.</summary>
        private void RideLift()
        {
            if (lift == null) return;
            if (Location != Station.CrewLocation.Planet || !player) { EndLift(false); return; }
            if (lift.Active) liftTo = liftFromDeck ? lift.GroundEnd : lift.DeckEnd;
            liftDistance += Logistics.GravLiftPath.Speed * Time.deltaTime;
            Vector3 centre = planet.transform.position;
            Vector3 p = Logistics.GravLiftPath.At(liftFrom, liftTo, centre, liftDistance, out bool done);
            Vector3 up = (p - centre).normalized;
            Vector3 forward = Vector3.ProjectOnPlane(transform.forward, up);
            if (forward.sqrMagnitude < 1e-4f) forward = Vector3.ProjectOnPlane(liftTo - liftFrom, up);
            if (forward.sqrMagnitude < 1e-4f) forward = Vector3.ProjectOnPlane(planet.transform.forward, up);
            transform.SetPositionAndRotation(p, Quaternion.LookRotation(forward.normalized, up));
            if (done) EndLift(true);
        }

        private void EndLift(bool arrived)
        {
            lift = null;
            if (!player) return;
            player.Seated = false;
            if (arrived) player.Teleport(transform.position, transform.rotation, player.Gravity);
            if (Equipment) Equipment.gameObject.SetActive(true);
        }

        private void Update()
        {
            if (alienFx)
                foreach (var swarm in swarms)
                    if (swarm != null && swarm.Running)
                        alienFx.SwarmCloud(planet.transform.TransformPoint(AlienToolRules.Centre(swarm.Head)));
            var keys = Keyboard.current;
            var pad = Gamepad.current;
            bool inventoryPressed = keys?.tabKey.wasPressedThisFrame == true || keys?.iKey.wasPressedThisFrame == true || pad?.selectButton.wasPressedThisFrame == true;
            Target = MaterialId.None;
            Bin = null;
            AtWorkshop = false;
            AtPad = false;
            AtLift = 0;
            AtHopper = false;
            AimedHopper = null;
            AtIntake = false;
            AtTerminal = false;
            AimedRobot = null;
            AimedGiant = -1;
            AtPump = false;
            AimingAtPlant = false;
            CheckEnding();
            RideLift();
            // Pause and title freeze only solo games; a crew that connects while they are open keeps running.
            float scale = FreezesTime(Menu) ? 0 : 1;
            if (Time.timeScale != scale && (Menu == FieldMenu.Pause || Menu == FieldMenu.Title)) Time.timeScale = scale;
            if (scanPing) scanPing.gameObject.SetActive(Time.time < scanPingUntil);
            if (Elevator && Equipment)
            {
                // Discovery unlock (host decides): ore in a backpack always gets its container.
                if (Crew == null || !Crew.IsGuest) Elevator.Freight.Unlocks.Discover(Inventory);
                Equipment.Compose(ScannerUnlocked, Beams && Beams.Unlocked, Robot && Robot.Unlocked);
            }
            if (Equipment) ApplySkills();
            // The finale cutscene owns input (Esc skips it there, UI/FinaleCutscene).
            if (Menu == FieldMenu.Cutscene) return;
            if (keys?.kKey.wasPressedThisFrame == true && (Menu == FieldMenu.Closed || Menu == FieldMenu.Skills) &&
                (hud == null || !hud.EditingAddress))
            {
                Planner.Cancel();
                SetMenu(Menu == FieldMenu.Skills ? FieldMenu.Closed : FieldMenu.Skills);
                return;
            }
            if (keys?.f10Key.wasPressedThisFrame == true && (Menu == FieldMenu.Closed || Menu == FieldMenu.Settings))
            {
                SetMenu(Menu == FieldMenu.Settings ? FieldMenu.Closed : FieldMenu.Settings);
                return;
            }
            bool pausePressed = keys?.escapeKey.wasPressedThisFrame == true || pad?.startButton.wasPressedThisFrame == true;
            // Esc in the build mode cancels building instead of pausing.
            if (Menu == FieldMenu.Closed && Planner.Active != BuildChoice.None && keys?.escapeKey.wasPressedThisFrame == true)
            {
                Planner.Tick(true);
                return;
            }
            if (Menu == FieldMenu.Closed && pausePressed)
            {
                SetMenu(FieldMenu.Pause);
                return;
            }
            if (Menu != FieldMenu.Closed)
            {
                if (hud && hud.EditingAddress && keys?.escapeKey.wasPressedThisFrame != true) return;
                if (inventoryPressed || pausePressed || pad?.buttonEast.wasPressedThisFrame == true)
                    CloseMenu();
                else if (keys != null && Menu == FieldMenu.Inventory)
                {
                    // Inventory: number keys pick hotbar tools (buildings start from the blueprints tab).
                    int digit = DigitPressed(keys);
                    if (digit >= 0 && digit < Equipment.Entries.Count && Equipment.Entries[digit].Kind == Player.HotbarKind.Tool) UseHotbar(digit);
                }
                else if (keys != null && Menu == FieldMenu.Workshop)
                {
                    if (keys.digit1Key.wasPressedThisFrame) ChooseTool(MiningTool.Pick);
                    if (keys.digit2Key.wasPressedThisFrame) ChooseTool(MiningTool.ProspectingPick);
                    if (keys.digit3Key.wasPressedThisFrame) ChooseTool(MiningTool.Drill);
                    if (keys.digit4Key.wasPressedThisFrame) ChooseUpgrade(UpgradeAxis.Radius);
                    if (keys.digit5Key.wasPressedThisFrame) ChooseUpgrade(UpgradeAxis.Speed);
                    if (keys.digit6Key.wasPressedThisFrame) ChooseUpgrade(UpgradeAxis.Capacity);
                    if (keys.digit7Key.wasPressedThisFrame) ChooseTool(MiningTool.SuctionTrunk);
                    if (keys.digit8Key.wasPressedThisFrame) ChooseTool(MiningTool.PlasmaDrill);
                    if (keys.digit9Key.wasPressedThisFrame) ChooseTool(MiningTool.TwinRotorDrill);
                }
                return;
            }
            if (!player.Captured) return;
            if (inventoryPressed) { Planner.Cancel(); SetMenu(FieldMenu.Inventory); return; }
            if (Location != Station.CrewLocation.Planet || Riding != null) Planner.Cancel();
            // After building or cancelling the drill comes back. With nothing unlocked the build tool stays in hand.
            if (Planner.Active == BuildChoice.None && (Equipment.Current.Kind == Player.HotbarKind.Building ||
                    (Equipment.Current.Kind == Player.HotbarKind.BuildTool && FirstBuildChoice() != BuildChoice.None)))
                Equipment.Select(Equipment.IndexOf(Player.HotbarEntry.ForTool(Equipment.Tools.Active)), Inventory);
            if (Planner.Active != BuildChoice.None)
            {
                if (keys?.bKey.wasPressedThisFrame == true || pad?.dpad.up.wasPressedThisFrame == true) { Planner.Toggle(BuildChoice.Beam); SyncBuildTile(); return; }
                if (keys?.jKey.wasPressedThisFrame == true || pad?.dpad.left.wasPressedThisFrame == true) { PlaceRobot(); SyncBuildTile(); return; }
                if (keys?.hKey.wasPressedThisFrame == true) { Planner.Toggle(BuildChoice.GiantRobot); return; }
                // Number keys switch tiles; wheel and shoulders turn the ghost while building (ENTSCHEIDUNGEN.md #10, #47).
                int digit = DigitPressed(keys);
                if (digit >= 0 && digit < Equipment.Entries.Count) { UseHotbar(digit); if (Planner.Active == BuildChoice.None) return; }
                SyncBuildTile();
                // The hand tool rests while building; it comes back with the next normal frame.
                if (Equipment.gameObject.activeSelf) Equipment.gameObject.SetActive(false);
                Planner.Tick(false);
                return;
            }
            AtPad = (Location == Station.CrewLocation.Station ? Hub.Pad : BasePad).Contains(transform.position);
            if (AtPad && player.InteractPressed) { Travel(); return; }
            if (Location == Station.CrewLocation.Station && player.InteractPressed)
            {
                int arcade = Station.SpaceStationHub.ArcadeAt(Hub.ToLocal(transform.position));
                if (arcade != 0 && hud != null && hud.Minigame != null)
                {
                    hud.Minigame.Scrapball = arcade == 1;
                    SetMenu(FieldMenu.Minigame);
                    return;
                }
            }
            var riding = Riding;
            player.SpeedFactor = riding != null ? global::PlanetHarvest.Vehicles.VehicleBay.Spec(riding.Value).SpeedFactor : 1;
            if (riding != null)
            {
                // Riding: no mining, E parks the vehicle (heavy vehicles: E unloads near a beam hopper, else parks).
                Equipment.gameObject.SetActive(false);
                if (player.InteractPressed)
                {
                    if (Crew.IsGuest) Crew.Request("vehicle_dismount", (int)riding.Value);
                    else
                    {
                        string said = Vehicles.Use(RiderId, transform.position, transform.rotation);
                        if (!string.IsNullOrEmpty(said)) Notify(said);
                    }
                    if (Riding == null) Equipment.gameObject.SetActive(true);
                }
                return;
            }
            if (lift != null) return;
            if (Location == Station.CrewLocation.Planet && Elevator && Elevator.LiftAt(transform.position, out bool fromDeck) is Logistics.GravLift near)
            {
                AtLift = fromDeck ? 1 : 2;
                if (player.InteractPressed) { StartLift(near, fromDeck); return; }
            }
            if (!Equipment.gameObject.activeSelf) Equipment.gameObject.SetActive(true);
            NearVehicle = Location == Station.CrewLocation.Planet ? Vehicles.Nearby(transform.position) : null;
            if (NearVehicle != null && player.InteractPressed)
            {
                if (Crew.IsGuest) Crew.Request("vehicle_mount", (int)NearVehicle.Value);
                else Notify(Vehicles.TryMount(NearVehicle.Value, RiderId, transform.position)
                    ? UI.Localization.Format("msg.vehicleRide", global::PlanetHarvest.Vehicles.VehicleBay.Spec(NearVehicle.Value).Name)
                    : UI.Localization.Text("msg.vehicleTaken"));
                return;
            }
            if (keys?.zKey.wasPressedThisFrame == true) { Scan(); Equipment.ShowScanner(ScanRan, ScanFound); }
            if (keys?.vKey.wasPressedThisFrame == true && Location == Station.CrewLocation.Planet)
            {
                // V: the drift collector flies to the player (host decides).
                if (Crew.IsGuest) Crew.Request("vehicle_call", 0);
                else Notify(UI.Localization.Text(Vehicles.TryCall(RiderId, transform.position, transform.rotation) ? "vehicle.called" : "vehicle.callNone"));
            }
            SkillActions(keys);
            if (keys?.rKey.wasPressedThisFrame == true || pad?.dpad.right.wasPressedThisFrame == true)
                Profile = (DrillProfile)(((int)Profile + 1) % 3);
            int chosen = Equipment.ReadSelection();
            if (chosen >= 0) UseHotbar(chosen);
            if (Location == Station.CrewLocation.Planet && (keys?.bKey.wasPressedThisFrame == true || pad?.dpad.up.wasPressedThisFrame == true))
            { Planner.Toggle(BuildChoice.Beam); SyncBuildTile(); }
            if (keys?.nKey.wasPressedThisFrame == true || pad?.dpad.down.wasPressedThisFrame == true) RemoveBeam();
            if (keys?.jKey.wasPressedThisFrame == true || pad?.dpad.left.wasPressedThisFrame == true) { PlaceRobot(); SyncBuildTile(); }
            if (Location == Station.CrewLocation.Planet && keys?.hKey.wasPressedThisFrame == true) Planner.Toggle(BuildChoice.GiantRobot);
            if (Planner.Active != BuildChoice.None) return;
            var tool = MiningTools.Spec(Equipment.Tools.Active);
            bool holdsTool = Equipment.HoldsTool;
            if (Equipment.Current.Kind == Player.HotbarKind.Scanner && player.MinePressed) { Scan(); Equipment.ShowScanner(ScanRan, ScanFound); }
            // Dynamite: left click with its tile selected, or G from any tile (quick throw).
            if (Equipment.HoldsConsumable && player.MinePressed) ThrowConsumable(Equipment.Current.Consumable);
            else if (keys?.gKey.wasPressedThisFrame == true) ThrowConsumable(ConsumableKind.Dynamite);
            float reach = holdsTool ? tool.Reach + Equipment.Upgrades.Skills.ReachBonus : InteractReach;
            if (holdsTool && tool.Action == ToolAction.Singularity)
            {
                // Thrown, no aim needed; interactions below still work with the short reach.
                reach = InteractReach;
                if ((player.MinePressed || player.MineHeld) && Time.time >= NextStrike && Location == Station.CrewLocation.Planet)
                {
                    NextStrike = Time.time + tool.RepeatSeconds;
                    Equipment.Strike();
                    feedback.AlienCue(MiningTool.SingularityLauncher);
                    if (Crew.IsGuest) Crew.Request("singularity", 0);
                    else LaunchSingularity(view.transform.position, view.transform.forward, Inventory,
                        AlienToolRules.SingularityRadius(Equipment.Tools.Level(MiningTool.SingularityLauncher)));
                }
            }
            bool hitSomething = Physics.Raycast(view.transform.position, view.transform.forward, out var hit,
                reach, ~0, QueryTriggerInteraction.Ignore);
            if (holdsTool && (player.MinePressed || player.MineHeld) &&
                landscape.TryPopMushroom(view.transform.position, view.transform.forward, hitSomething ? hit.distance + .3f : reach))
            {
                Notify(UI.Localization.Format("msg.confetti", landscape.ConfettiPops));
                Equipment.Strike();
                return;
            }
            if (holdsTool && landscape.TryFindPlant(view.transform.position, view.transform.forward,
                hitSomething ? hit.distance + .3f : reach, out var plant))
            {
                AimingAtPlant = true;
                bool chop = tool.RepeatSeconds > 0 ? player.MineHeld && Time.time >= NextStrike : player.MinePressed;
                if (chop && Inventory.Free >= BiomassVolume)
                {
                    NextStrike = Time.time + Mathf.Min(ToolInterval(tool, Equipment.Upgrades), 1);
                    if (Crew.IsGuest) Crew.Request("plant", 0, plant);
                    else HarvestPlant(Inventory, plant);
                    Equipment.Strike();
                }
                return;
            }
            if (!hitSomething) { ResetUnload(); return; }
            if (hit.collider.TryGetComponent(out ElevatorIntake _))
            {
                if (hit.distance > InteractReach) { ResetUnload(); return; }
                AtIntake = true;
                HoldToUnload();
                return;
            }
            ResetUnload();
            if (hit.collider.TryGetComponent(out ShippingTerminal _))
            {
                if (hit.distance > InteractReach) return;
                AtTerminal = true;
                if (player.InteractPressed) SetMenu(FieldMenu.Shipping);
                return;
            }
            if (hit.collider.TryGetComponent(out PumpStation pump))
            {
                if (hit.distance > InteractReach) return;
                AtPump = true;
                if (player.InteractPressed)
                {
                    if (Crew.IsGuest) Crew.Request("pump", 0);
                    else Notify(pump.Use(Inventory));
                    Equipment.Select(Equipment.Slot, Inventory);
                }
                return;
            }
            if (hit.collider.TryGetComponent(out Station.UpgradeBank bank))
            {
                AtWorkshop = bank == Hub.Bank && hit.distance <= InteractReach;
                if (AtWorkshop && player.InteractPressed) SetMenu(FieldMenu.Workshop);
                return;
            }
            if (hit.collider.TryGetComponent(out Machines.DrillRobotMarker marker))
            {
                if (hit.distance > InteractReach) return;
                AimedRobot = marker.Unit;
                if (player.InteractPressed)
                {
                    if (Crew.IsGuest) Crew.Request("robot", 0);
                    else Notify(marker.Unit.Use(Inventory));
                    Equipment.Select(Equipment.Slot, Inventory);
                }
                return;
            }
            int giant = Fleet ? Fleet.IndexOf(hit.collider) : -1;
            if (giant >= 0)
            {
                // Giant robot: E starts or stops it (a finished, empty one is dismantled); the host decides for guests.
                AimedGiant = giant;
                if (player.InteractPressed)
                {
                    if (Crew.IsGuest) Crew.Request("giant_robot_toggle", giant);
                    else Notify(Fleet.Use(giant));
                    Equipment.Select(Equipment.Slot, Inventory);
                }
                return;
            }
            if (hit.collider.TryGetComponent(out BeamHopper _))
            {
                if (hit.distance > InteractReach) return;
                AtHopper = true;
                AimedHopper = Beams.LineOf(hit.collider);
                if (player.InteractPressed)
                {
                    if (AimedHopper != null && AimedHopper.Port <= 0) Notify(UI.Localization.Text("hint.hopperNoPort"));
                    else if (Crew.IsGuest) Crew.Request("hopper", 0);
                    else Beams.LoadHopper(Inventory, AimedHopper);
                    Equipment.Select(Equipment.Slot, Inventory);
                }
                return;
            }
            if (hit.collider.TryGetComponent(out EarthCargoBin bin))
            {
                if (hit.distance > InteractReach) return;
                Bin = bin;
                if (player.InteractPressed)
                {
                    // E at a container loads only its material; sending happens at the terminal.
                    if (Inventory.AmountOf(bin.Material) == 0) Notify(UI.Localization.Text("hint.binUseTerminal"));
                    else if (Crew.IsGuest) Crew.Request("load", (int)bin.Material);
                    else Elevator.Freight.Load(Inventory, bin.Material);
                }
                return;
            }
            if (hit.collider.GetComponentInParent<VoxelPlanet>() != planet) return;
            var cell = planet.CellAt(hit);
            Target = planet.Data.MaterialAt(cell);
            bool strike = tool.RepeatSeconds > 0 ? player.MineHeld && Time.time >= NextStrike : player.MinePressed;
            if (strike && holdsTool && tool.Action != ToolAction.Singularity && Target != MaterialId.None &&
                Inventory.Free >= HarvestInventory.CubicMetre)
            {
                NextStrike = Time.time + ToolInterval(tool, Equipment.Upgrades);
                if (Crew.IsGuest) Crew.Request("cut", 0, cell);
                else if (!UseTool(Inventory, Equipment.Tools, Equipment.Upgrades, Profile, cell, view.transform.forward, RiderId))
                    return;
                Equipment.Strike();
                feedback.Contact(Target);
                debris.Burst(hit.point, hit.normal, (hit.point - planet.transform.position).normalized, Target);
                if (tool.Alien)
                {
                    var active = Equipment.Tools.Active;
                    feedback.AlienCue(active);
                    if (tool.Action == ToolAction.Excavate)
                        alienFx.Cut(active, Equipment.Tools.Level(active), hit.point, view.transform.forward, view.transform.position);
                }
            }
        }
    }
}
