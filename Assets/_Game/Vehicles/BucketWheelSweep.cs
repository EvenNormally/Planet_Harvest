using PlanetHarvest.Mining;
using UnityEngine;

namespace PlanetHarvest.Vehicles
{
    /// <summary>
    /// Slew of the bucket-wheel excavator (pure, no Unity objects): the boom swings between ±<see cref="Limit"/> at
    /// <see cref="Rate"/> degrees per second and turns back at the limits. Each excavation job is one capsule from the
    /// previous hub position to the current one, and the slew only advances when the next job starts, by at most
    /// <see cref="MaxStepDegrees"/>: the cut is the same at any frame rate (no ribs between jobs, no gaps). The hub is
    /// placed radially at its own spot, <see cref="FloorOverlap"/> below "level + wheel radius", so the wheel bottom
    /// reaches just under the working level across its whole width; <see cref="StripBench.MayRemove"/> clips the rest.
    /// </summary>
    public sealed class BucketWheelSweep
    {
        /// <summary>Largest slew per job (degrees).</summary>
        public const float MaxStepDegrees = 10;
        /// <summary>Seconds between two jobs of the excavator.</summary>
        public const float JobInterval = .5f;
        /// <summary>Metres the wheel bottom reaches below the working level.</summary>
        public const float FloorOverlap = 1;
        /// <summary>Longest capsule (m): a larger jump of the hub (a turn or a stop in between) starts a fresh cut.</summary>
        public const float MaxJump = 6;

        private float pending;

        /// <summary>Slew angle in degrees about the local up (positive turns right, seen from above).</summary>
        public float Angle { get; private set; }
        /// <summary>+1 swinging right, -1 swinging left.</summary>
        public int Direction { get; private set; } = 1;
        public float Limit { get; private set; }
        public float Rate { get; private set; }
        /// <summary>Planet-local hub position at the end of the last job (metres), valid while <see cref="HasHub"/>.</summary>
        public Vector3 LastHub { get; private set; }
        public bool HasHub { get; private set; }
        /// <summary>
        /// Manual pattern: the slew moves only by <see cref="Turn"/>; <see cref="Step"/> leaves it where it is. (The rider
        /// may <see cref="Turn"/> in the pendulum pattern as well.)
        /// </summary>
        public bool Manual { get; set; }

        /// <summary>Slew limit (± degrees) and rate (degrees per second) of the current stage.</summary>
        public void Configure(float limit, float rate)
        {
            Limit = Mathf.Max(0, limit);
            Rate = Mathf.Max(0, rate);
            Angle = Mathf.Clamp(Angle, -Limit, Limit);
        }

        /// <summary>Back to the centre (load, reset); the next cut starts fresh.</summary>
        public void Reset()
        {
            Angle = 0;
            Direction = 1;
            pending = 0;
            HasHub = false;
        }

        /// <summary>Digging stopped or the level changed: the next cut does not connect to the last hub.</summary>
        public void Break()
        {
            HasHub = false;
            pending = 0;
        }

        /// <summary>Slew time that passed while digging (seconds); spent when the next job starts.</summary>
        public void Accumulate(float seconds)
        {
            if (seconds > 0) pending += seconds;
        }

        /// <summary>
        /// The rider slews by <paramref name="degrees"/> (positive right) within ±<see cref="Limit"/>, in either pattern: the
        /// pendulum goes on from there in the direction of the hand, and the time it had gathered is dropped, so it does not
        /// jump on when the hand lets go. Returns the change.
        /// </summary>
        public float Turn(float degrees)
        {
            if (float.IsNaN(degrees)) return 0;
            pending = 0;
            float next = Mathf.Clamp(Angle + degrees, -Limit, Limit);
            float taken = next - Angle;
            Angle = next;
            if (taken != 0) Direction = taken > 0 ? 1 : -1;
            return taken;
        }

        /// <summary>Drive mode: the boom swings back towards the middle by at most <paramref name="degrees"/>.</summary>
        public void Home(float degrees)
        {
            if (!(degrees > 0)) return;
            Angle = Mathf.MoveTowards(Angle, 0, degrees);
            pending = 0;
        }

        /// <summary>
        /// Advances the slew by the accumulated time, at most <see cref="MaxStepDegrees"/> (manual pattern: no step).
        /// Returns the step.
        /// </summary>
        public float Step()
        {
            float step = Mathf.Min(Rate * pending, MaxStepDegrees);
            pending = 0;
            if (Manual || !(Limit > 0) || !(step > 0)) return 0;
            float next = Angle + Direction * step;
            if (next >= Limit) { next = Limit; Direction = -1; }
            else if (next <= -Limit) { next = -Limit; Direction = 1; }
            float taken = Mathf.Abs(next - Angle);
            Angle = next;
            return taken;
        }

        /// <summary>
        /// Planet-local hub position (metres) for a vehicle at <paramref name="position"/> facing
        /// <paramref name="heading"/>: <paramref name="reach"/> metres out along the slewed boom, then radially at
        /// "level + wheel radius - <see cref="FloorOverlap"/>" from the centre.
        /// </summary>
        public static Vector3 Hub(Vector3 position, Vector3 heading, float angle, float reach, float level, float wheelRadius)
        {
            Vector3 up = position.sqrMagnitude > 1e-8f ? position.normalized : Vector3.up;
            Vector3 forward = Vector3.ProjectOnPlane(heading, up);
            if (forward.sqrMagnitude < 1e-8f) forward = Vector3.Cross(up, Mathf.Abs(up.y) < .9f ? Vector3.up : Vector3.right);
            forward.Normalize();
            Vector3 boom = Quaternion.AngleAxis(angle, up) * forward;
            Vector3 over = position + boom * reach;
            return over.normalized * (level + wheelRadius - FloorOverlap);
        }

        /// <summary>
        /// Starts the next job: advances the slew and returns the capsule (cell units) from the last hub to the new one
        /// (a sphere at the new hub when there is no last hub or it jumped further than <see cref="MaxJump"/>).
        /// </summary>
        public ExcavationShape NextCut(Vector3 position, Vector3 heading, float level, float reach, float wheelRadius, float cellSize)
        {
            Step();
            Vector3 hub = Hub(position, heading, Angle, reach, level, wheelRadius);
            Vector3 from = HasHub && (hub - LastHub).sqrMagnitude <= MaxJump * MaxJump ? LastHub : hub;
            LastHub = hub;
            HasHub = true;
            return new ExcavationShape(from / cellSize, hub / cellSize, wheelRadius / cellSize);
        }
    }
}
