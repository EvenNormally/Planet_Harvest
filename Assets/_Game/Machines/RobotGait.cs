using System;
using UnityEngine;

namespace PlanetHarvest.Machines
{
    /// <summary>How a walker steps (metres, seconds).</summary>
    public readonly struct GaitStyle
    {
        /// <summary>Way a foot may be off its place before it steps; a full stride is twice as long.</summary>
        public readonly float Stride;
        /// <summary>Shortest and longest time of a step, height of a step on level ground.</summary>
        public readonly float Quick, Slow, Lift;
        /// <summary>Height a foot can step up or down.</summary>
        public readonly float Climb;
        /// <summary>Below this speed (m/s) only one leg of a group steps at a time.</summary>
        public readonly float SingleBelow;

        public GaitStyle(float stride, float quick, float slow, float lift, float climb, float singleBelow)
        {
            Stride = stride;
            Quick = quick;
            Slow = slow;
            Lift = lift;
            Climb = climb;
            SingleBelow = singleBelow;
        }
    }

    /// <summary>
    /// Walking (pure): every foot stays on its spot of real ground in planet space while the body moves; a foot that is too
    /// far behind its place, or whose ground is gone, steps to where the body will be. Legs belong to two groups, left and
    /// right and front and rear neighbours never to the same one, and a group only lifts while the other stands: the six-legged
    /// robot walks in tripods, the four-legged one over the diagonal.
    /// </summary>
    public sealed class RobotGait
    {
        private struct Foot
        {
            /// <summary>Place of the sole below the body (heading space).</summary>
            public Vector3 Home;
            public int Group;
            public Vector3 At, From, To, Goal;
            public Vector3 Normal, FromNormal, ToNormal;
            /// <summary>Direction the foot was set down with.</summary>
            public Vector3 Ahead, FromAhead, ToAhead;
            /// <summary>Seconds since the foot left the ground, or since it was set down; duration and height of the step.</summary>
            public float Time, Length, Rise;
            public bool Swings, Corrected, Lost;
        }

        /// <summary>Seconds between two checks of a standing foot's ground (one foot each time).</summary>
        private const float CheckSeconds = .12f;
        /// <summary>Seconds before a foot that found no ground tries again.</summary>
        private const float RetrySeconds = .25f;

        private readonly Foot[] feet;
        private readonly GaitStyle style;
        private float still, check, wait;
        private int checking, lastGroup = 1;

        /// <summary>Feet that touched the ground in the last tick (sound, body bob).</summary>
        public int Landed { get; private set; }
        /// <summary>All feet set down so far: also steps between two looks are noticed (sound).</summary>
        public int Steps { get; private set; }
        public int Count => feet.Length;

        /// <param name="homes">Soles in the rest pose (x right, z forward): front left, front right, (middle,) rear left, rear right.</param>
        public RobotGait(Vector3[] homes, in GaitStyle style)
        {
            this.style = style;
            feet = new Foot[homes.Length];
            for (int i = 0; i < homes.Length; i++)
            {
                feet[i].Home = homes[i];
                feet[i].Group = Group(i);
                feet[i].Normal = feet[i].FromNormal = feet[i].ToNormal = Vector3.up;
                feet[i].Ahead = feet[i].FromAhead = feet[i].ToAhead = Vector3.forward;
            }
        }

        /// <summary>Group of a leg: odd and even swap from row to row, so every neighbour is in the other group.</summary>
        public static int Group(int leg) => (leg & 1) ^ (leg >> 1 & 1);

        public bool Swinging(int foot) => feet[foot].Swings;
        /// <summary>Point of the sole and normal of its ground (planet space).</summary>
        public Vector3 Sole(int foot) => feet[foot].At;
        public Vector3 Normal(int foot) => feet[foot].Normal;
        public Vector3 Ahead(int foot) => feet[foot].Ahead;

        /// <summary>Sets every foot on the ground below its place at once.</summary>
        public void Plant(Vector3 position, Quaternion heading, IRobotGround ground)
        {
            for (int i = 0; i < feet.Length; i++)
            {
                ref var foot = ref feet[i];
                Land(ref foot, position, heading, Vector3.zero, ground);
                foot.At = foot.From = foot.To = foot.Goal;
                foot.Normal = foot.FromNormal = foot.ToNormal;
                foot.Ahead = foot.FromAhead = foot.ToAhead;
                foot.Swings = false;
            }
            still = wait = 0;
        }

