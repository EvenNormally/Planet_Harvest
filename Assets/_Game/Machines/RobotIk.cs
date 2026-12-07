using System;
using UnityEngine;

namespace PlanetHarvest.Machines
{
    /// <summary>
    /// Pure math of the robot rigs: rotations, frame-rate independent springs, two-bone reach, hydraulics and track links.
    /// No Unity objects and no native calls, no allocation; every function also accepts a time step of 0.
    /// Angles are degrees in the sense of <see cref="Quaternion.AngleAxis"/>; elevations are measured in a side view from
    /// "outwards" (0) towards "up" (90).
    /// </summary>
    public static class RobotIk
    {
        /// <summary>Links of the sweeper's track (m): length of a link and pitch radius of the half rounds (robot_kit contract).</summary>
        public const float TrackPitch = .16f, TrackRadius = 7 * TrackPitch / Mathf.PI;

        // ------------------------------------------------------------------ rotations

        /// <summary>Rotation about a unit axis.</summary>
        public static Quaternion Turn(float degrees, Vector3 axis)
        {
            float half = degrees * Mathf.Deg2Rad * .5f, s = Mathf.Sin(half);
            return new Quaternion(axis.x * s, axis.y * s, axis.z * s, Mathf.Cos(half));
        }

        /// <summary>Inverse of a unit rotation.</summary>
        public static Quaternion Back(Quaternion q) => new Quaternion(-q.x, -q.y, -q.z, q.w);

        /// <summary>Rotation that takes +y exactly to <paramref name="up"/> and +z as near as possible to <paramref name="forward"/>.</summary>
        public static Quaternion Frame(Vector3 forward, Vector3 up)
        {
            Vector3 y = up.normalized, z = Level(forward, y);
            if (z == Vector3.zero) z = Level(Mathf.Abs(y.z) < .8f ? Vector3.forward : Vector3.right, y);
            Vector3 x = Vector3.Cross(y, z);
            float trace = x.x + y.y + z.z;
            Quaternion q;
            if (trace > 0)
            {
                float s = Mathf.Sqrt(trace + 1) * 2;
                q = new Quaternion((y.z - z.y) / s, (z.x - x.z) / s, (x.y - y.x) / s, s * .25f);
            }
            else if (x.x > y.y && x.x > z.z)
            {
                float s = Mathf.Sqrt(1 + x.x - y.y - z.z) * 2;
                q = new Quaternion(s * .25f, (y.x + x.y) / s, (z.x + x.z) / s, (y.z - z.y) / s);
            }
            else if (y.y > z.z)
            {
                float s = Mathf.Sqrt(1 + y.y - x.x - z.z) * 2;
                q = new Quaternion((y.x + x.y) / s, s * .25f, (z.y + y.z) / s, (z.x - x.z) / s);
            }
            else
            {
                float s = Mathf.Sqrt(1 + z.z - x.x - y.y) * 2;
                q = new Quaternion((z.x + x.z) / s, (z.y + y.z) / s, s * .25f, (x.y - y.x) / s);
            }
            return q;
        }

        /// <summary>Unit vector of the part of <paramref name="v"/> in the plane of a unit normal; zero when there is none.</summary>
        public static Vector3 Level(Vector3 v, Vector3 normal)
        {
            v -= normal * Vector3.Dot(v, normal);
            float length = v.magnitude;
            return length > 1e-5f ? v / length : Vector3.zero;
        }

        /// <summary>Angle that turns <paramref name="from"/> into <paramref name="to"/> about a unit axis (only the parts across it count).</summary>
        public static float Angle(Vector3 from, Vector3 to, Vector3 axis)
        {
            from -= axis * Vector3.Dot(from, axis);
            to -= axis * Vector3.Dot(to, axis);
            float across = Vector3.Dot(Vector3.Cross(from, to), axis), along = Vector3.Dot(from, to);
            return across == 0 && along == 0 ? 0 : Mathf.Atan2(across, along) * Mathf.Rad2Deg;
        }

        /// <summary>The smallest turn between two angles, −180 … 180.</summary>
        public static float Wrap(float degrees) => degrees - 360 * Mathf.Floor((degrees + 180) / 360);

        // ------------------------------------------------------------------ time

        /// <summary>Share of a distance left after <paramref name="dt"/> seconds at a decay rate: exp(−rate · dt), 1 for dt 0.</summary>
        public static float Decay(float rate, float dt) => Mathf.Exp(-rate * dt);

