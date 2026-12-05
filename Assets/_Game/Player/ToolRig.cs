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
        /// <summary>One cycle per successful use: rises over ShotRise, falls back over ShotFall.</summary>
        Shot,
        /// <summary>0 right after a use, back to 1 over the tool's cooldown (reload, recharge).</summary>
        Charge,
        /// <summary>Scanner hit: rises over MarkRise after the scan, falls back over MarkFall.</summary>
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
    /// idle values; each successful use (<see cref="Strike"/>) drives the work values through the channel's envelope. A
    /// rejected use never calls Strike, so it shows no work. Pure logic without allocations per step: the caller steps
    /// it and applies <see cref="Value"/> to the parts. Integrals are taken over the frame, so the motion does not depend
    /// on the frame rate.
    /// </summary>
    public sealed class ToolRig
    {
        private const float Never = float.MaxValue;
        private const float SubStep = 1 / 120f;

        public ToolRigSpec Spec { get; }
        /// <summary>Seconds a use takes to recharge (the tool's cooldown); 0 keeps Charge at 1.</summary>
        public float Recharge { get; set; }
        /// <summary>0 = idle, 1 = full work (before easing).</summary>
        public float Drive { get; private set; }
        /// <summary>True while successful uses keep the tool in work mode.</summary>
        public bool Working => sinceStrike < Spec.Profile.Hold;

        private readonly float[] accumulators, values;
        private float sinceStrike = Never, sinceUse = Never, sinceMark = Never;

        public ToolRig(ToolRigSpec spec)
        {
            Spec = spec;
            accumulators = new float[spec.Channels.Length];
            values = new float[spec.Channels.Length];
            Evaluate();
        }

        /// <summary>Current value of channel <paramref name="channel"/> (degrees, metres, factor or glow).</summary>
        public float Value(int channel) => values[channel];

        /// <summary>Current eased weight of an envelope (0 = idle, 1 = work).</summary>
        public float Weight(RigSource source) => source switch
        {
            RigSource.Drive => Ease(Drive),
            RigSource.Shot => Pulse(sinceStrike, Spec.Profile.ShotRise, Spec.Profile.ShotFall),
            RigSource.Charge => ChargeAt(sinceUse),
            _ => Pulse(sinceMark, Spec.Profile.MarkRise, Spec.Profile.MarkFall)
        };

        /// <summary>Equip or switch (also mid-animation): back to idle without a jump of turning parts. The recharge
        /// keeps running while the tool was put away (<paramref name="awaySeconds"/>), like the real cooldown.</summary>
        public void Reset(float awaySeconds = 0)
        {
            Drive = 0;
            sinceStrike = Never;
            sinceMark = Never;
            if (sinceUse < Never) sinceUse += Mathf.Max(0, awaySeconds);
            Evaluate();
        }

        /// <summary>A use actually happened (cut, swarm start, throw, scan).</summary>
        public void Strike()
        {
            sinceStrike = 0;
            sinceUse = 0;
        }

        /// <summary>The scan found something: the target mark comes up.</summary>
        public void Mark() => sinceMark = 0;

        public void Step(float dt)
        {
            if (dt <= 0) return;
            var p = Spec.Profile;
            // The frame is split where work mode ends, so the drive does not depend on the frame rate.
            float work = Mathf.Clamp(p.Hold - sinceStrike, 0, dt);
            float driveShare = Advance(work, 1 / Mathf.Max(1e-4f, p.SpinUp)) + Advance(dt - work, -1 / Mathf.Max(1e-4f, p.SpinDown));
            float shotShare = Integrate(RigSource.Shot, sinceStrike, dt);
            float chargeShare = Integrate(RigSource.Charge, sinceUse, dt);
            float markShare = Integrate(RigSource.Mark, sinceMark, dt);
            if (sinceStrike < Never) sinceStrike += dt;
            if (sinceUse < Never) sinceUse += dt;
            if (sinceMark < Never) sinceMark += dt;
            var channels = Spec.Channels;
            for (int c = 0; c < channels.Length; c++)
            {
                var ch = channels[c];
                float share = ch.By switch
                {
                    RigSource.Drive => driveShare,
                    RigSource.Shot => shotShare,
                    RigSource.Charge => chargeShare,
                    _ => markShare
                };
                if (ch.Kind == RigKind.Spin)
                    accumulators[c] = Mathf.Repeat(accumulators[c] + ch.Idle * (dt - share) + ch.Work * share, 360f);
                else
                    accumulators[c] = Mathf.Repeat(accumulators[c] + ch.HzIdle * (dt - share) + ch.HzWork * share, 1f);
            }
            Evaluate();
        }

        private void Evaluate()
        {
            var channels = Spec.Channels;
            for (int c = 0; c < channels.Length; c++)
            {
                var ch = channels[c];
                if (ch.Kind == RigKind.Spin) { values[c] = accumulators[c]; continue; }
                float w = Weight(ch.By);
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

        /// <summary>Integral of a time envelope over [since, since + dt] (Simpson's rule on short sub-steps).</summary>
        private float Integrate(RigSource source, float since, float dt)
        {
            if (since >= Never) return source == RigSource.Charge ? dt : 0;
            int steps = Mathf.Max(1, Mathf.CeilToInt(dt / SubStep));
            float h = dt / steps, sum = 0;
            for (int i = 0; i < steps; i++)
            {
                float t0 = since + i * h;
                sum += (At(source, t0) + 4 * At(source, t0 + h * .5f) + At(source, t0 + h)) / 6 * h;
            }
            return sum;
        }

        private float At(RigSource source, float t)
        {
            var p = Spec.Profile;
            return source switch
            {
                RigSource.Shot => Pulse(t, p.ShotRise, p.ShotFall),
                RigSource.Charge => ChargeAt(t),
                _ => Pulse(t, p.MarkRise, p.MarkFall)
            };
        }

        private float ChargeAt(float t) => Recharge <= 0 || t >= Never ? 1 : Ease(Mathf.Clamp01(t / Recharge));

        private static float Pulse(float t, float rise, float fall)
        {
            if (t >= Never) return 0;
            if (t < rise) return Ease(t / rise);
            return fall <= 0 ? 0 : Ease(Mathf.Clamp01(1 - (t - rise) / fall));
        }

        private static float Ease(float x) => x * x * (3 - 2 * x);
    }
}
