using UnityEngine;

namespace PlanetHarvest.Player
{
    /// <summary>What a rig channel moves on its part.</summary>
    public enum RigKind
    {
        /// <summary>Continuous turn about the axis; Idle/Work are degrees per second.</summary>
        Spin,
        /// <summary>Angle about the axis in degrees (base ± pulse).</summary>
        Swing,
        /// <summary>Shift along the axis in metres of model space (base ± pulse).</summary>
        Slide,
        /// <summary>Scale factor on the axis components (1 = rest, 0 = hidden; axis (1,1,1) = uniform).</summary>
        Scale,
        /// <summary>_Glow of the part's renderer (FieldFinish; 2.4 is the library's normal glow).</summary>
        Glow
    }

    /// <summary>Which gameplay envelope blends a channel from its idle to its work values.</summary>
    public enum RigSource
    {
        /// <summary>Sustained work: spins up after a successful use, holds while uses keep coming, spins down.</summary>
        Drive,
        /// <summary>One cycle per successful use: rises over ShotRise, falls back over ShotFall. A sweep holds the peak
        /// (<see cref="ToolRig.Sustain"/>).</summary>
        Shot,
        /// <summary>Falls to 0 over ShotRise after a use, back to 1 over the tool's cooldown (reload, recharge).</summary>
        Charge,
        /// <summary>Scanner hit: rises over MarkRise after the scan, falls back over MarkFall. Hand tools: held preparation
        /// (<see cref="ToolRig.Aim"/>) with the same times.</summary>
        Mark
    }

    /// <summary>One animated property of one named model part. Value = lerp(Idle, Work, w) + lerp(PulseIdle,
    /// PulseWork, w) · sin(2π(phase accumulator + Phase)); the accumulator runs at lerp(HzIdle, HzWork, w). Spin channels
    /// integrate lerp(Idle, Work, w) instead. Channels of one part apply in order, each in the frame the previous left.</summary>
    public readonly struct RigChannel
    {
        public readonly string Part;
        public readonly RigKind Kind;
        public readonly RigSource By;
        /// <summary>Axis in model space (Unity: +Z working direction, +Y up, grip at the origin).</summary>
        public readonly Vector3 Axis;
        public readonly float Idle, Work, PulseIdle, PulseWork, HzIdle, HzWork, Phase;

        public RigChannel(string part, RigKind kind, RigSource by, Vector3 axis, float idle, float work,
            float pulseIdle = 0, float pulseWork = 0, float hzIdle = 0, float hzWork = 0, float phase = 0)
        {
            Part = part; Kind = kind; By = by; Axis = axis; Idle = idle; Work = work;
            PulseIdle = pulseIdle; PulseWork = pulseWork; HzIdle = hzIdle; HzWork = hzWork; Phase = phase;
        }
    }

    /// <summary>Timing of the gameplay envelopes (seconds).</summary>
    public readonly struct RigProfile
    {
        public readonly float SpinUp, SpinDown, Hold, ShotRise, ShotFall, MarkRise, MarkFall;

        public RigProfile(float spinUp, float spinDown, float hold, float shotRise, float shotFall, float markRise, float markFall)
        {
            SpinUp = spinUp; SpinDown = spinDown; Hold = hold; ShotRise = shotRise; ShotFall = shotFall;
            MarkRise = markRise; MarkFall = markFall;
        }
    }

    /// <summary>A v3 tool model's motion and its pose in the hand (generated from the Blender manifests, see ToolRigs).</summary>
    public sealed class ToolRigSpec
    {
        public readonly RigProfile Profile;
        public readonly RigChannel[] Channels;
        /// <summary>Uniform scale of the model in the hand and its grip offset / rotation in holder space.</summary>
        public readonly float HandScale;
        public readonly Vector3 HandPosition, HandEuler;

        public ToolRigSpec(RigProfile profile, float handScale, Vector3 handPosition, Vector3 handEuler, RigChannel[] channels)
        {
            Profile = profile; HandScale = handScale; HandPosition = handPosition; HandEuler = handEuler; Channels = channels;
        }
    }

    /// <summary>
    /// Inner motion of a held tool, independent of the hand swing (FieldEquipment). While held every channel shows its
    /// idle values; each successful use (<see cref="Strike()"/>) drives the work values through the channel's envelope. A
    /// rejected use never calls Strike, so it shows no work. States that last are held inputs: <see cref="Aim"/> (charging,
    /// planned tunnel) and <see cref="Busy"/> (swarm or charge still out). Pure logic without allocations per step: the
    /// caller steps it and applies <see cref="Value"/> to the parts. Integrals are taken over the frame, so the motion does
    /// not depend on the frame rate. Presentation only: no rule of the game reads it.
    /// </summary>
    public sealed class ToolRig
    {
        private const float Never = float.MaxValue;
        private const float SubStep = 1 / 120f;

