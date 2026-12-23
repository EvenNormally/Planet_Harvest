using System.Collections.Generic;
using PlanetHarvest.Machines;
using UnityEngine;

namespace PlanetHarvest.Logistics
{
    /// <summary>
    /// The loader arm of the cannon: a slewing turret on the rail carriage with two arm bones and a hanging claw head
    /// (model parts SE_Arm_Turret / Upper / Fore / Wrist / Tip, three SE_Arm_Claw_XX). Every length and joint position
    /// is read from the model's rest pose, in which all joints lie in one vertical plane through the turret axis. The
    /// arm is posed in the frame of the elevator root: the turret slews about the platform's up axis, the bones turn
    /// inside the slewed plane, the head always hangs straight down. The carriage carries the whole arm round the barrel
    /// (ring rail): all poses are solved in the frame of the carriage as modelled, and <see cref="Apply"/> turns them by the
    /// way the carriage has gone round the barrel's axis. No allocation per frame.
    /// </summary>
    public sealed class LoaderArm
    {
        /// <summary>Joint angles of the arm (degrees): slew about the up axis and the elevations of the two bones.</summary>
        public struct Pose
        {
            public float Slew, Upper, Fore;

            public static Pose Lerp(in Pose a, in Pose b, float t) => new Pose
            {
                Slew = Mathf.LerpUnclamped(a.Slew, b.Slew, t), Upper = Mathf.LerpUnclamped(a.Upper, b.Upper, t),
                Fore = Mathf.LerpUnclamped(a.Fore, b.Fore, t)
            };
        }

        private readonly Transform root, turret, upper, fore, wrist, tip;
        private readonly List<(Transform claw, Quaternion rest, Vector3 axis)> claws = new List<(Transform, Quaternion, Vector3)>();
        /// <summary>Rest pose in the frame of the root: joint positions and bone rotations.</summary>
        private readonly Vector3 axis, shoulder;
        private readonly Quaternion turretRest, upperRest, foreRest, wristRest;
        private readonly Vector3 forward, side;
        private readonly float shoulderOut, shoulderUp;
        private readonly Pose rest;

        /// <summary>Lengths of the two bones and of the hanging head (wrist joint to claw tip).</summary>
        public float Upper { get; }
        public float Fore { get; }
        public float Head { get; }
        /// <summary>The folded pose of the model.</summary>
        public Pose Rest => rest;
        /// <summary>Turret axis in the frame of the root, with the carriage at the foot of the upright rail (as modelled).</summary>
        public Vector3 Axis => axis;
        /// <summary>Largest distance of the claw tip from the turret axis, in plan.</summary>
        public float Reach => shoulderOut + (Upper + Fore) * .98f;

        public static LoaderArm Create(Transform root, Transform turret, Transform upper, Transform fore, Transform wrist, Transform tip)
        {
            if (!root || !turret || !upper || !fore || !wrist) return null;
            return new LoaderArm(root, turret, upper, fore, wrist, tip);
        }

        private LoaderArm(Transform root, Transform turret, Transform upper, Transform fore, Transform wrist, Transform tip)
        {
            this.root = root;
            this.turret = turret;
            this.upper = upper;
            this.fore = fore;
            this.wrist = wrist;
            this.tip = tip;
            axis = Local(turret.position);
            shoulder = Local(upper.position);
            Vector3 elbow = Local(fore.position), hand = Local(wrist.position);
            Vector3 end = tip ? Local(tip.position) : hand + Vector3.down * 1.3f;
            // The arm's plane: through the turret axis and the folded arm (falls back to "away from the barrel").
            Vector3 flat = Flat(hand - axis);
            if (flat.sqrMagnitude < .01f) flat = Flat(elbow - axis);
            if (flat.sqrMagnitude < .01f) flat = Flat(axis);
            forward = flat.sqrMagnitude < 1e-6f ? Vector3.left : flat.normalized;
            side = Vector3.Cross(Vector3.up, forward);
            turretRest = LocalRotation(turret);
            upperRest = LocalRotation(upper);
            foreRest = LocalRotation(fore);
            wristRest = LocalRotation(wrist);
            Upper = Mathf.Max(.01f, Vector3.Distance(shoulder, elbow));
            Fore = Mathf.Max(.01f, Vector3.Distance(elbow, hand));
            Head = Mathf.Max(.01f, Vector3.Distance(hand, end));
            shoulderOut = Vector3.Dot(shoulder - axis, forward);
            shoulderUp = shoulder.y - axis.y;
            rest = new Pose { Slew = 0, Upper = Elevation(elbow - shoulder), Fore = Elevation(hand - elbow) };
            if (tip && !tip.IsChildOf(wrist)) tip.SetParent(wrist, true);
        }

