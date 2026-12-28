using System;
using UnityEngine;

namespace PlanetHarvest.Vehicles
{
    /// <summary>
    /// Operating mode of a heavy vehicle (<see cref="VehicleSnapshot.mode"/>; save and network data, append only).
    /// Vehicles with modes (<see cref="ControlProfile.Modes"/>: only the bucket wheel) either drive or work, never both;
    /// the two transitions take <see cref="ControlProfile.ArmSeconds"/>. Vehicles without modes stay in
    /// <see cref="Drive"/> and dig at will.
    /// </summary>
    public enum HeavyMode : byte
    {
        Drive = 0,
        Work = 1,
        /// <summary>Changing over to <see cref="Work"/> (boom lowers, drill head extends): neither drives nor digs.</summary>
        Arming = 2,
        /// <summary>Changing back to <see cref="Drive"/>: neither drives nor digs.</summary>
        Stowing = 3
    }

    /// <summary>
    /// How a mining vehicle cuts (<see cref="VehicleSnapshot.pattern"/>; save and network data, append only). Every
    /// vehicle has its own patterns (<see cref="ControlProfile.Patterns"/>); no pattern is shared between two vehicles.
    /// </summary>
    public enum DigPattern : byte
    {
        /// <summary>Giant drill: round tube along the pitched heading.</summary>
        Tube = 0,
        /// <summary>Giant drill (stage 1+): 12 × 6 m box section with a level floor, pitch ±12°.</summary>
        Ramp = 1,
        /// <summary>Bucket wheel: the boom swings on its own between the slew limits while nobody slews it.</summary>
        Pendulum = 2,
        /// <summary>Bucket wheel: A / D slew the boom by hand and it stays there (the pattern of a new machine).</summary>
        Manual = 3,
        /// <summary>Crystal crawler: dissolves a wide swath ahead while it walks.</summary>
        Swath = 4,
        /// <summary>Crystal crawler: charges while it stands, the release dissolves a crater ahead.</summary>
        Pulse = 5,
        /// <summary>Leviathan: free swimming, the maw bites at the nose.</summary>
        Maw = 6,
        /// <summary>Leviathan: holds the depth it had when the pattern was chosen and eats a level layer.</summary>
        Layer = 7
    }

    /// <summary>How the rider steers: tank tracks (A / D turn), a walker (mouse turns, A / D strafe), a swimmer (mouse turns, momentum).</summary>
    public enum Steering : byte { Tracks, Walker, Swimmer }

    /// <summary>Control scheme of one heavy vehicle type (<see cref="HeavyControl.Profile"/>).</summary>
    public readonly struct ControlProfile
    {
        public readonly Steering Steering;
        /// <summary>Separate drive and work modes (R switches, see <see cref="HeavyMode"/>).</summary>
        public readonly bool Modes;
        /// <summary>Seconds of one mode change (0 without modes).</summary>
        public readonly float ArmSeconds;
        private readonly DigPattern[] patterns;

        internal ControlProfile(Steering steering, bool modes, float armSeconds, params DigPattern[] patterns)
        {
            Steering = steering;
            Modes = modes;
            ArmSeconds = armSeconds;
            this.patterns = patterns ?? Array.Empty<DigPattern>();
        }

        public int PatternCount => patterns?.Length ?? 0;
        public DigPattern Pattern(int index) => patterns[index];
        public bool Has(DigPattern pattern)
        {
            if (patterns == null) return false;
            foreach (var p in patterns) if (p == pattern) return true;
            return false;
        }
    }

