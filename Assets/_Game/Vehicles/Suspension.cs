using UnityEngine;

namespace PlanetHarvest.Vehicles
{
    /// <summary>
    /// Numbers of one vehicle's suspension (ENTSCHEIDUNGEN.md #526). The running gear follows the ground at once, within
    /// its travel; the body above it is a mass on a damped spring.
    /// </summary>
    public readonly struct SuspensionSpec
    {
        /// <summary>Own frequency of the body on its springs (Hz) and damping (1 = settles without swinging).</summary>
        public readonly float Frequency, Damping;
        /// <summary>Largest way of the body against its running gear: up and down (m), nodding and rolling (degrees).</summary>
        public readonly float Heave, Pitch, Roll;
        /// <summary>
        /// Degrees the nose rises at full throttle (and sinks at full brake), and degrees the right side rises in a full
        /// turn to the right: negative for machines that lean into the curve.
        /// </summary>
        public readonly float Dive, Lean;
        /// <summary>Share of the ground's shape under the stations the body goes along with (0 = stays level, 1 = lies on it).</summary>
        public readonly float Follow;
        /// <summary>Way of the running gear towards the body and away from it (m).</summary>
        public readonly float TravelIn, TravelOut;

        public SuspensionSpec(float frequency, float damping, float heave, float pitch, float roll, float dive, float lean,
            float travelIn, float travelOut, float follow = .5f)
        {
            Frequency = frequency; Damping = damping; Heave = heave; Pitch = pitch; Roll = roll; Dive = dive; Lean = lean;
            TravelIn = travelIn; TravelOut = travelOut; Follow = follow;
        }

        public bool Valid => Frequency > 0 && TravelIn + TravelOut > 0;
        /// <summary>The larger of the two travels: the way a travel signal of 1 stands for.</summary>
        public float FullTravel => Mathf.Max(TravelIn, TravelOut);

        /// <summary>The suspension of a vehicle type; not <see cref="Valid"/> for one that never touches the ground.</summary>
        public static SuspensionSpec Of(VehicleKind kind) => kind switch
        {
            VehicleKind.HoverBike => new SuspensionSpec(2.0f, .8f, .20f, 5, 7, 4, -8, .08f, .06f),
            VehicleKind.HoverHauler => new SuspensionSpec(1.4f, .85f, .22f, 3.5f, 4, 2.5f, -4, .10f, .08f),
            VehicleKind.DriftCollector => new SuspensionSpec(1.1f, .8f, .24f, 4, 5, 3, -6, .12f, .10f),
            VehicleKind.GiantDrill => new SuspensionSpec(1.1f, .9f, .16f, 2, 2.5f, 1.2f, 1, .14f, .10f),
            VehicleKind.BucketWheel => new SuspensionSpec(.7f, 1, .10f, .6f, .8f, .2f, .15f, .18f, .12f),
            VehicleKind.CrystalCrawler => new SuspensionSpec(1.6f, .7f, .18f, 3, 4, 1.5f, 1.5f, .5f, .5f),
            _ => default
        };
    }

    /// <summary>
    /// Suspension of one vehicle, pure (ENTSCHEIDUNGEN.md #526): no scene, no physics engine, no allocation per step.
    /// Each station is a place where the running gear meets the ground. Its travel follows the ground at once; the body
    /// follows the plane through the stations only by a share, as a damped mass, and keeps its own speed when the
    /// chassis below it is jolted. Display only: nothing of it is saved, sent or fed back into where the vehicle stands.
    /// </summary>
    public sealed class Suspension
    {
        /// <summary>Stations a vehicle may have: one travel signal each (<see cref="VehicleRig.Travel0"/> …).</summary>
        public const int MaxStations = 12;
        /// <summary>Longest step of the spring (seconds): longer frames are split, so a frame spike does not shake the body.</summary>
        public const float MaxStep = 1 / 60f;
        /// <summary>Largest jolts taken from the chassis in one step (m/s and degrees per second): beyond that it was set, not driven.</summary>
        public const float MaxLift = 6, MaxNod = 120;
        /// <summary>
        /// Bump stops: beyond this share of its way the body meets a spring so many times stiffer, so it is caught before
        /// the end of the way instead of stopping there in one frame.
        /// </summary>
        public const float SoftShare = .6f, Stiffen = 6;

