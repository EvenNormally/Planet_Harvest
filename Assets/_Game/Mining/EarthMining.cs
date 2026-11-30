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
        private Audio.ExpeditionAudio feedback;
        private EarthLandscape landscape;
        private float nextStrike;
        public FieldEquipment Equipment { get; private set; }
        public EarthElevator Elevator { get; private set; }
        /// <summary>Teleporter pad at the landing base (replaces the former workbench, see DECISIONS.md).</summary>
        public Station.TeleportPad BasePad { get; private set; }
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
        /// <summary>Unscaled time of the last teleport (HUD flash, VFX).</summary>
        public float LastTeleport { get; private set; } = -10;
        public BeamNetwork Beams { get; private set; }
        public bool EndingShown { get; private set; }
        private float nextEndingCheck;
        private Transform scanPing;
        private float scanPingUntil;
        public Machines.DrillRobotUnit Robot { get; private set; }
        public Machines.DrillRobotUnit AimedRobot { get; private set; }
        public PumpStation Pump { get; private set; }
        public bool AtPump { get; private set; }
        public bool AimingAtPlant { get; private set; }
        public EarthLandscape Landscape => landscape;
        private ExpeditionRules rules;
        public ExpeditionRules Rules => rules ??= new ExpeditionRules(Elevator.Freight.Program, Equipment.UpgradeCatalog,
            Elevator.BeamSettings, Elevator.RobotSettings, Elevator.WaterSettings, landscape.IsPlant);
        public bool AtHopper { get; private set; }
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
            float scale = MiningTools.Spec(tool).CutScale * radiusMultiplier;
            DrillStroke.Cut(planet, pack, cell, planet.transform.InverseTransformDirection(forward),
                profile, scale, IsFoundation, cut);
            return cut;
        }

        public bool IsFoundation(Vector3Int cell) => IsProtected(planet.transform.TransformPoint((Vector3)cell + Vector3.one * .5f));

        /// <summary>World point inside the elevator protection or below the base pad (mining and building refused).</summary>
        public bool IsProtected(Vector3 world)
        {
            if (Elevator && Elevator.InFootprint(Elevator.transform.InverseTransformPoint(world))) return true;
            if (!BasePad) return false;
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
            BasePad = new GameObject("Teleporter (Basis)").AddComponent<Station.TeleportPad>();
            BasePad.transform.SetParent(planet.transform.parent, false);
            Vector3 direction = (planet.Earth.SpawnDirection * planet.Earth.Radius + new Vector3(-5,0,5)).normalized;
            padFinish = Art.FieldProps.Finish();
            var padSite = Placement.Site(Planets.Placement.PlaceableKind.TeleportPad, direction, planet.transform.forward, 0, 6);
            var padBase = Grounding.Apply(BasePad.transform, padSite, Placement.Catalog.Footprint(Planets.Placement.PlaceableKind.TeleportPad),
                Elevator.Models, padFinish);
            padFoundation = padBase ? padBase.localScale.y : 0;
            BasePad.Assemble(Station.CrewLocation.Planet, Elevator.Models, padFinish);
            Hub = new GameObject("Raumstation").AddComponent<Station.SpaceStationHub>();
            Hub.transform.SetParent(planet.transform.parent, false);
            Hub.Initialize(planet, Elevator.transform.up, Elevator.Models, Elevator.Freight);
            Vehicles = new GameObject("Fahrzeuge").AddComponent<global::PlanetHarvest.Vehicles.VehicleBay>();
            Vehicles.transform.SetParent(planet.transform.parent, false);
            Vehicles.Initialize(planet, BasePad.transform, Elevator.Models, Placement);
            Vehicles.RiderTransform = id => id == RiderId ? transform : Crew ? Crew.PartnerAvatar : null;
            Beams = new GameObject("Traktorstrahl").AddComponent<BeamNetwork>();
            Beams.transform.SetParent(planet.transform.parent, false);
            Beams.Initialize(planet, Elevator, Elevator.BeamSettings, Placement, Elevator.Models);
            Robot = new GameObject("Maschinen").AddComponent<Machines.DrillRobotUnit>();
            Robot.transform.SetParent(planet.transform.parent, false);
            Robot.Initialize(planet, Elevator.Freight, Beams, Elevator.RobotSettings, IsFoundation, NearBase, Placement, Elevator.Models);
            landscape = new GameObject("Landschaft").AddComponent<EarthLandscape>();
            landscape.transform.SetParent(planet.transform.parent, false);
            landscape.Populate(planet, view, Elevator.Models, Placement);
            Placement.Water = landscape.InLake;
            Pump = new GameObject("Pumpstation").AddComponent<PumpStation>();
            Pump.transform.SetParent(planet.transform.parent, false);
            Pump.Initialize(planet, Elevator.Freight, Beams, Elevator.WaterSettings, landscape.LakeSurface, Placement, Elevator.Models);
            Planner = gameObject.AddComponent<BuildPlanner>();
            debris = new GameObject("Abbausplitter").AddComponent<MiningDebris>();
            debris.transform.SetParent(transform, false);
            debris.Prepare(Equipment.GetComponentInChildren<MeshFilter>().sharedMesh);
            Crew = gameObject.AddComponent<ExpeditionCrew>();
            Crew.Initialize(this);
            feedback = gameObject.AddComponent<Audio.ExpeditionAudio>();
            feedback.Initialize(this);
        }

        private void OnDestroy()
        {
            Time.timeScale = 1;
            if (BasePad) Destroy(BasePad.gameObject);
            if (Hub) Destroy(Hub.gameObject);
            if (Vehicles) Destroy(Vehicles.gameObject);
            if (padFinish) Destroy(padFinish);
            if (Elevator) Destroy(Elevator.gameObject);
            if (Beams) Destroy(Beams.gameObject);
            if (Robot) Destroy(Robot.gameObject);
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
            if (Crew.IsGuest) { Crew.Request("equip", (int)tool); return true; }
            if (!Equipment.Tools.Select(tool, Elevator.Freight, Menu == FieldMenu.Workshop)) return false;
            Equipment.Select(0, Inventory);
            return true;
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

        /// <summary>Shows the final sequence once per session when the campaign end condition is met.</summary>
        private void CheckEnding()
        {
            if (EndingShown || Time.time < nextEndingCheck || Elevator == null) return;
            nextEndingCheck = Time.time + 1;
            var progress = Progression.PlanetProgress.Measure(planet.Data.InitialCount, Elevator.Freight, Inventory.Amount);
            if (Progression.ExpeditionEnding.IsComplete(progress, Elevator.Freight.Contracts)) ShowEnding();
        }

        public void ShowEnding()
        {
            EndingShown = true;
            SetMenu(FieldMenu.Ending);
        }

        /// <summary>Residue scanner (Z): points at the nearest remaining solid cell once every contract is done.</summary>
        public string Scan()
        {
            if (!Progression.ResidueScanner.Unlocked(Elevator.Freight))
                return Say(UI.Localization.Text("scanner.locked"));
            Vector3Int origin = Vector3Int.FloorToInt(planet.transform.InverseTransformPoint(view.transform.position));
            if (!Progression.ResidueScanner.TryFindNearest(planet.Data, origin, 48, out var cell, out var material))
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
            return bought;
        }

        public bool ChooseUpgrade(UpgradeAxis axis)
        {
            if (Menu != FieldMenu.Workshop) return false;
            if (Crew.IsGuest) { Crew.Request("upgrade", (int)axis); return true; }
            bool bought = Equipment.Upgrades.TryBuy(axis, Elevator.Freight, true, Inventory);
            if (bought) Hub.Bank.Celebrate();
            return bought;
        }

        private void Update()
        {
            var keys = Keyboard.current;
            var pad = Gamepad.current;
            bool inventoryPressed = keys?.tabKey.wasPressedThisFrame == true || keys?.iKey.wasPressedThisFrame == true || pad?.selectButton.wasPressedThisFrame == true;
            Target = MaterialId.None;
            Bin = null;
            AtWorkshop = false;
            AtPad = false;
            AtHopper = false;
            AimedRobot = null;
            AtPump = false;
            AimingAtPlant = false;
            CheckEnding();
            if (scanPing) scanPing.gameObject.SetActive(Time.time < scanPingUntil);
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
                else if (keys != null)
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
            if (Planner.Active != BuildChoice.None)
            {
                if (keys?.bKey.wasPressedThisFrame == true || pad?.dpad.up.wasPressedThisFrame == true) { Planner.Toggle(BuildChoice.Beam); return; }
                if (keys?.jKey.wasPressedThisFrame == true || pad?.dpad.left.wasPressedThisFrame == true) { PlaceRobot(); return; }
                // The hand tool rests while building; it comes back with the next normal frame.
                if (Equipment.gameObject.activeSelf) Equipment.gameObject.SetActive(false);
                Planner.Tick(false);
                return;
            }
            AtPad = (Location == Station.CrewLocation.Station ? Hub.Pad : BasePad).Contains(transform.position);
            if (AtPad && player.InteractPressed) { Travel(); return; }
            var riding = Riding;
            player.SpeedFactor = riding != null ? global::PlanetHarvest.Vehicles.VehicleBay.Spec(riding.Value).SpeedFactor : 1;
            if (riding != null)
            {
                // Riding: no mining, E parks the vehicle.
                Equipment.gameObject.SetActive(false);
                if (player.InteractPressed)
                {
                    if (Crew.IsGuest) Crew.Request("vehicle_dismount", (int)riding.Value);
                    else Vehicles.Dismount(RiderId, transform.position, transform.rotation);
                    Equipment.gameObject.SetActive(true);
                }
                return;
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
            if (keys?.zKey.wasPressedThisFrame == true) { Scan(); Equipment.ShowScanner(); }
            if (keys?.rKey.wasPressedThisFrame == true || pad?.dpad.right.wasPressedThisFrame == true)
                Profile = (DrillProfile)(((int)Profile + 1) % 3);
            Equipment.ReadSelection(Inventory);
            if (Location == Station.CrewLocation.Planet && (keys?.bKey.wasPressedThisFrame == true || pad?.dpad.up.wasPressedThisFrame == true))
                Planner.Toggle(BuildChoice.Beam);
            if (keys?.nKey.wasPressedThisFrame == true || pad?.dpad.down.wasPressedThisFrame == true) RemoveBeam();
            if (keys?.jKey.wasPressedThisFrame == true || pad?.dpad.left.wasPressedThisFrame == true) PlaceRobot();
            var tool = MiningTools.Spec(Equipment.Tools.Active);
            float reach = Equipment.Slot == 0 ? tool.Reach : InteractReach;
            bool hitSomething = Physics.Raycast(view.transform.position, view.transform.forward, out var hit,
                reach, ~0, QueryTriggerInteraction.Ignore);
            if (Equipment.Slot == 0 && (player.MinePressed || player.MineHeld) &&
                landscape.TryPopMushroom(view.transform.position, view.transform.forward, hitSomething ? hit.distance + .3f : reach))
            {
                Notify(UI.Localization.Format("msg.confetti", landscape.ConfettiPops));
                Equipment.Strike();
                return;
            }
            if (Equipment.Slot == 0 && landscape.TryFindPlant(view.transform.position, view.transform.forward,
                hitSomething ? hit.distance + .3f : reach, out var plant))
            {
                AimingAtPlant = true;
                bool chop = tool.RepeatSeconds > 0 ? player.MineHeld && Time.time >= nextStrike : player.MinePressed;
                if (chop && Inventory.Free >= BiomassVolume)
                {
                    nextStrike = Time.time + Equipment.Upgrades.RepeatSeconds(tool.RepeatSeconds);
                    if (Crew.IsGuest) Crew.Request("plant", 0, plant);
                    else HarvestPlant(Inventory, plant);
                    Equipment.Strike();
                }
                return;
            }
            if (!hitSomething) return;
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
            if (hit.collider.TryGetComponent(out BeamHopper _))
            {
                if (hit.distance > InteractReach) return;
                AtHopper = true;
                if (player.InteractPressed)
                {
                    if (Crew.IsGuest) Crew.Request("hopper", 0);
                    else Beams.LoadHopper(Inventory);
                    Equipment.Select(Equipment.Slot, Inventory);
                }
                return;
            }
            if (hit.collider.TryGetComponent(out EarthCargoBin bin))
            {
                if (hit.distance > InteractReach) return;
                Bin = bin;
                if (player.InteractPressed || (player.MinePressed && Equipment.HeldMaterial == bin.Material))
                {
                    if (Crew.IsGuest) Crew.Request("load", (int)bin.Material);
                    else if (Elevator.Freight.Load(Inventory, bin.Material) == 0) Elevator.Freight.Dispatch(bin.Material);
                    Equipment.Select(Equipment.Slot, Inventory);
                }
                return;
            }
            if (hit.collider.GetComponentInParent<VoxelPlanet>() != planet) return;
            var cell = planet.CellAt(hit);
            Target = planet.Data.MaterialAt(cell);
            bool strike = tool.RepeatSeconds > 0 ? player.MineHeld && Time.time >= nextStrike : player.MinePressed;
            if (strike && Equipment.Slot == 0 && Target != MaterialId.None && Inventory.Free >= HarvestInventory.CubicMetre)
            {
                nextStrike = Time.time + Equipment.Upgrades.RepeatSeconds(tool.RepeatSeconds);
                if (Crew.IsGuest) Crew.Request("cut", 0, cell);
                else if (Cut(Inventory, Equipment.Tools.Active, Profile, cell, view.transform.forward,
                    Equipment.Upgrades.RadiusMultiplier).Count == 0) return;
                Equipment.Strike();
                feedback.Contact(Target);
                debris.Burst(hit.point, hit.normal, (hit.point - planet.transform.position).normalized, Target);
            }
        }
    }
}
