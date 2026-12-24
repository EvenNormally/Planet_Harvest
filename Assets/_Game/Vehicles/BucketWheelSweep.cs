using PlanetHarvest.Mining;
using UnityEngine;

namespace PlanetHarvest.Vehicles
{
    /// <summary>
    /// Slew of the bucket-wheel excavator (pure, no Unity objects). The superstructure turns all the way round: the rider
    /// slews without a stop (<see cref="Turn"/>), the angle runs in (-180°, 180°]. The pendulum swings ±<see cref="Limit"/>
    /// about <see cref="Centre"/> at <see cref="Rate"/> degrees per second, frame by frame (<see cref="Swing"/>), easing
    /// into and out of its turning points; the hand drags the arc along once it reaches an end of it. Each excavation job
    /// is one capsule from the hub of the last cut to the hub now, so the cut has no ribs and no gaps at any frame rate:
    /// the pendulum never runs more than <see cref="MaxStepDegrees"/> ahead of the last cut, and at a turning point it
    /// waits until a cut has taken the end of the arc (<see cref="AtEdge"/>). The hub is placed radially at its own spot,
    /// <see cref="FloorOverlap"/> below "level + wheel radius", so the wheel bottom reaches just under the working level
    /// across its whole width; <see cref="StripBench.MayRemove"/> clips the rest.
    /// </summary>
    public sealed class BucketWheelSweep
    {
        /// <summary>Largest slew of the pendulum between two cuts (degrees); beyond it the wheel waits for the cut.</summary>
        public const float MaxStepDegrees = 15;
        /// <summary>Seconds between two jobs of the excavator.</summary>
        public const float JobInterval = .5f;
        /// <summary>Metres the wheel bottom reaches below the working level.</summary>
        public const float FloorOverlap = 1;
        /// <summary>Longest capsule (m): a larger jump of the hub (a turn or a stop in between) starts a fresh cut.</summary>
        public const float MaxJump = 6;
        /// <summary>The pendulum reaches its full rate in 1 / Ease seconds and brakes as quickly before a turning point.</summary>
        public const float Ease = 4;
        /// <summary>Share of the rate the pendulum keeps while braking, so it arrives at the turning point.</summary>
        private const float Creep = .12f;

        /// <summary>Offset from <see cref="Centre"/> in degrees, within ±<see cref="Limit"/>.</summary>
        private float offset;
        /// <summary>Speed of the pendulum along <see cref="Direction"/> (degrees per second).</summary>
        private float speed;
        /// <summary>Slew angle of the last cut, valid while <see cref="HasHub"/>.</summary>
        private float cutAngle;

        /// <summary>Slew angle in degrees about the local up (positive turns right, seen from above), in (-180, 180].</summary>
        public float Angle => Wrap(Centre + offset);
        /// <summary>Middle of the pendulum arc (degrees, same sense as <see cref="Angle"/>).</summary>
        public float Centre { get; private set; }
        /// <summary>+1 swinging right, -1 swinging left.</summary>
        public int Direction { get; private set; } = 1;
        /// <summary>Half width of the pendulum arc (degrees).</summary>
        public float Limit { get; private set; }
        public float Rate { get; private set; }
        /// <summary>Planet-local hub position at the end of the last job (metres), valid while <see cref="HasHub"/>.</summary>
        public Vector3 LastHub { get; private set; }
        public bool HasHub { get; private set; }
        /// <summary>The pendulum stands at a turning point and waits for the cut that takes the end of the arc.</summary>
        public bool AtEdge { get; private set; }
        /// <summary>
        /// Manual pattern: the slew moves only by <see cref="Turn"/>; <see cref="Swing"/> leaves it where it is. (The rider
        /// may <see cref="Turn"/> in the pendulum pattern as well.)
        /// </summary>
        public bool Manual { get; set; }

        /// <summary>Angle in (-180, 180].</summary>
        public static float Wrap(float degrees) => Mathf.DeltaAngle(0, degrees);

        /// <summary>Half width of the pendulum arc (± degrees) and rate (degrees per second) of the current stage.</summary>
        public void Configure(float limit, float rate)
        {
            Limit = Mathf.Max(0, limit);
            Rate = Mathf.Max(0, rate);
            Place(Angle);
        }

