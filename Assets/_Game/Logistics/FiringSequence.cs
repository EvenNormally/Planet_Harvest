using System;
using PlanetHarvest.Progression;

namespace PlanetHarvest.Logistics
{
    /// <summary>What the cannon is doing after the firing button was pressed.</summary>
    public enum FiringPhase
    {
        Idle,
        /// <summary>The breech locks: the barrel settles, horn and warning lights.</summary>
        Lock,
        /// <summary>The charge climbs the barrel segment by segment; steam, sparks, the deck trembles.</summary>
        Charge,
        /// <summary>The shot has left the barrel and is on its way to orbit.</summary>
        Flight,
        /// <summary>The stage has arrived; barrel and smoke cool down (picture only).</summary>
        Afterglow
    }

    /// <summary>Everything the scene shows at one moment of the firing sequence (see <see cref="FiringSequence.At"/>).</summary>
    public readonly struct FiringFrame
    {
        public readonly FiringPhase Phase;
        /// <summary>Seconds since the button, and since the shot left the barrel (negative before).</summary>
        public readonly float Age, Since;
        /// <summary>Charge in the barrel (0 … 1); it drops to 0 with the shot.</summary>
        public readonly float Charge;
        /// <summary>Barrel segments the charge has reached, counted from the breech (0 = none).</summary>
        public readonly int LitSegments;
        /// <summary>Trembling of the deck (0 … 1, 1 = the shot itself).</summary>
        public readonly float Rumble;
        /// <summary>Way of the barrel into the breech as a share of the full recoil (0 … 1).</summary>
        public readonly float Recoil;
        /// <summary>How far the fire lever is pulled (0 … 1).</summary>
        public readonly float Lever;
        /// <summary>Glow of the muzzle (0 … 1).</summary>
        public readonly float Heat;
        /// <summary>Light on deck and landscape (0 … 1).</summary>
        public readonly float Flash;
        /// <summary>Steam from the valves and smoke from the muzzle (0 … 1).</summary>
        public readonly float Steam, Smoke;
        /// <summary>Height of the shell above the muzzle (m, 0 before the shot).</summary>
        public readonly float Height;

        public bool Active => Phase != FiringPhase.Idle;
        /// <summary>The shot has left the barrel.</summary>
        public bool Fired => Phase == FiringPhase.Flight || Phase == FiringPhase.Afterglow;
        /// <summary>Topmost segment the charge has reached (0-based), or -1.</summary>
        public int Segment => LitSegments - 1;

        internal FiringFrame(FiringPhase phase, float age, float since, float charge, int litSegments, float rumble, float recoil,
            float lever, float heat, float flash, float steam, float smoke, float height)
        {
            Phase = phase;
            Age = age;
            Since = since;
            Charge = charge;
            LitSegments = litSegments;
            Rumble = rumble;
            Recoil = recoil;
            Lever = lever;
            Heat = heat;
            Flash = flash;
            Steam = steam;
            Smoke = smoke;
            Height = height;
        }
    }

    /// <summary>
    /// Timetable of a shot, from the button to the last smoke: lock, charge, shot, flight, afterglow. A pure function of
    /// the seconds since the button, so host, guests and a loaded save show the same moment. The rules know only the way
    /// to the arrival (<see cref="EarthFreight.ShotSeconds"/>); the afterglow is picture and sound.
    /// </summary>
    public static class FiringSequence
    {
        /// <summary>The breech is locked and the charge starts (s after the button).</summary>
        public const float LockSeconds = 2;
        /// <summary>The shot leaves the barrel, arrives in orbit, and the last smoke is gone (s after the button).</summary>
        public const float BlastAt = EarthFreight.IgnitionSeconds, ArriveAt = EarthFreight.ShotSeconds, EndAt = 30;
        /// <summary>Share of the charging time after which the topmost segment glows.</summary>
        public const float SegmentShare = .9f;
        /// <summary>The barrel settles by this share of the recoil while the breech locks.</summary>
        public const float SettleShare = .1f;
        /// <summary>The barrel slams down this fast and creeps back over this time (s).</summary>
        public const float SlamSeconds = .09f, ReturnSeconds = 3;
        /// <summary>Attack and length of the flash (s).</summary>
        public const float FlashAttack = .04f, FlashSeconds = 1.8f;
        /// <summary>The muzzle smokes this long after the shot (s).</summary>
        public const float SmokeSeconds = 14;
        /// <summary>Speed (m/s) and acceleration (m/s²) of the shown shell.</summary>
        public const float ShellSpeed = 70, ShellPush = 18;

        /// <summary>Seconds since the button from the replicated progress of the shot (0 … 1).</summary>
        public static float AgeOf(float shotProgress) => shotProgress * EarthFreight.ShotSeconds;

        public static FiringPhase PhaseAt(float age) =>
            !(age >= 0) || age >= EndAt ? FiringPhase.Idle
            : age < LockSeconds ? FiringPhase.Lock
            : age < BlastAt ? FiringPhase.Charge
            : age < ArriveAt ? FiringPhase.Flight : FiringPhase.Afterglow;

