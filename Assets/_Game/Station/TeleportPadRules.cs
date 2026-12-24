using UnityEngine;

namespace PlanetHarvest.Station
{
    /// <summary>
    /// The show of one jump on a teleporter (pure): three rings rise around the traveller, the lens in the floor opens, a
    /// column of light stands between floor and ceiling, then everything sinks back. <c>t</c> is the share of the show
    /// (0 … 1); at both ends everything rests, so a jump that is never watched leaves nothing half-way. Ring 0 rises first
    /// and highest and sinks last, so the rings never pass each other.
    /// </summary>
    public static class TeleportPadRules
    {
        public const int RingCount = 3;
        /// <summary>Seconds a jump is shown.</summary>
        public const float Duration = 1.6f;
        /// <summary>Highest lift of a ring (metres): below the ceiling of the arrival node, as the model allows it.</summary>
        public const float MaxLift = 1.9f;
        /// <summary>Turn of the floor lens (degrees) from closed (0, at rest) to open.</summary>
        public const float IrisOpen = 60;
        /// <summary>Between these shares all rings hang at their height.</summary>
        public const float HoldStart = .4f, HoldEnd = .6f;
        /// <summary>Speed limits (metres and degrees per second) a pad follows the rules with when a second jump cuts in.</summary>
        public const float LiftSpeed = 12, IrisSpeed = 900;
        /// <summary>Height of the light column on the cannon deck, and aboard when the model names no ceiling lens (metres).</summary>
        public const float DeckColumn = 2.6f, StationColumn = 2.9f;

        private const float LowerRing = .6f, FirstRise = .03f, RiseLater = .06f, RiseTime = .22f, SinkLater = .06f, SinkTime = .24f;

        private static float Smooth(float x) => Mathf.SmoothStep(0, 1, x);

        /// <summary>0 before <paramref name="up"/>, 1 between the two ramps, 0 after <paramref name="down"/> + <paramref name="fall"/>.</summary>
        private static float Window(float t, float up, float rise, float down, float fall) =>
            Smooth((t - up) / rise) * (1 - Smooth((t - down) / fall));

        private static float RingShare(int ring, float t) =>
            Window(t, FirstRise + RiseLater * ring, RiseTime, HoldEnd + SinkLater * (RingCount - 1 - ring), SinkTime);

        /// <summary>Metres a ring (0 … 2) hangs above its trench.</summary>
        public static float RingLift(int ring, float t) => (MaxLift - LowerRing * ring) * RingShare(ring, t);

        /// <summary>Degrees per second a ring spins; neighbours run against each other, in the trench they stand still.</summary>
        public static float RingSpin(int ring, float t) => ((ring & 1) == 0 ? 1 : -1) * (420 - 90 * ring) * RingShare(ring, t);

        /// <summary>Turn of the floor lens (degrees): closed at rest, open while the column stands.</summary>
        public static float Iris(float t) => IrisOpen * Window(t, 0, .18f, .74f, .24f);

        /// <summary>Strength of the light column (0 … 1).</summary>
        public static float Column(float t) => Window(t, .02f, .1f, HoldEnd, .32f);

        /// <summary>The flash of the jump itself (0 … 1): at once, then it fades.</summary>
        public static float Flash(float t) => Window(t, 0, .05f, .05f, .4f);

        /// <summary>True while sparks rise in the column.</summary>
        public static bool Sparks(float t) => t > .02f && t < .52f;

        /// <summary>Brightness of the status light: a slow pulse at rest, bright during a jump.</summary>
        public static float Lamp(float seconds, float t) => .75f + .25f * Mathf.Sin(seconds * 2.4f) + 1.4f * Flash(t) + .8f * Column(t);

        /// <summary>
        /// Where the show goes on when another jump starts at <paramref name="t"/>: rising rings keep rising, hanging or
        /// sinking ones go back to the hold.
        /// </summary>
        public static float Resume(float t) => Mathf.Clamp(t, 0, HoldStart);
    }
}
