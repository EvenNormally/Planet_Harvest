using System;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Player;
using PlanetHarvest.Voxel;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PlanetHarvest.Vehicles
{
    /// <summary>
    /// Drives a heavy mining vehicle (<see cref="VehicleSpec.Heavy"/>). Kinematic, no rigidbody: the pose is aligned
    /// to radial gravity (up = away from the planet centre) and follows the ground through a few voxel-data rays, which
    /// see freshly dug cells at once (colliders follow a few frames later), so the vehicle can drive in its own tunnel.
    /// Without ground below it falls along gravity. Each type steers and digs in its own way (<see cref="HeavyControl"/>,
    /// ENTSCHEIDUNGEN.md #254): the giant drill and the bucket wheel switch between drive and work mode (R), every type
    /// has its own dig patterns (T). Digging enqueues one job every <see cref="DigInterval"/> seconds (the bucket wheel
    /// every <see cref="BucketWheelSweep.JobInterval"/>, the crawler's pulse once per release) into the shared
    /// <see cref="ExcavationScheduler"/>; every removed cell is booked into the cargo hold, a full hold stops the digging.
    /// Every job passes the cell gate of the vehicle's stage (layer hardness, heart, protection); a job that could cut
    /// nothing is not queued and the rider hears "too hard". E near a beam hopper unloads the hold. The bucket wheel keeps
    /// a fixed working level (<see cref="StripBench"/>), set or confirmed when its work mode is set up, and slews its
    /// wheel (<see cref="BucketWheelSweep"/>). The host (or solo game) simulates; a guest rider sends its input
    /// (<c>vehicle_drive</c>, <c>vehicle_mode</c>) and its machine shows the replicated pose, mode and pattern. The local
    /// rider sits on the roof (or the model's seat anchor) with a third-person camera.
    /// </summary>
    public sealed class HeavyVehicleDriver : MonoBehaviour
    {
        public const float DigInterval = .25f;
        /// <summary>
        /// Tunnel borer pitch: degrees per second on Space / C and its limits. Without the head running and without the keys
        /// the nose follows the ground under the tracks (<see cref="SlopeLimit"/>: steepest slope it lies on).
        /// </summary>
        public const float PitchRate = 25, MinPitch = -45, MaxPitch = 40, SlopeLimit = 50;
        /// <summary>Tunnel borer, ramp profile (stage 1+): box width and height (m) and the pitch limit (± degrees).</summary>
        public const float RampWidth = 12, RampHeight = 6, RampPitch = 12;
        /// <summary>
        /// Crystal crawler only: depth of its field floor below the legs when it starts dissolving, how fast Space / C
        /// move that floor (m/s) and the deepest floor below the legs. The bucket-wheel excavator does not use these: it
        /// keeps the fixed working level of <see cref="StripBench"/>.
        /// </summary>
        public const float CrawlerFloorDepth = 2.5f, CrawlerFloorRate = 1.5f, CrawlerMaxFloorDepth = 10;
        /// <summary>Crystal crawler: step height of its legs.</summary>
        public const float CrawlerClimb = 3.5f;
        /// <summary>Bucket-wheel excavator: camera distance behind its camera anchor (m).</summary>
        public const float ExcavatorCamera = 24;
        /// <summary>
        /// Leviathan: radial rise and sink speed on Space / C (m/s), how far above the surface it may swim, the lowest
        /// distance from the centre, and the visual nose pitch while rising or sinking.
        /// </summary>
        public const float SwimRise = 6, SwimCeiling = 30, SwimFloor = 35, SwimPitch = 14;
        /// <summary>Leviathan maw rumble (finale feeling, ENTSCHEIDUNGEN.md #126): interval, reach from the body (m), peak (m).</summary>
        public const float RumbleInterval = .3f, RumbleReach = 90, RumblePeak = .1f;
        private float nextRumble;
        private const float Climb = 1.6f, Snap = .7f, Gravity = 9.81f, MaxFall = 14, LiftRate = 8;
        /// <summary>Borer on its bore line: how far below <see cref="Snap"/> the ground is still looked for (m), to let it down gently.</summary>
        private const float LineReach = 1;
        /// <summary>Steepest ground (rise per metre) the height follows at once instead of softly.</summary>
        private const float MaxLeadSlope = 1.2f;
        /// <summary>Excavator, pendulum: sideways input from which the hand takes the boom over.</summary>
        private const float PendulumHand = .25f;
        private const float RemoteTimeout = .6f, SendInterval = .1f, UnloadInterval = .25f, UnloadIdle = 3;

        /// <summary>Notice keys of the patterns ("pattern.Tube" …) and their short HUD names, built once (no string per frame).</summary>
        private static readonly string[] PatternNotices = BuildKeys("pattern."), PatternNames = BuildKeys("patternName.");

        private static string[] BuildKeys(string prefix)
        {
            var names = Enum.GetNames(typeof(DigPattern));
            var keys = new string[names.Length];
            for (int i = 0; i < names.Length; i++) keys[i] = prefix + names[i];
            return keys;
        }

        private VehicleBay bay;
        private VehicleKind kind;
        private VehicleSpec spec;
        private ControlProfile profile;
        private VoxelPlanet planet;
        private HarvestInventory cargo;
        private float bodyHeight, cellSize = 1;
        /// <summary>Highest step the vehicle walks up: tracks 1.6 m, the excavator 2.0 m, the crystal crawler's legs 3.5 m.</summary>
        private float climb = Climb;
        private EarthMining miner;
        private RadialPlayer player;
        private Transform eyes;
        private Transform seatAnchor, cameraAnchor;
        /// <summary>Excavator: the rig that shows the slew; the rider's view turns with it.</summary>
        private BucketWheelRig slewRig;
        private Predicate<Vector3Int> protectedCell;
        /// <summary>Gate predicates created once (no closure per job): excavator level rule and ramp box.</summary>
        private Predicate<Vector3Int> stripProtect, rampProtect;
        private Action<ExcavationJob> jobEnded;
        private ExcavationJob job;

        private Vector2 move, remoteMove, sentMove;
        private float lift, remoteLift, sentLift;
        /// <summary>Walker and swimmer: sideways input (A / D); their turn input comes from the camera.</summary>
        private float strafe, remoteStrafe, sentStrafe;
        private bool dig, remoteDig, sentDig;
        private float nextArm;
        /// <summary>Dig input of the last simulated frame (a fresh press in drive mode explains the mode key once).</summary>
        private bool lastDig;
        private float remoteUntil, nextSend, nextDig, nextSettle, nextUnload, unloadIdleSince, autopilotUntil, nextBenchCheck;
        private Vector3 autopilot;
        private bool autopilotDig;
        private float fallSpeed, slopeTilt, floorRadius;
        /// <summary>Eased motion (#471): speed along and across the heading (m/s), turning rate (°/s), lift along the up (m/s), slope and pitch rates (°/s).</summary>
        private float driveNow, sideNow, turnNow, riseNow, liftSpeed, slopeSpeed, pitchSpeed;
        private bool floorSet, wasFull, seated, focused, wasTooHard;
        private int lastRider = -1;
        private Vector3 eyesHome;
        private float lookYaw;
        /// <summary>Walker and swimmer: where the camera looks (world tangent); the body turns towards it.</summary>
        private Vector3 viewHeading;
        private bool viewHeadingSet;

        /// <summary>Host: seconds until the running change-over of the mode ends.</summary>
        private float modeLeft;
        /// <summary>Crystal crawler pulse: charge time, charging now, earliest next charge; a guest rider counts its own hold time for the HUD.</summary>
        private float charge, nextPulse, guestCharge;
        /// <summary>
        /// Pulse, presentation on host and guest: when the last one went off (guest: its own release or the first note of the
        /// crater) and when a guest last saw a note of the field near the body.
        /// </summary>
        private float lastPulse = -1000, guestField = -1000;
        /// <summary>
        /// Length of the flash of a pulse (s), pause between two notes of the field that belong to different cuts (s), and the
        /// share of the cooldown after which a guest takes a note for the next pulse (its clock jitters with the network).
        /// </summary>
        private const float DischargeSeconds = .35f, FieldGap = .5f, PulseApart = .8f;
        /// <summary>
        /// Host and guest: a shrinking hold shows as unloading, whatever empties it (a hopper, the elevator intake, a hauler's
        /// transfer beam). Presentation only.
        /// </summary>
        private HoldWatch holdWatch;
        /// <summary>Guest: until when the body shows digging, and the hold it saw last.</summary>
        private float guestDigUntil;
        private long guestHold;
        private const float GuestShowSeconds = 1.2f;
        /// <summary>
        /// Leviathan, presentation: when the last bite went down, the eased time between two bites, how full the gullet looks,
        /// and (guest) the focus of the last bite the host noted.
        /// </summary>
        private float lastBite = -1000, biteEvery = UsualBite, gullet;
        private Vector3 guestBite;
        /// <summary>
        /// Time between two bites before one was measured and the longest one (more is a pause), share of the gullet a bite
        /// fills, share it loses per second, and how long a swallowed layer takes through the trunk to the chalice (s).
        /// </summary>
        private const float UsualBite = .6f, LongestBite = 1.5f, BiteFill = .3f, GulletDrain = .25f, PassSeconds = 1.5f;
        private bool charging;
        /// <summary>Leviathan: speed along its heading (momentum).</summary>
        private float swimSpeed;

        // Bucket-wheel excavator: bench, slew, probes (created once), the level of the running job.
        private readonly StripBench bench = new StripBench();
        private readonly BucketWheelSweep sweep = new BucketWheelSweep();
        private readonly float[] probes = new float[StripBench.ProbeCount];
        private readonly float[] decideScratch = new float[StripBench.ProbeCount];
        private float jobLevel;
        private bool benchOk;
        private BenchDecision shownDecision = BenchDecision.Keep;
        // Ramp box of the running tunnel job (planet-local metres).
        private Vector3 rampOrigin, rampRight, rampUp;

        /// <summary>
        /// Pitch of the tunnel borer in degrees (nose up positive): where the head bores and the tracks drive. Set by the
        /// rider (Space / C) and kept while the head runs; otherwise it follows the ground under the tracks.
        /// </summary>
        public float Pitch { get; private set; }
        /// <summary>Digging this frame (drill advancing or turning its head, wheel running, crawler dissolving or charging, maw open).</summary>
        public bool Digging { get; private set; }
        /// <summary>Feeding the hold into nearby beam hoppers.</summary>
        public bool Unloading { get; private set; }
        public bool Full => cargo.Free < HarvestInventory.CubicMetre;
        public HarvestInventory Cargo => cargo;
        public VehicleSpec Spec => spec;
        /// <summary>Control scheme of this type.</summary>
        public ControlProfile Control => profile;
        /// <summary>Operating mode (replicated through the bay).</summary>
        public HeavyMode Mode => bay != null ? bay.Mode(kind) : HeavyMode.Drive;
        /// <summary>Dig pattern (replicated through the bay).</summary>
        public DigPattern Pattern => bay != null ? bay.Pattern(kind) : HeavyControl.Default(kind);
        /// <summary>Short HUD name key of the current pattern ("patternName.Tube" …).</summary>
        public string PatternNameKey => PatternNames[(int)Pattern];
        /// <summary>Host: progress of the running change-over (0 … 1), 0 without one.</summary>
        public float ModeProgress
        {
            get
            {
                var mode = Mode;
                if ((mode != HeavyMode.Arming && mode != HeavyMode.Stowing) || !(profile.ArmSeconds > 0)) return 0;
                return Mathf.Clamp01(1 - modeLeft / profile.ArmSeconds);
            }
        }
        /// <summary>Nose angle over the local horizon as shown (replicated pose on a guest), degrees.</summary>
        public float ShownPitch => Mathf.Asin(Mathf.Clamp(Vector3.Dot(transform.forward, Up(transform.position)), -1, 1)) * Mathf.Rad2Deg;
        /// <summary>
        /// Metres of the floor below the tracks: the crystal crawler's field floor while it digs; the excavator's
        /// working level (positive = level below the tracks, 0 while no level is set).
        /// </summary>
        public float FloorDepth
        {
            get
            {
                if (planet == null) return 0;
                if (spec.Dig == VehicleDig.Strip)
                {
                    float level = WorkLevel;
                    return level > 0 ? DistanceFromCentre(transform.position) - level : 0;
                }
                return floorSet ? DistanceFromCentre(transform.position) - floorRadius : 0;
            }
        }

        // ------------------------------------------------------------------ HUD state (host decides, guests see mode, pattern, level and slew)

        /// <summary>Current upgrade stage of this vehicle type.</summary>
        public VehicleStage Stage => bay != null ? VehicleUpgrades.Stage(kind, bay.Level(kind)) : VehicleUpgrades.Stage(kind, 0);
        /// <summary>Highest hardness class this vehicle cuts at its stage.</summary>
        public int Hardness => Stage.Hardness;
        /// <summary>Excavator: working level (distance from the centre, m), 0 while unset; replicated through the bay.</summary>
        public float WorkLevel => bay != null ? bay.WorkLevel(kind) : 0;
        /// <summary>Excavator: slew angle in degrees (replicated through the bay, display only).</summary>
        public float Slew => bay != null ? bay.Slew(kind) : 0;
        /// <summary>Excavator: cut height above the working level (m, replicated through the bay).</summary>
        public float CutHeight => bay != null && spec.Dig == VehicleDig.Strip ? bay.Aim(kind) : 0;
        /// <summary>Excavator: last bench verdict (host).</summary>
        public BenchDecision BenchState => bench.LastDecision;
        /// <summary>Excavator: last measured stand (median ground radius under the tracks) and its spread (host).</summary>
        public float BenchStand => bench.Stand;
        public float BenchSpread => bench.Spread;
        /// <summary>Excavator: level sets and changes since the body was built (benchmark).</summary>
        public int LevelChanges => bench.LevelChanges;
        /// <summary>Excavator: world position of the wheel hub of the last job (host; rig and benchmark).</summary>
        public Vector3 HubWorld { get; private set; }
        public bool HasHub { get; private set; }
        /// <summary>Tunnel borer: ramp profile chosen (box 12 × 6 m, pitch ±12°).</summary>
        public bool RampMode => spec.Dig == VehicleDig.Tunnel && Pattern == DigPattern.Ramp;
        /// <summary>Crystal crawler pulse: charging now (host, or the guest rider's own hold) and the charge share (0 … 1).</summary>
        public bool Charging => charging || guestCharge > 0;
        /// <summary>
        /// What the body shows of the work (presentation). The host knows when it digs; a guest reads it from the replicated
        /// hold (it grows) and, as the rider, from its own key. Both read unloading from the hold (it shrinks).
        /// </summary>
        public bool ShownDigging => Digging || guestCharge > 0 || Time.time < guestDigUntil;
        public bool ShownUnloading => Unloading || holdWatch.Emptying(Time.time);
        /// <summary>Share of the hold in use (0 … 1).</summary>
        public float LoadShare => cargo != null && cargo.Capacity > 0 ? Mathf.Clamp01((float)((double)cargo.Amount / cargo.Capacity)) : 0;
        public float ChargeShare => Mathf.Clamp01((charging ? charge : guestCharge) / HeavyControl.PulseChargeSeconds);
        /// <summary>Crystal crawler, what its body shows: the flash of a pulse that just went off (1 … 0) and the share left of the pause after it.</summary>
        public float ShownDischarge => Mathf.Clamp01(1 - (Time.time - lastPulse) / DischargeSeconds);
        public float ShownCooldown => Mathf.Clamp01(1 - (Time.time - lastPulse) / HeavyControl.PulseCooldown);
        /// <summary>
        /// Leviathan, what its body shows (host and guest): the way to the next bite (0 right after one, 1 when the next is
        /// due), how full the gullet is of the last bites, and a swallowed layer still on its way to orbit.
        /// </summary>
        public float BiteProgress => ShownDigging ? Mathf.Clamp01((Time.time - lastBite) / biteEvery) : 0;
        public float GulletShare => gullet;
        public bool ShownSwallowing => Time.time < lastBite + PassSeconds;
        /// <summary>
        /// Leviathan: sinks or rises (-1 … 1), eased. Read from the nose, which <see cref="Swim"/> pitches by the eased lift
        /// input: the pose is replicated, so a guest sees it for every rider.
        /// </summary>
        public float ShownClimb => spec.OrbitSuction && planet != null && bay != null && bay.Rider(kind) >= 0
            ? Mathf.Clamp(ShownPitch / SwimPitch, -1, 1) : 0;
        /// <summary>Crystal crawler pulse: crater radius if released now (m).</summary>
        public float PulseRadius => HeavyControl.PulseRadius(charging ? charge : guestCharge, Stage);
        /// <summary>Last finished job: removed cells, cells left standing as too hard, and the hardest refused class.</summary>
        public int LastMined { get; private set; }
        public int LastRefused { get; private set; }
        public int HardestRefused { get; private set; }
        /// <summary>Share of refused cells among the solid cells the last job touched (0..1).</summary>
        public float RefusedShare => LastMined + LastRefused > 0 ? (float)LastRefused / (LastMined + LastRefused) : 0;
        /// <summary>The last job could cut nothing at all (every cell too hard): it was not queued.</summary>
        public bool TooHard { get; private set; }

        // Counters and states read by the sound (Audio/VehicleSound), display only.
        /// <summary>Host: jobs refused because everything was too hard, since the body was built.</summary>
        public int Stalls { get; private set; }
        /// <summary>Host: how often the machine ran against something that blocks it, and how fast it had come (share of its top speed).</summary>
        public int Bumps { get; private set; }
        public float BumpForce { get; private set; }
        /// <summary>Leviathan: bites that went down (host and guest).</summary>
        public int Bites { get; private set; }
        /// <summary>The tool takes ground away right now (host: jobs that mined; guest: the hold grows or the ground breaks round it).</summary>
        public bool ShownCutting => Time.time < cutUntil;
        /// <summary>Excavator: how fast its boom is shown slewing (degrees per second), 0 for the others.</summary>
        public float SlewSpeed => slewRig ? slewRig.SlewSpeed : 0;
        private float cutUntil;
        /// <summary>Pace of the last free moments (m/s, fades), and when something last blocked the way.</summary>
        private float cameWith, touchedAt = -1000;
        /// <summary>Slowest pace that is felt as a bump (m/s), how fast the memory of the pace fades (per second), and the free time before the next bump (s).</summary>
        private const float BumpPace = 1.5f, BumpFade = 2, BumpApart = .5f;

        /// <summary>Key of the riding hint for the current mode and pattern ("heavy.hint.Drill.Drive" …).</summary>
        public string HintKey
        {
            get
            {
                switch (spec.Dig)
                {
                    case VehicleDig.Tunnel: return "heavy.hint.drill";
                    case VehicleDig.Strip:
                        if (Mode != HeavyMode.Work) return "heavy.hint.stripDrive";
                        return Pattern == DigPattern.Manual ? "heavy.hint.stripManual" : "heavy.hint.stripPendulum";
                    case VehicleDig.Field: return Pattern == DigPattern.Pulse ? "heavy.hint.crawlerPulse" : "heavy.hint.crawlerSwath";
                    case VehicleDig.Maw: return Pattern == DigPattern.Layer ? "heavy.hint.leviathanLayer" : "heavy.hint.leviathanMaw";
                    default: return "vehicle.riding";
                }
            }
        }

        /// <summary>Key of the short state word for the HUD status line.</summary>
        public string StateKey
        {
            get
            {
                if (Unloading) return "heavy.modeUnload";
                if (Full) return "heavy.modeFull";
                var mode = Mode;
                if (mode == HeavyMode.Arming || mode == HeavyMode.Stowing) return "heavy.modeArming";
                if (Charging) return "heavy.modeCharging";
                // What a guest sees too: its own copy never digs.
                if (ShownDigging) return "heavy.modeDig";
                if (profile.Modes && mode == HeavyMode.Work) return "heavy.modeReady";
                return "heavy.modeDrive";
            }
        }

        internal void Initialize(VehicleBay owner, VehicleKind vehicle, HarvestInventory hold, VoxelPlanet world, float height)
        {
            bay = owner;
            kind = vehicle;
            spec = VehicleBay.Spec(vehicle);
            profile = HeavyControl.Profile(vehicle);
            // The leviathan has no hold: its maw fills a suction buffer that goes straight to orbit when each bite ends.
            cargo = hold ?? (spec.OrbitSuction ? new HarvestInventory(SuctionCapacity(spec)) : throw new ArgumentNullException(nameof(hold)));
            planet = world;
            cellSize = world ? world.CellSize : 1;
            bodyHeight = height > 0 ? height : spec.Size.y;
            climb = spec.Climb > 0 ? spec.Climb : spec.Dig == VehicleDig.Field ? CrawlerClimb : Climb;
            jobEnded = OnJobEnded;
            stripProtect = StripProtected;
            rampProtect = RampProtected;
            bench.Assign(owner != null ? owner.WorkLevel(vehicle) : 0);
        }

        internal void Connect(EarthMining mining)
        {
            miner = mining;
            player = mining ? mining.GetComponent<RadialPlayer>() : null;
            eyes = mining && mining.View ? mining.View.transform : null;
            protectedCell = mining ? new Predicate<Vector3Int>(mining.IsKept) : null;
        }

        /// <summary>Seat and camera anchors of the model (excavator rig); null keeps the roof seat and the default camera.</summary>
        internal void SetAnchors(Transform seat, Transform view)
        {
            seatAnchor = seat;
            cameraAnchor = view;
        }

        /// <summary>Excavator: the rig whose shown slew turns the rider's view.</summary>
        internal void SetSlewRig(BucketWheelRig rig) => slewRig = rig;

        /// <summary>Middle of the rider's capsule over the seat or the roof (m).</summary>
        private const float SeatRise = .9f;

        /// <summary>
        /// Closed cab (borer): where a crew member's figure kneels. It tilts with the body and faces ahead whatever its player
        /// looks at, or it would turn and stand through the walls. False: the figure keeps its player's own pose.
        /// </summary>
        public bool CabPose(out Vector3 position, out Quaternion rotation)
        {
            position = transform.position;
            rotation = transform.rotation;
            if (spec.Dig != VehicleDig.Tunnel || !seatAnchor) return false;
            position = seatAnchor.position + transform.up * SeatRise;
            return true;
        }

        /// <summary>Host: input of a guest rider (<see cref="HeavyControl.Flags"/>); it expires when the guest stops sending.</summary>
        internal void Remote(Vector2 axes, float pitchOrFloor, int flags)
        {
            remoteMove = axes;
            remoteLift = pitchOrFloor;
            remoteDig = (flags & HeavyControl.DigFlag) != 0;
            remoteStrafe = HeavyControl.StrafeOf(flags);
            remoteUntil = Time.unscaledTime + RemoteTimeout;
        }

        /// <summary>
        /// Measurement only (<see cref="Core.FrameBenchmark"/>): drives the local rider like held keys (x turn, y forward,
        /// z lift) until it expires; the same simulation as a player, so the cost measured is the real one. A vehicle
        /// with modes that should dig is set up for work at once (no change-over).
        /// </summary>
        internal void Autopilot(Vector3 axes, bool digging)
        {
            autopilot = axes;
            autopilotDig = digging;
            autopilotUntil = Time.unscaledTime + RemoteTimeout;
        }

        /// <summary>
        /// Host: R for the rider of this vehicle. Drill and bucket wheel start the change-over between drive and work
        /// mode (the bucket wheel only on an even stand); types without modes switch the pattern instead. Returns false
        /// if nothing changed.
        /// </summary>
        public bool RequestMode(int rider)
        {
            if (!profile.Modes) return RequestPattern(rider);
            var mode = Mode;
            if (mode == HeavyMode.Drive && spec.Dig == VehicleDig.Strip && !StandEven())
            {
                Tell(rider, "bwe.uneven", null);
                return false;
            }
            var next = HeavyControl.Toggle(mode, profile.ArmSeconds, ref modeLeft);
            if (mode == HeavyMode.Work) StopWork();
            bay.SetMode(kind, next);
            if (next == HeavyMode.Arming) Tell(rider, "heavy.armingStrip", null);
            else if (next == HeavyMode.Stowing) Tell(rider, "heavy.stowing", null);
            else Settle(next, rider);
            return true;
        }

        /// <summary>
        /// Host: T for the rider of this vehicle: the next pattern the stage allows (the drill's ramp from stage 1). The
        /// leviathan's layer holds the depth it has now. Returns false if there is no other pattern.
        /// </summary>
        public bool RequestPattern(int rider)
        {
            var current = Pattern;
            var next = HeavyControl.Next(kind, current, Stage);
            if (next == current)
            {
                if (spec.Dig == VehicleDig.Tunnel) Tell(rider, "heavy.rampLocked", null);
                return false;
            }
            bay.SetPattern(kind, next);
            if (spec.OrbitSuction) bay.SetAim(kind, next == DigPattern.Layer ? DistanceFromCentre(transform.position) : 0);
            charging = false;
            charge = 0;
            sweep.Break();
            HasHub = false;
            Tell(rider, PatternNotices[(int)next], null);
            return true;
        }

        /// <summary>Load or join: drops the running dig and every transient state; the seat is left without moving the player.</summary>
        internal void ResetAfterLoad()
        {
            CancelJob();
            Unloading = false;
            // The hold is filled anew after this: a smaller one is no unloading.
            holdWatch = default;
            floorSet = false;
            fallSpeed = 0;
            Digging = false;
            lastRider = -1;
            modeLeft = 0;
            charging = false;
            charge = 0;
            guestCharge = 0;
            lastPulse = guestField = -1000;
            swimSpeed = 0;
            lastBite = -1000;
            biteEvery = UsualBite;
            gullet = 0;
            cutUntil = 0;
            cameWith = 0;
            ResetStrip();
            bench.Assign(bay != null ? bay.WorkLevel(kind) : 0);
            sweep.Reset();
            if (seated) Release(false);
        }

        /// <summary>E near a beam hopper: feeds the hold now and keeps feeding while the vehicle stands. False if nothing moved.</summary>
        internal bool TryStartUnload(out long moved)
        {
            moved = 0;
            if (miner == null || miner.Beams == null || cargo.Amount == 0) return false;
            moved = miner.Beams.Feed(cargo, transform.position, spec.UnloadRange);
            if (moved <= 0) return false;
            Unloading = true;
            nextUnload = Time.time + UnloadInterval;
            unloadIdleSince = Time.time;
            return true;
        }

        private void Update()
        {
            if (miner == null || planet == null) return;
            if (!bay.Owned(kind))
            {
                if (seated) Release(false);
                SetFocus(false);
                return;
            }
            int rider = bay.Rider(kind);
            bool guestMachine = miner.Crew != null && miner.Crew.IsGuest;
            bool local = rider >= 0 && rider == miner.RiderId && miner.Location == Station.CrewLocation.Planet;
            ReadInput(local, guestMachine, rider);
            SetFocus(rider >= 0);
            // The leviathan's maw shakes the local view while it eats (its own rider on either machine, the host near it).
            if (spec.OrbitSuction && dig && rider >= 0 && Time.time >= nextRumble && miner.View)
            {
                nextRumble = Time.time + RumbleInterval;
                ViewShake.Start(miner.View, transform.position, RumbleReach, RumblePeak, RumbleInterval * 1.6f);
            }
            // The gullet empties between the bites.
            if (gullet > 0) gullet = gullet < .001f ? 0 : gullet * Mathf.Exp(-GulletDrain * Time.deltaTime);
            holdWatch.See(cargo.Amount, Time.time);
            if (guestMachine)
            {
                // A guest rider sees its own pulse charge (the host decides when it fires). It starts by the host's rule: not in
                // the pause after a pulse, not with a full hold.
                bool pulsing = local && spec.Dig == VehicleDig.Field && Pattern == DigPattern.Pulse;
                if (!pulsing) guestCharge = 0;
                else if (dig)
                {
                    if (guestCharge > 0 || !Full && Time.time >= lastPulse + HeavyControl.PulseCooldown)
                        guestCharge = Mathf.Min(guestCharge + Time.deltaTime, HeavyControl.PulseChargeSeconds);
                }
                else if (guestCharge > 0)
                {
                    guestCharge = 0;
                    lastPulse = Time.time;
                }
                if (cargo.Amount > guestHold) cutUntil = Time.time + GuestShowSeconds;
                // The crater of its own pulse is no digging: the mouth snaps shut as on the host.
                if (!pulsing && cargo.Amount > guestHold || local && dig && !Full && Pattern != DigPattern.Pulse) guestDigUntil = Time.time + GuestShowSeconds;
                // The leviathan's catch goes straight to orbit, its hold never grows here: the notes about the ground that
                // breaks round it tell (they also catch a borer or a wheel whose hold is full of something else).
                var work = spec.Dig switch
                {
                    VehicleDig.Tunnel => BreakStyle.Auger, VehicleDig.Strip => BreakStyle.Wheel, VehicleDig.Maw => BreakStyle.Maw, _ => BreakStyle.Crystal
                };
                Vector3 place = planet.transform.InverseTransformPoint(transform.position) / cellSize;
                float range = (spec.Size.z + VehicleUpgrades.ExcavatorBoom) / cellSize;
                if (!pulsing && planet.Breaks.Working(work, place, range, Time.time)) guestDigUntil = cutUntil = Time.time + GuestShowSeconds;
                // A pulse of somebody else: the first note of a new cut right in front of the crawler. The rider's own one is
                // already shown since the release of the key.
                if (spec.Dig == VehicleDig.Field && planet.Breaks.Working(BreakStyle.Crystal, place, spec.Size.z / cellSize, Time.time))
                {
                    if (!local && rider >= 0 && Pattern == DigPattern.Pulse && Time.time > guestField + FieldGap &&
                        Time.time > lastPulse + HeavyControl.PulseCooldown * PulseApart) lastPulse = Time.time;
                    guestField = Time.time;
                }
                // Every bite has its own focus; the cells of a long one may come in several updates.
                if (spec.OrbitSuction && planet.Breaks.Newest(BreakStyle.Maw, place, range, Time.time, out var bite) &&
                    ((bite - guestBite).sqrMagnitude > 1 || Time.time > lastBite + LongestBite))
                {
                    guestBite = bite;
                    Bitten();
                }
                guestHold = cargo.Amount;
                if (local) SendDrive();
                Follow();
                return;
            }
            Simulate(rider);
        }

        private void LateUpdate()
        {
            if (miner == null || player == null || eyes == null) return;
            bool mine = bay.Owned(kind) && bay.Rider(kind) == miner.RiderId && miner.Location == Station.CrewLocation.Planet;
            if (mine && !seated) Seat();
            else if (!mine && seated) Release(true);
            if (!seated) return;
            // The camera rides on the sprung body of this frame.
            bay.AnimateNow(kind);
            PlaceRider();
        }

        // ------------------------------------------------------------------ input

        private void ReadInput(bool local, bool guestMachine, int rider)
        {
            move = Vector2.zero;
            lift = 0;
            strafe = 0;
            dig = false;
            if (local && Time.unscaledTime < autopilotUntil)
            {
                move = new Vector2(autopilot.x, autopilot.y);
                lift = autopilot.z;
                dig = autopilotDig;
                if (dig && profile.Modes && !guestMachine && Mode != HeavyMode.Work && Time.unscaledTime >= nextArm)
                {
                    nextArm = Time.unscaledTime + 1;
                    ArmNow(rider);
                }
            }
            else if (local && player != null && player.Captured)
            {
                move = player.MoveInput;
                if (profile.Steering != Steering.Tracks)
                {
                    // Walker and swimmer: A / D move sideways, the body turns towards the camera.
                    strafe = move.x;
                    move.x = HeavyControl.SteerTowards(lookYaw);
                }
                var keys = Keyboard.current;
                var pad = Gamepad.current;
                bool up = (keys?.spaceKey.isPressed ?? false) || (pad?.rightShoulder.isPressed ?? false);
                bool down = (keys != null && (keys.cKey.isPressed || keys.leftCtrlKey.isPressed)) || (pad?.leftShoulder.isPressed ?? false);
                lift = (up ? 1 : 0) - (down ? 1 : 0);
                dig = player.MineHeld || (keys?.fKey.isPressed ?? false) || (pad?.rightTrigger.isPressed ?? false);
                // R / left trigger: drive / work mode (patterns on types without modes), T / d-pad right: next dig pattern
                // (Y is Interact: it parks or unloads). Host and solo switch at
                // once; a guest asks the host (intent "vehicle_mode"), which answers with the same notice.
                bool modeKey = (keys?.rKey.wasPressedThisFrame ?? false) || (pad?.leftTrigger.wasPressedThisFrame ?? false);
                bool patternKey = (keys?.tKey.wasPressedThisFrame ?? false) || (pad?.dpad.right.wasPressedThisFrame ?? false);
                if (modeKey) Command(0, guestMachine, rider);
                if (patternKey) Command(1, guestMachine, rider);
            }
            else if (!guestMachine && rider >= 0 && rider != miner.RiderId && Time.unscaledTime < remoteUntil)
            {
                move = remoteMove;
                lift = remoteLift;
                strafe = remoteStrafe;
                dig = remoteDig;
            }
        }

        /// <summary>Mode (0) or pattern (1) key of the local rider: host and solo at once, a guest asks the host.</summary>
        private void Command(int action, bool guestMachine, int rider)
        {
            if (!guestMachine)
            {
                if (action == 0) RequestMode(rider);
                else RequestPattern(rider);
            }
            else miner.Crew?.Request("vehicle_mode", (int)kind, new Vector3Int(action, 0, 0));
        }

        /// <summary>Guest rider: input to the host when it changes, repeated while it is held (the host lets it expire).</summary>
        private void SendDrive()
        {
            bool held = move.sqrMagnitude > 1e-4f || lift != 0 || dig || strafe != 0;
            bool changed = (move - sentMove).sqrMagnitude > .01f || lift != sentLift || dig != sentDig || strafe != sentStrafe;
            if (!changed && (!held || Time.unscaledTime < nextSend)) return;
            nextSend = Time.unscaledTime + SendInterval;
            sentMove = move;
            sentLift = lift;
            sentDig = dig;
            sentStrafe = strafe;
            miner.Crew.RequestDrive(new Vector3(move.x, move.y, lift), HeavyControl.Flags(dig, strafe));
        }

        // ------------------------------------------------------------------ modes (host and solo)

        /// <summary>Advances a running change-over; when it ends the new mode takes effect (the bucket wheel sets up its level).</summary>
        private HeavyMode TickMode(float dt, int rider)
        {
            var mode = Mode;
            if (!profile.Modes) return mode;
            var next = HeavyControl.Tick(mode, dt, ref modeLeft);
            if (next == mode) return mode;
            return Settle(next, rider);
        }

        /// <summary>
        /// A change-over ended in <paramref name="mode"/>. Work mode of the bucket wheel sets or confirms the working level
        /// on the stand it set up on (a deliberate act, Sohlenregel #151); an uneven stand falls back to drive.
        /// </summary>
        private HeavyMode Settle(HeavyMode mode, int rider)
        {
            if (mode == HeavyMode.Work && spec.Dig == VehicleDig.Strip)
            {
                bay.Pose(kind, out var p, out var rotation);
                if (StripBench.Refused(Engage(p, Heading(p, rotation), true, rider, true))) mode = HeavyMode.Drive;
            }
            bay.SetMode(kind, mode);
            if (mode == HeavyMode.Drive) Tell(rider, "heavy.driveMode", null);
            return mode;
        }

        /// <summary>Benchmark autopilot: work mode at once (the bucket wheel still needs an even stand).</summary>
        private void ArmNow(int rider)
        {
            modeLeft = 0;
            Settle(HeavyMode.Work, rider);
        }

        /// <summary>Leaving work mode: the wheel stops, the next cut starts fresh; a running job finishes on its own.</summary>
        private void StopWork()
        {
            Digging = false;
            benchOk = false;
            sweep.Break();
            HasHub = false;
        }

        /// <summary>Bucket wheel: whether the tracks stand evenly (the check before work mode is set up).</summary>
        private bool StandEven()
        {
            bay.Pose(kind, out var p, out var rotation);
            Vector3 local = planet.transform.InverseTransformPoint(p);
            Vector3 localHeading = planet.transform.InverseTransformDirection(Heading(p, rotation));
            StripBench.Measure(planet.Data, cellSize, local, localHeading, spec.Footprint, climb, climb + Snap + 1, probes);
            return !StripBench.Refused(StripBench.Decide(0, probes, probes.Length, true, decideScratch, out _, out _, out _));
        }

        // ------------------------------------------------------------------ simulation (host and solo)

        private void Simulate(int rider)
        {
            float dt = Time.deltaTime;
            var mode = TickMode(dt, rider);
            if (spec.OrbitSuction) { Swim(rider); return; }
            bay.Pose(kind, out var p, out var rotation);
            bool strip = spec.Dig == VehicleDig.Strip;
            if (rider < 0 && fallSpeed == 0 && !Unloading && (job == null || !job.Running))
            {
                // Parked: settle only every half second (ground dug away below it).
                transform.SetPositionAndRotation(p, rotation);
                Digging = false;
                // The next rider takes the pose as it then is, also the same one again.
                lastRider = -1;
                floorSet = false;
                charging = false;
                charge = 0;
                if (strip) ResetStrip();
                if (Time.time < nextSettle) return;
                nextSettle = Time.time + .5f;
                Vector3 parkedUp = Up(p);
                if (VoxelRay(p + parkedUp * .5f, -parkedUp, .5f + Snap, out _) || OnCannonDeck(p, out _)) return;
            }
            if (!(dt > 0)) return;
            var stage = Stage;
            var pattern = Pattern;
            Vector3 centre = planet.transform.position;
            Vector3 up = Up(p);
            Vector3 heading = Heading(p, rotation);
            bool tunnel = spec.Dig == VehicleDig.Tunnel, field = spec.Dig == VehicleDig.Field;
            bool work = mode == HeavyMode.Work, movable = HeavyControl.MayMove(mode);
            bool walker = profile.Steering == Steering.Walker;

            // Steering: tracks turn on the spot (gently while the drill's head runs), the walker turns to the camera; the
            // bucket wheel's tracks stand still in work mode (A / D slew the boom by hand there).
            bool turnable = movable && !(strip && work);
            float turnRate = walker ? HeavyControl.WalkerTurnRate : tunnel && dig ? HeavyControl.BoreTurnRate : HeavyControl.TrackTurnRate;
            // A new rider takes the machine as it lies (its own tunnel, a slope), not at a pitch of its own, and from rest.
            if (rider != lastRider)
            {
                lastRider = rider;
                if (tunnel) Pitch = PoseTilt(up, rotation);
                driveNow = sideNow = turnNow = slopeSpeed = pitchSpeed = 0;
            }
            // Turning runs up and out instead of starting and stopping within one frame.
            turnNow = HeavyControl.Ramp(turnNow, turnable && Mathf.Abs(move.x) > .01f ? move.x * turnRate : 0, turnRate, HeavyControl.TurnRamp, dt);
            if (Mathf.Abs(turnNow) > 1e-3f) heading = Quaternion.AngleAxis(turnNow * dt, up) * heading;
            // What the rider asks for: the drill's head runs on F at any time (no bore mode, #464), the wheel runs on F in
            // work mode, the crawler's swath on F.
            bool asked = tunnel ? dig
                : strip ? work && dig
                : field ? pattern == DigPattern.Swath && dig
                : dig;
            bool wantDig = asked && !Full && miner.Excavations != null;
            bool askedAny = asked || (field && pattern == DigPattern.Pulse && dig);
            if (profile.Modes && dig && !lastDig && mode == HeavyMode.Drive) Tell(rider, "heavy.needsWork", null);
            lastDig = dig;
            // Said once per press, to whoever rides: also to a guest, and also when the hold was full before the rider got
            // on (it used to be said only in the frame the hold filled up under the host, QA-035 F-15).
            bool refusedFull = askedAny && Full;
            if (refusedFull && !wasFull) Tell(rider, "heavy.full", null);
            wasFull = refusedFull;
            if (strip) wantDig = UpdateBench(wantDig, p, heading, rider);
            Digging = wantDig;
            if (tunnel)
            {
                // Space / C pitch the nose at any time. While the head runs the pitch stays as set; otherwise the machine
                // lies on its tracks, so the nose comes back to the ground under them when the keys are let go.
                bool ramp = pattern == DigPattern.Ramp && stage.RampProfile;
                float low = ramp ? -RampPitch : MinPitch, high = ramp ? RampPitch : MaxPitch;
                // Eased, not clamped: the ramp's limits are narrower than a tube the machine may lie in.
                if (lift != 0) Pitch = Mathf.MoveTowards(Pitch, Mathf.Clamp(Pitch + lift * PitchRate * dt, low, high), PitchRate * 2 * dt);
                else if (Digging) Pitch = Mathf.MoveTowards(Pitch, Mathf.Clamp(Pitch, low, high), PitchRate * 2 * dt);
                else FollowTracks(p, up, heading, dt);
                floorSet = false;
            }
            else if (field && Digging)
            {
                // Crystal crawler swath: its field floor starts below the legs and Space / C move it.
                float radius = DistanceFromCentre(p);
                if (!floorSet) { floorRadius = radius - CrawlerFloorDepth; floorSet = true; }
                floorRadius = Mathf.Clamp(floorRadius + lift * CrawlerFloorRate * dt, radius - CrawlerMaxFloorDepth, radius + .5f);
            }
            else floorSet = false;
            bool pulse = field && pattern == DigPattern.Pulse;
            // Nobody aboard, nothing fires: a rider who left while the crawler unloads (it is not parked then) used to
            // release the pulse he was charging (QA-035 F-16).
            if (rider < 0) { charging = false; charge = 0; }
            if (pulse) UpdateCharge(dt);
            else { charging = false; charge = 0; }
            bool boring = tunnel && Digging;

            Quaternion level = Quaternion.LookRotation(heading, up);
            // The drill drives where its nose points, with or without the head: that is how it gets up, down and backwards
            // through its own tunnel. The others drive level and only show the slope.
            float tilt = tunnel ? Pitch : slopeTilt;
            Quaternion frame = level * Quaternion.Euler(-tilt, 0, 0);
            Vector3 forward = frame * Vector3.forward, localUp = frame * Vector3.up;
            Vector3 right = Vector3.Cross(up, heading).normalized;
            float speed = 0, side = 0;
            if (movable && !charging)
            {
                if (tunnel) speed = !boring ? move.y * stage.DriveSpeed
                    : move.y >= 0 ? move.y * stage.DigSpeed : move.y * stage.DriveSpeed * HeavyControl.BoreReverseShare;
                else if (strip) speed = move.y * (work ? stage.DigSpeed : stage.DriveSpeed);
                else speed = move.y * (Digging ? stage.DigSpeed : stage.DriveSpeed);
                if (walker) side = strafe * (Digging ? stage.DigSpeed : stage.DriveSpeed) * HeavyControl.StrafeShare;
            }
            if ((Mathf.Abs(speed) > .05f || Mathf.Abs(side) > .05f) && Unloading) Unloading = false;
            // Pulling away and stopping take a moment (the creep in work mode is reached at once: the ramp is that of the drive speed).
            float top = Mathf.Max(stage.DriveSpeed, stage.DigSpeed);
            speed = driveNow = HeavyControl.Ramp(driveNow, speed, top, HeavyControl.DriveRamp, dt);
            side = sideNow = HeavyControl.Ramp(sideNow, side, top, HeavyControl.DriveRamp, dt);
            Vector3 next = p;
            Vector3 velocity = (tunnel ? forward : heading) * speed + right * side;
            if (velocity.sqrMagnitude > 1e-4f)
            {
                float step = velocity.magnitude * dt;
                Vector3 along = velocity.normalized;
                if (Blocked(p, along, localUp, heading, step))
                {
                    // Runs out against what blocks it instead of losing all speed in one frame: an edge that blocks for a
                    // frame or two no longer makes the machine pull away anew each time (#528).
                    float held = Mathf.Exp(-dt / HeavyControl.BlockedEase);
                    driveNow *= held;
                    sideNow *= held;
                    // Digging, the wall ahead is the work and no bump.
                    if (!Digging && cameWith > BumpPace && Time.time > touchedAt + BumpApart)
                    {
                        Bumps++;
                        BumpForce = Mathf.Clamp01(cameWith / Mathf.Max(.1f, top));
                    }
                    touchedAt = Time.time;
                    cameWith = 0;
                }
                else
                {
                    // Driving free, something stands within the braking way: the machine slows down in time and comes to
                    // rest in front of it instead of stopping there in one frame (#528). Digging creeps anyway.
                    float pace = velocity.magnitude, brake = top / HeavyControl.DriveRamp, way = pace * pace / (2 * brake);
                    cameWith = Mathf.Max(pace, cameWith * Mathf.Exp(-BumpFade * dt));
                    if (!Digging && way > step && Blocked(p, along, localUp, heading, way))
                    {
                        float free = step, taken = way;
                        for (int i = 0; i < 5; i++)
                        {
                            float half = (free + taken) * .5f;
                            if (Blocked(p, along, localUp, heading, half)) taken = half;
                            else free = half;
                        }
                        float allowed = HeavyControl.Approach(free - step, brake);
                        if (allowed < pace)
                        {
                            float share = allowed / pace;
                            driveNow *= share;
                            sideNow *= share;
                            step *= share;
                        }
                    }
                    next = p + along * step;
                }
            }
            next = FollowGround(p, next, heading, dt, boring);

            Vector3 nextUp = Up(next);
            Vector3 nextHeading = Vector3.ProjectOnPlane(heading, nextUp);
            if (nextHeading.sqrMagnitude < 1e-6f) nextHeading = heading;
            nextHeading.Normalize();
            if (!tunnel) UpdateSlope(next, nextUp, nextHeading, dt);
            rotation = Quaternion.LookRotation(nextHeading, nextUp) * Quaternion.Euler(-(tunnel ? Pitch : slopeTilt), 0, 0);
            bay.SetPose(kind, next, rotation);
            transform.SetPositionAndRotation(next, rotation);

            if (strip) UpdateBoom(work, movable, pattern, stage, dt);
            // The pendulum waits at a turning point for the cut that takes the end of its arc: that job starts at once.
            if (Digging && (Time.time >= nextDig || (strip && sweep.AtEdge)) && (job == null || !job.Running))
            {
                if (strip) DigStrip(next, nextHeading, stage, rider);
                else Dig(next, rotation, nextUp, nextHeading, centre, stage, rider);
            }
            if (pulse && PulseReady && !charging) Pulse(next, nextUp, nextHeading, stage, rider);
            if (Unloading) KeepUnloading();
        }

        /// <summary>Heading in the tangent plane of a pose (never zero).</summary>
        private Vector3 Heading(Vector3 p, Quaternion rotation)
        {
            Vector3 up = Up(p);
            Vector3 heading = Vector3.ProjectOnPlane(rotation * Vector3.forward, up);
            if (heading.sqrMagnitude < 1e-6f) heading = Vector3.ProjectOnPlane(rotation * Vector3.up, up);
            if (heading.sqrMagnitude < 1e-6f) heading = Vector3.Cross(up, Mathf.Abs(up.y) < .9f ? Vector3.up : Vector3.right);
            return heading.normalized;
        }

        /// <summary>
        /// Radial ground following on the voxel data: the centre probe decides between standing (step up to
        /// <see cref="Climb"/>, snap down) and falling; the height is the mean of centre, nose and tail probes and is
        /// eased, so the 1-m voxel steps do not show as stairs. Nose and tail lie on the track footprint.
        /// <para><paramref name="onLine"/> (the borer with its head running, #464): the machine rides its bore line. The
        /// floor it cuts is the track plane through its own position, so a machine that is set back onto the voxels after
        /// every step cuts the next floor from there: boring upwards it shaved its own ramp away and never rose, and a
        /// level bore crept. The cells left below the plane lie within one voxel step of it, so within <see cref="Snap"/>
        /// the line counts as the ground; further above the ground it is let down to that distance, higher ground lifts
        /// it as always, and without ground it falls.</para>
        /// </summary>
        /// <summary>One frame of falling along gravity, at most <paramref name="room"/> metres (the ground under the middle).</summary>
        private Vector3 Fall(Vector3 next, Vector3 up, float dt, float room)
        {
            fallSpeed = Mathf.Min(fallSpeed + Gravity * dt, MaxFall);
            liftSpeed = 0;
            return next - up * Mathf.Min(fallSpeed * dt, room);
        }

        /// <summary>
        /// The cannon platform carries a heavy machine that stands on its deck (QA-035 F-17): the sinking platform puts
        /// machines from under its slab there (B-09), and a driver that knew only the voxels dropped through the deck again
        /// into the slab. Pure geometry of the rig, no ray. <paramref name="onDeck"/> is the point on the walking surface.
        /// </summary>
        private bool OnCannonDeck(Vector3 world, out Vector3 onDeck)
        {
            onDeck = world;
            var elevator = miner ? miner.Elevator : null;
            if (!elevator || elevator.Rig == null || !elevator.OnDeck(world)) return false;
            Vector3 local = elevator.transform.InverseTransformPoint(world);
            local.y = elevator.Rig.DeckHeight;
            onDeck = elevator.transform.TransformPoint(local);
            return true;
        }

        private Vector3 FollowGround(Vector3 from, Vector3 next, Vector3 heading, float dt, bool onLine = false)
        {
            if (OnCannonDeck(next, out var deck))
            {
                fallSpeed = 0;
                liftSpeed = 0;
                return deck;
            }
            Vector3 up = Up(next);
            float reach = climb + Snap + Mathf.Max(fallSpeed * dt, 0) + .05f + (onLine ? LineReach : 0);
            bool found = VoxelRay(next + up * climb, -up, reach, out float distance);
            // No ground within a step under the middle. A long machine whose ends still stand does not fall for that: it
            // spans a trench or a pit (#528); what stands on a line of its own (the boring drill) keeps to that line.
            bool hangs = !found || distance > climb + Snap;
            if (found && distance < .05f)
            {
                // Embedded (a wall higher than one step): stay; if even the old pose is buried, climb out.
                fallSpeed = 0;
                liftSpeed = 0;
                return next == from ? from + up * Mathf.Min(LiftRate * dt, .5f) : from;
            }
            if (found && onLine && distance >= climb - Snap && distance <= climb + Snap + LineReach)
            {
                fallSpeed = 0;
                liftSpeed = 0;
                return next - up * Mathf.Clamp(distance - climb - Snap, 0, LiftRate * 1.5f * dt);
            }
            if (hangs && onLine) return Fall(next, up, dt, found ? distance - climb : float.MaxValue);
            // The height is the mean over the footprint: three rows of nine probes, each row set off along the heading so
            // the rows do not cross the edges of the cells together. A probe that crosses an edge moves the mean by a
            // twenty-seventh of the step, and the body follows it like a sprung mass, not at once. The probes count in
            // pairs opposite each other about the middle, and only if both find ground: on a slope (and in the drill's own
            // tunnel) the mean is then the height under the middle, not pulled down by the side that falls away.
            float sum = hangs ? 0 : distance, lever = 0, leverAll = 0, lean = 0;
            int count = hangs ? 0 : 1;
            float half = spec.Footprint.y * .35f, wide = spec.Footprint.x * .3f;
            Vector3 across = Vector3.Cross(up, heading).normalized;
            for (int row = 0; row <= 1; row++)
            for (int step = row == 0 ? 1 : -4; step <= 4; step++)
            {
                float ahead = half * (step * .25f + row * .083f);
                Vector3 offset = heading * ahead + across * (wide * row);
                leverAll += 2 * ahead * ahead;
                if (!VoxelRay(next + offset + up * climb, -up, climb + Snap, out float front) || front <= .05f) continue;
                if (!VoxelRay(next - offset + up * climb, -up, climb + Snap, out float back) || back <= .05f) continue;
                sum += front + back;
                count += 2;
                // Least squares for the slope along the heading: the ground ahead is higher where its probe is shorter.
                lean += ahead * (back - front);
                lever += 2 * ahead * ahead;
            }
            // Falling: nothing under the middle and not enough of the footprint stands on both sides of it.
            // Spanned is only a gap under the middle: nearly the whole footprint ahead and behind it stands. A machine over
            // a crater as wide as itself sinks into it as before.
            if (hangs && (count == 0 || lever < HeavyControl.SpanShare * leverAll)) return Fall(next, up, dt, found ? distance - climb : float.MaxValue);
            // Landing: the soft following takes over at the speed of the fall instead of stopping it in one frame.
            if (fallSpeed > 0) liftSpeed = -Mathf.Min(fallSpeed, LiftRate);
            fallSpeed = 0;
            float rise = climb - sum / count;
            // What the slope alone lifts the machine on this step is taken at once; only the rest is followed softly.
            // Without it the body hung behind on a climb, in the ground. The slope comes from all probes together and
            // hardly moves when one crosses an edge, so it brings no steps.
            // With few pairs left (a steep bank, an edge) the slope counts for less, and a step that climbs by itself (the
            // drill along its nose) gets none: there the probes say little and the soft following does the work.
            Vector3 moved = next - from;
            float climbed = Vector3.Dot(moved, up);
            float slope = Mathf.Clamp(lean / Mathf.Max(lever, .5f * leverAll, .01f), -MaxLeadSlope, MaxLeadSlope);
            // The same fit shows the slope (#528): enough pairs found ground on both sides.
            fitSlope = lean / Mathf.Max(lever, .01f);
            fitFrame = lever >= .5f * leverAll ? Time.frameCount : -1;
            float lead = Mathf.Abs(climbed) > .05f * moved.magnitude ? 0 : Mathf.Clamp(slope * Vector3.Dot(moved, heading), -LiftRate * dt, LiftRate * dt);
            return next + up * (lead + Mathf.SmoothDamp(0, rise - lead, ref liftSpeed, HeavyControl.LiftTime(Stage.DriveSpeed), LiftRate, dt));
        }

        /// <summary>Visual tilt along the slope from two ground probes under nose and tail (driving, not boring).</summary>
        private void UpdateSlope(Vector3 p, Vector3 up, Vector3 heading, float dt)
        {
            float target;
            // All probes under the footprint say the slope together (least squares in FollowGround): one that crosses the
            // edge of a cell moves it by a fraction. Two probes under nose and tail made the body nod by degrees there.
            if (fitFrame == Time.frameCount) target = Mathf.Clamp(Mathf.Atan(fitSlope) * Mathf.Rad2Deg, -35, 35);
            else
            {
                float half = spec.Footprint.y * .4f;
                if (!GroundHeight(p + heading * half, up, out float front) || !GroundHeight(p - heading * half, up, out float back)) return;
                target = Mathf.Clamp(Mathf.Atan2(front - back, half * 2) * Mathf.Rad2Deg, -35, 35);
            }
            slopeTilt = Mathf.SmoothDampAngle(slopeTilt, target, ref slopeSpeed, HeavyControl.SlopeEase, Mathf.Infinity, dt);
        }

        /// <summary>Slope along the heading from all probes of the last ground following (rise per metre), and the frame it holds for.</summary>
        private float fitSlope;
        private int fitFrame = -1;

        /// <summary>Nose angle of a pose over the local horizon in degrees.</summary>
        private static float PoseTilt(Vector3 up, Quaternion rotation) =>
            Mathf.Asin(Mathf.Clamp(Vector3.Dot(rotation * Vector3.forward, up), -1, 1)) * Mathf.Rad2Deg;

        /// <summary>
        /// Giant drill without its head running: the pitch eases to the ground under the tracks. Measured from the track plane
        /// it has now (two probes under nose and tail, across that plane), so it also works in a steep tunnel, where a probe
        /// from straight above would start in the rock of the roof. A probe that finds nothing counts as ground far below.
        /// </summary>
        private void FollowTracks(Vector3 p, Vector3 up, Vector3 heading, float dt)
        {
            const float above = 2, reach = 4.5f;
            float half = spec.Footprint.y * .4f;
            Quaternion frame = Quaternion.LookRotation(heading, up) * Quaternion.Euler(-Pitch, 0, 0);
            Vector3 forward = frame * Vector3.forward, normal = frame * Vector3.up;
            // Seven probes along the tracks, the slope by least squares: one probe that crosses the edge of a cell moves it
            // by a fraction (two probes under nose and tail made the machine nod by degrees there, #528). Smaller distance
            // = higher ground at that place.
            float lean = 0, lever = 0;
            for (int i = -3; i <= 3; i++)
            {
                if (i == 0) continue;
                float ahead = half * i / 3f;
                VoxelRay(p + forward * ahead + normal * above, -normal, reach, out float distance);
                lean -= ahead * distance;
                lever += ahead * ahead;
            }
            float target = Mathf.Clamp(Pitch + Mathf.Atan(lean / lever) * Mathf.Rad2Deg, -SlopeLimit, SlopeLimit);
            Pitch = Mathf.SmoothDampAngle(Pitch, target, ref pitchSpeed, HeavyControl.SlopeEase, Mathf.Infinity, dt);
        }

        private bool GroundHeight(Vector3 point, Vector3 up, out float height)
        {
            height = 0;
            if (!VoxelRay(point + up * 3, -up, 6, out float distance)) return false;
            height = 3 - distance;
            return true;
        }

        /// <summary>
        /// Solid voxels or non-terrain colliders (buildings, players) right ahead of the footprint in the direction of
        /// motion (forward, backward or sideways: the footprint's extent along that direction).
        /// </summary>
        private bool Blocked(Vector3 p, Vector3 along, Vector3 localUp, Vector3 heading, float step)
        {
            var foot = spec.Footprint;
            Vector3 right = Vector3.Cross(localUp, heading).normalized;
            float extent = Mathf.Abs(Vector3.Dot(along, heading)) * foot.y * .5f + Mathf.Abs(Vector3.Dot(along, right)) * foot.x * .5f;
            float front = extent + HeavyControl.BlockAhead + step;
            Vector3 side = Vector3.Cross(localUp, along).normalized * (Mathf.Abs(Vector3.Dot(along, heading)) * foot.x + Mathf.Abs(Vector3.Dot(along, right)) * foot.y) * HeavyControl.BlockSide;
            for (int h = 0; h < 2; h++)
            {
                Vector3 row = p + localUp * (climb + (h == 0 ? HeavyControl.BlockLow : HeavyControl.BlockHigh)) + along * front;
                if (Solid(row) || Solid(row + side) || Solid(row - side)) return true;
            }
            // Buildings over the whole width of the body, not only on its centre line (QA-035 F-19): a store beside the line
            // but within the tracks did not stop the machine, it drove through the corner.
            Vector3 across = Vector3.Cross(localUp, along);
            if (across.sqrMagnitude < 1e-6f) return false;
            float halfWide = (Mathf.Abs(Vector3.Dot(along, heading)) * foot.x + Mathf.Abs(Vector3.Dot(along, right)) * foot.y) * .5f * HeavyControl.BlockWidth;
            return Physics.BoxCast(p + localUp * 2 + along * (extent + .1f - BlockBox), new Vector3(halfWide, BlockBox, BlockBox),
                along, Quaternion.LookRotation(along, localUp), step + .4f, GroundLayer.BlockerMask, QueryTriggerInteraction.Ignore);
        }

        /// <summary>Half height and half depth of the box that feels for buildings ahead (m).</summary>
        private const float BlockBox = .5f;

        // ------------------------------------------------------------------ bucket-wheel excavator: bench, boom and slew

        /// <summary>
        /// Excavator bench check for this frame (host): digging needs an accepted bench, checked when digging starts and
        /// before every job. The level itself is set or confirmed when work mode is set up (<see cref="Settle"/>).
        /// Returns whether the excavator digs this frame.
        /// </summary>
        private bool UpdateBench(bool wantDig, Vector3 p, Vector3 heading, int rider)
        {
            if (!wantDig)
            {
                if (benchOk || sweep.HasHub) sweep.Break();
                benchOk = false;
                HasHub = false;
                return false;
            }
            // Re-checked at most once per job interval while refused (no probe work every frame).
            if (!benchOk && Time.time >= nextBenchCheck)
            {
                nextBenchCheck = Time.time + BucketWheelSweep.JobInterval;
                benchOk = !StripBench.Refused(Engage(p, heading, false, rider, false));
            }
            return benchOk;
        }

        /// <summary>
        /// Boom of the excavator (host): in work mode Space / C raise and lower the cut over the working level and A / D slew
        /// the boom by hand all the way round, in both patterns; the pendulum swings on its own, frame by frame, while the
        /// wheel runs and nobody slews. In drive mode the boom swings back to straight ahead, the shorter way round.
        /// </summary>
        private void UpdateBoom(bool work, bool movable, DigPattern pattern, VehicleStage stage, float dt)
        {
            sweep.Configure(stage.SlewLimit, stage.SlewRate);
            sweep.Manual = pattern == DigPattern.Manual;
            if (work)
            {
                if (lift != 0) bay.SetAim(kind, HeavyControl.CutHeight(bay.Aim(kind), lift, dt));
                // A / D slew by hand in both patterns (#466); the pendulum only swings while the wheel runs and nobody slews.
                // A stick that is a little off centre while creeping forward must not stop the pendulum.
                if (Mathf.Abs(move.x) > (sweep.Manual ? .01f : PendulumHand)) sweep.Turn(move.x * stage.SlewRate * dt);
                else if (!sweep.Manual && Digging) sweep.Swing(dt);
            }
            else if (movable) sweep.Home(HeavyControl.StowSlewRate * dt);
            bay.SetSlew(kind, sweep.Angle);
        }

        /// <summary>Measures the stand under the tracks and applies the bench decision (level set or kept, or refused).</summary>
        private BenchDecision Engage(Vector3 p, Vector3 heading, bool confirmed, int rider, bool explicitConfirm)
        {
            bench.Assign(bay.WorkLevel(kind));
            Vector3 local = planet.transform.InverseTransformPoint(p);
            Vector3 localHeading = planet.transform.InverseTransformDirection(heading);
            StripBench.Measure(planet.Data, cellSize, local, localHeading, spec.Footprint, climb, climb + Snap + 1, probes);
            float before = bench.Level;
            var decision = bench.Engage(probes, probes.Length, confirmed);
            if (bench.Level != before)
            {
                bay.SetWorkLevel(kind, bench.Level);
                sweep.Break();
            }
            if (decision != shownDecision || explicitConfirm) Report(decision, rider);
            shownDecision = decision;
            return decision;
        }

        private void Report(BenchDecision decision, int rider)
        {
            string key = decision switch
            {
                BenchDecision.SetFirst => "bwe.levelSet",
                BenchDecision.Relevel => "bwe.levelChanged",
                BenchDecision.RefuseNeedsConfirm => "bwe.needsConfirm",
                BenchDecision.RefuseUneven => "bwe.uneven",
                _ => "bwe.levelKept"
            };
            Tell(rider, key, null);
        }

        /// <summary>Message to the rider of this vehicle (the local player or the guest at that seat).</summary>
        private void Tell(int rider, string key, object argument)
        {
            if (miner == null || rider < 0) return;
            if (rider == miner.RiderId)
                miner.Notify(argument == null ? UI.Localization.Text(key) : UI.Localization.Format(key, argument));
            else if (miner.Crew != null) miner.Crew.NoticeTo(rider, key, argument);
        }

        /// <summary>Excavator stopped (parked, load): the slew holds its angle, the next cut starts fresh.</summary>
        private void ResetStrip()
        {
            sweep.Break();
            benchOk = false;
            HasHub = false;
        }

        /// <summary>
        /// One excavator job: the bench must still hold, then the wheel cuts a capsule from the hub of the last cut to where
        /// the slew stands now (pendulum or hand) at the cut height over the level. Cells below the job's level and protected cells stay (<see cref="StripProtected"/>), too hard cells
        /// stay through the gate.
        /// </summary>
        private void DigStrip(Vector3 p, Vector3 heading, VehicleStage stage, int rider)
        {
            nextDig = Time.time + BucketWheelSweep.JobInterval;
            var decision = Engage(p, heading, false, rider, false);
            if (StripBench.Refused(decision))
            {
                benchOk = false;
                Digging = false;
                sweep.Break();
                HasHub = false;
                return;
            }
            jobLevel = bench.Level;
            Vector3 local = planet.transform.InverseTransformPoint(p);
            Vector3 localHeading = planet.transform.InverseTransformDirection(heading);
            var shape = sweep.NextCut(local, localHeading, jobLevel + CutHeight, VehicleUpgrades.ExcavatorBoom, stage.CutRadius, cellSize);
            HubWorld = planet.transform.TransformPoint(sweep.LastHub);
            HasHub = true;
            var gate = new CellGate(planet.Strata, stage.Clearance, stripProtect);
            // Lumps ride round with the wheel; the axis is up × heading, the way the model turns. A job shaves off a thin crescent.
            Vector3 hub = sweep.LastHub / cellSize, hubUp = RadialGravity.Up(hub, Vector3.zero);
            Vector3 boom = hub - local / cellSize, wheel = Vector3.Cross(hubUp, boom);
            if (wheel.sqrMagnitude < 1e-4f) wheel = Vector3.Cross(hubUp, localHeading);
            Enqueue(new ExcavationJob(shape, cargo, in gate)
            {
                Break = new BreakSource(BreakStyle.Wheel, hub, wheel.normalized, stage.CutRadius / cellSize, StripCells)
            }, rider);
        }

        /// <summary>
        /// Cells one job usually takes, for the number of its lumps (effect only): the shaving of the bucket wheel; share of
        /// the maw's sphere that is still rock while it swims on.
        /// </summary>
        private const int StripCells = 80;
        private const float BiteShare = .4f;

        /// <summary>Excavator gate predicate (one delegate for all jobs): protected, or the centre lies below the job's level.</summary>
        private bool StripProtected(Vector3Int cell) =>
            (protectedCell != null && protectedCell(cell)) || !StripBench.MayRemove(cell, jobLevel, cellSize);

        /// <summary>Ramp gate predicate: protected, or outside the 12 × 6 m box standing on the pitched track plane.</summary>
        private bool RampProtected(Vector3Int cell)
        {
            if (protectedCell != null && protectedCell(cell)) return true;
            Vector3 c = ((Vector3)cell + Vector3.one * .5f) * cellSize - rampOrigin;
            float height = Vector3.Dot(c, rampUp);
            return height < 0 || height > RampHeight || Mathf.Abs(Vector3.Dot(c, rampRight)) > RampWidth * .5f;
        }

        // ------------------------------------------------------------------ crystal crawler: resonance pulse

        /// <summary>The pulse may charge: no running job, the pause after the last pulse is over, room in the hold.</summary>
        private bool PulseReady => Time.time >= nextPulse && (job == null || !job.Running) && !Full && miner.Excavations != null;

        /// <summary>Held F charges while the pulse is ready (the legs stand); the release fires (<see cref="Pulse"/>).</summary>
        private void UpdateCharge(float dt)
        {
            if (dig)
            {
                if (!charging && !PulseReady) return;
                charging = true;
                charge = Mathf.Min(charge + dt, HeavyControl.PulseChargeSeconds);
                // Not Digging: that would start swath cuts while charging (the HUD reads Charging instead).
                return;
            }
            // Released: the simulation fires once after the pose is set (charging is cleared there).
            if (charging) charging = false;
        }

        /// <summary>
        /// Release of a charged pulse: a sphere in front of the crawler, its centre a third of the radius above the
        /// ground there, so the crater is about two thirds of the radius deep and ends at the crawler's front.
        /// </summary>
        private void Pulse(Vector3 p, Vector3 up, Vector3 heading, VehicleStage stage, int rider)
        {
            if (!(charge > 0)) return;
            float radius = HeavyControl.PulseRadius(charge, stage);
            charge = 0;
            lastPulse = Time.time;
            nextPulse = Time.time + HeavyControl.PulseCooldown;
            Vector3 ahead = p + heading * (spec.Footprint.y * .5f + radius * HeavyControl.PulseReach);
            Vector3 ground = ahead;
            if (VoxelRay(ahead + up * (radius + climb), -up, radius * 2 + climb, out float distance))
                ground = ahead + up * (radius + climb - distance);
            Vector3 middle = ground + up * (radius * HeavyControl.PulseLift);
            var shape = ExcavationShape.Sphere(planet.transform.InverseTransformPoint(middle) / cellSize, radius / cellSize);
            var gate = new CellGate(planet.Strata, stage.Clearance, protectedCell);
            Enqueue(new ExcavationJob(shape, cargo, in gate)
            {
                // The front of light runs from the crawler through the crater.
                Break = new BreakSource(BreakStyle.Crystal, shape.From - planet.transform.InverseTransformDirection(heading) * shape.Radius,
                    planet.transform.InverseTransformDirection(heading).normalized, shape.Radius * 2)
            }, rider);
        }

        // ------------------------------------------------------------------ leviathan

        /// <summary>Suction buffer for one bite at the largest maw (cells, 1 m³ each), with a margin.</summary>
        private static long SuctionCapacity(VehicleSpec spec)
        {
            float r = Mathf.Max(spec.CutRadius, VehicleUpgrades.MaxCutRadius(spec.Kind));
            return (long)(4.2f * r * r * r + 64) * HarvestInventory.CubicMetre;
        }

        /// <summary>Mass the maw has sent to orbit in this session (HUD, tests).</summary>
        public long SwallowedTotal { get; private set; }
        /// <summary>Leviathan: metres below the surface (negative above it).</summary>
        public float SwimDepth { get; private set; }
        /// <summary>Leviathan: speed along its heading (m/s, momentum).</summary>
        public float SwimSpeed => swimSpeed;

        /// <summary>
        /// The leviathan swims: no ground following and no gravity. The body turns towards the camera, W/S give thrust
        /// with momentum, A/D glide sideways, Space/C rise and sink radially between <see cref="SwimFloor"/> and
        /// <see cref="SwimCeiling"/> above the surface; the layer pattern holds its depth instead. Ground stops it and it
        /// glides along it (<see cref="SwimHull"/>, #579): the way into the rock is eaten. While digging only the head
        /// touches, the body follows through the bites; the maw bites a sphere at its nose, again when the
        /// last bite is to be seen: how much it eats follows from the width of the maw and its speed, not from the bites.
        /// </summary>
        private void Swim(int rider)
        {
            float dt = Time.deltaTime;
            bay.Pose(kind, out var p, out var rotation);
            if (rider < 0 && (job == null || !job.Running))
            {
                Digging = false;
                swimSpeed = sideNow = riseNow = turnNow = cameWith = 0;
                p = ComeDown(p, rotation, dt);
                transform.SetPositionAndRotation(p, rotation);
                return;
            }
            if (!(dt > 0)) return;
            var stage = Stage;
            bool layer = Pattern == DigPattern.Layer;
            Vector3 centre = planet.transform.position;
            Vector3 up = Up(p);
            Vector3 heading = Heading(p, rotation);
            // Turning, gliding aside and rising run up and out like the swimming itself (#528).
            turnNow = HeavyControl.Ramp(turnNow, Mathf.Abs(move.x) > .01f ? move.x * HeavyControl.SwimmerTurnRate : 0, HeavyControl.SwimmerTurnRate, HeavyControl.TurnRamp, dt);
            Digging = dig && miner.Excavations != null && miner.Elevator != null;
            float top = Digging ? stage.DigSpeed : stage.DriveSpeed;
            swimSpeed = HeavyControl.Swim(swimSpeed, move.y, top, dt);
            Vector3 right = Vector3.Cross(up, heading).normalized;
            sideNow = HeavyControl.Ramp(sideNow, strafe * top * HeavyControl.GlideShare, top * HeavyControl.GlideShare, HeavyControl.DriveRamp, dt);
            riseNow = HeavyControl.Ramp(riseNow, layer ? 0 : lift * SwimRise, SwimRise, HeavyControl.DriveRamp, dt);
            Vector3 along = heading * (swimSpeed * dt) + right * (sideNow * dt), climbStep = up * (riseNow * dt);
            FeelGround(p, rotation, along.magnitude + climbStep.magnitude + (Mathf.Abs(turnNow) + SwimPitch * 4) * Mathf.Deg2Rad * dt * spec.Size.z * .5f + .1f);
            float turn = hull.Turn(turnNow * dt, Vector3.up, out var aside);
            if (Mathf.Abs(turn) > 1e-5f) heading = Quaternion.AngleAxis(turn, up) * heading;
            var toBody = Quaternion.Inverse(rotation);
            Vector3 push = hull.Ease(dt) + Vector3.ClampMagnitude(aside, SwimHull.EaseSpeed * dt);
            // Lying on the ground, C does nothing: pressed into it, the body would lose its way on every rise.
            Vector3 wish = along + rotation * hull.Slide(toBody * climbStep);
            Vector3 allowed = rotation * hull.Slide(toBody * wish + push, layer);
            Meet(wish, allowed, top, dt);
            Vector3 next = p + allowed;
            Vector3 n = planet.transform.InverseTransformDirection(next - centre).normalized;
            float ceiling = Vector3.Distance(centre, planet.transform.TransformPoint(n * (planet.Earth.SurfaceRadius(n) + SwimCeiling)));
            float radius = DistanceFromCentre(next);
            if (layer)
            {
                // Layer: the depth chosen with the pattern holds (set now if a save or an older state has none).
                float held = bay.Aim(kind);
                if (!(held > 0)) { held = radius; bay.SetAim(kind, held); }
                radius = held;
            }
            next = centre + (next - centre).normalized * Mathf.Clamp(radius, SwimFloor, ceiling);
            SwimDepth = ceiling - SwimCeiling - DistanceFromCentre(next);
            Vector3 nextUp = Up(next);
            Vector3 nextHeading = Vector3.ProjectOnPlane(heading, nextUp);
            if (nextHeading.sqrMagnitude < 1e-6f) nextHeading = heading;
            nextHeading.Normalize();
            // The nose follows the way the body really takes: it lifts over a hill and does not dip into ground that holds it.
            float climbing = layer ? 0 : Mathf.Clamp((DistanceFromCentre(next) - DistanceFromCentre(p)) / (SwimRise * dt), -1, 1);
            float tilt = (climbing * SwimPitch - slopeTilt) * (1 - Mathf.Exp(-4 * dt));
            slopeTilt -= hull.Turn(-tilt, Vector3.right, out _);
            rotation = Quaternion.LookRotation(nextHeading, nextUp) * Quaternion.Euler(-slopeTilt, 0, 0);
            bay.SetPose(kind, next, rotation);
            transform.SetPositionAndRotation(next, rotation);
            if (Digging && Time.time >= nextDig && (job == null || !job.Running) && BiteShown) Bite(next, rotation, stage, rider);
        }

        private SwimHull hull;

        /// <summary>Speed a leviathan without a rider comes down with, and the gap over the ground from which it does (m/s, m).</summary>
        private const float SwimSink = 6, SwimRest = .75f;

        /// <summary>
        /// Left in the air, the leviathan comes down onto the ground (QA-035 F-11): it used to hang up to 30 m high for good,
        /// out of reach over dug ground. In the rock it stays where it is, that is where it swims. Three rays along the keel,
        /// the nearest ground counts; checked twice a second while it rests.
        /// </summary>
        private Vector3 ComeDown(Vector3 p, Quaternion rotation, float dt)
        {
            if (!(dt > 0) || (Time.time < nextSettle && !sinking)) return p;
            nextSettle = Time.time + .5f;
            if (OnCannonDeck(p, out _)) { sinking = false; return p; }
            Vector3 up = Up(p);
            Vector3 heading = Heading(p, rotation);
            float gap = float.MaxValue;
            for (int i = -1; i <= 1; i++)
            {
                Vector3 from = p + heading * (i * spec.Size.z * .25f) + up * .5f;
                if (Solid(from)) { gap = 0; break; }
                if (VoxelRay(from, -up, ExitDrop, out float below)) gap = Mathf.Min(gap, below - .5f);
            }
            sinking = gap > SwimRest && gap < float.MaxValue;
            if (!sinking) return p;
            p -= up * Mathf.Min(gap, SwimSink * dt);
            bay.SetPose(kind, p, rotation);
            return p;
        }

        private bool sinking;

        /// <summary>Asks the voxels how much room every feeler of the hull has, <paramref name="beyond"/> metres past the skin.</summary>
        private void FeelGround(Vector3 p, Quaternion rotation, float beyond)
        {
            hull ??= new SwimHull(spec.Size);
            for (int i = 0; i < hull.Count; i++)
            {
                var feeler = hull[i];
                if (Digging && !feeler.Head) { hull.Feel(i, float.MaxValue, true); continue; }
                bool hit = VoxelRay(p + rotation * feeler.From, rotation * feeler.Way, feeler.Length + beyond, out float free);
                hull.Feel(i, hit ? free : float.MaxValue, Digging);
            }
        }

        /// <summary>The ground took part of the way: the momentum is lost where hardly any of it is left, and a hard meeting is heard.</summary>
        private void Meet(Vector3 wish, Vector3 allowed, float top, float dt)
        {
            float pace = wish.magnitude / dt;
            if (pace > .1f && allowed.magnitude < wish.magnitude * SwimHeld)
            {
                float held = Mathf.Exp(-dt / HeavyControl.BlockedEase);
                swimSpeed *= held;
                sideNow *= held;
                riseNow *= held;
                // Eating, the wall ahead is the work and no bump.
                if (!Digging && cameWith > BumpPace && Time.time > touchedAt + BumpApart)
                {
                    Bumps++;
                    BumpForce = Mathf.Clamp01(cameWith / Mathf.Max(.1f, top));
                }
                touchedAt = Time.time;
                cameWith = 0;
            }
            else cameWith = Mathf.Max(pace, cameWith * Mathf.Exp(-BumpFade * dt));
        }

        /// <summary>Share of the wanted way below which the leviathan counts as held by the ground.</summary>
        private const float SwimHeld = .3f;

        /// <summary>Cells of the last bite, and until when the next one waits for it to be seen at most (other machines may
        /// keep the ground there busy).</summary>
        private Vector3Int biteMin, biteMax;
        private float biteShownBy;
        private bool BiteShown => Time.time >= biteShownBy || !planet.CutPendingIn(biteMin, biteMax);

        /// <summary>A bite takes plants along if it comes this close (m) below the untouched surface over its middle (slopes).</summary>
        private const float PlantMargin = 4;

        /// <summary>
        /// One bite of the maw: a sphere at the nose, booked into the suction buffer, sent to orbit when it ends. The plants
        /// in it fall into the mouth first (no yield, like every plant a vehicle runs over).
        /// </summary>
        private void Bite(Vector3 p, Quaternion rotation, VehicleStage stage, int rider)
        {
            nextDig = Time.time + DigInterval;
            float radius = stage.CutRadius > 0 ? stage.CutRadius : spec.CutRadius;
            Vector3 mouth = p + rotation * Vector3.forward * (spec.Size.z * .5f) + rotation * Vector3.up * (spec.Size.y * .5f);
            Vector3 local = planet.transform.InverseTransformPoint(mouth);
            var shape = ExcavationShape.Sphere(local / cellSize, radius / cellSize);
            var gate = new CellGate(planet.Strata, stage.Clearance, protectedCell);
            var bite = new ExcavationJob(shape, cargo, in gate)
            {
                Break = new BreakSource(BreakStyle.Maw, shape.From, planet.transform.InverseTransformDirection(rotation * Vector3.forward).normalized,
                    shape.Radius, Mathf.CeilToInt(shape.Volume * BiteShare))
            };
            // Deep below, the forest above stays (same rule as VehicleBay.CrushPlants). Only host and solo bite at all.
            if (!bite.FullyRefused && local.magnitude + radius + PlantMargin >= planet.Earth.SurfaceRadius(local.normalized))
                miner.SwallowPlants(mouth, radius, mouth);
            biteMin = bite.Min;
            biteMax = bite.Max;
            Enqueue(bite, rider);
        }

        /// <summary>
        /// Orbit suction: the buffer goes straight up (contracts, bonus and quota count, no volume credits, B-06). Every
        /// swallowed cell is booked exactly once: the scheduler finishes running bites before a save.
        /// </summary>
        private void Swallow()
        {
            if (!spec.OrbitSuction || cargo.Amount == 0 || miner == null || !miner.Elevator) return;
            SwallowedTotal += ExcavationScheduler.DeliverAll(cargo, miner.Elevator.Freight);
            Bitten();
        }

        /// <summary>A bite went down (host: its mass is delivered; guest: the first note of it came in). Presentation only.</summary>
        private void Bitten()
        {
            float since = Time.time - lastBite;
            if (since < LongestBite) biteEvery = Mathf.Lerp(biteEvery, Mathf.Max(DigInterval, since), .5f);
            lastBite = Time.time;
            Bites++;
            gullet += (1 - gullet) * BiteFill;
        }

        // ------------------------------------------------------------------ digging (borer, crawler swath)

        private void Dig(Vector3 p, Quaternion rotation, Vector3 up, Vector3 heading, Vector3 centre, VehicleStage stage, int rider)
        {
            nextDig = Time.time + DigInterval;
            float radius = stage.CutRadius > 0 ? stage.CutRadius : spec.CutRadius;
            Vector3 from, to;
            Predicate<Vector3Int> protect = protectedCell;
            if (spec.Dig == VehicleDig.Tunnel)
            {
                Vector3 forward = rotation * Vector3.forward, localUp = rotation * Vector3.up;
                if (RampMode && stage.RampProfile)
                {
                    // Ramp profile: one capsule round the 12 × 6 m box section, clipped to the box by the predicate;
                    // the box floor is the pitched track plane, so the ramp descends evenly at the pitch.
                    Vector3 axis = p + localUp * (RampHeight * .5f);
                    float half = RampWidth * .5f, mid = RampHeight * .5f;
                    radius = Mathf.Sqrt(half * half + mid * mid) + .1f;
                    from = axis - forward * (spec.Footprint.y * .5f);
                    to = axis + forward * (spec.Footprint.y * .5f + mid);
                    rampOrigin = planet.transform.InverseTransformPoint(p);
                    rampUp = planet.transform.InverseTransformDirection(localUp).normalized;
                    rampRight = planet.transform.InverseTransformDirection(Vector3.Cross(localUp, forward)).normalized;
                    protect = rampProtect;
                }
                else
                {
                    // Bore along the pitched axis. The tube floor lies exactly at the tracks (cells below keep their
                    // centres outside), so a level bore stays level and a pitched one descends or climbs at its pitch.
                    // The round face ends just ahead of the head (HeavyControl.BoreFace): what is cut further ahead
                    // is floor at the old pitch, which the machine has to drive off before a new pitch shows (#464).
                    // It used to reach 13 m ahead of the middle, so lifting the nose took five seconds to do anything.
                    Vector3 axis = p + localUp * radius;
                    from = axis - forward * (spec.Size.z * .5f);
                    to = axis + forward * HeavyControl.BoreFace(spec.Size.z * .5f, radius);
                }
            }
            else
            {
                // Crystal crawler: a dissolving swath right ahead from its field floor up (half of it below the legs at first).
                Vector3 floor = centre + up * floorRadius;
                Vector3 middle = floor + heading * (spec.Size.z * .5f + radius) + up * radius;
                float length = stage.CutLength > 0 ? stage.CutLength : spec.Size.x + 5;
                Vector3 right = Vector3.Cross(up, heading).normalized * (length * .5f);
                from = middle - right;
                to = middle + right;
            }
            var shape = new ExcavationShape(planet.transform.InverseTransformPoint(from) / cellSize,
                planet.transform.InverseTransformPoint(to) / cellSize, radius / cellSize);
            var gate = new CellGate(planet.Strata, stage.Clearance, protect);
            // Most of the shape is the tunnel behind the machine: only a slab about one metre thick is new each time.
            float radiusCells = RampMode && stage.RampProfile ? RampHeight * .5f / cellSize : shape.Radius;
            var look = spec.Dig == VehicleDig.Tunnel
                ? new BreakSource(BreakStyle.Auger, shape.To, (shape.To - shape.From).normalized, radiusCells,
                    Mathf.CeilToInt(Mathf.PI * radiusCells * radiusCells))
                : new BreakSource(BreakStyle.Crystal, shape.From, (shape.To - shape.From).normalized, (shape.To - shape.From).magnitude,
                    Mathf.CeilToInt((shape.To - shape.From).magnitude * radiusCells * 2));
            Enqueue(new ExcavationJob(shape, cargo, in gate) { Break = look }, rider);
        }

        /// <summary>
        /// Queues a job; a job whose every cell is too hard is not queued and the rider is told once ("too hard",
        /// with the hardness class at the middle of the cut).
        /// </summary>
        private void Enqueue(ExcavationJob next, int rider)
        {
            if (next.FullyRefused)
            {
                TooHard = true;
                Stalls++;
                LastMined = 0;
                LastRefused = 0;
                var shape = next.Shape;
                var middle = Vector3Int.FloorToInt((shape.From + shape.To) * .5f);
                HardestRefused = planet.Strata != null ? Mathf.Max(Hardness + 1, StrataMap.Hardness(planet.Strata.At(middle))) : Hardness + 1;
                if (!wasTooHard) Tell(rider, "heavy.tooHard", HardestRefused);
                wasTooHard = true;
                return;
            }
            jobRider = rider;
            next.Ended += jobEnded;
            job = next;
            if (!miner.Excavations.Enqueue(next) && job == next)
            {
                next.Ended -= jobEnded;
                job = null;
            }
        }

        private void OnJobEnded(ExcavationJob ended)
        {
            ended.Ended -= jobEnded;
            if (ended == job) job = null;
            biteShownBy = Time.time + VoxelPlanet.CutHoldSeconds;
            LastMined = ended.Mined;
            if (ended.Mined > 0) cutUntil = Time.time + GuestShowSeconds;
            LastRefused = ended.Refused;
            HardestRefused = ended.Refused > 0 ? ended.HardestRefused : 0;
            // A cut that reaches from the soft tunnel behind into a harder layer is queued (its box is not refused as a whole)
            // and ends without a cell: that is "too hard" just the same (QA-035 F-12). One cell taken ends it.
            TooHard = ended.Mined == 0 && ended.Refused > 0;
            if (TooHard)
            {
                Stalls++;
                if (!wasTooHard) Tell(jobRider, "heavy.tooHard", Mathf.Max(Hardness + 1, HardestRefused));
            }
            wasTooHard = TooHard;
            NoteWater(ended);
            Swallow();
        }

        private int jobRider;
        private bool toldWater;

        /// <summary>A cut that took nothing because the ground there holds water back (#556): the rider is told once.</summary>
        private void NoteWater(ExcavationJob ended)
        {
            if (ended.Mined > 0) { toldWater = false; return; }
            if (toldWater || ended.State != ExcavationState.Finished || !miner) return;
            var shape = ended.Shape;
            if (!miner.IsWaterLocked(Vector3Int.FloorToInt(shape.To)) &&
                !miner.IsWaterLocked(Vector3Int.FloorToInt((shape.From + shape.To) * .5f))) return;
            toldWater = true;
            Tell(jobRider, "tool.waterLocked", 0);
        }

        private void CancelJob()
        {
            var running = job;
            job = null;
            if (running == null) return;
            running.Ended -= jobEnded;
            running.Cancel();
            Swallow();
        }

        private void KeepUnloading()
        {
            if (Time.time < nextUnload) return;
            nextUnload = Time.time + UnloadInterval;
            if (cargo.Amount == 0 || miner.Beams == null) { Unloading = false; return; }
            if (miner.Beams.Feed(cargo, transform.position, spec.UnloadRange) > 0) unloadIdleSince = Time.time;
            else if (Time.time - unloadIdleSince > UnloadIdle) Unloading = false;
        }

        // ------------------------------------------------------------------ guest replica

        private void Follow()
        {
            bay.Pose(kind, out var p, out var r);
            Digging = false;
            // Poses come ten times a second: shown like the crew's figures, on an even way from one to the next (#473, #529).
            guestPose.Follow(p, r, Time.time, out var shownPlace, out var shownTurn);
            transform.SetPositionAndRotation(shownPlace, shownTurn);
        }

        private Core.PoseBuffer guestPose;

        // ------------------------------------------------------------------ rider and camera

        private void Seat()
        {
            seated = true;
            player.Seated = true;
            eyesHome = eyes.localPosition;
            lookYaw = 0;
            viewHeadingSet = false;
            cameraDistance = -1;
            pivotShift = 0;
            miner.Notify(UI.Localization.Format("heavy.boarded", spec.Name));
        }

        private void Release(bool climbDown)
        {
            seated = false;
            guestCharge = 0;
            // The next boarding reads the pitch from the pose again, also for the same rider.
            lastRider = -1;
            if (player) player.Seated = false;
            if (eyes) eyes.localPosition = eyesHome;
            if (profile.Steering == Steering.Swimmer) Shader.SetGlobalVector(FloraEyeId, Vector4.zero);
            if (!climbDown || miner == null) return;
            ExitPose(out var exit, out var facing);
            miner.Place(Station.CrewLocation.Planet, exit, facing);
        }

        /// <summary>Gap between the machine and the place its rider gets off at, the figure's middle over the ground there, and how far down ground is looked for (m).</summary>
        private const float ExitGap = 2.5f, ExitStand = 1.2f, ExitDrop = 80;
        /// <summary>Heights over the machine's foot from which the ground beside it is looked for: the way it came down may lie higher, a low tunnel lower.</summary>
        private static readonly float[] ExitHeights = { 3, 1.3f, 5 };

        /// <summary>
        /// Where the rider stands after getting off (QA-035 F-09 to F-11, F-13): on the ground behind the machine (the driven
        /// or dug way), else beside it, else in the leviathan's last bite, else in front; each only with room for the whole
        /// figure in the rock and no building in it. The ground is looked for, so nobody is put into a rising tunnel floor
        /// or dropped from a flying machine. Only if nothing is free: on the roof, as before. Also the pose a save stores for
        /// a rider (the seat lies inside the machine).
        /// </summary>
        public void ExitPose(out Vector3 position, out Quaternion rotation)
        {
            Vector3 p = transform.position;
            Vector3 up = Up(p);
            // B-20 b: never a zero heading (the old fallback crossed up with world x, zero where up is world x).
            Vector3 heading = Logistics.PlatformLowering.SafeHeading(up, transform.forward, transform.up);
            Vector3 right = Vector3.Cross(up, heading);
            Vector2 size = spec.Footprint;
            rotation = Quaternion.LookRotation(heading, up);
            if (Stand(p - heading * (size.y * .5f + ExitGap), up, out position)) return;
            if (Stand(p - right * (size.x * .5f + ExitGap), up, out position)) return;
            if (Stand(p + right * (size.x * .5f + ExitGap), up, out position)) return;
            // Sunk straight down, the leviathan lies in uncut rock: the free space is what its maw bit last.
            if (spec.OrbitSuction && Stand(p + transform.forward * (spec.Size.z * .5f) + transform.up * (spec.Size.y * .5f), up, out position)) return;
            if (Stand(p + heading * (size.y * .5f + ExitGap), up, out position)) return;
            position = p + transform.up * (bodyHeight + 1.5f);
        }

        /// <summary>A place to stand on the ground at or below a point beside the machine; false if rock, a building or no ground is there.</summary>
        private bool Stand(Vector3 beside, Vector3 up, out Vector3 exit)
        {
            exit = default;
            // On the cannon deck the deck is the ground (F-17): the voxels lie under its slab.
            if (OnCannonDeck(beside + up * .5f, out var deck))
            {
                exit = deck + up * ExitStand;
                return !Physics.CheckCapsule(exit - up * .5f, exit + up * .5f, .45f, Planets.Placement.GroundLayer.BlockerMask, QueryTriggerInteraction.Ignore);
            }
            for (int i = 0; i < ExitHeights.Length; i++)
            {
                Vector3 from = beside + up * ExitHeights[i];
                if (Solid(from)) continue;
                if (!VoxelRay(from, -up, ExitDrop, out float below)) return false;
                Vector3 at = from - up * (below - ExitStand);
                if (Solid(at) || Solid(at + up * .9f)) continue;
                if (Physics.CheckCapsule(at - up * .5f, at + up * .5f, .45f, Planets.Placement.GroundLayer.BlockerMask, QueryTriggerInteraction.Ignore)) return false;
                exit = at;
                return true;
            }
            return false;
        }

        /// <summary>
        /// The rider sits on the roof (or the model's seat anchor); the camera orbits behind along the view (round the
        /// camera anchor if the model has one), pulled in by terrain at once and let out again at <see cref="CameraEase"/>.
        /// In a tunnel lower than that point the camera turns round one further down towards the body (<see cref="FreePivot"/>).
        /// Tracks: the view turns with the body. Walker and swimmer: the view keeps its own heading in the world and the body
        /// turns towards it.
        /// </summary>
        private void PlaceRider()
        {
            Vector3 up = Up(transform.position);
            float yaw = player.TakeYaw();
            Vector3 heading = Vector3.ProjectOnPlane(transform.forward, up);
            if (heading.sqrMagnitude < 1e-6f) heading = Vector3.ProjectOnPlane(transform.up, up);
            if (heading.sqrMagnitude < 1e-6f) return;
            heading.Normalize();
            // Excavator: the view turns with the superstructure, so the wheel stays in front all the way round.
            if (slewRig) heading = Quaternion.AngleAxis(slewRig.ShownSlew, up) * heading;
            if (profile.Steering == Steering.Tracks) lookYaw = Mathf.Repeat(lookYaw + yaw, 360);
            else
            {
                if (!viewHeadingSet) { viewHeading = heading; viewHeadingSet = true; }
                Vector3 view = Vector3.ProjectOnPlane(Quaternion.AngleAxis(yaw, up) * viewHeading, up);
                viewHeading = view.sqrMagnitude > 1e-6f ? view.normalized : heading;
                lookYaw = Vector3.SignedAngle(heading, viewHeading, up);
            }
            var rotation = Quaternion.AngleAxis(lookYaw, up) * Quaternion.LookRotation(heading, up);
            // The suspension carries the body, and the view with it: jolts of the chassis reach neither (#526). The wheel's
            // anchors lie on its superstructure, which is sprung already.
            Vector3 sprung = bay.SprungLift(kind);
            Vector3 roof = transform.position + transform.up * (bodyHeight + SeatRise) + sprung;
            Vector3 seat = seatAnchor ? seatAnchor.position + up * SeatRise : roof;
            player.transform.SetPositionAndRotation(seat, rotation);
            float distance = spec.Dig == VehicleDig.Strip ? ExcavatorCamera : Mathf.Max(spec.Size.z, spec.Size.y) * 1.1f + 6;
            Vector3 pivotLocal = player.transform.InverseTransformPoint(cameraAnchor ? cameraAnchor.position + (slewRig ? Vector3.zero : sprung) : roof);
            // Without an anchor of its own the camera stays over the roof, also when the rider sits in a cab below it.
            if (!cameraAnchor) pivotLocal += eyesHome + Vector3.up * 1.5f;
            Vector3 wanted = player.transform.TransformPoint(pivotLocal);
            Vector3 back = player.transform.rotation * (eyes.localRotation * Vector3.back);
            // The swimmer eats its way through rock: its view has rules of its own (#579).
            if (profile.Steering == Steering.Swimmer) { PlaceSwimView(wanted, back, distance); return; }
            Vector3 pivot = FreePivot(wanted);
            pivotLocal = player.transform.InverseTransformPoint(pivot);
            float wall = float.MaxValue;
            if (Physics.SphereCast(pivot, .4f, back, out var hit, distance, GroundLayer.GroundMask & ~(1 << 2), QueryTriggerInteraction.Ignore))
                wall = hit.distance;
            if (wall < float.MaxValue) distance = Mathf.Max(1, wall - CameraBack);
            // Never through a wall, but no jump either: ground that passes behind the camera moves the hit from frame to
            // frame, so the camera is damped towards a point well short of it and only held to the wall itself (the cast
            // is 0.4 m wide, which leaves that much room).
            if (cameraDistance < 0) cameraDistance = distance;
            else
            {
                float eased = Mathf.SmoothDamp(cameraDistance, distance, ref cameraSpeed, distance < cameraDistance ? CameraPull : CameraRelease);
                float limit = wall < float.MaxValue ? Mathf.Max(1, wall + CameraSlack) : distance;
                if (eased > limit) { eased = limit; cameraSpeed = Mathf.Min(cameraSpeed, 0); }
                cameraDistance = Mathf.Min(eased, cameraDistance + CameraEase * Time.deltaTime);
            }
            eyes.localPosition = pivotLocal + eyes.localRotation * Vector3.back * cameraDistance;
        }

        /// <summary>Speed (m/s) at which the rider's camera moves out again after terrain pulled it in.</summary>
        private const float CameraEase = 20;
        /// <summary>Steps of the search from the camera point towards the body, and the free space it needs (m).</summary>
        private const int PivotSteps = 8;
        private const float PivotClearance = .8f;
        /// <summary>Shown camera distance (negative: none yet) and how far its centre has slid towards the body (0 … 1).</summary>
        private float cameraDistance = -1, pivotShift, cameraSpeed;
        /// <summary>Seconds the camera takes towards a nearer wall and back out, and how far past the cast's stop it may lag (m).</summary>
        private const float CameraPull = .2f, CameraRelease = .4f, CameraSlack = .15f, CameraBack = 1;

        /// <summary>
        /// The point the camera turns round: <paramref name="wanted"/>, or the nearest free point on the way from there to
        /// the middle of the body, which moves in its own tunnel. Asks the voxels, not the colliders: a cast that starts in
        /// rock hits nothing. All rock: the wanted point.
        /// </summary>
        private Vector3 FreePivot(Vector3 wanted)
        {
            Vector3 body = transform.position + transform.up * (spec.Size.y * .5f);
            float shift = 0;
            if (Cramped(wanted))
            {
                int step = 1;
                while (step <= PivotSteps && Cramped(Vector3.Lerp(wanted, body, step / (float)PivotSteps))) step++;
                if (step > PivotSteps) { pivotShift = 0; return wanted; }
                float blocked = (step - 1) / (float)PivotSteps;
                shift = step / (float)PivotSteps;
                // Finer than the steps: the camera follows the ceiling instead of jumping from step to step.
                for (int i = 0; i < 4; i++)
                {
                    float middle = (blocked + shift) * .5f;
                    if (Cramped(Vector3.Lerp(wanted, body, middle))) blocked = middle;
                    else shift = middle;
                }
            }
            // Down at once, up again gently, unless the way up leads through rock.
            float length = Mathf.Max(1, Vector3.Distance(wanted, body));
            float eased = Mathf.Max(shift, pivotShift - CameraEase / length * Time.deltaTime);
            pivotShift = eased > shift && Cramped(Vector3.Lerp(wanted, body, eased)) ? shift : eased;
            return Vector3.Lerp(wanted, body, pivotShift);
        }

        private static readonly int FloraEyeId = Shader.PropertyToID("_PH_FloraEye");
        /// <summary>Plants nearer to the swimmer's eye than this are not drawn (m): its camera passes through forests.</summary>
        private const float FloraEyeRadius = 7;

        /// <summary>Terrain and the ruins of the coast: what stops the swimmer's boom.</summary>
        private static int SwimWalls => (GroundLayer.GroundMask | 1 << PhysicsLayers.Structure) & ~(1 << 2);

        /// <summary>
        /// Where the centre of the swimmer's camera has moved from the point over the back: metres ahead towards the head and
        /// metres down towards the spine; the rest of a jump that is still being evened out (world, m).
        /// </summary>
        private float viewAhead, viewDown;
        private Vector3 viewRest;
        /// <summary>Speed at which the centre returns to its place over the back (m/s), the room it needs there (m), and seconds a jump takes.</summary>
        private const float ViewReturn = 10, ViewReturnRoom = 2, ViewSettle = .25f;
        /// <summary>Room the swimmer's eye keeps to the ground (m), and the grid of the search for a free centre.</summary>
        private const float EyeRoom = .5f;
        private const int ViewAheadSteps = 8, ViewDownSteps = 7;

        /// <summary>
        /// The view of the leviathan's rider (#579): centre and eye always lie in the open, on the side of the ground where the
        /// body is. The centre stands over the back; where there is no room (a low tunnel, the first bites of a dive) it moves
        /// down towards the spine and ahead to the head, round which the maw has cleared the rock. From there walls, voxels
        /// and ruins pull the boom in and let it out again.
        /// </summary>
        private void PlaceSwimView(Vector3 wanted, Vector3 back, float boom)
        {
            Vector3 pivot = SwimCentre(wanted);
            float wall = float.MaxValue;
            if (Physics.SphereCast(pivot, .4f, back, out var hit, boom, SwimWalls, QueryTriggerInteraction.Ignore)) wall = hit.distance;
            // A bite is rock in the picture for a moment longer than in the voxels, and a cast that starts inside a collider
            // hits nothing: the voxels stop the boom as well.
            if (VoxelRay(pivot, back, boom, out float rock)) wall = Mathf.Min(wall, rock);
            float target = Foreseen(pivot, back, wall < float.MaxValue ? Mathf.Max(0, wall - CameraBack) : boom);
            float limit = wall < float.MaxValue ? Mathf.Max(0, wall - EyeRoom) : boom;
            if (cameraDistance < 0) cameraDistance = target;
            else
            {
                float eased = Mathf.SmoothDamp(cameraDistance, target, ref cameraSpeed, target < cameraDistance ? CameraPull : CameraRelease);
                if (eased > limit) { eased = limit; cameraSpeed = Mathf.Min(cameraSpeed, 0); }
                cameraDistance = Mathf.Max(0, Mathf.Min(eased, cameraDistance + CameraEase * Time.deltaTime));
            }
            // Ground beside the boom: the eye keeps clear of it as well.
            while (cameraDistance > 0 && Cramped(pivot + back * cameraDistance, EyeRoom)) cameraDistance = Mathf.Max(0, cameraDistance - EyeRoom);
            Vector3 eye = pivot + back * cameraDistance;
            eyes.position = eye;
            Shader.SetGlobalVector(FloraEyeId, new Vector4(eye.x, eye.y, eye.z, FloraEyeRadius));
        }

        /// <summary>How far below the centre the ground already shortens the boom (m), and the lines looked along in between.</summary>
        private const float ForeseeDepth = 16;
        private const int ForeseeLines = 8;

        /// <summary>
        /// The boom gets shorter before the ground closes behind a diving body: lines below the boom find the edge it is about
        /// to sink behind, the nearer they lie the more they count. Without this the eye went from 70 m to the wall of the
        /// crater in one frame.
        /// </summary>
        private float Foreseen(Vector3 pivot, Vector3 back, float length)
        {
            Vector3 up = Up(pivot);
            float shortest = length;
            for (int i = 1; i < ForeseeLines; i++)
            {
                float share = i / (float)ForeseeLines;
                Vector3 from = pivot - up * (share * ForeseeDepth);
                // Sunk into the ground below the centre: as if the wall stood right there.
                if (VoxelRay(from, back, length, out float free))
                    shortest = Mathf.Min(shortest, Mathf.Lerp(Mathf.Max(0, free - CameraBack), length, share));
            }
            return shortest;
        }

        /// <summary>
        /// A free centre for the swimmer's camera. It keeps the place it has as long as there is room, returns to its place over
        /// the back only where there is plenty, and takes the nearest free place when the rock closes in.
        /// </summary>
        private Vector3 SwimCentre(Vector3 wanted)
        {
            Vector3 ahead = transform.forward, down = -transform.up, spine = transform.position + transform.up * (spec.Size.y * .5f);
            float most = Mathf.Max(1, spec.Size.z * .5f - 4 - Vector3.Dot(wanted - spine, ahead));
            float deepest = Mathf.Max(1, Vector3.Dot(spine - wanted, down));
            Vector3 At(float a, float d) => wanted + ahead * a + down * d;
            if (cameraDistance < 0) { viewAhead = viewDown = 0; viewRest = default; }
            Vector3 before = At(viewAhead, viewDown);
            float step = ViewReturn * Time.deltaTime, nearer = Mathf.Max(0, viewAhead - step), higher = Mathf.Max(0, viewDown - step);
            if (nearer < viewAhead && !Cramped(At(nearer, viewDown), ViewReturnRoom)) viewAhead = nearer;
            if (higher < viewDown && !Cramped(At(viewAhead, higher), ViewReturnRoom)) viewDown = higher;
            if (Cramped(At(viewAhead, viewDown)))
            {
                float bestAhead = -1, bestDown = 0, best = float.MaxValue;
                for (int i = 0; i <= ViewAheadSteps; i++)
                    for (int k = 0; k <= ViewDownSteps; k++)
                    {
                        float a = most * i / ViewAheadSteps, d = deepest * k / ViewDownSteps;
                        float cost = Mathf.Abs(a - viewAhead) + Mathf.Abs(d - viewDown) + .25f * (a + d);
                        if (cost >= best || Cramped(At(a, d))) continue;
                        best = cost;
                        bestAhead = a;
                        bestDown = d;
                    }
                // No room along the whole body (a save from the time it swam through rock): from above until it has eaten itself free.
                if (bestAhead < 0) { viewRest = default; return OpenOver(wanted); }
                // Finer than the grid: the centre follows the ceiling instead of jumping from step to step.
                float shutAhead = viewAhead, shutDown = viewDown;
                for (int i = 0; i < 4; i++)
                {
                    float a = (shutAhead + bestAhead) * .5f, d = (shutDown + bestDown) * .5f;
                    if (Cramped(At(a, d))) { shutAhead = a; shutDown = d; }
                    else { bestAhead = a; bestDown = d; }
                }
                viewAhead = bestAhead;
                viewDown = bestDown;
                viewRest += before - At(viewAhead, viewDown);
            }
            // A jump is evened out as far as the way there is open.
            viewRest *= Mathf.Exp(-Time.deltaTime / ViewSettle * 3);
            Vector3 centre = At(viewAhead, viewDown);
            float rest = viewRest.magnitude;
            if (rest < .01f) { viewRest = default; return centre; }
            Vector3 way = viewRest / rest;
            if (VoxelRay(centre, way, rest + PivotClearance, out float free)) rest = Mathf.Max(0, free - PivotClearance);
            while (rest > 0 && Cramped(centre + way * rest)) rest = Mathf.Max(0, rest - EyeRoom);
            viewRest = way * rest;
            return centre + viewRest;
        }

        /// <summary>The first point straight above with room for the camera.</summary>
        private Vector3 OpenOver(Vector3 from)
        {
            Vector3 up = Up(from), n = planet.transform.InverseTransformDirection(up);
            float top = Mathf.Max(0, planet.Earth.SurfaceRadius(n) + SwimCeiling - DistanceFromCentre(from));
            for (float t = 0; t < top; t++)
                if (!Cramped(from + up * t, ViewReturnRoom)) return from + up * t;
            return from + up * top;
        }

        /// <summary>Rock at the point or right beside it.</summary>
        private bool Cramped(Vector3 at, float room = PivotClearance)
        {
            Vector3 up = transform.up * room, right = transform.right * room, ahead = transform.forward * room;
            return Solid(at) || Solid(at + up) || Solid(at - up) || Solid(at + right) || Solid(at - right) || Solid(at + ahead) || Solid(at - ahead);
        }

        private void SetFocus(bool on)
        {
            if (on == focused) return;
            focused = on;
            if (on) VoxelPlanet.AddFocus(transform);
            else VoxelPlanet.RemoveFocus(transform);
        }

        // ------------------------------------------------------------------ voxel helpers

        private Vector3 Up(Vector3 world) => RadialGravity.Up(world, planet.transform.position);

        private float DistanceFromCentre(Vector3 world) => Vector3.Distance(world, planet.transform.position);

        private bool Solid(Vector3 world)
        {
            Vector3 local = planet.transform.InverseTransformPoint(world) / planet.CellSize;
            return planet.Data.IsSolid(Vector3Int.FloorToInt(local));
        }

        /// <summary>Ray on the voxel data (world units); distance along the ray to the face of the first solid cell, 0 inside rock.</summary>
        private bool VoxelRay(Vector3 origin, Vector3 direction, float maxDistance, out float distance)
        {
            Vector3 localOrigin = planet.transform.InverseTransformPoint(origin);
            Vector3 localDirection = planet.transform.InverseTransformDirection(direction).normalized;
            if (!planet.TryVoxelRay(localOrigin, localDirection, maxDistance, out var point, out _, out var cell))
            {
                distance = maxDistance;
                return false;
            }
            // The exact face of the cell, not the 0.2 m step the ray found it with (see HeavyControl.CellEntry).
            float size = planet.CellSize;
            distance = HeavyControl.CellEntry(localOrigin / size, localDirection, cell, Vector3.Dot(point - localOrigin, localDirection) / size) * size;
            return true;
        }

        private void OnDestroy()
        {
            CancelJob();
            SetFocus(false);
            if (seated && player) player.Seated = false;
            if (seated && profile.Steering == Steering.Swimmer) Shader.SetGlobalVector(FloraEyeId, Vector4.zero);
        }
    }
}