        /// <param name="velocity">Movement of the body (planet space, m/s) and its turn about its own up axis (degrees/s).</param>
        public void Tick(Vector3 position, Quaternion heading, Vector3 velocity, float turn, IRobotGround ground, float dt)
        {
            Landed = 0;
            if (dt <= 0) return;
            Vector3 up = heading * Vector3.up;
            float speed = velocity.magnitude + Mathf.Abs(turn) * Mathf.Deg2Rad * feet[0].Home.magnitude;
            still = speed < style.Stride * .25f ? still + dt : 0;
            int air = -1;
            for (int i = 0; i < feet.Length; i++)
            {
                ref var foot = ref feet[i];
                foot.Time += dt;
                if (!foot.Swings) continue;
                float t = Mathf.Clamp01(foot.Time / foot.Length);
                if (!foot.Corrected && t >= .5f && t < 1 && ground.Ready)
                {
                    // Half way: the body may have turned or stopped since the foot left the ground.
                    foot.Corrected = true;
                    float rest = foot.Length - foot.Time;
                    Land(ref foot, position + velocity * rest, RobotIk.Turn(turn * rest, up) * heading,
                        Lead(velocity, turn, position, heading * foot.Home, up, foot.Length), ground);
                }
                foot.To = Vector3.Lerp(foot.Goal, foot.To, RobotIk.Decay(12 / foot.Length, dt));
                if (t >= 1)
                {
                    foot.Swings = false;
                    foot.Time = 0;
                    foot.At = foot.To = foot.Goal;
                    foot.Normal = foot.ToNormal;
                    foot.Ahead = foot.ToAhead;
                    Landed++;
                    Steps++;
                    continue;
                }
                air = foot.Group;
                // Up first and then over an edge; over the edge first and then down.
                float drop = Vector3.Dot(foot.To - foot.From, up), size = Mathf.Clamp01(Mathf.Abs(drop) / Mathf.Max(.05f, style.Climb));
                float over = RobotIk.Ease(drop > 0 ? .35f * size : 0, drop < 0 ? 1 - .35f * size : 1, t);
                float high = RobotIk.Ease(drop < 0 ? .35f * size : 0, drop > 0 ? 1 - .35f * size : 1, t);
                Vector3 way = foot.To - foot.From - up * drop;
                foot.At = foot.From + way * over + up * (drop * high + foot.Rise * 4 * t * (1 - t));
                foot.Normal = Vector3.Lerp(foot.FromNormal, foot.ToNormal, t).normalized;
                foot.Ahead = Vector3.Lerp(foot.FromAhead, foot.ToAhead, t);
            }
            Check(up, ground, dt);
            wait -= dt;
            if (air >= 0 || wait > 0 || !ground.Ready) return;

            // The group that needs it most goes next; both alike: in turn.
            float first = Need(0, position, heading, velocity), second = Need(1, position, heading, velocity);
            int next = Mathf.Abs(first - second) < .01f ? 1 - lastGroup : first > second ? 0 : 1;
            float trigger = still > .6f ? .4f : 1;
            if (Mathf.Max(first, second) < trigger) return;
            float length = Mathf.Clamp(2 * style.Stride * .85f / Mathf.Max(.01f, speed), style.Quick, style.Slow);
            bool single = speed < style.SingleBelow;
            int chosen = single ? Worst(next, position, heading, velocity) : -1;
            for (int i = 0; i < feet.Length; i++)
            {
                ref var foot = ref feet[i];
                if (foot.Group != next || (single ? i != chosen : Off(in foot, position, heading, velocity) < trigger * .3f)) continue;
                foot.Swings = true;
                foot.Corrected = foot.Lost = false;
                foot.Time = 0;
                foot.Length = length * (.94f + .12f * RobotIk.Hash(i, (int)(speed * 64)));
                foot.From = foot.At;
                foot.FromNormal = foot.Normal;
                foot.FromAhead = foot.Ahead;
                Land(ref foot, position + velocity * foot.Length, RobotIk.Turn(turn * foot.Length, up) * heading,
                    Lead(velocity, turn, position, heading * foot.Home, up, foot.Length), ground);
                foot.To = foot.Goal;
                float way = Vector3.Distance(foot.From, foot.To);
                foot.Rise = style.Lift * Mathf.Clamp(.45f + way / (2 * style.Stride), .45f, 1.3f);
            }
            lastGroup = next;
            wait = single ? style.Slow * .12f : 0;
        }

        /// <summary>How far ahead of its place a foot lands: half the way the body makes while it stands.</summary>
        private Vector3 Lead(Vector3 velocity, float turn, Vector3 position, Vector3 arm, Vector3 up, float length)
        {
            Vector3 lead = (velocity + Vector3.Cross(up, arm) * (turn * Mathf.Deg2Rad)) * (length * .5f);
            float far = lead.magnitude;
            return far > style.Stride ? lead * (style.Stride / far) : lead;
        }