        /// <summary>Registers a claw finger; it opens about the axis that lies across its direction from the wrist.</summary>
        public void AddClaw(Transform claw)
        {
            if (!claw) return;
            // Fingers ride on the head: the pose only turns them.
            if (!claw.IsChildOf(wrist)) claw.SetParent(wrist, true);
            Vector3 away = Flat(Local(claw.position) - Local(wrist.position));
            // Turning about this axis swings the hanging finger's tip away from the head axis.
            Vector3 hinge = away.sqrMagnitude < 1e-5f ? side : Vector3.Cross(away.normalized, Vector3.up);
            claws.Add((claw, Quaternion.Inverse(wrist.rotation) * claw.rotation, Quaternion.Inverse(LocalRotation(wrist)) * hinge));
        }

        private Vector3 Local(Vector3 world) => root.InverseTransformPoint(world);
        private Quaternion LocalRotation(Transform part) => Quaternion.Inverse(root.rotation) * part.rotation;
        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);
        private float Elevation(Vector3 bone) => Mathf.Atan2(bone.y, Vector3.Dot(bone, forward)) * Mathf.Rad2Deg;

        /// <summary>
        /// Direction (slew) and distance from the turret axis of a point, both in the frame of the carriage as modelled: a
        /// point of the root frame has to be turned back by the way of the carriage first (<see cref="Unturn"/>).
        /// </summary>
        public void Aim(Vector3 target, out float slew, out float distance)
        {
            Vector3 flat = Flat(target - axis);
            distance = flat.magnitude;
            slew = distance > 1e-4f ? Vector3.SignedAngle(forward, flat, Vector3.up) : 0;
        }

        /// <summary>A point of the root frame as the carriage sees it after it went round the barrel by <paramref name="turn"/> degrees.</summary>
        public static Vector3 Unturn(Vector3 point, float turn) => Quaternion.AngleAxis(-turn, Vector3.up) * point;

        /// <summary>
        /// Joint angles that hang the claw tip in a direction, at a distance from the turret axis and at a height of the
        /// root frame while the carriage stands at deck level (a carriage up the rail lifts the tip by its ride). A point out
        /// of reach is approached as far as the arm goes.
        /// </summary>
        public Pose Solve(float slew, float distance, float height)
        {
            var pose = new Pose { Slew = slew };
            // The head hangs straight down: the wrist joint stands a head's length above the tip.
            RobotIk.TwoBone(distance - shoulderOut, height - axis.y - shoulderUp + Head, Upper, Fore, out pose.Upper, out pose.Fore);
            return pose;
        }

        /// <summary>Highest the claw tip gets at a distance from the turret axis, carriage at deck level (root frame).</summary>
        public float Highest(float distance)
        {
            float bones = (Upper + Fore) * .97f, away = distance - shoulderOut;
            return axis.y + shoulderUp - Head + Mathf.Sqrt(Mathf.Max(0, bones * bones - away * away));
        }

        /// <summary>Where the claw tip hangs for a pose (root frame, carriage at the upright rail).</summary>
        public Vector3 Tip(in Pose pose, float ride)
        {
            var slew = Quaternion.AngleAxis(pose.Slew, Vector3.up);
            Vector3 joint = axis + Vector3.up * (ride + shoulderUp) + slew * forward * shoulderOut;
            return joint + slew * (Bone(pose.Upper) * Upper + Bone(pose.Fore) * Fore) + Vector3.down * Head;
        }

        private Vector3 Bone(float elevation) =>
            forward * Mathf.Cos(elevation * Mathf.Deg2Rad) + Vector3.up * Mathf.Sin(elevation * Mathf.Deg2Rad);

