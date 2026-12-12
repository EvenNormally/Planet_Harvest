using System;
using System.IO;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Machines
{
    /// <summary>
    /// A placed mining robot of any catalog type (pure logic, no Unity objects; ENTSCHEIDUNGEN.md #202). It clears its zone
    /// from the top down, shell by shell around the planet centre and piece by piece within a shell, until the chosen depth,
    /// a closed shell of too hard rock or the core shell. Where the zone grid turns 2 × 2 fields into one, the last robot of
    /// the column continues in the wider zone below. Digging runs as <see cref="ZoneJob"/>s under the shared
    /// <see cref="ExcavationScheduler"/> budget and books every removed cell once into the hopper; a full hopper stops the
    /// robot until enough was unloaded, then the same piece goes on.
    /// </summary>
    public sealed class MiningRobot
    {
        /// <summary>Most pieces without any rock passed in one tick (a few chunk lookups each).</summary>
        private const int SkipPerTick = 128;

        private readonly Predicate<Vector3Int> protectedCell, blocked;
        private readonly Action<ZoneJob> ended;
        private readonly VoxelData terrain;
        private readonly StrataMap strata;
        private CellGate gate;
        private int hardness;
        private float carry;
        private bool shellCut, shellOpen, shellRefused;
        private RobotZone zone;

        public RobotSpec Spec { get; }
        public ZoneGrid Grid { get; }
        public HarvestInventory Hopper { get; }
        /// <summary>Stable id within the fleet (&gt; 0 once placed; never reused while the robot exists, #237).</summary>
        public int Id { get; set; }
        /// <summary>Planet-local foot of the robot's box; zero while none is set (the fleet puts it at the zone edge).</summary>
        public Vector3 Box { get; set; }
        /// <summary>The zone being worked; no zone while the robot is not placed.</summary>
        public RobotZone Zone => zone;
        public bool Placed => zone.Valid;
        /// <summary>Lowest radius the robot digs to (m); 0 = down to the core shell.</summary>
        public int Floor { get; private set; }
        /// <summary>Radius of the ceiling above the stand (m): a robot set under rock digs from there; 0 = open sky.</summary>
        public int Roof { get; private set; }
        /// <summary>Shell and piece being worked (<see cref="RobotSpec.Plan"/>).</summary>
        public int Shell { get; private set; }
        public int Piece { get; private set; }
        /// <summary>Planet-local place the player put the robot on, and the direction it faced then.</summary>
        public Vector3 Stand { get; private set; }
        public Vector3 Facing { get; private set; }
        public RobotState State { get; private set; }
        /// <summary>Why the order ended; None while it runs.</summary>
        public RobotEnd End { get; private set; }
        public int Revision { get; private set; }
        /// <summary>Pieces removed since the robot exists here (animation, dust).</summary>
        public int Strokes { get; private set; }
        /// <summary>The running job, or null while the robot does not dig.</summary>
        public ZoneJob Job { get; private set; }
        /// <summary>Cells left standing as too hard since the order began, and their hardest class.</summary>
        public int RefusedCells { get; private set; }
        public int HardestRefused { get; private set; }
        /// <summary>First held material no taker in reach accepts (<see cref="NoteTakers"/>); not saved.</summary>
        public MaterialId Untaken { get; private set; }
        public bool NoTaker => Untaken != MaterialId.None;
        /// <summary>Material filter (<see cref="MaterialFilter"/>; only types with a filter, otherwise always 0).</summary>
        public int Filter { get; private set; }
        /// <summary>Display status (HUD, light).</summary>
        public RobotStatus Status => RobotHopper.StatusOf(State, End, NoTaker, RefusedCells > 0);
        /// <summary>The robot holds a reservation: placed and its order not ended.</summary>
        public bool Reserves => Placed && State != RobotState.Finished;
        /// <summary>
        /// Asked when the column continues in the wider zone below, and again while others hold it: whether this robot may go
        /// on there (<see cref="ZoneLedger.MayDescend"/>). Null lets it go on.
        /// </summary>
        public Func<MiningRobot, RobotZone, bool> MayDescend { get; set; }
        /// <summary>Free room a full robot waits for before it digs again (no stop-and-go for single cubic metres).</summary>
        public long ResumeFree => Math.Min(Hopper.Capacity, Spec.ResumeCubicMetres * HarvestInventory.CubicMetre);

        /// <param name="terrain">Voxel data of the planet; only read, except through the jobs.</param>
        /// <param name="strata">Layers of the planet; null cuts every layer (tests, planets without strata).</param>
        /// <param name="protectedCell">Cells that always stay (elevator anchor, teleport pad); null = none.</param>
        public MiningRobot(RobotSpec spec, ZoneGrid grid, VoxelData terrain, StrataMap strata = null,
            Predicate<Vector3Int> protectedCell = null)
        {
            Spec = spec ?? throw new ArgumentNullException(nameof(spec));
            Grid = grid ?? throw new ArgumentNullException(nameof(grid));
            this.terrain = terrain ?? throw new ArgumentNullException(nameof(terrain));
            this.strata = strata;
            this.protectedCell = protectedCell;
            Hopper = new HarvestInventory(spec.HopperCapacity);
            blocked = Blocked;
            ended = OnEnded;
            hardness = spec.Hardness;
            gate = new CellGate(strata, new Clearance(hardness), blocked);
        }

        /// <summary>
        /// Highest hardness class cut (<see cref="RobotSpec.HardnessAt"/>). A running job keeps the class it started with.
        /// </summary>
        public int Hardness
        {
            get => hardness;
            set
            {
                value = Mathf.Clamp(value, 0, RobotHopper.MaxHardness);
                if (value == hardness) return;
                hardness = value;
                gate = new CellGate(strata, new Clearance(hardness), blocked);
            }
        }

        /// <summary>Protected and filtered cells are never removed.</summary>
        public bool Blocked(Vector3Int cell) => (protectedCell != null && protectedCell(cell)) ||
            (Filter != MaterialFilter.All && !MaterialFilter.Allows(Filter, terrain.MaterialAt(cell)));

        /// <summary>Lowest shell of the order.</summary>
        public int LastShell => Spec.Plan.ShellAbove(Mathf.Max(Floor, Grid.CoreRadius));

        /// <summary>The robot still has to dig this cell: it lies in its zone between the current shell and the floor.</summary>
        public bool Claims(Vector3Int cell)
        {
            if (!Reserves || !Grid.Contains(in zone, cell)) return false;
            float radius = (cell + new Vector3(.5f, .5f, .5f)).magnitude;
            return radius < Spec.Plan.Top(Shell) && radius >= Floor;
        }

        /// <summary>The part of the zone the robot still has to dig comes within <paramref name="radius"/> of a planet-local point.</summary>
        public bool ClaimsNear(Vector3 centre, float radius)
        {
            float height = centre.magnitude;
            return Reserves && height - radius < Spec.Plan.Top(Shell) && height + radius > Mathf.Max(Floor, Grid.Bottom(zone.Band)) &&
                Grid.Distance(in zone, centre) < radius;
        }

        /// <summary>Share of the chosen depth already cleared, measured from the placed stand (0 … 1).</summary>
        public float Progress
        {
            get
            {
                if (!Placed) return 0;
                if (State == RobotState.Finished && End != RobotEnd.Recalled) return 1;
                int first = Math.Max(Spec.Plan.ShellAt(Stand.magnitude), LastShell);
                float done = first - Shell + (float)Piece / Spec.Plan.Pieces(in zone);
                return Mathf.Clamp01(done / (first - LastShell + 1));
            }
        }

        /// <summary>Catalog depth of the order (m below the stand, <see cref="RobotSpec.Unlimited"/> = core shell).</summary>
        public int ChosenDepth
        {
            get
            {
                if (Floor <= 0) return RobotSpec.Unlimited;
                int best = Spec.DefaultDepth;
                float wanted = Stand.magnitude - Floor, off = float.MaxValue;
                for (int i = 0; i < Spec.Depths.Count; i++)
                {
                    float distance = Mathf.Abs(Spec.Depths[i] - wanted);
                    if (Spec.Depths[i] == RobotSpec.Unlimited || distance >= off) continue;
                    off = distance;
                    best = Spec.Depths[i];
                }
                return best;
            }
        }

        /// <summary>Metres between the placed stand and the shell being worked.</summary>
        public float Depth => Placed ? Mathf.Max(0, Stand.magnitude - Spec.Plan.Bottom(Shell)) : 0;

        /// <summary>Piece being worked right now (the running job is ahead of <see cref="Piece"/>).</summary>
        public int CurrentPiece => Job != null ? Math.Min(Job.Piece, Spec.Plan.Pieces(in zone) - 1) : Piece;

        // ------------------------------------------------------------------ orders

        /// <summary>
        /// Places the robot (or moves it with its load) and starts the order at once. <paramref name="depth"/> is measured
        /// from the stand (m, 0 = down to the core shell). The order begins at the highest rock of the zone, under a ceiling
        /// (<paramref name="roof"/>, radius in m, 0 = open sky) at the ceiling.
        /// </summary>
        public void Place(in RobotZone target, int depth, Vector3 stand, Vector3 facing, int filter = MaterialFilter.All, int roof = 0)
        {
            if (!Grid.IsValid(in target)) throw new ArgumentException("The zone does not belong to this grid.", nameof(target));
            if (!Spec.IsValidFilter(filter)) throw new ArgumentOutOfRangeException(nameof(filter));
            Stand = stand;
            Facing = facing;
            Roof = Math.Max(0, roof);
            Begin(in target, Spec.FloorFor(stand.magnitude, depth), filter);
        }

        /// <summary>
        /// New zone, depth and filter for a placed robot, at any time. The same zone and filter go on where the robot is (a
        /// finished robot works again towards the new depth); otherwise, and after too hard rock was left standing, the
        /// order starts again at the top of the zone. A stopped robot stays stopped. False if it is not placed or a value is invalid.
        /// </summary>
        public bool Configure(in RobotZone target, int depth, int filter)
        {
            if (!Placed || !Grid.IsValid(in target) || !Spec.IsValidFilter(filter)) return false;
            int floor = Spec.FloorFor(Stand.magnitude, depth);
            bool stopped = State == RobotState.Stopped;
            if (target == zone && filter == Filter && RefusedCells == 0)
            {
                CancelJob();
                Floor = floor;
                if (State == RobotState.Finished) State = RobotState.Working;
                End = RobotEnd.None;
                // The shell may have been closed for a softer class or a nearer floor; it is judged again.
                shellOpen = true;
                Revision++;
            }
            else Begin(in target, floor, filter);
            if (stopped) State = RobotState.Stopped;
            return true;
        }

        private void Begin(in RobotZone target, int floor, int filter)
        {
            CancelJob();
            zone = target;
            Floor = floor;
            Filter = filter;
            // From the highest rock the planet can hold (or the ceiling); shells of air are passed within a few ticks.
            float highest = (terrain.ChunkKeyMax.x + 1) * terrain.CellsPerChunk;
            if (Roof > 0) highest = Mathf.Max(Mathf.Min(highest, Roof), Grid.Bottom(zone.Band) + 1);
            EnterShell(Spec.Plan.ShellBelow(Mathf.Min(Grid.Top(zone.Band), highest)));
            State = RobotState.Working;
            End = RobotEnd.None;
            RefusedCells = HardestRefused = 0;
            Untaken = MaterialId.None;
            carry = 0;
            Revision++;
        }

        private void EnterShell(int shell)
        {
            Shell = shell;
            Piece = 0;
            shellCut = shellOpen = shellRefused = false;
        }

        /// <summary>Ends the order; the robot keeps its place and load and can be moved or configured. False if it already ended.</summary>
        public bool Recall()
        {
            if (!Placed || State == RobotState.Finished) return false;
            CancelJob();
            Finish(RobotEnd.Recalled);
            return true;
        }

        private void Finish(RobotEnd end)
        {
            State = RobotState.Finished;
            End = end;
            Revision++;
        }

        public void Toggle()
        {
            if (!Placed || State == RobotState.Finished) return;
            if (State == RobotState.Stopped) State = RobotState.Working;
            else
            {
                State = RobotState.Stopped;
                CancelJob();
            }
            Revision++;
        }

        /// <summary>Removes the robot. Only allowed with an empty hopper so no material is lost.</summary>
        public bool TryRemove()
        {
            if (!Placed || Hopper.Amount != 0) return false;
            Clear();
            return true;
        }

        /// <summary>
        /// Removes the robot with its load: the whole hopper first moves into <paramref name="catcher"/>. Nothing changes
        /// when the catcher cannot take everything. Jobs book on the same thread, so nothing arrives between the two steps.
        /// </summary>
        public bool TryRemove(HarvestInventory catcher) => Placed && RobotHopper.TryEmptyInto(Hopper, catcher) && TryRemove();

        private void Clear()
        {
            CancelJob();
            zone = default;
            Id = 0;
            Box = Vector3.zero;
            State = RobotState.Stopped;
            End = RobotEnd.None;
            Filter = MaterialFilter.All;
            RefusedCells = HardestRefused = 0;
            Untaken = MaterialId.None;
            Revision++;
        }

        /// <summary>
        /// Result of the taker check (scene side, host and guest): the first held material without a taker in reach, or
        /// <see cref="MaterialId.None"/>. An empty hopper never reports a missing taker.
        /// </summary>
        public void NoteTakers(MaterialId untaken)
        {
            if (Hopper.Amount == 0) untaken = MaterialId.None;
            if (untaken == Untaken) return;
            Untaken = untaken;
            Revision++;
        }

        // ------------------------------------------------------------------ digging (host)

        /// <summary>
        /// Host tick: resumes after unloading and hands the next row of pieces to the scheduler when no job runs.
        /// <paramref name="enqueue"/> false (queue full) retries on the next tick.
        /// </summary>
        public void Advance(Func<IExcavation, bool> enqueue)
        {
            if (!Placed || enqueue == null) return;
            if (State == RobotState.Full && Hopper.Free >= ResumeFree) { State = RobotState.Working; Revision++; }
            if (State != RobotState.Working || Job != null) return;
            if (Hopper.Free < HarvestInventory.CubicMetre) { State = RobotState.Full; Revision++; return; }
            var plan = Spec.Plan;
            for (int passed = 0; passed < SkipPerTick; passed++)
            {
                if (Piece >= plan.Pieces(in zone))
                {
                    if (!NextShell()) return;
                    continue;
                }
                if (!MayHoldRock(plan.Piece(Grid, in zone, Shell, Piece)))
                {
                    shellOpen = true;
                    Piece++;
                    continue;
                }
                var job = new ZoneJob(Grid, in zone, in plan, Shell, Piece, Hopper, in gate, Spec.SecondsPerCubicMetre, carry);
                job.Ended += ended;
                Job = job;
                if (!enqueue(job) && Job == job)
                {
                    job.Ended -= ended;
                    Job = null;
                }
                return;
            }
        }

        /// <summary>Floors are whole metres, band borders are computed: a difference below this is rounding (m).</summary>
        private const float BorderTolerance = .01f;

        /// <summary>The running order leads down into a depth band (not stopped, not finished, not ending above it).</summary>
        public bool DigsInto(int band) =>
            Reserves && State != RobotState.Stopped && (Floor <= 0 || Floor < Grid.Top(band) - BorderTolerance);

        /// <summary>
        /// Host: a robot that left the wider zone below to others (<see cref="RobotEnd.Shared"/>) goes on there once nobody
        /// else does. The caller reserves the new zone at once. False if nothing changed.
        /// </summary>
        public bool ContinueBelow()
        {
            if (!Placed || State != RobotState.Finished || End != RobotEnd.Shared || zone.Band == 0) return false;
            var below = Grid.Below(in zone);
            if (MayDescend != null && !MayDescend(this, below)) return false;
            State = RobotState.Working;
            End = RobotEnd.None;
            Descend(in below);
            return true;
        }

        private void Descend(in RobotZone below)
        {
            float border = Grid.Bottom(zone.Band);
            zone = below;
            EnterShell(Spec.Plan.ShellBelow(border));
            Revision++;
        }

        /// <summary>Goes on to the shell below, or into the zone below the band; false when the order ended here.</summary>
        private bool NextShell()
        {
            // Rock gets harder with depth: a closed shell without anything to cut ends the order. With air in the shell
            // there can still be softer ground below it (slopes, caves).
            if (shellRefused && !shellCut && !shellOpen) { Finish(RobotEnd.TooHard); return false; }
            float bottom = Spec.Plan.Bottom(Shell), border = Grid.Bottom(zone.Band);
            // A thick shell may reach over the border of the band: its lower part belongs to the zone below.
            if (Floor > 0 && Mathf.Max(bottom, border) <= Floor + BorderTolerance) { Finish(RobotEnd.Depth); return false; }
            if (bottom > border)
            {
                EnterShell(Shell - 1);
                Revision++;
                return true;
            }
            if (zone.Band == 0) { Finish(RobotEnd.Core); return false; }
            var below = Grid.Below(in zone);
            if (MayDescend != null && !MayDescend(this, below)) { Finish(RobotEnd.Shared); return false; }
            Descend(in below);
            return true;
        }

        /// <summary>False only if no chunk of the block holds solid rock (known without sampling).</summary>
        private bool MayHoldRock(in ZoneBlock block)
        {
            if (block.Empty) return false;
            int size = terrain.CellsPerChunk;
            Vector3Int low = VoxelData.ChunkOf(block.Min, size), high = VoxelData.ChunkOf(block.Max, size);
            for (int x = low.x; x <= high.x; x++)
            for (int y = low.y; y <= high.y; y++)
            for (int z = low.z; z <= high.z; z++)
            {
                var key = new Vector3Int(x, y, z);
                if (terrain.IsChunkKeyInRange(key) && terrain.KnownSolidCells(key) != 0) return true;
            }
            return false;
        }

        private void OnEnded(ZoneJob job)
        {
            job.Ended -= ended;
            if (job != Job) return;
            Job = null;
            Take(job);
            if (job.State == ExcavationState.Full && State == RobotState.Working) State = RobotState.Full;
            Revision++;
        }

        private void CancelJob()
        {
            var job = Job;
            Job = null;
            if (job == null) return;
            job.Ended -= ended;
            job.Cancel();
            Take(job);
        }

        /// <summary>Takes over what a job did: finished pieces, refused cells, working time left.</summary>
        private void Take(ZoneJob job)
        {
            Piece = job.Piece;
            Strokes += job.Strokes;
            carry = job.Carry;
            shellCut |= job.Mined > 0;
            shellOpen |= job.Open;
            shellRefused |= job.Refused > 0;
            RefusedCells = RefusedCells > int.MaxValue - job.Refused ? int.MaxValue : RefusedCells + job.Refused;
            HardestRefused = Math.Max(HardestRefused, Math.Min(job.HardestRefused, RobotHopper.MaxHardness));
        }

        // ------------------------------------------------------------------ save and network

        public RobotSnapshot Capture()
        {
            var state = new RobotSnapshot
            {
                kind = (int)Spec.Class, face = zone.Face, band = zone.Band, side = zone.Side, u = zone.U, v = zone.V, floor = Floor,
                shell = Shell, piece = CurrentPiece, state = State, end = End, stand = Stand, facing = Facing, roof = Roof, filter = Filter,
                refused = RefusedCells, hardest = HardestRefused, hopper = new long[HarvestInventory.MaterialSlots], id = Id, box = Box
            };
            for (int m = 0; m < state.hopper.Length; m++) state.hopper[m] = Hopper.AmountOf((MaterialId)m);
            return state;
        }

        /// <summary>Applies a validated snapshot (load, join, host updates on a guest); null removes the robot.</summary>
        public void Restore(RobotSnapshot state)
        {
            CancelJob();
            Hopper.Empty();
            if (state == null) { Clear(); return; }
            zone = state.Zone;
            Floor = state.floor;
            Shell = state.shell;
            Piece = state.piece;
            // Pieces cleared before the save look like air now, so the shell never counts as closed.
            shellCut = shellRefused = false;
            shellOpen = true;
            State = state.state;
            End = state.end;
            Stand = state.stand;
            Facing = state.facing;
            Roof = state.roof;
            Filter = Spec.Filter ? state.filter : MaterialFilter.All;
            RefusedCells = state.refused;
            HardestRefused = state.hardest;
            Id = state.id;
            Box = state.box;
            carry = 0;
            for (int m = 1; m < state.hopper.Length; m++)
                if (state.hopper[m] > 0) Hopper.TryAdd((MaterialId)m, state.hopper[m]);
            if (Hopper.Amount == 0) Untaken = MaterialId.None;
            Revision++;
        }

        /// <summary>
        /// Everything <see cref="Restore"/> relies on, checked before any state is applied: type, zone address, shell and
        /// piece inside the zone, place on the planet, filter and hopper within the type's limits.
        /// </summary>
        public static void Validate(RobotSnapshot state, RobotSpec spec, ZoneGrid grid)
        {
            if (spec == null) throw new ArgumentNullException(nameof(spec));
            if (grid == null) throw new ArgumentNullException(nameof(grid));
            if (state == null || state.kind != (int)spec.Class) throw new InvalidDataException("Ungültiger Roboter in der Flotte.");
            var zone = state.Zone;
            var plan = spec.Plan;
            if (!grid.IsValid(in zone) || !spec.IsValidSide(zone.Side)) throw new InvalidDataException("Ungültige Roboterzone.");
            if (state.piece < 0 || state.piece > plan.Pieces(in zone) || plan.Top(state.shell) <= grid.Bottom(zone.Band) ||
                plan.Bottom(state.shell) >= grid.Top(zone.Band) || state.floor < 0 || state.floor > 1000 ||
                state.roof < 0 || state.roof > 1000)
                throw new InvalidDataException("Ungültiger Arbeitsstand eines Roboters.");
            if ((uint)state.state > (uint)RobotState.Finished || (uint)state.end > (uint)RobotEnd.Shared ||
                (state.state == RobotState.Finished) != (state.end != RobotEnd.None) || state.refused < 0 || state.hardest < 0 ||
                state.hardest > RobotHopper.MaxHardness)
                throw new InvalidDataException("Ungültiger Roboterzustand.");
            if (!(state.stand.sqrMagnitude >= 1 && state.stand.sqrMagnitude <= 1000 * 1000) || !(state.facing.sqrMagnitude <= 1.01f))
                throw new InvalidDataException("Ungültige Roboterposition.");
            if (!spec.IsValidFilter(state.filter)) throw new InvalidDataException("Ungültiger Materialfilter.");
            if (state.id < 0 || state.id > RobotBox.MaxRobotId || !(state.box.sqrMagnitude <= 1000 * 1000) ||
                (state.box != Vector3.zero && state.box.sqrMagnitude < 1))
                throw new InvalidDataException("Ungültige Roboterkiste.");
            if (state.hopper == null || state.hopper.Length != HarvestInventory.MaterialSlots || state.hopper[0] != 0)
                throw new InvalidDataException("Ungültiger Robotertrichter.");
            long total = 0;
            foreach (long amount in state.hopper)
            {
                if (amount < 0 || amount > spec.HopperCapacity - total) throw new InvalidDataException("Ungültiger Robotertrichter.");
                total += amount;
            }
        }

        /// <summary>
        /// A fleet of one catalog type; null and empty are valid. At most the type's limit at depot stage 2: robots stay when
        /// the depot is removed later.
        /// </summary>
        public static void ValidateFleet(RobotSnapshot[] fleet, RobotSpec spec, ZoneGrid grid)
        {
            if (spec == null) throw new ArgumentNullException(nameof(spec));
            if (fleet == null) return;
            if (fleet.Length > spec.MaxLimit) throw new InvalidDataException("Zu viele Roboter dieses Typs.");
            foreach (var state in fleet) Validate(state, spec, grid);
            ValidateIds(fleet);
        }

        /// <summary>Robot ids of a fleet are unique (0 = older save, assigned on load).</summary>
        public static void ValidateIds(RobotSnapshot[] fleet)
        {
            if (fleet == null) return;
            for (int i = 0; i < fleet.Length; i++)
                for (int j = i + 1; j < fleet.Length; j++)
                    if (fleet[i].id > 0 && fleet[i].id == fleet[j].id) throw new InvalidDataException("Zwei Roboter mit derselben Kennung.");
        }

        /// <summary>No two active robots of the given fleets may work in the same zone.</summary>
        public static void ValidateZones(params RobotSnapshot[][] fleets)
        {
            var ledger = new ZoneLedger();
            foreach (var fleet in fleets)
            {
                if (fleet == null) continue;
                foreach (var state in fleet)
                    if (state.state != RobotState.Finished && !ledger.TryReserve(state, state.Zone))
                        throw new InvalidDataException("Zwei Roboter in derselben Zone.");
            }
        }

        /// <summary>Material held by all hoppers of a fleet (material balance).</summary>
        public static long Holding(RobotSnapshot[] fleet, MaterialId material)
        {
            if (fleet == null) return 0;
            long total = 0;
            foreach (var state in fleet)
                if (state?.hopper != null && (int)material < state.hopper.Length) total += state.hopper[(int)material];
            return total;
        }
    }
}
