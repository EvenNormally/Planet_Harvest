using System.Collections.Generic;
using PlanetHarvest.Audio;
using PlanetHarvest.Core;
using PlanetHarvest.Logistics;
using PlanetHarvest.Planets;
using PlanetHarvest.Player;
using PlanetHarvest.Voxel;
using UnityEngine;
using UnityEngine.InputSystem;
using BuildingMarker = PlanetHarvest.Buildings.BuildingMarker;
using BuildingRegistry = PlanetHarvest.Buildings.BuildingRegistry;
using OrderBlock = PlanetHarvest.Vehicles.OrderBlock;
using VehicleBay = PlanetHarvest.Vehicles.VehicleBay;
using VehicleKind = PlanetHarvest.Vehicles.VehicleKind;
using VehicleOrders = PlanetHarvest.Vehicles.VehicleOrders;

namespace PlanetHarvest.Mining
{
    /// <summary>Result of a removal with load (<see cref="EarthMining.RemoveWithLoad"/>).</summary>
    public enum RemovalOutcome
    {
        /// <summary>Removed and refunded; the content went into the backpack and, if needed, a salvage capsule.</summary>
        Removed,
        /// <summary>The backpack cannot take everything and no capsule can be dropped ("capsule.full"); nothing changed.</summary>
        NoRoom,
        /// <summary>The object refused (not placed, replica, content does not fit its rule); nothing changed.</summary>
        Refused
    }

    /// <summary>Robot type of the robot calls and intents (<c>robot_*</c>, contact.y). The numbers are network format.</summary>
    public enum RobotFleet
    {
        /// <summary>Precision robots (fleet <see cref="EarthMining.Precision"/>).</summary>
        Precision = 1,
        /// <summary>Area sweepers (fleet <see cref="EarthMining.Sweepers"/>).</summary>
        Sweeper = 2,
        /// <summary>Giant mining robots (fleet <see cref="EarthMining.Fleet"/>).</summary>
        Giant = 3
    }

    [DefaultExecutionOrder(-10), RequireComponent(typeof(RadialPlayer))]
    public sealed partial class EarthMining : MonoBehaviour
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
        private GroundBreakRenderer groundBreak;
        private Audio.ExpeditionAudio feedback;
        private EarthLandscape landscape;
        /// <summary>When each tool may strike again: a long cooldown (swarm, singularity) does not block the other tools.</summary>
        private readonly ToolCooldowns cooldowns = new ToolCooldowns();
        /// <summary>Input rule of the hand tools (Plan 3.3): only continuous tools repeat while held.</summary>
        private readonly ToolTrigger trigger = new ToolTrigger();
        /// <summary>Heat of the charging tools (plasma drill, gravity grapple).</summary>
        private readonly ChargeMeter charge = new ChargeMeter();
        /// <summary>Continuous cut of the local player (suction trunk, twin rotor); host side for host and solo.</summary>
        private readonly ContinuousCut continuous = new ContinuousCut();
        private readonly List<Vector3Int> continuousCells = new List<Vector3Int>(64);
        private int lastToolFrame = -10;
        private bool sweepHasStart;
        /// <summary>Fork and lash stay loosened this long after rock left their reach (display only).</summary>
        private const float ReachHold = .25f;
        private float inReachUntil;
        private Vector3Int sweepStart, planContact;
        private Vector3 planAxis;
        /// <summary>
        /// Points of the running hold: bends of a plasma lash arc (stage 3) or cells marked by a multi grab (gravity
        /// grapple stage 3). Reused; the count drops with every new hold.
        /// </summary>
        private readonly Vector3Int[] shotPoints = new Vector3Int[AlienToolRules.ShotPoints];
        private int shotPointCount;
        /// <summary>Shapes of one excavating use (arc segments, multi grab plugs) and the plug cells; host side, reused.</summary>
        private readonly ExcavationShape[] cutShapes = new ExcavationShape[AlienToolRules.ArcMaxPoints - 1];
        private readonly Vector3Int[] grabTargets = new Vector3Int[AlienToolRules.MaxGrabTargets];
        /// <summary>Last "pack full" notice per crew member: several cuts of one use end full together, one notice is enough.</summary>
        private readonly float[] fullNoticeAt = { -10, -10, -10, -10 };
        private float nextSuck, nextContinuousFx;
        private System.Predicate<Vector3Int> foundation;
        /// <summary>
        /// Backpack uplinks (Plan 3.2), host and solo only: one driver for this machine's pack, one for the guest's pack.
        /// They move material only through <see cref="PackUplinkDriver"/> (EarthFreight.Load), never credit anything.
        /// </summary>
        private readonly PackUplinkDriver hostUplink = new PackUplinkDriver();
        /// <summary>Contract preference of the ore bearing (stage 2), allocated once.</summary>
        private readonly MaterialId[] bearingPreferred = new MaterialId[HarvestInventory.MaterialSlots];
        private Transform bearingPing;
        private float bearingPingUntil;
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
        /// <summary>This machine's crew seat (0 host and solo, 1–3 a guest): owner and rider id of the local player.</summary>
        public int RiderId => Crew != null ? Crew.LocalSeat : 0;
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
        /// <summary>World marks of the last scan (one per find, at most three from scanner stage 3), reused.</summary>
        private readonly Transform[] scanPings = new Transform[Progression.ResidueSearch.MaxMarkers];
        private int scanPingCount;
        private float scanPingUntil;
        /// <summary>Filtered or multi-mark scan running over several frames (scanner stages 1 and 3).</summary>
        private readonly Progression.ResidueSearch residueSearch = new Progression.ResidueSearch();
        /// <summary>Wall-clock time per frame and cells per step of a running residue search.</summary>
        private const double ScanSliceMs = 1.5;
        private const int ScanSliceCells = 2048;
        /// <summary>Material filter of the residue scanner (stage 1, R with the scanner in hand); runtime only, not saved.</summary>
        public MaterialId ScannerFilter { get; private set; }
        /// <summary>Precision robots (J in the build mode; limits 1 / 3 / 5 with the depot).</summary>
        public Machines.MiningRobotFleet Precision { get; private set; }
        /// <summary>Area sweepers (need a robot depot).</summary>
        public Machines.MiningRobotFleet Sweepers { get; private set; }
        /// <summary>Giant mining robots (H in the build mode).</summary>
        public Machines.MiningRobotFleet Fleet { get; private set; }
        /// <summary>Zone grid of this planet and the zones every active robot works in.</summary>
        public Machines.ZoneGrid Zones { get; private set; }
        public Machines.ZoneLedger RobotZones { get; private set; }
        /// <summary>Type and fleet index of the robot under the crosshair; index -1 when none.</summary>
        public RobotFleet AimedFleet { get; private set; } = RobotFleet.Precision;
        public int AimedRobot { get; private set; } = -1;
        /// <summary>The crosshair rests on the box of <see cref="AimedRobot"/>, not on the robot itself.</summary>
        public bool AimedBox { get; private set; }
        /// <summary>The robot under the crosshair, or null.</summary>
        public Machines.MiningRobot AimedMachine => AimedRobot >= 0 && FleetOf(AimedFleet) is Machines.MiningRobotFleet f && f
            ? f.RobotOrNull(AimedRobot) : null;
        /// <summary>Grid buildings of this world (scene objects, build panel API, support watch; plan §3–§4).</summary>
        public BuildingRegistry Buildings { get; private set; }
        /// <summary>Construction modules of this world (plates, stairs, walls …; plan §6): scene objects, decks, build API.</summary>
        public global::PlanetHarvest.Construction.ModuleRegistry Modules { get; private set; }
        /// <summary>Island index, hangars and salvage drones of this world (plan §7). The host simulates, a guest shows.</summary>
        public global::PlanetHarvest.Drones.DroneFleet Drones { get; private set; }
        /// <summary>
        /// The finite water bodies of this world (mountain lake, further lakes, sea): what the pumps have drawn. Host
        /// state, replicated to guests; the water lines follow it (<see cref="EarthLandscape.Water"/>).
        /// </summary>
        public WaterWorks Water { get; private set; }
        public bool AimingAtPlant { get; private set; }
        public EarthLandscape Landscape => landscape;
        private ExpeditionRules rules;
        public ExpeditionRules Rules => rules ??= new ExpeditionRules(Elevator.Freight.Program, Equipment.UpgradeCatalog,
            Elevator.BeamSettings, Elevator.RobotSettings, Elevator.WaterSettings);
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

        // ------------------------------------------------------------------ build sites, salvage capsules, grant (v18)

        /// <summary>Salvage capsules of this world (host state, replicated to guests; Plan 3.4).</summary>
        public SalvageCapsules Capsules { get; } = new SalvageCapsules();
        /// <summary>Build sites of this world (site 0 at the elevator foot; host state, replicated; Plan 3.2).</summary>
        public Planets.Placement.BuildSites Sites { get; private set; }
        /// <summary>The workshop grant was paid (saved and replicated, Plan 4.1).</summary>
        public bool WorkshopGrant { get; private set; }
        /// <summary>E reaches a salvage capsule within this distance of the player (m).</summary>
        public const float CapsuleReach = 3f;
        /// <summary>Id of the salvage capsule E would take now (HUD hint "capsule.name"), -1 when none.</summary>
        public int AimedCapsule { get; private set; } = -1;
        /// <summary>Volume in the aimed salvage capsule (cm³ units of <see cref="HarvestInventory"/>), 0 when none.</summary>
        public long AimedCapsuleAmount
        {
            get
            {
                int index = AimedCapsule >= 0 ? Capsules.IndexOf(AimedCapsule) : -1;
                return index >= 0 ? Capsules.Amount(index) : 0;
            }
        }
        /// <summary>
        /// Hook of the workshop buildings: true for a world point at a workshop's operating side. Null = no workshop on
        /// the planet (<see cref="StandsAtWorkshop"/>).
        /// </summary>
        public System.Func<Vector3, bool> WorkshopAt { get; set; }
        private SalvageCapsuleView capsuleView;
        /// <summary>
        /// Catch container of every removal with load: the object's whole content moves here first, then into the
        /// backpack and the rest into a salvage capsule (<see cref="RemoveWithLoad"/>). Empty between two removals.
        /// </summary>
        private readonly HarvestInventory catcher = new HarvestInventory(MinerSnapshot.DeveloperPackLimit);
        private readonly long[] load = new long[HarvestInventory.MaterialSlots];
        private System.Func<HarvestInventory, bool> nodeRemover, fleetRemover;
        private Machines.MiningRobotFleet removingFleet;
        private readonly List<BeamLine> chainsAtRisk = new List<BeamLine>(8);
        private int removingRobot, removingNode;
        private BeamLine removingLine;
        private string removeReason;

        /// <summary>Shows a short status message (build result, teleport, scanner).</summary>
        public void Notify(string message)
        {
            BuildMessage = message ?? string.Empty;
            MessageTime = Time.unscaledTime;
        }
        public bool AtWorkshop { get; private set; }
        /// <summary>The desk or tool mount of the station under the crosshair while <see cref="AtWorkshop"/>, else null.</summary>
        public Station.StationSpot Spot { get; private set; }
        public FieldMenu Menu { get; private set; }
        /// <summary>Stage container under the crosshair (E loads its material), or null.</summary>
        public StageCapsule Bin { get; private set; }
        /// <summary>The crosshair is on the firing console of the cannon, within reach.</summary>
        public bool AtConsole { get; private set; }
        /// <summary>Progress of holding E at the firing console (0 … 1).</summary>
        public float FireProgress { get; private set; }
        /// <summary>Seconds E must be held at the console to fire.</summary>
        public const float FireHoldSeconds = .8f;
        private float fireHeld;
        private bool fireDone;
        public const long PackCapacity = 24 * HarvestInventory.CubicMetre;
        public HarvestInventory Inventory { get; } = new HarvestInventory(PackCapacity);
        public DrillProfile Profile { get; internal set; }
        public ExpeditionCrew Crew { get; private set; }
        /// <summary>Emotes, seats, game tables and what players do with each other (#543 ff.).</summary>
        public global::PlanetHarvest.Fun.FunDriver Fun { get; private set; }

        /// <summary>A small burst of confetti (hands that meet, a won game). Display only.</summary>
        public void Confetti(Vector3 point, Vector3 up)
        {
            if (debris) debris.Confetti(point, up);
        }
        public VoxelPlanet Planet => planet;
        internal Camera View => view;
        internal Audio.ExpeditionAudio Sound => feedback;
        /// <summary>Lumps of the mined ground (effect only; tests, diagnostics).</summary>
        public GroundBreakRenderer GroundBreaks => groundBreak;
        private readonly List<Vector3Int> cut = new List<Vector3Int>(64);

        /// <summary>Seconds between two uses of a tool at stage 0 (kept for old callers; stages: <see cref="HandToolCatalog"/>).</summary>
        public static float ToolInterval(ToolSpec spec, ToolUpgrades upgrades) => spec.RepeatSeconds;

        /// <summary>
        /// Developer mode cuts every layer with the local player's tools: the "ignore hardness" switch or the "big drill".
        /// </summary>
        private bool IgnoresHardness(HarvestInventory pack) =>
            pack == Inventory && (Core.DeveloperMode.CutBoost > 1 || Core.DeveloperMode.IgnoreHardness);

        /// <summary>The one gate of every hand path: layer hardness against the tool stage, heart, foundations.</summary>
        internal CellGate ToolGate(HarvestInventory pack, Clearance clearance)
        {
            if (foundation == null) foundation = IsKept;
            return new CellGate(planet.Strata, IgnoresHardness(pack) ? Clearance.Unrestricted : clearance, foundation);
        }

        /// <summary>Running nanite swarms per crew seat (two slots each for the twin swarm); host side only.</summary>
        private readonly VeinJob[] swarms = new VeinJob[2 * Core.CrewRoster.MaxPlayers];
        /// <summary>A running swarm of a crew member (seat 0 host or solo, 1–3 guests), or null.</summary>
        public VeinJob Swarm(int owner)
        {
            if ((uint)owner >= Core.CrewRoster.MaxPlayers) return null;
            for (int slot = 0; slot < 2; slot++)
            {
                var job = swarms[owner * 2 + slot];
                if (job != null && job.Running) return job;
            }
            return swarms[owner * 2];
        }

        /// <summary>Host and solo: the running swarm or the thrown charge of a crew member's <paramref name="tool"/> is
        /// still out (display of the tool in the hand, no rule).</summary>
        internal bool ToolOut(int owner, HarvestInventory pack, MiningTool tool)
        {
            if (tool == MiningTool.NaniteSwarm)
            {
                var swarm = Swarm(owner);
                return swarm != null && swarm.Running;
            }
            return tool == MiningTool.SingularityLauncher && SingularityCharge.LiveOf(pack) != null;
        }

        /// <summary>
        /// Values of one use beyond the aimed cell: heat of a charge tool at the break (1 otherwise), the start cell of a
        /// lash sweep and the planned length of a phase tunnel (below 0: the stage's length). <see cref="Points"/> carries
        /// the bends of an arc strike or the cells marked for a multi grab (a buffer owned by the caller, only read),
        /// <see cref="Eye"/> the user's eye in world space (axis of the extra plugs).
        /// </summary>
        internal struct ToolShot
        {
            public float Heat;
            public bool HasStart;
            public Vector3Int Start;
            public float Length;
            public Vector3Int[] Points;
            public int PointCount;
            public Vector3 Eye;
            public bool HasEye;

            public static ToolShot Plain => new ToolShot { Heat = 1, Length = -1 };
        }

        /// <summary>
        /// Host side of a tool use for every crew member (solo, host, and the host's check of a guest's "cut"): a stroke
        /// tool cuts its stage's cell pattern at once, an alien tool queues its excavation or sends its swarm. All sizes and
        /// the hardness gate come from the tool's bought stage. True if something started or was cut.
        /// </summary>
        internal bool UseTool(HarvestInventory pack, MiningTools tools, DrillProfile profile, Vector3Int cell, Vector3 forward,
            int owner, ToolShot shot)
        {
            var tool = tools.Active;
            int level = tools.Level(tool);
            switch (MiningTools.Spec(tool).Action)
            {
                case ToolAction.Stroke:
                    return Stroke(pack, tool, level, profile, cell, forward, shot.Heat, owner);
                case ToolAction.Excavate:
                    return StartExcavation(pack, tool, level, profile, cell, forward, owner, shot);
                case ToolAction.Swarm:
                    return StartSwarm(pack, tool, level, cell, owner);
                default:
                    return false;
            }
        }

        private bool Stroke(HarvestInventory pack, MiningTool tool, int level, DrillProfile profile, Vector3Int cell, Vector3 forward,
            float heat, int owner)
        {
            Vector3 axis = planet.transform.InverseTransformDirection(forward);
            // Effect only: how the cells of this stroke come apart (a stroke takes 1 to 27 of them, the developer drill hundreds).
            int strokeCells = pack == Inventory && Core.DeveloperMode.CutBoost > 1 ? 800 : StrokeCells;
            using var look = planet.Breaking(new BreakSource(GroundBreak.StyleOf(tool), HandOf(owner, forward, cell), axis, 0, strokeCells));
            if (pack == Inventory && Core.DeveloperMode.CutBoost > 1)
            {
                // Developer mode "big drill": the old bowl, enlarged, through every layer (local player only).
                DrillStroke.Cut(planet, pack, cell, axis, DrillProfile.Bowl, Core.DeveloperMode.CutBoost, ToolGate(pack, Clearance.Unrestricted), cut);
                return cut.Count > 0;
            }
            var values = HandToolCatalog.Stage(tool, level);
            bool ore = Progression.OreBearing.IsOre(planet.Data.MaterialAt(cell));
            var pattern = HandToolCatalog.PatternFor(tool, level, (int)profile, heat, ore, out int length);
            var gate = ToolGate(pack, HandToolCatalog.ClearanceAt(tool, level, heat));
            int through = values.Has(ToolFeature.ThroughShot) ? HandToolCatalog.ThroughShotDepth : 0;
            var result = DrillStroke.CutPattern(planet, pack, cell, axis, pattern, length, gate, cut, through);
            if (result.Contact == Access.Protected) RefusedByWater(cell, owner);
            if (result.Contact == Access.TooHard) NoticeTo(owner, "tool.tooHard", result.HardestRefused.ToString());
            return cut.Count > 0;
        }

        /// <summary>Cells a stroke and a step of a continuous tool count as for their lumps: a few small ones per cell.</summary>
        private const int StrokeCells = 12, ContinuousStepCells = 24;

        /// <summary>
        /// Where the nozzle of a crew member's tool is (planet-local cell units): in front of the own camera, else at the
        /// figure. Effects only, no rule depends on it.
        /// </summary>
        private Vector3 HandOf(int owner, Vector3 forward, Vector3Int contact)
        {
            var figure = owner != RiderId && Crew ? Crew.AvatarOf(owner) : null;
            Vector3 hand;
            if (owner == RiderId && view) hand = view.transform.position + forward.normalized * .7f - view.transform.up * .3f;
            else if (figure) hand = figure.position + forward.normalized * .7f;
            else hand = planet.transform.TransformPoint(AlienToolRules.Centre(contact)) - forward.normalized * 3;
            return planet.transform.InverseTransformPoint(hand) / planet.CellSize;
        }

        /// <summary>Look of one shape of an alien tool: the user's hand, the start or the middle of the cut, by style.</summary>
        private static BreakSource BreakOf(MiningTool tool, in ExcavationShape shape, Vector3 axis, Vector3 hand)
        {
            Vector3 way = shape.To - shape.From;
            float length = way.magnitude;
            Vector3 along = length > 1e-3f ? way / length : axis.normalized;
            switch (tool)
            {
                case MiningTool.PlasmaLash: return new BreakSource(BreakStyle.Slabs, (shape.From + shape.To) * .5f, along, shape.Radius);
                case MiningTool.PhaseSplitter: return new BreakSource(BreakStyle.Dissolve, shape.From, along, length);
                default: return new BreakSource(GroundBreak.StyleOf(tool), hand, along, length);
            }
        }

        private bool StartExcavation(HarvestInventory pack, MiningTool tool, int level, DrillProfile profile, Vector3Int cell,
            Vector3 forward, int owner, ToolShot shot)
        {
            if (planet.Data.IsSolid(cell) && RefusedByWater(cell, owner)) return false;
            if (!Excavations || !planet.Data.IsSolid(cell) || IsKept(cell) || pack.FreeForOre < HarvestInventory.CubicMetre) return false;
            Vector3 axis = planet.transform.InverseTransformDirection(forward);
            if (axis.sqrMagnitude < 1e-6f) return false;
            var values = HandToolCatalog.Stage(tool, level);
            int shapes = 1;
            if (tool == MiningTool.PlasmaLash)
            {
                if (shot.HasStart && values.Has(ToolFeature.ArcStrike))
                    // Arc strike: the trench follows the recorded bends, at most the stage's length in total.
                    shapes = AlienToolRules.ArcShapes(level, shot.Start, shot.Points, shot.PointCount, cell, axis, cutShapes);
                else cutShapes[0] = shot.HasStart
                    ? AlienToolRules.SweepShape(level, AlienToolRules.Centre(shot.Start), AlienToolRules.Centre(cell), axis)
                    : AlienToolRules.Shape(tool, level, AlienToolRules.Centre(cell), axis);
            }
            else if (tool == MiningTool.GravityGrapple && values.Has(ToolFeature.MultiGrab))
                shapes = GrabShapes(level, cell, axis, shot);
            else if (tool == MiningTool.PhaseSplitter && values.Has(ToolFeature.ProfileChoice))
                cutShapes[0] = AlienToolRules.TunnelShape(level, AlienToolRules.Centre(cell), axis, shot.Length,
                    (int)profile % HandToolCatalog.Options(tool, level));
            else cutShapes[0] = AlienToolRules.Shape(tool, level, AlienToolRules.Centre(cell), axis, shot.Length);
            if (shapes <= 0) return false;
            var gate = ToolGate(pack, values.Clearance);
            if (tool == MiningTool.ResonanceFork && values.Has(ToolFeature.TuningFork) &&
                HandToolCatalog.Options(tool, level) > 1 && (int)profile % 2 == 1)
            {
                // Tuning fork: only the aimed material resonates; everything else stays like a protected cell.
                var tuned = planet.Data.MaterialAt(cell);
                var data = planet.Data;
                if (foundation == null) foundation = IsKept;
                var protect = foundation;
                gate = new CellGate(planet.Strata, IgnoresHardness(pack) ? Clearance.Unrestricted : values.Clearance,
                    c => protect(c) || data.MaterialAt(c) != tuned);
            }
            var scale = AlienToolRules.MaterialScale(tool);
            Vector3 hand = HandOf(owner, forward, cell);
            bool started = false;
            for (int i = 0; i < shapes; i++)
            {
                // Every shape of the use (arc segment, plug) runs through the same gate; cells shared by two shapes are
                // removed by the first one and are air for the second, so each is booked once.
                var job = new ExcavationJob(cutShapes[i], pack, gate, null, scale) { Break = BreakOf(tool, cutShapes[i], axis, hand) };
                // Plan 3.1: a shape that cannot cut a single cell is not queued at all.
                if (job.FullyRefused) continue;
                job.Ended += ended => AlienCutEnded(ended, tool, owner);
                if (!Excavations.Enqueue(job)) Excavations.RunNow(job);
                started = true;
            }
            if (!started)
            {
                NoticeTo(owner, "tool.tooHardAll");
                return false;
            }
            return true;
        }

        /// <summary>
        /// Multi grab (gravity grapple stage 3): one plug per target of <see cref="AlienToolRules.GrabTargets"/>. The
        /// released aim keeps the view axis; a marked cell is lifted along the line from the user's eye to it. Marked
        /// cells that are air by now or protected are skipped. Returns the number of shapes in <see cref="cutShapes"/>.
        /// </summary>
        private int GrabShapes(int level, Vector3Int cell, Vector3 axis, in ToolShot shot)
        {
            int targets = AlienToolRules.GrabTargets(level, cell, shot.Points, shot.PointCount, grabTargets);
            Vector3 eye = shot.HasEye ? planet.transform.InverseTransformPoint(shot.Eye) : Vector3.zero;
            int shapes = 0;
            for (int i = 0; i < targets && shapes < cutShapes.Length; i++)
            {
                var target = grabTargets[i];
                if (target != cell && (!planet.Data.IsSolid(target) || IsKept(target))) continue;
                Vector3 centre = AlienToolRules.Centre(target);
                Vector3 along = target == cell || !shot.HasEye ? axis : centre - eye;
                if (along.sqrMagnitude < 1e-6f) along = axis;
                cutShapes[shapes++] = AlienToolRules.Shape(MiningTool.GravityGrapple, level, centre, along, shot.Length);
            }
            return shapes;
        }