        private readonly SuspensionSpec spec;
        private readonly float[] x, z, travel;
        private float heave, pitch, roll, heaveSpeed, pitchSpeed, rollSpeed;

        /// <summary>
        /// <paramref name="places"/> = the stations in the frame of the chassis: x to the right, z ahead (metres); y is not read.
        /// </summary>
        public Suspension(SuspensionSpec spec, Vector3[] places)
        {
            this.spec = spec;
            int count = Mathf.Min(places?.Length ?? 0, MaxStations);
            x = new float[count];
            z = new float[count];
            travel = new float[count];
            for (int i = 0; i < count; i++) { x[i] = places[i].x; z[i] = places[i].z; }
        }

        public SuspensionSpec Spec => spec;
        public int Stations => travel.Length;
        /// <summary>The body against its chassis: metres up, degrees nose up, degrees right side up.</summary>
        public float Heave => heave;
        public float Pitch => pitch;
        public float Roll => roll;
        /// <summary>Travel of a station as a signal: 1 = pushed in by <see cref="SuspensionSpec.FullTravel"/>, negative = hanging out.</summary>
        public float Travel(int station) => (uint)station < (uint)travel.Length ? travel[station] : 0;

        /// <summary>
        /// The same for a model drawn at <paramref name="scale"/>: the ways of the spec and the ground are metres of the
        /// world, the rows of the model move metres of the model. The part then follows the ground exactly, as far as the
        /// model's own way reaches.
        /// </summary>
        public float Signal(int station, float scale)
        {
            float full = spec.FullTravel;
            if (full <= 0 || scale <= 1e-4f) return 0;
            return Mathf.Clamp(Travel(station) / scale, -spec.TravelOut / full, spec.TravelIn / full);
        }

        /// <summary>Back to rest at once (the vehicle was set somewhere, not driven there).</summary>
        public void Reset()
        {
            heave = pitch = roll = heaveSpeed = pitchSpeed = rollSpeed = 0;
            for (int i = 0; i < travel.Length; i++) travel[i] = 0;
        }

        /// <summary>
        /// One frame. <paramref name="ground"/> = metres the ground stands above its rest height under each station, seen
        /// from the chassis (NaN = no ground in reach: the gear hangs out). <paramref name="lift"/> = how much the chassis
        /// changed its speed along its up since the last step (m/s), <paramref name="nod"/> and <paramref name="sway"/> the
        /// same for its turning nose-up and right-side-up (degrees per second): the body keeps its own speed against them.
        /// <paramref name="push"/> = throttle (1) to brake (-1), <paramref name="turn"/> = curve to the right (1) or left (-1).
        /// </summary>
        public void Step(float seconds, float[] ground, float lift = 0, float nod = 0, float sway = 0, float push = 0, float turn = 0)
        {
            if (!(seconds > 0)) return;
            Fit(ground, out float level, out float ahead, out float aside);
            float wantHeave = Mathf.Clamp(spec.Follow * level, -spec.Heave, spec.Heave);
            float wantPitch = Mathf.Clamp(spec.Follow * Mathf.Atan(ahead) * Mathf.Rad2Deg + spec.Dive * Mathf.Clamp(push, -1, 1), -spec.Pitch, spec.Pitch);
            float wantRoll = Mathf.Clamp(spec.Follow * Mathf.Atan(aside) * Mathf.Rad2Deg + spec.Lean * Mathf.Clamp(turn, -1, 1), -spec.Roll, spec.Roll);
            if (!float.IsNaN(lift)) heaveSpeed -= Mathf.Clamp(lift, -MaxLift, MaxLift);
            if (!float.IsNaN(nod)) pitchSpeed -= Mathf.Clamp(nod, -MaxNod, MaxNod);
            if (!float.IsNaN(sway)) rollSpeed -= Mathf.Clamp(sway, -MaxNod, MaxNod);
            int steps = Mathf.Clamp(Mathf.CeilToInt(seconds / MaxStep), 1, 12);
            float step = seconds / steps;
            for (int i = 0; i < steps; i++)
            {
                Spring(ref heave, ref heaveSpeed, wantHeave, spec.Heave, step);
                Spring(ref pitch, ref pitchSpeed, wantPitch, spec.Pitch, step);
                Spring(ref roll, ref rollSpeed, wantRoll, spec.Roll, step);
            }
            float full = spec.FullTravel;
            float nose = Mathf.Sin(pitch * Mathf.Deg2Rad), side = Mathf.Sin(roll * Mathf.Deg2Rad);
            for (int i = 0; i < travel.Length; i++)
            {
                float height = ground != null && i < ground.Length ? ground[i] : 0;
                float way = float.IsNaN(height) ? -spec.TravelOut : Mathf.Clamp(height - (heave + z[i] * nose + x[i] * side), -spec.TravelOut, spec.TravelIn);
                travel[i] = full > 0 ? way / full : 0;
            }
        }

