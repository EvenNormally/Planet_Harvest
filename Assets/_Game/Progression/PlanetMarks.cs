using System;
using System.Collections.Generic;

namespace PlanetHarvest.Progression
{
    /// <summary>One mark on the way through the planet: so many cubic metres mined, and the premium for it.</summary>
    public readonly struct PlanetMark
    {
        public readonly long Cells;
        /// <summary>Whole per cent of the planet, 0 for a mark counted in cubic metres.</summary>
        public readonly int Percent;
        public readonly int Credits;
        /// <summary>A power of ten or a share of the planet: worth the bright plate.</summary>
        public readonly bool Great;

        public PlanetMark(long cells, int percent, int credits, bool great)
        {
            Cells = cells;
            Percent = percent;
            Credits = credits;
            Great = great;
        }
    }

    /// <summary>
    /// The marks of one planet, without any Unity objects: up to ten million cubic metres counted in volume (six per power
    /// of ten), beyond that every five per cent of the planet. They follow from the size of the planet alone and are
    /// compared with the mined cells, so nothing about them is saved or sent: every machine knows which ones are reached,
    /// and the host pays a mark in the moment its cells go. The premiums are small on purpose, see the balance test
    /// (at most 5 % of what the contracts have paid by then).
    /// </summary>
    public sealed class PlanetMarks
    {
        /// <summary>Largest mark counted in cubic metres; shares of the planet start above it.</summary>
        public const long LargestVolume = 10000000;
        public const int PercentStep = 5, LastPercent = 95;

        private static readonly int[] Steps = { 100, 150, 200, 300, 500, 750 };
        /// <summary>Premiums per power of ten, starting at 100 m³, in the order of <see cref="Steps"/>.</summary>
        private static readonly int[] Premiums =
        {
            5, 5, 10, 10, 15, 20,
            40, 40, 50, 60, 80, 100,
            150, 150, 200, 250, 300, 400,
            600, 600, 700, 800, 1000, 1200,
            1500, 1500, 1500, 2000, 2000, 2500,
            5000
        };

        private readonly PlanetMark[] marks;

        public long InitialCells { get; }
        public int Count => marks.Length;
        public PlanetMark At(int index) => marks[index];

        /// <param name="initialCells">Solid cells of the untouched planet (never changes, unlike the minable ones).</param>
        public PlanetMarks(long initialCells)
        {
            InitialCells = initialCells;
            var list = new List<PlanetMark>(Premiums.Length + 19);
            long decade = 1;
            for (int i = 0; i < Premiums.Length; i++)
            {
                if (i > 0 && i % Steps.Length == 0) decade *= 10;
                long cells = Steps[i % Steps.Length] * decade;
                if (cells > initialCells) break;
                list.Add(new PlanetMark(cells, 0, Premiums[i], i % Steps.Length == 0));
            }
            for (int percent = PercentStep; percent <= LastPercent; percent += PercentStep)
            {
                long cells = (initialCells * percent + 99) / 100;
                if (cells > LargestVolume) list.Add(new PlanetMark(cells, percent, DismantlePlan.CreditsFor(percent), true));
            }
            marks = list.ToArray();
        }

        /// <summary>Number of marks reached with <paramref name="removed"/> mined cells.</summary>
        public int Level(long removed)
        {
            int low = 0, high = marks.Length;
            while (low < high)
            {
                int middle = (low + high) >> 1;
                if (marks[middle].Cells <= removed) low = middle + 1;
                else high = middle;
            }
            return low;
        }

        /// <summary>Cells at which the mark after <paramref name="level"/> reached ones comes; no more marks: never.</summary>
        public long NextAt(int level) => level < marks.Length ? marks[Math.Max(0, level)].Cells : long.MaxValue;

        /// <summary>Premium of all marks between two levels: a jump over several marks pays each of them.</summary>
        public int CreditsBetween(int from, int to)
        {
            int sum = 0;
            for (int i = Math.Max(0, from); i < to && i < marks.Length; i++) sum += marks[i].Credits;
            return sum;
        }

        /// <summary>
        /// Whether the cannon comments the same moment (<see cref="FinaleCommentary"/>): then its line stands for the mark.
        /// </summary>
        public static bool Commented(in PlanetMark mark)
        {
            if (mark.Percent == 0) return false;
            foreach (double threshold in FinaleCommentary.Thresholds)
                if ((int)Math.Round(threshold * 1000) == mark.Percent * 10) return true;
            return false;
        }
    }
}
