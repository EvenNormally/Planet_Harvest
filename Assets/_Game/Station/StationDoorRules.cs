using PlanetHarvest.Machines;
using UnityEngine;

namespace PlanetHarvest.Station
{
    /// <summary>
    /// The run of a sliding door aboard (pure, #641): the discs of the lock turn and draw the bolts out of the seam, the leaves spring a
    /// hand's breadth apart, hold for a moment and glide into the wall. Shutting is the same run backwards: the leaves glide
    /// together, meet softly, then the bolts shoot across. One number, 0 shut and locked … 1 open, says where everything is,
    /// so a door can turn round at any moment. Only a picture: doors are neither solid nor saved nor sent; every machine opens
    /// them for the bodies it shows.
    /// </summary>
    public static class StationDoorRules
    {
        /// <summary>Seconds a door takes to open and to shut, and to open at the least for somebody who runs at it.</summary>
        public const float OpenSeconds = .95f, ShutSeconds = 1.15f, HurrySeconds = .40f;
        /// <summary>Metres from the doorway within which it opens for whoever stands there, and how much farther it stays open.</summary>
        public const float Reach = 1.9f, Slack = .6f;
        /// <summary>A door sees at most this far ahead (metres), and the fastest anybody comes (metres per second).</summary>
        public const float Farthest = 5.5f, Fastest = 12;
        /// <summary>The leaves stand clear of whoever comes this far before the doorway (metres).</summary>
        private const float Clear = .5f;
        /// <summary>Share of the run at which the bolts are out and the leaves begin to move.</summary>
        public const float Unlocked = .30f;
        /// <summary>Share of its way a leaf springs open before it glides.</summary>
        public const float Crack = .05f;
        private const float CrackEnd = .40f, GlideFrom = .46f;

        /// <summary>How far the discs of the lock are turned: 1 locked … 0 free.</summary>
        public static float Lock(float run) => 1 - RobotIk.Ease(0, .26f, Clean(run));

        /// <summary>How far the bolts stand across the seam: 1 shot … 0 drawn back.</summary>
        public static float Bolt(float run) => 1 - RobotIk.Ease(.07f, .27f, Clean(run));

        /// <summary>How far the leaves stand open: 0 shut … 1 in the wall.</summary>
        public static float Leaf(float run)
        {
            run = Clean(run);
            float glide = Mathf.Clamp01((run - GlideFrom) / (1 - GlideFrom));
            // Off quickly, into the wall gently.
            glide = glide * glide * (3 - 2 * glide) * .6f + (1 - (1 - glide) * (1 - glide)) * .4f;
            return Crack * RobotIk.Ease(Unlocked, CrackEnd, run) + (1 - Crack) * glide;
        }

        /// <summary>
        /// Whether a door wants to be open for a body at <paramref name="distance"/> that comes nearer by
        /// <paramref name="approach"/> metres per second. Who walks up to it finds it open, who stands on the teleporter does not.
        /// </summary>
        public static bool Wanted(float distance, float approach, bool open)
        {
            if (distance <= Reach + (open ? Slack : 0)) return true;
            approach = Mathf.Min(approach, Fastest);
            return approach > .8f && distance <= Farthest && distance <= Clear + approach * OpenSeconds * 1.15f;
        }

        /// <summary>Seconds the whole run takes to open for a body that comes like this: faster for a sprint.</summary>
        public static float SecondsFor(float distance, float approach) =>
            approach <= .8f ? OpenSeconds : Mathf.Clamp((distance - Clear) / Mathf.Min(approach, Fastest), HurrySeconds, OpenSeconds);

        /// <summary>The run one frame on.</summary>
        public static float Step(float run, bool wanted, float seconds, float openSeconds = OpenSeconds) =>
            Mathf.MoveTowards(Clean(run), wanted ? 1 : 0, Mathf.Max(0, seconds) / (wanted ? Mathf.Max(HurrySeconds, openSeconds) : ShutSeconds));

        /// <summary>
        /// Speed at which somebody comes nearer, smoothed over a few frames. A jump (teleporter, another body is the nearest
        /// now) counts as standing.
        /// </summary>
        public static float Approach(float before, float last, float distance, float seconds)
        {
            if (seconds <= 1e-5f) return before;
            float now = (last - distance) / seconds;
            if (!(Mathf.Abs(now) <= Fastest * 2)) return 0;
            return Mathf.Lerp(before, now, 1 - Mathf.Exp(-seconds * 20));
        }

        private static float Clean(float run) => run >= 0 ? Mathf.Min(run, 1) : 0;
    }
}
