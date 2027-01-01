using System;

namespace PlanetHarvest.Progression
{
    /// <summary>
    /// The long way after the twelfth stage of the cannon: the planet is taken apart in ten stages of ten per cent each,
    /// the last one ends with the finale (<see cref="ExpeditionEnding.MinedThreshold"/>). Pure and derived from the mined
    /// share alone, so host, guest and a loaded game show the same stage without saving or sending anything. The list of
    /// contracts stays as it is; only the contract strip of the HUD tells these stages.
    /// </summary>
    public readonly struct DismantlePlan
    {
        public const int StageCount = 10;
        /// <summary>Credits for every ten per cent of the planet, and for the five per cent between two of them.</summary>
        public const int TenPercentCredits = 60000, FivePercentCredits = 25000;

        /// <summary>Running stage, 1 to <see cref="StageCount"/>; 0 when there is none (before the last contract, after the finale).</summary>
        public readonly int Stage;
        /// <summary>Mined share at which the stage ends.</summary>
        public readonly double Target;
        /// <summary>How far the stage is, 0 to 1.</summary>
        public readonly float Share;
        /// <summary>Cubic metres left until the stage ends.</summary>
        public readonly long Remaining;
        /// <summary>The next share of the planet that pays, in per cent (0 = only the finale is left), and what it pays.</summary>
        public readonly int NextPercent, NextCredits;

        private DismantlePlan(int stage, double target, float share, long remaining, int nextPercent, int nextCredits)
        {
            Stage = stage;
            Target = target;
            Share = share;
            Remaining = remaining;
            NextPercent = nextPercent;
            NextCredits = nextCredits;
        }

        public bool Runs => Stage > 0;
        public bool IsLast => Stage == StageCount;
        /// <summary>Target in whole per cent (10, 20 … 90, 99).</summary>
        public int TargetPercent => (int)Math.Round(Target * 100);

        /// <summary>What the strip shows: changes with the stage, the share in per mille and the rest in steps of 100,000 m³.</summary>
        public int Signature => Stage == 0 ? 0 : unchecked(((Stage * 101 + NextPercent) * 1009 + (int)(Share * 1000)) * 4001 + Tenths);

        /// <summary>The rest in tenths of a million cubic metres, rounded up: it reaches zero only with the stage.</summary>
        public int Tenths => (int)((Remaining + 99999) / 100000);

        /// <param name="mined">Mined share of the minable planet.</param>
        /// <param name="minable">Minable cells of the planet.</param>
        /// <param name="marks">The marks of this planet: they say which share pays next.</param>
        public static DismantlePlan At(double mined, long minable, PlanetMarks marks = null)
        {
            if (double.IsNaN(mined) || mined < 0) mined = 0;
            int stage = Math.Min(StageCount, (int)Math.Floor(mined * StageCount + 1e-9) + 1);
            double from = (stage - 1) / (double)StageCount;
            double target = stage == StageCount ? ExpeditionEnding.MinedThreshold : stage / (double)StageCount;
            float share = (float)Math.Max(0, Math.Min(1, (mined - from) / (target - from)));
            long remaining = Math.Max(0, (long)Math.Ceiling((target - mined) * minable));
            int percent = 0, credits = 0;
            for (int i = 0; marks != null && i < marks.Count; i++)
            {
                var mark = marks.At(i);
                if (mark.Percent == 0 || mark.Percent <= mined * 100) continue;
                percent = mark.Percent;
                credits = mark.Credits;
                break;
            }
            return new DismantlePlan(stage, target, share, remaining, percent, credits);
        }

        /// <summary>Premium of a whole five per cent of the planet.</summary>
        public static int CreditsFor(int percent) => percent % 10 == 0 ? TenPercentCredits : FivePercentCredits;
    }
}
