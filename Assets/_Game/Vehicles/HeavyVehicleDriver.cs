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
    /// Without ground below it falls along gravity. While digging (F or LMB held) it enqueues one capsule job every
    /// <see cref="DigInterval"/> seconds (the bucket-wheel excavator every <see cref="BucketWheelSweep.JobInterval"/>)
    /// into the shared <see cref="ExcavationScheduler"/>; every removed cell is booked into the cargo hold, a full hold
    /// stops the digging. Every job passes the cell gate of the vehicle's stage (layer hardness, heart, protection); a
    /// job that could cut nothing is not queued and the rider hears "too hard". E near a beam hopper unloads the hold.
    /// The bucket-wheel excavator keeps a fixed working level (<see cref="StripBench"/>) and slews its wheel
    /// (<see cref="BucketWheelSweep"/>). The host (or solo game) simulates; a guest rider sends its input
    /// (<c>vehicle_drive</c>) and its machine shows the replicated pose. The local rider sits on the roof (or the
    /// model's seat anchor) with a third-person camera.
    /// </summary>
    public sealed class HeavyVehicleDriver : MonoBehaviour
    {
        public const float DigInterval = .25f;
        /// <summary>Tunnel borer pitch: degrees per second on Space / C, limits, and the pitch after boarding (nose down).</summary>
        public const float PitchRate = 25, MinPitch = -45, MaxPitch = 30, DefaultPitch = -20;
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
        private const float Climb = 1.6f, Snap = .7f, Gravity = 9.81f, MaxFall = 14, TurnRate = 45, LiftRate = 8;
        private const float RemoteTimeout = .6f, SendInterval = .1f, UnloadInterval = .25f, UnloadIdle = 3;

        private VehicleBay bay;
        private VehicleKind kind;
        private VehicleSpec spec;
        private VoxelPlanet planet;
        private HarvestInventory cargo;
        private float bodyHeight, cellSize = 1;
        /// <summary>Highest step the vehicle walks up: tracks 1.6 m, the excavator 2.0 m, the crystal crawler's legs 3.5 m.</summary>
        private float climb = Climb;
        private EarthMining miner;
        private RadialPlayer player;
        private Transform eyes;
        private Transform seatAnchor, cameraAnchor;
        private Predicate<Vector3Int> protectedCell;
        /// <summary>Gate predicates created once (no closure per job): excavator level rule and ramp box.</summary>
        private Predicate<Vector3Int> stripProtect, rampProtect;
        private Action<ExcavationJob> jobEnded;
        private ExcavationJob job;

        private Vector2 move, remoteMove, sentMove;
        private float lift, remoteLift, sentLift;
        private bool dig, remoteDig, sentDig;
        private float remoteUntil, nextSend, nextDig, nextSettle, nextUnload, unloadIdleSince, autopilotUntil, nextBenchCheck;
        private Vector3 autopilot;
        private bool autopilotDig;
        private float fallSpeed, slopeTilt, floorRadius;
        private bool floorSet, wasFull, seated, focused, wasTooHard;
        private int lastRider = -1;
        private Vector3 eyesHome;
        private float lookYaw;

        // Bucket-wheel excavator: bench, slew, probes (created once), the level of the running job, confirmation timer.
        private readonly StripBench bench = new StripBench();
        private readonly BucketWheelSweep sweep = new BucketWheelSweep();
        private readonly float[] probes = new float[StripBench.ProbeCount];
        private float jobLevel, confirmHeld;
        private bool confirmTried, benchOk;
        private BenchDecision shownDecision = BenchDecision.Keep;
        // Ramp box of the running tunnel job (planet-local metres).
        private Vector3 rampOrigin, rampRight, rampUp;

        /// <summary>Bore pitch of the tunnel borer in degrees (nose up positive).</summary>
        public float Pitch { get; private set; } = DefaultPitch;
        /// <summary>Digging this frame (dig held, hold not full, excavator: bench accepted).</summary>
        public bool Digging { get; private set; }
        /// <summary>Feeding the hold into nearby beam hoppers.</summary>
        public bool Unloading { get; private set; }
        public bool Full => cargo.Free < HarvestInventory.CubicMetre;
        public HarvestInventory Cargo => cargo;
        public VehicleSpec Spec => spec;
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

        // ------------------------------------------------------------------ HUD state (host decides, guests see level and slew)

        /// <summary>Current upgrade stage of this vehicle type.</summary>
        public VehicleStage Stage => bay != null ? VehicleUpgrades.Stage(kind, bay.Level(kind)) : VehicleUpgrades.Stage(kind, 0);
        /// <summary>Highest hardness class this vehicle cuts at its stage.</summary>
        public int Hardness => Stage.Hardness;
        /// <summary>Excavator: working level (distance from the centre, m), 0 while unset; replicated through the bay.</summary>
        public float WorkLevel => bay != null ? bay.WorkLevel(kind) : 0;
        /// <summary>Excavator: slew angle in degrees (replicated through the bay, display only).</summary>
        public float Slew => bay != null ? bay.Slew(kind) : 0;
        /// <summary>Excavator: last bench verdict (host).</summary>
        public BenchDecision BenchState => bench.LastDecision;
        /// <summary>Excavator: last measured stand (median ground radius under the tracks) and its spread (host).</summary>
        public float BenchStand => bench.Stand;
        public float BenchSpread => bench.Spread;
        /// <summary>Excavator: progress of the held lift-down confirmation, 0..1 (host).</summary>
        public float ConfirmProgress => Mathf.Clamp01(confirmHeld / StripBench.ConfirmSeconds);
        /// <summary>Excavator: level sets and changes since the body was built (benchmark).</summary>
        public int LevelChanges => bench.LevelChanges;
        /// <summary>Excavator: world position of the wheel hub of the last job (host; rig and benchmark).</summary>
        public Vector3 HubWorld { get; private set; }
        public bool HasHub { get; private set; }
        /// <summary>Tunnel borer: ramp profile active (box 12 × 6 m, pitch ±12°).</summary>
        public bool RampMode { get; private set; }
        /// <summary>Last finished job: removed cells, cells left standing as too hard, and the hardest refused class.</summary>
        public int LastMined { get; private set; }
        public int LastRefused { get; private set; }
        public int HardestRefused { get; private set; }
        /// <summary>Share of refused cells among the solid cells the last job touched (0..1).</summary>
        public float RefusedShare => LastMined + LastRefused > 0 ? (float)LastRefused / (LastMined + LastRefused) : 0;
        /// <summary>The last job could cut nothing at all (every cell too hard): it was not queued.</summary>
        public bool TooHard { get; private set; }

        internal void Initialize(VehicleBay owner, VehicleKind vehicle, HarvestInventory hold, VoxelPlanet world, float height)
        {
            bay = owner;
            kind = vehicle;
            spec = VehicleBay.Spec(vehicle);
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
            protectedCell = mining ? new Predicate<Vector3Int>(mining.IsFoundation) : null;
        }

        /// <summary>Seat and camera anchors of the model (excavator rig); null keeps the roof seat and the default camera.</summary>
        internal void SetAnchors(Transform seat, Transform view)
        {
            seatAnchor = seat;
            cameraAnchor = view;
        }

        /// <summary>Host: input of a guest rider; it expires when the guest stops sending.</summary>
        internal void Remote(Vector2 axes, float pitchOrFloor, bool digging)
        {
            remoteMove = axes;
            remoteLift = pitchOrFloor;
            remoteDig = digging;
            remoteUntil = Time.unscaledTime + RemoteTimeout;
        }

        /// <summary>
        /// Measurement only (<see cref="Core.FrameBenchmark"/>): drives the local rider like held keys (x turn, y forward,
        /// z lift) until it expires; the same simulation as a player, so the cost measured is the real one.
        /// </summary>
        internal void Autopilot(Vector3 axes, bool digging)
        {
            autopilot = axes;
            autopilotDig = digging;
            autopilotUntil = Time.unscaledTime + RemoteTimeout;
        }

        /// <summary>
        /// Host: switches the tunnel borer between tube and ramp profile (stage 1+). Returns false if the vehicle has no
        /// ramp profile. Not saved: a load starts with the tube.
        /// </summary>
        public bool ToggleRamp()
        {
            if (spec.Dig != VehicleDig.Tunnel || !Stage.RampProfile)
            {
                RampMode = false;
                return false;
            }
            RampMode = !RampMode;
            if (RampMode) Pitch = Mathf.Clamp(Pitch, -RampPitch, RampPitch);
            return true;
        }

        /// <summary>Load or join: drops the running dig and every transient state; the seat is left without moving the player.</summary>
        internal void ResetAfterLoad()
        {
            CancelJob();
            Unloading = false;
            floorSet = false;
            fallSpeed = 0;
            Digging = false;
            RampMode = false;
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
            if (guestMachine)
            {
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
            if (seated) PlaceRider();
        }

        // ------------------------------------------------------------------ input

        private void ReadInput(bool local, bool guestMachine, int rider)
        {
            move = Vector2.zero;
            lift = 0;
            dig = false;
            if (local && Time.unscaledTime < autopilotUntil)
            {
                move = new Vector2(autopilot.x, autopilot.y);
                lift = autopilot.z;
                dig = autopilotDig;
            }
            else if (local && player != null && player.Captured)
            {
                move = player.MoveInput;
                var keys = Keyboard.current;
                var pad = Gamepad.current;
                bool up = (keys?.spaceKey.isPressed ?? false) || (pad?.rightShoulder.isPressed ?? false);
                bool down = (keys != null && (keys.cKey.isPressed || keys.leftCtrlKey.isPressed)) || (pad?.leftShoulder.isPressed ?? false);
                lift = (up ? 1 : 0) - (down ? 1 : 0);
                dig = player.MineHeld || (keys?.fKey.isPressed ?? false) || (pad?.rightTrigger.isPressed ?? false);
                // Tunnel borer stage 1+: R switches tube and ramp profile. Host and solo switch at once; a guest asks the
                // host (intent "vehicle_ramp"), which answers with the same notice.
                if (spec.Dig == VehicleDig.Tunnel && keys != null && keys.rKey.wasPressedThisFrame)
                {
                    if (!guestMachine)
                    {
                        if (ToggleRamp()) miner.Notify(UI.Localization.Text(RampMode ? "heavy.rampOn" : "heavy.rampOff"));
                    }
                    else if (Stage.RampProfile && miner.Crew != null) miner.Crew.Request("vehicle_ramp", (int)kind);
                }
            }
            else if (!guestMachine && rider >= 0 && rider != miner.RiderId && Time.unscaledTime < remoteUntil)
            {
                move = remoteMove;
                lift = remoteLift;
                dig = remoteDig;
            }
        }

        /// <summary>Guest rider: input to the host when it changes, repeated while it is held (the host lets it expire).</summary>
        private void SendDrive()
        {
            bool held = move.sqrMagnitude > 1e-4f || lift != 0 || dig;
            bool changed = (move - sentMove).sqrMagnitude > .01f || lift != sentLift || dig != sentDig;
            if (!changed && (!held || Time.unscaledTime < nextSend)) return;
            nextSend = Time.unscaledTime + SendInterval;
            sentMove = move;
            sentLift = lift;
            sentDig = dig;
            miner.Crew.RequestDrive(new Vector3(move.x, move.y, lift), dig);
        }

        // ------------------------------------------------------------------ simulation (host and solo)

        private void Simulate(int rider)
        {
            if (spec.OrbitSuction) { Swim(rider); return; }
            float dt = Time.deltaTime;
            bay.Pose(kind, out var p, out var rotation);
            bool strip = spec.Dig == VehicleDig.Strip;
            if (rider < 0 && fallSpeed == 0 && !Unloading && (job == null || !job.Running))
            {
                // Parked: settle only every half second (ground dug away below it).
                transform.SetPositionAndRotation(p, rotation);
                Digging = false;
                floorSet = false;
                if (strip) ResetStrip();
                if (Time.time < nextSettle) return;
                nextSettle = Time.time + .5f;
                Vector3 parkedUp = Up(p);
                if (VoxelRay(p + parkedUp * .5f, -parkedUp, .5f + Snap, out _)) return;
            }
            if (!(dt > 0)) return;
            var stage = Stage;
            Vector3 centre = planet.transform.position;
            Vector3 up = Up(p);
            Vector3 heading = Vector3.ProjectOnPlane(rotation * Vector3.forward, up);
            if (heading.sqrMagnitude < 1e-6f) heading = Vector3.ProjectOnPlane(rotation * Vector3.up, up);
            if (heading.sqrMagnitude < 1e-6f) heading = Vector3.Cross(up, Mathf.Abs(up.y) < .9f ? Vector3.up : Vector3.right);
            heading.Normalize();
            if (Mathf.Abs(move.x) > .01f) heading = Quaternion.AngleAxis(move.x * TurnRate * dt, up) * heading;

            bool tunnel = spec.Dig == VehicleDig.Tunnel;
            if (rider != lastRider) { lastRider = rider; if (rider >= 0) Pitch = DefaultPitch; }
            bool wantDig = dig && !Full && miner.Excavations != null;
            if (dig && Full && !wasFull && rider == miner.RiderId) miner.Notify(UI.Localization.Text("heavy.full"));
            wasFull = Full;
            if (strip) wantDig = UpdateBench(wantDig, p, heading, rider, dt);
            Digging = wantDig;
            if (tunnel)
            {
                bool ramp = RampMode && stage.RampProfile;
                Pitch = Mathf.Clamp(Pitch + lift * PitchRate * dt, ramp ? -RampPitch : MinPitch, ramp ? RampPitch : MaxPitch);
            }
            else if (spec.Dig == VehicleDig.Field && Digging)
            {
                // Crystal crawler only: its field floor starts below the legs and Space / C move it.
                float radius = DistanceFromCentre(p);
                if (!floorSet) { floorRadius = radius - CrawlerFloorDepth; floorSet = true; }
                floorRadius = Mathf.Clamp(floorRadius + lift * CrawlerFloorRate * dt, radius - CrawlerMaxFloorDepth, radius + .5f);
            }
            else floorSet = false;
            bool boring = tunnel && Digging;

            Quaternion level = Quaternion.LookRotation(heading, up);
            Quaternion frame = level * Quaternion.Euler(-(boring ? Pitch : slopeTilt), 0, 0);
            Vector3 forward = frame * Vector3.forward, localUp = frame * Vector3.up;
            float speed = move.y * (Digging ? stage.DigSpeed : stage.DriveSpeed);
            if (Mathf.Abs(speed) > .05f && Unloading) Unloading = false;
            Vector3 next = p;
            if (Mathf.Abs(speed) > .01f)
            {
                Vector3 along = (boring ? forward : heading) * Mathf.Sign(speed);
                float step = Mathf.Abs(speed) * dt;
                if (!Blocked(p, along, localUp, step)) next = p + along * step;
            }
            next = FollowGround(p, next, heading, dt);

            Vector3 nextUp = Up(next);
            Vector3 nextHeading = Vector3.ProjectOnPlane(heading, nextUp);
            if (nextHeading.sqrMagnitude < 1e-6f) nextHeading = heading;
            nextHeading.Normalize();
            if (!boring && (next - p).sqrMagnitude > 1e-6f) UpdateSlope(next, nextUp, nextHeading, dt);
            rotation = Quaternion.LookRotation(nextHeading, nextUp) * Quaternion.Euler(-(boring ? Pitch : slopeTilt), 0, 0);
            bay.SetPose(kind, next, rotation);
            transform.SetPositionAndRotation(next, rotation);

            if (strip && Digging) sweep.Accumulate(dt);
            if (Digging && Time.time >= nextDig && (job == null || !job.Running))
            {
                if (strip) DigStrip(next, nextHeading, stage, rider);
                else Dig(next, rotation, nextUp, nextHeading, centre, stage, rider);
            }
            if (strip) bay.SetSlew(kind, sweep.Angle);
            if (Unloading) KeepUnloading();
        }

        /// <summary>
        /// Radial ground following on the voxel data: the centre probe decides between standing (step up to
        /// <see cref="Climb"/>, snap down) and falling; the height is the mean of centre, nose and tail probes and is
        /// eased, so the 1-m voxel steps do not show as stairs. Nose and tail lie on the track footprint.
        /// </summary>
        private Vector3 FollowGround(Vector3 from, Vector3 next, Vector3 heading, float dt)
        {
            Vector3 up = Up(next);
            float reach = climb + Snap + Mathf.Max(fallSpeed * dt, 0) + .05f;
            if (!VoxelRay(next + up * climb, -up, reach, out float distance))
            {
                // No ground within reach: fall along gravity (the next frame looks further).
                fallSpeed = Mathf.Min(fallSpeed + Gravity * dt, MaxFall);
                return next - up * fallSpeed * dt;
            }
            if (distance < .05f)
            {
                // Embedded (a wall higher than one step): stay; if even the old pose is buried, climb out.
                fallSpeed = 0;
                return next == from ? from + up * Mathf.Min(LiftRate * dt, .5f) : from;
            }
            if (distance > climb + Snap)
            {
                fallSpeed = Mathf.Min(fallSpeed + Gravity * dt, MaxFall);
                return next - up * Mathf.Min(fallSpeed * dt, distance - climb);
            }
            fallSpeed = 0;
            float sum = distance;
            int count = 1;
            float half = spec.Footprint.y * .35f;
            if (VoxelRay(next + heading * half + up * climb, -up, climb + Snap, out float nose) && nose > .05f) { sum += nose; count++; }
            if (VoxelRay(next - heading * half + up * climb, -up, climb + Snap, out float tail) && tail > .05f) { sum += tail; count++; }
            float rise = climb - sum / count;
            return next + up * Mathf.Clamp(rise, -LiftRate * 1.5f * dt, LiftRate * dt);
        }

        /// <summary>Visual tilt along the slope from two ground probes under nose and tail (driving, not boring).</summary>
        private void UpdateSlope(Vector3 p, Vector3 up, Vector3 heading, float dt)
        {
            float half = spec.Footprint.y * .4f;
            if (!GroundHeight(p + heading * half, up, out float front) || !GroundHeight(p - heading * half, up, out float back)) return;
            float target = Mathf.Clamp(Mathf.Atan2(front - back, half * 2) * Mathf.Rad2Deg, -35, 35);
            slopeTilt = Mathf.LerpAngle(slopeTilt, target, 1 - Mathf.Exp(-6 * dt));
        }

        private bool GroundHeight(Vector3 point, Vector3 up, out float height)
        {
            height = 0;
            if (!VoxelRay(point + up * 3, -up, 6, out float distance)) return false;
            height = 3 - distance;
            return true;
        }

        /// <summary>Solid voxels or non-terrain colliders (buildings, players) right ahead of the track footprint.</summary>
        private bool Blocked(Vector3 p, Vector3 along, Vector3 localUp, float step)
        {
            var foot = spec.Footprint;
            float front = foot.y * .5f + .4f + step;
            Vector3 side = Vector3.Cross(localUp, along).normalized * (foot.x * .35f);
            for (int h = 0; h < 2; h++)
            {
                Vector3 row = p + localUp * (h == 0 ? climb + .4f : climb + 1.6f) + along * front;
                if (Solid(row) || Solid(row + side) || Solid(row - side)) return true;
            }
            return Physics.Raycast(p + localUp * 2 + along * (foot.y * .5f + .1f), along, step + .4f,
                GroundLayer.BlockerMask, QueryTriggerInteraction.Ignore);
        }

        // ------------------------------------------------------------------ bucket-wheel excavator: bench and slew

        /// <summary>
        /// Excavator bench handling for this frame (host): the held lift-down input (standing, not digging) confirms a
        /// new level after <see cref="StripBench.ConfirmSeconds"/>; digging needs an accepted bench, checked when digging
        /// starts and before every job. Returns whether the excavator digs this frame.
        /// </summary>
        private bool UpdateBench(bool wantDig, Vector3 p, Vector3 heading, int rider, float dt)
        {
            bool still = Mathf.Abs(move.y) < .01f && Mathf.Abs(move.x) < .01f && fallSpeed == 0;
            if (!dig && lift < -.5f && still)
            {
                confirmHeld += dt;
                if (confirmHeld >= StripBench.ConfirmSeconds && !confirmTried)
                {
                    confirmTried = true;
                    Engage(p, heading, true, rider, true);
                }
            }
            else
            {
                confirmHeld = 0;
                confirmTried = false;
            }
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
            confirmHeld = 0;
            confirmTried = false;
        }

        /// <summary>
        /// One excavator job: the bench must still hold, then the slew advances (at most 10°) and the wheel cuts a
        /// capsule from the last hub to the new one. Cells below the job's level and protected cells stay
        /// (<see cref="StripProtected"/>), too hard cells stay through the gate.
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
            sweep.Configure(stage.SlewLimit, stage.SlewRate);
            Vector3 local = planet.transform.InverseTransformPoint(p);
            Vector3 localHeading = planet.transform.InverseTransformDirection(heading);
            var shape = sweep.NextCut(local, localHeading, jobLevel, VehicleUpgrades.ExcavatorBoom, stage.CutRadius, cellSize);
            HubWorld = planet.transform.TransformPoint(sweep.LastHub);
            HasHub = true;
            var gate = new CellGate(planet.Strata, stage.Clearance, stripProtect);
            Enqueue(new ExcavationJob(shape, cargo, in gate), rider);
        }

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

        /// <summary>
        /// The leviathan swims: no ground following and no gravity. W/S along the heading, A/D turn, Space/C rise and sink
        /// radially between <see cref="SwimFloor"/> and <see cref="SwimCeiling"/> above the surface. It moves through rock
        /// whether it digs or not (it cannot get stuck); while digging the maw bites a sphere at its nose.
        /// </summary>
        private void Swim(int rider)
        {
            float dt = Time.deltaTime;
            bay.Pose(kind, out var p, out var rotation);
            if (rider < 0 && (job == null || !job.Running))
            {
                transform.SetPositionAndRotation(p, rotation);
                Digging = false;
                return;
            }
            if (!(dt > 0)) return;
            var stage = Stage;
            Vector3 centre = planet.transform.position;
            Vector3 up = Up(p);
            Vector3 heading = Vector3.ProjectOnPlane(rotation * Vector3.forward, up);
            if (heading.sqrMagnitude < 1e-6f) heading = Vector3.ProjectOnPlane(rotation * Vector3.up, up);
            if (heading.sqrMagnitude < 1e-6f) heading = Vector3.Cross(up, Mathf.Abs(up.y) < .9f ? Vector3.up : Vector3.right);
            heading.Normalize();
            if (Mathf.Abs(move.x) > .01f) heading = Quaternion.AngleAxis(move.x * TurnRate * dt, up) * heading;
            Digging = dig && miner.Excavations != null && miner.Elevator != null;
            float speed = move.y * (Digging ? stage.DigSpeed : stage.DriveSpeed);
            Vector3 next = p + heading * (speed * dt) + up * (lift * SwimRise * dt);
            Vector3 n = planet.transform.InverseTransformDirection(next - centre).normalized;
            float ceiling = Vector3.Distance(centre, planet.transform.TransformPoint(n * (planet.Earth.SurfaceRadius(n) + SwimCeiling)));
            next = centre + (next - centre).normalized * Mathf.Clamp(DistanceFromCentre(next), SwimFloor, ceiling);
            SwimDepth = ceiling - SwimCeiling - DistanceFromCentre(next);
            Vector3 nextUp = Up(next);
            Vector3 nextHeading = Vector3.ProjectOnPlane(heading, nextUp);
            if (nextHeading.sqrMagnitude < 1e-6f) nextHeading = heading;
            nextHeading.Normalize();
            slopeTilt = Mathf.Lerp(slopeTilt, lift * SwimPitch, 1 - Mathf.Exp(-4 * dt));
            rotation = Quaternion.LookRotation(nextHeading, nextUp) * Quaternion.Euler(-slopeTilt, 0, 0);
            bay.SetPose(kind, next, rotation);
            transform.SetPositionAndRotation(next, rotation);
            if (Digging && Time.time >= nextDig && (job == null || !job.Running)) Bite(next, rotation, stage, rider);
        }

        /// <summary>One bite of the maw: a sphere at the nose, booked into the suction buffer, sent to orbit when it ends.</summary>
        private void Bite(Vector3 p, Quaternion rotation, VehicleStage stage, int rider)
        {
            nextDig = Time.time + DigInterval;
            float radius = stage.CutRadius > 0 ? stage.CutRadius : spec.CutRadius;
            Vector3 mouth = p + rotation * Vector3.forward * (spec.Size.z * .5f) + rotation * Vector3.up * (spec.Size.y * .5f);
            var shape = ExcavationShape.Sphere(planet.transform.InverseTransformPoint(mouth) / cellSize, radius / cellSize);
            var gate = new CellGate(planet.Strata, stage.Clearance, protectedCell);
            Enqueue(new ExcavationJob(shape, cargo, in gate), rider);
        }

        /// <summary>
        /// Orbit suction: the buffer goes straight up (contracts, bonus and quota count, no volume credits, B-06). Every
        /// swallowed cell is booked exactly once: the scheduler finishes running bites before a save.
        /// </summary>
        private void Swallow()
        {
            if (!spec.OrbitSuction || cargo.Amount == 0 || miner == null || !miner.Elevator) return;
            SwallowedTotal += ExcavationScheduler.DeliverAll(cargo, miner.Elevator.Freight);
        }

        // ------------------------------------------------------------------ digging (borer, crawler)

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
                    // centres outside), so a level bore stays level and a pitched one descends at its pitch.
                    Vector3 axis = p + localUp * radius;
                    from = axis - forward * (spec.Size.z * .5f);
                    to = axis + forward * (spec.Size.z * .5f + radius);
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
            Enqueue(new ExcavationJob(shape, cargo, in gate), rider);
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
                LastMined = 0;
                LastRefused = 0;
                var shape = next.Shape;
                var middle = Vector3Int.FloorToInt((shape.From + shape.To) * .5f);
                HardestRefused = planet.Strata != null ? Mathf.Max(Hardness + 1, StrataMap.Hardness(planet.Strata.At(middle))) : Hardness + 1;
                if (!wasTooHard) Tell(rider, "heavy.tooHard", HardestRefused);
                wasTooHard = true;
                return;
            }
            TooHard = false;
            wasTooHard = false;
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
            LastMined = ended.Mined;
            LastRefused = ended.Refused;
            HardestRefused = ended.Refused > 0 ? ended.HardestRefused : 0;
            Swallow();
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
            if ((transform.position - p).sqrMagnitude > 400) { transform.SetPositionAndRotation(p, r); return; }
            float k = 1 - Mathf.Exp(-10 * Time.deltaTime);
            transform.SetPositionAndRotation(Vector3.Lerp(transform.position, p, k), Quaternion.Slerp(transform.rotation, r, k));
        }

        // ------------------------------------------------------------------ rider and camera

        private void Seat()
        {
            seated = true;
            player.Seated = true;
            eyesHome = eyes.localPosition;
            lookYaw = 0;
            miner.Notify(UI.Localization.Format("heavy.boarded", spec.Name));
        }

        private void Release(bool climbDown)
        {
            seated = false;
            if (player) player.Seated = false;
            if (eyes) eyes.localPosition = eyesHome;
            if (!climbDown || miner == null) return;
            Vector3 up = Up(transform.position);
            // B-20 b: never a zero heading (the old fallback crossed up with world x, zero where up is world x).
            Vector3 heading = Logistics.PlatformLowering.SafeHeading(up, transform.forward, transform.up);
            // Behind the tracks is the driven or dug path; on top of the roof if that is buried.
            Vector3 exit = transform.position - heading * (spec.Footprint.y * .5f + 2.5f) + up * 1.3f;
            if (Solid(exit) || Solid(exit + up)) exit = transform.position + transform.up * (bodyHeight + 1.5f);
            miner.Place(Station.CrewLocation.Planet, exit, Quaternion.LookRotation(heading, up));
        }

        /// <summary>
        /// The rider sits on the roof (or the model's seat anchor); the camera orbits behind along the view (round the
        /// camera anchor if the model has one), pulled in by terrain.
        /// </summary>
        private void PlaceRider()
        {
            Vector3 up = Up(transform.position);
            lookYaw = Mathf.Repeat(lookYaw + player.TakeYaw(), 360);
            Vector3 heading = Vector3.ProjectOnPlane(transform.forward, up);
            if (heading.sqrMagnitude < 1e-6f) heading = Vector3.ProjectOnPlane(transform.up, up);
            if (heading.sqrMagnitude < 1e-6f) return;
            var rotation = Quaternion.AngleAxis(lookYaw, up) * Quaternion.LookRotation(heading.normalized, up);
            Vector3 seat = seatAnchor ? seatAnchor.position + up * .9f : transform.position + transform.up * (bodyHeight + .9f);
            player.transform.SetPositionAndRotation(seat, rotation);
            float distance = spec.Dig == VehicleDig.Strip ? ExcavatorCamera : Mathf.Max(spec.Size.z, spec.Size.y) * 1.1f + 6;
            Vector3 pivotLocal = cameraAnchor ? player.transform.InverseTransformPoint(cameraAnchor.position) : eyesHome + Vector3.up * 1.5f;
            Vector3 pivot = player.transform.TransformPoint(pivotLocal);
            Vector3 back = player.transform.rotation * (eyes.localRotation * Vector3.back);
            if (Physics.SphereCast(pivot, .4f, back, out var hit, distance, GroundLayer.GroundMask & ~(1 << 2), QueryTriggerInteraction.Ignore))
                distance = Mathf.Max(1, hit.distance - .2f);
            eyes.localPosition = pivotLocal + eyes.localRotation * Vector3.back * distance;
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

        /// <summary>Ray on the voxel data (world units); distance along the ray to the first solid cell, negative inside rock.</summary>
        private bool VoxelRay(Vector3 origin, Vector3 direction, float maxDistance, out float distance)
        {
            Vector3 localOrigin = planet.transform.InverseTransformPoint(origin);
            Vector3 localDirection = planet.transform.InverseTransformDirection(direction).normalized;
            if (!planet.TryVoxelRay(localOrigin, localDirection, maxDistance, out var point, out _, out _))
            {
                distance = maxDistance;
                return false;
            }
            distance = Vector3.Dot(point - localOrigin, localDirection);
            return true;
        }

        private void OnDestroy()
        {
            CancelJob();
            SetFocus(false);
            if (seated && player) player.Seated = false;
        }
    }
}