        private void AlienCutEnded(ExcavationJob job, MiningTool tool, int owner)
        {
            if (job.State != ExcavationState.Full) return;
            // Several shapes of one use run into the full pack together: one notice per crew member and second.
            if ((uint)owner < (uint)fullNoticeAt.Length)
            {
                if (Time.time - fullNoticeAt[owner] < 1) return;
                fullNoticeAt[owner] = Time.time;
            }
            NoticeTo(owner, "alien.full");
        }

        /// <summary>
        /// B-12: ends all running work of the old world before a save is applied: queued excavations (blasts, alien cuts,
        /// swarms) and charges in flight. Called on load, on returning to solo and on a guest's full world state.
        /// </summary>
        internal void CancelTransientWork()
        {
            // whoever sits or plays lets go first: the state that follows places the body itself (#545)
            if (Fun) Fun.Cancel();
            if (Excavations) Excavations.CancelAll();
            System.Array.Clear(swarms, 0, swarms.Length);
            DynamiteCharge.ClearAll();
            SingularityCharge.ClearAll();
            if (groundBreak) groundBreak.Clear();
        }

        private bool StartSwarm(HarvestInventory pack, MiningTool tool, int level, Vector3Int cell, int owner)
        {
            if (!Excavations || (uint)owner >= Core.CrewRoster.MaxPlayers || RefusedByWater(cell, owner) || IsKept(cell)) return false;
            var values = HandToolCatalog.Stage(tool, level);
            int slots = values.Has(ToolFeature.TwinSwarm) ? 2 : 1, free = -1;
            for (int slot = 0; slot < slots && free < 0; slot++)
            {
                var running = swarms[owner * 2 + slot];
                if (running == null || !running.Running) free = owner * 2 + slot;
            }
            if (free < 0) { NoticeTo(owner, "alien.swarmBusy"); return false; }
            var material = planet.Data.MaterialAt(cell);
            if (material == MaterialId.None || !material.IsTerrain() || pack.FreeFor(material) < HarvestInventory.CubicMetre) return false;
            var gate = ToolGate(pack, values.Clearance);
            if (gate.Check(planet.Data, cell) == Access.TooHard)
            {
                NoticeTo(owner, "tool.tooHardAll");
                return false;
            }
            // Vein bridge (stage 2): the swarm jumps over one cell of other material; the gate still decides every cell.
            var job = new VeinJob(cell, material, pack, values.Cells, values.Rate, gate, values.Has(ToolFeature.VeinBridge));
            job.Ended += ended => NoticeTo(owner, "alien.swarmDone", $"{ended.Mined}|{ended.Material.Name()}");
            if (!Excavations.Enqueue(job)) return false;
            swarms[free] = job;
            NoticeTo(owner, "alien.swarmOut", $"{material.Name()}|{job.Limit}");
            return true;
        }

        /// <summary>
        /// Host side of one frame of a continuous tool for every crew member: the stage's rate, cone, front and hardness,
        /// the sorting flap (R: only the aimed material) and the side guide (R: nothing below the feet).
        /// </summary>
        internal ContinuousState StepContinuous(ContinuousCut state, HarvestInventory pack, MiningTools tools, DrillProfile profile,
            Vector3 eyeWorld, Vector3 forwardWorld, Vector3 feetWorld, bool hasContact, Vector3Int contact, float dt)
        {
            var tool = tools.Active;
            int level = tools.Level(tool);
            var values = HandToolCatalog.Stage(tool, level);
            bool option = HandToolCatalog.Options(tool, level) > 1 && (int)profile % 2 == 1;
            var only = option && values.Has(ToolFeature.SortFlap) && hasContact ? planet.Data.MaterialAt(contact) : MaterialId.None;
            float floor = option && values.Has(ToolFeature.SideGuide) ? planet.transform.InverseTransformPoint(feetWorld).magnitude : 0;
            continuousCells.Clear();
            Vector3 nozzle = planet.transform.InverseTransformPoint(eyeWorld + forwardWorld.normalized * .7f +
                (feetWorld - eyeWorld).normalized * .3f) / planet.CellSize;
            using var look = planet.Breaking(new BreakSource(GroundBreak.StyleOf(tool), nozzle,
                planet.transform.InverseTransformDirection(forwardWorld).normalized, 0, ContinuousStepCells));
            return state.Step(planet, planet.Data, pack, ToolGate(pack, values.Clearance), planet.transform.InverseTransformPoint(eyeWorld),
                planet.transform.InverseTransformDirection(forwardWorld), contact, hasContact, values.Rate, values.RadiusNear,
                values.Cone, dt, only, floor, continuousCells);
        }

        /// <summary>
        /// Singularity (Throw) for every crew member, host side: with the detonator a second use implodes the live charge,
        /// otherwise a new charge flies if the launcher has recharged. True if something happened.
        /// </summary>
        internal bool UseSingularity(HarvestInventory pack, MiningTools tools, ToolCooldowns recharge, float now, float slack,
            Vector3 eye, Vector3 forward)
        {
            int level = tools.Level(MiningTool.SingularityLauncher);
            if (HandToolCatalog.Has(MiningTool.SingularityLauncher, level, ToolFeature.Detonator))
            {
                var live = SingularityCharge.LiveOf(pack);
                if (live && live.Detonate()) return true;
            }
            if (!recharge.TryUse(MiningTool.SingularityLauncher, level, now, slack)) return false;
            LaunchSingularity(eye, forward, pack, AlienToolRules.SingularityRadius(level), AlienToolRules.SingularityClearance(level));
            return true;
        }

        /// <summary>A notice for one crew member: shown here for the local player, sent to that guest otherwise.</summary>
        private void NoticeTo(int owner, string key, string argument = null)
        {
            string[] parts = argument?.Split('|');
            if (owner == RiderId)
            {
                if (parts == null) Notify(UI.Localization.Text(key));
                else if (parts.Length == 1) Notify(UI.Localization.Format(key, parts[0]));
                else Notify(UI.Localization.Format(key, parts[0], parts[1]));
            }
            else if (Crew) Crew.NoticeTo(owner, key, argument);
        }

        /// <summary>Seconds after a collapse in which mined cells round it still belong to its crater (effect only).</summary>
        private const float CraterSeconds = 2;

        /// <summary>Local look and sound of a singularity collapsing at <paramref name="world"/> (every client, also replicas).</summary>
        internal void ShowImplosion(Vector3 world, float radius)
        {
            float distance = view ? Vector3.Distance(view.transform.position, world) : float.MaxValue;
            if (alienFx) alienFx.Implosion(world, RadialGravity.Up(world, planet.transform.position), radius, view);
            if (feedback) feedback.Implosion(distance, radius * 8);
            // The crater follows: here as an excavation started right after this, on a guest as cells from the host.
            Vector3 core = planet.transform.InverseTransformPoint(world) / planet.CellSize;
            Vector3 half = Vector3.one * (radius / planet.CellSize + 1);
            planet.Breaks.Expect(new BreakNote
            {
                style = (int)BreakStyle.Vortex, cells = Mathf.CeilToInt(4.19f * radius * radius * radius), focus = core,
                axis = RadialGravity.Up(core, Vector3.zero), radius = radius,
                min = Vector3Int.FloorToInt(core - half), max = Vector3Int.CeilToInt(core + half)
            }, Time.time + CraterSeconds);
        }

        /// <summary>Seconds left before the singularity launcher can throw again (HUD).</summary>
        public float SingularityCooldown => cooldowns.ReadyIn(MiningTool.SingularityLauncher, Time.time);

        /// <summary>Seconds left before the active tool can be used again (HUD).</summary>
        public float ToolReadyIn => Equipment ? cooldowns.ReadyIn(Equipment.Tools.Active, Time.time) : 0;

        /// <summary>Host side for both crew members: throws a micro singularity and shows it to the guest.</summary>
        internal SingularityCharge LaunchSingularity(Vector3 eye, Vector3 forward, HarvestInventory pack, float radius) =>
            LaunchSingularity(eye, forward, pack, radius, Clearance.Unrestricted);

        /// <summary>Same with the hardness the crater may take (stage H4, from stage 1 H5).</summary>
        internal SingularityCharge LaunchSingularity(Vector3 eye, Vector3 forward, HarvestInventory pack, float radius, Clearance hardness)
        {
            Vector3 origin = eye + forward.normalized * .8f;
            Vector3 velocity = SingularityCharge.ThrowVelocity(forward, RadialGravity.Up(origin, planet.transform.position));
            var thrown = SingularityCharge.Launch(this, origin, velocity, radius, pack, IgnoresHardness(pack) ? Clearance.Unrestricted : hardness);
            if (thrown && Crew) Crew.ShowSingularity(origin, velocity, radius);
            return thrown;
        }

        // ------------------------------------------------------------------ HUD state of the hand tools

        /// <summary>Layer of the aimed cell (None without a planet target).</summary>
        public Stratum TargetStratum { get; private set; }
        /// <summary>Hardness class of the aimed cell (0 without a planet target).</summary>
        public int TargetHardness => StrataMap.Hardness(TargetStratum);
        /// <summary>The active tool's stage cannot cut the aimed cell (too hard or the heart).</summary>
        public bool TargetLocked { get; private set; }
        /// <summary>When <see cref="TargetLocked"/>: the cheapest tool and stage that could (<see cref="TargetNeedsKnown"/>).</summary>
        public MiningTool TargetNeeds { get; private set; }
        public int TargetNeedsStage { get; private set; }
        public bool TargetNeedsKnown { get; private set; }
        /// <summary>The aimed cell holds water back and cannot be cut before the level sinks (also <see cref="TargetLocked"/>).</summary>
        public bool TargetWaterLocked { get; private set; }
        /// <summary>Why the continuous tool does (not) cut right now.</summary>
        public ContinuousState ContinuousState { get; private set; }
        /// <summary>Heat of the charging tool (0..1) and its overheat lock.</summary>
        public float ToolHeat => charge.Heat;
        public bool ToolOverheated => charge.Locked(Time.time);
        /// <summary>A phase tunnel waits for its confirming click.</summary>
        public bool PlanArmed => trigger.Armed;
        /// <summary>A charge, a sweep or a planned tunnel is running and the cancel key would drop it (HUD key list).</summary>
        public bool ToolBusy => trigger.Holding || trigger.Armed;
        /// <summary>Localization key of the active tool's R choice, or null.</summary>
        public string ToolOptionKey => Equipment
            ? HandToolCatalog.OptionKey(Equipment.Tools.Active, Equipment.Tools.Level(Equipment.Tools.Active), (int)Profile) : null;

        private void ReadTarget(Vector3Int cell, MiningTool tool, int level)
        {
            TargetStratum = planet.Strata != null ? planet.Strata.At(cell) : Stratum.None;
            TargetLocked = false;
            TargetNeedsKnown = false;
            TargetWaterLocked = false;
            if (Target == MaterialId.None) return;
            if (Target == MaterialId.PlanetHeart || TargetStratum == Stratum.Heart) { TargetLocked = true; return; }
            if (IsWaterLocked(cell)) { TargetLocked = TargetWaterLocked = true; return; }
            if (TargetStratum == Stratum.None || IgnoresHardness(Inventory)) return;
            int hardness = StrataMap.Hardness(TargetStratum);
            if (hardness <= HandToolCatalog.ClearanceAt(tool, level, 1).For(Target)) return;
            TargetLocked = true;
            TargetNeedsKnown = HandToolCatalog.CheapestFor(hardness, Target, out var needs, out int stage);
            TargetNeeds = needs;
            TargetNeedsStage = stage;
        }

        private void ClearTarget()
        {
            TargetStratum = Stratum.None;
            TargetLocked = false;
            TargetNeedsKnown = false;
            TargetWaterLocked = false;
        }

        /// <summary>
        /// The ground at this cell holds water back (<see cref="Planets.WaterShell"/>, #556): it stays until the water beside
        /// or above it is pumped down. Buried ruins are left out, so every dig on the coast can be finished.
        /// </summary>
        public bool IsWaterLocked(Vector3Int cell)
        {
            if (!landscape || landscape.Shell == null) return false;
            Vector3 centre = (Vector3)cell + Vector3.one * .5f;
            return landscape.Shell.Holds(centre, landscape.Water) && (Digs == null || Digs.SiteAt(centre) < 0);
        }

        /// <summary>Cells no tool, robot, drone, vehicle or blast may take right now: foundations and the shell round the water.</summary>
        public bool IsKept(Vector3Int cell) => IsFoundation(cell) || IsWaterLocked(cell);

        /// <summary>Tells the crew member why nothing was cut if the cell belongs to the shell round the water.</summary>
        private bool RefusedByWater(Vector3Int cell, int owner)
        {
            if (!IsWaterLocked(cell)) return false;
            NoticeTo(owner, "tool.waterLocked");
            return true;
        }

        public bool IsFoundation(Vector3Int cell) => IsProtected(planet.transform.TransformPoint((Vector3)cell + Vector3.one * .5f));

        /// <summary>
        /// World point below a base pad that stands on the ground (mining and building refused). Nothing under the cannon is
        /// protected (#531): the ground round its shaft is mined like any other, and what is left of it when the
        /// platform lowers the slab still takes with it (<c>EarthElevator.ReleaseAnchor</c>).
        /// </summary>
        public bool IsProtected(Vector3 world)
        {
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
            // Build site 0 stands at the elevator foot from the start; a loaded or joined world replaces it (RestoreSites).
            Sites = new Planets.Placement.BuildSites(planet.Data.Radius);
            ResetSites();
            Elevator.PlatformNotice += (key, argument) => Notify(UI.Localization.Format(key, argument));
            // B-09: parked vehicles on the deck sink with it (host decides; guests receive the poses).
            System.Func<Vector3, bool> onDeck = Elevator.OnDeck;
            Elevator.PlatformMoved += delta =>
            {
                if (!Vehicles || (Crew != null && Crew.IsGuest)) return;
                Vehicles.ShiftParked(onDeck, delta);
                // B-09: vehicles under the slab (parked or driven heavy ones) go onto the deck instead of into it.
                if (Vector3.Dot(delta, Elevator.transform.up) < 0 && Vehicles.LiftOutFromUnder(Elevator) > 0)
                    Notify(UI.Localization.Text("platform.vehicleRescued"));
            };
            Elevator.RescueSeated = rider => (Riding is { } kind && !global::PlanetHarvest.Vehicles.VehicleBay.Spec(kind).Heavy) ||
                                             (Riding == null && Fun && Fun.Rescue());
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
            Hub.BindCrew(Equipment);
            // From the ground the station is seen from horizon to horizon, not only while it passes overhead (#500).
            if (view)
            {
                groundFarClip = Mathf.Max(view.farClipPlane, Station.SpaceStationHub.GroundFarClip);
                view.farClipPlane = groundFarClip;
            }
            Vehicles = new GameObject("Fahrzeuge").AddComponent<global::PlanetHarvest.Vehicles.VehicleBay>();
            Vehicles.transform.SetParent(planet.transform.parent, false);
            Vehicles.Initialize(planet, ParkingAnchor, Elevator.Models, Placement);
            Vehicles.RiderTransform = id => id == RiderId ? transform : Crew ? Crew.AvatarOf(id) : null;
            Excavations = planet.gameObject.AddComponent<ExcavationScheduler>();
            Excavations.Initialize(planet);
            Beams = new GameObject("Traktorstrahl").AddComponent<BeamNetwork>();
            Beams.transform.SetParent(planet.transform.parent, false);
            Beams.Initialize(planet, Elevator, Elevator.BeamSettings, Placement, Elevator.Models);
            // Links that changed by themselves (target demolished, sources proposed, loop avoided): the whole crew hears it.
            Beams.Notice += (key, argument) =>
            {
                Notify(UI.Localization.Format(key, argument));
                if (Crew) Crew.NoticeGuests(key, argument);
            };
            // After the platform settled the ports stand lower: every chain's hand-over is judged again (Plan 8, E1).
            Elevator.PlatformSettled += () =>
            {
                if (!Beams) return;
                int cut = Beams.Reevaluate();
                // B-14 (design, ENTSCHEIDUNGEN.md #188): chains are not moved for the player; the field names the cut
                // chains and the ways out (move the last mast, add a mast, a higher tier, a hover node).
                if (cut <= 0 || (Crew != null && Crew.IsGuest)) return;
                Notify(UI.Localization.Format("platform.chainsCut", cut));
                if (Crew) Crew.NoticeGuests("platform.chainsCut", cut);
            };
            // The workshop grant lands together with the bonus of the contract that earns it (Plan 4.1).
            Elevator.Freight.ContractsRewarded += _ => CheckWorkshopGrant();
            Elevator.ShotFired += ShakeFromShot;
            Elevator.Rumbled += ShakeFromCharge;
            // Every robot type is a fleet with the same rules; all of them share one zone grid and one reservation ledger.
            Zones = new Machines.ZoneGrid(planet.Earth.CoreRadius);
            RobotZones = new Machines.ZoneLedger();
            Precision = AddFleet("Präzisionsroboter", Machines.RobotCatalog.From(Elevator.RobotSettings));
            Sweepers = AddFleet("Flächenräumer", Machines.RobotCatalog.Sweeper);
            Fleet = AddFleet("Großroboter", Machines.RobotCatalog.Giant);
            Machines.RobotRig.Occupied = world => Elevator && Elevator.Occupies(world, 0);
            capsuleView = new GameObject("Frachtkapseln").AddComponent<SalvageCapsuleView>();
            capsuleView.transform.SetParent(planet.transform.parent, false);
            capsuleView.Initialize(planet, Capsules);
            // Removal callbacks are created once (no delegate per removal); their context sits in fields.
            fleetRemover = into => removingFleet != null && removingFleet.TryRemove(removingRobot, into);
            nodeRemover = into => Beams.TryRemoveNode(removingLine, removingNode, Elevator.Freight, into, out removeReason);
            Vehicles.Connect(this);
            landscape = new GameObject("Landschaft").AddComponent<EarthLandscape>();
            landscape.transform.SetParent(planet.transform.parent, false);
            landscape.Populate(planet, view, Elevator.Models, Placement);
            Elevator.WaterLines = landscape.Water;
            PrepareSites();
            PrepareFinds();
            Placement.Water = landscape.InLake;
            Water = new WaterWorks(Elevator.WaterSettings.Capacities(planet.Earth));
            PrepareLicenses();
            Hub.BindStock(Vehicles, Licenses);
            player.Water = landscape.TryWaterDepth;
            // Construction modules (plan §6) before the buildings: their decks are ground for buildings, hoppers and masts
            // (Placement.BuildGround) and their volumes block buildings.
            Modules = new GameObject("Bauteile").AddComponent<global::PlanetHarvest.Construction.ModuleRegistry>();
            Modules.transform.SetParent(planet.transform.parent, false);
            Modules.Initialize(this);
            // On decks and on the cannon's platform "down" is the deck's own, everywhere else the planet centre (#567).
            player.HomeGravity = new global::PlanetHarvest.Construction.DeckGravity(planet.transform, Modules.Ledger, Sites, Elevator);
            // Grid buildings (plan §3–§4): scene objects, endpoints, robot takers, pump hub, depot, workshop delivery.
            Buildings = new GameObject("Gebäude").AddComponent<BuildingRegistry>();
            Buildings.transform.SetParent(planet.transform.parent, false);
            Buildings.Initialize(this);
            WorkshopAt = Buildings.StandsAtWorkshop;
            // Workshop orders (plan §4): bay inside the hall, drone assembly in front of it, release when the place is clear.
            Vehicles.AssemblySite = Buildings.AssemblySite;
            Vehicles.AssemblyClear = Buildings.AssemblyClear;
            Vehicles.WorkshopExists = Buildings.WorkshopExists;
            Buildings.WorkshopMoved += Vehicles.WorkshopMoved;
            // Hall floors of workshops and construction decks carry parked hover vehicles.
            Vehicles.Structure = CarriesVehicles;
            Elevator.PlatformWarned += WarnChains;
            Drones = new GameObject("Drohnen").AddComponent<global::PlanetHarvest.Drones.DroneFleet>();
            Drones.transform.SetParent(planet.transform.parent, false);
            Drones.Initialize(this);
            Planner = gameObject.AddComponent<BuildPlanner>();
            // Key hints ("V · Bauplan öffnen") name the control that is really bound, also for maps created in code.
            UI.InputHints.Attach(player.Actions);
            UI.InputHints.AttachMap(Planner.Input.CreatedMap);
            UI.InputHints.AttachMap(Planner.Input.CreatedFieldMap);
            UI.InputHints.AttachMap(Planner.Input.CreatedLevelMap);
            debris =new GameObject("Abbausplitter").AddComponent<MiningDebris>();
            debris.transform.SetParent(transform, false);
            debris.Prepare(Equipment.GetComponentInChildren<MeshFilter>().sharedMesh);
            alienFx = new GameObject("Alienfunken").AddComponent<AlienToolFx>();
            alienFx.transform.SetParent(transform, false);
            alienFx.Prepare();
            groundBreak = new GameObject("Bodenbrocken").AddComponent<GroundBreakRenderer>();
            groundBreak.transform.SetParent(transform, false);
            groundBreak.Initialize(this);
            Finale = gameObject.AddComponent<UI.FinaleCutscene>();
            Finale.Initialize(this);
            gameObject.AddComponent<UI.ShotShow>().Initialize(this);
            gameObject.AddComponent<UI.UnlockShow>().Initialize(this);
            Crew = gameObject.AddComponent<ExpeditionCrew>();
            Hub.BindMates(Crew);
            Fun = gameObject.AddComponent<global::PlanetHarvest.Fun.FunDriver>();
            Fun.Initialize(this);
            Crew.Initialize(this);
            feedback = gameObject.AddComponent<Audio.ExpeditionAudio>();
            feedback.Initialize(this);
            gameObject.AddComponent<Core.DeveloperMode>().Initialize(this);
        }

        /// <summary>Trembling around the deck while the charge builds up: reach (m from the platform) and peak (m) at full strength.</summary>
        public const float ChargeShakeReach = 80, ChargeShakePeak = .08f;

        /// <summary>With "reduce motion" no shake of the cannon is stronger than this (m).</summary>
        public const float GentleShake = .1f;

        /// <summary>The shake follows the size of the shot (<see cref="ShotProfile"/>); the finale moves its own camera.</summary>
        private void ShakeFromShot()
        {
            if (!View || !Elevator || (Finale && Finale.Playing)) return;
            var shot = Elevator.Shot;
            float peak = UI.UiMotion.Reduced ? Mathf.Min(GentleShake, shot.ShakePeak) : shot.ShakePeak;
            ViewShake.Start(View, Elevator.MuzzlePoint, shot.ShakeReach, peak, shot.ShakeSeconds);
        }

        private void ShakeFromCharge(float strength)
        {
            if (!View || !Elevator || (Finale && Finale.Playing)) return;
            // A large charge is felt further away and twice as hard.
            float power = Elevator.Shot.Power, peak = ChargeShakePeak * strength * (.75f + 1.25f * power);
            ViewShake.Start(View, Elevator.transform.position, ChargeShakeReach * (1 + 1.5f * power),
                UI.UiMotion.Reduced ? peak * .3f : peak, EarthElevator.RumbleInterval * 2.5f);
        }

        private void OnDestroy()
        {
            Time.timeScale = 1;
            // The player's actions (and maps created in code) go with this scene; hints of the next scene attach anew.
            UI.InputHints.Detach();
            ReleaseSites();
            if (BasePad) Destroy(BasePad.gameObject);
            if (ParkingAnchor && PadOnDeck) Destroy(ParkingAnchor.gameObject);
            if (Hub) Destroy(Hub.gameObject);
            if (Vehicles) Destroy(Vehicles.gameObject);
            if (padFinish) Destroy(padFinish);
            if (Elevator) Destroy(Elevator.gameObject);
            if (Beams) Destroy(Beams.gameObject);
            Machines.RobotRig.Occupied = null;
            if (Fleet) Destroy(Fleet.gameObject);
            if (Precision) Destroy(Precision.gameObject);
            if (Sweepers) Destroy(Sweepers.gameObject);
            if (Buildings) Destroy(Buildings.gameObject);
            if (Modules) Destroy(Modules.gameObject);
            if (capsuleView) Destroy(capsuleView.gameObject);
            foreach (var ping in scanPings) if (ping) Destroy(ping.gameObject);
            if (bearingPing) Destroy(bearingPing.gameObject);
            if (landscape) Destroy(landscape.gameObject);
        }

        /// <summary>
        /// Closes the open menu. Settings opened from the title screen go back there, everything else into the game.
        /// </summary>
        public void CloseMenu() => SetMenu(IsSubMenu(Menu) ? menuReturn : FieldMenu.Closed);

        /// <summary>Opens a menu from UI buttons (pause, title, settings) or at its place (character screen).</summary>
        public void OpenMenu(FieldMenu menu)
        {
            // the return target first: SetMenu decides from it whether time stands still
            if (IsSubMenu(menu) && !IsSubMenu(Menu))
                menuReturn = Menu == FieldMenu.Title ? Menu : FieldMenu.Closed;
            SetMenu(menu);
        }