        /// <summary>
        /// What a channel really follows. Parts that exist only during a shot and travel with the charge (sound rings of
        /// the fork, containment rings of the lash) take <see cref="Burst"/> and <see cref="Travel"/>: they start anew at
        /// every use, hidden and at their origin, whatever the shown charge does.
        /// </summary>
        private enum Curve { Drive, Shot, Charge, Mark, Burst, Travel }
        private const int CurveCount = 6;

        public ToolRigSpec Spec { get; }
        /// <summary>Seconds a use takes to recharge (the cooldown of the tool's stage); 0 keeps Charge at 1.</summary>
        public float Recharge { get; set; }
        /// <summary>Seconds one use lasts (sweep of the lash): the hit pose stays until then, everything after it comes
        /// later by the same time. 0 = the shot falls as soon as it has risen.</summary>
        public float Sustain { get; set; }
        /// <summary>0 = idle, 1 = full work (before easing).</summary>
        public float Drive { get; private set; }
        /// <summary>True while successful uses, or what they sent out, keep the tool in work mode.</summary>
        public bool Working => busy || sinceStrike < WorkTime;
        /// <summary>Seconds until the shown charge is full again (0 = ready).</summary>
        public float ReadyIn => Recharge <= 0 || sinceUse >= Never ? 0 : Mathf.Max(0, Recharge - sinceUse);

        /// <summary>
        /// The tool's swarm or thrown charge is still out: work mode lasts exactly as long. Once it ends, the rest of the
        /// profile's hold is skipped, but never before the shot is over (its parts are only checked against each other in
        /// work mode). Never set: the profile's hold counts.
        /// </summary>
        public bool Busy
        {
            get => busy;
            set
            {
                if (busy && !value) released = true;
                busy = value;
            }
        }

        private readonly float[] accumulators, values;
        private readonly Curve[] curves;
        private readonly bool[] used = new bool[CurveCount];
        private readonly float[] weights = new float[CurveCount], shares = new float[CurveCount];
        private float sinceStrike = Never, sinceUse = Never, sinceSpent = Never, sinceMark = Never;
        /// <summary>Shown shot and charge at the moment of the last use: both move on from there instead of jumping.</summary>
        private float shotFrom, chargeFrom;
        /// <summary>Held preparation, linear 0..1.</summary>
        private float aim;
        private bool aiming, busy, released;

        public ToolRig(ToolRigSpec spec)
        {
            Spec = spec;
            var channels = spec.Channels;
            accumulators = new float[channels.Length];
            values = new float[channels.Length];
            curves = new Curve[channels.Length];
            for (int c = 0; c < channels.Length; c++)
            {
                bool travels = Travels(channels, channels[c].Part);
                curves[c] = channels[c].By switch
                {
                    RigSource.Drive => Curve.Drive,
                    RigSource.Shot => travels ? Curve.Burst : Curve.Shot,
                    RigSource.Charge => travels ? Curve.Travel : Curve.Charge,
                    _ => Curve.Mark
                };
                used[(int)curves[c]] = true;
            }
            Evaluate();
        }

        /// <summary>The part is hidden unless a shot runs (scale 0 at rest) and moves with the charge meanwhile.</summary>
        private static bool Travels(RigChannel[] channels, string part)
        {
            bool hidden = false, charged = false;
            foreach (var ch in channels)
            {
                if (ch.Part != part) continue;
                hidden |= ch.Kind == RigKind.Scale && ch.By == RigSource.Shot && ch.Idle <= 0;
                charged |= ch.By == RigSource.Charge;
            }
            return hidden && charged;
        }

        /// <summary>Current value of channel <paramref name="channel"/> (degrees, metres, factor or glow).</summary>
        public float Value(int channel) => values[channel];

        /// <summary>Current eased weight of an envelope (0 = idle, 1 = work).</summary>
        public float Weight(RigSource source) => source switch
        {
            RigSource.Drive => At(Curve.Drive, 0),
            RigSource.Shot => At(Curve.Shot, 0),
            RigSource.Charge => At(Curve.Charge, 0),
            _ => At(Curve.Mark, 0)
        };