    /// <summary>
    /// Control rules of the heavy vehicles (pure, no Unity objects; ENTSCHEIDUNGEN.md #254). Each type steers and digs in
    /// its own way:
    /// <list type="bullet">
    /// <item>Giant drill: tracks, no modes (#464). F / LMB runs the head at any time, standing or driving; W / S drive forward
    /// and back along the nose, Space / C pitch it at any time, A / D steer (gently while it bores). Without the head it
    /// follows the slope of its own tunnel in both directions. Patterns tube and ramp (stage 1+; R and T switch).</item>
    /// <item>Bucket wheel: tracks. Drive mode only drives (boom up); work mode (R, 3 s, sets or confirms the working level
    /// on an even stand) locks the tracks: W / S creep, Space / C raise and lower the cut, F / LMB runs the wheel and A / D
    /// slew the boom by hand in both patterns (#466). Patterns manual (the boom stays where the rider put it) and pendulum
    /// (it swings on its own while the wheel runs and nobody slews).</item>
    /// <item>Crystal crawler: walker. The body turns to the camera, A / D strafe. Patterns swath (dissolves while it walks,
    /// Space / C move the floor) and pulse (hold F / LMB standing to charge, release dissolves a crater).</item>
    /// <item>Leviathan: swimmer. The body turns to the camera, W / S thrust with momentum, A / D glide sideways, Space / C
    /// rise and sink. Patterns maw and layer (holds its depth).</item>
    /// </list>
    /// </summary>
    public static class HeavyControl
    {
        /// <summary>Turn rate of tracks, and of the drill while its head runs (degrees per second).</summary>
        public const float TrackTurnRate = 45, BoreTurnRate = 15;
        /// <summary>Walker and swimmer: the body turns towards the camera at this rate (degrees per second).</summary>
        public const float WalkerTurnRate = 70, SwimmerTurnRate = 32;
        /// <summary>Camera angle off the body (degrees) below which the body does not turn, and at which it turns at full rate.</summary>
        public const float SteerDeadZone = 3, SteerFull = 30;
        /// <summary>Walker: sideways speed as a share of its walking speed.</summary>
        public const float StrafeShare = .7f;

        /// <summary>Giant drill: share of the drive speed when it backs up while the head runs.</summary>
        public const float BoreReverseShare = .5f;

        /// <summary>
        /// Borer, tube: how far ahead of the body's front end the round face of the cut ends on the axis (m), at least.
        /// Enough for the tip of the head; what is cut further ahead is floor at the old pitch (#464).
        /// </summary>
        public const float BoreLead = 3.5f;
        /// <summary>
        /// Borer, tube: the centre of the round face lies at most this far behind the body's front end (m). The rows the
        /// driver asks to be free lie low and just ahead of the body; with the centre further back (a wide tube with a
        /// short lead) the cells there kept their centres outside the face and the machine stood in front of its own cut.
        /// </summary>
        public const float BoreFaceBack = 1.5f;
        /// <summary>
        /// What the driver asks to be free before it moves: points this far ahead of the footprint, at two heights above
        /// the climb and this share of the width to either side.
        /// </summary>
        public const float BlockAhead = .4f, BlockLow = .4f, BlockHigh = 1.6f, BlockSide = .35f;

        /// <summary>Borer, tube: metres from the middle of the body to the centre of the round face of the cut, along the axis.</summary>
        public static float BoreFace(float halfLength, float radius) => halfLength + Mathf.Max(BoreLead - radius, -BoreFaceBack);

        /// <summary>Bucket wheel: change-over (s); highest cut above the working level (m) and how fast Space / C move it (m/s).</summary>
        public const float ExcavatorArmSeconds = 3, MaxCutHeight = 6, CutHeightRate = 1.5f;
        /// <summary>Bucket wheel: how fast the slew returns to the middle in drive mode (degrees per second).</summary>
        public const float StowSlewRate = 20;

        /// <summary>Seconds a heavy vehicle takes to reach its drive speed and to stop again, and its turning rate likewise.</summary>
        public const float DriveRamp = .3f, TurnRamp = .2f;
        /// <summary>Seconds in which the speed runs out against something that blocks the way (#528).</summary>
        public const float BlockedEase = .12f;
        /// <summary>Seconds the height over the ground and the shown slope take to follow the probes (#471).</summary>
        public const float LiftEase = .16f, LiftEaseSlow = .3f, SlopeEase = .25f;

        /// <summary>
        /// Seconds the height takes to follow the ground: a slow machine crosses the edges of the cells more slowly and
        /// rises more slowly on a slope, so it can take longer without sinking in (the excavator at 3 m/s: 0.3 s).
        /// </summary>
        public static float LiftTime(float driveSpeed) => Mathf.Clamp(1 / Mathf.Max(.1f, driveSpeed), LiftEase, LiftEaseSlow);

        /// <summary>
        /// A machine with no ground under its middle does not fall while this share of its footprint (probe pairs ahead and
        /// behind, weighted by the square of their distance) still stands: it spans a trench of up to about a quarter of its
        /// length (#528). Over anything wider it sinks.
        /// </summary>
        public const float SpanShare = .85f;

        /// <summary>The pace left at the very end of an approach (m/s): the machine arrives instead of creeping for ever.</summary>
        public const float ApproachCreep = .15f;

        /// <summary>
        /// The fastest pace (m/s) at which a machine that brakes with <paramref name="brake"/> (m/s²) still comes to rest
        /// within <paramref name="free"/> metres, never below <see cref="ApproachCreep"/> (#528).
        /// </summary>
        public static float Approach(float free, float brake) =>
            ApproachCreep + Mathf.Sqrt(2 * Mathf.Max(0, brake) * Mathf.Max(0, free));