        /// <summary>The moment <paramref name="age"/> seconds after the button, for a barrel of <paramref name="segments"/> segments.</summary>
        public static FiringFrame At(float age, int segments)
        {
            var phase = PhaseAt(age);
            if (phase == FiringPhase.Idle) return default;
            float since = age - BlastAt;
            if (since < 0)
            {
                float locking = Clamp01(age / LockSeconds), charge = Clamp01((age - LockSeconds) / (BlastAt - LockSeconds));
                int lit = phase == FiringPhase.Lock || segments <= 0 ? 0 : Math.Min(segments, 1 + (int)(charge / SegmentShare * segments));
                float square = charge * charge;
                // Settled in the breech; the growing charge makes the barrel shiver.
                float recoil = SettleShare * Smooth(locking) + .012f * square * (float)Math.Sin(since * 55);
                float lever = age < .25f ? Smooth(age / .25f) : 1 - Smooth((age - LockSeconds) / 1.5f);
                float steam = phase == FiringPhase.Lock ? .25f * locking : .25f + .75f * charge;
                return new FiringFrame(phase, age, since, charge, lit, .06f * locking + .54f * square, recoil, lever, .4f * square,
                    .08f * square, steam, 0, 0);
            }
            float slam = Clamp01(since / SlamSeconds), back = 1 - Clamp01((since - SlamSeconds) / ReturnSeconds);
            float way = since < SlamSeconds ? SettleShare + (1 - SettleShare) * slam : back * back;
            float cool = 1 - Clamp01(since / (EndAt - BlastAt)), fade = 1 - Clamp01((since - FlashAttack) / (FlashSeconds - FlashAttack));
            float still = 1 - Clamp01(since / 6);
            float flight = Math.Min(since, ArriveAt - BlastAt);
            return new FiringFrame(phase, age, since, 1 - Clamp01(since / .25f), 0, still * still * still, way, 0, cool * cool,
                since < FlashAttack ? .08f + .92f * since / FlashAttack : fade * fade, 1 - Clamp01(since / 3), 1 - Clamp01(since / SmokeSeconds),
                ShellSpeed * flight + .5f * ShellPush * flight * flight);
        }

        private static float Clamp01(float value) => value < 0 ? 0 : value > 1 ? 1 : value;

        private static float Smooth(float value)
        {
            value = Clamp01(value);
            return value * value * (3 - 2 * value);
        }
    }

    /// <summary>
    /// Follows the shot of the freight on one machine. The host's progress is exact; a guest hears it ten times a second,
    /// so its clock runs on by itself and is only pulled towards what it hears. After the arrival it runs on to the end of
    /// the afterglow. <see cref="Began"/>, <see cref="Fired"/> and <see cref="Arrived"/> hold for one step each.
    /// </summary>
    public sealed class FiringClock
    {
        /// <summary>A shot noticed up to this long after it left the barrel is still shown and heard (s).</summary>
        public const float LateBlast = .5f;
        /// <summary>A guest's clock that is off by more than this jumps instead of being pulled (s).</summary>
        public const float MaxDrift = 1;

        private bool flying;
        /// <summary>Seconds since the button; negative while nothing is shown.</summary>
        public float Age { get; private set; } = -1;
        public bool Began { get; private set; }
        public bool Fired { get; private set; }
        public bool Arrived { get; private set; }

        /// <summary>Takes over a loaded or joined state: a running shot continues in its phase, nothing is replayed.</summary>
        public void Snap(bool shot, float progress)
        {
            Began = Fired = Arrived = false;
            flying = shot;
            Age = shot ? FiringSequence.AgeOf(progress) : -1;
        }

        /// <param name="exact">The progress is this machine's own (host, solo), not one received now and then.</param>
        public void Step(float seconds, bool shot, float progress, bool exact)
        {
            Began = Fired = Arrived = false;
            float before = Age;
            if (shot)
            {
                float told = FiringSequence.AgeOf(progress);
                if (!flying || told < Age - MaxDrift)
                {
                    Began = true;
                    before = -1;
                    Age = told;
                }
                else if (exact || told > Age + MaxDrift) Age = Math.Max(Age, told);
                else
                {
                    float gap = Math.Max(-.5f, Math.Min(.5f, told - Age));
                    // The arrival is the host's to announce.
                    Age = Math.Max(Age, Math.Min(Age + seconds * (1 + gap), FiringSequence.ArriveAt - .001f));
                }
                Fired = before < FiringSequence.BlastAt && Age >= FiringSequence.BlastAt && Age < FiringSequence.BlastAt + LateBlast;
            }
            else if (flying)
            {
                // Arrived; or taken away before the shot (developer mode), then nothing is left to show.
                Arrived = Age >= FiringSequence.BlastAt;
                Age = Arrived ? Math.Max(Age + seconds, FiringSequence.ArriveAt) : -1;
            }
            else if (Age >= 0)
            {
                Age += seconds;
                if (Age >= FiringSequence.EndAt) Age = -1;
            }
            flying = shot;
        }
    }
}
