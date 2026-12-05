using PlanetHarvest.Buildings;
using PlanetHarvest.Construction;
using PlanetHarvest.Logistics;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Player;
using PlanetHarvest.UI;
using PlanetHarvest.Vehicles;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PlanetHarvest.Mining
{
    /// <summary>
    /// What the build mode places. Values are appended only (None, Beam, Robot, GiantRobot are the old values); the
    /// enum is runtime state, never saved or sent.
    /// </summary>
    public enum BuildChoice
    {
        None, Beam, Robot, GiantRobot,
        /// <summary>The water pump on its fixed site at the lake (built there, nowhere else).</summary>
        Pump,
        /// <summary>Field teleporter (grid building <see cref="BuildingKind.Teleporter"/>).</summary>
        TeleportPad,
        /// <summary>Unused since the drone assembly (formerly the delivery field of heavy vehicles); kept so the numbers of the later choices stay.</summary>
        Vehicle,
        /// <summary>The space elevator: listed in the panel, never placed.</summary>
        ElevatorBase,
        Workshop, Survey, Buffer, Depot, PumpHub, Sorter, Hangar,
        /// <summary>Area sweeper (robot fleet, needs a depot).</summary>
        Sweeper,
        /// <summary>A part of the construction kit (<see cref="BuildPlanner.ModulePart"/> names which; plan §6).</summary>
        Module
    }

    /// <summary>What the build mode is moving instead of building (M on an existing object).</summary>
    public enum BuildMove { None, Building, Node, Robot }

    /// <summary>
    /// The build mode with preview for every catalogue entry (plan §3) and every construction part (plan §6:
    /// <see cref="SelectModule"/>, working level with PageUp/PageDown, Shift + wheel or the d-pad, the preview stays after
    /// each part). Grid buildings snap to a build site through the
    /// same pure rule the host runs (<see cref="BuildRules.Check"/> via <see cref="BuildingRegistry.Preview"/>), turn in
    /// quarter turns and grow away from the aimed point (front-edge middle = operating side). Free devices (hopper and
    /// masts, robots, sweeper, giant robot) keep the 15° turn steps and their own systems. The pump is built at its fixed
    /// site, the elevator is display only. A see-through ghost of the real
    /// model follows the aim: green = valid, red = invalid with exactly one reason in the HUD. Controls come from
    /// <see cref="BuildInput"/> (action map "Build"): LMB/E/RT/A confirm, RMB/Esc/B cancel, wheel, R/Q or the shoulder
    /// buttons turn, G snapping, U the beam tier. Credits are spent only on confirm; a guest sends its request to the
    /// host, which checks it with the same calls. M on an existing object moves it with the same preview.
    /// </summary>
    [RequireComponent(typeof(EarthMining))]
    public sealed class BuildPlanner : MonoBehaviour
    {
        public const float YawStep = 15;
        private const int RayHits = 64;
        private readonly Vector3[] corners = new Vector3[8];
        private readonly RaycastHit[] hits = new RaycastHit[RayHits];
        private EarthMining miner;
        private RadialPlayer player;
        private PlacementGhost ghost;
        private bool airTarget;
        /// <summary>
        /// Hover node (Mk IV, #197): anchor height above the aimed ground, 0–<see cref="BeamTiers.HoverMaxHeight"/> m,
        /// set with PageUp/PageDown (4 m) and Shift + wheel (1 m) like the working level of the construction kit.
        /// </summary>
        public float HoverHeight { get; private set; }
        public const float HoverStorey = 4;
        // Mast preview: port it would link to, why the nearest port in range is unusable, distance to the nearest port.
        private int statusPort;
        private string statusProblem;
        private float statusDistance = float.MaxValue;
        // Build tier the player picked with U (-1 = follow the network's default) and the licence it was picked under.
        private int chosenTier = -1, chosenLicense = -1;
        private bool gridShown;
        // A choice made this frame (panel click, pad A) never confirms in the same frame.
        private int armedFrame = -1;
        // Grid buildings: the query and check of the last evaluation (confirm sends the same query).
        private BuildQuery gridQuery;
        private BuildCheck gridCheck;
        private bool hasGridCheck;
        private BuildingKind templateKind;
        private System.Func<Transform, Material, Transform> templateBuilder;
        // Moving an existing object.
        private BuildMove moving;
        private int movingBuilding, movingNode, movingRobot;
        private BeamLine movingLine;
        private RobotFleet movingFleet;
        private Transform movingRoot;
        // Construction parts (plan §6): the part, its query and check of the last evaluation, the working level (level of the
        // last aimed surface + the player's level steps) and the quarter turns added with R/Q or the wheel.
        private ModuleKind modulePart = ModuleKind.Floor;
        private ModuleQuery moduleQuery;
        private ModuleCheck moduleCheck;
        private bool hasModuleCheck;
        private int baseLevel, levelOffset, moduleTurns;
        /// <summary>Site <see cref="baseLevel"/> is counted in (-1: none yet, a new one would be founded).</summary>
        private int baseSite = -1;
        private System.Func<Transform, Material, Transform> moduleBuilder;

        /// <summary>Distance (metres) of the ghost from the eye when the aim ray hits nothing: building on into the air.</summary>
        public const float AirDistance = 6;
        /// <summary>
        /// A site founded by a part lies this far above the terrain at the aimed point (metres): its first plate rests on
        /// the ground with its top just above it instead of in the plane of the terrain.
        /// </summary>
        public const float FoundingLift = .15f;
        /// <summary>The player's root sits this far above the feet (capsule centre, RadialPlayer).</summary>
        private const float FeetBelowRoot = 1.1f;
        /// <summary>Ghost template keys of the parts (negative: never a building kind).</summary>
        private const int ModuleTemplateKey = -100;

        public BuildChoice Active { get; private set; }
        public PlacementResult Preview { get; private set; }
        public bool HasTarget { get; private set; }
        public float Yaw { get; private set; }
        public bool Snap { get; private set; } = true;
        /// <summary>Beam port the player aims at (or the mast preview would connect to); 0 = none.</summary>
        public int AimedPort { get; private set; }
        /// <summary>Aimed ground point and normal of the current preview (world).</summary>
        public Vector3 Target { get; private set; }
        public Vector3 TargetNormal { get; private set; }
        /// <summary>Controls of the build mode (action map "Build").</summary>
        public BuildInput Input { get; private set; }
        /// <summary>What is being moved (None while building something new).</summary>
        public BuildMove Moving => moving;
        /// <summary>Id of the grid building being moved (0 = none).</summary>
        public int MovingBuilding => moving == BuildMove.Building ? movingBuilding : 0;
        /// <summary>The active choice snaps to a build site (quarter turns, 2 m cells).</summary>
        public bool IsGrid => BuildChoices.IsGrid(Active);
        /// <summary>Check of the last grid evaluation (valid only while <see cref="IsGrid"/> and a target is aimed).</summary>
        public BuildCheck GridCheck => gridCheck;
        /// <summary>The preview ghost (object probes of the build mode skip it); null before the first preview.</summary>
        internal Transform GhostRoot => ghost ? ghost.transform : null;
        /// <summary>Construction part the <see cref="BuildChoice.Module"/> preview places (kept while the panel is open).</summary>
        public ModuleKind ModulePart => modulePart;
        /// <summary>
        /// Working level of the part preview (1 m steps above the site plane): the level of the last aimed surface (deck top,
        /// side face, terrain; on selecting: the deck the player stands on) plus the steps chosen with PageUp/PageDown (one
        /// storey), Shift + wheel (1 m) or the d-pad.
        /// </summary>
        public int WorkingLevel => Mathf.Clamp(baseLevel + levelOffset, ConstructionCatalog.MinLevel, ConstructionCatalog.MaxLevel);
        /// <summary>Check of the last part evaluation (valid while <see cref="BuildChoice.Module"/> is active and a target is aimed).</summary>
        public ModuleCheck ModuleCheck => moduleCheck;
        /// <summary>The query the last part evaluation used (confirm sends the same).</summary>
        public ModuleQuery ModuleQuery => moduleQuery;

        /// <summary>Robot type the current robot choice places or moves (drill first, then further precision robots).</summary>
        public RobotFleet RobotTarget
        {
            get
            {
                if (moving == BuildMove.Robot) return movingFleet;
                switch (Active)
                {
                    case BuildChoice.GiantRobot: return RobotFleet.Giant;
                    case BuildChoice.Sweeper: return RobotFleet.Sweeper;
                    default: return miner && miner.Robot && miner.Robot.Robot.Placed ? RobotFleet.Precision : RobotFleet.Drill;
                }
            }
        }

        private void Awake()
        {
            miner = GetComponent<EarthMining>();
            player = GetComponent<RadialPlayer>();
            Input = new BuildInput(player ? player.Actions : null);
            templateBuilder = (parent, material) => miner.Buildings ? miner.Buildings.GhostTemplate(templateKind, parent, material) : null;
            moduleBuilder = (parent, material) =>
                ModuleModels.Build(modulePart, parent, material, miner.Elevator ? miner.Elevator.Models : null, false);
        }

        /// <summary>
        /// Starts the preview of a construction part (<see cref="EarthMining.ChooseModule"/>). A new preview starts at the
        /// level of the deck the player stands on (else the ground level of the site) without extra steps or turns; another
        /// part while one is shown keeps level and turns. Returns true when the preview runs.
        /// </summary>
        public bool SelectModule(ModuleKind kind)
        {
            if (ConstructionCatalog.Get(kind) == null) return false;
            bool running = Active == BuildChoice.Module && moving == BuildMove.None;
            modulePart = kind;
            hasModuleCheck = false;
            if (!running)
            {
                levelOffset = 0;
                moduleTurns = 0;
                baseLevel = StartLevel();
            }
            return Select(BuildChoice.Module);
        }

        /// <summary>
        /// Level of the deck under the player's feet (remembered with its site in <see cref="baseSite"/>). Without a deck
        /// there is no working level yet (0, <see cref="baseSite"/> -1): the preview takes it from the aimed ground or,
        /// looking into the air, from the feet and the ground ahead.
        /// </summary>
        private int StartLevel()
        {
            baseSite = -1;
            if (!miner || miner.Sites == null) return 0;
            Vector3 feet = miner.transform.position - miner.transform.up * FeetBelowRoot;
            if (miner.Modules && miner.Modules.DeckUnder(feet + miner.transform.up * .3f, 1.5f, out int deckSite, out int deck))
            {
                baseSite = deckSite;
                return deck;
            }
            return 0;
        }

        /// <summary>The player's feet, planet-local.</summary>
        private Vector3 FeetLocal() =>
            miner.Planet.transform.InverseTransformPoint(miner.transform.position - miner.transform.up * FeetBelowRoot);

        /// <summary>
        /// The site a part aimed at a planet-local point goes to: the existing one, else the one it would found
        /// (neighbours can push that site's origin away; its plane then lies metres off the terrain at the aimed point).
        /// </summary>
        private BuildSite SiteFor(Vector3 aim)
        {
            var sites = miner.Sites;
            int id = sites.Find(aim);
            if (id >= 0 && sites.TryGet(id, out var site)) return site;
            return miner.Modules.Check(new ModuleQuery { Kind = modulePart, Aim = aim }).SiteGrid;
        }

        /// <summary>
        /// Lowest level whose plate top is not below a ground point <paramref name="height"/> above the site plane and not
        /// below the generated terrain two metres ahead of it (the middle of a plate lying in front of the point; the
        /// site plane is tilted against the terrain towards the rim of a site). A plate set without the level keys is
        /// therefore not buried. The terrain ahead is ignored when it is far off the point (pit, cliff).
        /// </summary>
        private int GroundLevel(in BuildSite site, Vector3 point, float height, Vector3 viewLocal)
        {
            Vector3 ahead = Vector3.ProjectOnPlane(viewLocal, site.Up);
            if (ahead.sqrMagnitude > 1e-6f)
            {
                Vector3 n = (point + ahead.normalized * 2).normalized;
                float middle = SurfaceGrid.HeightAbovePlane(site, n * miner.Planet.Earth.SurfaceRadius(n));
                if (Mathf.Abs(middle - height) < 1.5f) height = Mathf.Max(height, middle);
            }
            return Mathf.CeilToInt(height / ConstructionCatalog.LevelStep - .02f);
        }

        /// <summary>Starts (or switches) the build mode; the same choice again cancels it.</summary>
        public void Toggle(BuildChoice choice)
        {
            if (Active == choice && moving == BuildMove.None) { Cancel(); return; }
            Select(choice);
        }

        /// <summary>
        /// Starts the build mode for a choice; the same choice again keeps it running (panel, pad). The elevator is display
        /// only and is refused with a notice. Returns true when the preview runs.
        /// </summary>
        public bool Select(BuildChoice choice)
        {
            if (choice == BuildChoice.None) { Cancel(); return false; }
            if (choice == BuildChoice.ElevatorBase)
            {
                if (miner) miner.Notify(Localization.Text("panel.displayOnly"));
                return false;
            }
            if (moving != BuildMove.None) Cancel();
            armedFrame = Time.frameCount;
            // The controls are live at once (a key pressed right after selecting must count).
            Input.Sync(true);
            if (Active == choice) return true;
            Active = choice;
            if (IsGrid) Yaw = BuildChoices.Turns(Yaw) * 90f;
            if (!ghost) ghost = PlacementGhost.Create(null);
            ghost.Hide();
            hasGridCheck = false;
            if (!IsGrid) HideGrid();
            return true;
        }

        public void Cancel()
        {
            if (moving == BuildMove.Building && movingBuilding != 0 && miner && miner.Buildings) miner.Buildings.CancelMove(movingBuilding);
            moving = BuildMove.None;
            movingBuilding = 0;
            movingLine = null;
            movingRoot = null;
            Active = BuildChoice.None;
            HasTarget = false;
            AimedPort = 0;
            hasGridCheck = false;
            // The part stays chosen: the build panel cancels the preview and brings the same part back when it closes.
            hasModuleCheck = false;
            if (miner && miner.Beams) miner.Beams.PreviewPort = 0;
            if (ghost) ghost.Hide();
            HideGrid();
        }

        // ------------------------------------------------------------------ moving existing objects (M)

        /// <summary>Moves grid building <paramref name="id"/>: it pauses while the ghost is shown; confirm places it, cancel restores it.</summary>
        public bool BeginMoveBuilding(int id)
        {
            if (!miner || !miner.Buildings) return false;
            var hint = miner.Buildings.Hint(id);
            var choice = hint.Valid ? BuildChoices.ForKind(hint.Kind) : BuildChoice.None;
            if (choice == BuildChoice.None) return false;
            Cancel();
            if (!miner.Buildings.BeginMove(id)) return false;
            StartMove(choice, BuildMove.Building, miner.Buildings.RootOf(id));
            movingBuilding = id;
            miner.Notify(Localization.Format("panel.moving", Localization.Text(hint.NameKey)));
            return true;
        }

        /// <summary>Moves node <paramref name="node"/> of a chain (hopper = 0) free of charge.</summary>
        public bool BeginMoveNode(BeamLine line, int node)
        {
            if (!miner || line == null || node < 0 || node >= line.NodeCount) return false;
            Cancel();
            StartMove(BuildChoice.Beam, BuildMove.Node, node < line.NodeRoots.Count ? line.NodeRoots[node] : null);
            movingLine = line;
            movingNode = node;
            miner.Notify(Localization.Format("panel.moving", NodeName(node)));
            return true;
        }

        /// <summary>Moves a robot of a type with its load (only while it does not dig; the host decides).</summary>
        public bool BeginMoveRobot(RobotFleet fleet, int index)
        {
            if (!miner || index < 0 || index >= miner.RobotCount(fleet) && fleet != RobotFleet.Drill) return false;
            if (fleet == RobotFleet.Drill && (!miner.Robot || !miner.Robot.Robot.Placed)) return false;
            Cancel();
            var choice = fleet == RobotFleet.Giant ? BuildChoice.GiantRobot : fleet == RobotFleet.Sweeper ? BuildChoice.Sweeper : BuildChoice.Robot;
            var f = miner.FleetOf(fleet);
            StartMove(choice, BuildMove.Robot, f && index < f.Count ? f.Body(index) : null);
            movingFleet = fleet;
            movingRobot = index;
            miner.Notify(Localization.Format("panel.moving", RobotName(fleet)));
            return true;
        }

        private void StartMove(BuildChoice choice, BuildMove what, Transform root)
        {
            Active = choice;
            moving = what;
            movingRoot = root;
            armedFrame = Time.frameCount;
            Input.Sync(true);
            if (IsGrid) Yaw = 0;
            if (!ghost) ghost = PlacementGhost.Create(null);
            ghost.Hide();
        }

        private static string NodeName(int node) =>
            node == 0 ? Localization.Text("build.hopper") : Localization.Format("build.mast", node);

        private string RobotName(RobotFleet fleet) => fleet == RobotFleet.Giant ? Localization.Text("giant.name")
            : fleet == RobotFleet.Sweeper ? Localization.Text("sweeper.name") : Localization.Text("build.robot");

        // ------------------------------------------------------------------ texts

        /// <summary>Name, build tier (beam) and price of what would be built, for the HUD.</summary>
        public string Title
        {
            get
            {
                if (moving == BuildMove.Building) return Localization.Format("panel.moveTitle", Localization.Text(miner.Buildings.Hint(movingBuilding).NameKey));
                if (moving == BuildMove.Node) return Localization.Format("panel.moveTitle", NodeName(movingNode));
                if (moving == BuildMove.Robot) return Localization.Format("panel.moveTitle", RobotName(movingFleet));
                if (Active == BuildChoice.Module)
                {
                    var part = ConstructionCatalog.Get(modulePart);
                    if (part == null) return string.Empty;
                    return Localization.Format("build.price", Localization.Text(part.NameKey), part.Price) + "  ·  " +
                        Localization.Format("construct.level", WorkingLevel * ConstructionCatalog.LevelStep);
                }
                if (IsGrid)
                {
                    var entry = BuildingCatalog.Get(BuildChoices.KindOf(Active));
                    return Localization.Format("build.price", Localization.Text(entry.NameKey), entry.Price(0));
                }
                switch (Active)
                {
                    case BuildChoice.GiantRobot:
                        return Localization.Format("build.price", Localization.Text("giant.name"), Machines.GiantRobotSpec.Price);
                    case BuildChoice.Sweeper:
                        return Localization.Format("build.price", Localization.Text("sweeper.name"), miner.Sweepers ? miner.Sweepers.Spec.Price : 0);
                    case BuildChoice.Robot:
                        return Localization.Format("build.price", Localization.Text("build.robot"),
                            RobotTarget == RobotFleet.Precision && miner.Precision ? miner.Precision.Spec.Price : miner.Robot.Settings.Price);
                    case BuildChoice.Pump:
                        return Localization.Format("build.price", Localization.Text("building.pump"), miner.Pump ? miner.Pump.Settings.PumpPrice : 0);
                    case BuildChoice.ElevatorBase:
                        return Localization.Text("building.elevatorBase");
                }
                var beams = miner.Beams;
                string name = beams.HasHopper ? Localization.Format("build.mast", beams.MastCount + 1) : Localization.Text("build.hopper");
                return Localization.Format("build.price", name + " " + Localization.Format("beam.tier", BeamTiers.Numeral(beams.BuildTier)),
                    beams.NextPrice);
            }
        }

        /// <summary>Localized state of the preview: the one reason why it is red, or that the site is clear.</summary>
        public string Status
        {
            get
            {
                if (Active == BuildChoice.ElevatorBase) return Localization.Text("panel.displayOnly");
                if (!HasTarget) return Localization.Text("place.noGround");
                if (!Preview.Valid) return Localization.Format(Preview.Reason ?? "place.blocked", Preview.Argument);
                if (Active != BuildChoice.Beam || moving != BuildMove.None || !miner.Beams.HasHopper) return Localization.Text("place.ok");
                var beams = miner.Beams;
                if (statusPort > 0) return Localization.Format("build.portLink", beams.PortMaterial(statusPort).Name());
                if (statusProblem != null) return Localization.Format("build.portUnusable", Localization.Text(statusProblem));
                return statusDistance < float.MaxValue
                    ? Localization.Format("build.portDistance", statusDistance, beams.PortRangeOf(beams.BuildTier))
                    : Localization.Text("place.ok");
            }
        }

        public string Hint
        {
            get
            {
                if (moving != BuildMove.None) return Localization.Text("panel.hintMove");
                if (Active == BuildChoice.Module) return Localization.Text("panel.hintModule");
                if (IsGrid) return Localization.Text("panel.hintGrid");
                if (Active == BuildChoice.Pump) return Localization.Text("panel.hintSite");
                bool beam = Active == BuildChoice.Beam;
                string hint = Localization.Format(beam && miner.Beams.HasHopper ? "build.hintMast" : "build.hint",
                    Localization.Text(Snap ? "settings.on" : "settings.off"));
                // The tier key only matters once a higher tier is licensed.
                if (beam && miner.Beams.License > 0)
                    hint += "   " + Localization.Format("build.hintTier", BeamTiers.Numeral(miner.Beams.BuildTier));
                return hint;
            }
        }

        /// <summary>
        /// Changes whenever <see cref="Title"/>, <see cref="Status"/>, <see cref="Hint"/> or the preview colour would read
        /// differently, so the HUD rebuilds its build line only then (no string work per frame). No allocation.
        /// </summary>
        public int TextSignature
        {
            get
            {
                unchecked
                {
                    int hash = (int)Active + 1;
                    hash = hash * 31 + (int)moving;
                    hash = hash * 31 + (HasTarget ? 1 : 0);
                    hash = hash * 31 + (Preview.Valid ? 1 : 0);
                    hash = hash * 31 + (Preview.Reason != null ? Preview.Reason.GetHashCode() : 0);
                    hash = hash * 31 + ArgumentSignature(Preview.Argument);
                    hash = hash * 31 + statusPort;
                    hash = hash * 31 + (statusProblem != null ? statusProblem.GetHashCode() : 0);
                    hash = hash * 31 + (statusDistance < 1e6f ? Mathf.RoundToInt(statusDistance * 10) : -1);
                    hash = hash * 31 + (Snap ? 1 : 0);
                    if (Active == BuildChoice.Module)
                    {
                        hash = hash * 31 + (int)modulePart;
                        hash = hash * 31 + WorkingLevel;
                    }
                    hash = hash * 31 + Localization.Revision;
                    var beams = miner ? miner.Beams : null;
                    if (beams != null)
                    {
                        hash = hash * 31 + beams.MastCount;
                        hash = hash * 31 + (beams.HasHopper ? 1 : 0);
                        hash = hash * 31 + beams.BuildTier;
                        hash = hash * 31 + beams.License;
                    }
                    if (miner && miner.Robot) hash = hash * 31 + (miner.Robot.Robot.Placed ? 1 : 0);
                    return hash;
                }
            }
        }

        private static int ArgumentSignature(object argument)
        {
            switch (argument)
            {
                case null: return 0;
                case float f: return float.IsNaN(f) || float.IsInfinity(f) ? 7 : Mathf.RoundToInt(f * 10);
                case int i: return i;
                case long l: return (int)l;
                case string s: return s.GetHashCode();
                default: return 1;
            }
        }

        // ------------------------------------------------------------------ frame

        /// <summary>Re-evaluates and shows the preview for the current view without reading input (screenshots, tools).</summary>
        public void Refresh()
        {
            if (Active == BuildChoice.None) return;
            if (!ghost) ghost = PlacementGhost.Create(null);
            KeepTier();
            Evaluate();
            Show();
        }

        /// <summary>Runs one frame of the build mode. Returns true if it consumed the input of this frame.</summary>
        internal bool Tick(bool cancelPressed)
        {
            if (Active == BuildChoice.None) return false;
            if (!ghost) ghost = PlacementGhost.Create(null);
            var mouse = Mouse.current;
            if (cancelPressed || Input.Cancel)
            {
                bool wasMoving = moving != BuildMove.None;
                Cancel();
                miner.Notify(Localization.Text(wasMoving ? "panel.moveCancelled" : "build.cancelled"));
                return true;
            }
            float scroll = mouse?.scroll.ReadValue().y ?? 0;
            if (Active == BuildChoice.Module) ReadModuleInput(scroll);
            else if (HoverPreview && ReadHoverInput(scroll)) { }
            else
            {
                float step = BuildChoices.YawStep(Active);
                if (scroll > 0 || Input.RotateRight) Yaw += step;
                if (scroll < 0 || Input.RotateLeft) Yaw -= step;
                Yaw = Mathf.Repeat(Yaw, 360);
            }
            if (Input.Snap) Snap = !Snap;
            // U (pad: d-pad right, the build tool's option button) cycles the beam build tier within the licence.
            if (Active == BuildChoice.Beam && moving == BuildMove.None && Input.Tier) CycleTier();
            KeepTier();
            Evaluate();
            Show();
            // A choice made in this frame (panel click or pad A) does not build at once.
            bool confirm = Input.Confirm && Time.frameCount > armedFrame;
            if (Active == BuildChoice.Module)
            {
                if (confirm && HasTarget)
                {
                    // The preview stays for the next part (like masts); the host re-checks a guest's request.
                    if (!Preview.Valid) miner.Notify(Status);
                    else if (hasModuleCheck && miner.Modules) miner.Modules.TryPlace(moduleQuery, out _);
                }
                return true;
            }
            if (confirm && HasTarget)
            {
                if (!Preview.Valid) miner.Notify(Status);
                else Confirm();
            }
            else if (confirm && Active == BuildChoice.ElevatorBase) miner.Notify(Status);
            return true;
        }

        /// <summary>
        /// Next beam build tier within the licence (Mk I → … → licensed tier → Mk I). Without a licence beyond Mk I it
        /// names the licence that is missing. Price, reach circle and port range of the preview follow the tier. The
        /// cycle stays with the standing tiers (Mk I–III): the hover node Mk IV has its own card (#197).
        /// </summary>
        public void CycleTier()
        {
            var beams = miner ? miner.Beams : null;
            if (beams == null) return;
            if (beams.License <= BeamTiers.MkI)
            {
                miner.Notify(Localization.Format("beam.licenseNeeded", BeamTiers.Numeral(BeamTiers.MkII)));
                return;
            }
            int top = Mathf.Min(beams.License, BeamTiers.MkIII);
            int next = beams.BuildTier >= top ? BeamTiers.MkI : beams.BuildTier + 1;
            chosenTier = next;
            chosenLicense = beams.License;
            beams.BuildTier = next;
            miner.Notify(Localization.Format("build.tierChosen", BeamTiers.Numeral(next), beams.RangeOf(next), beams.NextPrice));
        }

        /// <summary>
        /// Keeps the tier the player picked. A guest's network replica resets its build tier with every host update, and
        /// a newly bought licence selects the new best tier (the pick is dropped then).
        /// </summary>
        private void KeepTier()
        {
            var beams = miner ? miner.Beams : null;
            if (beams == null || chosenTier < 0) return;
            if (beams.License != chosenLicense)
            {
                chosenTier = -1;
                return;
            }
            if (beams.BuildTier != Mathf.Min(chosenTier, beams.License)) beams.BuildTier = chosenTier;
        }

        /// <summary>Nearest hit of the view ray, skipping the object being moved (no allocation).</summary>
        private bool Cast(Transform view, float reach, out RaycastHit best)
        {
            if (!Physics.Raycast(view.position, view.forward, out best, reach, ~Planets.Placement.PhysicsLayers.SeeThrough, QueryTriggerInteraction.Ignore)) return false;
            if (!Skipped(best.collider)) return true;
            // Rare: the object being moved (or the ghost) is in front: take the nearest other hit.
            int count = Physics.RaycastNonAlloc(view.position, view.forward, hits, reach, ~Planets.Placement.PhysicsLayers.SeeThrough, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (Skipped(hit.collider) || hit.distance >= nearest) continue;
                nearest = hit.distance;
                best = hit;
                found = true;
            }
            return found;
        }

        private bool Skipped(Collider collider) =>
            (movingRoot && collider.transform.IsChildOf(movingRoot)) || (ghost && collider.transform.IsChildOf(ghost.transform));

        private bool OnPlanet(in RaycastHit hit) => hit.collider.GetComponentInParent<Voxel.VoxelPlanet>() == miner.Planet;

        private bool OnModule(in RaycastHit hit) => miner.Modules && miner.Modules.ModuleOf(hit.collider) > 0;

        /// <summary>True while the beam preview builds or moves a hover node (Mk IV): the height controls apply.</summary>
        public bool HoverPreview => Active == BuildChoice.Beam && miner && miner.Beams &&
            (moving == BuildMove.Node ? movingLine != null && BeamTiers.Hovers(movingLine.Tier(movingNode))
                : moving == BuildMove.None && BeamTiers.Hovers(miner.Beams.BuildTier));

        /// <summary>
        /// Hover height input (#197): Shift + wheel 1 m, PageUp/PageDown (pad d-pad) <see cref="HoverStorey"/> m, clamped to
        /// 0–<see cref="BeamTiers.HoverMaxHeight"/>. Returns true when the wheel was used for the height (no turn then).
        /// </summary>
        private bool ReadHoverInput(float scroll)
        {
            var keys = Keyboard.current;
            bool shift = keys != null && (keys.leftShiftKey.isPressed || keys.rightShiftKey.isPressed);
            float height = HoverHeight;
            if (shift && scroll > 0) height += 1;
            else if (shift && scroll < 0) height -= 1;
            if (Input.LevelUp) height += HoverStorey;
            if (Input.LevelDown) height -= HoverStorey;
            SetHoverHeight(height);
            return shift && scroll != 0;
        }

        /// <summary>Sets the hover height (clamped); names the new height in the HUD when it changed.</summary>
        public void SetHoverHeight(float height)
        {
            height = Mathf.Clamp(Mathf.Round(height), 0, BeamTiers.HoverMaxHeight);
            if (Mathf.Approximately(height, HoverHeight)) return;
            HoverHeight = height;
            if (miner) miner.Notify(Localization.Format("build.hoverHeight", height));
        }

        /// <summary>
        /// The hover node card (#197) picks Mk IV as the build tier; the hopper and mast cards leave Mk IV for the best
        /// standing tier below it, so a normal mast never hovers by accident.
        /// </summary>
        public void ChooseHover(bool hover)
        {
            var beams = miner ? miner.Beams : null;
            if (beams == null) return;
            if (hover)
            {
                chosenTier = BeamTiers.MkIV;
                chosenLicense = beams.License;
                beams.BuildTier = BeamTiers.MkIV;
                return;
            }
            if (!BeamTiers.Hovers(beams.BuildTier)) return;
            chosenTier = Mathf.Min(BeamTiers.MkIII, beams.License);
            chosenLicense = beams.License;
            beams.BuildTier = chosenTier;
        }

        // ------------------------------------------------------------------ construction parts (plan §6)

        /// <summary>
        /// Turns and working level of the part preview: R/Q (pad RB/LB) and the wheel turn by quarter turns, Shift + wheel
        /// steps the level by 1 m, PageUp/PageDown (pad d-pad up/down in the build map) by one storey.
        /// </summary>
        private void ReadModuleInput(float scroll)
        {
            var keys = Keyboard.current;
            bool shift = keys != null && (keys.leftShiftKey.isPressed || keys.rightShiftKey.isPressed);
            int level = levelOffset;
            if (shift && scroll > 0) level += 1;
            else if (shift && scroll < 0) level -= 1;
            if (Input.LevelUp) level += ConstructionCatalog.Storey;
            if (Input.LevelDown) level -= ConstructionCatalog.Storey;
            // Keep the working level inside the allowed range (the offset never runs away beyond it).
            int lowest = ConstructionCatalog.MinLevel - baseLevel, highest = ConstructionCatalog.MaxLevel - baseLevel;
            levelOffset = Mathf.Clamp(level, lowest, highest);
            if ((!shift && scroll > 0) || Input.RotateRight) moduleTurns++;
            if ((!shift && scroll < 0) || Input.RotateLeft) moduleTurns--;
            moduleTurns &= 3;
            Yaw = moduleTurns * 90f;
        }

        /// <summary>
        /// Part preview: the aimed surface sets the working level and the aimed point. The top of a part → its height (a wall
        /// top is the next storey, a deck top its own level); a side face → the neighbour cell at that part's level, a
        /// plate there grows away from it; terrain or anything else → the first level at or above the hit
        /// (<see cref="GroundLevel"/>; a new site is founded <see cref="FoundingLift"/> above it); nothing within reach →
        /// <see cref="AirDistance"/> ahead on the working level, so one builds on into the air from a deck. Without a
        /// working level of that site (no deck under the feet, no surface aimed) it is the higher of the player's feet
        /// and the ground below that point, and a new site is founded on that ground.
        /// The registry checks with the host's pure rule (<see cref="ModuleRules.Check"/>). No allocation.
        /// </summary>
        private void EvaluateModule()
        {
            var registry = miner.Modules;
            var sites = miner.Sites;
            var entry = ConstructionCatalog.Get(modulePart);
            if (!registry || sites == null || entry == null)
            {
                Preview = PlacementResult.Invalid("place.invalid");
                return;
            }
            var view = miner.View.transform;
            var planet = miner.Planet.transform;
            Vector3 viewLocal = planet.InverseTransformDirection(view.forward);
            Vector3 aim;
            // Direction the floor-slot footprint is turned away from (default: it faces the viewer and grows away from him).
            Vector3 facing = viewLocal;
            if (Cast(view, EarthMining.BuildReach, out var hit))
            {
                Vector3 local = planet.InverseTransformPoint(hit.point);
                Vector3 normal = planet.InverseTransformDirection(hit.normal);
                int aimed = registry.ModuleOf(hit.collider);
                aim = local;
                if (aimed > 0 && registry.Ledger.TryGet(aimed, out var module) && sites.TryGet(module.Address.Site, out var site))
                {
                    float up = Vector3.Dot(normal, site.Up);
                    float height = SurfaceGrid.HeightAbovePlane(site, local);
                    if (up > .7f) baseLevel = Mathf.RoundToInt(height / ConstructionCatalog.LevelStep);
                    else if (up < -.7f) baseLevel = Mathf.RoundToInt(height / ConstructionCatalog.LevelStep) - ConstructionCatalog.Storey;
                    else
                    {
                        // Side face: just outside it, in the neighbour cell, at the level of the part that was hit.
                        Vector3 side = Vector3.ProjectOnPlane(normal, site.Up);
                        if (side.sqrMagnitude > 1e-6f)
                        {
                            side.Normalize();
                            aim = local + side * .05f;
                            facing = side;
                        }
                        baseLevel = module.Address.Level;
                    }
                    baseSite = module.Address.Site;
                }
                else
                {
                    baseSite = sites.Find(local);
                    // A site founded here lies just above the aimed ground, so that its first plate rests on it.
                    if (baseSite < 0) aim = local + local.normalized * FoundingLift;
                    var ground = SiteFor(aim);
                    baseLevel = GroundLevel(ground, local, SurfaceGrid.HeightAbovePlane(ground, local), viewLocal);
                }
                Target = hit.point;
                TargetNormal = hit.normal;
            }
            else
            {
                Target = view.position + view.forward * AirDistance;
                TargetNormal = Vector3.zero;
                aim = planet.InverseTransformPoint(Target);
                int id = sites.Find(aim);
                Vector3 down = aim.normalized;
                Vector3 below = down * miner.Planet.Earth.SurfaceRadius(down);
                // No site in the air: the new one is founded on the terrain below the point.
                if (id < 0) aim = below + down * FoundingLift;
                if (id < 0 || id != baseSite)
                {
                    // No working level from a deck or an aimed surface of this site: the higher of the player's feet and
                    // the ground below the point (followed every frame, so it goes along while he walks).
                    var ground = SiteFor(aim);
                    float feet = SurfaceGrid.HeightAbovePlane(ground, FeetLocal());
                    float terrain = SurfaceGrid.HeightAbovePlane(ground, below);
                    baseLevel = feet >= terrain ? Mathf.CeilToInt(feet / ConstructionCatalog.LevelStep - .02f)
                        : GroundLevel(ground, below, terrain, viewLocal);
                }
            }
            levelOffset = Mathf.Clamp(levelOffset, ConstructionCatalog.MinLevel - baseLevel, ConstructionCatalog.MaxLevel - baseLevel);
            int level = WorkingLevel;
            // Floor-slot turns: facing the viewer (or away from the aimed side face) plus R/Q; edge and corner parts derive theirs.
            int turns = moduleTurns;
            int siteId = sites.Find(aim);
            if (entry.Slot == ModuleSlot.Floor && siteId >= 0 && sites.TryGet(siteId, out var frame))
                turns = (SurfaceGrid.TurnsFacing(frame, facing) + moduleTurns) & 3;
            moduleQuery = new ModuleQuery { Kind = modulePart, Aim = aim, Turns = turns, Level = level };
            moduleCheck = registry.Check(moduleQuery);
            hasModuleCheck = true;
            HasTarget = true;
            var result = new PlacementResult { Valid = moduleCheck.Valid, Reason = moduleCheck.Reason, Argument = moduleCheck.Argument };
            if (moduleCheck.HasPose)
                result.Pose = new Pose(planet.TransformPoint(moduleCheck.Position), planet.rotation * moduleCheck.Rotation);
            Preview = result;
        }

        private void Evaluate()
        {
            HasTarget = false;
            AimedPort = 0;
            statusPort = 0;
            statusProblem = null;
            statusDistance = float.MaxValue;
            hasGridCheck = false;
            airTarget = false;
            if (miner.Beams) miner.Beams.PreviewPort = 0;
            if (Active == BuildChoice.ElevatorBase) { Preview = PlacementResult.Invalid("panel.displayOnly"); return; }
            if (Active == BuildChoice.Pump) { EvaluatePump(); return; }
            if (Active == BuildChoice.Module) { EvaluateModule(); return; }
            if (IsGrid) { EvaluateGrid(); return; }
            var view = miner.View.transform;
            bool mast = Active == BuildChoice.Beam && moving == BuildMove.None && miner.Beams.HasHopper;
            // Ports sit high on the platform rim: look further for them than for the ground.
            bool hitSomething = Cast(view, mast ? PortAimReach : EarthMining.BuildReach, out var hit);
            int port = mast && hitSomething ? PortOf(hit.collider) : 0;
            if (port == 0 && hitSomething && hit.distance > EarthMining.BuildReach) hitSomething = false;
            airTarget = !hitSomething && mast;
            if (!hitSomething && !airTarget) return;
            if (port > 0)
            {
                // Aiming at a port snaps the mast onto a free site in front of it (Weiterentwicklung von PlanIntakeMast).
                AimedPort = port;
                miner.Beams.PreviewPort = port;
                Preview = miner.Beams.PlanPortMast(port, view.position + view.forward * EarthMining.BuildReach, view.position,
                    EarthMining.BuildReach, Yaw, out var site, out var siteNormal);
                Target = site;
                TargetNormal = siteNormal;
                HasTarget = true;
                EvaluatePortStatus();
                return;
            }
            // Decks of the construction kit carry hoppers and masts (BuildGround); robots stay on natural ground.
            bool onDeck = hitSomething && OnModule(hit);
            if (hitSomething && !onDeck && !OnPlanet(hit)) return;
            if (onDeck && Active != BuildChoice.Beam)
            {
                Target = hit.point;
                TargetNormal = hit.normal;
                HasTarget = true;
                Preview = PlacementResult.Invalid("place.deckOnly");
                return;
            }
            Vector3 target = airTarget ? view.position + view.forward * (EarthMining.BuildReach * .65f) : hit.point;
            Vector3 normal = airTarget ? Vector3.zero : hit.normal;
            if (mast && Snap && !airTarget) SnapToRange(ref target, ref normal);
            // Hover node: the anchor floats the chosen height above the aimed ground (the network checks the hover rule).
            if (HoverPreview && !airTarget && HoverHeight > 0)
                target += Planets.RadialGravity.Up(target, miner.Planet.transform.position) * HoverHeight;
            Target = target;
            TargetNormal = normal;
            HasTarget = true;
            Preview = Plan(target, Yaw, normal, view.position, EarthMining.BuildReach);
            EvaluatePortStatus();
            if (mast && Preview.Valid) miner.Beams.PreviewPort = statusPort;
        }

        /// <summary>Grid building: the registry's preview (same rule as the host) at the aimed ground point.</summary>
        private void EvaluateGrid()
        {
            var view = miner.View.transform;
            // Terrain or the deck of a construction part (the rule decides whether the building may stand there).
            if (!miner.Buildings || !Cast(view, EarthMining.BuildReach, out var hit) || !(OnPlanet(hit) || OnModule(hit)))
            {
                Preview = PlacementResult.Invalid("place.noGround");
                return;
            }
            var planet = miner.Planet.transform;
            Target = hit.point;
            TargetNormal = hit.normal;
            HasTarget = true;
            gridQuery = new BuildQuery
            {
                Kind = BuildChoices.KindOf(Active),
                Aim = planet.InverseTransformPoint(hit.point),
                View = planet.InverseTransformDirection(view.forward),
                Turns = BuildChoices.Turns(Yaw),
                MovingId = moving == BuildMove.Building ? movingBuilding : 0
            };
            gridCheck = miner.Buildings.Preview(gridQuery);
            hasGridCheck = true;
            var result = gridCheck.Placement;
            result.Valid = gridCheck.Valid;
            result.Reason = gridCheck.Reason;
            result.Argument = gridCheck.Argument;
            result.Pose = gridCheck.HasPose ? gridCheck.Pose : default;
            Preview = result;
        }

        /// <summary>The pump stands on its fixed site at the lake: the preview shows it there and says what is missing.</summary>
        private void EvaluatePump()
        {
            var pump = miner.Pump;
            if (!pump || pump.Pump == null) { Preview = PlacementResult.Invalid("place.invalid"); return; }
            var site = pump.transform;
            Target = site.position;
            TargetNormal = site.up;
            HasTarget = true;
            var result = new PlacementResult { Valid = true, Pose = new Pose(site.position, site.rotation), Contacts = 1 };
            float distance = Vector3.Distance(miner.View.transform.position, site.position);
            if (pump.Pump.Built) result = Reject(result, "place.limit", 1);
            else if (!pump.Unlocked) result = Reject(result, "place.lockedAfter", pump.Settings.UnlockAfterContracts);
            else if (miner.Elevator.Freight.Credits < pump.Settings.PumpPrice) result = Reject(result, "place.credits", pump.Settings.PumpPrice);
            else if (distance > EarthMining.InteractReach + 2) result = Reject(result, "panel.pumpWalk", Mathf.RoundToInt(distance));
            Preview = result;
        }

        private static PlacementResult Reject(PlacementResult result, string reason, object argument)
        {
            result.Valid = false;
            result.Reason = reason;
            result.Argument = argument;
            return result;
        }

        /// <summary>For a valid mast preview: the port it would link to, or why not (status line); once per evaluation.</summary>
        private void EvaluatePortStatus()
        {
            if (!HasTarget || !Preview.Valid || Active != BuildChoice.Beam || moving != BuildMove.None || !miner.Beams.HasHopper) return;
            var beams = miner.Beams;
            statusPort = beams.BestPort(Preview.Pose.position, beams.Active, AimedPort, out statusProblem, out statusDistance);
        }

        /// <summary>How far the build ray looks for a beam port on the platform rim.</summary>
        public const float PortAimReach = 24;

        /// <summary>Port index of a collider (COL_Port_XX or anything under SE_Port_XX), 0 for anything else.</summary>
        private static int PortOf(Collider collider)
        {
            for (var t = collider.transform; t; t = t.parent)
            {
                var part = t.GetComponent<Art.ModelPart>();
                if (part && part.Port > 0) return part.Port;
            }
            return 0;
        }

        /// <summary>Same evaluation the host runs for a guest request (free devices and moves).</summary>
        internal PlacementResult Plan(Vector3 target, float yaw, Vector3 normal, Vector3 viewer, float reach)
        {
            // Hoppers and masts check the height limit in the network's own rules; robots here (rule 7).
            if (moving == BuildMove.Node) return miner.Beams.PlanMove(movingLine, movingNode, target, yaw, normal, viewer, reach);
            if (moving == BuildMove.Robot)
            {
                if (movingFleet == RobotFleet.Drill) return WithinHeight(miner.Robot.PlanMove(target, yaw, normal, viewer, reach));
                var fleet = miner.FleetOf(movingFleet);
                return fleet ? WithinHeight(fleet.PlanMove(movingRobot, target, yaw, normal, viewer, reach)) : PlacementResult.Invalid("place.blocked");
            }
            switch (Active)
            {
                case BuildChoice.GiantRobot: return WithinHeight(miner.Fleet.Plan(target, yaw, normal, viewer, reach));
                case BuildChoice.Sweeper: return WithinHeight(miner.Sweepers.Plan(target, yaw, normal, viewer, reach));
                case BuildChoice.Robot:
                    return WithinHeight(RobotTarget == RobotFleet.Precision ? miner.Precision.Plan(target, yaw, normal, viewer, reach)
                        : miner.Robot.Plan(target, yaw, normal, viewer, reach));
                default: return miner.Beams.Plan(target, yaw, normal, viewer, reach, airTarget);
            }
        }

        /// <summary>A valid robot placement refused with <c>place.tooHigh</c> when its box would reach above the height limit.</summary>
        private PlacementResult WithinHeight(PlacementResult result)
        {
            if (!result.Valid) return result;
            var robot = moving == BuildMove.Robot ? movingFleet
                : Active == BuildChoice.GiantRobot ? RobotFleet.Giant
                : Active == BuildChoice.Sweeper ? RobotFleet.Sweeper : RobotTarget;
            var fleet = miner.FleetOf(robot);
            var placeable = robot == RobotFleet.Giant ? PlaceableKind.GiantRobot : fleet ? fleet.Spec.Placeable : PlaceableKind.DrillRobot;
            string reason = miner.HeightProblem(result, miner.Placement.Catalog.Footprint(placeable), out object argument);
            return reason != null ? Reject(result, reason, argument) : result;
        }

        /// <summary>
        /// Pulls a mast that would be out of range onto the range circle of the last node (or out of its spacing). The
        /// reach is the one of the last node's tier (<see cref="BeamNetwork.NextRange"/>).
        /// </summary>
        private void SnapToRange(ref Vector3 target, ref Vector3 normal)
        {
            var beams = miner.Beams;
            Vector3 last = beams.LastFoot;
            Vector3 centre = miner.Planet.transform.position;
            Vector3 up = (last - centre).normalized;
            Vector3 along = Vector3.ProjectOnPlane(target - last, up);
            float distance = along.magnitude;
            if (distance < .01f) return;
            float wanted = Mathf.Clamp(distance, beams.Settings.MinimumSpacing + .2f, beams.NextRange - .3f);
            if (Mathf.Approximately(wanted, distance)) return;
            Vector3 guess = last + along / distance * wanted;
            Vector3 radial = (guess - centre).normalized;
            if (miner.Placement.BuildGround.Cast(guess + radial * 6, -radial, 14, out float d, out var n))
            {
                Vector3 snapped = guess + radial * 6 - radial * d;
                // Snap only within the player's reach; otherwise the preview explains the range problem itself.
                if (Vector3.Distance(miner.View.transform.position, snapped) > EarthMining.BuildReach) return;
                target = snapped;
                normal = n;
            }
        }

        /// <summary>
        /// Pose the ghost stands on: the evaluated pose when the check produced one (also for most rejections), else the
        /// aimed point, upright on the radial up with the current yaw (wall, ceiling, reach, no ground).
        /// </summary>
        private PlacementResult ShownResult()
        {
            var shown = Preview;
            if (PlacementGhost.HasPose(shown)) return shown;
            Vector3 centre = miner.Planet.transform.position;
            shown.Pose = new Pose(Target, PlacementService.Frame(Target, centre, miner.Planet.transform.forward, Yaw));
            shown.Contacts = 0;
            shown.FoundationDepth = 0;
            return shown;
        }

        private void Show()
        {
            if (!HasTarget) { ghost.Hide(); HideGrid(); return; }
            var models = miner.Elevator.Models;
            var catalog = miner.Placement.Catalog;
            Vector3 centre = miner.Planet.transform.position;
            if (Active == BuildChoice.Module)
            {
                // The real part model (no colliders), tinted green or red; the build grid of its site around it.
                ghost.ShowTemplate(ModuleTemplateKey - (int)modulePart, moduleBuilder, models);
                ghost.Pose(ShownResult(), null);
                ghost.HideCircle();
                ghost.HideLink();
                ghost.HideArea();
                if (hasModuleCheck && moduleCheck.HasPose) ShowGrid(moduleCheck.SiteGrid, miner.Planet.transform.localToWorldMatrix);
                else HideGrid();
                return;
            }
            if (IsGrid)
            {
                var kind = BuildChoices.KindOf(Active);
                templateKind = kind;
                ghost.ShowTemplate((int)kind, templateBuilder, models);
                ghost.Pose(ShownResult(), BuildingCatalog.Get(kind).Footprint);
                ghost.HideCircle();
                ghost.HideLink();
                ghost.HideArea();
                if (hasGridCheck && gridCheck.HasSite) ShowGrid(gridCheck.Site, miner.Planet.transform.localToWorldMatrix);
                else HideGrid();
                return;
            }
            HideGrid();
            if (Active == BuildChoice.Pump)
            {
                ghost.Show(Art.GameModel.Pump, models);
                ghost.Pose(ShownResult(), catalog.Footprint(PlaceableKind.Pump));
                ghost.HideLink();
                ghost.HideArea();
                ghost.Circle(Target, miner.Pump.Settings.UnloadRange, centre);
                return;
            }
            var shown = ShownResult();
            Vector3 foot = shown.Pose.position;
            if (Active == BuildChoice.Beam)
            {
                bool hopper = moving == BuildMove.Node ? movingNode == 0 : !miner.Beams.HasHopper;
                bool hovers = HoverPreview;
                ghost.Show(hopper ? (hovers ? Art.GameModel.HoverHopper : Art.GameModel.BeamHopper)
                    : hovers ? Art.GameModel.HoverNode : Art.GameModel.TractorMast, models);
                ghost.Pose(shown, catalog.Footprint(hopper ? PlaceableKind.BeamHopper : PlaceableKind.TractorMast), airTarget || hovers);
                ghost.HideArea();
                var beams = miner.Beams;
                if (moving == BuildMove.None && beams.HasHopper)
                {
                    ghost.Circle(beams.LastFoot, beams.NextRange, centre);
                    int port = Preview.Valid ? statusPort : 0;
                    ghost.Link(beams.Orb(beams.MastCount), beams.MastEmitter(foot), port > 0 ? beams.PortPoint(port) : (Vector3?)null);
                }
                else
                {
                    ghost.HideCircle();
                    ghost.HideLink();
                }
                return;
            }
            // Robots: model, work area and the unload circle around the stand (robots unload from there).
            var robot = RobotTarget;
            var fleet = miner.FleetOf(robot);
            var model = robot == RobotFleet.Giant ? Art.GameModel.MiningMech : fleet ? fleet.Spec.Model : Art.GameModel.DrillRobot;
            var placeable = robot == RobotFleet.Giant ? PlaceableKind.GiantRobot : fleet ? fleet.Spec.Placeable : PlaceableKind.DrillRobot;
            ghost.Show(model, models);
            ghost.Pose(shown, catalog.Footprint(placeable));
            ghost.HideLink();
            if (fleet)
            {
                var cell = fleet.AreaCell(foot);
                fleet.AreaCorners(cell, corners);
                ghost.Circle(fleet.StandPoint(cell), fleet.Spec.UnloadRange, centre);
            }
            else
            {
                var cell = miner.Robot.AreaCell(foot);
                miner.Robot.AreaCorners(cell, corners);
                ghost.Circle(miner.Robot.StandPoint(cell), miner.Robot.Settings.UnloadRange, centre);
            }
            ghost.Area(corners);
        }

        private void Confirm()
        {
            var view = miner.View.transform;
            if (Active == BuildChoice.Module) return; // Tick places parts itself (the preview stays).
            if (IsGrid) { ConfirmGrid(); return; }
            switch (Active)
            {
                case BuildChoice.Pump:
                    if (miner.Crew.IsGuest)
                    {
                        miner.Crew.Request("pump", 0);
                        miner.Notify(Localization.Text("place.sentToHost"));
                    }
                    else miner.Notify(miner.Pump.Use(miner.Inventory));
                    Cancel();
                    return;
                case BuildChoice.ElevatorBase:
                    return;
            }
            if (moving == BuildMove.Node)
            {
                if (miner.MoveBeamNode(movingLine, movingNode, Target, Yaw, TargetNormal)) Cancel();
                return;
            }
            if (moving == BuildMove.Robot)
            {
                if (miner.MoveRobot(movingFleet, movingRobot, Target, Yaw, TargetNormal)) Cancel();
                return;
            }
            if (Active == BuildChoice.Sweeper || (Active == BuildChoice.Robot && RobotTarget == RobotFleet.Precision))
            {
                // Further precision robots and sweepers: one machine per placement (a guest asks the host).
                if (miner.PlaceRobot(RobotTarget, Target, Yaw, TargetNormal)) Cancel();
                return;
            }
            if (miner.Crew.IsGuest && Active == BuildChoice.GiantRobot)
            {
                miner.Crew.RequestPlacement("giant_robot_place", Target, Yaw, TargetNormal);
                miner.Notify(Localization.Text("place.sentToHost"));
                return;
            }
            if (Active == BuildChoice.GiantRobot)
            {
                // A giant robot is a single machine per placement: the mode closes after building.
                if (!miner.Fleet.TryPlace(Target, out var refused, Yaw, TargetNormal, view.position, EarthMining.BuildReach)) { miner.Notify(refused); return; }
                miner.Notify(Localization.Text("giant.placed"));
                Cancel();
                return;
            }
            if (miner.Crew.IsGuest)
            {
                miner.Crew.RequestPlacement(Active == BuildChoice.Robot ? "robot_place" : airTarget ? "build_air" : "build", Target, Yaw, TargetNormal, AimedPort);
                miner.Notify(Localization.Text("place.sentToHost"));
                return;
            }
            string name = Active == BuildChoice.Robot ? Localization.Text("build.robot")
                : miner.Beams.HasHopper ? Localization.Format("build.mast", miner.Beams.MastCount + 1) : Localization.Text("build.hopper");
            bool built = Active == BuildChoice.Robot
                ? miner.Robot.TryPlace(Target, out var reason, Yaw, TargetNormal, view.position, EarthMining.BuildReach)
                : miner.Beams.TryBuild(Target, miner.Elevator.Freight, out reason, Yaw, TargetNormal, view.position, EarthMining.BuildReach, airTarget, AimedPort);
            if (!built) { miner.Notify(reason); return; }
            var line = miner.Beams.StatusLine;
            bool linked = Active == BuildChoice.Beam && line != null && line.MastCount > 0 && miner.Beams.IsConnected(line) && miner.Beams.Active == null;
            miner.Notify(Active == BuildChoice.Robot ? Localization.Text("build.robotPlaced")
                : linked ? Localization.Format("build.portConnected", miner.Beams.PortMaterial(line.Port).Name())
                : Localization.Format("build.built", name));
            // The robot is a single machine; the beam chain usually grows mast by mast, so its mode stays open.
            if (Active == BuildChoice.Robot) Cancel();
        }

        /// <summary>Grid building: builds or moves through the registry (the host re-runs the same check); the mode closes.</summary>
        private void ConfirmGrid()
        {
            var buildings = miner.Buildings;
            if (moving == BuildMove.Building)
            {
                int id = movingBuilding;
                if (buildings.TryMove(id, gridQuery, out _))
                {
                    // Placed: nothing to restore on cancel.
                    movingBuilding = 0;
                    Cancel();
                }
                // A refused move ends the building's moving state; the mode keeps the ghost, so mark it again.
                else buildings.BeginMove(id);
                return;
            }
            if (buildings.TryPlace(gridQuery, out _)) Cancel();
        }

        // ------------------------------------------------------------------ build grid display

        /// <summary>
        /// Shows the grid lines of a build site on the terrain (<see cref="GridOverlay"/>, EarthTerrain.shader) around the
        /// aimed point, or around the eye while nothing is aimed. <paramref name="planetToWorld"/> is the planet's
        /// local-to-world matrix (sites are stored planet-local). Global shader values only: no raycast, no allocation.
        /// </summary>
        public void ShowGrid(in BuildSite site, Matrix4x4 planetToWorld)
        {
            Vector3 focus = HasTarget ? Target : miner && miner.View ? miner.View.transform.position : planetToWorld.MultiplyPoint3x4(site.Origin);
            GridOverlay.Show(SurfaceGrid.ShaderFrame(site, planetToWorld), focus);
            gridShown = true;
        }

        /// <summary>Hides the build grid again (also on cancel); nothing happens when it is not shown.</summary>
        public void HideGrid()
        {
            if (!gridShown) return;
            GridOverlay.Hide();
            gridShown = false;
        }

        private void OnDisable() => Cancel();

        private void OnDestroy()
        {
            HideGrid();
            Input?.Dispose();
            if (ghost) Destroy(ghost.gameObject);
        }
    }
}
