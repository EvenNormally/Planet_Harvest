using PlanetHarvest.Vehicles;
using UnityEngine;

namespace PlanetHarvest.Audio
{
    /// <summary>How heavy the knocks of a vehicle type sound (pure).</summary>
    public static class VehicleWeight
    {
        /// <summary>Volume of a landing, a bump or a knock of the suspension against that of the heaviest machine.</summary>
        public static float Of(VehicleKind kind) => kind switch
        {
            VehicleKind.HoverBike => .5f,
            VehicleKind.DriftCollector => .55f,
            VehicleKind.HoverHauler => .75f,
            VehicleKind.CrystalCrawler => .9f,
            _ => 1
        };

        /// <summary>Pitch of the same sounds: small and light is higher.</summary>
        public static float Pitch(VehicleKind kind) => kind switch
        {
            VehicleKind.HoverBike => 1.25f,
            VehicleKind.DriftCollector => 1.15f,
            VehicleKind.HoverHauler => 1,
            VehicleKind.CrystalCrawler => .95f,
            VehicleKind.GiantDrill => .85f,
            _ => .75f
        };
    }

    /// <summary>
    /// Hears the struts of one vehicle: a knock when a station is pushed in much faster than the running gear usually
    /// follows the ground (pure). After a knock it takes a harder one for a moment, so rough ground does not drum.
    /// </summary>
    public sealed class ThumpWatch
    {
        /// <summary>Share of the full travel a station must run ahead of its own slow follower, and where it is ready again.</summary>
        public const float Hit = .35f, Ready = .15f;
        /// <summary>Time constant of the follower and shortest time between two knocks (s).</summary>
        public const float Lag = .06f, Gap = .35f;
        /// <summary>How much harder the next knock must be, at most, and how fast that is forgotten (s).</summary>
        public const float Tire = .15f, MostTired = .35f, Rest = 1;

        private readonly float[] slow = new float[Suspension.MaxStations];
        /// <summary>How far a station has run ahead in the push that is under way, 0 without one: it knocks when the push ends.</summary>
        private readonly float[] push = new float[Suspension.MaxStations];
        private readonly bool[] hit = new bool[Suspension.MaxStations];
        private float wait, tired;
        private bool seen;

        /// <summary>Forgets the travel (the body was set somewhere, nobody drives).</summary>
        public void Reset()
        {
            seen = false;
            wait = tired = 0;
        }

        /// <summary>
        /// The travel of the first <paramref name="count"/> stations now (1 = pushed in, negative = hanging out). Returns
        /// the strength of a knock (0 … 1), 0 without one.
        /// </summary>
        public float Step(float[] travel, int count, float seconds)
        {
            count = Mathf.Min(count, Mathf.Min(travel.Length, slow.Length));
            if (!(seconds > 0)) return 0;
            if (!seen)
            {
                for (int i = 0; i < count; i++)
                {
                    slow[i] = travel[i];
                    push[i] = 0;
                    hit[i] = false;
                }
                seen = true;
                return 0;
            }
            wait -= seconds;
            tired *= Mathf.Exp(-seconds / Rest);
            float hardest = 0;
            for (int i = 0; i < count; i++)
            {
                float ahead = travel[i] - slow[i];
                slow[i] = EngineTone.Follow(slow[i], travel[i], Lag, seconds);
                if (hit[i])
                {
                    if (ahead < Ready) hit[i] = false;
                    continue;
                }
                if (push[i] <= 0 && ahead < Hit + tired) continue;
                if (ahead > push[i])
                {
                    push[i] = ahead;
                    continue;
                }
                hardest = Mathf.Max(hardest, push[i]);
                push[i] = 0;
                hit[i] = true;
            }
            if (hardest <= 0 || wait > 0) return 0;
            wait = Gap;
            tired = Mathf.Min(MostTired, tired + Tire);
            return Mathf.Lerp(.35f, 1, (hardest - Hit) / (1 - Hit));
        }
    }

    /// <summary>
    /// Hears a vehicle come down after a fall, from its speed towards the planet alone (pure). A fall gathers speed bit by
    /// bit, a slope has it at once: that tells the two apart. <c>default</c> is ready to use.
    /// </summary>
    public struct FallWatch
    {
        /// <summary>Slowest landing that is heard (m/s) and the one that is heard in full.</summary>
        public const float Least = 4, Full = 12;
        /// <summary>From this speed on it may be a fall; how long one takes at least to reach <see cref="Least"/> (s).</summary>
        public const float Begins = 1, Shortest = .08f;
        /// <summary>
        /// Way covered until <see cref="Least"/> as a share of what that speed had covered from the start: half in a free
        /// fall, all of it down a slope.
        /// </summary>
        public const float Gathered = .75f;
        /// <summary>Landing: the speed drops below this share of the highest within so many seconds.</summary>
        public const float Drops = .4f, Within = .3f;