        /// <summary>
        /// A damped spring one step on, solved for the end of the step: stable at every frame time. At the end of its way
        /// the body stops instead of bouncing.
        /// </summary>
        private void Spring(ref float value, ref float speed, float want, float limit, float step)
        {
            float w = 2 * Mathf.PI * spec.Frequency;
            // Never before the place the body is meant to rest at: a lean that is asked for is reached.
            float over = Mathf.Abs(value) - Mathf.Max(SoftShare * limit, Mathf.Abs(want));
            if (over > 0) speed -= Mathf.Sign(value) * over * w * w * Stiffen * step;
            speed = (speed - step * w * w * (value - want)) / (1 + 2 * spec.Damping * w * step + w * w * step * step);
            value += speed * step;
            if (value > limit) { value = limit; if (speed > 0) speed = 0; }
            else if (value < -limit) { value = -limit; if (speed < 0) speed = 0; }
        }

        /// <summary>
        /// The plane through the ground under the stations by least squares: its height under the origin (m) and its slope
        /// ahead and to the right (rise per metre). Stations without ground do not count; stations in one line give no
        /// slope across that line.
        /// </summary>
        private void Fit(float[] ground, out float level, out float ahead, out float aside)
        {
            level = ahead = aside = 0;
            if (ground == null) return;
            int count = 0;
            float meanX = 0, meanZ = 0, meanG = 0;
            for (int i = 0; i < travel.Length && i < ground.Length; i++)
            {
                if (float.IsNaN(ground[i])) continue;
                meanX += x[i]; meanZ += z[i]; meanG += ground[i];
                count++;
            }
            if (count == 0) return;
            meanX /= count; meanZ /= count; meanG /= count;
            float xx = 0, zz = 0, xz = 0, xg = 0, zg = 0;
            for (int i = 0; i < travel.Length && i < ground.Length; i++)
            {
                if (float.IsNaN(ground[i])) continue;
                float dx = x[i] - meanX, dz = z[i] - meanZ, dg = ground[i] - meanG;
                xx += dx * dx; zz += dz * dz; xz += dx * dz; xg += dx * dg; zg += dz * dg;
            }
            const float least = 1e-4f;
            float det = xx * zz - xz * xz;
            if (det > least * Mathf.Max(xx * zz, least))
            {
                ahead = (zg * xx - xg * xz) / det;
                aside = (xg * zz - zg * xz) / det;
            }
            else if (zz > least) ahead = zg / zz;
            else if (xx > least) aside = xg / xx;
            level = meanG - ahead * meanZ - aside * meanX;
        }
    }
}