        /// <summary>Critically damped spring, exact for any step length.</summary>
        public static float Spring(float value, float target, ref float velocity, float rate, float dt)
        {
            float x = value - target, fade = Mathf.Exp(-rate * dt), step = (velocity + rate * x) * dt;
            velocity = (velocity - rate * step) * fade;
            return target + (x + step) * fade;
        }

        /// <summary>Swinging spring (damping below 1), exact for any step length.</summary>
        public static float Swing(float value, float target, ref float velocity, float rate, float damping, float dt)
        {
            float x = value - target, slow = rate * damping, w = rate * Mathf.Sqrt(Mathf.Max(1e-4f, 1 - damping * damping));
            float fade = Mathf.Exp(-slow * dt), c = Mathf.Cos(w * dt), s = Mathf.Sin(w * dt), b = (velocity + slow * x) / w;
            float now = fade * (x * c + b * s);
            velocity = fade * ((b * w) * c - x * w * s) - slow * now;
            return target + now;
        }

        /// <summary>Smooth noise of a time, −1 … 1, different for every seed.</summary>
        public static float Noise(float time, int seed)
        {
            float floor = Mathf.Floor(time), t = time - floor;
            int i = (int)floor;
            t = t * t * (3 - 2 * t);
            return Mathf.Lerp(Hash(i, seed), Hash(i + 1, seed), t) * 2 - 1;
        }

        /// <summary>Repeatable number 0 … 1 of two integers.</summary>
        public static float Hash(int a, int b)
        {
            unchecked
            {
                uint h = (uint)a * 374761393u + (uint)b * 668265263u;
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xffffff) / (float)0x1000000;
            }
        }

        /// <summary>0 … 1 with soft start and end between two times.</summary>
        public static float Ease(float from, float to, float time)
        {
            float t = to > from ? Mathf.Clamp01((time - from) / (to - from)) : time >= to ? 1 : 0;
            return t * t * (3 - 2 * t);
        }

        // ------------------------------------------------------------------ bones

        /// <summary>
        /// Elevations (degrees) of two bones from the origin to a point of their plane, the joint between them bent upwards.
        /// A point out of reach is moved along its line into reach; false then. Never NaN.
        /// </summary>
        public static bool TwoBone(float x, float y, float upper, float lower, out float first, out float second)
        {
            float far = (upper + lower) * .9995f, near = Mathf.Abs(upper - lower) + (upper + lower) * .02f;
            float distance = Mathf.Sqrt(x * x + y * y);
            bool inside = distance <= far && distance >= near;
            float line;
            if (!(distance > 1e-5f) || float.IsInfinity(distance))
            {
                line = -Mathf.PI * .5f;
                distance = near;
                inside = false;
            }
            else line = Mathf.Atan2(y, x);
            distance = Mathf.Clamp(distance, near, far);
            float bend = Mathf.Acos(Mathf.Clamp((upper * upper + distance * distance - lower * lower) / (2 * upper * distance), -1, 1));
            float a = line + bend;
            first = a * Mathf.Rad2Deg;
            second = Mathf.Atan2(distance * Mathf.Sin(line) - upper * Mathf.Sin(a), distance * Mathf.Cos(line) - upper * Mathf.Cos(a)) *
                Mathf.Rad2Deg;
            return inside;
        }

        /// <summary>
        /// Turn of a hydraulic part about its hinge axis so that it points along the line between its two bolts:
        /// <paramref name="rest"/> is the line at rest, <paramref name="now"/> the line now in the frame of the part's parent.
        /// Cylinder and rod both take the line from the cylinder's bolt to the rod's bolt.
        /// </summary>
        public static float Aim(Vector3 rest, Vector3 now, Vector3 axis) => Angle(rest, now, axis);

        /// <summary>Offset of the track links after a further distance: always within one link, also backwards.</summary>
        public static float TrackShift(float shift, float travelled)
        {
            float s = (shift + travelled) % TrackPitch;
            if (s < 0) s += TrackPitch;
            return s < TrackPitch ? s : 0;
        }