        private float air, way, peak, since;
        private bool judged, falls;

        public void Reset() => this = default;

        /// <summary>One frame. Returns the speed (m/s) a fall ended with in this frame, otherwise 0.</summary>
        public float Step(float sink, float seconds)
        {
            if (!(seconds > 0)) return 0;
            if (falls && peak >= Least && sink < Drops * peak)
            {
                float speed = peak;
                this = default;
                return speed;
            }
            if (sink < Begins)
            {
                this = default;
                return 0;
            }
            air += seconds;
            way += sink * seconds;
            since += seconds;
            if (!judged && sink >= Least)
            {
                judged = true;
                falls = air >= Shortest && way <= Gathered * air * sink;
            }
            // Slowed down gently (thrusters, a long run-out) it is no landing: the highest speed is only remembered briefly.
            if (sink >= peak || since > Within)
            {
                peak = sink;
                since = 0;
            }
            return 0;
        }

        /// <summary>Volume of a landing at this speed (0 … 1).</summary>
        public static float Volume(float speed) => speed < Least ? 0 : Mathf.Lerp(.4f, 1, (speed - Least) / (Full - Least));
    }

    /// <summary>
    /// Hears a hover vehicle run into something: it loses speed faster than its own brakes could take it (pure).
    /// <c>default</c> is ready to use.
    /// </summary>
    public struct ImpactWatch
    {
        /// <summary>Time constant that evens out single frames, time before the next bump (s), margin over the vehicle's own braking.</summary>
        public const float Lag = .04f, Gap = .5f, Margin = 1.3f;

        private float pace, high, wait;

        public void Reset() => this = default;

        /// <summary>Loss of speed that counts as a bump (m/s) for a vehicle that brakes with <paramref name="brake"/> m/s².</summary>
        public static float Least(float brake) => 2.5f + .05f * brake;

        /// <summary>
        /// One frame at <paramref name="speed"/> (m/s). <paramref name="least"/>: loss that counts. Returns the strength of a
        /// bump (0 … 1), 0 without one.
        /// </summary>
        public float Step(float speed, float brake, float least, float seconds)
        {
            if (!(seconds > 0)) return 0;
            wait -= seconds;
            pace = EngineTone.Follow(pace, speed, Lag, seconds);
            high = Mathf.Max(pace, high - Margin * brake * seconds);
            float lost = high - pace;
            if (lost < least) return 0;
            high = pace;
            if (wait > 0) return 0;
            wait = Gap;
            return Mathf.Lerp(.4f, 1, (lost - least) / least);
        }
    }

    /// <summary>Tells once when a hold gets full (pure): not for one that already is, and not again while it hovers at the brim.</summary>
    public struct FullWatch
    {
        /// <summary>Share below which it counts as emptied again, and the shortest time between two signals (s).</summary>
        public const float Emptied = .95f, Gap = 5;

        private bool known, full;
        private float wait;

        public void Reset() => this = default;

        /// <summary>One frame: whether the hold takes nothing more, and the share in use.</summary>
        public bool Step(bool isFull, float share, float seconds)
        {
            wait -= seconds;
            if (!known)
            {
                known = true;
                full = isFull;
                return false;
            }
            if (full)
            {
                if (!isFull && share < Emptied) full = false;
                return false;
            }
            if (!isFull) return false;
            full = true;
            if (wait > 0) return false;
            wait = Gap;
            return true;
        }
    }

    /// <summary>
    /// How fast something moves whose place follows from the progress of an order (pure): crane, turntable. A jump (load, a
    /// correction by the host) is no movement. <c>default</c> is ready to use.
    /// </summary>
    public struct RateWatch
    {
        /// <summary>Time constant of the level (s).</summary>
        public const float Lag = .12f;

        private float last;
        private bool seen;
        /// <summary>Share of the full speed, eased (0 … 1).</summary>
        public float Rate { get; private set; }

        public void Reset() => this = default;

        /// <summary>One frame. <paramref name="full"/>: speed per second that counts as 1; <paramref name="jump"/>: way in one frame that is none.</summary>
        public void Step(float value, float full, float jump, float seconds)
        {
            if (!(seconds > 0)) return;
            float moved = Mathf.Abs(value - last), rate = 0;
            if (seen && moved < jump) rate = Mathf.Clamp01(moved / seconds / full);
            last = value;
            seen = true;
            Rate = EngineTone.Follow(Rate, rate, Lag, seconds);
        }

        /// <summary>Loudness of the moving machine: heard even when slow, silent when it stands.</summary>
        public float Level => Rate < .03f ? 0 : Mathf.Lerp(.4f, 1, Rate);
        public float Pitch => Mathf.Lerp(.85f, 1.15f, Rate);
    }
}