        /// <summary>Turn within the arm's plane from one elevation to another (no handedness to get wrong).</summary>
        private Quaternion Turn(float from, float to) =>
            Quaternion.LookRotation(Bone(to), side) * Quaternion.Inverse(Quaternion.LookRotation(Bone(from), side));

        /// <summary>Puts the model parts into a pose. <paramref name="grip"/> 0 = claws open, 1 = closed (the rest pose).</summary>
        /// <param name="held">Angle the fingers stay open when closed (<see cref="HoldAngle"/>: a thicker neck).</param>
        /// <param name="turn">Way of the carriage round the barrel's axis from its modelled place (degrees).</param>
        public void Apply(in Pose pose, float ride, float grip, float held = 0, float turn = 0)
        {
            // Everything turns with the carriage: its axis goes round the barrel, the slew counts from there.
            var slew = Quaternion.AngleAxis(turn + pose.Slew, Vector3.up);
            Vector3 lift = Vector3.up * ride, foot = Quaternion.AngleAxis(turn, Vector3.up) * axis;
            Vector3 joint = foot + lift + slew * (shoulder - axis);
            Vector3 elbow = joint + slew * Bone(pose.Upper) * Upper;
            Vector3 hand = elbow + slew * Bone(pose.Fore) * Fore;
            Set(turret, foot + lift, slew * turretRest);
            Set(upper, joint, slew * Turn(rest.Upper, pose.Upper) * upperRest);
            Set(fore, elbow, slew * Turn(rest.Fore, pose.Fore) * foreRest);
            // The head keeps hanging down and only follows the slew.
            Set(wrist, hand, slew * wristRest);
            float open = held + (1 - Mathf.Clamp01(grip)) * OpenAngle;
            for (int i = 0; i < claws.Count; i++)
            {
                var (claw, clawRest, hinge) = claws[i];
                claw.rotation = wrist.rotation * Quaternion.AngleAxis(open, hinge) * clawRest;
            }
        }

        /// <summary>Angle the fingers swing out when the hand lets go (degrees).</summary>
        public const float OpenAngle = 26;
        /// <summary>Neck radius the model's fingers close on, and the length of a finger from its hinge to its tip (m).</summary>
        public const float ClosedRadius = .35f, FingerLength = .82f;

        /// <summary>How far the fingers stay open around a neck of <paramref name="radius"/> metres (degrees).</summary>
        public static float HoldAngle(float radius) =>
            Mathf.Asin(Mathf.Clamp((radius - ClosedRadius) / FingerLength, 0, .9f)) * Mathf.Rad2Deg;

        /// <summary>
        /// Simple collision bodies of the arm (upper arm, forearm, head): capsules that hang on the bones and move with them.
        /// Called once in the rest pose, for models without collider proxies of their own.
        /// </summary>
        public void AddColliders()
        {
            Vector3 hand = wrist.position;
            Hull(upper, "COL_Arm_Upper", upper.position, fore.position, .42f);
            Hull(fore, "COL_Arm_Fore", fore.position, hand, .36f);
            Hull(wrist, "COL_Arm_Head", hand, hand - root.up * Head, .45f);
        }

        private static void Hull(Transform bone, string name, Vector3 from, Vector3 to, float radius)
        {
            var body = new GameObject(name) { layer = bone.gameObject.layer };
            Vector3 along = to - from;
            float length = Mathf.Max(.01f, along.magnitude);
            body.transform.SetPositionAndRotation((from + to) * .5f, Quaternion.FromToRotation(Vector3.up, along / length));
            body.transform.SetParent(bone, true);
            var hull = body.AddComponent<CapsuleCollider>();
            hull.direction = 1;
            hull.radius = radius;
            hull.height = length + radius;
        }

        private void Set(Transform part, Vector3 local, Quaternion rotation) =>
            part.SetPositionAndRotation(root.TransformPoint(local), root.rotation * rotation);

        /// <summary>World position of the claw tip as posed.</summary>
        public Vector3 TipWorld => tip ? tip.position : wrist.position - root.up * Head;
    }
}
