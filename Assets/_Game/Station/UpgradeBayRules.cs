using UnityEngine;

namespace PlanetHarvest.Station
{
    /// <summary>
    /// The motion of the upgrade room (pure): what the two robot arms, the turntable and the beam stand do while a
    /// purchase is fitted (ENTSCHEIDUNGEN.md #499). Every angle stays inside the range the model allows
    /// (Tools/Blender/station/st_contract.json, "moving"); at the start and at the end everything is at rest, so a guest
    /// who arrives in between sees nothing left half-way. No state besides the time of the run.
    /// The run (0 … 1): the thing appears as a blueprint, the arms reach in, one burst of welding per stage makes it real,
    /// a scan pass, one lamp per stage, a last flash and a turn of honour while the arms leave.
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

        /// <summary>The blueprint stands (share of the run).</summary>
        public const float AppearEnd = .14f;
        /// <summary>The arms set off, arrive, leave and are back at rest.</summary>
        public const float ReachStart = .06f, ReachEnd = .22f, LeaveStart = .72f, LeaveEnd = .88f;
        /// <summary>Window of the welding bursts.</summary>
        public const float WeldStart = .24f, WeldEnd = .58f;
        /// <summary>The scan frame runs over the finished thing.</summary>
        public const float ScanStart = .59f, ScanEnd = .72f;
        /// <summary>The first stage lamp lights, and the time to each next one.</summary>
        public const float LampStart = .72f, LampStep = .03f;
        /// <summary>Middle and half length of the last flash.</summary>
        public const float FlashAt = .88f, FlashHalf = .04f;
        /// <summary>The turn of honour begins; it ends with the run.</summary>
        public const float HonourStart = .74f;
        /// <summary>Share of a burst that is the pause after it.</summary>
        private const float BurstPause = .35f;

        /// <summary>Seconds the finished thing stays on the table after the run, and the stage lamps after it.</summary>
        public const float Afterglow = 1.1f, LampHold = 5;

        /// <summary>Seconds a fitting takes: longer for a higher stage, longest for a beam licence (the beam test).</summary>
        public static float Duration(StationDesk desk, int level) =>
            (desk == StationDesk.Beam ? 5.6f : 4.6f) + .5f * Mathf.Clamp(level, 0, HighestLevel);

        /// <summary>Strength of the picture (0.35 … 1): sparks, light and beam width grow with the stage.</summary>
        public static float Power(int level) => Mathf.Lerp(.35f, 1, Mathf.Clamp(level, 0, HighestLevel) / (float)HighestLevel);

        private static float Smooth(float from, float to, float t) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(from, to, t));

        /// <summary>How much of the blueprint stands (0 … 1).</summary>
        public static float Appear(float t) => Smooth(0, AppearEnd, t);

        /// <summary>How far the arms are down at the piece (0 rest … 1 working) at <paramref name="t"/> (0 … 1 of the run).</summary>
        public static float Reach(float t) => t < LeaveStart ? Smooth(ReachStart, ReachEnd, t) : 1 - Smooth(LeaveStart, LeaveEnd, t);

        /// <summary>True within the window of the welding; whether an arc burns right now says <see cref="Burst"/>.</summary>
        public static bool Welding(float t) => t > WeldStart && t < WeldEnd;

        /// <summary>Bursts of welding: one per stage, at least one.</summary>
        public static int Bursts(int level) => Mathf.Clamp(level, 1, HighestLevel);

        /// <summary>Index of the burst that burns at <paramref name="t"/>, or -1 (before, after and in the pauses).</summary>
        public static int Burst(float t, int level)
        {
            if (!Welding(t)) return -1;
            float at = (t - WeldStart) / (WeldEnd - WeldStart) * Bursts(level);
            int index = Mathf.Min((int)at, Bursts(level) - 1);
            return at - index < 1 - BurstPause ? index : -1;
        }

        /// <summary>From blueprint (0) to the real thing (1): grows while the arms weld.</summary>
        public static float Solid(float t) => Mathf.InverseLerp(WeldStart, WeldEnd, t);

        /// <summary>Height of the scan frame over the thing (0 foot … 1 top), or -1 while it is off.</summary>
        public static float Scan(float t)
        {
            if (t > 0 && t < AppearEnd) return Appear(t);
            return t > ScanStart && t < ScanEnd ? Mathf.Sin((t - ScanStart) / (ScanEnd - ScanStart) * Mathf.PI) : -1;
        }

        /// <summary>Stage lamps that are lit: one after another up to the stage, at most <see cref="HighestLevel"/>.</summary>
        public static int Lit(float t, int level)
        {
            if (t < LampStart) return 0;
            return Mathf.Clamp(1 + Mathf.FloorToInt((t - LampStart) / LampStep), 0, Mathf.Clamp(level, 0, HighestLevel));
        }

        /// <summary>Strength of the last flash (0 … 1), 0 at both ends of the run.</summary>
        public static float Flash(float t) => Mathf.Clamp01(1 - Mathf.Abs(t - FlashAt) / FlashHalf);

        /// <summary>
        /// Turns of the turntable so far (degrees, eased; a whole number of turns at the end): the turns of the work and one
        /// more to show the result.
        /// </summary>
        public static float Table(float t, int level)
        {
            int turns = 1 + Mathf.Clamp(level, 0, HighestLevel) / 2;
            return (Smooth(0, LeaveStart, t) * turns + Smooth(HonourStart, 1, t)) * 360;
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