        /// <summary>Next spot of a foot: below its place, or nearer to or farther from the body where the ground is easier to reach.</summary>
        private void Land(ref Foot foot, Vector3 position, Quaternion heading, Vector3 lead, IRobotGround ground)
        {
            Vector3 up = heading * Vector3.up, ahead = heading * Vector3.forward, best = position + heading * foot.Home + lead, slope = up;
            float worst = float.MaxValue;
            for (int i = 0; i < 3; i++)
            {
                float share = i == 0 ? 1 : i == 1 ? .74f : 1.16f;
                Vector3 place = position + heading * new Vector3(foot.Home.x * share, 0, foot.Home.z * share) + lead;
                if (!ground.Find(place, style.Climb, style.Climb * 1.5f, out Vector3 point, out Vector3 normal)) continue;
                float height = Mathf.Abs(Vector3.Dot(point - position, up)), cost = height + i * style.Climb * .15f;
                // On top of a wall the robot cannot climb.
                if (cost >= worst || height > style.Climb * 1.55f) continue;
                worst = cost;
                best = point;
                slope = normal;
                if (height < style.Climb * .4f) break;
            }
            foot.Goal = best;
            // The foot follows the ground up to about 35 degrees, no farther.
            float steep = Vector3.Dot(slope, up);
            foot.ToNormal = steep > .82f ? slope : (up * .82f + RobotIk.Level(slope, up) * .57f).normalized;
            foot.ToAhead = ahead;
            foot.Lost = worst == float.MaxValue;
        }

        /// <summary>How urgently a foot must step: 1 = a stride behind its place; lost ground counts double.</summary>
        private float Off(in Foot foot, Vector3 position, Quaternion heading, Vector3 velocity)
        {
            if (foot.Lost && foot.Time > RetrySeconds) return 2;
            Vector3 up = heading * Vector3.up, way = position + heading * foot.Home - foot.At;
            way -= up * Vector3.Dot(way, up);
            float off = way.magnitude / style.Stride;
            // Ahead of its place: the body comes to the foot.
            return Vector3.Dot(way, velocity) < 0 ? off * .62f : off;
        }

        private float Need(int group, Vector3 position, Quaternion heading, Vector3 velocity)
        {
            float most = 0;
            for (int i = 0; i < feet.Length; i++)
                if (feet[i].Group == group) most = Mathf.Max(most, Off(in feet[i], position, heading, velocity));
            return most;
        }

        private int Worst(int group, Vector3 position, Quaternion heading, Vector3 velocity)
        {
            int worst = -1;
            float most = 0;
            for (int i = 0; i < feet.Length; i++)
            {
                if (feet[i].Group != group) continue;
                float off = Off(in feet[i], position, heading, velocity);
                if (worst >= 0 && off <= most) continue;
                worst = i;
                most = off;
            }
            return worst;
        }

        /// <summary>Looks at the ground of one standing foot now and then: it can be dug away.</summary>
        private void Check(Vector3 up, IRobotGround ground, float dt)
        {
            check -= dt;
            if (check > 0 || !ground.Ready) return;
            check = CheckSeconds;
            checking = (checking + 1) % feet.Length;
            ref var foot = ref feet[checking];
            if (foot.Swings) return;
            bool found = ground.Find(foot.At, style.Climb * .5f, style.Climb * 1.5f, out Vector3 point, out _);
            float off = found ? Vector3.Dot(point - foot.At, up) : float.MaxValue;
            if (Mathf.Abs(off) < style.Climb * .25f) foot.At += up * (off * .5f);
            else foot.Lost = true;
        }

        /// <summary>
        /// Plane through the feet (a swinging foot counts where it will land): height of the ground below the body's origin
        /// and its slope along z (forward) and x (right).
        /// </summary>
        public void Plane(Vector3 position, Quaternion heading, out float height, out float slopeZ, out float slopeX)
        {
            Quaternion back = RobotIk.Back(heading);
            float sum = 0, z = 0, x = 0, zz = 0, xx = 0;
            for (int i = 0; i < feet.Length; i++)
            {
                ref var foot = ref feet[i];
                float share = foot.Swings ? Mathf.Clamp01(foot.Time / foot.Length) : 1;
                Vector3 local = back * (Vector3.Lerp(foot.Swings ? foot.From : foot.At, foot.Swings ? foot.To : foot.At, share) - position);
                sum += local.y;
                z += local.y * foot.Home.z;
                x += local.y * foot.Home.x;
                zz += foot.Home.z * foot.Home.z;
                xx += foot.Home.x * foot.Home.x;
            }
            height = sum / Math.Max(1, feet.Length);
            slopeZ = zz > 1e-4f ? z / zz : 0;
            slopeX = xx > 1e-4f ? x / xx : 0;
        }

        /// <summary>
        /// Largest distance of a foot from its place in strides, height counts half (a robot that was moved sets its feet anew).
        /// </summary>
        public float Farthest(Vector3 position, Quaternion heading)
        {
            float far = 0;
            Vector3 up = heading * Vector3.up;
            for (int i = 0; i < feet.Length; i++)
            {
                Vector3 way = position + heading * feet[i].Home - feet[i].At;
                far = Mathf.Max(far, (way - up * (Vector3.Dot(way, up) * .5f)).magnitude);
            }
            return far / style.Stride;
        }
    }
}
