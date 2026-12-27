using UnityEngine;

namespace PlanetHarvest.Construction
{
    /// <summary>
    /// Doors and gates of the construction kit (pure, #548): they open while somebody stands near and shut behind them.
    /// Every machine derives that from the bodies it shows, so a door is neither saved nor sent. The leaves are models of
    /// their own (Tools/Blender/konstruktion k11, k12, k14); their travel is the contract checked there.
    /// </summary>
    public static class DoorRule
    {
        /// <summary>Metres from the middle of a door within which it opens, and how much farther somebody must go before it shuts.</summary>
        public const float Reach = 3.5f, GateReach = 6.5f, Slack = .6f;
        /// <summary>Seconds a door and a gate take to open or shut.</summary>
        public const float Seconds = .45f, GateSeconds = .75f;
        /// <summary>Metres a door leaf slides along the wall (+x of the part) and degrees a gate leaf swings.</summary>
        public const float Travel = 1.25f, Swing = 90f;
        /// <summary>The hinges of the gate stand this far left and right of the middle of the part.</summary>
        public const float Hinge = 1.6f;
        /// <summary>Height of the middle of a doorway above the foot of the part.</summary>
        public const float Middle = 1.3f;

        /// <summary>The part has a leaf that moves.</summary>
        public static bool Moves(ModuleKind kind) => kind == ModuleKind.Door || kind == ModuleKind.BarDoor || kind == ModuleKind.Gate;

        public static bool IsGate(ModuleKind kind) => kind == ModuleKind.Gate;

        public static float ReachOf(ModuleKind kind) => IsGate(kind) ? GateReach : Reach;

        public static float SecondsOf(ModuleKind kind) => IsGate(kind) ? GateSeconds : Seconds;

        /// <summary>
        /// Whether a door wants to stand open for a body at this distance (squared metres). A door that is open stays so
        /// a little longer, so somebody on the threshold of the reach does not make it flutter.
        /// </summary>
        public static bool Wanted(float sqrDistance, ModuleKind kind, bool open)
        {
            float reach = ReachOf(kind) + (open ? Slack : 0);
            return sqrDistance <= reach * reach;
        }

        /// <summary>The share a door stands open (0 shut … 1 open) after <paramref name="seconds"/> on its way.</summary>
        public static float Step(float open, bool wanted, float seconds, ModuleKind kind) =>
            Mathf.MoveTowards(open, wanted ? 1 : 0, Mathf.Max(0, seconds) / SecondsOf(kind));

        /// <summary>Metres the leaf of a sliding door stands aside.</summary>
        public static float Slide(float open) => Mathf.SmoothStep(0, 1, Mathf.Clamp01(open)) * Travel;

        /// <summary>
        /// Degrees the leaves of a gate stand open; <paramref name="side"/> +1 swings them to the inside of the part (−z),
        /// −1 to the outside.
        /// </summary>
        public static float Angle(float open, int side) => Mathf.SmoothStep(0, 1, Mathf.Clamp01(open)) * Swing * side;

        /// <summary>
        /// The way a gate swings for somebody who comes from <paramref name="localZ"/> (their place along the part's
        /// forward): away from them.
        /// </summary>
        public static int SwingSide(float localZ) => localZ >= 0 ? 1 : -1;

        /// <summary>
        /// Whether the leaf blocks bodies. A sliding leaf always does (it moves out of the doorway); the leaves of a gate
        /// only while shut, so they never sweep a body or a vehicle away.
        /// </summary>
        public static bool Solid(ModuleKind kind, float open) => !IsGate(kind) || open <= 0;
    }
}
