using System;
using System.Collections.Generic;
using PlanetHarvest.Art;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Progression;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Machines
{
    /// <summary>
    /// Scene side of a fleet of stroke robots of one catalog type (<see cref="Spec"/>): the giant mining robots (default,
    /// up to <see cref="GiantRobotSpec.FleetLimit"/>), and with another spec the area sweepers and the further precision
    /// robots. Placement through the shared rules, body, work-area outline, status light and automatic unloading into
    /// nearby beam hoppers. Digging runs as scheduled excavation jobs (<see cref="ExcavationScheduler"/>), also far from
    /// every player (the cells are booked at once; meshing happens when someone comes near). The host simulates; a guest
    /// shows the replicated state.
    /// </summary>
    public sealed class GiantRobotFleet : MonoBehaviour
    {
        private static readonly int TintId = Shader.PropertyToID("_Tint");
        private static readonly Color Mint = new Color(.38f, .84f, .68f), Amber = new Color(1f, .72f, .2f),
            Blue = new Color(.35f, .55f, 1f), Grey = new Color(.55f, .55f, .55f), Orange = new Color(.98f, .6f, .16f),
            Violet = new Color(.62f, .38f, .95f);

        private sealed class Unit
        {
            public GiantRobot Robot;
            public Transform Body;
            public Renderer Lamp;
            public Collider Hit;
            public readonly List<GameObject> Outline = new List<GameObject>(12);
            public RobotWorkArea OutlinedArea;
            public bool Outlined, Snapped;
            public int DustStrokes;
            public float Walk;
        }

        private readonly List<Unit> units = new List<Unit>(GiantRobotSpec.FleetLimit);
        private readonly Vector3[] areaCorners = new Vector3[8];
        private VoxelPlanet planet;
        private EarthFreight wallet;
        private BeamNetwork beams;
        private ExcavationScheduler scheduler;
        private Predicate<Vector3Int> foundation;
        private Func<Vector3, bool> nearBase;
        private PlanetPlacement placement;
        private Func<PlacementResult, PlacementResult> rule, moveRule;
        private ModelLibrary models;
        private Material finish;
        private MaterialPropertyBlock tint;
        private MiningDebris dust;
        private Func<ExcavationJob, bool> enqueue;
        private Func<Vector3Int, MaterialId> materialAt;
        private float nextUnload, nextTakerCheck;
        private Vector3 takerAt;
        private Func<MaterialId, bool> takes;
        private RobotSpec spec = RobotCatalog.Giant;
        private int plannedWidth = GiantRobotSpec.Width, plannedLength = GiantRobotSpec.Length, plannedDepth = GiantRobotSpec.Depth;
        private int plannedFilter;
        private int moving = -1;

        /// <summary>Guest machine: shows the host's fleet, never digs or books.</summary>
        public bool Replica { get; set; }
        /// <summary>Further takers next to the beam hoppers (buffer store …); null = beam hoppers only.</summary>
        public IRobotTaker ExtraTaker { get; set; }
        /// <summary>Robot type of this fleet (giant by default).</summary>
        public RobotSpec Spec => spec;
        /// <summary>Robot depot level 0–2, set from outside (limit and hardness); 0 = no depot.</summary>
        public int DepotLevel { get; set; }
        /// <summary>Robots of this type placed outside the fleet, counted against the limit (precision: the unit robot); null = none.</summary>
        public Func<int> OutsideCount { get; set; }
        /// <summary>Shared reservation of all robot work areas; null = no overlap check.</summary>
        public WorkAreaLedger Ledger { get; set; }
        /// <summary>Most robots of this type at the current depot level (outside robots included).</summary>
        public int Limit => spec.LimitAt(DepotLevel);
        /// <summary>Hardness the robots cut now (depot stage 2 within the contract floors of decision #143).</summary>
        public int Hardness => spec.HardnessAt(DepotLevel, wallet != null ? wallet.CompletedContracts : 0);
        /// <summary>Work area and filter of the next placement (preview, build panel).</summary>
        public int PlannedWidth => plannedWidth;
        public int PlannedLength => plannedLength;
        public int PlannedDepth => plannedDepth;
        public int PlannedFilter => plannedFilter;

        /// <summary>World stand of a robot whose work area snaps to <paramref name="centre"/> (preview: unload range).</summary>
        public Vector3 StandPoint(Vector3Int centre) => planet.transform.TransformPoint(RobotWorkArea.StandOf(centre));

        /// <summary>World stand of a placed robot; unloading is measured from here, not from the walking body.</summary>
        public Vector3 StandPoint(int index)
        {
            var robot = units[index].Robot;
            return robot.Placed ? StandPoint(robot.Area.Centre) : units[index].Body.position;
        }
        public int Count => units.Count;
        /// <summary>Changes when robots are added, removed or restored.</summary>
        public int Revision { get; private set; }
        public bool Unlocked => wallet != null && wallet.CompletedContracts >= spec.UnlockAfterContracts;
        public bool AtLimit => units.Count + Outside >= Limit;
        private int Outside => OutsideCount != null ? OutsideCount() : 0;
        public GiantRobot Robot(int index) => units[index].Robot;
        /// <summary>The robot at an index, or null when the index is out of range (HUD after a removal).</summary>
        public GiantRobot RobotOrNull(int index) => (uint)index < (uint)units.Count ? units[index].Robot : null;
        public Transform Body(int index) => units[index].Body;

        public void Initialize(VoxelPlanet planet, EarthFreight wallet, BeamNetwork beams, ExcavationScheduler scheduler,
            Predicate<Vector3Int> foundation, Func<Vector3, bool> nearBase, PlanetPlacement placement, ModelLibrary models = null) =>
            Initialize(RobotCatalog.Giant, planet, wallet, beams, scheduler, foundation, nearBase, placement, models);

        /// <summary>
        /// Fleet of another catalog type: <see cref="RobotCatalog.Sweeper"/>, or the precision robots with
        /// <see cref="RobotCatalog.From"/>(DrillRobot.asset). Call once, before any robot is added.
        /// </summary>
        public void Initialize(RobotSpec robotSpec, VoxelPlanet planet, EarthFreight wallet, BeamNetwork beams,
            ExcavationScheduler scheduler, Predicate<Vector3Int> foundation, Func<Vector3, bool> nearBase, PlanetPlacement placement,
            ModelLibrary models = null)
        {
            spec = robotSpec ?? throw new ArgumentNullException(nameof(robotSpec));
            plannedWidth = spec.DefaultWidth;
            plannedLength = spec.DefaultLength;
            plannedDepth = spec.DefaultDepth;
            plannedFilter = MaterialFilter.All;
            this.planet = planet;
            this.wallet = wallet;
            this.beams = beams;
            this.scheduler = scheduler;
            this.foundation = foundation;
            this.nearBase = nearBase ?? (_ => false);
            this.models = models;
            this.placement = placement ?? throw new ArgumentNullException(nameof(placement));
            rule = RobotRule;
            moveRule = MoveRule;
            enqueue = job => this.scheduler != null && this.scheduler.Enqueue(job);
            materialAt = cell => this.planet.Data.MaterialAt(cell);
            finish = FieldProps.Finish();
            tint = new MaterialPropertyBlock();
            dust = new GameObject(spec.Class == RobotClass.Giant ? "Großroboterstaub" : "Roboterstaub").AddComponent<MiningDebris>();
            dust.transform.SetParent(transform, false);
            dust.Prepare(Resources.GetBuiltinResource<Mesh>("Cube.fbx"));
        }

        /// <summary>Work area of the type's default size at a cell; loading uses it for entries without a size.</summary>
        public RobotWorkArea AreaAt(Vector3Int centre) =>
            new RobotWorkArea(centre, spec.DefaultWidth, spec.DefaultLength, spec.DefaultDepth, spec.Class);

        /// <summary>Work area of the next placement (<see cref="Choose"/>) at a cell.</summary>
        public RobotWorkArea PlannedAreaAt(Vector3Int centre) =>
            new RobotWorkArea(centre, plannedWidth, plannedLength, plannedDepth, spec.Class);

        /// <summary>Chooses work area and filter of the next placement; sizes snap to the catalog options, a foreign filter becomes 0.</summary>
        public void Choose(int width, int length, int depth, int filter)
        {
            if (!spec.IsValidArea(width, length, depth)) spec.Clamp(ref width, ref length, ref depth);
            plannedWidth = width;
            plannedLength = length;
            plannedDepth = depth;
            plannedFilter = spec.IsValidFilter(filter) ? filter : MaterialFilter.All;
        }

        /// <summary>Voxel cell the work area of a placement snaps to (same rule as the drill robot).</summary>
        public Vector3Int AreaCell(Vector3 worldFoot)
        {
            Vector3 local = planet.transform.InverseTransformPoint(worldFoot);
            return Vector3Int.FloorToInt(local - local.normalized * .3f);
        }

        /// <summary>World corners (four top, four bottom) of the work area a new robot at this cell would dig (planned size).</summary>
        public void AreaCorners(Vector3Int centre, Vector3[] corners) => Corners(PlannedAreaAt(centre), corners);

        /// <summary>World corners (four top, four bottom) of any work area of this planet.</summary>
        public void Corners(RobotWorkArea area, Vector3[] corners)
        {
            for (int k = 0; k < 8; k++) corners[k] = planet.transform.TransformPoint(area.Corner(k));
        }

        private PlacementResult RobotRule(PlacementResult result) => Check(result, -1);

        private PlacementResult MoveRule(PlacementResult result) => Check(result, moving);

        /// <summary>Rules of a new robot (<paramref name="mover"/> −1: unlock, depot, limit) or of moving robot <paramref name="mover"/>.</summary>
        private PlacementResult Check(PlacementResult result, int mover)
        {
            GiantRobot self = null;
            if (mover >= 0)
            {
                self = RobotOrNull(mover);
                if (self == null || !self.Placed) return result.Reject("place.blocked");
            }
            else
            {
                if (!Unlocked)
                    return result.Reject(spec.LockedKey, spec.UnlockAfterContracts);
                if (Limit <= 0 && spec.NeedsDepot) return result.Reject("place.needsDepot");
                if (AtLimit) return result.Reject(spec.FullKey, Limit);
            }
            if (nearBase(result.Pose.position)) return result.Reject("place.robotBase");
            var cell = AreaCell(result.Pose.position);
            var area = self != null
                ? new RobotWorkArea(cell, self.Area.Width, self.Area.Length, self.Area.Depth, spec.Class)
                : PlannedAreaAt(cell);
            if (!AreaClear(area)) return result.Reject("place.robotBase");
            if (Ledger != null && Ledger.Overlaps(area, self)) return result.Reject("place.areaTaken");
            return result;
        }

        /// <summary>
        /// The whole work area stays clear of the base. The area can be far larger than the protected radius, so the
        /// check samples its ground plane on a grid of at most 8 m (corners included), not only the corners.
        /// </summary>
        private bool AreaClear(RobotWorkArea area)
        {
            area.Box(out float minA, out float maxA, out float minB, out float maxB, out _, out _);
            int across = Mathf.Max(1, Mathf.CeilToInt((maxA - minA) / 8)), along = Mathf.Max(1, Mathf.CeilToInt((maxB - minB) / 8));
            for (int i = 0; i <= across; i++)
            for (int j = 0; j <= along; j++)
            {
                float a = minA + (maxA - minA) * i / across, b = minB + (maxB - minB) * j / along;
                Vector3 ground = planet.transform.TransformPoint(area.Point(a, b, 0));
                if (placement.IsKept(ground) || placement.IsProtected(ground) || nearBase(ground)) return false;
            }
            return true;
        }

        /// <summary>Evaluates a new robot at an aimed terrain point; preview, placement and guest requests use it.</summary>
        public PlacementResult Plan(Vector3 worldTarget, float yaw = 0, Vector3 normal = default, Vector3 viewer = default, float reach = 0) =>
            placement.Evaluate(placement.Request(spec.Placeable, worldTarget, yaw, normal, viewer, reach), rule);

        /// <summary>Evaluates moving robot <paramref name="index"/> to an aimed point (its size, reservation without its own area).</summary>
        public PlacementResult PlanMove(int index, Vector3 worldTarget, float yaw = 0, Vector3 normal = default,
            Vector3 viewer = default, float reach = 0)
        {
            if ((uint)index >= (uint)units.Count) return PlacementResult.Invalid("place.blocked");
            moving = index;
            try
            {
                return placement.Evaluate(placement.Request(spec.Placeable, worldTarget, yaw, normal, viewer, reach), moveRule,
                    units[index].Body);
            }
            finally
            {
                moving = -1;
            }
        }

        public bool TryPlace(Vector3 worldTarget, out string reason, float yaw = 0, Vector3 normal = default,
            Vector3 viewer = default, float reach = 0)
        {
            if (Replica) { reason = UI.Localization.Text("place.hostOnly"); return false; }
            var plan = Plan(worldTarget, yaw, normal, viewer, reach);
            if (!plan.Valid) { reason = UI.Localization.Format(plan.Reason, plan.Argument); return false; }
            if (!wallet.Spend(spec.Price)) { reason = UI.Localization.Format("place.credits", spec.Price); return false; }
            var unit = Add();
            unit.Robot.Place(PlannedAreaAt(AreaCell(plan.Pose.position)),
                planet.transform.InverseTransformDirection(plan.Pose.rotation * Vector3.forward), plannedFilter);
            Ledger?.Reserve(unit.Robot, unit.Robot.Area);
            Revision++;
            reason = null;
            return true;
        }

        /// <summary>
        /// Moves robot <paramref name="index"/> with its load to a new checked pose (host, free of charge). Only while it
        /// does not dig (stopped, finished or recalled); the area keeps size and filter, the order starts again stopped.
        /// </summary>
        public bool TryMove(int index, Vector3 worldTarget, out string reason, float yaw = 0, Vector3 normal = default,
            Vector3 viewer = default, float reach = 0)
        {
            if (Replica) { reason = UI.Localization.Text("place.hostOnly"); return false; }
            if ((uint)index >= (uint)units.Count) { reason = UI.Localization.Text("place.blocked"); return false; }
            var robot = units[index].Robot;
            if (!robot.Configurable) { reason = UI.Localization.Text("robot.busy"); return false; }
            var plan = PlanMove(index, worldTarget, yaw, normal, viewer, reach);
            if (!plan.Valid) { reason = UI.Localization.Format(plan.Reason, plan.Argument); return false; }
            robot.Place(new RobotWorkArea(AreaCell(plan.Pose.position), robot.Area.Width, robot.Area.Length, robot.Area.Depth, spec.Class),
                planet.transform.InverseTransformDirection(plan.Pose.rotation * Vector3.forward));
            Ledger?.Reserve(robot, robot.Area);
            Revision++;
            reason = null;
            return true;
        }

        /// <summary>
        /// New work-area size and filter for robot <paramref name="index"/> (host). Only while it does not dig; a catalog
        /// size clear of the base and of every other reservation. Reason keys on refusal: "place.hostOnly", "robot.busy",
        /// "robot.areaInvalid", "robot.filterInvalid", "place.robotBase", "place.areaTaken".
        /// </summary>
        public bool Configure(int index, int width, int length, int depth, int filter, out string reason)
        {
            if (Replica) { reason = UI.Localization.Text("place.hostOnly"); return false; }
            if ((uint)index >= (uint)units.Count) { reason = UI.Localization.Text("place.blocked"); return false; }
            var robot = units[index].Robot;
            if (!robot.Configurable) { reason = UI.Localization.Text("robot.busy"); return false; }
            if (!spec.IsValidArea(width, length, depth)) { reason = UI.Localization.Text("robot.areaInvalid"); return false; }
            if (!spec.IsValidFilter(filter)) { reason = UI.Localization.Text("robot.filterInvalid"); return false; }
            var area = new RobotWorkArea(robot.Area.Centre, width, length, depth, spec.Class);
            if (!AreaClear(area)) { reason = UI.Localization.Text("place.robotBase"); return false; }
            if (Ledger != null && Ledger.Overlaps(area, robot)) { reason = UI.Localization.Text("place.areaTaken"); return false; }
            if (!robot.Configure(area, filter)) { reason = UI.Localization.Text("robot.busy"); return false; }
            Ledger?.Reserve(robot, robot.Area);
            Revision++;
            reason = null;
            return true;
        }

        /// <summary>Recall (host): ends the order of robot <paramref name="index"/> and frees its reservation; it waits at its stand.</summary>
        public bool Recall(int index)
        {
            if (Replica || (uint)index >= (uint)units.Count || !units[index].Robot.Recall()) return false;
            Ledger?.Release(units[index].Robot);
            return true;
        }

        /// <summary>Index of the robot a collider belongs to, or -1.</summary>
        public int IndexOf(Collider collider)
        {
            if (!collider) return -1;
            for (int i = 0; i < units.Count; i++) if (units[i].Hit == collider) return i;
            return -1;
        }

        /// <summary>
        /// E on a robot (host decides): starts or stops it; a finished, empty robot is dismantled and refunded.
        /// Returns the message for the player.
        /// </summary>
        public string Use(int index)
        {
            if (Replica || (uint)index >= (uint)units.Count) return string.Empty;
            var robot = units[index].Robot;
            if (robot.State == RobotState.Finished && robot.Hopper.Amount == 0 && robot.TryRemove())
            {
                Remove(index);
                wallet.Refund(spec.Price);
                Revision++;
                return UI.Localization.Text(spec.RemovedKey);
            }
            robot.Toggle();
            return UI.Localization.Text(robot.State == RobotState.Stopped ? spec.HaltedKey
                : robot.State == RobotState.Finished ? spec.FinishedKey : spec.StartedKey);
        }

        /// <summary>
        /// Removal with load (host): the whole hopper of robot <paramref name="index"/> first moves into
        /// <paramref name="catcher"/>, then the robot is removed and refunded in full. False (nothing changed) on a
        /// guest, for an unknown index, or when the catcher cannot take the whole load.
        /// </summary>
        public bool TryRemove(int index, HarvestInventory catcher)
        {
            if (Replica || (uint)index >= (uint)units.Count) return false;
            if (!units[index].Robot.TryRemove(catcher)) return false;
            Remove(index);
            wallet.Refund(spec.Price);
            Revision++;
            return true;
        }

        /// <summary>HUD summary: robots working, waiting full, and the volume in all hoppers.</summary>
        public void Status(out int working, out int full, out long held) => Status(out working, out full, out _, out held);

        /// <summary>
        /// HUD summary: robots working, waiting full (backlog and no taker), waiting full without any taker for their
        /// load (<paramref name="noTaker"/> ⊆ <paramref name="full"/>), and the volume in all hoppers.
        /// </summary>
        public void Status(out int working, out int full, out int noTaker, out long held)
        {
            working = full = noTaker = 0;
            held = 0;
            foreach (var unit in units)
            {
                if (unit.Robot.State == RobotState.Working) working++;
                if (unit.Robot.State == RobotState.Full) full++;
                if (unit.Robot.Status == RobotStatus.NoTaker) noTaker++;
                held += unit.Robot.Hopper.Amount;
            }
        }

        public RobotSnapshot[] Capture()
        {
            var fleet = new RobotSnapshot[units.Count];
            for (int i = 0; i < units.Count; i++) fleet[i] = units[i].Robot.Capture();
            return fleet;
        }

        /// <summary>Applies a validated fleet (load, join, host updates on a guest).</summary>
        public void Restore(RobotSnapshot[] fleet)
        {
            int count = fleet?.Length ?? 0;
            bool changed = count != units.Count;
            while (units.Count > count) Remove(units.Count - 1);
            while (units.Count < count) Add();
            for (int i = 0; i < count; i++)
            {
                var robot = units[i].Robot;
                var before = robot.Area;
                robot.Restore(fleet[i], AreaAt);
                if (!robot.Placed || before == null || before.Centre != robot.Area.Centre) { units[i].Snapped = false; changed = true; }
                else if (!ReferenceEquals(before, robot.Area)) changed = true;
                Ledger?.Track(robot, robot.Area, robot.Reserves);
            }
            if (changed) Revision++;
        }

        /// <summary>Validation of a saved giant fleet (version 15).</summary>
        public static void Validate(RobotSnapshot[] fleet) => GiantRobot.ValidateFleet(fleet, GiantRobotSpec.HopperCapacity);

        /// <summary>Validation of a saved fleet of any catalog type (<c>precision[]</c>, <c>sweepers[]</c>).</summary>
        public static void Validate(RobotSnapshot[] fleet, RobotSpec robotSpec) => GiantRobot.ValidateFleet(fleet, robotSpec);

        private Unit Add()
        {
            var unit = new Unit { Robot = new GiantRobot(spec, foundation, planet ? planet.Strata : null) };
            unit.Robot.Materials = materialAt;
            unit.Robot.Hardness = Hardness;
            unit.Body = new GameObject(spec.Class == RobotClass.Giant ? "Großroboter" : spec.Class == RobotClass.Sweeper ? "Flächenräumer" : "Präzisionsroboter").transform;
            unit.Body.SetParent(transform, false);
            var model = MachineModels.SpawnFitted(models, spec.Model, unit.Body, finish, spec.BodySize, out var bounds);
            // Fallback body: the giant's primitives, scaled to the type's height (until own models exist).
            float scale = spec.BodySize.y / GiantRobotSpec.BodyHeight;
            if (!model)
            {
                var frame = new GameObject("Ersatzkörper").transform;
                frame.SetParent(unit.Body, false);
                frame.localScale = Vector3.one * scale;
                FieldProps.Part(frame, "Rumpf", PrimitiveType.Cube, Vector3.up * 5.5f, new Vector3(5, 3.5f, 5), Orange, finish);
                for (int i = 0; i < 4; i++)
                    FieldProps.Part(frame, "Bein", PrimitiveType.Cube, new Vector3(i % 2 == 0 ? -2.4f : 2.4f, 2, i < 2 ? -2.4f : 2.4f),
                        new Vector3(.9f, 4, .9f), new Color(.17f, .24f, .27f), finish);
                FieldProps.Part(frame, "Grabarm", PrimitiveType.Cylinder, new Vector3(0, 4.5f, 3.6f), new Vector3(1.4f, 2.2f, 1.4f),
                    new Color(.62f, .38f, .95f), finish).transform.localRotation = Quaternion.Euler(70, 0, 0);
            }
            var box = unit.Body.gameObject.AddComponent<BoxCollider>();
            box.center = bounds.center;
            box.size = bounds.size;
            // Machine layer: build previews and placement overlap look through it, aiming with E (InteractionMask) hits it.
            unit.Body.gameObject.layer = Planets.Placement.PhysicsLayers.Machine;
            unit.Hit = box;
            unit.Lamp = FieldProps.Part(unit.Body, "Statusleuchte", PrimitiveType.Sphere, Vector3.up * (bounds.max.y + .5f * scale),
                Vector3.one * Mathf.Max(.16f, .9f * scale), Mint, finish).GetComponent<Renderer>();
            unit.Body.gameObject.SetActive(false);
            units.Add(unit);
            return unit;
        }

        private void Remove(int index)
        {
            var unit = units[index];
            Ledger?.Release(unit.Robot);
            // A running stroke must not keep booking into a robot that no longer exists.
            unit.Robot.Restore(null, AreaAt);
            foreach (var edge in unit.Outline) Destroy(edge);
            if (unit.Body) Destroy(unit.Body.gameObject);
            units.RemoveAt(index);
        }

        /// <summary>Time this component's frame work took (frame benchmark, QA-010).</summary>
        public double LastFrameMs { get; private set; }

        /// <summary>Managed allocations of that frame work; counted only while the frame benchmark asks (FrameMeter).</summary>
        public int LastFrameAllocations { get; private set; }

        private void Update()
        {
            long started = global::PlanetHarvest.Core.FrameMeter.Begin();
            Tick();
            LastFrameMs = global::PlanetHarvest.Core.FrameMeter.End(started, out int allocated);
            LastFrameAllocations = allocated;
        }

        private void Tick()
        {
            if (units.Count == 0) return;
            if (!Replica)
            {
                int hardness = Hardness;
                for (int i = 0; i < units.Count; i++)
                {
                    units[i].Robot.Hardness = hardness;
                    units[i].Robot.Advance(Time.deltaTime, enqueue);
                }
                if (Time.time >= nextUnload && (beams != null || ExtraTaker != null))
                {
                    // Each hopper within range of the stand takes the material of its port; the rest waits in the robot.
                    // The stand counts, not the walking body: a full robot stops and would stay out of range for good.
                    nextUnload = Time.time + .25f;
                    for (int i = 0; i < units.Count; i++)
                    {
                        var robot = units[i].Robot;
                        if (!robot.Placed || robot.Hopper.Amount == 0) continue;
                        Vector3 stand = StandPoint(robot.Area.Centre);
                        if (beams != null) beams.Feed(robot.Hopper, stand, spec.UnloadRange);
                        if (ExtraTaker != null && robot.Hopper.Amount > 0) ExtraTaker.Feed(robot.Hopper, stand, spec.UnloadRange);
                    }
                }
            }
            // Reservations follow the orders (host and guest; placement checks and display only).
            if (Ledger != null)
                for (int i = 0; i < units.Count; i++) Ledger.Track(units[i].Robot, units[i].Robot.Area, units[i].Robot.Reserves);
            // Host and guest run the taker check themselves (hoppers and chains are replicated); it is display only.
            if (Time.time >= nextTakerCheck)
            {
                nextTakerCheck = Time.time + .25f;
                if (takes == null) takes = Takes;
                for (int i = 0; i < units.Count; i++)
                {
                    var robot = units[i].Robot;
                    if (!robot.Placed || robot.Hopper.Amount == 0) { robot.NoteTakers(MaterialId.None); continue; }
                    takerAt = StandPoint(robot.Area.Centre);
                    robot.NoteTakers(RobotHopper.Untaken(robot.Hopper, takes));
                }
            }
            for (int i = 0; i < units.Count; i++) Animate(units[i]);
        }

        private bool Takes(MaterialId material) =>
            (beams != null && beams.NearestHopper(takerAt, spec.UnloadRange, material) != null) ||
            (ExtraTaker != null && ExtraTaker.Takes(material, takerAt, spec.UnloadRange));

        private void Animate(Unit unit)
        {
            var robot = unit.Robot;
            if (!robot.Placed) { unit.Body.gameObject.SetActive(false); return; }
            var area = robot.Area;
            if (!unit.Outlined || !ReferenceEquals(unit.OutlinedArea, area)) BuildOutline(unit);
            if (!unit.Body.gameObject.activeSelf) unit.Body.gameObject.SetActive(true);
            var stroke = robot.CurrentStroke;
            // The body stands behind the stroke on top of the layer it cuts (giant: one row back, 2 m up).
            Vector3 local = (stroke.From + stroke.To) * .5f + area.Up * spec.BodyLift - area.Forward * spec.BodyBack;
            Vector3 target = planet.transform.TransformPoint(local);
            Vector3 up = (target - planet.transform.position).normalized;
            if (!unit.Snapped) { unit.Body.position = target; unit.Snapped = true; }
            bool walking = (unit.Body.position - target).sqrMagnitude > .01f;
            unit.Body.position = Vector3.MoveTowards(unit.Body.position, target, Time.deltaTime * spec.BodySpeed);
            Vector3 facing = robot.Facing != Vector3.zero ? robot.Facing : area.Forward;
            Vector3 forward = Vector3.ProjectOnPlane(planet.transform.TransformDirection(facing), up);
            if (forward.sqrMagnitude > 1e-6f) unit.Body.rotation = Quaternion.LookRotation(forward, up);
            bool working = robot.State == RobotState.Working;
            if (walking || working) unit.Walk += Time.deltaTime * (walking ? 3 : 1.2f);
            if (robot.Strokes != unit.DustStrokes)
            {
                unit.DustStrokes = robot.Strokes;
                dust.Burst(planet.transform.TransformPoint((stroke.From + stroke.To) * .5f), up, up, MaterialId.Stone);
            }
            Color color = robot.Status switch
            {
                RobotStatus.Working => Mint, RobotStatus.Backlog => Amber, RobotStatus.NoTaker => Violet,
                RobotStatus.Finished => Blue, RobotStatus.FinishedWithRest => Orange, _ => Grey
            };
            tint.SetColor(TintId, color);
            unit.Lamp.SetPropertyBlock(tint);
            bool showArea = robot.State != RobotState.Finished;
            foreach (var edge in unit.Outline) if (edge.activeSelf != showArea) edge.SetActive(showArea);
        }

        private void BuildOutline(Unit unit)
        {
            unit.Outlined = true;
            unit.OutlinedArea = unit.Robot.Area;
            foreach (var edge in unit.Outline) Destroy(edge);
            unit.Outline.Clear();
            Corners(unit.Robot.Area, areaCorners);
            for (int i = 0; i < 4; i++)
            {
                unit.Outline.Add(Edge(areaCorners[i], areaCorners[(i + 1) % 4]));
                unit.Outline.Add(Edge(areaCorners[4 + i], areaCorners[4 + (i + 1) % 4]));
                unit.Outline.Add(Edge(areaCorners[i], areaCorners[4 + i]));
            }
        }

        private GameObject Edge(Vector3 from, Vector3 to)
        {
            var edge = FieldProps.Part(transform, spec.Class == RobotClass.Giant ? "Großroboter-Bereich" : "Roboter-Bereich",
                PrimitiveType.Cube, Vector3.zero, Vector3.one, spec.AreaColor, finish);
            edge.transform.position = (from + to) * .5f;
            edge.transform.rotation = Quaternion.LookRotation(to - from, (from - planet.transform.position).normalized);
            edge.transform.localScale = new Vector3(spec.EdgeWidth, spec.EdgeWidth, Vector3.Distance(from, to));
            return edge;
        }

        private void OnDestroy()
        {
            foreach (var unit in units)
            {
                Ledger?.Release(unit.Robot);
                unit.Robot.Restore(null, AreaAt);
            }
            if (finish) Destroy(finish);
        }
    }

    /// <summary>Fits Blender models of large machines to a target size (the exports have arbitrary scale).</summary>
    internal static class MachineModels
    {
        /// <summary>
        /// Spawns a model under <paramref name="parent"/> and scales it uniformly to fit <paramref name="size"/>
        /// (x width, y height, z length), foot on the parent origin. <paramref name="bounds"/> is the fitted box in
        /// parent space (the requested box when no model is assigned). Returns null without a model.
        /// </summary>
        public static Transform SpawnFitted(ModelLibrary models, GameModel model, Transform parent, Material finish, Vector3 size,
            out Bounds bounds)
        {
            bounds = new Bounds(Vector3.up * size.y * .5f, size);
            var instance = models ? models.Spawn(model, parent, finish) : null;
            if (!instance) return null;
            var renderers = instance.GetComponentsInChildren<Renderer>();
            bool any = false;
            var measured = new Bounds();
            foreach (var renderer in renderers)
            {
                var b = renderer.bounds;
                for (int k = 0; k < 8; k++)
                {
                    var corner = new Vector3((k & 1) == 0 ? b.min.x : b.max.x, (k & 2) == 0 ? b.min.y : b.max.y, (k & 4) == 0 ? b.min.z : b.max.z);
                    var local = parent.InverseTransformPoint(corner);
                    if (!any) { measured = new Bounds(local, Vector3.zero); any = true; }
                    else measured.Encapsulate(local);
                }
            }
            if (!any || measured.size.x < 1e-4f || measured.size.y < 1e-4f || measured.size.z < 1e-4f) return instance;
            float scale = Mathf.Min(size.x / measured.size.x, Mathf.Min(size.y / measured.size.y, size.z / measured.size.z));
            Vector3 origin = instance.localPosition;
            Vector3 foot = new Vector3(measured.center.x, measured.min.y, measured.center.z);
            instance.localScale *= scale;
            instance.localPosition = -(foot - origin) * scale;
            bounds = new Bounds(Vector3.up * measured.size.y * scale * .5f, measured.size * scale);
            return instance;
        }
    }
}
