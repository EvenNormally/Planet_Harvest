using PlanetHarvest.Art;
using UnityEngine;

namespace PlanetHarvest.Logistics
{
    /// <summary>
    /// Turns the head of a beam device along the beam that leaves it. Mast and hover node yaw at the fork
    /// ("Schwenkgabel"), hopper and hover hopper at the gimbal ring ("Schwenkring"); all of them pitch at the emitter
    /// ("Strahlkopf", a child of the yaw joint with its pivot in the beam core, so the core stays where the beam starts).
    /// Pure display, derived from the links alone: nothing of it is saved or sent. The device tables
    /// (<see cref="BeamDeviceMotions"/>) have no rows for these joints, only for parts below them, so nothing else writes
    /// their rotation. <see cref="BeamNetwork"/> steps a head only while it turns.
    /// </summary>
    public sealed class BeamHeadAim
    {
        /// <summary>Tilt the models allow up and down (contract and audit of Tools/Blender/gebaeude/s01–s04); the yaw is free.</summary>
        public const float MaxPitch = 60;
        public const string Fork = "Schwenkgabel", Hoop = "Schwenkring", Emitter = "Strahlkopf";
        /// <summary>Response per second (95 % of the way in a third of a second), and the rest (degrees) at which a turn ends.</summary>
        private const float Ease = 9, Settled = .05f;

        private static readonly Vector3 Unknown = Vector3.positiveInfinity;

        private readonly Transform table, head;
        private readonly Quaternion tableRest, headRest;
        private Vector3 asked = Unknown;
        private float yaw, pitch, goalYaw, goalPitch;
        private bool placed;

        /// <summary>The head is still on its way and wants <see cref="Step"/>.</summary>
        public bool Turning { get; private set; }

        private BeamHeadAim(Transform table, Transform head)
        {
            this.table = table;
            this.head = head;
            tableRest = table.localRotation;
            headRest = head.localRotation;
        }

        /// <summary>The joints of a device model, or null when it has none (primitive fallback).</summary>
        public static BeamHeadAim Of(Transform model)
        {
            var table = ModelLibrary.Find(model, Fork);
            if (!table) table = ModelLibrary.Find(model, Hoop);
            var head = ModelLibrary.Find(model, Emitter);
            return table && head && table.parent ? new BeamHeadAim(table, head) : null;
        }

        /// <summary>
        /// Yaw about the device's up (0 = +z, positive towards +x) and pitch about the turned x axis (positive = down, within
        /// ± <see cref="MaxPitch"/>) that point the head along a direction in device space. False and the rest pose (0, 0)
        /// without a direction; straight up or down the yaw stays 0.
        /// </summary>
        public static bool Angles(Vector3 along, out float yaw, out float pitch)
        {
            yaw = pitch = 0;
            float length = along.magnitude;
            if (!(length > 1e-3f) || float.IsInfinity(length)) return false;
            float level = Mathf.Sqrt(along.x * along.x + along.z * along.z);
            if (level > length * 1e-3f) yaw = Mathf.Atan2(along.x, along.z) * Mathf.Rad2Deg;
            pitch = Mathf.Clamp(-Mathf.Atan2(along.y, level) * Mathf.Rad2Deg, -MaxPitch, MaxPitch);
            return true;
        }

        /// <summary>The device was put down anew: the next <see cref="Point"/> is worked out even for the same direction.</summary>
        public void Posed() => asked = Unknown;

        /// <summary>
        /// Points the head along a world direction (zero = rest pose): at once the first time and when the caller says so,
        /// otherwise over the next steps. True when the head starts to turn, so the caller has to step it from now on.
        /// </summary>
        public bool Point(Vector3 along, bool atOnce)
        {
            if (placed && along == asked || !table || !head) return false;
            asked = along;
            Angles(table.parent.InverseTransformDirection(along), out goalYaw, out goalPitch);
            if (atOnce || !placed)
            {
                // A turn that is still running ends with its next step.
                placed = true;
                yaw = goalYaw;
                pitch = goalPitch;
                Apply();
                return false;
            }
            if (Turning || Arrived) return false;
            return Turning = true;
        }

        /// <summary>One step of the turn (the shorter way round); false when the head has arrived. No allocation.</summary>
        public bool Step(float seconds)
        {
            if (!table || !head) return Turning = false;
            if (Arrived)
            {
                yaw = goalYaw;
                pitch = goalPitch;
                Turning = false;
            }
            else
            {
                float share = 1 - Mathf.Exp(-Ease * Mathf.Max(0, seconds));
                yaw += Mathf.DeltaAngle(yaw, goalYaw) * share;
                pitch += (goalPitch - pitch) * share;
            }
            Apply();
            return Turning;
        }

        private bool Arrived => Mathf.Abs(Mathf.DeltaAngle(yaw, goalYaw)) < Settled && Mathf.Abs(goalPitch - pitch) < Settled;

        private void Apply()
        {
            table.localRotation = Quaternion.AngleAxis(yaw, Vector3.up) * tableRest;
            head.localRotation = Quaternion.AngleAxis(pitch, Vector3.right) * headRest;
        }
    }
}
