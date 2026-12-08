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
    /// light, unloading into takers near the zone and salvage capsules for what nobody takes. Digging runs as scheduled jobs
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
        }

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
        private Func<MaterialId, bool> takes;
        private RobotReach reachNow;
        private HarvestInventory spill;
        private float nextCheck;
        private RobotOrder checking;
        private MiningRobot mover;
        private bool moving;

        /// <summary>Guest machine: shows the host's fleet, never digs or books.</summary>
        public bool Replica { get; set; }
        /// <summary>Further takers next to the beam hoppers (buffer store …); null = beam hoppers only.</summary>
        public IRobotTaker ExtraTaker { get; set; }
        /// <summary>Salvage capsules for material without a taker (host); null = it stays in the hopper.</summary>
        public SalvageCapsules Capsules { get; set; }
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
            takes = Takes;
            mayDescend = (robot, below) => Ledger.MayDescend(robot, in below);
            enqueue = job => this.scheduler != null && this.scheduler.Enqueue(job);
            spill = new HarvestInventory(spec.HopperCapacity);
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

        /// <summary>Planet-local ground point next to the robot's zone where its salvage capsule lands.</summary>
        private Vector3 CapsulePoint(MiningRobot robot)
        {
            // Beyond the edge the stand is nearest to, so the capsule lies on the side the player came from.
            var zone = robot.Zone;
            Vector3 best = default;
            float nearest = float.MaxValue;
            for (int i = 0; i < 4; i++)
            {
                float out1 = i % 2 == 0 ? -.12f : 1.12f;
                Vector3 direction = i < 2 ? Grid.Direction(in zone, out1, .5f) : Grid.Direction(in zone, .5f, out1);
                float angle = Vector3.Angle(direction, robot.Stand);
                if (angle >= nearest) continue;
                nearest = angle;
                best = direction;
            }
            return placement.Surface(best, out Vector3 point, out _)
                ? planet.transform.InverseTransformPoint(point) + best * .6f : best * robot.Stand.magnitude;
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

        /// <summary>
        /// E on a robot (host decides): a waiting robot (full, stopped, finished) hands its load to <paramref name="pack"/>;
        /// otherwise it starts or stops. A finished, empty robot is dismantled and refunded. Returns the message for the player.
        /// </summary>
        public string Use(int index, HarvestInventory pack)
        {
            if (Replica || (uint)index >= (uint)units.Count) return string.Empty;
            var robot = units[index].Robot;
            if (pack != null && robot.State != RobotState.Working && robot.Hopper.Amount > 0)
            {
                long moved = 0;
                for (int m = 1; m < HarvestInventory.MaterialSlots; m++) moved += robot.Hopper.TransferTo(pack, (MaterialId)m);
                if (moved > 0) return UI.Localization.Format("robot.taken", moved / HarvestInventory.CubicMetre);
            }
            if (robot.State == RobotState.Finished && robot.Hopper.Amount == 0 && robot.TryRemove())
            {
                Remove(index);
                wallet.Refund(Spec.Price);
                Revision++;
                return UI.Localization.Text(Spec.RemovedKey);
            }
            robot.Toggle();
            return UI.Localization.Text(robot.State == RobotState.Stopped ? Spec.HaltedKey
                : robot.State == RobotState.Finished ? Spec.FinishedKey : Spec.StartedKey);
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
            int count = fleet?.Length ?? 0;
            bool changed = count != units.Count;
            while (units.Count > count) Remove(units.Count - 1);
            while (units.Count < count) Add();
            for (int i = 0; i < count; i++)
            {
                var robot = units[i].Robot;
                var zone = robot.Zone;
                Vector3 stand = robot.Stand;
                robot.Restore(fleet[i]);
                if (stand != robot.Stand) units[i].Rig.Settle();
                if (stand != robot.Stand || zone != robot.Zone) changed = true;
                Ledger.Track(robot, robot.Zone, robot.Reserves);
            }
            if (changed) Revision++;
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
            if (Time.time < nextCheck) return;
            nextCheck = Time.time + CheckSeconds;
            if (!Replica)
                for (int i = 0; i < units.Count; i++)
                    if (units[i].Robot.ContinueBelow()) Ledger.Reserve(units[i].Robot, units[i].Robot.Zone);
            var toPlanet = planet.transform.worldToLocalMatrix;
            for (int i = 0; i < units.Count; i++) Unload(units[i].Robot, in toPlanet);
        }

        /// <summary>
        /// Hands the load to every taker near the zone. What nobody takes may fill half the hopper, then this part goes into a
        /// salvage capsule at the edge of the zone, so a robot never stands still because of a material without a taker.
        /// Host and guest run the taker check themselves (hoppers and chains are replicated); there it is display only.
        /// </summary>
        private void Unload(MiningRobot robot, in Matrix4x4 toPlanet)
        {
            if (!robot.Placed || robot.Hopper.Amount == 0) { robot.NoteTakers(MaterialId.None); return; }
            reachNow = new RobotReach(Grid, robot.Zone, in toPlanet, Spec.UnloadRange);
            if (!Replica)
            {
                if (beams != null) beams.Feed(robot.Hopper, in reachNow);
                if (ExtraTaker != null && robot.Hopper.Amount > 0) ExtraTaker.Feed(robot.Hopper, in reachNow);
            }
            var untaken = RobotHopper.Untaken(robot.Hopper, takes, out long volume);
            if (!Replica && RobotHopper.MustSpill(robot.Hopper, volume) && RobotHopper.TrySpill(robot.Hopper, takes, spill, Capsules, CapsulePoint(robot)))
                untaken = MaterialId.None;
            robot.NoteTakers(untaken);
        }

        /// <summary>A hopper or buffer store in reach of a zone that takes robot loads; its world point.</summary>
        public bool TakerNear(in RobotZone zone, out Vector3 world)
        {
            reachNow = new RobotReach(Grid, in zone, planet.transform.worldToLocalMatrix, Spec.UnloadRange);
            var line = beams != null ? beams.NearestHopper(in reachNow) : null;
            if (line != null)
            {
                world = beams.Orb(line, 0);
                return true;
            }
            world = default;
            return ExtraTaker != null && ExtraTaker.TryNearest(in reachNow, out world);
        }

        private bool Takes(MaterialId material) => (beams != null && beams.NearestHopper(in reachNow, material) != null) ||
            (ExtraTaker != null && ExtraTaker.Takes(material, in reachNow));

        private void OnDestroy()
        {
            foreach (var unit in units)
            {
                Ledger?.Release(unit.Robot);
                unit.Robot.Restore(null);
            }
            if (finish) Destroy(finish);
        }
    }
}
