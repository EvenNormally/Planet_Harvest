using System;
using PlanetHarvest.Mining;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Drones
{
    /// <summary>
    /// One drone (pure logic, host only): a state machine over <see cref="DroneState"/> with radial climbs and descents and
    /// great-circle cruise (<see cref="DroneFlight"/>), its own buffer and at most one <see cref="DroneCutJob"/>. Targets,
    /// reservations and locks come from <see cref="DroneFleetState"/>, which ticks every drone and moves buffer content into
    /// the intake. Before a descent the approach is checked from up to six directions; all blocked locks the target
    /// (unreachable, doubling wait). A finished cut retargets at once; with nothing left the drone flies home.
    /// </summary>
    public sealed class DroneBrain
    {
        private bool jobQueued;
        private float retryAt;
        private int seenGeneration = -1, resolveUntil = -1;
        internal readonly IslandCellWalker Walker = new IslandCellWalker();

        internal DroneBrain(int hangar, int slot, int level, Vector3 position, long capacity)
        {
            Hangar = hangar;
            Slot = slot;
            Level = DroneSettings.ClampLevel(level);
            Position = position;
            Home = position;
            Buffer = new HarvestInventory(Math.Max(capacity, DroneSettings.BufferCapacity(Level)));
            State = DroneState.Hangar;
        }

        /// <summary>Building id of the hangar.</summary>
        public int Hangar { get; }
        public int Slot { get; }
        /// <summary>Hangar level index (0 = level 1): speed, buffer, hardness.</summary>
        public int Level { get; private set; }
        public DroneState State { get; private set; }
        /// <summary>Planet-local position.</summary>
        public Vector3 Position { get; private set; }
        public DroneTargetKind TargetKind { get; private set; }
        /// <summary>Island id (0 while unresolved after loading) or capsule id.</summary>
        public int TargetId { get; private set; }
        /// <summary>A cell of the target island (kept current from the index; saved instead of the id).</summary>
        public Vector3Int TargetCell { get; private set; }
        /// <summary>Working point above the target.</summary>
        public Vector3 Hover { get; private set; }
        /// <summary>Start of the checked descent.</summary>
        public Vector3 Approach { get; private set; }
        public float CruiseRadius { get; private set; }
        /// <summary>Flight leg inside the state (descent 0–1, return 0–2).</summary>
        public int Leg { get; private set; }
        /// <summary>Destination of the return flight.</summary>
        public Vector3 Home { get; private set; }
        /// <summary>True if <see cref="Home"/> is the elevator park point (hangar without support).</summary>
        public bool HomeIsPark { get; private set; }
        /// <summary>Drone buffer; stays booked here until the uplink moves it or the finale settles it.</summary>
        public HarvestInventory Buffer { get; }
        /// <summary>Running or last cut (null when none).</summary>
        public DroneCutJob Job { get; private set; }
        /// <summary>Volume moved into the intake in the last uplink tick (cm³).</summary>
        public long LastTransfer { get; internal set; }

        /// <summary>Where the drone is heading or working (display).</summary>
        public Vector3 Aim => State == DroneState.Return ? Home : TargetKind != DroneTargetKind.None ? Hover : Position;

        internal void SetLevel(int level)
        {
            Level = DroneSettings.ClampLevel(level);
            Buffer.Expand(DroneSettings.BufferCapacity(Level));
        }

        // ------------------------------------------------------------------ tick

        internal void Tick(DroneFleetState fleet, DroneContext ctx, Vector3 hangarHome, Vector3 park, bool grounded, bool off, float dt)
        {
            float now = ctx.Now;
            float step = DroneSettings.FlightSpeed(Level) * dt;
            Vector3 home = grounded ? park : hangarHome;
            switch (State)
            {
                case DroneState.Hangar:
                case DroneState.Idle:
                    if (grounded)
                    {
                        BeginReturn(park, true, ctx, off);
                        break;
                    }
                    if (off)
                    {
                        State = DroneState.Hangar;
                        break;
                    }
                    if (State == DroneState.Hangar)
                    {
                        State = DroneState.Idle;
                        retryAt = now;
                    }
                    if (now >= retryAt || (ctx.Islands != null && ctx.Islands.Generation != seenGeneration))
                        Retarget(fleet, ctx, hangarHome, false, off);
                    break;
                case DroneState.Parked:
                    if (!grounded) BeginReturn(hangarHome, false, ctx, off);
                    break;
                case DroneState.Return:
                    if (HomeIsPark != grounded || (Home - home).sqrMagnitude > 1f) BeginReturn(home, grounded, ctx, off);
                    else FlyHome(step, now, off);
                    break;
                case DroneState.Climb:
                case DroneState.Cruise:
                case DroneState.Descend:
                    if (grounded || off)
                    {
                        EndMission();
                        BeginReturn(home, grounded, ctx, off);
                        break;
                    }
                    FlyOut(fleet, ctx, hangarHome, step, now);
                    break;
                case DroneState.Mining:
                case DroneState.Backlog:
                    if (grounded || off)
                    {
                        EndMission();
                        BeginReturn(home, grounded, ctx, off);
                        break;
                    }
                    Work(fleet, ctx, hangarHome, now);
                    break;
            }
        }

        private void Retarget(DroneFleetState fleet, DroneContext ctx, Vector3 hangarHome, bool returnIfNone, bool off)
        {
            seenGeneration = ctx.Islands != null ? ctx.Islands.Generation : 0;
            if (!off && fleet.TryAssign(this, ctx, hangarHome, out var kind, out int id, out var cell, out var hover))
            {
                TargetKind = kind;
                TargetId = id;
                TargetCell = cell;
                Hover = hover;
                Approach = hover;
                resolveUntil = -1;
                float highest = ctx.World != null ? ctx.World.HighestTerrain(Position, Hover) : 0f;
                CruiseRadius = DroneFlight.CruiseRadius(highest, Position, Hover);
                Leg = 0;
                State = DroneState.Climb;
                return;
            }
            retryAt = ctx.Now + DroneSettings.RetargetSeconds;
            if (returnIfNone) BeginReturn(hangarHome, false, ctx, off);
        }

        // ------------------------------------------------------------------ outbound

        private void FlyOut(DroneFleetState fleet, DroneContext ctx, Vector3 hangarHome, float step, float now)
        {
            int status = RefreshTarget(ctx);
            if (status < 0)
            {
                EndMission();
                Retarget(fleet, ctx, hangarHome, true, false);
                return;
            }
            var p = Position;
            switch (State)
            {
                case DroneState.Climb:
                    bool climbed = DroneFlight.Climb(ref p, CruiseRadius, step);
                    Position = p;
                    if (climbed && PickApproach(fleet, ctx, hangarHome, now)) State = DroneState.Cruise;
                    return;
                case DroneState.Cruise:
                    bool above = DroneFlight.Cruise(ref p, DroneFlight.CruisePoint(Approach, CruiseRadius), CruiseRadius, step);
                    Position = p;
                    if (!above) return;
                    // Sight check right before the descent; a different clear approach means one more cruise leg.
                    Vector3 before = Approach;
                    if (!PickApproach(fleet, ctx, hangarHome, now)) return;
                    if ((Approach - before).sqrMagnitude <= DroneSettings.Arrival * DroneSettings.Arrival)
                    {
                        State = DroneState.Descend;
                        Leg = 0;
                    }
                    return;
                default:
                    if (Leg == 0)
                    {
                        if (DroneFlight.Move(ref p, Approach, step)) Leg = 1;
                        Position = p;
                        return;
                    }
                    bool arrived = DroneFlight.Move(ref p, Hover, step);
                    Position = p;
                    if (arrived) Arrive(fleet, ctx, hangarHome, now);
                    return;
            }
        }

        private bool PickApproach(DroneFleetState fleet, DroneContext ctx, Vector3 hangarHome, float now)
        {
            int index = DroneFlight.ChooseApproach(ctx.World, Hover, hangarHome, CruiseRadius, out var approach);
            if (index >= 0)
            {
                Approach = approach;
                return true;
            }
            fleet.LockUnreachable(this, now);
            EndMission();
            Retarget(fleet, ctx, hangarHome, true, false);
            return false;
        }

        /// <summary>
        /// Follows the target in the index (D1: halved → the id's larger part, gone → new target). 1 valid, 0 waiting for
        /// the index (after loading), −1 gone.
        /// </summary>
        private int RefreshTarget(DroneContext ctx)
        {
            if (TargetKind == DroneTargetKind.Capsule)
            {
                var capsules = ctx.Capsules;
                int index = capsules != null ? capsules.IndexOf(TargetId) : -1;
                if (index < 0) return -1;
                Vector3 position = capsules.Position(index);
                Hover = position + DroneFlight.Up(position) * DroneSettings.HoverHeight;
                return 1;
            }
            if (TargetKind != DroneTargetKind.Island) return -1;
            var islands = ctx.Islands;
            if (islands == null) return -1;
            if (TargetId == 0 || !islands.TryGet(TargetId, out var info))
            {
                if (islands.TryFindNear(TargetCell, out int id) && islands.TryGet(id, out info)) TargetId = id;
                else if (TargetId != 0) return -1;
                else
                {
                    // Loaded mid-mission: the rebuilt index needs a pass or two before the island is known again.
                    if (resolveUntil < 0) resolveUntil = islands.Generation + IslandIndex.ConfirmPasses;
                    return islands.Generation < resolveUntil ? 0 : -1;
                }
            }
            resolveUntil = -1;
            TargetCell = info.Start;
            Vector3 hover = HoverOver(info);
            if ((hover - Hover).sqrMagnitude > 1f) Hover = hover;
            return 1;
        }

        /// <summary>Working point: radially above the island's centre of mass, <see cref="DroneSettings.HoverHeight"/> over its top.</summary>
        public static Vector3 HoverOver(in IslandInfo island) =>
            DroneFlight.Up(island.Centroid) * (island.TopRadius + DroneSettings.HoverHeight);

        // ------------------------------------------------------------------ at the target

        private void Arrive(DroneFleetState fleet, DroneContext ctx, Vector3 hangarHome, float now)
        {
            State = DroneState.Mining;
            if (TargetKind == DroneTargetKind.Capsule) TakeCapsule(fleet, ctx, hangarHome);
            else if (!StartJob(ctx) && RefreshTarget(ctx) < 0)
            {
                EndMission();
                Retarget(fleet, ctx, hangarHome, true, false);
            }
        }

        private bool StartJob(DroneContext ctx)
        {
            var islands = ctx.Islands;
            if (islands == null || ctx.Grid == null || TargetId == 0 || !islands.TryGet(TargetId, out var info)) return false;
            var gate = new CellGate(ctx.Strata, DroneSettings.ClearanceFor(Level), ctx.Protect);
            Job = new DroneCutJob(Walker, islands, ctx.Grid, info, Buffer, gate, ctx.Freight?.Program, DroneSettings.CellsPerSecond(Level));
            jobQueued = ctx.Jobs != null && ctx.Jobs.Enqueue(Job);
            return true;
        }

        private void Work(DroneFleetState fleet, DroneContext ctx, Vector3 hangarHome, float now)
        {
            if (TargetKind == DroneTargetKind.Capsule)
            {
                if (Buffer.Free >= HarvestInventory.CubicMetre || Buffer.FreeForOre >= HarvestInventory.CubicMetre)
                    TakeCapsule(fleet, ctx, hangarHome);
                else State = DroneState.Backlog;
                return;
            }
            if (Job == null)
            {
                // After loading or a cut ended from outside: resolve the island again, then cut on.
                int status = RefreshTarget(ctx);
                if (status == 0) return;
                if (status < 0 || !StartJob(ctx))
                {
                    EndMission();
                    Retarget(fleet, ctx, hangarHome, true, false);
                }
                return;
            }
            // A full scheduler queue: wait one tick and try again.
            if (!jobQueued && Job.Running && ctx.Jobs != null) jobQueued = ctx.Jobs.Enqueue(Job);
            if (Job.Running)
            {
                State = Job.Paused ? DroneState.Backlog : DroneState.Mining;
                return;
            }
            if (Job.State != ExcavationState.Finished)
            {
                // Ended from outside (forced scheduler run on save, scheduler destroyed): a fresh cut on the same island
                // follows on the next tick; a full buffer makes it wait in backlog again.
                Job = null;
                jobQueued = false;
                return;
            }
            // Finished: whatever is left of the island could not be cut; lock it so no drone flies there in vain.
            var job = Job;
            if (job.Refused > 0) fleet.LockTooHard(this, job.HardestRefused);
            else if (job.Blocked > 0) fleet.LockUnreachable(this, now);
            else if (job.Foreign > 0) fleet.LockForeign(this);
            EndMission();
            Retarget(fleet, ctx, hangarHome, true, false);
        }

        private void TakeCapsule(DroneFleetState fleet, DroneContext ctx, Vector3 hangarHome)
        {
            var capsules = ctx.Capsules;
            if (capsules == null || capsules.IndexOf(TargetId) < 0)
            {
                EndMission();
                Retarget(fleet, ctx, hangarHome, true, false);
                return;
            }
            capsules.Take(TargetId, Buffer);
            if (capsules.IndexOf(TargetId) >= 0)
            {
                State = DroneState.Backlog;
                return;
            }
            EndMission();
            Retarget(fleet, ctx, hangarHome, true, false);
        }

        // ------------------------------------------------------------------ home

        private void BeginReturn(Vector3 home, bool park, DroneContext ctx, bool off)
        {
            Home = home;
            HomeIsPark = park;
            Leg = 0;
            if ((Position - home).sqrMagnitude <= DroneSettings.Arrival * DroneSettings.Arrival)
            {
                Rest(ctx.Now, off);
                return;
            }
            float highest = ctx.World != null ? ctx.World.HighestTerrain(Position, home) : 0f;
            CruiseRadius = DroneFlight.CruiseRadius(highest, Position, home);
            State = DroneState.Return;
        }

        private void FlyHome(float step, float now, bool off)
        {
            var p = Position;
            switch (Leg)
            {
                case 0:
                    if (DroneFlight.Climb(ref p, CruiseRadius, step)) Leg = 1;
                    break;
                case 1:
                    if (DroneFlight.Cruise(ref p, Home, CruiseRadius, step)) Leg = 2;
                    break;
                default:
                    if (DroneFlight.Move(ref p, Home, step))
                    {
                        Position = Home;
                        Rest(now, off);
                        return;
                    }
                    break;
            }
            Position = p;
        }

        private void Rest(float now, bool off)
        {
            Position = Home;
            Leg = 0;
            State = HomeIsPark ? DroneState.Parked : off ? DroneState.Hangar : DroneState.Idle;
            retryAt = now;
        }

        /// <summary>Ends the mission: a running cut is cancelled (every removed cell is already booked), the target freed.</summary>
        internal void EndMission()
        {
            if (Job != null && Job.Running) Job.Cancel();
            Job = null;
            jobQueued = false;
            TargetKind = DroneTargetKind.None;
            TargetId = 0;
            resolveUntil = -1;
        }

        // ------------------------------------------------------------------ save

        internal DroneSnapshot Capture()
        {
            var cell = TargetCell;
            // The island's start cell is usually cut first; the next queued cell is a better anchor for the reload.
            if (Job != null && Job.Running && Job.TryPeekNext(out var next)) cell = next;
            var content = new long[HarvestInventory.MaterialSlots];
            for (int m = 1; m < content.Length; m++) content[m] = Buffer.AmountOf((MaterialId)m);
            return new DroneSnapshot
            {
                hangar = Hangar, slot = Slot, state = (int)State, position = Position, target = (int)TargetKind,
                targetCell = cell, capsule = TargetKind == DroneTargetKind.Capsule ? TargetId : 0, hover = Hover,
                approach = Approach, cruise = CruiseRadius, leg = Leg, home = Home, parkHome = HomeIsPark, content = content
            };
        }

        internal void Restore(DroneSnapshot saved)
        {
            State = (DroneState)saved.state;
            Position = saved.position;
            TargetKind = (DroneTargetKind)saved.target;
            TargetCell = saved.targetCell;
            TargetId = TargetKind == DroneTargetKind.Capsule ? saved.capsule : 0;
            Hover = saved.hover;
            Approach = saved.approach;
            CruiseRadius = saved.cruise;
            Leg = saved.leg;
            Home = saved.home;
            HomeIsPark = saved.parkHome;
            Job = null;
            jobQueued = false;
            resolveUntil = -1;
            retryAt = 0;
            seenGeneration = -1;
            if (saved.content != null)
                for (int m = 1; m < saved.content.Length && m < HarvestInventory.MaterialSlots; m++)
                    if (saved.content[m] > 0) Buffer.TryAdd((MaterialId)m, saved.content[m]);
            // A target-less drone in a mission state flies home.
            if (TargetKind == DroneTargetKind.None && State != DroneState.Hangar && State != DroneState.Idle &&
                State != DroneState.Parked && State != DroneState.Return)
                State = DroneState.Idle;
        }

        internal DroneView View() => new DroneView
        {
            hangar = Hangar, slot = (byte)Slot, state = (byte)State, target = (byte)TargetKind, position = Position, aim = Aim
        };
    }
}
