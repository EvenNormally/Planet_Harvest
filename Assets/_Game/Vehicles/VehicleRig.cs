using System;
using PlanetHarvest.Art;
using UnityEngine;

namespace PlanetHarvest.Vehicles
{
    /// <summary>
    /// Moving parts of a vehicle (ENTSCHEIDUNGEN.md #248). Everything is read from where the body stands and whether
    /// someone rides it, so host and guests show the same without extra network data: speed, steering, acceleration and
    /// sprint drive the movement table of the type (<see cref="VehicleMotions"/>). Upgrade parts are shown by stage.
    /// Presentation only.
    /// </summary>
    public sealed class VehicleRig
    {
        /// <summary>Signals of the movement tables (index into the signal array).</summary>
        public const int Always = 0, Ridden = 1, Parked = 2, Speed = 3, Steer = 4, Throttle = 5, Brake = 6, Boost = 7, Dig = 8, Count = 9;

        /// <summary>Full steering (degrees per second), full throttle (m/s²), jump that counts as a teleport (metres).</summary>
        public const float FullTurn = 110, FullThrottle = 14, Jump = 6;
        /// <summary>Lean into a curve and pitch under throttle (degrees).</summary>
        public const float Lean = 9, Pitch = 5;

        private readonly PartMotion motion;
        private readonly Transform body, model;
        private readonly Quaternion upright;
        private readonly bool leans;
        private readonly Transform[] upgrades;
        private readonly int[] stages;
        private readonly float[] signals = new float[Count];
        private Vector3 lastPosition, lastForward;
        private float speed, turn, push, lift;
        private int shownStage = -1;
        private bool seen;

        /// <summary>Signal now (tests).</summary>
        public float Signal(int index) => signals[index];
        public int Parts => motion.Parts;
        /// <summary>0 = stands on its stand, 1 = hovers (eased): scales the hover height and the bobbing of the body.</summary>
        public float Lift => lift;

        private VehicleRig(Transform body, Transform model, VehicleMotions.Table table)
        {
            this.body = body;
            this.model = model;
            upright = model.localRotation;
            leans = table.Leans;
            motion = new PartMotion(model, table.Moves);
            upgrades = new Transform[table.Upgrades.Length];
            stages = new int[table.Upgrades.Length];
            for (int i = 0; i < upgrades.Length; i++)
            {
                upgrades[i] = ModelLibrary.Find(model, table.Upgrades[i].Part);
                stages[i] = table.Upgrades[i].Stage;
            }
            signals[Always] = 1;
        }

        /// <summary>The rig of a type, or null when the type has no movement table or the model none of its parts.</summary>
        public static VehicleRig Create(VehicleKind kind, Transform body, Transform model)
        {
            var table = VehicleMotions.Of(kind);
            if (table == null || !body || !model) return null;
            var rig = new VehicleRig(body, model, table);
            return rig.motion.Parts > 0 ? rig : null;
        }

        /// <summary>
        /// Reads the body's movement since the last step. <paramref name="cruise"/> = speed without sprint (m/s),
        /// <paramref name="up"/> = away from the planet.
        /// </summary>
        public void Step(float seconds, Vector3 up, bool ridden, float cruise, int stage, bool digging = false)
        {
            if (!(seconds > 0)) return;
            ShowStage(stage);
            Vector3 position = body.position, forward = body.forward;
            Vector3 moved = position - lastPosition;
            float now = 0, yaw = 0;
            if (seen && moved.sqrMagnitude < Jump * Jump)
            {
                now = Vector3.ProjectOnPlane(moved, up).magnitude / seconds;
                yaw = Vector3.SignedAngle(Vector3.ProjectOnPlane(lastForward, up), Vector3.ProjectOnPlane(forward, up), up) / seconds;
            }
            else speed = 0;
            seen = true;
            lastPosition = position;
            lastForward = forward;

            float k = 1 - Mathf.Exp(-8 * seconds);
            float before = speed;
            speed = Mathf.Lerp(speed, now, k);
            turn = Mathf.Lerp(turn, Mathf.Clamp(yaw / FullTurn, -1, 1), k);
            push = Mathf.Lerp(push, Mathf.Clamp((speed - before) / seconds / FullThrottle, -1, 1), k);
            cruise = Mathf.Max(1, cruise);
            signals[Ridden] = ridden ? 1 : 0;
            signals[Parked] = ridden || speed > .5f ? 0 : 1;
            signals[Speed] = Mathf.Clamp01(speed / cruise);
            signals[Steer] = turn;
            signals[Throttle] = Mathf.Max(0, push);
            signals[Brake] = Mathf.Max(0, -push);
            signals[Boost] = Mathf.Clamp01((speed / cruise - 1.15f) / .5f);
            lift = Mathf.MoveTowards(lift, 1 - signals[Parked], seconds * 1.5f);
            signals[Dig] = digging ? 1 : 0;
            motion.Step(seconds, signals);
            // Hover machines lean into the curve, dip under braking and rise under throttle; tracked ones stay level.
            if (leans) model.localRotation = Quaternion.Euler(-Pitch * push, 0, -Lean * turn * signals[Speed]) * upright;
        }

        private void ShowStage(int stage)
        {
            if (stage == shownStage) return;
            shownStage = stage;
            for (int i = 0; i < upgrades.Length; i++) if (upgrades[i]) upgrades[i].gameObject.SetActive(stage >= stages[i]);
        }
    }
}