        /// <summary>Speed one frame on: towards <paramref name="wanted"/>, reaching <paramref name="top"/> from rest in <paramref name="ramp"/> seconds.</summary>
        public static float Ramp(float speed, float wanted, float top, float ramp, float dt)
        {
            if (!(ramp > 0) || !(top > 0)) return wanted;
            return Mathf.MoveTowards(speed, wanted, top / ramp * Mathf.Max(0, dt));
        }

        /// <summary>
        /// Distance along a ray (cell units) to the point where it enters <paramref name="cell"/>: 0 from inside, and
        /// <paramref name="otherwise"/> when it passes the cell. The voxel ray itself steps 0.2 m from its own origin, so
        /// its hit moves in steps as the origin moves; a vehicle that set its height by it hunted up and down every frame.
        /// </summary>
        public static float CellEntry(Vector3 origin, Vector3 direction, Vector3Int cell, float otherwise)
        {
            float enter = 0, leave = float.MaxValue;
            for (int axis = 0; axis < 3; axis++)
            {
                float o = origin[axis], d = direction[axis], low = cell[axis], high = cell[axis] + 1;
                if (Mathf.Abs(d) < 1e-6f)
                {
                    if (o < low || o > high) return otherwise;
                    continue;
                }
                float a = (low - o) / d, b = (high - o) / d;
                if (a > b) (a, b) = (b, a);
                if (a > enter) enter = a;
                if (b < leave) leave = b;
            }
            return enter <= leave ? enter : otherwise;
        }

        /// <summary>Crystal crawler pulse: full charge (s), crater radius at no charge (m), the stage radius × this factor at full charge, and the pause after a pulse (s).</summary>
        public const float PulseChargeSeconds = 2.5f, PulseMinRadius = 4, PulseRadiusFactor = 3.2f, PulseCooldown = 1.2f;
        /// <summary>Crystal crawler pulse: crater centre in front of the crawler (share of the radius) and above the ground (share of the radius).</summary>
        public const float PulseReach = .95f, PulseLift = .35f;

        /// <summary>Leviathan: acceleration and braking along the heading (m/s²) and sideways glide as a share of its speed.</summary>
        public const float SwimAcceleration = 5, SwimBraking = 9, GlideShare = .5f;

        private static readonly ControlProfile[] Profiles =
        {
            // HoverBike, HoverHauler: ridden on the player's own physics (no heavy control).
            new ControlProfile(Steering.Tracks, false, 0),
            new ControlProfile(Steering.Tracks, false, 0),
            new ControlProfile(Steering.Tracks, false, 0, DigPattern.Tube, DigPattern.Ramp),
            new ControlProfile(Steering.Tracks, true, ExcavatorArmSeconds, DigPattern.Manual, DigPattern.Pendulum),
            new ControlProfile(Steering.Tracks, false, 0),
            new ControlProfile(Steering.Walker, false, 0, DigPattern.Swath, DigPattern.Pulse),
            new ControlProfile(Steering.Swimmer, false, 0, DigPattern.Maw, DigPattern.Layer)
        };

        /// <summary>Control scheme of a type; hover vehicles get an empty profile.</summary>
        public static ControlProfile Profile(VehicleKind kind) =>
            (uint)kind < (uint)Profiles.Length ? Profiles[(int)kind] : new ControlProfile(Steering.Tracks, false, 0);

        /// <summary>First pattern of a type (what it digs with when bought).</summary>
        public static DigPattern Default(VehicleKind kind)
        {
            var profile = Profile(kind);
            return profile.PatternCount > 0 ? profile.Pattern(0) : DigPattern.Tube;
        }

        /// <summary>Whether a type may use a pattern at a stage (the drill's ramp needs <see cref="VehicleStage.RampProfile"/>).</summary>
        public static bool Available(VehicleKind kind, DigPattern pattern, VehicleStage stage)
        {
            if (!Profile(kind).Has(pattern)) return false;
            return pattern != DigPattern.Ramp || stage.RampProfile;
        }

        /// <summary>The pattern itself when the type may use it at this stage, otherwise the type's default (saves, network).</summary>
        public static DigPattern Sanitize(VehicleKind kind, int pattern, VehicleStage stage) =>
            pattern >= 0 && pattern <= byte.MaxValue && Available(kind, (DigPattern)pattern, stage) ? (DigPattern)pattern : Default(kind);

