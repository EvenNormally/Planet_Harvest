using System;

namespace PlanetHarvest.Progression
{
    /// <summary>
    /// The elevator's comments on the way to the finale (ENTSCHEIDUNGEN.md #126), without any Unity objects: at fixed
    /// mined shares of the minable planet it reports the missing planetary mass up to the finale trigger
    /// (<see cref="ExpeditionEnding.MinedThreshold"/>), from <see cref="FinalStretch"/> on the view shakes, and a big jump
    /// of the quota within one HUD refresh makes the planet gauge pulse. Every machine derives this from its own
    /// (synchronised) terrain, so host and guest see the same comments without extra network traffic.
    /// </summary>
    public static class FinaleCommentary
    {
        /// <summary>Mined shares at which the elevator speaks, ascending and all below the finale trigger.</summary>
        public static readonly double[] Thresholds = { .25, .50, .75, .90, .95, .98, .99, .994, .9949 };

        /// <summary>Index of the first comment that shakes the view (95 %).</summary>
        public const int FinalStretch = 4;

        /// <summary>
        /// Smallest quota rise within one HUD refresh that counts as a visible jump: 0.005 percentage points, about
        /// 8 600 cells on the coast world. Hand tools and dynamite stay below it; a singularity or a leviathan bite does not.
        /// </summary>
        public const double VisibleJump = .00005;

        /// <summary>Number of thresholds reached at <paramref name="mined"/> (0 below the first; NaN counts as 0).</summary>
        public static int Level(double mined)
        {
            int level = 0;
            while (level < Thresholds.Length && mined >= Thresholds[level]) level++;
            return level;
        }

        /// <summary>
        /// The comment to show when the quota rose from <paramref name="before"/> to <paramref name="after"/>: the highest
        /// threshold crossed (a singularity jumping several thresholds gets one comment, not a queue), -1 if none.
        /// </summary>
        public static int Crossed(double before, double after)
        {
            int from = Level(before), to = Level(after);
            return to > from ? to - 1 : -1;
        }

        /// <summary>Localisation key of a comment's remark (UI/LocalizationTexts).</summary>
        public static string Key(int index) => "finale.comment." + index;

        /// <summary>Missing planetary mass until the finale, in percent of the minable planet (never negative).</summary>
        public static double MissingPercent(double mined) =>
            double.IsNaN(mined) ? ExpeditionEnding.MinedThreshold * 100 : Math.Max(0, ExpeditionEnding.MinedThreshold - mined) * 100;

        /// <summary>True when the quota rose visibly between two HUD refreshes.</summary>
        public static bool IsJump(double before, double after) => after - before >= VisibleJump;

        /// <summary>View shake in metres for a comment: none before the final stretch, then stronger with every threshold.</summary>
        public static float ShakePeak(int index) =>
            index < FinalStretch || index >= Thresholds.Length ? 0 : .12f + .04f * (index - FinalStretch);
    }
}