        private static bool IsSubMenu(FieldMenu menu) =>
            menu == FieldMenu.Settings || menu == FieldMenu.Character || menu == FieldMenu.Shader || menu == FieldMenu.Tutorial || menu == FieldMenu.Logbook;

        /// <summary>Stands before the wardrobe in the quarters of the station, the only place to change the look (#561).</summary>
        public bool AtWardrobe => Location == Station.CrewLocation.Station && Hub && Hub.Layout.AtWardrobe(Hub.ToLocal(transform.position));

        /// <summary>Where settings or the character screen return to (Closed: into the game).</summary>
        private FieldMenu menuReturn;
        private bool FromTitle => IsSubMenu(Menu) && menuReturn == FieldMenu.Title;

        /// <summary>The title screen is up (also behind its settings or character screen): the world rests, the camera shows the title scene.</summary>
        public bool TitleOpen => Menu == FieldMenu.Title || FromTitle;

        /// <summary>Solo games freeze while pause or title is open; a connected crew keeps running (design ch. 11).</summary>
        public bool FreezesTime(FieldMenu menu) =>
            (menu == FieldMenu.Pause || menu == FieldMenu.Title || (IsSubMenu(menu) && menuReturn == FieldMenu.Title)) &&
            (Crew == null || !Crew.Paired);

        private void SetMenu(FieldMenu menu)
        {
            // Loading and joining close whatever was open without a sound.
            if (feedback && loadedFrame != Time.frameCount) UiSound.Window(ToolTone.Window(Menu, menu));
            if (!IsSubMenu(menu)) menuReturn = FieldMenu.Closed;
            Menu = menu;
            Desk = null;
            Time.timeScale = FreezesTime(menu) ? 0 : 1;
            player.SetMenuOpen(menu != FieldMenu.Closed);
            // The shader panel keeps the hand and tool in view: the look is judged on them too. Input stays with the menu.
            Equipment.gameObject.SetActive(menu == FieldMenu.Closed || menu == FieldMenu.Shader);
        }

        /// <summary>Equips a tool: owned tools anywhere (hotbar), new tools only at the tool wall of the station.</summary>
        public bool EquipTool(MiningTool tool)
        {
            bool owned = Equipment.Tools.Owns(tool);
            if (!owned && !BuysAt(Station.StationDesk.Tools)) return false;
            if (Crew.IsGuest)
            {
                Crew.Request("equip", (int)tool);
                if (!owned) AwaitPurchase();
                return true;
            }
            if (!Equipment.Tools.Select(tool, Elevator.Freight, !owned))
            {
                if (!owned) HeardPurchase(false);
                return false;
            }
            if (!owned)
            {
                Hub.PlayUpgrade(Station.StationDesk.Tools, 0);
                HeardPurchase(true);
            }
            Equipment.Compose(ScannerUnlocked);
            Equipment.Select(Equipment.IndexOf(Player.HotbarEntry.ForTool(tool)), Inventory);
            return true;
        }

        /// <summary>The residue scanner is on the hotbar (HUD key list: the scan key only shows once it does something).</summary>
        public bool ScannerUnlocked => Progression.ResidueScanner.Available(Elevator.Freight, MinedFraction);

        /// <summary>Rebuilds the fixed hotbar now (after a load or join; every frame does it anyway).</summary>
        internal void ComposeHotbar()
        {
            if (Equipment && Elevator) Equipment.Compose(ScannerUnlocked);
        }

        /// <summary>Mined share of the minable planet (campaign goal, ENTSCHEIDUNGEN.md #104); allocation-free.</summary>
        public double MinedFraction => Progression.PlanetProgress.Mined(planet.Data.InitialCount, planet.Data.RemovedCount, ProtectedSolidCells);

        /// <summary>Planet progress with the mined share (HUD, ending check, ending statistics).</summary>
        public Progression.PlanetProgress MeasureProgress(long carried) => Progression.PlanetProgress.Measure(
            planet.Data.InitialCount, planet.Data.RemovedCount, ProtectedSolidCells, Elevator.Freight, carried);

        /// <summary>
        /// Solid cells that can never be mined right now: the foundation of a teleporter that stands on the ground (none
        /// while it stands on the deck; the ground under the cannon is not protected, #531). Recounted at most once a
        /// second and only after the terrain changed, so the finale's 99 % stays reachable without scanning the planet.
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

        private static readonly Unity.Profiling.ProfilerMarker CountProtectedMarker = new Unity.Profiling.ProfilerMarker("PH.CountProtected");
        private int CountProtected()
        {
            using var _ = CountProtectedMarker.Auto();
            // Only a teleporter on the ground has a foundation (a few hundred cells at most).
            if (!BasePad || PadOnDeck) return 0;
            var data = planet.Data;
            GetCellBox(BasePad.transform, new Vector3(-2.6f, -(padFoundation + 2.5f), -2.6f), new Vector3(2.6f, 2.5f, 2.6f), out var low, out var high);
            int count = 0;
            for (int x = low.x; x <= high.x; x++)
            for (int y = low.y; y <= high.y; y++)
            for (int z = low.z; z <= high.z; z++)
            {
                var cell = new Vector3Int(x, y, z);
                // The indestructible heart is not part of the initial count (VoxelData), so it is not subtracted either.
                if (IsFoundation(cell) && data.IsOriginalSolid(cell) && !data.IsRemoved(cell)) count++;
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

        /// <summary>
        /// Hotbar tile used (number key, the inventory, the selected tile used with LMB): a tool is equipped, the scanner
        /// or a consumable is held (LMB scans or throws); the build plan (key 7) opens the build panel and a pin starts the
        /// preview of its entry like choosing it in the panel (ENTSCHEIDUNGEN.md #174). Neither of the last two becomes the
        /// held tile: the hand keeps what it held before. Empty slots do nothing.
        /// </summary>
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
                    Equipment.ReturnToHeld(Inventory);
                    OpenBuildPanel();
                    break;
                case Player.HotbarKind.Pin:
                    Equipment.ReturnToHeld(Inventory);
                    UsePin(entry.Pin);
                    break;
            }
        }

        /// <summary>
        /// The wheel or LB/RB rests on a tile: hand tiles go into the hand at once (as before); the build plan and pins
        /// are only marked, LMB then uses them (<see cref="UseHotbar"/>).
        /// </summary>
        private void SelectHotbar(int index)
        {
            if (index < 0 || index >= Equipment.Entries.Count) return;
            var kind = Equipment.Entries[index].Kind;
            if (Player.FieldEquipment.Holdable(kind)) { UseHotbar(index); return; }
            if (kind == Player.HotbarKind.Empty) return;
            Equipment.Select(index, Inventory);
        }

        /// <summary>
        /// A pin tile used: the preview of its build entry starts exactly as if it was chosen in the build panel (locked
        /// or unaffordable entries name their reason). Construction modules cannot be placed from a pin yet.
        /// Planet only, not while riding. Returns true when the preview runs.
        /// </summary>
        public bool UsePin(string id)
        {
            if (Location != Station.CrewLocation.Planet || Riding != null || string.IsNullOrEmpty(id)) return false;
            return ChooseEntry(id);
        }

        /// <summary>
        /// One entry of the build plan chosen by its id (build panel card, hotbar pin): a building entry of
        /// <see cref="global::PlanetHarvest.Buildings.BuildingCatalog"/> or a part of
        /// <see cref="global::PlanetHarvest.Construction.ConstructionCatalog"/>. Starts the preview like
        /// <see cref="ChooseBuilding"/>; returns true when it runs.
        /// </summary>
        public bool ChooseEntry(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            if (global::PlanetHarvest.Buildings.BuildingCatalog.TryGet(id, out var entry)) return ChooseBuilding(entry);
            if (global::PlanetHarvest.Construction.ConstructionCatalog.TryGet(id, out _)) return ChooseModule(id);
            return false;
        }

        /// <summary>
        /// Construction part chosen (plan §6, build panel card or pin): starts its preview with the working level of the
        /// player (<see cref="BuildPlanner.SelectModule"/>). Locked, unaffordable or over the part limit: names the reason
        /// and stays. Planet only, on foot. Returns true when the preview runs.
        /// </summary>
        public bool ChooseModule(string id)
        {
            if (!global::PlanetHarvest.Construction.ConstructionCatalog.TryGet(id, out var entry) || !Modules) return false;
            if (Menu != FieldMenu.Build &&
                ((Menu != FieldMenu.Closed && Menu != FieldMenu.Inventory) || Location != Station.CrewLocation.Planet || Riding != null))
                return false;
            var wallet = Elevator.Freight;
            if (wallet.CompletedContracts < entry.UnlockContracts)
            {
                Notify(UI.Localization.Format("place.lockedAfter", entry.UnlockContracts));
                return false;
            }
            if (Modules.Count >= global::PlanetHarvest.Construction.ConstructionCatalog.MaxModules)
            {
                Notify(UI.Localization.Format("module.limit", global::PlanetHarvest.Construction.ConstructionCatalog.MaxModules));
                return false;
            }
            if (wallet.Credits < entry.Price)
            {
                Notify(UI.Localization.Format("place.credits", entry.Price));
                return false;
            }
            panelReturn = BuildChoice.None;
            SetMenu(FieldMenu.Closed);
            return Planner.SelectModule(entry.Kind);
        }

        /// <summary>A collider of a grid building (hall floor) or of a construction part (deck).</summary>
        /// <summary>
        /// Floors that carry a parked vehicle whatever was dug below: halls, construction decks and the elevator deck
        /// (B-09: a vehicle parked on the deck sinks with it instead of dropping through it).
        /// </summary>
        private bool CarriesVehicles(Collider collider) =>
            collider && (collider.GetComponentInParent<global::PlanetHarvest.Buildings.BuildingMarker>() ||
                (Modules && Modules.ModuleOf(collider) > 0) || (Elevator && collider.transform.IsChildOf(Elevator.transform)));

        /// <summary>L / d-pad down (Player/CallCollector): the drift collector flies to the player; the host decides for a guest.</summary>
        public void CallCollector()
        {
            if (Location != Station.CrewLocation.Planet || Riding != null) return;
            if (Crew.IsGuest)
            {
                Crew.Request("vehicle_call", 0);
                HeardAnswer(Vehicles.OwnsCollector, SoundId.CollectorCall);
            }
            else
                Notify(UI.Localization.Text(HeardAnswer(Vehicles.TryCall(RiderId, transform.position, transform.rotation), SoundId.CollectorCall)
                    ? "vehicle.called" : "vehicle.callNone"));
        }

        // ------------------------------------------------------------------ hotbar pins (ENTSCHEIDUNGEN.md #174)

        /// <summary>The local player's build shortcuts on the hotbar (personal, saved per player).</summary>
        public Player.HotbarPins Pins => Equipment ? Equipment.Pins : null;

        /// <summary>
        /// Puts build entry <paramref name="id"/> on hotbar slot <paramref name="slot"/> (0–9; key 1–9, 0). Refused with a
        /// text key in <paramref name="reason"/> (hotbar.slotInvalid, hotbar.slotReserved, hotbar.slotTool,
        /// hotbar.notPinnable). Pins are personal UI state: a guest applies them at once and tells the host
        /// ("hotbar_pin"), which keeps them for its save; nothing is booked.
        /// </summary>
        public bool PinBuild(int slot, string id, out string reason)
        {
            reason = null;
            if (!Equipment) { reason = "hotbar.slotInvalid"; return false; }
            if (string.IsNullOrEmpty(id)) { reason = "hotbar.notPinnable"; return false; }
            if (!Equipment.Pins.TrySet(slot, id, Equipment.Tools, out reason)) return false;
            if (Crew && Crew.IsGuest) Crew.RequestHotbarPin(slot, id);
            ComposeHotbar();
            return true;
        }

        /// <summary>Removes the pin of a hotbar slot (routed to the host for a guest). False if the slot had none.</summary>
        public bool UnpinBuild(int slot)
        {
            if (!Equipment || !Equipment.Pins.Clear(slot)) return false;
            if (Crew && Crew.IsGuest) Crew.RequestHotbarPin(slot, null);
            ComposeHotbar();
            return true;
        }

        /// <summary>
        /// The firing button (console on the deck, loading screen at the breech): one shot per stage, with every
        /// container of the stage in the barrel. Guests ask the host. False when the cannon cannot fire; the reason is
        /// shown as a notice.
        /// </summary>
        public bool RequestFire()
        {
            var freight = Elevator.Freight;
            var check = Elevator.PlatformAlarm ? Progression.FireCheck.Held : freight.CheckFire();
            if (check != Progression.FireCheck.Ready)
            {
                SoundBoard.Play(SoundId.FireRefused);
                Notify(UI.Localization.Text(FireKey(check)));
                return false;
            }
            SoundBoard.Play(SoundId.FireArmed);
            if (Crew.IsGuest) { Crew.Request("fire", 0); return true; }
            return freight.Fire();
        }

        /// <summary>Text key that says why the cannon does not fire (or that it is ready).</summary>
        public static string FireKey(Progression.FireCheck check) => check switch
        {
            Progression.FireCheck.Ready => "fire.ready",
            Progression.FireCheck.NoStage => "fire.noStage",
            Progression.FireCheck.Loading => "fire.loading",
            Progression.FireCheck.Arm => "fire.arm",
            Progression.FireCheck.InFlight => "fire.inFlight",
            _ => "fire.held"
        };

        /// <summary>
        /// Terminal button „Plattform absenken“ (#255): the platform sinks only on this button and only when everything
        /// under it and its ramps is mined. Guests ask the host.
        /// </summary>
        public void RequestLowerPlatform()
        {
            if (Crew.IsGuest) { Crew.Request("platform_lower", 0); return; }
            string key = Elevator.RequestLower();
            Elevator.LowerStatus(out float drop);
            Notify(UI.Localization.Format(key, drop));
        }

        /// <summary>
        /// Intake hopper: empties a backpack at the cannon and describes the result (what went into the stage's
        /// containers, what was sold on the spot). Host side for every crew member.
        /// </summary>
        public string UnloadAt(HarvestInventory pack) => UnloadText(Elevator.Freight.Unload(pack));

        /// <summary>The notice for an unloading result.</summary>
        public static string UnloadText(in Progression.UnloadResult result)
        {
            const long unit = HarvestInventory.CubicMetre;
            if (result.Moved == 0) return UI.Localization.Text("unload.nothing");
            if (result.Sold == 0) return UI.Localization.Format("unload.done", Cubic(result.Stored));
            if (result.Stored == 0) return UI.Localization.Format("unload.sold", Cubic(result.Sold), result.Credits);
            return UI.Localization.Format("unload.both", Cubic(result.Stored), Cubic(result.Sold), result.Credits);

            static long Cubic(long volume) => (volume + unit - 1) / unit;
        }

        private static int DigitPressed(Keyboard keys)
        {
            if (keys == null) return -1;
            for (int i = 0; i < 9; i++) if (keys[Key.Digit1 + i].wasPressedThisFrame) return i;
            if (keys.digit0Key.wasPressedThisFrame) return 9;
            return -1;
        }

        /// <summary>The local player is swimming (shown to the crew as the swim animation).</summary>
        public bool Swimming => player && player.IsSwimming;

        /// <summary>Seconds E must be held at the intake: quick for a few m³, under 1.6 s for a full backpack.</summary>
        public float UnloadSeconds => .35f + 1.2f * Mathf.Clamp01(Inventory.Capacity > 0 ? (float)Inventory.Amount / Inventory.Capacity : 0);

        private void HoldToUnload()
        {
            if (!player.InteractHeld) { ResetUnload(); return; }
            if (unloadDone) return;
            if (Inventory.Amount == 0)
            {
                if (player.InteractPressed)
                {
                    SoundBoard.Play(SoundId.UnloadEmpty);
                    Notify(UI.Localization.Text("unload.nothing"));
                }
                unloadDone = true;
                return;
            }
            unloadHeld += Time.deltaTime;
            UnloadProgress = Mathf.Clamp01(unloadHeld / UnloadSeconds);
            if (UnloadProgress < 1) return;
            unloadDone = true;
            SoundBoard.Play(SoundId.UnloadDone);
            if (feedback) feedback.Tools.AwaitSale();
            if (Crew.IsGuest) { Crew.Request("unload", 0); Notify(UI.Localization.Text("unload.sent")); }
            else Notify(UnloadAt(Inventory));
            Crew.ShowGesture(Characters.Gesture.Deliver);
        }

        /// <summary>Hold of the interact key at a vehicle with an open hold, 0 … 1 (ring in the HUD).</summary>
        public float StowProgress { get; private set; }
        private float stowHeld;
        private bool stowDone, stowWas, stowArmed;
        private int stowFrame = -1;

        /// <summary>The vehicle whose hold the local player can reach by hand now (riding it or next to it), or null.</summary>
        public global::PlanetHarvest.Vehicles.VehicleKind? HoldInReach =>
            Location == Station.CrewLocation.Planet && Vehicles ? Vehicles.HoldInReach(RiderId, transform.position) : null;

        /// <summary>
        /// Moves material between the backpack and the open hold in reach: one material or everything
        /// (<see cref="MaterialId.None"/>). Solo and host move at once, a guest asks the host.
        /// </summary>
        public void MoveHold(MaterialId material, bool stow)
        {
            if (!(HoldInReach is { } kind)) return;
            if (Crew.IsGuest)
            {
                Crew.Request(stow ? "vehicle_stow" : "vehicle_take", (int)kind, new Vector3Int((int)material, 0, 0));
                SoundBoard.Play(stow ? SoundId.StoreIn : SoundId.StoreOut);
                return;
            }
            long moved = Vehicles.MoveHold(kind, RiderId, Inventory, transform.position, material, stow, out string result);
            HeardAnswer(moved > 0, stow ? SoundId.StoreIn : SoundId.StoreOut);
            Notify(UI.Localization.Format(result, moved / HarvestInventory.CubicMetre));
        }

        /// <summary>
        /// The interact key at a vehicle with an open hold: a short press uses the vehicle (true on release), holding it
        /// stows the whole backpack once.
        /// </summary>
        private bool TapOrStow()
        {
            // A press only counts when it began here: one that is still down from something else (getting off the excavator
            // next to the hauler) or was begun before a menu took the keys is neither a tap nor a hold.
            if (Time.frameCount - stowFrame > 1) ResetStow();
            stowFrame = Time.frameCount;
            if (player.InteractPressed) stowArmed = true;
            bool held = player.InteractHeld && stowArmed, tapped = false;
            if (held && !stowDone)
            {
                stowHeld += Time.deltaTime;
                StowProgress = Mathf.Clamp01((stowHeld - global::PlanetHarvest.Vehicles.HoldAccess.TapSeconds) /
                    (global::PlanetHarvest.Vehicles.HoldAccess.HoldSeconds - global::PlanetHarvest.Vehicles.HoldAccess.TapSeconds));
                if (stowHeld >= global::PlanetHarvest.Vehicles.HoldAccess.HoldSeconds)
                {
                    stowDone = true;
                    StowProgress = 0;
                    MoveHold(MaterialId.None, true);
                    Crew.ShowGesture(Characters.Gesture.Deliver);
                }
            }
            else if (!held)
            {
                tapped = stowWas && !stowDone;
                ResetStow();
            }
            stowWas = held;
            return tapped;
        }

        private void ResetStow()
        {
            stowHeld = 0;
            StowProgress = 0;
            stowDone = stowWas = stowArmed = false;
        }

        private void ResetUnload()
        {
            if (unloadHeld > 0 && !unloadDone) SoundBoard.Play(SoundId.HoldCancel);
            unloadHeld = 0;
            UnloadProgress = 0;
            unloadDone = false;
        }

        /// <summary>Holding E at the firing console: the lever goes down once, then the key must be released.</summary>
        private void HoldToFire()
        {
            if (!player.InteractHeld)
            {
                ResetFire();
                return;
            }
            if (fireDone) return;
            if (Elevator.PlatformAlarm || Elevator.Freight.CheckFire() != Progression.FireCheck.Ready)
            {
                // Not ready: one press says why, no bar fills.
                if (player.InteractPressed) RequestFire();
                fireDone = true;
                return;
            }
            if (fireHeld <= 0) SoundBoard.Play(SoundId.FireLever);
            fireHeld += Time.deltaTime;
            FireProgress = Mathf.Clamp01(fireHeld / FireHoldSeconds);
            if (FireProgress < 1) return;
            fireDone = true;
            FireProgress = 0;
            RequestFire();
            Crew.ShowGesture(Characters.Gesture.Interact);
        }

        private void ResetFire()
        {
            if (fireHeld > 0 && !fireDone) SoundBoard.Play(SoundId.HoldCancel);
            fireHeld = 0;
            FireProgress = 0;
            fireDone = false;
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
            hostUplink.Reset();
            (target == Station.CrewLocation.Station ? Hub.Pad : BasePad).Flash();
            LastTeleport = Time.unscaledTime;
            Notify(UI.Localization.Text(target == Station.CrewLocation.Station ? "msg.welcomeStation" : "msg.backOnPlanet"));
        }

        /// <summary>Far plane of the camera on the ground, noted before the first visit aboard.</summary>
        private float groundFarClip;

        /// <summary>Places the player in a location at a world pose and switches gravity and haze.</summary>
        public void Place(Station.CrewLocation target, Vector3 world, Quaternion rotation)
        {
            Location = target;
            bool aboard = target == Station.CrewLocation.Station;
            // Streamed worlds: ground, meshes and colliders exist before the player lands there (teleport, load).
            if (!aboard && planet) planet.EnsureLoadedAround(world, 40);
            player.Teleport(world, rotation, aboard ? Hub.Gravity : null);
            // 900 m up the far limb of the planet lies beyond the far plane of the ground camera (#497).
            if (view)
            {
                if (groundFarClip <= 0) groundFarClip = view.farClipPlane;
                view.farClipPlane = aboard ? Mathf.Max(groundFarClip, Station.SpaceStationHub.FarClip) : groundFarClip;
            }
            // Space has no haze: the planet stays crisp in the windows, and the sky around it is black with stars.
            PlanetAtmosphere.SetHazeThinning(aboard ? .2f : 1);
            PlanetAtmosphere.SetSpace(aboard ? 1 : 0);
        }

        /// <summary>Restores a saved pose in save convention (station-local aboard the station).</summary>
        public void PlaceSaved(Station.CrewLocation target, Vector3 position, Quaternion rotation)
        {
            if (target == Station.CrewLocation.Station) Place(target, Hub.ToWorld(position), Hub.ToWorld(rotation));
            else Place(target, position, rotation);
            hostUplink.Reset();
        }

        // ------------------------------------------------------------------ backpack uplink (Plan 3.2)

        /// <summary>HUD state of this machine's backpack uplink (a guest reads it from the replicated pack and containers).</summary>
        public Progression.UplinkStatus UplinkStatus { get; private set; }
        /// <summary>Bought uplink stage of the local player (0 = none).</summary>
        public int UplinkLevel => Equipment ? Equipment.Upgrades.Skills.UplinkLevel : 0;
        /// <summary>Uplink rate of the local player's stage in m³/s.</summary>
        public float UplinkRate => Progression.PackUplink.RateCubicMetresPerSecond(UplinkLevel);
        /// <summary>While <see cref="UplinkStatus"/> is Backlog: the first material whose container is full, else None.</summary>
        public MaterialId UplinkBlocked { get; private set; }

        /// <summary>Drops the collected uplink time of both packs (load, join, crew change). Holds no material.</summary>
        internal void ResetUplinks()
        {
            hostUplink.Reset();
            if (Crew) Crew.ResetMemberUplinks();
        }

        /// <summary>
        /// One frame of both uplinks (host and solo; also with a menu open or riding, never off the planet, dt 0 while
        /// paused). The guest machine only reads its status: the host moves the guest's pack with the same rule.
        /// </summary>
        private void StepUplinks()
        {
            if (Elevator == null || Equipment == null) return;
            var freight = Elevator.Freight;
            int level = Equipment.Upgrades.Skills.UplinkLevel;
            bool onPlanet = Location == Station.CrewLocation.Planet;
            if (Crew != null && Crew.IsGuest)
            {
                UplinkStatus = level <= 0 ? Progression.UplinkStatus.Off : !onPlanet ? Progression.UplinkStatus.Paused
                    : Progression.PackUplink.Status(Inventory, freight, level);
            }
            else
            {
                float dt = Time.deltaTime;
                UplinkStatus = hostUplink.Tick(dt, onPlanet, level, Inventory, freight);
                // Every guest's pack with its own stage (Plan 3.2); the host tells each one.
                if (Crew != null) Crew.StepUplinks(dt, freight);
            }
            // The cannon takes every program material (stage container or sale): nothing blocks the uplink any more.
            UplinkBlocked = MaterialId.None;
        }