        /// <summary>Next available pattern after <paramref name="current"/> (wraps; the current one if no other is available).</summary>
        public static DigPattern Next(VehicleKind kind, DigPattern current, VehicleStage stage)
        {
            var profile = Profile(kind);
            int n = profile.PatternCount;
            if (n == 0) return current;
            int at = 0;
            for (int i = 0; i < n; i++) if (profile.Pattern(i) == current) { at = i; break; }
            for (int step = 1; step <= n; step++)
            {
                var candidate = profile.Pattern((at + step) % n);
                if (Available(kind, candidate, stage)) return candidate;
            }
            return current;
        }

        /// <summary>A stored mode that is valid for the type (types without modes always drive).</summary>
        public static HeavyMode Sanitize(VehicleKind kind, int mode) =>
            Profile(kind).Modes && mode >= 0 && mode <= (int)HeavyMode.Stowing ? (HeavyMode)mode : HeavyMode.Drive;

        /// <summary>A change-over finished at once: arming counts as work, stowing as drive (saves).</summary>
        public static HeavyMode Settled(HeavyMode mode) =>
            mode == HeavyMode.Arming ? HeavyMode.Work : mode == HeavyMode.Stowing ? HeavyMode.Drive : mode;

        /// <summary>
        /// Settled mode of a saved machine: the bucket wheel confirms its working level only at the end of a set-up, so a
        /// set-up cut short by a save falls back to drive mode (R sets it up again) instead of skipping the confirmation.
        /// </summary>
        public static HeavyMode Settled(VehicleKind kind, HeavyMode mode) =>
            kind == VehicleKind.BucketWheel && mode == HeavyMode.Arming ? HeavyMode.Drive : Settled(mode);

        /// <summary>
        /// R pressed: starts the change-over to the other mode. A change-over under way turns back and needs only the
        /// time it already spent. <paramref name="left"/> are the seconds until the change-over ends.
        /// </summary>
        public static HeavyMode Toggle(HeavyMode mode, float armSeconds, ref float left)
        {
            float total = Mathf.Max(0, armSeconds);
            switch (mode)
            {
                case HeavyMode.Drive: left = total; return total > 0 ? HeavyMode.Arming : HeavyMode.Work;
                case HeavyMode.Work: left = total; return total > 0 ? HeavyMode.Stowing : HeavyMode.Drive;
                case HeavyMode.Arming: left = Mathf.Clamp(total - left, 0, total); return HeavyMode.Stowing;
                default: left = Mathf.Clamp(total - left, 0, total); return HeavyMode.Arming;
            }
        }

        /// <summary>Advances a change-over; it ends in <see cref="HeavyMode.Work"/> or <see cref="HeavyMode.Drive"/>.</summary>
        public static HeavyMode Tick(HeavyMode mode, float seconds, ref float left)
        {
            if (mode != HeavyMode.Arming && mode != HeavyMode.Stowing) return mode;
            if (seconds > 0) left -= seconds;
            if (left > 0) return mode;
            left = 0;
            return Settled(mode);
        }

        /// <summary>Change-over progress towards work (0 drive … 1 work) for the presentation.</summary>
        public static float WorkShare(HeavyMode mode, float left, float armSeconds)
        {
            float t = armSeconds > 0 ? Mathf.Clamp01(left / armSeconds) : 0;
            return mode switch
            {
                HeavyMode.Work => 1,
                HeavyMode.Arming => 1 - t,
                HeavyMode.Stowing => t,
                _ => 0
            };
        }

        /// <summary>Whether the vehicle may dig now: types with modes only in <see cref="HeavyMode.Work"/>.</summary>
        public static bool MayDig(VehicleKind kind, HeavyMode mode) => !Profile(kind).Modes || mode == HeavyMode.Work;

        /// <summary>Whether the tracks may move now (no change-over under way).</summary>
        public static bool MayMove(HeavyMode mode) => mode == HeavyMode.Drive || mode == HeavyMode.Work;

        /// <summary>
        /// Walker and swimmer: turn input (-1 … 1) from the camera's yaw off the body (degrees, positive right): nothing
        /// inside <see cref="SteerDeadZone"/>, full rate from <see cref="SteerFull"/> on.
        /// </summary>
        public static float SteerTowards(float relativeYaw)
        {
            float yaw = Mathf.DeltaAngle(0, relativeYaw);
            float magnitude = Mathf.InverseLerp(SteerDeadZone, SteerFull, Mathf.Abs(yaw));
            return yaw < 0 ? -magnitude : magnitude;
        }

