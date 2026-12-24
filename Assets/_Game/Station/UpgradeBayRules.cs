using UnityEngine;

namespace PlanetHarvest.Station
{
    /// <summary>
    /// The motion of the upgrade room (pure): what the two robot arms, the turntable and the beam stand do while a
    /// purchase is fitted (ENTSCHEIDUNGEN.md #499). Every angle stays inside the range the model allows
    /// (Tools/Blender/station/st_contract.json, "moving"); at the start and at the end everything is at rest, so a guest
    /// who arrives in between sees nothing left half-way. No state besides the time of the run.
    /// </summary>
    public static class UpgradeBayRules
    {
        public const int HighestLevel = 5;
        /// <summary>
        /// Working pose of the arms over the turntable (degrees; <c>poses.arms_at_work</c> in the model's manifest). The kit
        /// checked this pose and the straight way to it from rest for collisions, nothing else: the arms move only along it.
        /// </summary>
        public const float WorkTurn = -36, WorkShoulder = 68, WorkElbow = 73, WorkWrist = 5;
        /// <summary>Range of the beam emitter's nod (degrees).</summary>
        public const float EmitterNod = 18;

        /// <summary>Seconds a fitting takes: longer for a higher stage, longest for a beam licence (the beam test).</summary>
        public static float Duration(StationDesk desk, int level) =>
            (desk == StationDesk.Beam ? 4.5f : 3.2f) + .45f * Mathf.Clamp(level, 0, HighestLevel);

        /// <summary>Strength of the picture (0.35 … 1): sparks, light and beam width grow with the stage.</summary>
        public static float Power(int level) => Mathf.Lerp(.35f, 1, Mathf.Clamp(level, 0, HighestLevel) / (float)HighestLevel);

        /// <summary>How far the arms are down at the piece (0 rest … 1 working) at <paramref name="t"/> (0 … 1 of the run).</summary>
        public static float Reach(float t)
        {
            t = Mathf.Clamp01(t);
            if (t < .2f) return Mathf.SmoothStep(0, 1, t / .2f);
            return t > .82f ? Mathf.SmoothStep(1, 0, (t - .82f) / .18f) : 1;
        }

        /// <summary>True while the arms weld: sparks and the weld beams.</summary>
        public static bool Welding(float t) => t > .24f && t < .78f;

        /// <summary>Turns of the turntable so far (degrees, eased; a whole number of turns at the end).</summary>
        public static float Table(float t, int level)
        {
            int turns = 1 + Mathf.Clamp(level, 0, HighestLevel) / 2;
            return Mathf.SmoothStep(0, 1, Mathf.Clamp01(t)) * 360 * turns;
        }

        /// <summary>
        /// Joint angles (degrees) of an arm. <paramref name="side"/> +1 = arm A, -1 = arm B: B stands opposite, so its
        /// shoulder and elbow bend the other way round.
        /// </summary>
        public static void Arm(int side, float t, out float turn, out float shoulder, out float elbow, out float wrist, out float head)
        {
            float reach = Reach(t);
            turn = WorkTurn * reach;
            shoulder = WorkShoulder * reach * side;
            elbow = -WorkElbow * reach * side;
            wrist = WorkWrist * reach * side;
            // Only the tool head is free: it spins while the arm works, faster for arm B so the two never look alike.
            head = Mathf.Repeat(t * 360 * (side > 0 ? 4 : 5) * reach + 180, 360) - 180;
        }

        /// <summary>Nod of the beam emitter (degrees): it searches the target, then holds still while the beam stands.</summary>
        public static float Emitter(float t) => BeamOn(t) ? 0 : Mathf.Sin(t * Mathf.PI * 2 * 2.5f) * EmitterNod * (1 - Mathf.Clamp01(t * 3.5f));

        /// <summary>True while the test beam stands between emitter and target.</summary>
        public static bool BeamOn(float t) => t > .3f && t < .88f;

        /// <summary>Width of the test beam (metres): the licence that was bought is seen.</summary>
        public static float BeamWidth(int level) => .06f + .05f * Mathf.Clamp(level, 0, HighestLevel);
    }
}