        /// <summary>
        /// Host and solo: starts the finale once when 99 % of the minable planet is gone (ENTSCHEIDUNGEN.md #104) and the
        /// elevator rests on the heart (#200).
        /// A guest never decides; it plays the cutscene when the host's "finale" packet arrives.
        /// </summary>
        private void CheckEnding()
        {
            if (FinaleDone || Finale == null || Finale.Playing || Time.time < nextEndingCheck || Elevator == null) return;
            if (Crew != null && Crew.IsGuest) return;
            nextEndingCheck = Time.time + 1;
            if (Progression.ExpeditionEnding.CanStart(MeasureProgress(Inventory.Amount), Elevator.OnHeart)) StartFinale();
        }

        /// <summary>Enough is mined for the finale, but the elevator does not rest on the heart yet (HUD, scanner).</summary>
        public bool FinaleWaitsForElevator => !FinaleDone && Elevator && planet.Earth != null &&
            Progression.ExpeditionEnding.WaitsForElevator(MinedFraction, Elevator.OnHeart);

        /// <summary>Host/solo: the heart is collected. Marks the expedition as finished, tells the guest, plays the cutscene.</summary>
        public void StartFinale()
        {
            if (Finale == null || Finale.Playing || (Crew != null && Crew.IsGuest)) return;
            FinaleDone = true;
            Planner.Cancel();
            // Plan §8 F1: the fleet stops and every buffer is settled once before the cutscene.
            FinaleSettlement.Run(this);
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
        private int loadedFrame = -1;

        /// <summary>Loading or joining: a finished expedition shows the empty heart chamber, the cutscene does not replay.</summary>
        public void RestoreFinale(bool done)
        {
            // Called for every full state (load, join, back to solo): quota watchers reseed instead of commenting the jump.
            WorldLoads++;
            loadedFrame = Time.frameCount;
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
            {
                SoundBoard.Play(SoundId.UiDenied);
                return Say(UI.Localization.Text("finale.scannerLocked"));
            }
            SoundBoard.Play(SoundId.ScanPing);
            if (feedback) feedback.Tools.AwaitScan();
            // Only the elevator is missing and nothing stops it any more: it waits for the button (#255).
            if (FinaleWaitsForElevator && Elevator.LowerStatus(out _) == Logistics.LowerCheck.Ready)
                return Say(UI.Localization.Text("scanner.platformReady"));
            // Only the elevator is missing: point at the rock that stops its platform, not at any crumb.
            if (FinaleWaitsForElevator && Elevator.RockUnderPlatform() is Vector3 rock)
            {
                residueSearch.Cancel();
                Vector3 mark = PlaceScanPing(0, Vector3Int.FloorToInt(planet.transform.InverseTransformPoint(rock - Elevator.transform.up * .3f)));
                scanPingCount = 1;
                scanPingUntil = Time.time + 6;
                ScanFound = true;
                return Say(UI.Localization.Format("scanner.platform", Vector3.Distance(mark, view.transform.position)));
            }
            Vector3Int origin = Vector3Int.FloorToInt(planet.transform.InverseTransformPoint(view.transform.position));
            int searchRadius = Progression.ResidueScanner.SearchRadius(Elevator.Freight, MinedFraction, planet.Data.Radius);
            int level = Equipment.Tools.ScannerLevel;
            var filter = level >= Progression.ResidueScanner.FilterLevel ? ScannerFilter : MaterialId.None;
            bool marks = level >= Progression.ResidueScanner.MarkerLevel;
            if (filter != MaterialId.None || marks)
            {
                // Stage 1 filter and stage 3 marks: the search runs in slices over the next frames (StepResidueSearch)
                // and reports when it is done; a new scan restarts it.
                residueSearch.Begin(origin, searchRadius, filter, marks ? Progression.ResidueSearch.MaxMarkers : 1, marks);
                scanPingCount = 0;
                return Say(filter == MaterialId.None ? UI.Localization.Text("scanner.searching")
                    : UI.Localization.Format("scanner.searchingFor", filter.Name()));
            }
            residueSearch.Cancel();
            scanPingCount = 0;
            if (foundation == null) foundation = IsKept;
            if (!Progression.ResidueScanner.TryFindNearest(planet.Data, origin, searchRadius, out var cell, out var material, foundation))
                return Say(UI.Localization.Text("scanner.none"));
            Vector3 world = PlaceScanPing(0, cell);
            scanPingCount = 1;
            scanPingUntil = Time.time + 6;
            ScanFound = true;
            string found = UI.Localization.Format("scanner.found", material.Name(), Vector3.Distance(world, view.transform.position));
            return Say(found + LayerReport(cell));
        }

        /// <summary>Scanner stage 2: layer, hardness and depth of a find (empty below stage 2 or without strata).</summary>
        private string LayerReport(Vector3Int cell)
        {
            if (Equipment.Tools.ScannerLevel < Progression.ResidueScanner.LayerReportLevel || planet.Strata == null) return string.Empty;
            var layer = planet.Strata.At(cell);
            return "  ·  " + UI.Localization.Format("scanner.layer", UI.Localization.Text("stratum." + (int)layer),
                StrataMap.Hardness(layer), Mathf.Max(0, planet.Earth != null ? planet.Earth.Depth((Vector3)cell + Vector3.one * .5f) : 0));
        }

        /// <summary>Puts world mark <paramref name="index"/> on a cell (created once, no collider) and returns its position.</summary>
        private Vector3 PlaceScanPing(int index, Vector3Int cell)
        {
            Vector3 world = planet.transform.TransformPoint((Vector3)cell + Vector3.one * .5f);
            if (!scanPings[index])
            {
                var ping = GameObject.CreatePrimitive(PrimitiveType.Sphere).transform;
                ping.name = "Restscanner-Markierung";
                Destroy(ping.GetComponent<Collider>());
                ping.localScale = Vector3.one * .6f;
                scanPings[index] = ping;
            }
            scanPings[index].position = world;
            return world;
        }

        /// <summary>
        /// Advances a running filtered or multi-mark scan for at most <see cref="ScanSliceMs"/> of this frame (allocation-free)
        /// and shows the result once it is done.
        /// </summary>
        private void StepResidueSearch()
        {
            if (!residueSearch.Running || planet == null) return;
            long limit = System.Diagnostics.Stopwatch.GetTimestamp() +
                (long)(ScanSliceMs * System.Diagnostics.Stopwatch.Frequency / 1000);
            if (foundation == null) foundation = IsKept;
            var source = new Progression.VoxelOreSource(planet.Data, foundation);
            while (residueSearch.Step(source, ScanSliceCells) && System.Diagnostics.Stopwatch.GetTimestamp() < limit) { }
            if (!residueSearch.Running) ShowResidues();
        }

        /// <summary>Marks the finds of a finished residue search and reports them (stage 3: remaining amount of each).</summary>
        private void ShowResidues()
        {
            int count = residueSearch.Count;
            ScanFound = count > 0;
            scanPingCount = 0;
            if (count == 0)
            {
                var filter = residueSearch.Filter;
                Notify(filter == MaterialId.None ? UI.Localization.Text("scanner.none")
                    : UI.Localization.Format("scanner.noneFor", filter.Name(), residueSearch.Searched));
                return;
            }
            string list = string.Empty;
            for (int i = 0; i < count; i++)
            {
                Vector3 world = PlaceScanPing(i, residueSearch.Cell(i));
                float distance = Vector3.Distance(world, view.transform.position);
                string entry;
                if (residueSearch.CountsRest)
                {
                    int rest = residueSearch.Rest(i);
                    string amount = rest >= Progression.ResidueSearch.RestCap ? rest + "+" : rest.ToString();
                    entry = UI.Localization.Format("scanner.mark", residueSearch.Material(i).Name(), distance, amount);
                }
                else entry = UI.Localization.Format("scanner.found", residueSearch.Material(i).Name(), distance);
                list = i == 0 ? entry : list + "  |  " + entry;
            }
            scanPingCount = count;
            scanPingUntil = Time.time + (count > 1 ? 10 : 6);
            string message = residueSearch.CountsRest ? UI.Localization.Format("scanner.marks", list) : list;
            Notify(message + LayerReport(residueSearch.Cell(0)));
            if (Equipment) Equipment.ShowScanner(true, true);
        }

        private string Say(string message)
        {
            Notify(message);
            return message;
        }

        // ------------------------------------------------------------------ build sites and workshop grant (save v18)

        /// <summary>Creates build site 0 at the elevator foot (planet-local origin, elevator forward); false without both.</summary>
        public bool ResetSites() => Sites != null && Elevator != null && Sites.Reset(Elevator.FootLocal, Elevator.ForwardLocal);

        /// <summary>Applies validated saved or replicated sites; none (saves before v18) = site 0 at the elevator.</summary>
        internal void RestoreSites(Planets.Placement.BuildSiteSnapshot[] saved) => RestoreSites(saved, 0);

        /// <summary>Sites with the saved id counter (<c>nextSite</c>; 0 = highest id + 1), so removed site ids are never reused.</summary>
        internal void RestoreSites(Planets.Placement.BuildSiteSnapshot[] saved, int nextId)
        {
            if (Sites == null) return;
            if (saved == null || saved.Length == 0) ResetSites();
            else Sites.Restore(saved, nextId);
        }

        /// <summary>Loading, joining or a host update: whether the workshop grant was paid.</summary>
        internal void RestoreWorkshopGrant(bool paid) => WorkshopGrant = paid;

        /// <summary>
        /// Host and solo: once <see cref="ExpeditionSnapshot.WorkshopGrantContracts"/> contracts are fulfilled, the
        /// workshop grant is paid exactly once (Plan 4.1) and both crew members are told. A guest never decides; it gets
        /// the flag with the host's state.
        /// </summary>
        private void CheckWorkshopGrant()
        {
            if (WorkshopGrant || Elevator == null || Crew == null || Crew.IsGuest) return;
            if (Elevator.Freight.CompletedContracts < ExpeditionSnapshot.WorkshopGrantContracts) return;
            WorkshopGrant = true;
            Elevator.Freight.Refund(ExpeditionSnapshot.WorkshopGrantCredits);
            Notify(UI.Localization.Format("workshop.grant", ExpeditionSnapshot.WorkshopGrantCredits));
            Crew.NoticeGuests("workshop.grant", ExpeditionSnapshot.WorkshopGrantCredits);
        }

        // ------------------------------------------------------------------ removal with load (Plan 3.4)

        /// <summary>
        /// The one rule of every removal with load (host and solo, Plan 3.4). When <paramref name="content"/> (volume per
        /// <see cref="MaterialId"/>) fits <paramref name="pack"/> completely, or a salvage capsule can be dropped at
        /// <paramref name="localDrop"/> (planet-local), <paramref name="remove"/> moves the object's whole content into a
        /// catch container and removes the object (returning false, it must change nothing). The content then goes into
        /// the pack as far as it fits, the rest into a capsule at <paramref name="localDrop"/>. Every cubic metre changes
        /// its container once and stays booked. <see cref="RemovalOutcome.NoRoom"/>: neither pack nor capsule, nothing
        /// removed ("capsule.full").
        /// </summary>
        public RemovalOutcome RemoveWithLoad(long[] content, Vector3 localDrop, HarvestInventory pack,
            System.Func<HarvestInventory, bool> remove, out long toPack, out long toCapsule)
        {
            toPack = toCapsule = 0;
            if (remove == null || (Crew != null && Crew.IsGuest)) return RemovalOutcome.Refused;
            // A leftover of an earlier removal (never expected) is booked into a capsule before anything new arrives.
            if (catcher.Amount > 0 && Capsules.Drop(localDrop, catcher) < 0) return RemovalOutcome.NoRoom;
            if (!PackTakes(content, pack) && !Capsules.CanDrop(localDrop)) return RemovalOutcome.NoRoom;
            if (!remove(catcher)) return RemovalOutcome.Refused;
            if (pack != null)
                for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
                    if (catcher.AmountOf((MaterialId)m) > 0) toPack += catcher.TransferTo(pack, (MaterialId)m);
            toCapsule = catcher.Amount;
            if (toCapsule > 0 && Capsules.Drop(localDrop, catcher) < 0)
                Debug.LogError("Salvage capsule could not be dropped; the load stays in the catch container until the next removal.");
            return RemovalOutcome.Removed;
        }

        /// <summary>
        /// True when the whole <paramref name="content"/> (per <see cref="MaterialId"/>) fits <paramref name="pack"/>: bulk
        /// within its free base part, everything within base part and ore compartment (same limits as a full transfer).
        /// </summary>
        public static bool PackTakes(long[] content, HarvestInventory pack)
        {
            long total = 0, bulk = 0;
            if (content != null)
                for (int m = 1; m < content.Length && m < HarvestInventory.MaterialSlots; m++)
                {
                    if (content[m] <= 0) continue;
                    total += content[m];
                    if (HarvestInventory.IsBulk((MaterialId)m)) bulk += content[m];
                }
            if (total == 0) return true;
            return pack != null && !pack.InTransit && pack.Capacity - pack.BulkAmount >= bulk && pack.FreeForOre >= total;
        }

        /// <summary>Content of an inventory per material (reused buffer).</summary>
        private long[] LoadOf(HarvestInventory source)
        {
            System.Array.Clear(load, 0, load.Length);
            if (source != null)
                for (int m = 1; m < load.Length; m++) load[m] = source.AmountOf((MaterialId)m);
            return load;
        }

        /// <summary>
        /// What removing node <paramref name="node"/> of a chain spills (reused buffer): the hopper for node 0, else the
        /// packets of the segment the mast sends (the last mast: the segment it receives), a junction mast also its loop.
        /// </summary>
        private long[] LoadOf(BeamLine line, int node)
        {
            System.Array.Clear(load, 0, load.Length);
            Beams.AddLoadOf(line, node, load);
            return load;
        }

        /// <summary>Tells crew member <paramref name="owner"/> how a removal with load went. True when it was removed.</summary>
        private bool ReportRemoval(RemovalOutcome outcome, int owner, long toPack, long toCapsule, string emptyKey, string loadKey,
            string refused)
        {
            switch (outcome)
            {
                case RemovalOutcome.NoRoom:
                    NoticeTo(owner, "capsule.full");
                    return false;
                case RemovalOutcome.Refused:
                    if (!string.IsNullOrEmpty(refused)) SayTo(owner, refused);
                    else NoticeTo(owner, "place.blocked");
                    return false;
                default:
                    if (toPack + toCapsule == 0) NoticeTo(owner, emptyKey);
                    else NoticeTo(owner, loadKey, Cubic(toPack) + "|" + Cubic(toCapsule));
                    return true;
            }
        }

        // ------------------------------------------------------------------ robots: one entry per action for every type

        private Machines.MiningRobotFleet AddFleet(string name, Machines.RobotSpec spec)
        {
            var fleet = new GameObject(name).AddComponent<Machines.MiningRobotFleet>();
            fleet.transform.SetParent(planet.transform.parent, false);
            fleet.Initialize(spec, planet, Zones, RobotZones, Elevator.Freight, Beams, Excavations, IsKept, NearBase, Placement,
                Elevator.Models);
            var footprint = Placement.Catalog.Footprint(spec.Placeable);
            fleet.HeightRule = result =>
            {
                string reason = HeightProblem(result, footprint, out object argument);
                return reason == null ? result : result.Reject(reason, argument);
            };
            return fleet;
        }

        /// <summary>The fleet of a robot type; null for an unknown number (network).</summary>
        public Machines.MiningRobotFleet FleetOf(RobotFleet fleet) => fleet switch
        {
            RobotFleet.Precision => Precision,
            RobotFleet.Sweeper => Sweepers,
            RobotFleet.Giant => Fleet,
            _ => null
        };

        private bool TryFleet(RobotFleet type, int index, out Machines.MiningRobotFleet fleet)
        {
            fleet = FleetOf(type);
            return fleet && (uint)index < (uint)fleet.Count;
        }

        /// <summary>Robots of a type standing now.</summary>
        public int RobotCount(RobotFleet fleet) => FleetOf(fleet) is Machines.MiningRobotFleet f && f ? f.Count : 0;

        /// <summary>World place of the body of robot <paramref name="index"/> of a type (reach checks of guest intents).</summary>
        public bool TryRobotStand(RobotFleet fleet, int index, out Vector3 world)
        {
            bool found = TryFleet(fleet, index, out var f);
            world = found ? f.Body(index).position : default;
            return found;
        }

        /// <summary>
        /// Places a robot of a type at an aimed point with its zone, depth and filter (host and solo;
        /// <paramref name="viewer"/> is the eye for the reach). It starts digging at once.
        /// </summary>
        public bool PlaceRobot(RobotFleet fleet, in Machines.RobotOrder order, Vector3 worldTarget, float yaw, Vector3 worldNormal,
            Vector3 viewer, int owner)
        {
            var f = FleetOf(fleet);
            if (!f) { NoticeTo(owner, "place.blocked"); return false; }
            if (!f.TryPlace(in order, worldTarget, out string reason, yaw, worldNormal, viewer, BuildReach)) { SayTo(owner, reason); return false; }
            ClearPlants(worldTarget, fleet == RobotFleet.Giant ? 5 : MastClearing);
            NoticeTo(owner, fleet == RobotFleet.Giant ? "giant.placed" : fleet == RobotFleet.Sweeper ? "sweeper.placed" : "build.robotPlaced");
            return true;
        }

        /// <summary>Local player: places a robot of a type (a guest asks the host with the previewed pose and zone).</summary>
        public bool PlaceRobot(RobotFleet fleet, in Machines.RobotOrder order, Vector3 worldTarget, float yaw, Vector3 worldNormal)
        {
            if (Crew.IsGuest)
            {
                Crew.RequestRobotPlacement("robot_place", fleet, 0, in order, worldTarget, yaw, worldNormal);
                return true;
            }
            return PlaceRobot(fleet, in order, worldTarget, yaw, worldNormal, view.transform.position, RiderId);
        }

        /// <summary>
        /// Height limit (rule 7) of a valid device placement (robot, hopper, mast …) at its evaluated pose: the footprint box
        /// up to its body height may not reach above <see cref="EarthElevator.TopRadiusAt"/>. Returns <c>place.tooHigh</c>
        /// (argument = metres over) or null; null as well when the limit is unknown or the placement is already refused.
        /// </summary>
        internal string HeightProblem(in Planets.Placement.PlacementResult result, Planets.Placement.PlacementFootprint footprint,
            out object argument)
        {
            argument = null;
            if (!result.Valid || !Elevator || footprint == null) return null;
            var frame = planet.transform;
            Vector3 centre = frame.InverseTransformPoint(result.Pose.position);
            Quaternion rotation = Quaternion.Inverse(frame.rotation) * result.Pose.rotation;
            Vector2 half = footprint.Size * .5f;
            return global::PlanetHarvest.Construction.ModuleRules.TooHigh(centre, rotation, new Vector3(-half.x, 0, -half.y),
                new Vector3(half.x, footprint.BodyHeight, half.y), Elevator.TopRadiusAt(centre), out argument);
        }

        /// <summary>New rules of a sorter (host and solo, #238); the ledger checks them.</summary>
        public bool ConfigureSorter(int id, int[] config, int owner)
        {
            if (!Buildings || !Buildings.Ledger.SetConfig(id, config)) { NoticeTo(owner, "place.invalid"); return false; }
            NoticeTo(owner, "sorter.changed");
            return true;
        }

        /// <summary>What the local guest asked the host for a moment ago, one device at a time (<see cref="ShownConfig"/>).</summary>
        private readonly PlanetHarvest.Buildings.AskedRules askedRules = new PlanetHarvest.Buildings.AskedRules();

        /// <summary>
        /// The rules of a device as the local player sees and changes them. A guest sends the whole rule set with every
        /// click and learns the result only with the host's next state: until then the device shows what was asked for, so
        /// a second quick click builds on the first and the window follows the click at once. Solo and host: the ledger.
        /// </summary>
        public int[] ShownConfig(int id)
        {
            var known = Buildings ? Buildings.Ledger.Find(id)?.Config : null;
            return Crew && Crew.IsGuest ? askedRules.Over(id, known, Time.unscaledTime) : known;
        }

        /// <summary>Guest: the host said no to a rule change, the device shows the known rules again.</summary>
        internal void RulesRefused() => askedRules.Forget();

        /// <summary>Local player: new rules of a sorter (a guest asks the host).</summary>
        public bool ConfigureSorter(int id, int[] config)
        {
            if (Crew.IsGuest) { askedRules.Ask(id, config, Time.unscaledTime); Crew.RequestSorterConfig(id, config); return true; }
            return ConfigureSorter(id, config, RiderId);
        }

        /// <summary>New rules of a store (#297) or merger (#299), host and solo; the ledger checks them.</summary>
        public bool ConfigureStorage(int id, int[] config, int owner)
        {
            var store = Buildings ? Buildings.Ledger.Find(id) : null;
            if (store == null || (!PlanetHarvest.Buildings.StorageRules.IsStore(store.Kind) && store.Kind != PlanetHarvest.Buildings.BuildingKind.Merger &&
                                  store.Kind != PlanetHarvest.Buildings.BuildingKind.CargoDock && store.Kind != PlanetHarvest.Buildings.BuildingKind.CollectorStation) ||
                !Buildings.Ledger.SetConfig(id, config))
            {
                NoticeTo(owner, "place.invalid");
                return false;
            }
            return true;
        }

        /// <summary>Local player: new rules of a store or merger (a guest asks the host).</summary>
        public bool ConfigureStorage(int id, int[] config)
        {
            if (Crew.IsGuest) { askedRules.Ask(id, config, Time.unscaledTime); Crew.RequestBuildingConfig(id, config); return true; }
            return ConfigureStorage(id, config, RiderId);
        }

        /// <summary>New settings of a drone sender (host and solo, #240): receiver, materials, start rule, on/off.</summary>
        public bool ConfigureCourier(int id, int[] config, int owner)
        {
            if (!Buildings) { NoticeTo(owner, "place.invalid"); return false; }
            int target = PlanetHarvest.Buildings.CourierRules.Target(config);
            // A route back into the sender's own feed would fly the same material for ever.
            if (target != PlanetHarvest.Buildings.CourierRules.Target(Buildings.Ledger.Find(id)?.Config) && Beams.RouteMakesCircle(id, target))
            {
                NoticeTo(owner, "courier.circle");
                return false;
            }
            if (!Buildings.Ledger.SetConfig(id, config)) { NoticeTo(owner, "place.invalid"); return false; }
            if (target != 0 && Buildings.Ledger.Find(target)?.Kind != PlanetHarvest.Buildings.BuildingKind.DroneReceiver)
            {
                NoticeTo(owner, "courier.noReceiver");
                return true;
            }
            NoticeTo(owner, "courier.changed");
            return true;
        }

        /// <summary>Local player: new settings of a drone sender (a guest asks the host).</summary>
        public bool ConfigureCourier(int id, int[] config)
        {
            if (Crew.IsGuest) { askedRules.Ask(id, config, Time.unscaledTime); Crew.RequestCourierConfig(id, config); return true; }
            return ConfigureCourier(id, config, RiderId);
        }

        /// <summary>E on a robot box (host and solo, #237): its content goes into <paramref name="pack"/> as far as it fits.</summary>
        public bool TakeFromBox(RobotFleet fleet, int index, HarvestInventory pack, int owner)
        {
            if (!TryFleet(fleet, index, out var f)) { NoticeTo(owner, "place.blocked"); return false; }
            SayTo(owner, f.UseBox(index, pack));
            return true;
        }

        /// <summary>Local player: E on a robot box (a guest asks the host).</summary>
        public bool TakeFromBox(RobotFleet fleet, int index)
        {
            if (Crew.IsGuest) { Crew.RequestRobot("box_take", fleet, index); return true; }
            return TakeFromBox(fleet, index, Inventory, RiderId);
        }

        /// <summary>Moves a robot's box to a ground point (host and solo); linked chains stay linked.</summary>
        public bool MoveBox(RobotFleet fleet, int index, Vector3 world, int owner)
        {
            if (!TryFleet(fleet, index, out var f)) { NoticeTo(owner, "place.blocked"); return false; }
            if (!f.TryMoveBox(index, world, out string reason))
            {
                NoticeTo(owner, reason, reason == "box.tooFar" ? Machines.RobotBox.MaxDistance.ToString("0") : null);
                return false;
            }
            NoticeTo(owner, "box.moved");
            return true;
        }

        /// <summary>Local player: moves a robot's box (a guest asks the host).</summary>
        public bool MoveBox(RobotFleet fleet, int index, Vector3 world)
        {
            if (Crew.IsGuest) { Crew.RequestBoxMove(fleet, index, world); return true; }
            return MoveBox(fleet, index, world, RiderId);
        }

        /// <summary>Type and index of the robot whose box a collider belongs to.</summary>
        internal bool BoxOf(Collider collider, out RobotFleet fleet, out int robot)
        {
            for (fleet = RobotFleet.Precision; fleet <= RobotFleet.Giant; fleet++)
            {
                var f = FleetOf(fleet);
                robot = f ? f.BoxIndexOf(collider) : -1;
                if (robot >= 0) return true;
            }
            fleet = RobotFleet.Precision;
            robot = -1;
            return false;
        }

        /// <summary>
        /// Dismantles robot <paramref name="index"/> of a type with its load (host and solo, Plan 3.4): full refund, the
        /// hopper into <paramref name="pack"/>, the rest into a salvage capsule at its body. Crew member
        /// <paramref name="owner"/> (0 host or solo, 1 guest) gets the result.
        /// </summary>
        public bool RemoveRobot(RobotFleet fleet, int index, HarvestInventory pack, int owner)
        {
            if (!TryFleet(fleet, index, out var f)) { NoticeTo(owner, "place.blocked"); return false; }
            removingFleet = f;
            removingRobot = index;
            Vector3 drop = planet.transform.InverseTransformPoint(f.Body(index).position);
            var outcome = RemoveWithLoad(LoadOf(f.Robot(index).Hopper), drop, pack, fleetRemover, out long toPack, out long toCapsule);
            removingFleet = null;
            return ReportRemoval(outcome, owner, toPack, toCapsule, f.Spec.RemovedKey, "build.robotRemovedLoad", null);
        }

        /// <summary>Local player: dismantles a robot of a type (a guest asks the host).</summary>
        public bool RemoveRobot(RobotFleet fleet, int index)
        {
            if (Crew.IsGuest) { Crew.RequestRobot("robot_remove", fleet, index); return true; }
            return RemoveRobot(fleet, index, Inventory, RiderId);
        }

        /// <summary>New zone size (grid fields), depth and filter of a robot where it stands (host and solo, at any time).</summary>
        public bool ConfigureRobot(RobotFleet fleet, int index, int side, int depth, int filter, int owner)
        {
            if (!TryFleet(fleet, index, out var f)) { NoticeTo(owner, "place.blocked"); return false; }
            if (!f.Configure(index, side, depth, filter, out string reason)) { SayTo(owner, reason); return false; }
            NoticeTo(owner, "robot.configured");
            return true;
        }

        /// <summary>Local player: new zone size, depth and filter of a robot (a guest asks the host).</summary>
        public bool ConfigureRobot(RobotFleet fleet, int index, int side, int depth, int filter)
        {
            if (Crew.IsGuest) { Crew.RequestRobotConfig(fleet, index, side, depth, filter); return true; }
            return ConfigureRobot(fleet, index, side, depth, filter, RiderId);
        }

        /// <summary>Recall (host and solo): ends the order of a robot and frees its zone; it waits where it stands.</summary>
        public bool RecallRobot(RobotFleet fleet, int index, int owner)
        {
            bool done = TryFleet(fleet, index, out var f) && f.Recall(index);
            NoticeTo(owner, done ? "robot.recalled" : "robot.recallNone");
            return done;
        }

        /// <summary>Local player: recalls a robot (a guest asks the host).</summary>
        public bool RecallRobot(RobotFleet fleet, int index)
        {
            if (Crew.IsGuest) { Crew.RequestRobot("robot_recall", fleet, index); return true; }
            return RecallRobot(fleet, index, RiderId);
        }

        /// <summary>Moves a robot with its load to a new checked pose and zone (host and solo, free of charge).</summary>
        public bool MoveRobot(RobotFleet fleet, int index, in Machines.RobotOrder order, Vector3 worldTarget, float yaw,
            Vector3 worldNormal, Vector3 viewer, int owner)
        {
            if (!TryFleet(fleet, index, out var f)) { NoticeTo(owner, "place.blocked"); return false; }
            if (!f.TryMove(index, in order, worldTarget, out string reason, yaw, worldNormal, viewer, BuildReach))
            {
                SayTo(owner, reason);
                return false;
            }
            ClearPlants(worldTarget, fleet == RobotFleet.Giant ? 5 : MastClearing);
            NoticeTo(owner, "build.moved");
            return true;
        }

        /// <summary>Local player: moves a robot (a guest asks the host with the previewed pose and zone).</summary>
        public bool MoveRobot(RobotFleet fleet, int index, in Machines.RobotOrder order, Vector3 worldTarget, float yaw, Vector3 worldNormal)
        {
            if (Crew.IsGuest)
            {
                Crew.RequestRobotPlacement("robot_move", fleet, index, in order, worldTarget, yaw, worldNormal);
                return true;
            }
            return MoveRobot(fleet, index, in order, worldTarget, yaw, worldNormal, view.transform.position, RiderId);
        }

        // ------------------------------------------------------------------ building messages and helpers

        /// <summary>
        /// A notice for one crew member with up to three arguments: shown here (formatted) for the local player, sent to
        /// the guest otherwise (arguments joined by '|').
        /// </summary>
        internal void Report(int owner, string key, object a = null, object b = null, object c = null)
        {
            if (string.IsNullOrEmpty(key)) return;
            if (owner == RiderId)
            {
                Notify(a == null ? UI.Localization.Text(key)
                    : b == null ? UI.Localization.Format(key, a)
                    : c == null ? UI.Localization.Format(key, a, b)
                    : UI.Localization.Format(key, a, b, c));
            }
            else if (Crew)
                Crew.NoticeTo(owner, key, a == null ? null : b == null ? a : c == null ? (object)(a + "|" + b) : a + "|" + b + "|" + c);
        }

        /// <summary>An already localized message for one crew member.</summary>
        internal void ReportText(int owner, string message) => SayTo(owner, message);

        /// <summary>
        /// The one marked find of the survey station (plan §5): world column, screen label and compass marker all read
        /// it (UI/SurveyMarkerView). Local and not saved; it follows its deposit while it is mined and clears when
        /// nothing is left.
        /// </summary>
        public global::PlanetHarvest.Buildings.SurveyTargets SurveyMarks { get; } = new global::PlanetHarvest.Buildings.SurveyTargets();
        /// <summary>Cells around a mined target cell searched for the rest of its deposit (cube half width).</summary>
        public const int SurveyFollowRadius = 6;
        private System.Func<Vector3Int, MaterialId> surveyMaterialAt;
        private global::PlanetHarvest.Buildings.DepositStep surveyNext;
        private float nextSurveyCheck;

        /// <summary>Survey station: marks a find (<see cref="MaterialId.None"/> = nothing found: no marker).</summary>
        internal void MarkFind(Vector3Int cell, MaterialId material)
        {
            if (material == MaterialId.None) SurveyMarks.Clear();
            else SurveyMarks.Set(material, cell);
        }

        private MaterialId SurveyMaterialAt(Vector3Int cell) => planet && planet.Data != null ? planet.Data.MaterialAt(cell) : MaterialId.None;

        /// <summary>Nearest remaining cell of the material around a mined cell (the rest of the same deposit), if any.</summary>
        private bool SurveyNext(MaterialId material, Vector3Int mined, out Vector3Int next)
        {
            next = default;
            if (!planet || planet.Data == null) return false;
            int best = int.MaxValue;
            for (int x = -SurveyFollowRadius; x <= SurveyFollowRadius; x++)
            for (int y = -SurveyFollowRadius; y <= SurveyFollowRadius; y++)
            for (int z = -SurveyFollowRadius; z <= SurveyFollowRadius; z++)
            {
                int d = x * x + y * y + z * z;
                if (d == 0 || d >= best) continue;
                var cell = new Vector3Int(mined.x + x, mined.y + y, mined.z + z);
                if (planet.Data.MaterialAt(cell) != material) continue;
                best = d;
                next = cell;
            }
            return best != int.MaxValue;
        }

        /// <summary>Four times a second: has the marked cell been mined (by anyone, any tool)? Then follow the deposit or clear.</summary>
        private void StepSurveyMark()
        {
            if (!SurveyMarks.Current.Valid || Time.time < nextSurveyCheck) return;
            nextSurveyCheck = Time.time + .25f;
            surveyMaterialAt ??= SurveyMaterialAt;
            surveyNext ??= SurveyNext;
            SurveyMarks.OnCellMined(SurveyMarks.Current.Cell, surveyMaterialAt, surveyNext);
        }

        /// <summary>
        /// Base teleporter list (UI/TeleportScreen): the local player travels to field teleporter <paramref name="id"/>.
        /// The target is checked again right now (<see cref="global::PlanetHarvest.Buildings.TeleportTargets.Resolve"/>)
        /// and needs a free arrival place; otherwise the player stays where they are with the reason. Nothing is booked,
        /// so a guest moves itself and streams its pose as usual.
        /// </summary>
        public bool TeleportToField(int id)
        {
            if (Riding != null) { Notify(UI.Localization.Text("msg.dismountFirst")); return false; }
            if (Location != Station.CrewLocation.Planet || !Buildings) return false;
            if (!global::PlanetHarvest.Buildings.TeleportTargets.Resolve(id, Buildings.Ledger, out string reason))
            {
                Notify(UI.Localization.Text(reason));
                return false;
            }
            if (!Buildings.TryArrival(id, out Pose arrival, out int number))
            {
                Notify(UI.Localization.Text("teleport.blocked"));
                return false;
            }
            if (BasePad) BasePad.Flash();
            if (Menu == FieldMenu.Teleport) CloseMenu();
            Place(Station.CrewLocation.Planet, arrival.position, arrival.rotation);
            LastTeleport = Time.unscaledTime;
            Notify(UI.Localization.Format("teleport.arrivedField", number));
            return true;
        }

        /// <summary>
        /// Field teleporter (plan §4): the local player travels to the base teleporter on the planet (the same arrival as a
        /// teleport from the station; nothing is booked, so a guest moves itself and streams its pose as usual).
        /// </summary>
        internal bool TeleportToBase()
        {
            if (Riding != null) { Notify(UI.Localization.Text("msg.dismountFirst")); return false; }
            if (Location != Station.CrewLocation.Planet || !BasePad) return false;
            var pose = BasePad.Arrival(Elevator.transform.position - BasePad.transform.position);
            Place(Station.CrewLocation.Planet, pose.position, pose.rotation);
            BasePad.Flash();
            LastTeleport = Time.unscaledTime;
            Notify(UI.Localization.Text("teleporter.arrived"));
            return true;
        }

        /// <summary>
        /// Plan 8, E1: when the platform warning starts, the host predicts which port chains the sinking takes out of reach
        /// and tells the crew (the platform notice of the same frame stays in front).
        /// </summary>
        private void WarnChains(Vector3 portShift)
        {
            if (Crew != null && Crew.IsGuest) return;
            if (!Beams) return;
            int count = Beams.LinesOutOfRangeAfter(portShift, chainsAtRisk);
            if (count == 0) return;
            string text = UI.Localization.Format("platform.chainsAtRisk", count);
            // Name the chains by the material of their port (a rare event: the allocation does not matter here).
            var names = new System.Text.StringBuilder();
            foreach (var line in chainsAtRisk)
            {
                if (line == null || line.Port <= 0) continue;
                if (names.Length > 0) names.Append(", ");
                names.Append(Beams.PortMaterial(line.Port).Name());
            }
            if (names.Length > 0) text += ": " + names;
            Notify(MessageTime == Time.unscaledTime && !string.IsNullOrEmpty(BuildMessage) ? BuildMessage + "  ·  " + text : text);
            if (Crew) Crew.NoticeGuests("platform.chainsAtRisk", count);
        }

        /// <summary>
        /// Removes node <paramref name="node"/> of a chain with its content (host and solo, Plan 6.4): full refund, the
        /// spilled packets into <paramref name="pack"/>, the rest into a salvage capsule at the node's foot. The chain
        /// closes or stays interrupted by range (BeamNetwork.TryRemoveNode).
        /// </summary>
        public bool RemoveBeamNode(BeamLine line, int node, HarvestInventory pack, int owner)
        {
            if (Beams == null || line == null || node < 0 || node >= line.NodeCount) { NoticeTo(owner, "build.removeBlocked"); return false; }
            bool last = node == line.MastCount;
            removingLine = line;
            removingNode = node;
            removeReason = null;
            var outcome = RemoveWithLoad(LoadOf(line, node), line.NodeLocal(node), pack, nodeRemover, out long toPack, out long toCapsule);
            removingLine = null;
            return ReportRemoval(outcome, owner, toPack, toCapsule, last ? "build.removed" : "build.partRemoved",
                "build.partRemovedLoad", removeReason);
        }

        /// <summary>Local player: removes a node of a chain (a guest asks the host).</summary>
        public bool RemoveBeamNode(BeamLine line, int node)
        {
            if (Crew.IsGuest) { Crew.RequestBeamNode("beam_remove", line, node); return true; }
            return RemoveBeamNode(line, node, Inventory, RiderId);
        }

        /// <summary>
        /// N: removes the last part of the chain under construction (or of the newest chain) with its content (host and
        /// solo); a loaded last segment or hopper no longer blocks.
        /// </summary>
        public bool RemoveLastBeamPart(HarvestInventory pack, int owner)
        {
            var lines = Beams != null ? Beams.Lines : null;
            var line = Beams != null ? Beams.Active ?? (lines.Count > 0 ? lines[lines.Count - 1] : null) : null;
            if (line == null) { NoticeTo(owner, "build.removeBlocked"); return false; }
            return RemoveBeamNode(line, line.MastCount, pack, owner);
        }

        // ------------------------------------------------------------------ beam nodes, host and local entry points

        /// <summary>Starts a branch at a mast (host and solo): the next mast extends it.</summary>
        public bool BranchBeam(BeamLine line, int node, int owner)
        {
            if (!Beams.TryBranch(line, node, Elevator.Freight, out string reason)) { SayTo(owner, reason); return false; }
            NoticeTo(owner, "beam.branched");
            return true;
        }

        /// <summary>Local player: starts a branch at a mast (a guest asks the host).</summary>
        public bool BranchBeam(BeamLine line, int node)
        {
            if (Crew.IsGuest) { Crew.RequestBeamNode("beam_branch", line, node); return true; }
            return BranchBeam(line, node, RiderId);
        }

        /// <summary>Lets the chain under construction end at a mast of another chain (host and solo).</summary>
        public bool MergeBeam(BeamLine open, BeamLine into, int node, int owner)
        {
            if (!Beams.TryMerge(open, into, node, Elevator.Freight, out string reason)) { SayTo(owner, reason); return false; }
            NoticeTo(owner, "beam.merged");
            return true;
        }

        /// <summary>Local player: ends the open chain at a mast (a guest asks the host and names the open chain it saw).</summary>
        public bool MergeBeam(BeamLine into, int node)
        {
            var open = Beams.Active;
            if (open == null) return false;
            if (Crew.IsGuest) { Crew.RequestBeamNode("beam_merge", into, node, open.Id); return true; }
            return MergeBeam(open, into, node, RiderId);
        }

        /// <summary>Orders for a junction mast above the rule values: raise the leaving chain at index order − this.</summary>
        public const int RaiseOutlet = 16;
        /// <summary>From here on: take the leaving chain at index order − this off the junction it ends at.</summary>
        public const int CutOutlet = 32;

        /// <summary>Sets the rule of a junction mast, or raises one of its leaving chains (host and solo).</summary>
        public bool SetJunction(BeamLine line, int node, int order, HarvestInventory pack, int owner)
        {
            var junction = Beams.JunctionOf(line, node);
            if (order >= CutOutlet) return CutBeam(junction, order - CutOutlet, pack, owner);
            bool done = order >= RaiseOutlet ? Beams.TryRaiseOutlet(junction, order - RaiseOutlet) : Beams.TrySetJunctionRule(junction, (JunctionRule)order);
            if (!done) NoticeTo(owner, "place.gridChanged");
            return done;
        }

        /// <summary>Local player: rule or order of a junction mast (a guest asks the host).</summary>
        public bool SetJunction(BeamLine line, int node, int order)
        {
            if (Crew.IsGuest) { Crew.RequestBeamNode("beam_rule", line, node, order); return true; }
            return SetJunction(line, node, order, Inventory, RiderId);
        }

        /// <summary>Takes a leaving chain off the junction it ends at; its last packets go into pack or capsule.</summary>
        private bool CutBeam(JunctionMast junction, int index, HarvestInventory pack, int owner)
        {
            var line = junction != null && index < junction.LeavingLines.Count ? junction.LeavingLines[index] : null;
            if (line?.Into == null) { NoticeTo(owner, "place.gridChanged"); return false; }
            System.Array.Clear(load, 0, load.Length);
            Beams.AddCutLoad(line, load);
            removeReason = null;
            var outcome = RemoveWithLoad(load, line.NodeLocal(line.MastCount), pack, into => Beams.TryCut(line, into, out removeReason),
                out long toPack, out long toCapsule);
            return ReportRemoval(outcome, owner, toPack, toCapsule, "beam.cut", "build.partRemovedLoad", removeReason);
        }

        /// <summary>
        /// The funnel or mast the local player aims at (mast tool: go on, branch and merge): the one the aimed collider belongs
        /// to (null = none), else the one whose pole the view ray passes within <paramref name="reach"/>.
        /// </summary>
        internal bool NodeOnView(Collider aimed, float reach, out BeamLine line, out int node) =>
            NodeOf(aimed, out line, out node) || NodeOnRay(view.transform.position, view.transform.forward, reach, out line, out node);

        /// <summary>Moves a node free of charge (host and solo); <paramref name="viewer"/> is the eye for the reach test.</summary>
        public bool MoveBeamNode(BeamLine line, int node, Vector3 worldTarget, float yaw, Vector3 worldNormal, Vector3 viewer, int owner)
        {
            if (!Beams.TryMoveNode(line, node, worldTarget, out string reason, yaw, worldNormal, viewer, BuildReach))
            {
                SayTo(owner, reason);
                return false;
            }
            ClearPlants(worldTarget, MastClearing);
            NoticeTo(owner, "build.moved");
            return true;
        }

        /// <summary>Local player: moves a node (a guest asks the host with the pose it previewed).</summary>
        public bool MoveBeamNode(BeamLine line, int node, Vector3 worldTarget, float yaw, Vector3 worldNormal)
        {
            if (Crew.IsGuest) { Crew.RequestBeamPlacement("beam_move", line, node, worldTarget, yaw, worldNormal); return true; }
            return MoveBeamNode(line, node, worldTarget, yaw, worldNormal, view.transform.position, RiderId);
        }

        /// <summary>Inserts a mast before node <paramref name="node"/> at the build tier (host and solo).</summary>
        public bool InsertBeamNode(BeamLine line, int node, Vector3 worldTarget, float yaw, Vector3 worldNormal, Vector3 viewer, int owner)
        {
            if (!Beams.TryInsertNode(line, node, worldTarget, Elevator.Freight, out string reason, yaw, worldNormal, viewer, BuildReach))
            {
                SayTo(owner, reason);
                return false;
            }
            ClearPlants(worldTarget, MastClearing);
            NoticeTo(owner, "build.inserted");
            return true;
        }

        /// <summary>Local player: inserts a mast (a guest asks the host with its build tier).</summary>
        public bool InsertBeamNode(BeamLine line, int node, Vector3 worldTarget, float yaw, Vector3 worldNormal)
        {
            if (Crew.IsGuest) { Crew.RequestBeamPlacement("beam_insert", line, node, worldTarget, yaw, worldNormal); return true; }
            return InsertBeamNode(line, node, worldTarget, yaw, worldNormal, view.transform.position, RiderId);
        }

        /// <summary>Makes an unconnected chain the one the next mast extends (host and solo).</summary>
        public bool SelectBeamLine(BeamLine line, int owner)
        {
            if (!Beams.TrySelect(line)) { NoticeTo(owner, "beam.selectRefused"); return false; }
            NoticeTo(owner, "beam.selected");
            return true;
        }

        /// <summary>Local player: selects a chain to extend (a guest asks the host).</summary>
        public bool SelectBeamLine(BeamLine line)
        {
            if (Crew.IsGuest) { Crew.RequestBeamNode("beam_select", line, 0); return true; }
            return SelectBeamLine(line, RiderId);
        }

        /// <summary>Crew member whose click built <see cref="BeamNetwork.LastBuilt"/> (host and solo), -1 = none yet.</summary>
        private int beamBuilder = -1;

        /// <summary>
        /// Builds one funnel or mast (host and solo) and tells crew member <paramref name="owner"/> what came of it. A mast
        /// with a <paramref name="source"/> starts a chain that draws from it, without one it extends the open chain or stands
        /// free; <paramref name="port"/> or <paramref name="endpoint"/> is the target the player aims at (0 = none).
        /// </summary>
        public bool BuildBeam(Vector3 worldTarget, float yaw, Vector3 worldNormal, bool inAir, BeamPart part, BeamLinkRef source, int port,
            int endpoint, Vector3 viewer, int owner)
        {
            if (!Beams.TryBuild(worldTarget, Elevator.Freight, out string reason, yaw, worldNormal, viewer, BuildReach, inAir, port, part, source, endpoint))
            {
                SayTo(owner, string.IsNullOrEmpty(reason) ? UI.Localization.Text("place.blocked") : reason);
                return false;
            }
            beamBuilder = owner;
            if (!inAir) ClearPlants(worldTarget, MastClearing);
            var line = Beams.LastBuilt;
            if (line.Port > 0 && Beams.IsConnected(line)) NoticeTo(owner, "build.portConnected", Beams.PortMaterial(line.Port).Name());
            else if (line.EndpointId > 0 && Beams.IsConnected(line))
                NoticeTo(owner, Beams.FindEndpoint(line.EndpointId) is IBeamEndpoint store && store.Sorts ? "sorter.connected" : "build.storeConnected");
            else
                NoticeTo(owner, "build.built", line.IsFunnel(line.MastCount) ? UI.Localization.Text("build.hopper")
                    : UI.Localization.Format("build.mast", line.MastNumber(line.MastCount)));
            return true;
        }

        /// <summary>Local player: builds one funnel or mast (a guest asks the host with the pose it previewed).</summary>
        public bool BuildBeam(Vector3 worldTarget, float yaw, Vector3 worldNormal, bool inAir, BeamPart part, BeamLinkRef source = default,
            int port = 0, int endpoint = 0)
        {
            if (Crew.IsGuest)
            {
                Crew.RequestPlacement(inAir ? "build_air" : "build", worldTarget, yaw, worldNormal, port, part, source, endpoint);
                Notify(UI.Localization.Text("place.sentToHost"));
                return true;
            }
            return BuildBeam(worldTarget, yaw, worldNormal, inAir, part, source, port, endpoint, view.transform.position, RiderId);
        }

        /// <summary>
        /// Closes the open chain (host and solo): the one with id <paramref name="line"/>, or, when the crew member did not see
        /// it yet (its last build is still on the way back), the one it built itself. Never the chain somebody else is building.
        /// </summary>
        public bool EndBeamLine(int line, int owner)
        {
            var named = Beams.FindLine(line);
            if (named != null && Beams.TryEndOpen(named)) return true;
            return beamBuilder == owner && Beams.LastBuilt != null && Beams.TryEndOpen(Beams.LastBuilt);
        }

        /// <summary>Local player: closes the open chain when the tool is left (a guest asks the host). It can be chosen again.</summary>
        public bool EndBeamLine()
        {
            int line = Beams.Active?.Id ?? 0;
            if (Crew.IsGuest) { Crew.Request("beam_end", line); return true; }
            return EndBeamLine(line, RiderId);
        }

        // ------------------------------------------------------------------ vehicle orders (Plan 4.1)

        /// <summary>
        /// "Stands at a workshop" for orders and cancellations: only a workshop building on the planet counts
        /// (<see cref="WorkshopAt"/>); aboard the station no vehicle is sold. Position in save convention
        /// (<see cref="CrewPosition"/>).
        /// </summary>
        public bool StandsAtWorkshop(Station.CrewLocation location, Vector3 position) =>
            location == Station.CrewLocation.Planet && WorkshopAt != null && WorkshopAt(position);

        /// <summary>
        /// Orders a vehicle at a workshop as a build order with its build time (host and solo; also the guest's
        /// "workshop_order").
        /// </summary>
        public bool OrderVehicle(VehicleKind kind, Station.CrewLocation location, Vector3 position, int owner)
        {
            if ((uint)kind >= (uint)VehicleBay.Count) return false;
            var wallet = Elevator.Freight;
            string name = VehicleBay.Spec(kind).Name;
            var block = Vehicles.OrderCheck(kind, wallet, StandsAtWorkshop(location, position));
            if (block != OrderBlock.Ok) { RefuseOrder(kind, block, owner); return false; }
            // The order belongs to the workshop whose console the buyer stands at: built in its bay or by
            // drones in front of it (VehicleBay.TryOrderAt). The price is booked once, here.
            int shop = Buildings ? Buildings.WorkshopAt(position) : 0;
            bool ordered = shop != 0 ? Vehicles.TryOrderAt(kind, wallet, true, shop) : Vehicles.TryOrder(kind, wallet, true);
            if (!ordered) { NoticeTo(owner, "place.blocked"); return false; }
            float seconds = shop != 0 ? VehicleOrders.AssemblyDuration(kind) : VehicleOrders.Duration(kind);
            NoticeTo(owner, "vehicle.ordered", name + "|" + Mathf.CeilToInt(seconds));
            return true;
        }

        /// <summary>Local player: orders a vehicle where it stands (a guest asks the host).</summary>
        public bool OrderVehicle(VehicleKind kind)
        {
            if (Crew.IsGuest) { Crew.Request("workshop_order", (int)kind); return true; }
            return OrderVehicle(kind, Location, CrewPosition, RiderId);
        }

        /// <summary>Cancels an open order at a workshop and refunds 100 % (host and solo).</summary>
        public bool CancelVehicleOrder(VehicleKind kind, Station.CrewLocation location, Vector3 position, int owner)
        {
            if ((uint)kind >= (uint)VehicleBay.Count) return false;
            if (!StandsAtWorkshop(location, position)) { NoticeTo(owner, "workshop.notHere"); return false; }
            int paid = VehicleBay.Spec(kind).Price;
            if (!Vehicles.Cancel(kind, Elevator.Freight)) { NoticeTo(owner, "place.blocked"); return false; }
            NoticeTo(owner, "vehicle.cancelled", paid.ToString());
            return true;
        }

        /// <summary>Local player: cancels an open order (a guest asks the host).</summary>
        public bool CancelVehicleOrder(VehicleKind kind)
        {
            if (Crew.IsGuest) { Crew.Request("workshop_cancel", (int)kind); return true; }
            return CancelVehicleOrder(kind, Location, CrewPosition, RiderId);
        }

        private void RefuseOrder(VehicleKind kind, OrderBlock block, int owner)
        {
            var spec = VehicleBay.Spec(kind);
            switch (block)
            {
                case OrderBlock.NotAtShop: NoticeTo(owner, "workshop.notHere"); break;
                case OrderBlock.Owned: NoticeTo(owner, "bank.owned"); break;
                case OrderBlock.Pending: NoticeTo(owner, "vehicle.orderPending"); break;
                case OrderBlock.Locked: NoticeTo(owner, "bank.lockedAfter", spec.RequiredContracts.ToString()); break;
                case OrderBlock.Credits: NoticeTo(owner, "place.credits", spec.Price.ToString()); break;
                default: NoticeTo(owner, "place.blocked"); break;
            }
        }

        // ------------------------------------------------------------------ salvage capsules (Plan 3.4)

        /// <summary>
        /// Moves as much of capsule <paramref name="id"/> as fits into <paramref name="pack"/> (host and solo, also for the
        /// guest's "capsule_take"); the capsule disappears once empty. Returns the moved volume.
        /// </summary>
        public long TakeCapsule(int id, HarvestInventory pack, int owner)
        {
            if ((Crew != null && Crew.IsGuest) || pack == null || Capsules.IndexOf(id) < 0) return 0;
            long moved = Capsules.Take(id, pack);
            if (moved > 0) NoticeTo(owner, "capsule.taken", Cubic(moved));
            else NoticeTo(owner, "hint.packFull");
            return moved;
        }

        /// <summary>Local player: takes from a capsule (a guest asks the host).</summary>
        public bool TakeCapsule(int id)
        {
            bool taken;
            if (Crew.IsGuest)
            {
                Crew.RequestCapsuleTake(id);
                taken = Inventory.FreeForOre > 0;
            }
            else taken = TakeCapsule(id, Inventory, RiderId) > 0;
            SoundBoard.Play(taken ? SoundId.CapsulePickup : SoundId.RefusePackFull);
            return taken || Crew.IsGuest;
        }

        /// <summary>Whether capsule <paramref name="id"/> floats within E reach (plus <paramref name="slack"/>) of a world point.</summary>
        public bool InCapsuleReach(int id, Vector3 world, float slack = 0)
        {
            int index = Capsules.IndexOf(id);
            return index >= 0 &&
                Vector3.Distance(SalvageCapsuleView.FloatPoint(planet.transform, Capsules.Position(index)), world) <= CapsuleReach + slack;
        }

        /// <summary>Cosine of the widest angle between view and capsule that still counts as looking at it.</summary>
        private const float CapsuleAimCos = .6f;

        /// <summary>Id of the capsule E takes now: within reach of the body and roughly in view; -1 when none (no allocation).</summary>
        private int AimCapsule()
        {
            if (Capsules.Count == 0 || Location != Station.CrewLocation.Planet) return -1;
            Vector3 body = transform.position;
            int index = Capsules.Nearest(planet.transform.InverseTransformPoint(body), CapsuleReach + SalvageCapsuleView.Hover);
            if (index < 0) return -1;
            Vector3 point = SalvageCapsuleView.FloatPoint(planet.transform, Capsules.Position(index));
            if (Vector3.Distance(point, body) > CapsuleReach) return -1;
            Vector3 toCapsule = point - view.transform.position;
            float distance = toCapsule.magnitude;
            if (distance > 1e-3f && Vector3.Dot(view.transform.forward, toCapsule / distance) < CapsuleAimCos) return -1;
            return Capsules.Id(index);
        }

        /// <summary>An already localized message for one crew member (host-side reasons of BeamNetwork and friends).</summary>
        private void SayTo(int owner, string message)
        {
            if (string.IsNullOrEmpty(message)) return;
            if (owner == RiderId) Notify(message);
            else if (Crew) Crew.NoticeTo(owner, "msg.raw", message);
        }

        /// <summary>Volume in m³ for messages (one decimal).</summary>
        private static string Cubic(long volume) =>
            (volume / (double)HarvestInventory.CubicMetre).ToString("0.#", System.Globalization.CultureInfo.CurrentCulture);

        /// <summary>
        /// Station: the next stage of one owned vehicle type (Plan 3.4; only this type changes). The current level travels
        /// as the expected level, so a repeated click or a stale guest request buys nothing. The host decides for guests
        /// (intent <c>vehicle_upgrade</c>) with the same call.
        /// </summary>
        public bool UpgradeVehicle(global::PlanetHarvest.Vehicles.VehicleKind kind)
        {
            if (!BuysAt(Station.StationDesk.Vehicles)) return false;
            int level = Vehicles.Level(kind);
            if (Crew.IsGuest)
            {
                Crew.Request("vehicle_upgrade", (int)kind, new Vector3Int(level, 0, 0));
                AwaitPurchase();
                return true;
            }
            if (HeardPurchase(Vehicles.TryUpgrade(kind, Elevator.Freight, true, level)))
            {
                Hub.PlayUpgrade(Station.StationDesk.Vehicles, Vehicles.Level(kind), (int)kind);
                Notify(VehicleStageText(kind, Vehicles.Level(kind)));
                return true;
            }
            string refused = VehicleUpgradeRefusal(Vehicles, kind, Elevator.Freight);
            if (refused != null) Notify(refused);
            return false;
        }

        /// <summary>"HoverBike: stage 2 bought · saddlebags 120 m³" for a bought vehicle stage.</summary>
        internal static string VehicleStageText(global::PlanetHarvest.Vehicles.VehicleKind kind, int level)
        {
            string bought = UI.Localization.Format("tool.stageBought", global::PlanetHarvest.Vehicles.VehicleBay.Spec(kind).Name, level);
            string key = global::PlanetHarvest.Vehicles.VehicleUpgrades.StageKey(kind, level);
            return key != null ? bought + " · " + UI.Localization.Text(key) : bought;
        }

        /// <summary>Why the next stage of a vehicle cannot be bought (contract gate, top stage), or null.</summary>
        internal static string VehicleUpgradeRefusal(global::PlanetHarvest.Vehicles.VehicleBay bay,
            global::PlanetHarvest.Vehicles.VehicleKind kind, Progression.EarthFreight freight)
        {
            int level = bay.Level(kind);
            switch (bay.UpgradeState(kind, freight, true))
            {
                case global::PlanetHarvest.Vehicles.UpgradeBlock.Contracts:
                    return UI.Localization.Format("vehicle.upgradeLocked", level + 1,
                        global::PlanetHarvest.Vehicles.VehicleBay.Spec(kind).UpgradeContracts(level));
                case global::PlanetHarvest.Vehicles.UpgradeBlock.MaxLevel:
                    return UI.Localization.Text("vehicle.upgradeMax");
                default:
                    return null;
            }
        }

        /// <summary>Skill tree purchase with the shared credits (the host decides for a guest).</summary>
        public bool ChooseSkill(int index)
        {
            if (Menu != FieldMenu.Skills) return false;
            if (Crew.IsGuest)
            {
                Crew.Request("skill", index);
                AwaitPurchase(true);
                return true;
            }
            if (!HeardPurchase(Equipment.Upgrades.Skills.TryBuy(index, Elevator.Freight), SoundId.SkillBought)) return false;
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
            player.DashLevel = skills.DashLevel;
            player.ThrustLevel = skills.ThrustLevel;
            RefreshPack();
        }
        private int appliedSkills = -1;

        /// <summary>
        /// Fits the own backpack to the bought capacity and the ore compartment share (skill "carry.ore") without losing
        /// content: after a load, a join or a skill purchase the base capacity is not inflated by ore in the reserve. A
        /// developer session keeps a larger pack.
        /// </summary>
        internal void RefreshPack()
        {
            if (Equipment == null || Equipment.Upgrades == null) return;
            var upgrades = Equipment.Upgrades;
            long wanted = System.Math.Max(upgrades.Capacity, Core.DeveloperMode.Tainted ? Inventory.Capacity : 0);
            Inventory.Fit(wanted, upgrades.Skills.OreCompartmentShare);
        }

        /// <summary>
        /// Skill action X: with the ore bearing direction and radial depth to the nearest ore (stage 2 prefers contract
        /// materials) and a world marker, otherwise the plain sonar. Every machine reads its own replicated terrain, so a
        /// guest needs no intent. (The former U remote unload is replaced by the backpack uplink.)
        /// </summary>
        private void SkillActions(Keyboard keys)
        {
            if (keys == null || !keys.xKey.wasPressedThisFrame || Location != Station.CrewLocation.Planet) return;
            var skills = Equipment.Upgrades.Skills;
            if (skills.BearingLevel > 0 || skills.Sonar) SoundBoard.Play(SoundId.SonarPing);
            if (skills.BearingLevel > 0) Notify(Bearing(skills.BearingLevel, skills.SonarRange));
            else if (skills.Sonar) Notify(Sonar(skills.SonarRange));
        }

        /// <summary>Nearest ore cell around the player within the sonar range (2 m sampling, <see cref="Progression.OreBearing"/>).</summary>
        public string Sonar(float range)
        {
            Vector3 here = Planet.transform.InverseTransformPoint(transform.position);
            var found = Progression.OreBearing.Find(new Progression.VoxelOreSource(Planet.Data), here, range);
            return !found.Found ? UI.Localization.Text("skill.sonarNothing")
                : UI.Localization.Format("skill.sonarFound", found.Material.Name(), found.Distance);
        }

        /// <summary>
        /// Ore bearing: the nearest ore within the sonar range with distance and radial depth (never world Y); stage 2
        /// prefers the ore the current contract still needs. Marks the find for <see cref="Progression.OreBearing.MarkerSeconds"/>.
        /// </summary>
        public string Bearing(int level, float range)
        {
            Vector3 here = Planet.transform.InverseTransformPoint(transform.position);
            int preferred = level >= 2 ? Progression.OreBearing.ContractPreference(Elevator.Freight, bearingPreferred) : 0;
            var found = Progression.OreBearing.Find(new Progression.VoxelOreSource(Planet.Data), here, range, bearingPreferred, preferred);
            if (!found.Found) return UI.Localization.Text("sonar.nothing");
            MarkBearing(found.Cell);
            string name = found.Material.Name();
            // Within one metre counts as the same height; a preferred find above the player keeps the plain wording.
            if (found.Preferred && found.Depth >= -1)
                return UI.Localization.Format("sonar.bearingContract", name, found.Distance, Mathf.Max(0, found.Depth));
            if (Mathf.Abs(found.Depth) < 1) return UI.Localization.Format("sonar.bearingLevel", name, found.Distance);
            return found.Depth > 0 ? UI.Localization.Format("sonar.bearingDeeper", name, found.Distance, found.Depth)
                : UI.Localization.Format("sonar.bearingHigher", name, found.Distance, -found.Depth);
        }

        /// <summary>World marker of the last bearing (one reused object, hidden after the marker time).</summary>
        private void MarkBearing(Vector3Int cell)
        {
            if (!bearingPing)
            {
                bearingPing = GameObject.CreatePrimitive(PrimitiveType.Sphere).transform;
                bearingPing.name = "Erzpeilung-Markierung";
                Destroy(bearingPing.GetComponent<Collider>());
                bearingPing.localScale = Vector3.one * .8f;
            }
            bearingPing.position = planet.transform.TransformPoint((Vector3)cell + Vector3.one * .5f);
            bearingPingUntil = Time.time + Progression.OreBearing.MarkerSeconds;
            bearingPing.gameObject.SetActive(true);
        }

        public bool ChooseUpgrade(UpgradeAxis axis)
        {
            if (!BuysAt(Station.StationDesk.Pack)) return false;
            if (Crew.IsGuest)
            {
                Crew.Request("upgrade", (int)axis);
                AwaitPurchase();
                return true;
            }
            bool bought = HeardPurchase(Equipment.Upgrades.TryBuy(axis, Elevator.Freight, true, Inventory));
            if (bought) Hub.PlayUpgrade(Station.StationDesk.Pack, Equipment.Upgrades.Level(axis), (int)axis);
            return bought;
        }

        /// <summary>
        /// Upgrade room of the station: next stage of one owned tool (every tool, stage gate and price from the catalog). The host
        /// decides for guests with the same call. Nothing else changes.
        /// </summary>
        public bool ChooseToolLevel(MiningTool tool)
        {
            if (!BuysAt(Station.StationDesk.ToolStages)) return false;
            if (Crew.IsGuest)
            {
                Crew.Request("tool_upgrade", (int)tool);
                AwaitPurchase();
                return true;
            }
            bool bought = HeardPurchase(Equipment.Tools.Upgrade(tool, Elevator.Freight, true));
            if (bought)
            {
                Hub.PlayUpgrade(Station.StationDesk.ToolStages, Equipment.Tools.Level(tool), (int)tool);
                Notify(UI.Localization.Format("tool.stageBought", MiningTools.Spec(tool).Name, Equipment.Tools.Level(tool)));
            }
            return bought;
        }

        /// <summary>
        /// Tool wall: next residue scanner stage (host decides for guests). A guest names the stage it owns, so a second
        /// press before the answer buys nothing more.
        /// </summary>
        public bool ChooseScannerLevel()
        {
            if (!BuysAt(Station.StationDesk.Tools)) return false;
            if (Crew.IsGuest)
            {
                Crew.Request("scanner_upgrade", Equipment.Tools.ScannerLevel);
                AwaitPurchase();
                return true;
            }
            bool bought = HeardPurchase(Equipment.Tools.UpgradeScanner(Elevator.Freight, true));
            if (bought)
            {
                int level = Equipment.Tools.ScannerLevel;
                Hub.PlayUpgrade(Station.StationDesk.Tools, level);
                Notify(level > 1 ? UI.Localization.Format("tool.stageBought", UI.Localization.Text("bank.scanner"), level)
                    : UI.Localization.Format("station.bought", UI.Localization.Text("bank.scanner")));
            }
            return bought;
        }

        /// <summary>Tool wall: buys a bundle of a consumable (host decides for guests).</summary>
        public bool ChooseConsumable(ConsumableKind kind)
        {
            if (!BuysAt(Station.StationDesk.Tools)) return false;
            if (Crew.IsGuest)
            {
                Crew.Request("consumable_buy", (int)kind);
                AwaitPurchase();
                return true;
            }
            int before = Equipment.Consumables.Count(kind);
            bool bought = HeardPurchase(Equipment.Consumables.TryBuy(kind, Elevator.Freight, true));
            if (bought)
            {
                Hub.PlayUpgrade(Station.StationDesk.Tools, 0);
                Notify(UI.Localization.Format("station.boughtBundle", Equipment.Consumables.Count(kind) - before, UI.Localization.Text("bank.dynamite")));
            }
            return bought;
        }

        /// <summary>
        /// Upgrade room, desk of the tool stages: next Sprengladung level, a bigger dynamite crater (host decides for
        /// guests). It is a stage, so it is sold where the stages are (#524).
        /// </summary>
        public bool ChooseBlastUpgrade()
        {
            if (!BuysAt(Station.StationDesk.ToolStages)) return false;
            if (Crew.IsGuest)
            {
                Crew.Request("consumable_buy", -1);
                AwaitPurchase();
                return true;
            }
            bool bought = HeardPurchase(Equipment.Consumables.TryBuyBlast(Elevator.Freight, true));
            if (bought) Hub.PlayUpgrade(Station.StationDesk.ToolStages, Equipment.Consumables.BlastLevel);
            return bought;
        }

        /// <summary>Seconds between two throws of the same player.</summary>
        public const float ThrowInterval = .6f;
        private float nextThrow;

        /// <summary>Left click with a consumable tile, or G: throws a dynamite stick along the view (host decides for guests).</summary>
        public void ThrowConsumable(ConsumableKind kind)
        {
            if (Time.time < nextThrow || Location != Station.CrewLocation.Planet || Riding != null) return;
            if (!Equipment.Consumables.Has(kind))
            {
                SoundBoard.Play(SoundId.RefuseRecharging);
                Notify(UI.Localization.Text("dynamite.empty"));
                return;
            }
            nextThrow = Time.time + ThrowInterval;
            Equipment.Swing();
            SoundBoard.Play(SoundId.DynamiteThrow);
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
            Vector3 centre = planet.transform.position;
            // The deck end rises and falls along the shaft of the platform, the ground end radially.
            Vector3 fromUp = liftFromDeck ? lift.Ramp.Up : Vector3.zero, toUp = liftFromDeck ? Vector3.zero : lift.Ramp.Up;
            liftDistance += Time.deltaTime *
                Logistics.GravLiftPath.SpeedFor(Logistics.GravLiftPath.Length(liftFrom, liftTo, centre, fromUp, toUp));
            Vector3 p = Logistics.GravLiftPath.At(liftFrom, liftTo, centre, liftDistance, out bool done, fromUp, toUp);
            Vector3 up = (p - centre).normalized;
            Vector3 forward = Vector3.ProjectOnPlane(transform.forward, up);
            if (forward.sqrMagnitude < 1e-4f) forward = Vector3.ProjectOnPlane(liftTo - liftFrom, up);
            if (forward.sqrMagnitude < 1e-4f) forward = Vector3.ProjectOnPlane(planet.transform.forward, up);
            transform.SetPositionAndRotation(p, Quaternion.LookRotation(forward.normalized, up));
            if (done) EndLift(true);
        }

        // B-04: buried-player watch (one check every StuckRule.CheckSeconds, no allocation per check).
        private float nextStuckCheck;
        private int buriedChecks;
        private System.Func<Vector3, bool> solidAt;

        /// <summary>Planet-local point (metres, centre origin) inside a solid voxel; the heart counts as solid.</summary>
        private bool SolidAt(Vector3 local) => planet.Data.IsSolid(Vector3Int.FloorToInt(local / planet.CellSize));

        /// <summary>
        /// B-04: a player stuck in the rock (both body and head in solid cells on two checks in a row) climbs radially to
        /// the first free spot within 40 m, otherwise (or when lost below the heart or far out in space) returns to the
        /// base. Each client frees its own player, like the platform rescue (B-09): the player position is the client's.
        /// </summary>
        private void FreeBuriedPlayer()
        {
            if (Time.time < nextStuckCheck) return;
            nextStuckCheck = Time.time + Player.StuckRule.CheckSeconds;
            if (!player || !planet || planet.Data == null || Location != Station.CrewLocation.Planet || Riding != null ||
                lift != null || player.Seated || player.Flying || Menu == FieldMenu.Cutscene || TitleOpen)
            {
                buriedChecks = 0;
                return;
            }
            solidAt ??= SolidAt;
            Vector3 centre = planet.transform.InverseTransformPoint(player.transform.position);
            float heart = planet.Earth != null ? planet.Earth.PlanetHeartRadius : 0;
            var verdict = Player.StuckRule.Check(centre, planet.Data.Radius * planet.CellSize, heart, solidAt, ref buriedChecks, out var free);
            if (verdict == Player.StuckRule.Verdict.Climb)
            {
                Vector3 world = planet.transform.TransformPoint(free);
                Vector3 up = (world - planet.transform.position).normalized;
                Vector3 forward = Vector3.ProjectOnPlane(player.transform.forward, up);
                if (forward.sqrMagnitude < 1e-4f) forward = Vector3.ProjectOnPlane(planet.transform.forward, up);
                Place(Station.CrewLocation.Planet, world, Quaternion.LookRotation(forward.normalized, up));
                SoundBoard.Play(SoundId.Freed);
                Notify(UI.Localization.Text("player.freed"));
            }
            else if (verdict == Player.StuckRule.Verdict.ReturnToBase)
            {
                ArriveAt(Station.CrewLocation.Planet);
                Notify(UI.Localization.Text("player.returnedToBase"));
            }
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
            if (Equipment)
            {
                // Display only: the hive airs itself and the launcher's cage hangs limp as long as something is out.
                var inHand = Equipment.Tools.Active;
                Equipment.ToolOut = Crew != null && Crew.IsGuest
                    ? Crew.OwnToolOut && (inHand == MiningTool.NaniteSwarm || inHand == MiningTool.SingularityLauncher)
                    : ToolOut(RiderId, Inventory, inHand);
            }
            StepLogistics();
            var keys = Keyboard.current;
            var pad = Gamepad.current;
            bool inventoryPressed = keys?.tabKey.wasPressedThisFrame == true || keys?.iKey.wasPressedThisFrame == true || pad?.selectButton.wasPressedThisFrame == true;
            Target = MaterialId.None;
            Bin = null;
            AtWorkshop = false;
            // The mount looked at in the frame before: its tool comes forward on the wall of the station.
            if (Hub && Hub.Tools) Hub.Tools.Look(Spot ? Spot.Place : -1);
            Spot = null;
            AtShutterSwitch = false;
            AtPad = false;
            AtLift = 0;
            AtHopper = false;
            AimedHopper = null;
            AtIntake = false;
            AtTerminal = false;
            // Looked away from the firing console in the frame before: the hold starts over.
            if (!AtConsole) ResetFire();
            AtConsole = false;
            AimedRobot = -1;
            AimedBox = false;
            if (Buildings) Buildings.ClearAim();
            AimingAtPlant = false;
            AimedCapsule = -1;
            AimedMast = null;
            AimedMastNode = -1;
            // The build controls (action map "Build") are live only while building: preview running or panel open. The
            // build plan itself opens from anywhere on foot (Player/OpenBuildPanel, V / d-pad up).
            // The demolish mode ends with any menu, off the planet and on a vehicle.
            if (demolishing && (Menu != FieldMenu.Closed || Location != Station.CrewLocation.Planet || Riding != null)) StopDemolish();
            if (linking && (Menu != FieldMenu.Closed || Location != Station.CrewLocation.Planet || Riding != null)) StopLinking();
            if (Planner) Planner.Input.Sync(Menu == FieldMenu.Build || (Menu == FieldMenu.Closed && Location == Station.CrewLocation.Planet &&
                Riding == null && (demolishing || linking || Planner.Active != BuildChoice.None)));
            // The build panel only interrupts the mast tool; closed any other way, the chain is closed as well.
            if (Planner && Menu != FieldMenu.Build && Planner.Active == BuildChoice.None) Planner.EndChain();
            CheckEnding();
            CheckWorkshopGrant();
            StepSites();
            StepFinds();
            StepMarks();
            RideLift();
            FreeBuriedPlayer();
            // Pause and title freeze only solo games; a crew that connects while they are open keeps running.
            float scale = FreezesTime(Menu) ? 0 : 1;
            if (Time.timeScale != scale && (Menu == FieldMenu.Pause || TitleOpen)) Time.timeScale = scale;
            for (int i = 0; i < scanPings.Length; i++)
                if (scanPings[i]) scanPings[i].gameObject.SetActive(i < scanPingCount && Time.time < scanPingUntil);
            StepResidueSearch();
            StepSurveyMark();
            if (bearingPing && bearingPing.gameObject.activeSelf && Time.time >= bearingPingUntil) bearingPing.gameObject.SetActive(false);
            if (Elevator && Equipment)
            {
                // Discovery unlock (host decides): ore in a backpack always gets its container.
                if (Crew == null || !Crew.IsGuest) Elevator.Freight.Unlocks.Discover(Inventory);
                Equipment.Compose(ScannerUnlocked);
            }
            if (Equipment) ApplySkills();
            // The uplink also runs while riding and with a menu open; off the planet it pauses (Plan 3.2).
            StepUplinks();
            // Q (dash) and held Space (thrusters) do nothing in the build mode (Q turns the ghost and R3 opens the build
            // panel there), in menus, on vehicles and on the grav lift.
            player.BoostsLocked = Menu != FieldMenu.Closed || (Planner != null && Planner.Active != BuildChoice.None) ||
                demolishing || linking || Riding != null || lift != null;
            // The finale cutscene owns input (Esc skips it there, UI/FinaleCutscene).
            if (Menu == FieldMenu.Cutscene) return;
            if (keys?.kKey.wasPressedThisFrame == true && (Menu == FieldMenu.Closed || Menu == FieldMenu.Skills) &&
                (hud == null || !hud.EditingAddress))
            {
                Planner.Cancel();
                SetMenu(Menu == FieldMenu.Skills ? FieldMenu.Closed : FieldMenu.Skills);
                return;
            }
            // M: the world map, on foot and in vehicles; the same key closes it. While building M moves the aimed object.
            if (keys?.mKey.wasPressedThisFrame == true && (hud == null || !hud.EditingAddress) && ToggleMap()) return;
            if (keys?.f10Key.wasPressedThisFrame == true && (Menu == FieldMenu.Closed || Menu == FieldMenu.Settings))
            {
                if (Menu == FieldMenu.Settings) CloseMenu();
                else SetMenu(FieldMenu.Settings);
                return;
            }
            bool pausePressed = keys?.escapeKey.wasPressedThisFrame == true || pad?.startButton.wasPressedThisFrame == true;
            // Esc in the build mode cancels building instead of pausing.
            if (Menu == FieldMenu.Closed && Planner.Active != BuildChoice.None && keys?.escapeKey.wasPressedThisFrame == true)
            {
                Planner.Tick(true);
                // Esc is spent here: the player keeps the mouse captured (RadialPlayer would release it on the same Esc).
                player.SetMenuOpen(false);
                return;
            }
            // RMB / Esc / B: back to choosing a chain, then the end of the link mode (#233), instead of pausing.
            if (Menu == FieldMenu.Closed && linking && (keys?.escapeKey.wasPressedThisFrame == true || Planner.Input.Cancel))
            {
                if (keys?.escapeKey.wasPressedThisFrame == true) StopLinking();
                else LinkBack();
                player.SetMenuOpen(false);
                return;
            }
            // RMB / Esc / B end the demolish mode instead of pausing (plan §7).
            if (Menu == FieldMenu.Closed && demolishing && (keys?.escapeKey.wasPressedThisFrame == true || Planner.Input.Cancel))
            {
                StopDemolish();
                player.SetMenuOpen(false);
                return;
            }
            if (Menu == FieldMenu.Closed && pausePressed)
            {
                SetMenu(FieldMenu.Pause);
                return;
            }
            // The title screen handles its own keys (Esc/B step back a page, UI/TitleScreen); nothing here starts the game.
            if (Menu == FieldMenu.Title) return;
            if (Menu == FieldMenu.Build)
            {
                // Build panel: V/R3 (the panel key), RMB, Esc/Start, B and I close it; Tab, arrows and the d-pad move
                // the focus (UI/BuildPanel), so neither Tab nor d-pad up (which opens the panel) closes it here.
                // While the hotbar overlay of the panel is open, the close keys close only that (UI/BuildPanel.Modal).
                if (hud && hud.Builds && hud.Builds.Modal) return;
                if (pausePressed || pad?.buttonEast.wasPressedThisFrame == true || Planner.Input.Panel || Planner.Input.OpenPanelByKey ||
                    Mouse.current?.rightButton.wasPressedThisFrame == true ||
                    keys?.iKey.wasPressedThisFrame == true || pad?.selectButton.wasPressedThisFrame == true)
                    CloseBuildPanel(true);
                return;
            }
            if (Menu == FieldMenu.Building && !DeviceExists(Device))
            {
                // Dismantled by someone else while its window was open.
                CloseMenu();
                return;
            }
            if (Menu != FieldMenu.Closed)
            {
                if (hud && hud.EditingAddress && keys?.escapeKey.wasPressedThisFrame != true) return;
                if (inventoryPressed || pausePressed || pad?.buttonEast.wasPressedThisFrame == true)
                {
                    // Esc and B close an open list or a page inside the window before the window itself (#598).
                    bool back = pausePressed || pad?.buttonEast.wasPressedThisFrame == true;
                    if (!back || !UI.CasingBack.Handle()) CloseMenu();
                }
                else if (keys != null && Menu == FieldMenu.Inventory)
                {
                    // Inventory: number keys pick hotbar tools (buildings start from the blueprints tab).
                    int digit = DigitPressed(keys);
                    if (digit >= 0 && digit < Equipment.Entries.Count && Equipment.Entries[digit].Kind == Player.HotbarKind.Tool) UseHotbar(digit);
                }
                else if (keys != null && Menu == FieldMenu.Workshop)
                {
                    // Plan 3.3: 4 buys the next stage of the tool in hand, 6 the next backpack size. Tools, scanner and
                    // dynamite are bought at their mounts on the tool wall, without this menu (#524).
                    if (keys.digit4Key.wasPressedThisFrame) ChooseToolLevel(Equipment.Tools.Active);
                    if (keys.digit6Key.wasPressedThisFrame) ChooseUpgrade(UpgradeAxis.Capacity);
                }
                return;
            }
            if (!player.Captured) return;
            // P: logistics mode in the world (#301); while it is on, Tab and Select open the overview (I stays the inventory).
            if (keys?.pKey.wasPressedThisFrame == true && Location == Station.CrewLocation.Planet) SetLogisticsMode(!LogisticsMode);
            if (inventoryPressed)
            {
                Planner.Cancel();
                SetMenu(LogisticsMode && keys?.iKey.wasPressedThisFrame != true ? FieldMenu.Logistics : FieldMenu.Inventory);
                return;
            }
            if (Location != Station.CrewLocation.Planet || Riding != null) Planner.Cancel();
            if (demolishing)
            {
                StepDemolish();
                return;
            }
            if (linking)
            {
                // O again ends the mode.
                if (keys?.oKey.wasPressedThisFrame == true) { StopLinking(); return; }
                StepLinking();
                return;
            }
            if (Planner.Active != BuildChoice.None)
            {
                // V / R3 (and d-pad up): the build panel (the preview stops while it is open and comes back when it
                // closes unchosen).
                // In the construction preview the d-pad up/down change the working level (Build/LevelUp, LevelDown):
                // there only the keyboard half of Player/OpenBuildPanel opens the panel.
                bool openPanel = Planner.Active == BuildChoice.Module ? Planner.Input.OpenPanelByKey : Planner.Input.OpenPanel;
                if ((Planner.Input.Panel || openPanel) && Location == Station.CrewLocation.Planet && Riding == null)
                {
                    OpenBuildPanel();
                    return;
                }
                // M / N / T (pad X / Y): move, dismantle or upgrade the object under the crosshair.
                if (UseBuildObject()) return;
                // Keyboard shortcuts of the build mode stay; the d-pad up/down no longer toggles the beam preview or
                // removes the last beam part (they open the build plan and call the drift collector now).
                if (keys?.bKey.wasPressedThisFrame == true) { Planner.Toggle(BuildChoice.Beam); return; }
                if (keys?.jKey.wasPressedThisFrame == true || pad?.dpad.left.wasPressedThisFrame == true) { Planner.Toggle(BuildChoice.Robot); return; }
                if (keys?.hKey.wasPressedThisFrame == true) { Planner.Toggle(BuildChoice.GiantRobot); return; }
                // Number keys use tiles (a tool ends the preview, 7 opens the build plan, a pin switches the preview); wheel
                // and shoulders turn the ghost while building (ENTSCHEIDUNGEN.md #10, #47, #174).
                int digit = DigitPressed(keys);
                if (digit >= 0 && digit < Equipment.Entries.Count && Equipment.Entries[digit].Kind != Player.HotbarKind.Empty)
                {
                    UseHotbar(digit);
                    if (Planner.Active == BuildChoice.None || Menu != FieldMenu.Closed) return;
                }
                // The hand tool rests while building; it comes back with the next normal frame.
                if (Equipment.gameObject.activeSelf) Equipment.gameObject.SetActive(false);
                Planner.Tick(false);
                return;
            }
            AtPad = (Location == Station.CrewLocation.Station ? Hub.Pad : BasePad).Contains(transform.position);
            // On a vehicle E belongs to the vehicle, also on the pad: it gets off (or unloads) below, as "get off first (E)"
            // says; the pad opens with the next E on foot (QA-035 F-06).
            if (AtPad && player.InteractPressed && !(Location == Station.CrewLocation.Planet && Riding != null))
            {
                // Base pad on the planet: the destination list (orbital station, field teleporters); the station pad
                // has one destination and travels at once.
                if (Location == Station.CrewLocation.Planet && Riding == null) SetMenu(FieldMenu.Teleport);
                else Travel();
                return;
            }
            if (Location == Station.CrewLocation.Station && player.InteractPressed)
            {
                int arcade = Hub.ArcadeAt(Hub.ToLocal(transform.position));
                if (arcade != 0 && hud != null && hud.Minigame != null)
                {
                    hud.Minigame.Scrapball = arcade == 1;
                    SetMenu(FieldMenu.Minigame);
                    return;
                }
                if (AtWardrobe) { OpenMenu(FieldMenu.Character); return; }
            }
            var riding = Riding;
            player.SpeedFactor = riding != null ? Vehicles.SpeedFactor(riding.Value) : 1;
            // Hover vehicles float on a spring over the ground (heavy ones carry a seated rider themselves).
            player.HoverRide = riding != null && !global::PlanetHarvest.Vehicles.VehicleBay.Spec(riding.Value).Heavy ? global::PlanetHarvest.Vehicles.VehicleBay.HoverClearance : 0;
            player.Acceleration = riding != null ? global::PlanetHarvest.Vehicles.VehicleBay.Handling(riding.Value) : RadialPlayer.WalkAcceleration;
            // Hover bike stage 3 (afterburner): the vehicle's sprint factor replaces the walking sprint factor, the
            // sprint skill still applies on top.
            float vehicleSprint = riding != null ? Vehicles.SprintFactor(riding.Value) : 0;
            player.SprintBonus = Equipment.Upgrades.Skills.SprintBonus * (vehicleSprint > 0 ? vehicleSprint / RadialPlayer.SprintFactor : 1);
            if (riding != null)
            {
                // Riding: no mining, E parks the vehicle (heavy vehicles: E unloads near a beam hopper, else parks).
                Equipment.gameObject.SetActive(false);
                // An open hold (hover hauler): a short press gets off, holding the key stows the backpack.
                bool use;
                if (global::PlanetHarvest.Vehicles.HoldAccess.Open(riding.Value)) use = TapOrStow();
                else { ResetStow(); use = player.InteractPressed; }
                if (use)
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
            // Emote wheel, a held emote, a seat or a game table take the frame (#543 ff.).
            if (Fun && Fun.Step()) return;
            if (Location == Station.CrewLocation.Planet && Elevator && Elevator.LiftAt(transform.position, out bool fromDeck) is Logistics.GravLift near)
            {
                AtLift = fromDeck ? 1 : 2;
                if (player.InteractPressed) { StartLift(near, fromDeck); return; }
            }
            if (!Equipment.gameObject.activeSelf) Equipment.gameObject.SetActive(true);
            NearVehicle = Location == Station.CrewLocation.Planet ? Vehicles.Nearby(transform.position) : null;
            // An open hold (hover hauler): a short press gets on, holding the key stows the backpack.
            bool openNear = NearVehicle != null && global::PlanetHarvest.Vehicles.HoldAccess.Open(NearVehicle.Value);
            bool mount;
            if (openNear) mount = TapOrStow();
            else { ResetStow(); mount = NearVehicle != null && player.InteractPressed; }
            if (openNear && !mount && player.InteractHeld) return;
            if (mount)
            {
                if (Crew.IsGuest) Crew.Request("vehicle_mount", (int)NearVehicle.Value);
                else if (Vehicles.TryMount(NearVehicle.Value, RiderId, transform.position))
                    Notify(UI.Localization.Format("msg.vehicleRide", global::PlanetHarvest.Vehicles.VehicleBay.Spec(NearVehicle.Value).Name));
                else
                {
                    SoundBoard.Play(SoundId.UiDenied);
                    Notify(UI.Localization.Text("msg.vehicleTaken"));
                }
                return;
            }
            // Salvage capsule in reach and in view: E takes as much as fits into the backpack (Plan 3.4).
            AimedCapsule = AimCapsule();
            if (AimedCapsule >= 0 && player.InteractPressed)
            {
                Crew.ShowGesture(Characters.Gesture.Interact);
                TakeCapsule(AimedCapsule);
                Equipment.Select(Equipment.Slot, Inventory);
                return;
            }
            // V / d-pad up (Player/OpenBuildPanel): the build plan, anywhere on foot on the planet, whatever is in hand
            // (ENTSCHEIDUNGEN.md #174).
            if (Location == Station.CrewLocation.Planet && Planner.Input.OpenPanel && OpenBuildPanel()) return;
            if (keys?.zKey.wasPressedThisFrame == true) { Scan(); Equipment.ShowScanner(ScanRan, ScanFound); }
            // L / d-pad down (Player/CallCollector): the drift collector flies to the player (host decides).
            if (Location == Station.CrewLocation.Planet && Planner.Input.CallCollector) CallCollector();
            SkillActions(keys);
            if (keys?.rKey.wasPressedThisFrame == true || pad?.dpad.right.wasPressedThisFrame == true)
            {
                if (Equipment.Current.Kind == Player.HotbarKind.Scanner &&
                    Equipment.Tools.ScannerLevel >= Progression.ResidueScanner.FilterLevel)
                {
                    // Scanner in hand (stage 1): R chooses the material filter of the next scan (runtime state only).
                    ScannerFilter = Progression.ResidueScanner.NextFilter(ScannerFilter);
                    SoundBoard.Play(SoundId.ScanFilter);
                    Notify(UI.Localization.Format("scanner.filter", ScannerFilter == MaterialId.None
                        ? UI.Localization.Text("scanner.filterAll") : ScannerFilter.Name()));
                }
                else
                {
                    // R cycles the choices of the tool's stage (form head, sorting flap, tuning fork, lance, side guide,
                    // profile choice). The choice stays the saved and networked Profile (0–2).
                    var held = Equipment.Tools.Active;
                    int options = HandToolCatalog.Options(held, Equipment.Tools.Level(held));
                    Profile = (DrillProfile)(options > 1 ? ((int)Profile + 1) % options : 0);
                    SoundBoard.Play(ToolTone.Option(held, Equipment.Tools.Level(held), (int)Profile));
                    if (ToolOptionKey != null) Notify(UI.Localization.Text(ToolOptionKey));
                }
            }
            // Number keys use their tile, the wheel and LB/RB only move the selection (empty slots are skipped); LMB uses
            // a selected build plan or pin tile.
            int chosen = Equipment.ReadSelection(out bool cycled, out var hidden);
            if (hidden.HasValue)
            {
                // The wheel reached an owned tool beyond the six tiles: it goes into the hand and gets a tile (#561).
                Planner.Cancel();
                EquipTool(hidden.Value);
            }
            else if (chosen >= 0)
            {
                if (cycled) SelectHotbar(chosen);
                else UseHotbar(chosen);
                if (Menu != FieldMenu.Closed) return;
            }
            else if (player.MinePressed && (Equipment.Current.Kind == Player.HotbarKind.BuildTool ||
                         Equipment.Current.Kind == Player.HotbarKind.Pin))
            {
                UseHotbar(Equipment.Slot);
                if (Menu != FieldMenu.Closed) return;
            }
            if (Location == Station.CrewLocation.Planet && keys?.bKey.wasPressedThisFrame == true) Planner.Toggle(BuildChoice.Beam);
            // N: the demolish mode (plan §7); it replaces "N removes the last chain part".
            if (keys?.nKey.wasPressedThisFrame == true && StartDemolish()) { DropToolInput(); return; }
            // O: the link mode (#233): which sources feed a chain and where it delivers.
            if (keys?.oKey.wasPressedThisFrame == true && StartLinking()) { DropToolInput(); return; }
            if (Location == Station.CrewLocation.Planet && (keys?.jKey.wasPressedThisFrame == true || pad?.dpad.left.wasPressedThisFrame == true))
                Planner.Toggle(BuildChoice.Robot);
            if (Location == Station.CrewLocation.Planet && keys?.hKey.wasPressedThisFrame == true) Planner.Toggle(BuildChoice.GiantRobot);
            if (Planner.Active != BuildChoice.None) { DropToolInput(); return; }
            var activeTool = Equipment.Tools.Active;
            int activeLevel = Equipment.Tools.Level(activeTool);
            var input = HandToolCatalog.Input(activeTool);
            bool holdsTool = Equipment.HoldsTool;
            bool onPlanet = Location == Station.CrewLocation.Planet;
            if (Equipment.Current.Kind == Player.HotbarKind.Scanner && player.MinePressed) { Scan(); Equipment.ShowScanner(ScanRan, ScanFound); }
            // Dynamite: left click with its tile selected, or G from any tile (quick throw).
            if (Equipment.HoldsConsumable && player.MinePressed) ThrowConsumable(Equipment.Current.Consumable);
            else if (keys?.gKey.wasPressedThisFrame == true) ThrowConsumable(ConsumableKind.Dynamite);

            // Input rule (Plan 3.3): only continuous tools repeat while held; everything else fires once per press.
            if (lastToolFrame != Time.frameCount - 1) DropToolInput();
            lastToolFrame = Time.frameCount;
            var fired = TriggerEvent.None;
            if (holdsTool && onPlanet)
            {
                fired = trigger.Update(input, player.MinePressed, player.MineHeld, Time.time);
                bool cancel = Mouse.current?.rightButton.wasPressedThisFrame == true || pad?.leftTrigger.wasPressedThisFrame == true;
                if (cancel && (trigger.Holding || trigger.Armed))
                {
                    // Right button: drop a charge (venting the heat), a sweep or a planned tunnel.
                    trigger.Cancel();
                    fired = TriggerEvent.Cancel;
                    if (input != ToolInput.Continuous) SoundBoard.Play(SoundId.HoldCancel);
                }
            }
            else if (trigger.Holding || trigger.Armed)
            {
                trigger.Cancel();
                fired = TriggerEvent.Cancel;
            }
            if (fired == TriggerEvent.Cancel) DropHold();

            float toolReach = holdsTool && input != ToolInput.Throw ? HandToolCatalog.Stage(activeTool, activeLevel).Reach : InteractReach;
            float reach = Mathf.Max(toolReach, InteractReach);
            bool hitSomething = Physics.Raycast(view.transform.position, view.transform.forward, out var hit,
                reach, Planets.Placement.PhysicsLayers.InteractionMask, QueryTriggerInteraction.Ignore);
            if (holdsTool && player.MinePressed &&
                landscape.TryPopMushroom(view.transform.position, view.transform.forward, hitSomething ? hit.distance + .3f : toolReach))
            {
                DropToolInput();
                SoundBoard.Play(SoundId.MushroomPop);
                Notify(UI.Localization.Format("msg.confetti", landscape.ConfettiPops));
                ShowUse();
                return;
            }
            // The forest in the way: a held tool cuts the plant under the crosshair before the ground behind it (EarthMiningFlora).
            if (holdsTool && onPlanet && RunPlants(fired, input, activeTool, activeLevel, toolReach, hitSomething, hit)) return;
            bool aimsPlanet = hitSomething && hit.distance <= toolReach && hit.collider.GetComponentInParent<VoxelPlanet>() == planet;
            var cell = aimsPlanet ? planet.CellAt(hit) : default;
            if (aimsPlanet)
            {
                Target = planet.Data.MaterialAt(cell);
                ReadTarget(cell, activeTool, activeLevel);
            }
            else ClearTarget();
            if (holdsTool && onPlanet)
            {
                RunTool(fired, input, activeTool, activeLevel, aimsPlanet, cell, hit.point, hit.normal);
                // Held ready (display only). The frame that fires or drops the input no longer says so.
                // Fork and lash loosen as soon as rock is in reach; the short hold keeps them calm at the edge of the reach.
                bool loosens = activeTool == MiningTool.ResonanceFork || activeTool == MiningTool.PlasmaLash;
                if (loosens && aimsPlanet) inReachUntil = Time.time + ReachHold;
                if (Equipment.StruckThisFrame) inReachUntil = 0;
                else if (input == ToolInput.Plan ? trigger.Armed
                         : input == ToolInput.Charge ? trigger.Holding && charge.Heat > 0
                         : loosens && Time.time < inReachUntil)
                    Equipment.Prepare();
            }
            else ContinuousState = continuous.State;
            if (Location == Station.CrewLocation.Station && Hub && Hub.LooksAtSwitch(view.transform.position, view.transform.forward))
            {
                AtShutterSwitch = true;
                if (player.InteractPressed && UseShutterSwitch()) Crew.ShowGesture(Characters.Gesture.Interact);
                ResetUnload();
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
                if (player.InteractPressed) { Crew.ShowGesture(Characters.Gesture.Interact); SetMenu(FieldMenu.Shipping); }
                return;
            }
            if (hit.collider.TryGetComponent(out Station.StationSpot spot))
            {
                // A desk of the upgrade room opens its menu; a mount of the tool wall is used directly (#524): the key
                // buys or equips the tool looked at. Card and purchase share one reach: the ray and the place at the wall.
                bool wall = spot.Desk == Station.StationDesk.Tools;
                AtWorkshop = Location == Station.CrewLocation.Station && hit.distance <= InteractReach && (!wall || NearDesk(spot.Desk));
                Spot = AtWorkshop ? spot : null;
                if (AtWorkshop && player.InteractPressed)
                {
                    Crew.ShowGesture(Characters.Gesture.Interact);
                    if (wall) UseMount(spot.Place);
                    else OpenDesk(spot.Desk);
                }
                return;
            }
            // Model colliders (hall walls, console) are children of the building root that carries the marker.
            var building = Buildings ? hit.collider.GetComponentInParent<BuildingMarker>() : null;
            if (building)
            {
                // Grid building: E opens its window, the same for every kind (#246).
                if (hit.distance > InteractReach) return;
                Buildings.Aim(building.Id);
                if (player.InteractPressed)
                {
                    // Furniture has no window (#545): E sits down or starts a game, on anything else of it E does nothing.
                    if (Fun && Fun.Use(Buildings.Ledger.Find(building.Id))) return;
                    Crew.ShowGesture(Characters.Gesture.Interact);
                    Buildings.Use(building.Id);
                    Equipment.Select(Equipment.Slot, Inventory);
                }
                return;
            }
            if (hit.distance <= InteractReach && BoxOf(hit.collider, out var boxType, out int boxRobot))
            {
                // E on a robot box (#237): the window of its robot.
                AimedFleet = boxType;
                AimedRobot = boxRobot;
                AimedBox = true;
                if (player.InteractPressed)
                {
                    OpenDevice(DeviceTarget.Robot(boxType, FleetOf(boxType).Robot(boxRobot).Id));
                    Equipment.Select(Equipment.Slot, Inventory);
                }
                return;
            }
            if (RobotOf(hit.collider, out var robotType, out int robot))
            {
                // E opens the robot's window (start/stop, box, connections, recall, move, dismantle).
                AimedFleet = robotType;
                AimedRobot = robot;
                if (player.InteractPressed)
                {
                    OpenDevice(DeviceTarget.Robot(robotType, FleetOf(robotType).Robot(robot).Id));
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
                    if (AimedHopper != null) OpenDevice(DeviceTarget.Of(AimedHopper, 0));
                    Equipment.Select(Equipment.Slot, Inventory);
                }
                return;
            }
            if (hit.collider.TryGetComponent(out LaunchTrigger _))
            {
                if (hit.distance > InteractReach) return;
                AtConsole = true;
                HoldToFire();
                return;
            }
            if (hit.collider.TryGetComponent(out StageCapsule bin))
            {
                if (hit.distance > InteractReach) return;
                Bin = bin;
                if (player.InteractPressed)
                {
                    // E at a stage container loads only its material; what it cannot take stays in the backpack.
                    long room = Elevator.Freight.NeededForContract(bin.Material);
                    if (Inventory.AmountOf(bin.Material) == 0)
                    {
                        SoundBoard.Play(SoundId.UnloadEmpty);
                        Notify(UI.Localization.Text("stage.nothing"));
                    }
                    else if (room <= 0)
                    {
                        SoundBoard.Play(SoundId.UiDenied);
                        Notify(UI.Localization.Text("stage.full"));
                    }
                    else
                    {
                        SoundBoard.Play(SoundId.ContainerLoad);
                        if (Crew.IsGuest) Crew.Request("load", (int)bin.Material);
                        else Elevator.Freight.Load(Inventory, bin.Material, room);
                    }
                }
                return;
            }
            // A tractor mast under the crosshair: E opens the window of its chain; no allocation.
            if (!aimsPlanet && hit.distance <= InteractReach && NodeOf(hit.collider, out var mastLine, out int mastNode) && !mastLine.IsFunnel(mastNode))
            {
                AimedMast = mastLine;
                AimedMastNode = mastNode;
                if (player.InteractPressed)
                {
                    OpenDevice(DeviceTarget.Of(mastLine, mastNode));
                    Equipment.Select(Equipment.Slot, Inventory);
                }
            }
        }

        // ------------------------------------------------------------------ build panel and build mode objects (plan §3)

        /// <summary>Chain of the tractor mast under the crosshair (HUD chain line), null when none.</summary>
        public BeamLine AimedMast { get; private set; }
        /// <summary>Node index of <see cref="AimedMast"/> (0 = the first mast of a chain that starts at one), -1 when none.</summary>
        public int AimedMastNode { get; private set; } = -1;
        /// <summary>Build choice that comes back when the build panel closes without a choice.</summary>
        private BuildChoice panelReturn;
        private readonly RaycastHit[] buildHits = new RaycastHit[32];
        /// <summary>A node whose foot lies this close to the aimed point counts as aimed (masts are thin).</summary>
        private const float NodeAimRadius = 1.4f;
        /// <summary>How close the aim ray must pass a mast's pole to mean that mast (metres).</summary>
        private const float PoleAimRadius = .45f;

        /// <summary>
        /// Opens the build panel (V / d-pad up anywhere on foot, key 7 or the build plan tile, R3 during a preview, the
        /// inventory blueprints): the preview stops while it is open; closing it without a choice brings the previous
        /// choice back. The hand keeps the tile it held (the build plan never becomes it). Planet only, not while riding.
        /// </summary>
        public bool OpenBuildPanel()
        {
            if (Location != Station.CrewLocation.Planet || Riding != null || Menu == FieldMenu.Cutscene) return false;
            if (Equipment && !Player.FieldEquipment.Holdable(Equipment.Current.Kind)) Equipment.ReturnToHeld(Inventory);
            StopDemolish();
            StopLinking();
            panelReturn = Planner.Moving == BuildMove.None ? Planner.Active : BuildChoice.None;
            // Not cancelled: from the mast to the hover node card the open chain goes on.
            Planner.Suspend();
            SetMenu(FieldMenu.Build);
            Planner.Input.Sync(true);
            return true;
        }

        /// <summary>Closes the build panel; <paramref name="restore"/> brings back the preview that ran before it opened.</summary>
        public void CloseBuildPanel(bool restore)
        {
            if (Menu != FieldMenu.Build) return;
            SetMenu(FieldMenu.Closed);
            var previous = panelReturn;
            panelReturn = BuildChoice.None;
            if (restore && previous != BuildChoice.None) Planner.Select(previous);
            else Planner.EndChain();
        }

        /// <summary>
        /// Opens the world map or closes it again (key M): on the planet, with no other menu, preview or mode running.
        /// Returns false when nothing happened.
        /// </summary>
        public bool ToggleMap()
        {
            if (Menu == FieldMenu.Logistics) { CloseMenu(); return true; }
            if (Menu != FieldMenu.Closed || Location != Station.CrewLocation.Planet || Planner.Active != BuildChoice.None || demolishing || linking)
                return false;
            SetMenu(FieldMenu.Logistics);
            return true;
        }

        /// <summary>
        /// Build panel entry chosen: an available entry closes the panel and starts its preview (nothing is charged before
        /// the confirmation); a locked one names its reason and the panel stays open. Returns true when the preview runs.
        /// The same rule serves a hotbar pin (field, no menu open) and the inventory blueprint cards (the inventory closes
        /// when the preview starts); both only on foot on the planet.
        /// </summary>
        public bool ChooseBuilding(global::PlanetHarvest.Buildings.BuildingEntry entry)
        {
            if (entry == null) return false;
            if (Menu != FieldMenu.Build &&
                ((Menu != FieldMenu.Closed && Menu != FieldMenu.Inventory) || Location != Station.CrewLocation.Planet || Riding != null))
                return false;
            var choice = BuildChoices.ForEntry(entry);
            if (choice == BuildChoice.None)
            {
                Notify(UI.Localization.Text("panel.displayOnly"));
                return false;
            }
            string problem = Buildings.Problem(entry, out object argument);
            if (problem != null)
            {
                Notify(UI.Localization.Format(problem, argument));
                return false;
            }
            panelReturn = BuildChoice.None;
            SetMenu(FieldMenu.Closed);
            if (choice != BuildChoice.Beam) return Planner.Select(choice);
            if (!Planner.SelectBeam(BuildChoices.PartOf(entry))) return false;
            Planner.ChooseHover(entry.Id == "hovernode");
            // A chain takes its medium from its first source or target, never from the card.
            Beams.BuildWater = false;
            return true;
        }

        /// <summary>
        /// M / T in the build mode on the object under the crosshair (plan §3.1): move (grid building, hopper or mast,
        /// robot) or upgrade (grid building level, beam node tier). N ends the preview and starts the demolish mode
        /// (plan §7), where the aimed object is marked before LMB removes it. Returns true when a key was used.
        /// </summary>
        private bool UseBuildObject()
        {
            var input = Planner.Input;
            bool move = input.Move, remove = input.Remove, upgrade = input.Upgrade;
            // Pad Y finishes a started route.
            if (Planner.RouteStarted && input.Finish) upgrade = false;
            if (!move && !remove && !upgrade) return false;
            if (remove)
            {
                StartDemolish();
                return true;
            }
            if (!AimBuildObject(out int building, out var line, out int node, out var fleet, out int robot, out int module))
            {
                Notify(UI.Localization.Text("panel.nothingAimed"));
                return true;
            }
            if (module > 0)
            {
                // Construction parts (plan §6) are neither moved nor upgraded.
                Notify(UI.Localization.Text(move ? "panel.nothingAimed" : "panel.noUpgrade"));
                return true;
            }
            if (building > 0)
            {
                if (move) Planner.BeginMoveBuilding(building);
                else Buildings.TryUpgrade(building);
                return true;
            }
            if (line != null)
            {
                if (move) Planner.BeginMoveNode(line, node);
                else if (line.Tier(node) >= BeamTiers.MkIII) Notify(UI.Localization.Text("bank.maxed"));
                // The tier comes with the licence, for every mast at once (#560).
                else Notify(UI.Localization.Format("beam.licenseNeeded", BeamTiers.Numeral(line.Tier(node) + 1)));
                return true;
            }
            if (move) Planner.BeginMoveRobot(fleet, robot);
            else Notify(UI.Localization.Text("panel.noUpgrade"));
            return true;
        }

        /// <summary>
        /// Object of the build mode under the crosshair within build reach: a grid building, a construction module, a beam
        /// node (hopper 0, masts by collider or by their foot near the aimed point) or a robot. Skips the preview ghost. Only
        /// on a key press.
        /// </summary>
        private bool AimBuildObject(out int building, out BeamLine line, out int node, out RobotFleet fleet, out int robot,
            out int module)
        {
            building = 0;
            line = null;
            node = -1;
            fleet = RobotFleet.Precision;
            robot = -1;
            module = 0;
            bool hitSomething = BuildHit(out var hit);
            if (hitSomething && ClassifyBuildHit(hit, out building, out line, out node, out fleet, out robot, out module)) return true;
            // Masts have no collider: the crosshair on the pole itself counts as well.
            return NodeOnRay(view.transform.position, view.transform.forward, hitSomething ? hit.distance : BuildReach, out line, out node);
        }

        /// <summary>
        /// Nearest collider under the crosshair within build reach, robots included (the preview looks through them, moving
        /// and dismantling must hit them); the preview ghost is skipped. No allocation.
        /// </summary>
        private bool BuildHit(out RaycastHit hit)
        {
            var eye = view.transform;
            int count = Physics.RaycastNonAlloc(eye.position, eye.forward, buildHits, BuildReach, Planets.Placement.PhysicsLayers.InteractionMask, QueryTriggerInteraction.Ignore);
            var ghost = Planner.GhostRoot;
            hit = default;
            float nearest = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                if (ghost && buildHits[i].collider.transform.IsChildOf(ghost)) continue;
                if (buildHits[i].distance >= nearest) continue;
                nearest = buildHits[i].distance;
                hit = buildHits[i];
            }
            return nearest != float.MaxValue;
        }

        /// <summary>Which build object a hit belongs to (see <see cref="AimBuildObject"/>).</summary>
        private bool ClassifyBuildHit(RaycastHit hit, out int building, out BeamLine line, out int node, out RobotFleet fleet,
            out int robot, out int module)
        {
            building = 0;
            line = null;
            node = -1;
            fleet = RobotFleet.Precision;
            robot = -1;
            module = 0;
            var collider = hit.collider;
            var marker = collider.GetComponentInParent<BuildingMarker>();
            if (Buildings && marker && Buildings.Hint(marker.Id).Valid) { building = marker.Id; return true; }
            module = Modules ? Modules.ModuleOf(collider) : 0;
            if (module > 0) return true;
            if (RobotOf(collider, out fleet, out robot)) return true;
            if (NodeOf(collider, out line, out node)) return true;
            return NodeNear(hit.point, out line, out node);
        }

        /// <summary>Type and index of the robot a collider belongs to.</summary>
        private bool RobotOf(Collider collider, out RobotFleet fleet, out int robot)
        {
            for (fleet = RobotFleet.Precision; fleet <= RobotFleet.Giant; fleet++)
            {
                var f = FleetOf(fleet);
                robot = f ? f.IndexOf(collider) : -1;
                if (robot >= 0) return true;
            }
            fleet = RobotFleet.Precision;
            robot = -1;
            return false;
        }

        /// <summary>Beam node whose scene object carries the collider (hopper or a mast model with colliders).</summary>
        private bool NodeOf(Collider collider, out BeamLine line, out int node)
        {
            line = null;
            node = -1;
            if (!Beams || !collider) return false;
            var lines = Beams.Lines;
            var t = collider.transform;
            for (int l = 0; l < lines.Count; l++)
            {
                var roots = lines[l].NodeRoots;
                for (int n = 0; n < roots.Count; n++)
                {
                    if (!roots[n] || !t.IsChildOf(roots[n])) continue;
                    line = lines[l];
                    node = n;
                    return true;
                }
            }
            return false;
        }

        /// <summary>Beam node whose foot lies within <see cref="NodeAimRadius"/> of an aimed world point.</summary>
        private bool NodeNear(Vector3 world, out BeamLine line, out int node)
        {
            line = null;
            node = -1;
            if (!Beams) return false;
            var lines = Beams.Lines;
            float best = NodeAimRadius;
            for (int l = 0; l < lines.Count; l++)
                for (int n = 0; n < lines[l].NodeCount; n++)
                {
                    float distance = Vector3.Distance(planet.transform.TransformPoint(lines[l].NodeLocal(n)), world);
                    if (distance >= best) continue;
                    best = distance;
                    line = lines[l];
                    node = n;
                }
            return line != null;
        }

        /// <summary>
        /// Beam node whose pole (foot to emitter) the aim ray passes within <see cref="PoleAimRadius"/> before
        /// <paramref name="maxDistance"/>; the nearest one along the ray wins. Masts carry no collider, so the ray
        /// test stands in for one. No allocation.
        /// </summary>
        private bool NodeOnRay(Vector3 origin, Vector3 direction, float maxDistance, out BeamLine line, out int node)
        {
            line = null;
            node = -1;
            if (!Beams) return false;
            var lines = Beams.Lines;
            float best = maxDistance;
            for (int l = 0; l < lines.Count; l++)
                for (int n = 0; n < lines[l].NodeCount; n++)
                {
                    Vector3 foot = planet.transform.TransformPoint(lines[l].NodeLocal(n));
                    Vector3 pole = Beams.Orb(lines[l], n) - foot;
                    // Closest approach of the ray and the pole segment.
                    Vector3 w = origin - foot;
                    float a = Vector3.Dot(pole, pole), b = Vector3.Dot(pole, direction), c = Vector3.Dot(pole, w), d = Vector3.Dot(direction, w);
                    float denominator = a - b * b;
                    float s = denominator > 1e-5f ? Mathf.Clamp01((c - b * d) / denominator) : 0;
                    float along = Vector3.Dot(foot + pole * s - origin, direction);
                    if (along <= 0 || along >= best) continue;
                    if ((origin + direction * along - (foot + pole * s)).sqrMagnitude > PoleAimRadius * PoleAimRadius) continue;
                    best = along;
                    line = lines[l];
                    node = n;
                }
            return line != null;
        }

        /// <summary>Drops every running hold of the hand tools (menus, build mode, a missed frame, tool switch).</summary>
        private void DropToolInput()
        {
            trigger.Cancel();
            DropHold();
        }

        private void DropHold()
        {
            continuous.Release();
            ContinuousState = continuous.State;
            charge.Vent();
            sweepHasStart = false;
            shotPointCount = 0;
        }

        /// <summary>Multi grab: marks the aimed cell as a plug while charging; the HUD counts the extra targets.</summary>
        private void MarkGrab(int level, Vector3Int cell)
        {
            if (!AlienToolRules.AddGrabTarget(shotPoints, ref shotPointCount, cell, AlienToolRules.GrabSpacing(level))) return;
            SoundBoard.Play(SoundId.GrappleMark);
            if (shotPointCount > 1) Notify(UI.Localization.Format("tool.grabMarked", shotPointCount, AlienToolRules.MaxGrabTargets));
        }

        /// <summary>One frame of the equipped hand tool after the trigger rule (local player; host/solo cut at once).</summary>
        private void RunTool(TriggerEvent fired, ToolInput input, MiningTool tool, int level, bool aimsPlanet, Vector3Int cell,
            Vector3 point, Vector3 normal)
        {
            float now = Time.time;
            var values = HandToolCatalog.Stage(tool, level);
            Vector3 forward = view.transform.forward;
            switch (input)
            {
                case ToolInput.Continuous:
                    RunContinuous(fired, aimsPlanet, cell, point, normal);
                    return;
                case ToolInput.Throw:
                    if (fired != TriggerEvent.Fire) return;
                    bool recharging = cooldowns.ReadyIn(tool, now) > 0;
                    if (Crew.IsGuest)
                    {
                        // The host checks recharge and detonator with the same rules.
                        if (!values.Has(ToolFeature.Detonator) && !cooldowns.TryUse(tool, level, now))
                        {
                            SoundBoard.Play(SoundId.RefuseRecharging);
                            return;
                        }
                        Crew.Request("singularity", 0);
                    }
                    else if (!UseSingularity(Inventory, Equipment.Tools, cooldowns, now, 0, view.transform.position, forward))
                    {
                        SoundBoard.Play(SoundId.RefuseRecharging);
                        return;
                    }
                    float readyIn = cooldowns.ReadyIn(tool, now);
                    // A throw starts the recharge, the detonator does not touch it.
                    bool thrown = !recharging && readyIn > 0;
                    if (Crew.IsGuest && values.Has(ToolFeature.Detonator))
                    {
                        // Only the host knows whether this click threw or detonated: while the shown recharge runs, it detonated.
                        var gauge = Equipment.ActiveRig;
                        thrown = gauge == null || gauge.ReadyIn <= 0;
                        readyIn = thrown ? values.RepeatSeconds : gauge.ReadyIn;
                    }
                    Equipment.Strike(readyIn);
                    SoundBoard.Play(thrown ? SoundId.SingularityThrow : SoundId.SingularityTrigger);
                    return;
                case ToolInput.Charge:
                    if (fired == TriggerEvent.Begin && charge.Locked(now))
                    {
                        trigger.Cancel();
                        SoundBoard.Play(SoundId.RefuseRecharging);
                        Notify(UI.Localization.Text("tool.overheated"));
                        return;
                    }
                    if (fired == TriggerEvent.Begin && Crew.IsGuest) Crew.Request("charge", 0);
                    if (fired == TriggerEvent.Begin) shotPointCount = 0;
                    if (fired == TriggerEvent.Begin || fired == TriggerEvent.Hold)
                    {
                        if (!charge.Charge(Time.deltaTime, values.ChargeSeconds, now, tool == MiningTool.PlasmaDrill))
                        {
                            trigger.Cancel();
                            SoundBoard.Play(SoundId.Overheat);
                            Notify(UI.Localization.Text("tool.overheat"));
                            return;
                        }
                        if (aimsPlanet && groundBreak) groundBreak.Warm(point, charge.Heat, tool == MiningTool.PlasmaDrill);
                        // Multi grab (grapple stage 3): every spot aimed at while charging becomes a plug, up to three.
                        if (tool == MiningTool.GravityGrapple && values.Has(ToolFeature.MultiGrab) && aimsPlanet && Target != MaterialId.None)
                            MarkGrab(level, cell);
                        return;
                    }
                    if (fired != TriggerEvent.Fire) return;
                    float heat = charge.Release(values.Has(ToolFeature.ResidualHeat) ? HandToolCatalog.ResidualHeat : 0);
                    if (tool == MiningTool.GravityGrapple && heat < 1)
                    {
                        shotPointCount = 0;
                        SoundBoard.Play(SoundId.GrappleFizzle);
                        Notify(UI.Localization.Text("tool.notCharged"));
                        return;
                    }
                    Strike(tool, level, aimsPlanet, cell, point, normal, forward, new ToolShot
                    {
                        Heat = heat, Length = -1, Points = shotPoints, PointCount = shotPointCount, Eye = view.transform.position,
                        HasEye = true
                    });
                    shotPointCount = 0;
                    return;
                case ToolInput.Sweep:
                    if (fired == TriggerEvent.Begin)
                    {
                        sweepHasStart = aimsPlanet;
                        sweepStart = cell;
                        shotPointCount = 0;
                        return;
                    }
                    if (fired == TriggerEvent.Hold)
                    {
                        // Arc strike (lash stage 3): the aim while held bends the trench (same rule as the host's check).
                        if (sweepHasStart && aimsPlanet && values.Has(ToolFeature.ArcStrike))
                            AlienToolRules.AddArcPoint(level, sweepStart, shotPoints, ref shotPointCount, cell);
                        return;
                    }
                    if (fired != TriggerEvent.Fire) return;
                    var shot = ToolShot.Plain;
                    if (sweepHasStart && aimsPlanet)
                    {
                        shot.HasStart = true;
                        shot.Start = sweepStart;
                        shot.Points = shotPoints;
                        shot.PointCount = shotPointCount;
                    }
                    else if (sweepHasStart)
                    {
                        // Released into the air: a straight trench from where the sweep began.
                        aimsPlanet = true;
                        cell = sweepStart;
                        point = planet.transform.TransformPoint(AlienToolRules.Centre(sweepStart));
                        normal = -forward;
                    }
                    sweepHasStart = false;
                    Strike(tool, level, aimsPlanet, cell, point, normal, forward, shot);
                    return;
                case ToolInput.Plan:
                    if (fired == TriggerEvent.Begin)
                    {
                        if (!aimsPlanet || Target == MaterialId.None)
                        {
                            trigger.Cancel();
                            SoundBoard.Play(SoundId.RefuseNothing);
                            return;
                        }
                        SoundBoard.Play(SoundId.SplitterArm);
                        planContact = cell;
                        planAxis = forward;
                        Notify(UI.Localization.Text("tool.planArmed"));
                        return;
                    }
                    if (fired != TriggerEvent.Fire) return;
                    // Length: how far the confirming aim lies along the planned axis (at least the shortest tunnel);
                    // confirming into the air plans the stage's full length.
                    Vector3 localAxis = planet.transform.InverseTransformDirection(planAxis).normalized;
                    float length = aimsPlanet
                        ? Mathf.Max(HandToolCatalog.PlanMinLength,
                            Vector3.Dot(planet.transform.InverseTransformPoint(point) - AlienToolRules.Centre(planContact), localAxis))
                        : -1;
                    Vector3 start = planet.transform.TransformPoint(AlienToolRules.Centre(planContact));
                    Strike(tool, level, true, planContact, start, -planAxis, planAxis, new ToolShot { Heat = 1, Length = length });
                    return;
                default:
                    if (fired != TriggerEvent.Fire) return;
                    Strike(tool, level, aimsPlanet, cell, point, normal, forward, ToolShot.Plain);
                    return;
            }
        }

        /// <summary>The hand shows a use of the active tool, its charge display the real recharge (0 for uses that cost none).</summary>
        private void ShowUse() => Equipment.Strike(cooldowns.ReadyIn(Equipment.Tools.Active, Time.time));

        /// <summary>One use of a non-continuous tool at the aimed cell: recharge, host/solo cut or guest intent, feedback.</summary>
        private void Strike(MiningTool tool, int level, bool aimsPlanet, Vector3Int cell, Vector3 point, Vector3 normal, Vector3 forward,
            ToolShot shot)
        {
            var material = aimsPlanet ? planet.Data.MaterialAt(cell) : MaterialId.None;
            if (material == MaterialId.None)
            {
                SoundBoard.Play(SoundId.RefuseNothing);
                return;
            }
            // Room for the aimed material (ore may still fit the ore compartment when the bulk part is full).
            if (Inventory.FreeFor(material) < HarvestInventory.CubicMetre)
            {
                SoundBoard.Play(SoundId.RefusePackFull);
                Notify(UI.Localization.Text("hint.packFull"));
                return;
            }
            if (!cooldowns.TryUse(tool, level, Time.time))
            {
                // Clicking a quick tool faster than it strikes is no mistake to point out.
                if (HandToolCatalog.Stage(tool, level).RepeatSeconds >= .5f) SoundBoard.Play(SoundId.RefuseRecharging);
                return;
            }
            if (Crew.IsGuest)
                Crew.RequestTool(cell, HandToolCatalog.Input(tool) == ToolInput.Plan ? shot.Length : shot.Heat, shot.HasStart, shot.Start,
                    planet.transform.InverseTransformDirection(forward), shot.Points, shot.PointCount);
            else if (!UseTool(Inventory, Equipment.Tools, Profile, cell, forward, RiderId, shot))
            {
                // Nothing was cut, but the recharge runs: the tool's charge display must not claim it is ready.
                Equipment.Spend(cooldowns.ReadyIn(tool, Time.time));
                // A swarm that finds its rock soft enough has no place left to fly.
                SoundBoard.Play(tool == MiningTool.NaniteSwarm && !TargetLocked ? SoundId.RefuseRecharging : SoundId.RefuseTooHard);
                return;
            }
            ShowUse();
            // The host answers a guest: what it will refuse as too hard already glances off here.
            if (Crew.IsGuest && TargetLocked) SoundBoard.Play(SoundId.RefuseTooHard);
            else feedback.Tools.Hit(tool, material, shot.Heat, point);
            debris.Burst(point, normal, (point - planet.transform.position).normalized, material);
            if (MiningTools.Spec(tool).Alien && MiningTools.Spec(tool).Action == ToolAction.Excavate)
                alienFx.Cut(tool, level, point, forward, view.transform.position);
        }

        /// <summary>Suction trunk and twin rotor: cut while held (host/solo), the guest streams "suck" intents.</summary>
        private void RunContinuous(TriggerEvent fired, bool aimsPlanet, Vector3Int cell, Vector3 point, Vector3 normal)
        {
            if (fired == TriggerEvent.Release || fired == TriggerEvent.Cancel)
            {
                continuous.Release();
                ContinuousState = continuous.State;
                return;
            }
            if (fired != TriggerEvent.Begin && fired != TriggerEvent.Hold)
            {
                ContinuousState = continuous.State;
                return;
            }
            if (Crew.IsGuest)
            {
                if (Time.unscaledTime >= nextSuck)
                {
                    nextSuck = Time.unscaledTime + .1f;
                    Crew.Request("suck", aimsPlanet ? 1 : 0, cell);
                }
                ContinuousState = Inventory.FreeForOre < HarvestInventory.CubicMetre ? ContinuousState.PackFull
                    : !aimsPlanet ? ContinuousState.NoTarget : TargetLocked ? ContinuousState.Locked : ContinuousState.Cutting;
                return;
            }
            Vector3 up = RadialGravity.Up(transform.position, planet.transform.position);
            ContinuousState = StepContinuous(continuous, Inventory, Equipment.Tools, Profile, view.transform.position,
                view.transform.forward, transform.position - up * 1.1f, aimsPlanet, cell, Time.deltaTime);
            if (continuousCells.Count > 0 && Time.time >= nextContinuousFx && aimsPlanet)
            {
                nextContinuousFx = Time.time + .2f;
                ShowUse();
                var material = Target != MaterialId.None ? Target : MaterialId.Stone;
                debris.Burst(point, normal, (point - planet.transform.position).normalized, material);
            }
        }
    }
}
