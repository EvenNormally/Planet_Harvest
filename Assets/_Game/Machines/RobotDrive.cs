using UnityEngine;

namespace PlanetHarvest.Machines
{
    /// <summary>
    /// Movement of a robot's body over the planet (pure, planet space): speeds up and slows down, turns at a limited rate and
    /// keeps its heading level with the ground while it goes around the sphere. The height is set separately.
    /// </summary>
    public sealed class RobotDrive
    {
        /// <summary>Longest step of the integration (s); longer frames are divided.</summary>
        private const float LongestStep = .04f;
        private const int MostSteps = 32;

        private readonly float accel, turnSpeed, turnAccel;
        private float speed;
        private bool reversing;

        /// <summary>Point on the ground below the body's middle.</summary>
        public Vector3 Position { get; private set; }
        /// <summary>Level direction the body faces.</summary>
        public Vector3 Ahead { get; private set; } = Vector3.forward;
        public Vector3 Velocity { get; private set; }
        /// <summary>Turn about the up axis (degrees/s) and the turn of the last tick (degrees).</summary>
        public float TurnRate { get; private set; }
        public float Turned { get; private set; }
        /// <summary>Way along the heading in the last tick (m, backwards negative).</summary>
        public float Rolled { get; private set; }
        public Vector3 Up => Position.normalized;
        public Quaternion Heading => RobotIk.Frame(Ahead, Position);

        public RobotDrive(float accel, float turnSpeed, float turnAccel)
        {
            this.accel = accel;
            this.turnSpeed = turnSpeed;
            this.turnAccel = turnAccel;
        }

        public void Place(Vector3 position, Vector3 ahead)
        {
            Position = position;
            Vector3 level = RobotIk.Level(ahead, Up);
            Ahead = level != Vector3.zero ? level : RobotIk.Frame(Vector3.forward, Up) * Vector3.forward;
            Velocity = Vector3.zero;
            TurnRate = Turned = Rolled = speed = 0;
            reversing = false;
        }

        /// <summary>New distance from the planet centre (m), the place on the sphere stays.</summary>
        public void SetRadius(float radius)
        {
            if (radius > 1 && !float.IsInfinity(radius)) Position = Up * radius;
        }

        /// <summary>Held at another point of the same height (border of the zone): the speed against the border is lost.</summary>
        public void Hold(Vector3 direction)
        {
            Vector3 held = direction.normalized * Position.magnitude, back = held - Position;
            float length = back.magnitude;
            if (length < 1e-5f) return;
            back /= length;
            Velocity -= back * Mathf.Min(0, Vector3.Dot(Velocity, back));
            Position = held;
        }

        /// <summary>Level way to a point and its length.</summary>
        public Vector3 To(Vector3 goal, out float distance)
        {
            Vector3 up = Up, way = goal - Position;
            way -= up * Vector3.Dot(way, up);
            distance = way.magnitude;
            return distance > 1e-4f ? way / distance : Vector3.zero;
        }

        /// <summary>Legs: goes to a point in any direction while the body turns to <paramref name="face"/>.</summary>
        public void Walk(Vector3 goal, Vector3 face, float most, float dt)
        {
            Begin(dt, out int steps, out float h);
            for (int i = 0; i < steps; i++)
            {
                Vector3 way = To(goal, out float distance);
                Velocity += Vector3.ClampMagnitude(way * Approach(distance, most, accel) - Velocity, accel * h);
                Turn(face, h);
                Move(Velocity * h);
            }
        }

        /// <summary>
        /// Tracks: drives only along its heading. Turns on the spot towards a point beside or behind it, in a curve otherwise;
        /// near points behind it are reached backwards. At the goal it turns to <paramref name="face"/>.
        /// </summary>
        public void Roll(Vector3 goal, Vector3 face, float most, float dt)
        {
            Begin(dt, out int steps, out float h);
            for (int i = 0; i < steps; i++)
            {
                Vector3 way = To(goal, out float distance);
                float along = Vector3.Dot(way, Ahead) * distance, wanted;
                if (distance < .7f)
                {
                    // Close enough sideways: only the rest ahead or behind is driven.
                    wanted = Mathf.Sign(along) * Approach(Mathf.Abs(along), most, accel);
                    Turn(face, h);
                    reversing = false;
                }
                else
                {
                    float off = Mathf.Abs(RobotIk.Angle(Ahead, way, Up));
                    reversing = distance < 5 && off > (reversing ? 80 : 125);
                    Turn(reversing ? -way : way, h);
                    if (reversing) off = 180 - off;
                    float straight = Mathf.Clamp01((70 - off) / 55);
                    wanted = Approach(distance, most * (reversing ? .6f : 1), accel) * straight * (reversing ? -1 : 1);
                }
                speed = Mathf.MoveTowards(speed, wanted, accel * h);
                Velocity = Ahead * speed;
                Move(Velocity * h);
            }
        }

        private void Begin(float dt, out int steps, out float h)
        {
            Rolled = Turned = 0;
            steps = dt > 0 ? Mathf.Min(MostSteps, Mathf.CeilToInt(dt / LongestStep)) : 0;
            h = steps > 0 ? Mathf.Min(dt / steps, LongestStep) : 0;
        }

        /// <summary>Speed from which the rest of the way is enough to stop.</summary>
        private static float Approach(float distance, float most, float brake) =>
            distance < .004f ? 0 : Mathf.Min(most, Mathf.Min(Mathf.Sqrt(1.5f * brake * distance), distance * 6));

        private void Turn(Vector3 face, float h)
        {
            float off = face == Vector3.zero ? 0 : RobotIk.Angle(Ahead, face, Up);
            float wanted = Mathf.Sign(off) * Approach(Mathf.Abs(off), turnSpeed, turnAccel);
            TurnRate = Mathf.MoveTowards(TurnRate, wanted, turnAccel * h);
            float turn = TurnRate * h;
            Turned += turn;
            Ahead = RobotIk.Turn(turn, Up) * Ahead;
        }

        private void Move(Vector3 step)
        {
            float radius = Position.magnitude;
            Rolled += Vector3.Dot(step, Ahead);
            Position = (Position + step).normalized * radius;
            Vector3 up = Up, level = RobotIk.Level(Ahead, up);
            if (level != Vector3.zero) Ahead = level;
            Velocity -= up * Vector3.Dot(Velocity, up);
        }
    }
}