        /// <summary>Equip or switch (also mid-animation): back to idle without a jump of turning parts. The recharge
        /// keeps running while the tool was put away (<paramref name="awaySeconds"/>), like the real cooldown.</summary>
        public void Reset(float awaySeconds = 0)
        {
            Drive = 0;
            sinceStrike = Never;
            sinceSpent = Never;
            sinceMark = Never;
            shotFrom = chargeFrom = aim = 0;
            aiming = busy = released = false;
            if (sinceUse < Never) sinceUse += Mathf.Max(0, awaySeconds);
            Evaluate();
        }

        /// <summary>A use actually happened (cut, swarm start, throw, scan) and the whole recharge begins.</summary>
        public void Strike() => Strike(Recharge);

        /// <summary>Same when the real time until the next use is known: 0 = the use cost no charge (plants, a chain of
        /// uses), less than <see cref="Recharge"/> = a recharge that runs already goes on (detonator).</summary>
        public void Strike(float readyIn)
        {
            Spend(readyIn);
            shotFrom = At(Curve.Shot, 0);
            sinceStrike = 0;
            released = false;
        }

        /// <summary>Only the charge: the tool is ready again in <paramref name="readyIn"/> seconds.</summary>
        public void Spend(float readyIn)
        {
            chargeFrom = At(Curve.Charge, 0);
            sinceSpent = 0;
            sinceUse = Recharge <= 0 || readyIn <= 0 ? Never : Mathf.Max(0, Recharge - readyIn);
        }

        /// <summary>The scan found something: the target mark comes up.</summary>
        public void Mark() => sinceMark = 0;

        /// <summary>
        /// Held preparation (charging, armed plan): climbs over MarkRise while on, falls over MarkFall when off. Switch it
        /// off in the frame of <see cref="Strike()"/>: with MarkFall = ShotRise the parts pass from the armed to the hit pose
        /// without a jump. While a shot still falls back, the preparation only takes what the shot has left, so parts on
        /// both never go further than one full pose.
        /// </summary>
        public void Aim(bool on) => aiming = on;

        public void Step(float dt)
        {
            if (dt <= 0) return;
            var p = Spec.Profile;
            // The frame is split where work mode ends, so the drive does not depend on the frame rate.
            float work = busy ? dt : Mathf.Clamp(WorkTime - sinceStrike, 0, dt);
            shares[(int)Curve.Drive] = Advance(work, 1 / Mathf.Max(1e-4f, p.SpinUp)) + Advance(dt - work, -1 / Mathf.Max(1e-4f, p.SpinDown));
            for (int i = (int)Curve.Shot; i < CurveCount; i++) shares[i] = used[i] ? Integrate((Curve)i, dt) : 0;
            aim = AimAt(dt);
            if (sinceStrike < Never) sinceStrike += dt;
            if (sinceUse < Never) sinceUse += dt;
            if (sinceSpent < Never) sinceSpent += dt;
            if (sinceMark < Never) sinceMark += dt;
            var channels = Spec.Channels;
            for (int c = 0; c < channels.Length; c++)
            {
                var ch = channels[c];
                float share = shares[(int)curves[c]];
                if (ch.Kind == RigKind.Spin)
                    accumulators[c] = Mathf.Repeat(accumulators[c] + ch.Idle * (dt - share) + ch.Work * share, 360f);
                else
                    accumulators[c] = Mathf.Repeat(accumulators[c] + ch.HzIdle * (dt - share) + ch.HzWork * share, 1f);
            }
            Evaluate();
        }

        private void Evaluate()
        {
            for (int i = 0; i < CurveCount; i++) weights[i] = used[i] ? At((Curve)i, 0) : 0;
            var channels = Spec.Channels;
            for (int c = 0; c < channels.Length; c++)
            {
                var ch = channels[c];
                if (ch.Kind == RigKind.Spin) { values[c] = accumulators[c]; continue; }
                float w = weights[(int)curves[c]];
                float pulse = Mathf.Lerp(ch.PulseIdle, ch.PulseWork, w);
                values[c] = Mathf.Lerp(ch.Idle, ch.Work, w) + pulse * Mathf.Sin(2 * Mathf.PI * (accumulators[c] + ch.Phase));
            }
        }

