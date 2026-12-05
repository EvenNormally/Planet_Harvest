using System;
using System.Collections.Generic;
using PlanetHarvest.Buildings;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using PlanetHarvest.Progression;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Drones
{
    /// <summary>Queue for drone cuts (the scene passes the <see cref="ExcavationScheduler"/>; tests run jobs directly).</summary>
    public interface IDroneJobQueue
    {
        /// <summary>False if the queue is full; the drone tries again on its next tick.</summary>
        bool Enqueue(IExcavation job);
    }

    /// <summary>Islands drones must leave alone: a building stands on them or a robot work area reserves cells in them.</summary>
    public interface IIslandVeto
    {
        bool Blocked(in IslandInfo island);
    }

    /// <summary>
    /// Everything a fleet tick reads (host only). Fill the references once and set <see cref="Now"/> every frame; the
    /// object is reused, nothing is allocated per tick.
    /// </summary>
    public sealed class DroneContext
    {
        /// <summary>Game time in seconds (locks and retries).</summary>
        public float Now;
        public IslandIndex Islands;
        /// <summary>The grid the index reads (the cut walks it).</summary>
        public IIslandGrid Grid;
        public SalvageCapsules Capsules;
        /// <summary>Intake (<see cref="EarthFreight.Load(HarvestInventory, MaterialId, long)"/> through the uplink rule) and freight program.</summary>
        public EarthFreight Freight;
        public IDroneWorld World;
        public IDroneJobQueue Jobs;
        public IIslandVeto Veto;
        /// <summary>Layers for the hardness test of the cut (null: no hardness test).</summary>
        public StrataMap Strata;
        /// <summary>Protected cells (foundations, elevator, work areas) for the cut's <see cref="CellGate"/>.</summary>
        public Predicate<Vector3Int> Protect;
    }

    /// <summary>A target the fleet does not assign for now (HUD: "zu hart (H n)", "unerreichbar").</summary>
    public struct DroneLock
    {
        public DroneTargetKind Kind;
        /// <summary>Island id (0 while unresolved after loading) or capsule id.</summary>
        public int Id;
        /// <summary>A cell of the island (saved; finds the island again after loading).</summary>
        public Vector3Int Cell;
        public DroneLockReason Reason;
        /// <summary>Game time until which an unreachable target waits.</summary>
        public float Until;
        public int Failures;
        /// <summary>Hardness class that stopped the cut (too hard).</summary>
        public int Hardness;
        /// <summary>Hangar level index at the lock: too hard stays locked up to this level.</summary>
        public int Level;
    }

    /// <summary>
    /// The drone fleet (pure logic, host only; Plan §7): up to two hangars with 2/4/6 drones by level, their drones as a
    /// plain list, the target choice (nearest released island or salvage capsule in the hangar's search radius, one drone
    /// per started 500 m³, never vetoed islands, locks for unreachable, too hard and foreign rests) and the transfer of
    /// every buffer into the regular intake through the backpack uplink rule (<see cref="PackUplink.Step"/>, 0.25-s ticks,
    /// no beam chain). Reservations are derived from the drones' targets, so they follow the index ids (a halved island
    /// keeps its drones on the larger part). <see cref="StopAll"/> (finale) stops targeting and transfers and sends the
    /// fleet home with full buffers for the settlement. A hangar without support sends its drones to the elevator park.
    /// Material is only ever in a drone buffer, the intake or a capsule: <see cref="Holding(MaterialId)"/> is the balance line.
    /// </summary>
    public sealed class DroneFleetState
    {
        private struct HangarEntry
        {
            public int Id;
            public int Level;
            public Vector3 Home;
            public bool Supported;
            public bool Enabled;
        }

        /// <summary>Most locks kept (save validation).</summary>
        public const int MaxLocks = 1024;

        private readonly List<HangarEntry> hangars = new List<HangarEntry>(HangarTiers.MaxHangars);
        private readonly List<DroneBrain> drones = new List<DroneBrain>(12);
        private readonly List<DroneLock> locks = new List<DroneLock>(16);
        private readonly UplinkClock clock = new UplinkClock();
        private readonly MaterialId[] scratch = PackUplink.CreateScratch();
        private Vector3 park;
        private int lockGeneration = -1, lockResolveUntil = -1;

        /// <summary>True after <see cref="StopAll"/>: no targets, no transfers, drones go home.</summary>
        public bool Stopped { get; private set; }
        public int Count => drones.Count;
        public DroneBrain this[int index] => drones[index];
        public int HangarCount => hangars.Count;
        /// <summary>Current locks. Index with a for loop.</summary>
        public IReadOnlyList<DroneLock> Locks => locks;
        /// <summary>Changes with hangars, drones and locks (network: resend the lock list).</summary>
        public int Revision { get; private set; }

        // ------------------------------------------------------------------ hangars

        /// <summary>
        /// Adds or updates a hangar (building id, level index 0..2, planet-local launch point) and creates the drones its
        /// level carries. False if two other hangars exist already.
        /// </summary>
        public bool SetHangar(int id, int level, Vector3 home)
        {
            if (id <= 0) throw new ArgumentOutOfRangeException(nameof(id));
            level = DroneSettings.ClampLevel(level);
            int index = HangarIndex(id);
            if (index < 0)
            {
                if (hangars.Count >= HangarTiers.MaxHangars) return false;
                hangars.Add(new HangarEntry { Id = id, Level = level, Home = home, Supported = true, Enabled = true });
            }
            else
            {
                var entry = hangars[index];
                entry.Level = Math.Max(entry.Level, level);
                entry.Home = home;
                hangars[index] = entry;
                level = entry.Level;
            }
            int wanted = DroneSettings.DronesPerHangar(level);
            for (int slot = 0; slot < wanted; slot++)
                if (DroneIndex(id, slot) < 0)
                    drones.Add(new DroneBrain(id, slot, level, home, DroneSettings.BufferCapacity(level)));
            for (int i = 0; i < drones.Count; i++)
                if (drones[i].Hangar == id) drones[i].SetLevel(level);
            Revision++;
            return true;
        }

        public int HangarLevel(int id)
        {
            int index = HangarIndex(id);
            return index >= 0 ? hangars[index].Level : -1;
        }

        /// <summary>Support state of a hangar (computed by the scene); without support its drones park at the elevator.</summary>
        public void SetHangarSupported(int id, bool supported)
        {
            int index = HangarIndex(id);
            if (index < 0 || hangars[index].Supported == supported) return;
            var entry = hangars[index];
            entry.Supported = supported;
            hangars[index] = entry;
            Revision++;
        }

        /// <summary>Player switch (hangar toggle): off sends its drones home and keeps them there.</summary>
        public void SetHangarEnabled(int id, bool enabled)
        {
            int index = HangarIndex(id);
            if (index < 0 || hangars[index].Enabled == enabled) return;
            var entry = hangars[index];
            entry.Enabled = enabled;
            hangars[index] = entry;
            Revision++;
        }

        /// <summary>
        /// Removes a hangar and its drones (dismantling): every non-empty buffer becomes a salvage capsule at the drone.
        /// False (the rest stays) if a capsule could not be dropped; no material is ever lost.
        /// </summary>
        public bool TryRemoveHangar(int id, SalvageCapsules capsules)
        {
            for (int i = drones.Count - 1; i >= 0; i--)
            {
                var drone = drones[i];
                if (drone.Hangar != id) continue;
                drone.EndMission();
                if (drone.Buffer.Amount > 0 && (capsules == null || capsules.Drop(drone.Position, drone.Buffer) < 0)) return false;
                drones.RemoveAt(i);
                Revision++;
            }
            int index = HangarIndex(id);
            if (index >= 0) hangars.RemoveAt(index);
            Revision++;
            return true;
        }

        /// <summary>Planet-local point the fleet parks around when a hangar has no support (above the elevator).</summary>
        public void SetParkPoint(Vector3 point) => park = point;

        /// <summary>Park position of drone <paramref name="index"/>: a ring around the park point in its tangent plane.</summary>
        public Vector3 ParkPoint(int index)
        {
            Vector3 up = DroneFlight.Up(park);
            Vector3 t1 = Vector3.ProjectOnPlane(Mathf.Abs(up.x) < .9f ? Vector3.right : Vector3.forward, up).normalized;
            Vector3 t2 = Vector3.Cross(up, t1);
            float angle = index * (Mathf.PI * 2f / 12f);
            return park + (t1 * Mathf.Cos(angle) + t2 * Mathf.Sin(angle)) * DroneSettings.ParkRing;
        }

        // ------------------------------------------------------------------ tick

        /// <summary>One fleet step: lock upkeep, uplink transfers (0.25-s ticks) and every drone's state machine.</summary>
        public void Tick(float dt, DroneContext ctx)
        {
            if (!(dt > 0) || ctx == null) return;
            if (ctx.Islands != null && ctx.Islands.Generation != lockGeneration)
            {
                lockGeneration = ctx.Islands.Generation;
                PruneLocks(ctx);
            }
            if (!Stopped && ctx.Freight != null)
            {
                int ticks = clock.Ticks(dt);
                for (int t = 0; t < ticks; t++)
                    for (int i = 0; i < drones.Count; i++)
                    {
                        var drone = drones[i];
                        if (drone.Buffer.Amount == 0)
                        {
                            drone.LastTransfer = 0;
                            continue;
                        }
                        drone.LastTransfer = PackUplink.Step(drone.Buffer, ctx.Freight, DroneSettings.TransferPerTick(drone.Level), scratch).Moved;
                    }
            }
            for (int i = 0; i < drones.Count; i++)
            {
                var drone = drones[i];
                int h = HangarIndex(drone.Hangar);
                bool known = h >= 0;
                var hangar = known ? hangars[h] : default;
                bool grounded = !known || !hangar.Supported;
                bool off = Stopped || (known && !hangar.Enabled);
                drone.Tick(this, ctx, known ? hangar.Home : park, ParkPoint(i), grounded, off, dt);
            }
        }

        /// <summary>
        /// Finale (F1): no new targets, running cuts end now (every removed cell is booked already), transfers stop and the
        /// drones fly home; their buffers stay for the one settlement (<see cref="ExcavationScheduler.DeliverAll"/> per buffer).
        /// </summary>
        public void StopAll()
        {
            if (Stopped) return;
            Stopped = true;
            for (int i = 0; i < drones.Count; i++)
                if (drones[i].Job != null && drones[i].Job.Running) drones[i].Job.Cancel();
            Revision++;
        }

        /// <summary>Lifts <see cref="StopAll"/> (developer tools and tests).</summary>
        public void Resume()
        {
            if (!Stopped) return;
            Stopped = false;
            Revision++;
        }

        // ------------------------------------------------------------------ targets

        /// <summary>Drones currently bound to a target.</summary>
        public int ReservedCount(DroneTargetKind kind, int id)
        {
            int count = 0;
            for (int i = 0; i < drones.Count; i++)
                if (drones[i].TargetKind == kind && drones[i].TargetId == id) count++;
            return count;
        }

        /// <summary>
        /// Nearest free target for a drone: a released island or a salvage capsule within the hangar's search radius, with
        /// a free reservation slot (one per started 500 m³), not locked and not vetoed.
        /// </summary>
        internal bool TryAssign(DroneBrain drone, DroneContext ctx, Vector3 hangarHome, out DroneTargetKind kind, out int id,
            out Vector3Int cell, out Vector3 hover)
        {
            kind = DroneTargetKind.None;
            id = 0;
            cell = default;
            hover = default;
            if (Stopped) return false;
            int level = drone.Level;
            float radius = DroneSettings.SearchRadius(level);
            bool limited = !float.IsInfinity(radius);
            float reach = limited ? radius * radius : float.PositiveInfinity;
            float best = float.PositiveInfinity;
            var islands = ctx.Islands;
            if (islands != null)
            {
                var list = islands.Released;
                for (int i = 0; i < list.Count; i++)
                {
                    var info = list[i];
                    if (limited && (info.Centroid - hangarHome).sqrMagnitude > reach) continue;
                    float distance = (info.Centroid - drone.Position).sqrMagnitude;
                    if (distance >= best) continue;
                    if (ReservedCount(DroneTargetKind.Island, info.Id) >= DroneSettings.Slots(info.Cells)) continue;
                    if (IsLocked(DroneTargetKind.Island, info.Id, ctx.Now, level)) continue;
                    if (ctx.Veto != null && ctx.Veto.Blocked(info)) continue;
                    best = distance;
                    kind = DroneTargetKind.Island;
                    id = info.Id;
                    cell = info.Start;
                    hover = DroneBrain.HoverOver(info);
                }
            }
            var capsules = ctx.Capsules;
            if (capsules != null)
                for (int i = 0; i < capsules.Count; i++)
                {
                    Vector3 position = capsules.Position(i);
                    if (limited && (position - hangarHome).sqrMagnitude > reach) continue;
                    float distance = (position - drone.Position).sqrMagnitude;
                    if (distance >= best) continue;
                    int capsule = capsules.Id(i);
                    long cubicMetres = (capsules.Amount(i) + HarvestInventory.CubicMetre - 1) / HarvestInventory.CubicMetre;
                    if (ReservedCount(DroneTargetKind.Capsule, capsule) >= DroneSettings.Slots(cubicMetres)) continue;
                    if (IsLocked(DroneTargetKind.Capsule, capsule, ctx.Now, level)) continue;
                    best = distance;
                    kind = DroneTargetKind.Capsule;
                    id = capsule;
                    cell = Vector3Int.FloorToInt(position);
                    hover = position + DroneFlight.Up(position) * DroneSettings.HoverHeight;
                }
            return kind != DroneTargetKind.None;
        }

        // ------------------------------------------------------------------ locks

        /// <summary>True if the target is not assigned now (unreachable wait running, too hard for the level, foreign rest).</summary>
        public bool IsLocked(DroneTargetKind kind, int id, float now, int level)
        {
            int index = LockIndex(kind, id);
            if (index < 0) return false;
            var entry = locks[index];
            switch (entry.Reason)
            {
                case DroneLockReason.Unreachable: return now < entry.Until;
                case DroneLockReason.TooHard: return level <= entry.Level;
                case DroneLockReason.Foreign: return true;
                default: return false;
            }
        }

        /// <summary>Seconds an unreachable target still waits (0 if none).</summary>
        public float LockRemaining(DroneTargetKind kind, int id, float now)
        {
            int index = LockIndex(kind, id);
            if (index < 0 || locks[index].Reason != DroneLockReason.Unreachable) return 0;
            return Mathf.Max(0, locks[index].Until - now);
        }

        /// <summary>The lock of a target (false if none).</summary>
        public bool TryGetLock(DroneTargetKind kind, int id, out DroneLock entry)
        {
            int index = LockIndex(kind, id);
            entry = index >= 0 ? locks[index] : default;
            return index >= 0;
        }

        internal void LockUnreachable(DroneBrain drone, float now)
        {
            if (drone.TargetKind == DroneTargetKind.None) return;
            int index = LockIndex(drone.TargetKind, drone.TargetId);
            int failures = index >= 0 && locks[index].Reason == DroneLockReason.Unreachable ? locks[index].Failures + 1 : 1;
            SetLock(index, new DroneLock
            {
                Kind = drone.TargetKind, Id = drone.TargetId, Cell = drone.TargetCell, Reason = DroneLockReason.Unreachable,
                Until = now + DroneSettings.UnreachableWait(failures), Failures = failures
            });
        }

        internal void LockTooHard(DroneBrain drone, int hardness)
        {
            if (drone.TargetKind == DroneTargetKind.None) return;
            int index = LockIndex(drone.TargetKind, drone.TargetId);
            SetLock(index, new DroneLock
            {
                Kind = drone.TargetKind, Id = drone.TargetId, Cell = drone.TargetCell, Reason = DroneLockReason.TooHard,
                Hardness = hardness, Level = drone.Level
            });
        }

        internal void LockForeign(DroneBrain drone)
        {
            if (drone.TargetKind == DroneTargetKind.None) return;
            int index = LockIndex(drone.TargetKind, drone.TargetId);
            SetLock(index, new DroneLock
            {
                Kind = drone.TargetKind, Id = drone.TargetId, Cell = drone.TargetCell, Reason = DroneLockReason.Foreign
            });
        }

        private void SetLock(int index, DroneLock entry)
        {
            if (index >= 0) locks[index] = entry;
            else
            {
                if (locks.Count >= MaxLocks) locks.RemoveAt(0);
                locks.Add(entry);
            }
            Revision++;
        }

        private int LockIndex(DroneTargetKind kind, int id)
        {
            if (id == 0) return -1;
            for (int i = 0; i < locks.Count; i++)
                if (locks[i].Kind == kind && locks[i].Id == id) return i;
            return -1;
        }

        /// <summary>
        /// After every index pass: island locks follow their island (by id, else by cell: halved or rebuilt index), locks of
        /// vanished islands and capsules are dropped. Locks restored from a save find their island within two passes.
        /// </summary>
        private void PruneLocks(DroneContext ctx)
        {
            var islands = ctx.Islands;
            if (lockResolveUntil < 0 && islands != null) lockResolveUntil = islands.Generation + IslandIndex.ConfirmPasses;
            bool changed = false;
            for (int i = locks.Count - 1; i >= 0; i--)
            {
                var entry = locks[i];
                if (entry.Kind == DroneTargetKind.Capsule)
                {
                    if (ctx.Capsules != null && ctx.Capsules.IndexOf(entry.Id) < 0)
                    {
                        locks.RemoveAt(i);
                        changed = true;
                    }
                    continue;
                }
                if (islands == null) continue;
                if (entry.Id != 0 && islands.TryGet(entry.Id, out var info))
                {
                    entry.Cell = info.Start;
                    locks[i] = entry;
                    continue;
                }
                if (islands.TryFindNear(entry.Cell, out int id) && islands.TryGet(id, out info) && LockIndex(entry.Kind, id) < 0)
                {
                    entry.Id = id;
                    entry.Cell = info.Start;
                    locks[i] = entry;
                    changed = true;
                    continue;
                }
                if (entry.Id == 0 && islands.Generation < lockResolveUntil) continue;
                locks.RemoveAt(i);
                changed = true;
            }
            if (changed) Revision++;
        }

        // ------------------------------------------------------------------ balance, save, network

        /// <summary>Material in all drone buffers (live balance line).</summary>
        public long Holding(MaterialId material)
        {
            long total = 0;
            for (int i = 0; i < drones.Count; i++) total += drones[i].Buffer.AmountOf(material);
            return total;
        }

        /// <summary>Snapshot for the save and the join packet; <paramref name="now"/> turns lock times into remaining seconds.</summary>
        public DroneFleetSnapshot Capture(float now)
        {
            var state = new DroneFleetSnapshot
            {
                stopped = Stopped, drones = new DroneSnapshot[drones.Count], locks = new DroneLockSnapshot[locks.Count]
            };
            for (int i = 0; i < drones.Count; i++) state.drones[i] = drones[i].Capture();
            for (int i = 0; i < locks.Count; i++)
            {
                var entry = locks[i];
                state.locks[i] = new DroneLockSnapshot
                {
                    target = (int)entry.Kind, id = entry.Kind == DroneTargetKind.Capsule ? entry.Id : 0, cell = entry.Cell,
                    reason = (int)entry.Reason,
                    remaining = entry.Reason == DroneLockReason.Unreachable ? Mathf.Max(0, entry.Until - now) : 0,
                    failures = entry.Failures, hardness = entry.Hardness, level = entry.Level
                };
            }
            return state;
        }

        /// <summary>
        /// Replaces the drones and locks with a validated snapshot (<see cref="Validate"/>); registered hangars stay. Running
        /// cuts are not saved: a drone in "Mining" finds its island again through its target cell once the rebuilt index
        /// has published it, then starts a new cut. <paramref name="now"/> is the current game time.
        /// </summary>
        public void Restore(DroneFleetSnapshot state, float now)
        {
            for (int i = 0; i < drones.Count; i++) drones[i].EndMission();
            drones.Clear();
            locks.Clear();
            clock.Reset();
            Stopped = state != null && state.stopped;
            lockGeneration = -1;
            lockResolveUntil = -1;
            if (state?.drones != null)
                foreach (var saved in state.drones)
                {
                    if (saved == null) continue;
                    int h = HangarIndex(saved.hangar);
                    int level = h >= 0 ? hangars[h].Level : DroneSettings.MaxLevel;
                    long total = 0;
                    if (saved.content != null)
                        for (int m = 1; m < saved.content.Length; m++) total += Math.Max(0, saved.content[m]);
                    var drone = new DroneBrain(saved.hangar, saved.slot, level, saved.position, total);
                    drone.Restore(saved);
                    drones.Add(drone);
                }
            if (state?.locks != null)
                foreach (var saved in state.locks)
                {
                    if (saved == null || locks.Count >= MaxLocks) continue;
                    var kind = (DroneTargetKind)saved.target;
                    locks.Add(new DroneLock
                    {
                        Kind = kind, Id = kind == DroneTargetKind.Capsule ? saved.id : 0, Cell = saved.cell,
                        Reason = (DroneLockReason)saved.reason, Until = now + Math.Max(0, saved.remaining),
                        Failures = saved.failures, Hardness = saved.hardness, Level = saved.level
                    });
                }
            Revision++;
        }

        /// <summary>
        /// Save and network validation: at most two hangars with at most six drones each, unique positive hangar ids and
        /// slots, known states, targets and reasons, finite positions within four planet radii, content arrays of the slot
        /// count without negative amounts, only freight-program materials (null program: any resource) and at most the
        /// largest buffer. Null is valid.
        /// </summary>
        public static bool Validate(DroneFleetSnapshot state, float planetRadius, FreightProgram program, out string error)
        {
            error = null;
            if (state == null) return true;
            float reach = Math.Max(1, planetRadius) * 4;
            var list = state.drones;
            if (list != null)
            {
                if (list.Length > HangarTiers.MaxHangars * DroneSettings.MaxDronesPerHangar)
                {
                    error = $"too many drones ({list.Length})";
                    return false;
                }
                int firstHangar = 0, secondHangar = 0;
                for (int i = 0; i < list.Length; i++)
                {
                    var d = list[i];
                    if (d == null) { error = $"drone {i} is missing"; return false; }
                    if (d.hangar <= 0) { error = $"drone {i} has the invalid hangar {d.hangar}"; return false; }
                    if (d.hangar != firstHangar && d.hangar != secondHangar)
                    {
                        if (firstHangar == 0) firstHangar = d.hangar;
                        else if (secondHangar == 0) secondHangar = d.hangar;
                        else { error = "drones of more than two hangars"; return false; }
                    }
                    if (d.slot < 0 || d.slot >= DroneSettings.MaxDronesPerHangar) { error = $"drone {i} has the invalid slot {d.slot}"; return false; }
                    for (int j = 0; j < i; j++)
                        if (list[j] != null && list[j].hangar == d.hangar && list[j].slot == d.slot)
                        { error = $"drone slot {d.hangar}/{d.slot} is duplicated"; return false; }
                    if (d.state < 0 || d.state > (int)DroneState.Idle) { error = $"drone {i} has the unknown state {d.state}"; return false; }
                    if (d.target < 0 || d.target > (int)DroneTargetKind.Capsule) { error = $"drone {i} has the unknown target {d.target}"; return false; }
                    if (d.leg < 0 || d.leg > 2) { error = $"drone {i} has the invalid leg {d.leg}"; return false; }
                    if (d.capsule < 0) { error = $"drone {i} has an invalid capsule id"; return false; }
                    if (!Near(d.position, reach) || !Near(d.hover, reach) || !Near(d.approach, reach) || !Near(d.home, reach) ||
                        !Finite(d.cruise) || d.cruise < 0 || d.cruise > reach)
                    { error = $"drone {i} has invalid positions"; return false; }
                    if (!ValidContent(d.content, program)) { error = $"drone {i} has an invalid buffer"; return false; }
                }
            }
            var saved = state.locks;
            if (saved != null)
            {
                if (saved.Length > MaxLocks) { error = $"too many drone locks ({saved.Length})"; return false; }
                for (int i = 0; i < saved.Length; i++)
                {
                    var l = saved[i];
                    if (l == null) { error = $"drone lock {i} is missing"; return false; }
                    if (l.target < (int)DroneTargetKind.Island || l.target > (int)DroneTargetKind.Capsule ||
                        l.reason < (int)DroneLockReason.Unreachable || l.reason > (int)DroneLockReason.Foreign ||
                        l.id < 0 || !Finite(l.remaining) || l.remaining < 0 || l.remaining > DroneSettings.UnreachableMaxSeconds ||
                        l.failures < 0 || l.failures > 64 || l.hardness < 0 || l.hardness > 16 ||
                        l.level < 0 || l.level > DroneSettings.MaxLevel)
                    { error = $"drone lock {i} is invalid"; return false; }
                }
            }
            return true;
        }

        private static bool ValidContent(long[] content, FreightProgram program)
        {
            // JsonUtility turns a null array into an empty one: both mean an empty buffer.
            if (content == null || content.Length == 0) return true;
            if (content.Length != HarvestInventory.MaterialSlots || content[0] != 0) return false;
            long total = 0, limit = DroneSettings.MaxBufferCapacity;
            for (int m = 1; m < content.Length; m++)
            {
                long amount = content[m];
                bool allowed = program != null ? program.Contains((MaterialId)m) : HarvestInventory.IsResource((MaterialId)m);
                if (amount < 0 || (amount > 0 && !allowed) || amount > limit - total) return false;
                total += amount;
            }
            return true;
        }

        /// <summary>Material in the drone buffers of a snapshot (material balance).</summary>
        public static long Holding(DroneFleetSnapshot state, MaterialId material)
        {
            if (state?.drones == null || (int)material <= 0) return 0;
            long total = 0;
            foreach (var drone in state.drones)
                if (drone?.content != null && (int)material < drone.content.Length)
                    total += drone.content[(int)material];
            return total;
        }

        /// <summary>Fills <paramref name="into"/> (cleared first) with the compact guest view of every drone.</summary>
        public void CaptureViews(List<DroneView> into)
        {
            if (into == null) return;
            into.Clear();
            for (int i = 0; i < drones.Count; i++) into.Add(drones[i].View());
        }

        private int HangarIndex(int id)
        {
            for (int i = 0; i < hangars.Count; i++) if (hangars[i].Id == id) return i;
            return -1;
        }

        private int DroneIndex(int hangar, int slot)
        {
            for (int i = 0; i < drones.Count; i++) if (drones[i].Hangar == hangar && drones[i].Slot == slot) return i;
            return -1;
        }

        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        private static bool Near(Vector3 v, float reach) =>
            Finite(v.x) && Finite(v.y) && Finite(v.z) && v.sqrMagnitude <= reach * reach;
    }
}
