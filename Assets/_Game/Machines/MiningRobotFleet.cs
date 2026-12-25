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
    /// <summary>What a player orders a robot to do: zone, depth below the stand (m, 0 = unlimited) and material filter.</summary>
    public readonly struct RobotOrder
    {
        public readonly RobotZone Zone;
        public readonly int Depth, Filter;

        public RobotOrder(in RobotZone zone, int depth, int filter)
        {
            Zone = zone;
            Depth = depth;
            Filter = filter;
        }
    }

    /// <summary>
    /// Scene side of all robots of one catalog type (<see cref="Spec"/>): placement through the shared rules, body and status
    /// light, and the robot's box at the zone edge (#237) that linked beam chains draw from. Digging runs as scheduled jobs
    /// (<see cref="ExcavationScheduler"/>), also far from every player. The host simulates; a guest shows the replicated state.
    /// </summary>
    public sealed class MiningRobotFleet : MonoBehaviour
    {
        /// <summary>Seconds between two unload and taker checks.</summary>
        private const float CheckSeconds = .25f;
        /// <summary>Rock within this height above the stand is a ceiling: the robot digs below it (m).</summary>
        private const float RoofHeight = 30;
        /// <summary>How far outside its column a robot may stand (m): rounding of the confirmed pose.</summary>
        private const float StandTolerance = .5f;

        private sealed class Unit
        {
            public MiningRobot Robot;
            public Transform Body;
            public RobotRig Rig;
            public Collider Hit;
            /// <summary>The robot's box (#237): scene object, collider, fill gauge, lamp, and its beam source.</summary>
            public Transform Box;
            public Collider BoxHit;
            public Transform BoxFill;
            public Renderer BoxLamp;
            public RobotBoxSource Source;
            public int LampState = -1;
            /// <summary>Blender box (#252): lower levels of detail of the lamp, its moving parts, and what they show.</summary>
            public Renderer[] BoxLampLods = System.Array.Empty<Renderer>();
            public PartMotion BoxMotion;
            public bool BoxModel, BoxDraws;
        }

        /// <summary>Box parts move only this close to the viewer (like the beam devices).</summary>
        private const float BoxMotionRange = 60;
        private readonly float[] boxSignals = new float[Buildings.BuildingRig.Count];

        private readonly List<Unit> units = new List<Unit>(8);
        private VoxelPlanet planet;
        private EarthFreight wallet;
        private BeamNetwork beams;
        private ExcavationScheduler scheduler;
        private Predicate<Vector3Int> foundation;
        private Func<Vector3, bool> nearBase;
        private PlanetPlacement placement;
        private Func<PlacementResult, PlacementResult> rule;
        private Func<MiningRobot, RobotZone, bool> mayDescend;
        private ModelLibrary models;
        private Material finish;
        private Func<IExcavation, bool> enqueue;
        private Func<MaterialId, bool> drawn;
        private BeamLinkRef drawing;
        private MaterialPropertyBlock lampBlock;
        private float nextCheck;
        private RobotOrder checking;
        private MiningRobot mover;
        private bool moving;

        /// <summary>Guest machine: shows the host's fleet, never digs or books.</summary>
        public bool Replica { get; set; }
        /// <summary>Last rule of a placement, applied to its result (height limit of the world); null = none.</summary>
        public Func<PlacementResult, PlacementResult> HeightRule { get; set; }
        public RobotSpec Spec { get; private set; } = RobotCatalog.Giant;
        public ZoneGrid Grid { get; private set; }
        /// <summary>Robot depot level 0–2, set from outside (limit and hardness); 0 = no depot.</summary>
        public int DepotLevel { get; set; }
        /// <summary>Zones of every active robot of the planet.</summary>
        public ZoneLedger Ledger { get; private set; }
        /// <summary>Most robots of this type at the current depot level.</summary>
        public int Limit => Spec.LimitAt(DepotLevel);
        /// <summary>Hardness the robots cut now (depot stage 2 within the contract floors of decision #143).</summary>
        public int Hardness => Spec.HardnessAt(DepotLevel, wallet != null ? wallet.CompletedContracts : 0);
        /// <summary>Zone size, depth and filter of the next placement (preview, build panel).</summary>
        public int PlannedSide { get; private set; }
        public int PlannedDepth { get; private set; }
        public int PlannedFilter { get; private set; }
        public int Count => units.Count;
        /// <summary>Changes when robots are added, removed, moved or restored.</summary>
        public int Revision { get; private set; }
        public bool Unlocked => wallet != null && wallet.CompletedContracts >= Spec.UnlockAfterContracts;
        public bool AtLimit => units.Count >= Limit;

        public MiningRobot Robot(int index) => units[index].Robot;
        /// <summary>The robot at an index, or null when the index is out of range (HUD after a removal).</summary>
        public MiningRobot RobotOrNull(int index) => (uint)index < (uint)units.Count ? units[index].Robot : null;
        public Transform Body(int index) => units[index].Body;
        /// <summary>Moving body of a robot (sound).</summary>
        public RobotRig Rig(int index) => units[index].Rig;
        /// <summary>The lid of a robot's box stands open: a chain draws from it (sound).</summary>
        public bool BoxOpen(int index) => units[index].Box && units[index].BoxDraws;

        /// <summary>Call once, before any robot is added.</summary>
        public void Initialize(RobotSpec spec, VoxelPlanet planet, ZoneGrid grid, ZoneLedger ledger, EarthFreight wallet, BeamNetwork beams,
            ExcavationScheduler scheduler, Predicate<Vector3Int> foundation, Func<Vector3, bool> nearBase, PlanetPlacement placement,
            ModelLibrary models = null)
        {
            Spec = spec ?? throw new ArgumentNullException(nameof(spec));
            Grid = grid ?? throw new ArgumentNullException(nameof(grid));
            Ledger = ledger ?? throw new ArgumentNullException(nameof(ledger));
            this.placement = placement ?? throw new ArgumentNullException(nameof(placement));
            this.planet = planet;
            this.wallet = wallet;
            this.beams = beams;
            this.scheduler = scheduler;
            this.foundation = foundation;
            this.nearBase = nearBase ?? (_ => false);
            this.models = models;
            PlannedSide = spec.DefaultSide;
            PlannedDepth = spec.DefaultDepth;
            PlannedFilter = MaterialFilter.All;
            rule = Check;
            drawn = Drawn;
            lampBlock = new MaterialPropertyBlock();
            mayDescend = (robot, below) => Ledger.MayDescend(robot, in below);
            enqueue = job => this.scheduler != null && this.scheduler.Enqueue(job);
            finish = FieldProps.Finish();
        }

        // ------------------------------------------------------------------ zones and orders

        /// <summary>Chooses zone size, depth and filter of the next placement; unknown values keep the type's defaults.</summary>
        public void Choose(int side, int depth, int filter)
        {
            PlannedSide = Spec.IsValidSide(side) ? side : Spec.DefaultSide;
            PlannedDepth = Spec.IsValidDepth(depth) ? depth : Spec.DefaultDepth;
            PlannedFilter = Spec.IsValidFilter(filter) ? filter : MaterialFilter.All;
        }

        /// <summary>The planned order in a zone (preview and placement of the local player).</summary>
        public RobotOrder Planned(in RobotZone zone) => new RobotOrder(in zone, PlannedDepth, PlannedFilter);

        /// <summary>Order of a placed robot with another size: the zone of that size around its stand in the band it works in.</summary>
        private RobotOrder OrderFor(MiningRobot robot, int side, int depth, int filter) => new RobotOrder(
            side == robot.Zone.Side ? robot.Zone : Grid.ZoneIn(robot.Zone.Band, robot.Stand, side), depth, filter);

        /// <summary>Planet-local ground point beside a zone where a robot standing at <paramref name="stand"/> gets its box.</summary>
        public Vector3 BoxPoint(in RobotZone zone, Vector3 stand, object owner = null)
        {
            // Beyond the edge the stand is nearest to, so the box stands on the side the player came from; never in the
            // zone of another robot, which would dig the ground away under it (unless every edge lies in one).
            Vector3 best = default, fallback = default;
            float nearest = float.MaxValue, nearestAny = float.MaxValue;
            for (int i = 0; i < 4; i++)
            {
                float out1 = i % 2 == 0 ? -.12f : 1.12f;
                Vector3 direction = i < 2 ? Grid.Direction(in zone, out1, .5f) : Grid.Direction(in zone, .5f, out1);
                float angle = Vector3.Angle(direction, stand);
                if (angle < nearestAny) { nearestAny = angle; fallback = direction; }
                if (angle >= nearest || InForeignZone(direction * stand.magnitude, owner)) continue;
                nearest = angle;
                best = direction;
            }
            if (nearest == float.MaxValue) best = fallback;
            return placement.Surface(best, out Vector3 point, out _)
                ? planet.transform.InverseTransformPoint(point) : best * stand.magnitude;
        }

        /// <summary>Why the box of robot <paramref name="index"/> may not stand at a world point (localization key), or null.</summary>
        public string BoxProblem(int index, Vector3 world)
        {
            if ((uint)index >= (uint)units.Count || !units[index].Robot.Placed) return "place.blocked";
            var robot = units[index].Robot;
            Vector3 local = planet.transform.InverseTransformPoint(world);
            float distance = Grid.Distance(robot.Zone, local);
            return RobotBox.PlaceProblem(distance, distance < .5f || InForeignZone(local, robot));
        }

        /// <summary>True for a planet-local point in (or within half a metre of) a zone another robot holds.</summary>
        private bool InForeignZone(Vector3 local, object owner)
        {
            for (int i = 0; i < Ledger.Count; i++)
                if (Ledger.Owner(i) != owner && Grid.Distance(Ledger.Zone(i), local) < .5f) return true;
            return false;
        }

        /// <summary>Moves the box of robot <paramref name="index"/> to a ground point (host). Linked chains stay linked.</summary>
        public bool TryMoveBox(int index, Vector3 world, out string reason)
        {
            reason = Replica ? "place.hostOnly" : BoxProblem(index, world);
            if (reason != null) return false;
            var unit = units[index];
            unit.Robot.Box = planet.transform.InverseTransformPoint(world);
            SyncBox(unit);
            Revision++;
            return true;
        }

        /// <summary>Rules of a new robot (unlock, depot, limit) or of a moved one, then zone and reservation.</summary>
        private PlacementResult Check(PlacementResult result)
        {
            if (moving)
            {
                if (mover == null || !mover.Placed) return result.Reject("place.blocked");
            }
            else
            {
                if (!Unlocked) return result.Reject(Spec.LockedKey, Spec.UnlockAfterContracts);
                if (Limit <= 0 && Spec.NeedsDepot) return result.Reject("place.needsDepot");
                if (AtLimit) return result.Reject(Spec.FullKey, Limit);
            }
            if (nearBase(result.Pose.position)) return result.Reject("place.robotBase");
            string reason = ZoneProblem(in checking, mover);
            if (reason != null) return result.Reject(reason);
            // The robot stands on the ground of its own zone.
            var zone = checking.Zone;
            Vector3 stand = planet.transform.InverseTransformPoint(result.Pose.position);
            return Grid.Distance(in zone, stand) > StandTolerance || ZoneSnap.Under(Grid, Spec, stand, zone.Side).Band != zone.Band
                ? result.Reject("robot.areaInvalid") : result;
        }

        /// <summary>Why an order is impossible (localisation key), or null: catalog size, depth and filter, zone free.</summary>
        private string ZoneProblem(in RobotOrder order, object owner)
        {
            var zone = order.Zone;
            if (!zone.Valid) return "place.core";
            if (!Grid.IsValid(in zone) || !Spec.IsValidSide(zone.Side) || !Spec.IsValidDepth(order.Depth)) return "robot.areaInvalid";
            if (!Spec.IsValidFilter(order.Filter)) return "robot.filterInvalid";
            return Ledger.Taken(in zone, owner) ? "place.areaTaken" : null;
        }

        /// <summary>Evaluates a new robot with an order at an aimed terrain point; preview, placement and guest requests use it.</summary>
        public PlacementResult Plan(in RobotOrder order, Vector3 worldTarget, float yaw = 0, Vector3 normal = default,
            Vector3 viewer = default, float reach = 0) => Evaluate(in order, null, worldTarget, yaw, normal, viewer, reach);

        /// <summary>Evaluates moving robot <paramref name="index"/> to an aimed point (free of charge; its own zone does not block).</summary>
        public PlacementResult PlanMove(int index, in RobotOrder order, Vector3 worldTarget, float yaw = 0, Vector3 normal = default,
            Vector3 viewer = default, float reach = 0) => (uint)index >= (uint)units.Count
            ? PlacementResult.Invalid("place.blocked") : Evaluate(in order, units[index], worldTarget, yaw, normal, viewer, reach);

        private PlacementResult Evaluate(in RobotOrder order, Unit unit, Vector3 target, float yaw, Vector3 normal, Vector3 viewer, float reach)
        {
            checking = order;
            moving = unit != null;
            mover = unit?.Robot;
            try
            {
                var result = placement.Evaluate(placement.Request(Spec.Placeable, target, yaw, normal, viewer, reach), rule, unit?.Body);
                return HeightRule != null ? HeightRule(result) : result;
            }
            finally
            {
                moving = false;
                mover = null;
            }
        }

        private void Place(Unit unit, in RobotOrder order, in PlacementResult plan)
        {
            var frame = planet.transform;
            Vector3 stand = frame.InverseTransformPoint(plan.Pose.position), up = plan.Pose.rotation * Vector3.up;
            int roof = placement.Ground.Cast(plan.Pose.position + up * .5f, up, RoofHeight, out float clear, out _)
                ? Mathf.CeilToInt(stand.magnitude + .5f + clear) : 0;
            unit.Robot.Place(order.Zone, order.Depth, stand, frame.InverseTransformDirection(plan.Pose.rotation * Vector3.forward),
                order.Filter, roof);
            if (unit.Robot.Id <= 0) unit.Robot.Id = NextId();
            // A new robot, or one moved away from its box: the box goes to the edge of the (new) zone.
            if (unit.Robot.Box == Vector3.zero || BoxProblem(units.IndexOf(unit), frame.TransformPoint(unit.Robot.Box)) != null)
                unit.Robot.Box = BoxPoint(unit.Robot.Zone, stand, unit.Robot);
            SyncBox(unit);
            Ledger.Reserve(unit.Robot, unit.Robot.Zone);
            unit.Rig.Deploy();
            Revision++;
        }

        public bool TryPlace(in RobotOrder order, Vector3 worldTarget, out string reason, float yaw = 0, Vector3 normal = default,
            Vector3 viewer = default, float reach = 0)
        {
            if (Replica) { reason = UI.Localization.Text("place.hostOnly"); return false; }
            var plan = Plan(in order, worldTarget, yaw, normal, viewer, reach);
            if (!plan.Valid) { reason = UI.Localization.Format(plan.Reason, plan.Argument); return false; }
            if (!wallet.Spend(Spec.Price)) { reason = UI.Localization.Format("place.credits", Spec.Price); return false; }
            Place(Add(), in order, in plan);
            reason = null;
            return true;
        }

        /// <summary>Moves robot <paramref name="index"/> with its load to a new checked pose and order (host, free of charge).</summary>
        public bool TryMove(int index, in RobotOrder order, Vector3 worldTarget, out string reason, float yaw = 0, Vector3 normal = default,
            Vector3 viewer = default, float reach = 0)
        {
            if (Replica) { reason = UI.Localization.Text("place.hostOnly"); return false; }
            if ((uint)index >= (uint)units.Count) { reason = UI.Localization.Text("place.blocked"); return false; }
            var plan = PlanMove(index, in order, worldTarget, yaw, normal, viewer, reach);
            if (!plan.Valid) { reason = UI.Localization.Format(plan.Reason, plan.Argument); return false; }
            Place(units[index], in order, in plan);
            reason = null;
            return true;
        }

        /// <summary>
        /// New zone size, depth and filter for robot <paramref name="index"/> where it stands (host, at any time, see
        /// <see cref="MiningRobot.Configure"/>). Reason keys on refusal: "place.hostOnly", "robot.areaInvalid",
        /// "robot.filterInvalid", "place.areaTaken".
        /// </summary>
        public bool Configure(int index, int side, int depth, int filter, out string reason)
        {
            if (Replica) { reason = UI.Localization.Text("place.hostOnly"); return false; }
            if ((uint)index >= (uint)units.Count) { reason = UI.Localization.Text("place.blocked"); return false; }
            // Before the zone is looked up: the size may come from a guest's message.
            if (!Spec.IsValidSide(side)) { reason = UI.Localization.Text("robot.areaInvalid"); return false; }
            var robot = units[index].Robot;
            var order = OrderFor(robot, side, depth, filter);
            string problem = ZoneProblem(in order, robot);
            if (problem != null || !robot.Configure(order.Zone, depth, filter))
            {
                reason = UI.Localization.Text(problem ?? "robot.areaInvalid");
                return false;
            }
            Ledger.Reserve(robot, robot.Zone);
            // A larger zone may reach over the box: it moves to the new edge, like after placing (links stay).
            if (BoxProblem(index, planet.transform.TransformPoint(robot.Box)) == "box.inZone")
            {
                robot.Box = BoxPoint(robot.Zone, robot.Stand, robot);
                SyncBox(units[index]);
            }
            Revision++;
            reason = null;
            return true;
        }

        /// <summary>Recall (host): ends the order of robot <paramref name="index"/> and frees its zone; it waits where it stands.</summary>
        public bool Recall(int index)
        {
            if (Replica || (uint)index >= (uint)units.Count || !units[index].Robot.Recall()) return false;
            Ledger.Release(units[index].Robot);
            return true;
        }

        /// <summary>Index of the robot a collider belongs to, or -1.</summary>
        public int IndexOf(Collider collider)
        {
            if (!collider) return -1;
            for (int i = 0; i < units.Count; i++) if (units[i].Hit == collider) return i;
            return -1;
        }

        /// <summary>Starts or stops a robot (host decides); its box is emptied by <see cref="UseBox"/>. Returns the message for the player.</summary>
        public string Switch(int index)
        {
            if (Replica || (uint)index >= (uint)units.Count) return string.Empty;
            var robot = units[index].Robot;
            robot.Toggle();
            return UI.Localization.Text(robot.State == RobotState.Stopped ? Spec.HaltedKey
                : robot.State == RobotState.Finished ? Spec.FinishedKey : Spec.StartedKey);
        }

        /// <summary>Index of the robot whose box a collider belongs to, or -1.</summary>
        public int BoxIndexOf(Collider collider)
        {
            if (!collider) return -1;
            for (int i = 0; i < units.Count; i++) if (units[i].BoxHit == collider) return i;
            return -1;
        }

        /// <summary>World place the player put robot <paramref name="index"/> on.</summary>
        public Vector3 StandWorld(int index) => planet.transform.TransformPoint(units[index].Robot.Stand);

        /// <summary>World foot of the box of robot <paramref name="index"/> (zero vector when it has none).</summary>
        public Vector3 BoxWorld(int index) =>
            (uint)index < (uint)units.Count && units[index].Robot.Box != Vector3.zero ? planet.transform.TransformPoint(units[index].Robot.Box) : Vector3.zero;

        /// <summary>Link of the box of robot <paramref name="index"/> (invalid when it has none).</summary>
        public BeamLinkRef BoxLink(int index) => (uint)index < (uint)units.Count
            ? new BeamLinkRef(BeamDevice.RobotBox, RobotBox.LinkId(Spec.Class, units[index].Robot.Id)) : default;

        /// <summary>
        /// E on a box (host decides): the box content goes into <paramref name="pack"/> as far as it fits, also while the
        /// robot works. Returns the message for the player.
        /// </summary>
        public string UseBox(int index, HarvestInventory pack)
        {
            if (Replica || (uint)index >= (uint)units.Count || pack == null) return string.Empty;
            var hopper = units[index].Robot.Hopper;
            if (hopper.Amount == 0) return UI.Localization.Text("box.empty");
            long moved = 0;
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++) moved += hopper.TransferTo(pack, (MaterialId)m);
            return moved > 0 ? UI.Localization.Format("robot.taken", (moved / (double)HarvestInventory.CubicMetre).ToString("0.#"))
                : UI.Localization.Text("box.packFull");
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
            wallet.Refund(Spec.Price);
            Revision++;
            return true;
        }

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

        // ------------------------------------------------------------------ save and network

        public RobotSnapshot[] Capture()
        {
            var fleet = new RobotSnapshot[units.Count];
            for (int i = 0; i < units.Count; i++) fleet[i] = units[i].Robot.Capture();
            return fleet;
        }

        /// <summary>Applies a validated fleet (load, join, host updates on a guest).</summary>
        public void Restore(RobotSnapshot[] fleet)
        {
            // Links come with the saved chains (restored before the fleets): nothing dropped here may forget them.
            restoring = true;
            try { RestoreUnits(fleet); }
            finally { restoring = false; }
        }

        /// <summary>True while <see cref="Restore"/> runs: dropped boxes keep their chain links.</summary>
        private bool restoring;

        private void RestoreUnits(RobotSnapshot[] fleet)
        {
            int count = fleet?.Length ?? 0;
            bool changed = count != units.Count;
            while (units.Count > count) Remove(units.Count - 1);
            while (units.Count < count) Add();
            for (int i = 0; i < count; i++)
            {
                var robot = units[i].Robot;
                var zone = robot.Zone;
                Vector3 stand = robot.Stand;
                int id = robot.Id;
                Vector3 box = robot.Box;
                robot.Restore(fleet[i]);
                if (stand != robot.Stand) units[i].Rig.Settle();
                if (id != robot.Id || box != robot.Box) changed = true;
                if (stand != robot.Stand || zone != robot.Zone) changed = true;
                Ledger.Track(robot, robot.Zone, robot.Reserves);
            }
            // Robots of saves before version 24: ids and boxes are given by the host (guests get them with the next update).
            if (!Replica)
                for (int i = 0; i < count; i++)
                {
                    var robot = units[i].Robot;
                    if (!robot.Placed) continue;
                    if (robot.Id <= 0 || IdTaken(robot.Id, i)) { robot.Id = NextId(); changed = true; }
                    if (robot.Box == Vector3.zero) { robot.Box = BoxPoint(robot.Zone, robot.Stand, robot); changed = true; }
                }
            // Ids may have moved to other list places: every box whose id changed leaves first, so no id is registered
            // twice while the boxes register again.
            for (int i = 0; i < count; i++)
            {
                var robot = units[i].Robot;
                int link = robot.Placed ? RobotBox.LinkId(Spec.Class, robot.Id) : 0;
                if (units[i].Source != null && units[i].Source.SourceId != link) DropBox(units[i]);
            }
            // A restored box brings its links with the saved chains; an unlinked box stays unlinked.
            for (int i = 0; i < count; i++) SyncBox(units[i]);
            if (changed) Revision++;
        }

        private bool IdTaken(int id, int before)
        {
            for (int i = 0; i < before; i++) if (units[i].Robot.Id == id) return true;
            return false;
        }

        /// <summary>Lowest id above every id in use.</summary>
        private int NextId()
        {
            int highest = 0;
            for (int i = 0; i < units.Count; i++) highest = Math.Max(highest, units[i].Robot.Id);
            return RobotBox.NextId(highest);
        }

        private Unit Add()
        {
            var robot = new MiningRobot(Spec, Grid, planet.Data, planet.Strata, foundation) { Hardness = Hardness, MayDescend = mayDescend };
            var body = new GameObject(Spec.Class == RobotClass.Giant ? "Großroboter"
                : Spec.Class == RobotClass.Sweeper ? "Flächenräumer" : "Präzisionsroboter").transform;
            body.SetParent(transform, false);
            // Machine layer: build previews and placement overlap look through it, aiming with E (InteractionMask) hits it.
            body.gameObject.layer = PhysicsLayers.Machine;
            var rig = body.gameObject.AddComponent<RobotRig>();
            rig.Initialize(robot, planet, models, finish);
            var unit = new Unit { Robot = robot, Body = body, Rig = rig, Hit = rig.Hit };
            units.Add(unit);
            return unit;
        }

        private void Remove(int index)
        {
            var unit = units[index];
            Ledger.Release(unit.Robot);
            DropBox(unit);
            // A running job must not keep booking into a robot that no longer exists.
            unit.Robot.Restore(null);
            if (unit.Body) Destroy(unit.Body.gameObject);
            units.RemoveAt(index);
        }

        // ------------------------------------------------------------------ frame

        /// <summary>Time the frame work of this fleet took, bodies included (theirs from their last frame; frame benchmark).</summary>
        public double LastFrameMs { get; private set; }

        /// <summary>Managed allocations of that frame work; counted only while the frame benchmark asks (FrameMeter).</summary>
        public int LastFrameAllocations { get; private set; }

        private void Update()
        {
            long started = global::PlanetHarvest.Core.FrameMeter.Begin();
            Tick();
            double spent = global::PlanetHarvest.Core.FrameMeter.End(started, out int allocated);
            for (int i = 0; i < units.Count; i++)
            {
                spent += units[i].Rig.LastFrameMs;
                allocated += units[i].Rig.LastFrameAllocations;
            }
            LastFrameMs = spent;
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
                    units[i].Robot.Advance(enqueue);
                }
            }
            // Reservations follow the orders (host and guest), also down into a wider zone.
            for (int i = 0; i < units.Count; i++) Ledger.Track(units[i].Robot, units[i].Robot.Zone, units[i].Robot.Reserves);
            MoveBoxes();
            if (Time.time < nextCheck) return;
            nextCheck = Time.time + CheckSeconds;
            if (!Replica)
                for (int i = 0; i < units.Count; i++)
                    if (units[i].Robot.ContinueBelow()) Ledger.Reserve(units[i].Robot, units[i].Robot.Zone);
            for (int i = 0; i < units.Count; i++) Unload(units[i]);
        }

        /// <summary>
        /// Box check (host and guest, display only): notes the first held material no linked chain draws (robot status
        /// "box not linked"), updates the box outlet for the chains, its fill gauge and lamp. The robot loads only into its
        /// box (#237): chains take from it through <see cref="RobotBoxSource"/>, nothing goes to hoppers or capsules by itself.
        /// </summary>
        private void Unload(Unit unit)
        {
            var robot = unit.Robot;
            if (unit.Source != null) unit.Source.OutletPosition = OutletOf(unit);
            drawing = unit.Source != null ? BeamNetwork.LinkOf(unit.Source) : default;
            var undrawn = !robot.Placed || robot.Hopper.Amount == 0 ? MaterialId.None : RobotBox.Undrawn(robot.Hopper, drawn);
            robot.NoteTakers(undrawn);
            ShowBox(unit, undrawn);
        }

        private bool Drawn(MaterialId material) => beams != null && drawing.Valid && beams.Draws(in drawing, material);

        /// <summary>World position of a robot's box outlet: the spout with the lamp, where the beam leaves.</summary>
        private Vector3 OutletOf(Unit unit)
        {
            if (unit.Box) return unit.Box.TransformPoint(new Vector3(.32f, RobotBox.OutletHeight, -.32f) * RobotBox.Scale(Spec.Class));
            var robot = unit.Robot;
            Vector3 up = robot.Box.normalized;
            return planet.transform.TransformPoint(robot.Box + up * RobotBox.OutletHeight * RobotBox.Scale(Spec.Class));
        }

        /// <summary>Default box place of a planned zone (build preview): world point; false for an invalid zone.</summary>
        public bool BoxNear(in RobotZone zone, Vector3 standWorld, out Vector3 world)
        {
            world = default;
            if (!zone.Valid) return false;
            world = planet.transform.TransformPoint(BoxPoint(in zone, planet.transform.InverseTransformPoint(standWorld)));
            return true;
        }

        // ------------------------------------------------------------------ box scene objects

        /// <summary>
        /// Creates, moves or removes the box of a unit to match its robot (id, place); registers its source. Nothing is linked:
        /// the player leads a chain to the box.
        /// </summary>
        private void SyncBox(Unit unit)
        {
            var robot = unit.Robot;
            int link = robot.Placed ? RobotBox.LinkId(Spec.Class, robot.Id) : 0;
            if (link == 0 || robot.Box == Vector3.zero) { DropBox(unit); return; }
            if (unit.Source != null && unit.Source.SourceId != link) DropBox(unit);
            if (!unit.Box) BuildBox(unit, link);
            var frame = planet.transform;
            Vector3 up = frame.TransformDirection(robot.Box.normalized);
            Vector3 toRobot = Vector3.ProjectOnPlane(frame.TransformPoint(robot.Stand) - frame.TransformPoint(robot.Box), up);
            if (toRobot.sqrMagnitude < 1e-4f) toRobot = Vector3.ProjectOnPlane(frame.forward, up);
            if (toRobot.sqrMagnitude < 1e-4f) toRobot = Vector3.ProjectOnPlane(frame.right, up);
            unit.Box.SetPositionAndRotation(frame.TransformPoint(robot.Box), Quaternion.LookRotation(toRobot.normalized, up));
            if (unit.Source == null)
            {
                unit.Source = new RobotBoxSource(robot, link);
                unit.Source.OutletPosition = OutletOf(unit);
                if (beams != null) beams.RegisterSource(unit.Source);
            }
            unit.Source.OutletPosition = OutletOf(unit);
        }

        /// <summary>Removes the box of a unit; the host forgets its links (a later robot may get the same id).</summary>
        private void DropBox(Unit unit)
        {
            if (unit.Source != null && beams != null)
            {
                beams.UnregisterSource(unit.Source);
                if (!Replica && !restoring) beams.ForgetSource(BeamDevice.RobotBox, unit.Source.SourceId);
            }
            unit.Source = null;
            if (unit.Box) Destroy(unit.Box.gameObject);
            unit.Box = null;
            unit.BoxHit = null;
            unit.BoxFill = null;
            unit.BoxLamp = null;
            unit.BoxLampLods = System.Array.Empty<Renderer>();
            unit.BoxMotion = null;
            unit.BoxModel = false;
            unit.LampState = -1;
        }

        /// <summary>Lid, latches and fan of the boxes near the viewer (no allocation).</summary>
        private void MoveBoxes()
        {
            var view = Camera.main;
            if (!view) return;
            Vector3 eye = view.transform.position;
            boxSignals[Buildings.BuildingRig.Always] = 1;
            boxSignals[Buildings.BuildingRig.Power] = 1;
            for (int i = 0; i < units.Count; i++)
            {
                var unit = units[i];
                if (unit.BoxMotion == null || !unit.Box) continue;
                if ((unit.Box.position - eye).sqrMagnitude > BoxMotionRange * BoxMotionRange) continue;
                boxSignals[Buildings.BuildingRig.Work] = unit.BoxDraws ? 1 : 0;
                unit.BoxMotion.Step(Time.deltaTime, boxSignals);
            }
        }

        private static readonly Color BoxBody = new Color(.2f, .26f, .29f), BoxBand = new Color(.98f, .6f, .16f),
            BoxLid = new Color(.32f, .4f, .44f), BoxGauge = new Color(.95f, .82f, .3f), LampDrawn = new Color(.38f, .95f, .72f),
            LampIdle = new Color(.45f, .52f, .56f), LampFull = new Color(1f, .62f, .2f), LampUndrawn = new Color(.7f, .45f, 1f);
        private static readonly int TintId = Shader.PropertyToID("_Tint");

        private void BuildBox(Unit unit, int link)
        {
            float k = RobotBox.Scale(Spec.Class);
            var root = new GameObject($"Kiste:{name}:{unit.Robot.Id}").transform;
            root.SetParent(transform, false);
            root.gameObject.layer = PhysicsLayers.Machine;
            var model = models ? models.Spawn(GameModel.RobotBox, root, finish) : null;
            if (model)
            {
                // Blender box at unit size: outlet, lamp and fill column sit where the primitive box had them.
                model.localScale = Vector3.one * k;
                var modelLamp = ModelLibrary.Find(model, "Leuchte")?.GetComponent<Renderer>();
                var column = ModelLibrary.Find(model, "Fuellstand");
                if (modelLamp && column)
                {
                    column.localScale = new Vector3(1, .001f, 1);
                    unit.BoxLamp = modelLamp;
                    unit.BoxLampLods = LodCopies(modelLamp);
                    unit.BoxFill = column;
                    unit.BoxModel = true;
                    var table = BeamDeviceMotions.Of(GameModel.RobotBox);
                    if (table != null) unit.BoxMotion = new PartMotion(model, table);
                }
                else Destroy(model.gameObject);
            }
            if (!unit.BoxModel) BuildPrimitiveBox(unit, root, k);
            var hit = root.gameObject.AddComponent<BoxCollider>();
            hit.center = new Vector3(0, .36f, 0) * k;
            hit.size = new Vector3(1.04f, .72f, 1.04f) * k;
            var marker = root.gameObject.AddComponent<BeamSourceMarker>();
            marker.Device = BeamDevice.RobotBox;
            marker.Id = link;
            unit.Box = root;
            unit.BoxHit = hit;
            unit.LampState = -1;
        }

        /// <summary>Renderers of the lower levels of detail of a model part (its children Part__L1, Part__L2).</summary>
        private static Renderer[] LodCopies(Renderer part)
        {
            var copies = new List<Renderer>(2);
            foreach (Transform child in part.transform)
                if (child.name.StartsWith(part.name + "__L", System.StringComparison.Ordinal) && child.TryGetComponent(out Renderer r)) copies.Add(r);
            return copies.ToArray();
        }

        /// <summary>Box from primitives when the model is missing (tests without the library).</summary>
        private void BuildPrimitiveBox(Unit unit, Transform root, float k)
        {
            // Body, orange band, lid, outlet post with its lamp, and a gauge on the side that shows the fill level.
            FieldProps.Part(root, "Korpus", PrimitiveType.Cube, new Vector3(0, .3f, 0) * k, new Vector3(1f, .6f, 1f) * k, BoxBody, finish);
            FieldProps.Part(root, "Band", PrimitiveType.Cube, new Vector3(0, .48f, 0) * k, new Vector3(1.04f, .1f, 1.04f) * k, BoxBand, finish);
            FieldProps.Part(root, "Deckel", PrimitiveType.Cube, new Vector3(0, .64f, 0) * k, new Vector3(1.02f, .08f, 1.02f) * k, BoxLid, finish);
            FieldProps.Part(root, "Auslass", PrimitiveType.Cylinder, new Vector3(.32f, .82f, -.32f) * k, new Vector3(.12f, .2f, .12f) * k, BoxLid, finish);
            var lamp = FieldProps.Part(root, "Leuchte", PrimitiveType.Sphere, new Vector3(.32f, RobotBox.OutletHeight, -.32f) * k,
                Vector3.one * .2f * k, LampIdle, finish);
            FieldProps.Part(root, "Skala", PrimitiveType.Cube, new Vector3(.515f, .3f, 0) * k, new Vector3(.03f, .5f, .14f) * k, BoxLid, finish);
            var gaugeRoot = new GameObject("Füllstand").transform;
            gaugeRoot.SetParent(root, false);
            gaugeRoot.localPosition = new Vector3(.53f, .05f, 0) * k;
            FieldProps.Part(gaugeRoot, "Säule", PrimitiveType.Cube, new Vector3(0, .5f, 0), new Vector3(.03f, 1, .1f) * k, BoxGauge, finish);
            gaugeRoot.localScale = new Vector3(1, .001f, 1);
            unit.BoxFill = gaugeRoot;
            unit.BoxLamp = lamp.GetComponent<Renderer>();
        }

        /// <summary>Fill gauge and lamp: mint = a chain draws, amber = full and waiting, violet = holds material no chain draws.</summary>
        private void ShowBox(Unit unit, MaterialId undrawn)
        {
            if (!unit.Box) return;
            var hopper = unit.Robot.Hopper;
            float fill = hopper.Capacity > 0 ? Mathf.Clamp01(hopper.Amount / (float)hopper.Capacity) : 0;
            // The model's column is scaled with the model (its pivot at the foot); the primitive one in box units.
            unit.BoxFill.localScale = new Vector3(1, Mathf.Max(.001f, unit.BoxModel ? fill : fill * .5f * RobotBox.Scale(Spec.Class)), 1);
            int state = undrawn != MaterialId.None ? 3 : unit.Robot.State == RobotState.Full ? 2 : hopper.Amount > 0 ? 1 : 0;
            // The lid opens while a chain draws what the box holds.
            unit.BoxDraws = drawing.Valid && hopper.Amount > 0 && undrawn == MaterialId.None;
            if (state == unit.LampState) return;
            unit.LampState = state;
            unit.BoxLamp.GetPropertyBlock(lampBlock);
            lampBlock.SetColor(TintId, state == 3 ? LampUndrawn : state == 2 ? LampFull : state == 1 ? LampDrawn : LampIdle);
            unit.BoxLamp.SetPropertyBlock(lampBlock);
            for (int l = 0; l < unit.BoxLampLods.Length; l++) unit.BoxLampLods[l].SetPropertyBlock(lampBlock);
        }

        private void OnDestroy()
        {
            foreach (var unit in units)
            {
                if (unit.Source != null && beams != null) beams.UnregisterSource(unit.Source);
                Ledger?.Release(unit.Robot);
                unit.Robot.Restore(null);
            }
            if (finish) Destroy(finish);
        }
    }
}