        /// <summary>Crystal crawler pulse: crater radius for a charge time at a stage (grows from 4 m to the stage's full radius).</summary>
        public static float PulseRadius(float charge, VehicleStage stage)
        {
            float full = Mathf.Max(PulseMinRadius, stage.CutRadius * PulseRadiusFactor);
            return Mathf.Lerp(PulseMinRadius, full, Mathf.Clamp01(charge / PulseChargeSeconds));
        }

        /// <summary>Bucket wheel: cut height above the working level after Space / C for <paramref name="seconds"/>.</summary>
        public static float CutHeight(float height, float lift, float seconds) =>
            Mathf.Clamp((float.IsNaN(height) ? 0 : height) + lift * CutHeightRate * Mathf.Max(0, seconds), 0, MaxCutHeight);

        /// <summary>
        /// Leviathan: speed along the heading after one step towards <paramref name="throttle"/> × <paramref name="top"/>,
        /// accelerating with <see cref="SwimAcceleration"/> and braking (throttle against the motion or released) with
        /// <see cref="SwimBraking"/>.
        /// </summary>
        public static float Swim(float speed, float throttle, float top, float seconds)
        {
            float target = Mathf.Clamp(throttle, -1, 1) * Mathf.Max(0, top);
            bool braking = Mathf.Abs(target) < Mathf.Abs(speed) || target * speed < 0;
            return Mathf.MoveTowards(speed, target, (braking ? SwimBraking : SwimAcceleration) * Mathf.Max(0, seconds));
        }

        /// <summary>
        /// Leviathan, view of its rider (#551): seconds a change must last before the view follows it; metres of rock
        /// over the far end of the camera boom from which the eye stays in the rock, and below which it comes out
        /// again; metres the eye keeps above the ground it is lifted over; seconds its lift takes to settle.
        /// </summary>
        public const float SwimViewSettle = .3f, SwimEyeIn = 12, SwimEyeOut = 4, SwimEyeClear = 5, SwimLiftTime = .3f;

        /// <summary>
        /// A side of the swimmer's view that follows what is found only when it has lasted: <paramref name="found"/>
        /// must differ from <paramref name="side"/> for <see cref="SwimViewSettle"/> seconds in a row, counted in
        /// <paramref name="waited"/>. Used for "the camera's centre has room" and "the eye is in the rock": cells that
        /// are bitten away or ground that skims past change the answer from frame to frame, the view does not follow.
        /// </summary>
        public static bool SwimSide(bool side, bool found, float seconds, ref float waited)
        {
            if (found == side) { waited = 0; return side; }
            waited += Mathf.Max(0, seconds);
            if (waited < SwimViewSettle) return side;
            waited = 0;
            return found;
        }

        /// <summary>
        /// Whether an eye with <paramref name="depth"/> metres of rock above it belongs into the rock: deeper than
        /// <see cref="SwimEyeIn"/> it goes in, and it comes out only above <see cref="SwimEyeOut"/>. Between the two it
        /// stays where it is, so hilly ground over a swimming body does not change the view with every hill.
        /// </summary>
        public static bool EyeInRock(bool inRock, float depth) => depth > (inRock ? SwimEyeOut : SwimEyeIn);

        /// <summary>
        /// Metres the swimmer's eye is lifted over the far end of its boom. It glides towards <paramref name="wanted"/>,
        /// but is never below <paramref name="least"/>, the lift that just keeps it out of the ground: up at once,
        /// down gently.
        /// </summary>
        public static float EyeLift(float lift, float least, float wanted, float seconds, ref float speed)
        {
            wanted = Mathf.Max(wanted, least);
            if (lift < least) { lift = least; speed = Mathf.Max(speed, 0); }
            if (seconds <= 0) return lift;
            return Mathf.Max(least, Mathf.SmoothDamp(lift, wanted, ref speed, SwimLiftTime, Mathf.Infinity, seconds));
        }

        /// <summary>
        /// Drive intent flags (<c>vehicle_drive</c> choice, bit field; a value of 1 still means "dig"): dig held, strafe
        /// left, strafe right.
        /// </summary>
        public const int DigFlag = 1, StrafeLeftFlag = 2, StrafeRightFlag = 4;

        public static int Flags(bool dig, float strafe) =>
            (dig ? DigFlag : 0) | (strafe < -.5f ? StrafeLeftFlag : 0) | (strafe > .5f ? StrafeRightFlag : 0);

        public static float StrafeOf(int flags) =>
            ((flags & StrafeRightFlag) != 0 ? 1 : 0) - ((flags & StrafeLeftFlag) != 0 ? 1 : 0);
    }
}
