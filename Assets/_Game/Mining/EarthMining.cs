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
        private readonly float[] fullNoticeAt = { -10, -10 };
        private float nextSuck, nextContinuousFx;
        private System.Predicate<Vector3Int> foundation;
        /// <summary>
        /// Backpack uplinks (Plan 3.2), host and solo only: one driver for this machine's pack, one for the guest's pack.
        /// They move material only through <see cref="PackUplinkDriver"/> (EarthFreight.Load), never credit anything.
        /// </summary>
        private readonly PackUplinkDriver hostUplink = new PackUplinkDriver(), guestUplink = new PackUplinkDriver();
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
            if (foundation == null) foundation = IsFoundation;
            return new CellGate(planet.Strata, IgnoresHardness(pack) ? Clearance.Unrestricted : clearance, foundation);
        }

        /// <summary>Running nanite swarms per crew member (two slots each for the twin swarm); host side only.</summary>
        private readonly VeinJob[] swarms = new VeinJob[4];
        /// <summary>A running swarm of a crew member (0 host or solo, 1 guest), or null.</summary>
        public VeinJob Swarm(int owner)
        {
            if ((uint)owner > 1) return null;
            for (int slot = 0; slot < 2; slot++)
            {
                var job = swarms[owner * 2 + slot];
                if (job != null && job.Running) return job;
            }
            return swarms[owner * 2];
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
            if (result.Contact == Access.TooHard) NoticeTo(owner, "tool.tooHard", result.HardestRefused.ToString());
            return cut.Count > 0;
        }

        private bool StartExcavation(HarvestInventory pack, MiningTool tool, int level, DrillProfile profile, Vector3Int cell,
            Vector3 forward, int owner, ToolShot shot)
        {
            if (!Excavations || !planet.Data.IsSolid(cell) || IsFoundation(cell) || pack.FreeForOre < HarvestInventory.CubicMetre) return false;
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
                if (foundation == null) foundation = IsFoundation;
                var protect = foundation;
                gate = new CellGate(planet.Strata, IgnoresHardness(pack) ? Clearance.Unrestricted : values.Clearance,
                    c => protect(c) || data.MaterialAt(c) != tuned);
            }
            var scale = AlienToolRules.MaterialScale(tool);
            bool started = false;
            for (int i = 0; i < shapes; i++)
            {
                // Every shape of the use (arc segment, plug) runs through the same gate; cells shared by two shapes are
                // removed by the first one and are air for the second, so each is booked once.
                var job = new ExcavationJob(cutShapes[i], pack, gate, null, scale);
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
                if (target != cell && (!planet.Data.IsSolid(target) || IsFoundation(target))) continue;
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

        private bool StartSwarm(HarvestInventory pack, MiningTool tool, int level, Vector3Int cell, int owner)
        {
            if (!Excavations || (uint)owner > 1 || IsFoundation(cell)) return false;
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
        /// <summary>Why the continuous tool does (not) cut right now.</summary>
        public ContinuousState ContinuousState { get; private set; }
        /// <summary>Heat of the charging tool (0..1) and its overheat lock.</summary>
        public float ToolHeat => charge.Heat;
        public bool ToolOverheated => charge.Locked(Time.time);
        /// <summary>A phase tunnel waits for its confirming click.</summary>
        public bool PlanArmed => trigger.Armed;
        /// <summary>Localization key of the active tool's R choice, or null.</summary>
        public string ToolOptionKey => Equipment
            ? HandToolCatalog.OptionKey(Equipment.Tools.Active, Equipment.Tools.Level(Equipment.Tools.Active), (int)Profile) : null;

        private void ReadTarget(Vector3Int cell, MiningTool tool, int level)
        {
            TargetStratum = planet.Strata != null ? planet.Strata.At(cell) : Stratum.None;
            TargetLocked = false;
            TargetNeedsKnown = false;
            if (Target == MaterialId.None) return;
            if (Target == MaterialId.PlanetHeart || TargetStratum == Stratum.Heart) { TargetLocked = true; return; }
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
            foreach (var ping in scanPings) if (ping) Destroy(ping.gameObject);
            if (bearingPing) Destroy(bearingPing.gameObject);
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

        private bool ScannerUnlocked => Progression.ResidueScanner.Available(Elevator.Freight, MinedFraction);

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
            hostUplink.Reset();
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
            guestUplink.Reset();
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
                if (hostUplink.LastShipped != MaterialId.None)
                    Notify(UI.Localization.Format("uplink.remainderSent", hostUplink.LastShipped.Name()));
                var partner = Crew != null ? Crew.PartnerPackOnPlanet(out _) : null;
                guestUplink.Tick(dt, partner != null, partner != null ? Crew.PartnerUplinkLevel : 0, partner, freight);
                if (guestUplink.LastShipped != MaterialId.None && Crew != null)
                    Crew.NoticeGuest("uplink.remainderSent", guestUplink.LastShipped.Name());
            }
            UplinkBlocked = UplinkStatus == Progression.UplinkStatus.Backlog ? FirstBlocked(Inventory, freight) : MaterialId.None;
        }

        /// <summary>First program material in the pack whose container is full (read-only, allocation-free).</summary>
        private static MaterialId FirstBlocked(HarvestInventory pack, Progression.EarthFreight freight)
        {
            var materials = freight.Program.Materials;
            for (int i = 0; i < materials.Count; i++)
            {
                var material = materials[i].Id;
                if (pack.AmountOf(material) > 0 && freight.Container(material).Free == 0) return material;
            }
            return MaterialId.None;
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
            if (!Progression.ResidueScanner.TryFindNearest(planet.Data, origin, searchRadius, out var cell, out var material))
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
            var source = new Progression.VoxelOreSource(planet.Data);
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

        /// <summary>Buys a vehicle at the station bank (host decides for guests). Stages are bought with <see cref="UpgradeVehicle"/>.</summary>
        public bool ChooseVehicle(global::PlanetHarvest.Vehicles.VehicleKind kind)
        {
            if (Menu != FieldMenu.Workshop) return false;
            if (Crew.IsGuest) { Crew.Request("vehicle_buy", (int)kind); return true; }
            bool bought = Vehicles.TryBuy(kind, Elevator.Freight, true);
            if (bought) { Hub.Bank.Celebrate(); Notify(UI.Localization.Format("msg.vehicleParked", global::PlanetHarvest.Vehicles.VehicleBay.Spec(kind).Name)); }
            return bought;
        }

        /// <summary>
        /// Bank: the next stage of one owned vehicle type (Plan 3.4; only this type changes). The current level travels
        /// as the expected level, so a repeated click or a stale guest request buys nothing. The host decides for guests
        /// (intent <c>vehicle_upgrade</c>) with the same call.
        /// </summary>
        public bool UpgradeVehicle(global::PlanetHarvest.Vehicles.VehicleKind kind)
        {
            if (Menu != FieldMenu.Workshop) return false;
            int level = Vehicles.Level(kind);
            if (Crew.IsGuest) { Crew.Request("vehicle_upgrade", (int)kind, new Vector3Int(level, 0, 0)); return true; }
            if (Vehicles.TryUpgrade(kind, Elevator.Freight, true, level))
            {
                Hub.Bank.Celebrate();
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
            if (Menu != FieldMenu.Workshop) return false;
            if (Crew.IsGuest) { Crew.Request("upgrade", (int)axis); return true; }
            bool bought = Equipment.Upgrades.TryBuy(axis, Elevator.Freight, true, Inventory);
            if (bought) Hub.Bank.Celebrate();
            return bought;
        }

        /// <summary>
        /// Bank: next stage of one owned tool (Plan 3.3; every tool, contract gate and price from the catalog). The host
        /// decides for guests with the same call. Nothing else changes.
        /// </summary>
        public bool ChooseToolLevel(MiningTool tool)
        {
            if (Menu != FieldMenu.Workshop) return false;
            if (Crew.IsGuest) { Crew.Request("tool_upgrade", (int)tool); return true; }
            bool bought = Equipment.Tools.Upgrade(tool, Elevator.Freight, true);
            if (bought)
            {
                Hub.Bank.Celebrate();
                Notify(UI.Localization.Format("tool.stageBought", MiningTools.Spec(tool).Name, Equipment.Tools.Level(tool)));
            }
            return bought;
        }

        /// <summary>Bank: next residue scanner stage (from contract 12; host decides for guests).</summary>
        public bool ChooseScannerLevel()
        {
            if (Menu != FieldMenu.Workshop) return false;
            if (Crew.IsGuest) { Crew.Request("scanner_upgrade", 0); return true; }
            bool bought = Equipment.Tools.UpgradeScanner(Elevator.Freight, true);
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
            for (int i = 0; i < scanPings.Length; i++)
                if (scanPings[i]) scanPings[i].gameObject.SetActive(i < scanPingCount && Time.time < scanPingUntil);
            StepResidueSearch();
            if (bearingPing && bearingPing.gameObject.activeSelf && Time.time >= bearingPingUntil) bearingPing.gameObject.SetActive(false);
            if (Elevator && Equipment)
            {
                // Discovery unlock (host decides): ore in a backpack always gets its container.
                if (Crew == null || !Crew.IsGuest) Elevator.Freight.Unlocks.Discover(Inventory);
                Equipment.Compose(ScannerUnlocked, Beams && Beams.Unlocked, Robot && Robot.Unlocked);
            }
            if (Equipment) ApplySkills();
            // The uplink also runs while riding and with a menu open; off the planet it pauses (Plan 3.2).
            StepUplinks();
            // Q (dash) and held Space (thrusters) do nothing in the build mode (Q turns the ghost there), in menus,
            // on vehicles and on the grav lift.
            player.BoostsLocked = Menu != FieldMenu.Closed || (Planner != null && Planner.Active != BuildChoice.None) ||
                Riding != null || lift != null;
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
                    // Plan 3.3: 1–3 and 7–9 buy or equip tools, 4 the next stage of the tool in hand, 5 dynamite,
                    // 6 the next backpack size.
                    if (keys.digit1Key.wasPressedThisFrame) ChooseTool(MiningTool.Pick);
                    if (keys.digit2Key.wasPressedThisFrame) ChooseTool(MiningTool.ProspectingPick);
                    if (keys.digit3Key.wasPressedThisFrame) ChooseTool(MiningTool.Drill);
                    if (keys.digit4Key.wasPressedThisFrame) ChooseToolLevel(Equipment.Tools.Active);
                    if (keys.digit5Key.wasPressedThisFrame) ChooseConsumable(ConsumableKind.Dynamite);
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
            player.SpeedFactor = riding != null ? Vehicles.SpeedFactor(riding.Value) : 1;
            // Hover bike stage 3 (afterburner): the vehicle's sprint factor replaces the walking sprint factor, the
            // sprint skill still applies on top.
            float vehicleSprint = riding != null ? Vehicles.SprintFactor(riding.Value) : 0;
            player.SprintBonus = Equipment.Upgrades.Skills.SprintBonus * (vehicleSprint > 0 ? vehicleSprint / RadialPlayer.SprintFactor : 1);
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
            {
                if (Equipment.Current.Kind == Player.HotbarKind.Scanner &&
                    Equipment.Tools.ScannerLevel >= Progression.ResidueScanner.FilterLevel)
                {
                    // Scanner in hand (stage 1): R chooses the material filter of the next scan (runtime state only).
                    ScannerFilter = Progression.ResidueScanner.NextFilter(ScannerFilter);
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
                    if (ToolOptionKey != null) Notify(UI.Localization.Text(ToolOptionKey));
                }
            }
            int chosen = Equipment.ReadSelection();
            if (chosen >= 0) UseHotbar(chosen);
            if (Location == Station.CrewLocation.Planet && (keys?.bKey.wasPressedThisFrame == true || pad?.dpad.up.wasPressedThisFrame == true))
            { Planner.Toggle(BuildChoice.Beam); SyncBuildTile(); }
            if (keys?.nKey.wasPressedThisFrame == true || pad?.dpad.down.wasPressedThisFrame == true) RemoveBeam();
            if (keys?.jKey.wasPressedThisFrame == true || pad?.dpad.left.wasPressedThisFrame == true) { PlaceRobot(); SyncBuildTile(); }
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
                reach, ~0, QueryTriggerInteraction.Ignore);
            if (holdsTool && player.MinePressed &&
                landscape.TryPopMushroom(view.transform.position, view.transform.forward, hitSomething ? hit.distance + .3f : toolReach))
            {
                DropToolInput();
                Notify(UI.Localization.Format("msg.confetti", landscape.ConfettiPops));
                Equipment.Strike();
                return;
            }
            if (holdsTool && landscape.TryFindPlant(view.transform.position, view.transform.forward,
                hitSomething ? hit.distance + .3f : toolReach, out var plant))
            {
                AimingAtPlant = true;
                // One plant per press with every tool (the continuous tools too).
                if (player.MinePressed && Inventory.Free >= BiomassVolume)
                {
                    DropToolInput();
                    if (Crew.IsGuest) Crew.Request("plant", 0, plant);
                    else HarvestPlant(Inventory, plant);
                    Equipment.Strike();
                }
                return;
            }
            bool aimsPlanet = hitSomething && hit.distance <= toolReach && hit.collider.GetComponentInParent<VoxelPlanet>() == planet;
            var cell = aimsPlanet ? planet.CellAt(hit) : default;
            if (aimsPlanet)
            {
                Target = planet.Data.MaterialAt(cell);
                ReadTarget(cell, activeTool, activeLevel);
            }
            else ClearTarget();
            if (holdsTool && onPlanet) RunTool(fired, input, activeTool, activeLevel, aimsPlanet, cell, hit.point, hit.normal);
            else ContinuousState = continuous.State;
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
                    if (Crew.IsGuest)
                    {
                        // The host checks recharge and detonator with the same rules.
                        if (!values.Has(ToolFeature.Detonator) && !cooldowns.TryUse(tool, level, now)) return;
                        Crew.Request("singularity", 0);
                    }
                    else if (!UseSingularity(Inventory, Equipment.Tools, cooldowns, now, 0, view.transform.position, forward)) return;
                    Equipment.Strike();
                    feedback.AlienCue(MiningTool.SingularityLauncher);
                    return;
                case ToolInput.Charge:
                    if (fired == TriggerEvent.Begin && charge.Locked(now))
                    {
                        trigger.Cancel();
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
                            Notify(UI.Localization.Text("tool.overheat"));
                            return;
                        }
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
                        if (!aimsPlanet || Target == MaterialId.None) { trigger.Cancel(); return; }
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

        /// <summary>One use of a non-continuous tool at the aimed cell: recharge, host/solo cut or guest intent, feedback.</summary>
        private void Strike(MiningTool tool, int level, bool aimsPlanet, Vector3Int cell, Vector3 point, Vector3 normal, Vector3 forward,
            ToolShot shot)
        {
            if (!aimsPlanet) return;
            var material = planet.Data.MaterialAt(cell);
            if (material == MaterialId.None) return;
            // Room for the aimed material (ore may still fit the ore compartment when the bulk part is full).
            if (Inventory.FreeFor(material) < HarvestInventory.CubicMetre) { Notify(UI.Localization.Text("hint.packFull")); return; }
            if (!cooldowns.TryUse(tool, level, Time.time)) return;
            if (Crew.IsGuest)
                Crew.RequestTool(cell, HandToolCatalog.Input(tool) == ToolInput.Plan ? shot.Length : shot.Heat, shot.HasStart, shot.Start,
                    planet.transform.InverseTransformDirection(forward), shot.Points, shot.PointCount);
            else if (!UseTool(Inventory, Equipment.Tools, Profile, cell, forward, RiderId, shot)) return;
            Equipment.Strike();
            feedback.Contact(material);
            debris.Burst(point, normal, (point - planet.transform.position).normalized, material);
            if (MiningTools.Spec(tool).Alien)
            {
                feedback.AlienCue(tool);
                if (MiningTools.Spec(tool).Action == ToolAction.Excavate) alienFx.Cut(tool, level, point, forward, view.transform.position);
            }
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
                Equipment.Strike();
                var material = Target != MaterialId.None ? Target : MaterialId.Stone;
                feedback.Contact(material);
                debris.Burst(point, normal, (point - planet.transform.position).normalized, material);
            }
        }
    }
}