        /// <summary>Keeps the angle and moves the arc just far enough that the angle lies inside it.</summary>
        private void Place(float angle)
        {
            float inside = Mathf.Clamp(offset, -Limit, Limit);
            Centre = Wrap(angle - inside);
            offset = inside;
        }

        /// <summary>Back to the centre (load, reset); the next cut starts fresh.</summary>
        public void Reset()
        {
            Centre = 0;
            offset = 0;
            Direction = 1;
            speed = 0;
            AtEdge = false;
            HasHub = false;
        }

        /// <summary>Digging stopped or the level changed: the next cut does not connect to the last hub.</summary>
        public void Break()
        {
            HasHub = false;
            speed = 0;
        }

        /// <summary>
        /// The rider slews by <paramref name="degrees"/> (positive right), without a stop and in either pattern. Inside the
        /// pendulum arc the arc stays; at its end the hand drags it along. The pendulum goes on from there in the direction
        /// of the hand. Returns the change.
        /// </summary>
        public float Turn(float degrees)
        {
            if (float.IsNaN(degrees) || float.IsInfinity(degrees) || degrees == 0) return 0;
            float angle = Angle + degrees;
            offset += degrees;
            Place(angle);
            Direction = degrees > 0 ? 1 : -1;
            speed = 0;
            AtEdge = false;
            return degrees;
        }

        /// <summary>
        /// Drive mode: the boom swings back to straight ahead by at most <paramref name="degrees"/>, the shorter way round.
        /// </summary>
        public void Home(float degrees)
        {
            if (!(degrees > 0)) return;
            float angle = Mathf.MoveTowardsAngle(Angle, 0, degrees);
            offset = Mathf.Clamp(Wrap(angle), -Limit, Limit);
            Centre = Wrap(angle - offset);
            speed = 0;
            AtEdge = false;
        }

        /// <summary>
        /// The pendulum swings for <paramref name="seconds"/> (one frame): towards the end of its arc, braking before it,
        /// and no further than <see cref="MaxStepDegrees"/> from the last cut. Without a cut to connect to, in the manual
        /// pattern and at a turning point that no cut has taken yet it stands. Returns the degrees it moved.
        /// </summary>
        public float Swing(float seconds)
        {
            if (Manual || !(Limit > 0) || !(Rate > 0) || !(seconds > 0) || !HasHub || AtEdge)
            {
                speed = 0;
                return 0;
            }
            float room = Limit - Direction * offset;
            float lead = MaxStepDegrees - Direction * Mathf.DeltaAngle(cutAngle, Angle);
            if (lead <= 0)
            {
                speed = 0;
                return 0;
            }
            float push = Rate * Ease;
            float braking = Mathf.Sqrt(2 * push * Mathf.Max(0, room)) + Rate * Creep;
            speed = Mathf.MoveTowards(speed, Mathf.Min(Rate, braking), push * seconds);
            float step = Mathf.Min(speed * seconds, Mathf.Max(0, room), lead);
            offset += Direction * step;
            if (room - step <= 1e-3f)
            {
                offset = Direction * Limit;
                AtEdge = true;
                speed = 0;
            }
            return step;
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
        /// Starts the next job: the capsule (cell units) from the hub of the last cut to the hub now (a sphere at the hub
        /// when there is no last hub or it jumped further than <see cref="MaxJump"/>). A pendulum that waited at a turning
        /// point swings back from here.
        /// </summary>
        public ExcavationShape NextCut(Vector3 position, Vector3 heading, float level, float reach, float wheelRadius, float cellSize)
        {
            Vector3 hub = Hub(position, heading, Angle, reach, level, wheelRadius);
            Vector3 from = HasHub && (hub - LastHub).sqrMagnitude <= MaxJump * MaxJump ? LastHub : hub;
            LastHub = hub;
            HasHub = true;
            cutAngle = Angle;
            if (AtEdge)
            {
                AtEdge = false;
                Direction = -Direction;
            }
            return new ExcavationShape(from / cellSize, hub / cellSize, wheelRadius / cellSize);
        }
    }
}