        /// <summary>Forward distance of the left and the right track of a body that moves by <paramref name="forward"/> and turns.</summary>
        public static void TrackTravel(float forward, float turnDegrees, float halfGauge, out float left, out float right)
        {
            float bow = turnDegrees * Mathf.Deg2Rad * halfGauge;
            left = forward + bow;
            right = forward - bow;
        }
    }

    /// <summary>Joint turns of one leg (degrees): hip about the body's up axis, thigh and shin about the leg's pitch axis.</summary>
    public struct LegPose
    {
        public float Swing, Thigh, Shin;
        /// <summary>The ankle stands on the wanted point; false if the leg only points towards it.</summary>
        public bool Reached;
    }

    /// <summary>
    /// One leg measured from its rest pose (body space = rest pose of the model, origin on the ground): vertical hip axis,
    /// pitch joint outside it, thigh, shin, ankle, all in one vertical plane.
    /// </summary>
    public readonly struct LegBones
    {
        public readonly Vector3 Hip, Outwards, Pitch, Ankle;
        public readonly float Offset, Rise, Thigh, Shin, ThighRest, ShinRest;

        public LegBones(Vector3 hip, Vector3 thigh, Vector3 knee, Vector3 ankle)
        {
            Hip = hip;
            Ankle = ankle;
            Vector3 flat = RobotIk.Level(ankle - hip, Vector3.up);
            Outwards = flat == Vector3.zero ? Vector3.right : flat;
            // A positive turn about this axis lifts the bone.
            Pitch = Vector3.Cross(Outwards, Vector3.up);
            Offset = Vector3.Dot(thigh - hip, Outwards);
            Rise = thigh.y - hip.y;
            Thigh = Mathf.Max(.01f, Vector3.Distance(thigh, knee));
            Shin = Mathf.Max(.01f, Vector3.Distance(knee, ankle));
            ThighRest = Elevation(knee - thigh, Outwards);
            ShinRest = Elevation(ankle - knee, Outwards);
        }

        private static float Elevation(Vector3 bone, Vector3 outwards) =>
            Mathf.Atan2(bone.y, Vector3.Dot(bone, outwards)) * Mathf.Rad2Deg;

        /// <summary>Joint turns that put the ankle on a point of body space; points out of reach are approached.</summary>
        public LegPose Solve(Vector3 ankle, float maxSwing)
        {
            Vector3 flat = ankle - Hip;
            float height = flat.y;
            flat.y = 0;
            float wanted = flat.sqrMagnitude > 1e-6f ? RobotIk.Angle(Outwards, flat, Vector3.up) : 0;
            var pose = new LegPose { Swing = Mathf.Clamp(wanted, -maxSwing, maxSwing) };
            // Beside the swing range only the part of the way that lies in the leg's plane counts.
            float out1 = flat.magnitude * Mathf.Cos(Mathf.Clamp(wanted - pose.Swing, -90, 90) * Mathf.Deg2Rad);
            bool reached = RobotIk.TwoBone(out1 - Offset, height - Rise, Thigh, Shin, out float a, out float b);
            pose.Thigh = RobotIk.Wrap(a - ThighRest);
            pose.Shin = RobotIk.Wrap(b - ShinRest - pose.Thigh);
            pose.Reached = reached && Mathf.Abs(wanted - pose.Swing) < .01f;
            return pose;
        }

        /// <summary>Rotation of the shin in body space (parent of the foot).</summary>
        public Quaternion ShinTurn(in LegPose pose) =>
            RobotIk.Turn(pose.Swing, Vector3.up) * RobotIk.Turn(pose.Thigh + pose.Shin, Pitch);

        /// <summary>Ankle position of a pose in body space.</summary>
        public Vector3 AnkleOf(in LegPose pose)
        {
            float a = (ThighRest + pose.Thigh) * Mathf.Deg2Rad, b = (ShinRest + pose.Thigh + pose.Shin) * Mathf.Deg2Rad;
            float flat = Offset + Thigh * Mathf.Cos(a) + Shin * Mathf.Cos(b);
            return Hip + RobotIk.Turn(pose.Swing, Vector3.up) * Outwards * flat +
                Vector3.up * (Rise + Thigh * Mathf.Sin(a) + Shin * Mathf.Sin(b));
        }
    }

    /// <summary>Pose of a folding arm: slew angle and the elevations (degrees) of upper bone, fore bone and head line.</summary>
    public struct ArmPose
    {
        public float Slew, Upper, Fore, Head;

        public ArmPose(float slew, float upper, float fore, float head)
        {
            Slew = slew;
            Upper = upper;
            Fore = fore;
            Head = head;
        }
    }

    /// <summary>
    /// A folding arm measured from its rest pose: slewing ring, shoulder, elbow, wrist and tool tip in one vertical plane.
    /// The head line runs from the wrist to the tip. The elbow always stays above the line shoulder – wrist.
    /// </summary>
    public readonly struct ArmBones
    {
        public readonly Vector3 Ring, Shoulder;
        public readonly float Upper, Fore, Head;
        public readonly ArmPose Rest;
        /// <summary>Limits of the head line against the fore bone and of the slew angle (degrees).</summary>
        public readonly float HeadLow, HeadHigh, MaxSlew;

        /// <param name="headLow">Lowest elevation of the head line minus that of the fore bone; must hold the rest pose.</param>
        public ArmBones(Vector3 ring, Vector3 shoulder, Vector3 elbow, Vector3 wrist, Vector3 tip, float headLow, float headHigh, float maxSlew)
        {
            Ring = ring;
            Shoulder = shoulder;
            Upper = Mathf.Max(.01f, Vector3.Distance(shoulder, elbow));
            Fore = Mathf.Max(.01f, Vector3.Distance(elbow, wrist));
            Head = Mathf.Max(.01f, Vector3.Distance(wrist, tip));
            float upper = Elevation(elbow - shoulder), fore = Below(Elevation(wrist - elbow), upper), head = Elevation(tip - wrist);
            Rest = new ArmPose(0, upper, fore, fore + RobotIk.Wrap(head - fore));
            HeadLow = headLow;
            HeadHigh = headHigh;
            MaxSlew = maxSlew;
        }

        private static float Elevation(Vector3 bone) => Mathf.Atan2(bone.y, bone.z) * Mathf.Rad2Deg;

        /// <summary>The fore bone always hangs 0 … 360 degrees below the upper one: one number per position, no jumps.</summary>
        private static float Below(float fore, float upper) => upper - Mathf.Repeat(upper - fore, 360);

        /// <summary>
        /// Elevations that put the tip on a point of body space with the head line at a wanted elevation. The head gives way
        /// where its joint ends, the tip where the arm ends. Returns the distance (m) the tip stays away from the point.
        /// </summary>
        public float Solve(Vector3 target, float head, out ArmPose pose)
        {
            float dx = target.x - Ring.x, dz = target.z - Ring.z, flat = Mathf.Sqrt(dx * dx + dz * dz);
            float wanted = flat > 1e-4f ? Mathf.Atan2(dx, dz) * Mathf.Rad2Deg : 0;
            pose = default;
            pose.Slew = Mathf.Clamp(wanted, -MaxSlew, MaxSlew);
            float z = flat * Mathf.Cos((wanted - pose.Slew) * Mathf.Deg2Rad) + Ring.z - Shoulder.z, y = target.y - Shoulder.y;
            for (int i = 0; i < 4; i++)
            {
                float h = head * Mathf.Deg2Rad;
                RobotIk.TwoBone(z - Head * Mathf.Cos(h), y - Head * Mathf.Sin(h), Upper, Fore, out pose.Upper, out float fore);
                pose.Fore = Below(fore, pose.Upper);
                float bend = RobotIk.Wrap(head - pose.Fore), held = Mathf.Clamp(bend, HeadLow, HeadHigh);
                pose.Head = pose.Fore + held;
                if (Mathf.Abs(bend - held) < .05f) break;
                head = pose.Head;
            }
            return Vector3.Distance(Tip(in pose), target);
        }

        /// <summary>Tool tip of a pose in body space.</summary>
        public Vector3 Tip(in ArmPose pose)
        {
            float a = pose.Upper * Mathf.Deg2Rad, b = pose.Fore * Mathf.Deg2Rad, c = pose.Head * Mathf.Deg2Rad, s = pose.Slew * Mathf.Deg2Rad;
            float z = Shoulder.z - Ring.z + Upper * Mathf.Cos(a) + Fore * Mathf.Cos(b) + Head * Mathf.Cos(c);
            float y = Shoulder.y + Upper * Mathf.Sin(a) + Fore * Mathf.Sin(b) + Head * Mathf.Sin(c);
            return new Vector3(Ring.x + z * Mathf.Sin(s), y, Ring.z + z * Mathf.Cos(s));
        }

        /// <summary>Turns of the three arm joints about +x (degrees) for a pose.</summary>
        public void Turns(in ArmPose pose, out float upper, out float fore, out float head)
        {
            float a = pose.Upper - Rest.Upper, b = pose.Fore - Rest.Fore, c = pose.Head - Rest.Head;
            // A positive turn about +x lowers the bone, the elevation counts upwards.
            upper = -a;
            fore = a - b;
            head = b - c;
        }
    }
}