        /// <summary>Moves the drive for <paramref name="time"/> s at <paramref name="rate"/> per second and returns the
        /// integral of its eased weight meanwhile (Simpson's rule; the drive is linear in time on this piece).</summary>
        private float Advance(float time, float rate)
        {
            if (time <= 0) return 0;
            float from = Drive, raw = from + rate * time, to = Mathf.Clamp01(raw);
            Drive = to;
            // the drive may hit 0 or 1 within the piece: the moving part (cubic in time, exact under Simpson) plus the flat rest
            float moving = raw == to ? time : Mathf.Abs((to - from) / rate);
            float mid = (from + to) * .5f;
            return (Ease(from) + 4 * Ease(mid) + Ease(to)) / 6 * moving + Ease(to) * (time - moving);
        }

        /// <summary>Integral of a time envelope over the next <paramref name="dt"/> seconds (Simpson's rule on short sub-steps).</summary>
        private float Integrate(Curve curve, float dt)
        {
            // at rest nothing has to be sampled
            switch (curve)
            {
                case Curve.Shot:
                case Curve.Burst:
                    if (sinceStrike >= Never) return 0;
                    break;
                case Curve.Charge:
                    if (Recharge <= 0 || sinceUse >= Never) return dt;
                    break;
                case Curve.Travel:
                    if (Recharge <= 0 || sinceStrike >= Never) return dt;
                    break;
                case Curve.Mark:
                    if (sinceMark >= Never && !aiming && aim <= 0) return 0;
                    break;
            }
            int steps = Mathf.Max(1, Mathf.CeilToInt(dt / SubStep));
            float h = dt / steps, sum = 0;
            for (int i = 0; i < steps; i++)
            {
                float t0 = i * h;
                sum += (At(curve, t0) + 4 * At(curve, t0 + h * .5f) + At(curve, t0 + h)) / 6 * h;
            }
            return sum;
        }

        /// <summary>Weight of a curve <paramref name="later"/> seconds from now if no input changes (the drive: now).</summary>
        private float At(Curve curve, float later) => curve switch
        {
            Curve.Drive => Ease(Drive),
            Curve.Shot => ShotAt(later, shotFrom),
            Curve.Burst => ShotAt(later, 0),
            Curve.Charge => ChargeAt(later),
            Curve.Travel => Recharge <= 0 || sinceStrike >= Never ? 1 : Ease(Mathf.Clamp01((sinceStrike + later) / Recharge)),
            _ => Mathf.Max(Pulse(sinceMark + later, Spec.Profile.MarkRise, Spec.Profile.MarkFall),
                Mathf.Min(Ease(AimAt(later)), 1 - ShotAt(later, shotFrom)))
        };

        /// <summary>Seconds the peak of a shot is held beyond its rise.</summary>
        private float Plateau => Mathf.Max(0, Sustain - Spec.Profile.ShotRise);

        /// <summary>Seconds after a use in which work mode lasts by itself.</summary>
        private float WorkTime
        {
            get
            {
                var p = Spec.Profile;
                return (released ? Mathf.Min(p.Hold, p.ShotRise + p.ShotFall) : p.Hold) + Plateau;
            }
        }

        private float ShotAt(float later, float from)
        {
            if (sinceStrike >= Never) return 0;
            var p = Spec.Profile;
            float t = sinceStrike + later;
            if (t < p.ShotRise) return Mathf.Lerp(from, 1, Ease(t / p.ShotRise));
            t -= p.ShotRise + Plateau;
            if (t <= 0) return 1;
            return p.ShotFall <= 0 ? 0 : Ease(Mathf.Clamp01(1 - t / p.ShotFall));
        }

        /// <summary>The refill, and over it the rest of the old charge that runs out while the shot rises.</summary>
        private float ChargeAt(float later)
        {
            if (Recharge <= 0 || sinceUse >= Never) return 1;
            float refill = Ease(Mathf.Clamp01((sinceUse + later) / Recharge)), fall = Spec.Profile.ShotRise;
            if (sinceSpent >= Never || fall <= 0) return refill;
            return Mathf.Max(refill, chargeFrom * Ease(Mathf.Clamp01(1 - (sinceSpent + later) / fall)));
        }

        private float AimAt(float later) => aiming
            ? Mathf.Min(1, aim + later / Mathf.Max(1e-4f, Spec.Profile.MarkRise))
            : Mathf.Max(0, aim - later / Mathf.Max(1e-4f, Spec.Profile.MarkFall));

        private static float Pulse(float t, float rise, float fall)
        {
            if (t >= Never) return 0;
            if (t < rise) return Ease(t / rise);
            return fall <= 0 ? 0 : Ease(Mathf.Clamp01(1 - (t - rise) / fall));
        }

        private static float Ease(float x) => x * x * (3 - 2 * x);
    }
}
