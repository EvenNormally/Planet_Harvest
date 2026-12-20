using System;
using PlanetHarvest.Mining;
using UnityEngine;

namespace PlanetHarvest.Characters
{
    /// <summary>
    /// What the backpack on a miner's back shows, from the real inventory: fill = used / capacity (the gauge), and which
    /// of the <see cref="Lumps"/> ore lumps behind the windows are visible and in which material colour (bottom first,
    /// the larger amounts lower). Pure arithmetic, EditMode-testable; <see cref="CharacterRig"/> hands the result to the
    /// pack shader only when <see cref="Signature"/> changed.
    /// </summary>
    public sealed class PackDisplay
    {
        /// <summary>Ore lumps modelled in the pack (Tools/Blender/charaktere/char_specs.py build_pack).</summary>
        public const int Lumps = 12;

        public float Fill { get; private set; }
        /// <summary>Lumps shown (the shader shows lump i while Fill · Lumps exceeds i by a little).</summary>
        public int Shown { get; private set; }
        public readonly Color32[] Colors = new Color32[Lumps];
        /// <summary>Changes whenever fill steps or the colour order changes.</summary>
        public int Signature { get; private set; } = -1;

        private readonly long[] share = new long[HarvestInventory.MaterialSlots];
        private readonly int[] counts = new int[HarvestInventory.MaterialSlots];
        private readonly long[] remainder = new long[HarvestInventory.MaterialSlots];
        private readonly int[] order = new int[HarvestInventory.MaterialSlots];
        private readonly long[] read = new long[HarvestInventory.MaterialSlots];

        /// <summary>Reads amounts per <see cref="MaterialId"/> and the pack capacity. False when nothing visible changed.</summary>
        public bool Update(long[] amounts, long capacity)
        {
            long total = 0;
            int materials = Math.Min(amounts?.Length ?? 0, share.Length);
            for (int i = 0; i < share.Length; i++)
            {
                share[i] = i < materials ? Math.Max(0, amounts[i]) : 0;
                total += share[i];
            }
            float fill = capacity > 0 ? Mathf.Clamp01((float)((double)total / capacity)) : 0;
            int shown = total <= 0 ? 0 : Mathf.Clamp(Mathf.CeilToInt(fill * Lumps - 0.15f), 1, Lumps);
            Distribute(total, shown);
            int signature = Mathf.RoundToInt(fill * 60) * 31 + shown;
            for (int i = 0; i < Lumps; i++) signature = signature * 17 + (Colors[i].r << 16 | Colors[i].g << 8 | Colors[i].b);
            Fill = fill;
            Shown = shown;
            if (signature == Signature) return false;
            Signature = signature;
            return true;
        }

        public bool Update(HarvestInventory pack)
        {
            if (pack == null) return Update(null, 1);
            for (int i = 0; i < read.Length; i++) read[i] = pack.AmountOf((MaterialId)i);
            return Update(read, Math.Max(1, pack.Capacity));
        }

        /// <summary>Largest remainder over the shown lumps; every material present gets a lump while there is room.</summary>
        private void Distribute(long total, int shown)
        {
            Array.Clear(counts, 0, counts.Length);
            int n = 0;
            for (int i = 0; i < share.Length; i++)
                if (share[i] > 0) order[n++] = i;
            // larger amounts first (they sit at the bottom), ties by material id
            Array.Sort(order, 0, n, Comparer.Instance.With(share));
            int left = shown;
            if (total > 0)
            {
                for (int k = 0; k < n; k++)
                {
                    int m = order[k];
                    counts[m] = (int)(share[m] * shown / total);
                    remainder[m] = share[m] * shown % total;
                    left -= counts[m];
                }
                // every material present gets a lump while there is room
                for (int k = 0; k < n && left > 0; k++)
                {
                    int m = order[k];
                    if (counts[m] == 0) { counts[m] = 1; remainder[m] = -1; left--; }
                }
                // the rest by largest remainder (ties: the larger amount)
                while (left > 0 && n > 0)
                {
                    int best = order[0];
                    for (int k = 1; k < n; k++)
                        if (remainder[order[k]] > remainder[best]) best = order[k];
                    counts[best]++;
                    remainder[best] = -1;
                    left--;
                    bool any = false;
                    for (int k = 0; k < n; k++) any |= remainder[order[k]] >= 0;
                    if (!any) for (int k = 0; k < n; k++) remainder[order[k]] = 0;
                }
            }
            int lump = 0;
            for (int k = 0; k < n && lump < Lumps; k++)
            {
                int m = order[k];
                var color = UI.IconKit.MaterialColor((MaterialId)m);
                for (int c = 0; c < counts[m] && lump < Lumps; c++) Colors[lump++] = color;
            }
            // the hidden lumps above keep the colour of the top one (no pop when the next one appears)
            var last = lump > 0 ? Colors[lump - 1] : UI.IconKit.MaterialColor(MaterialId.Stone);
            for (; lump < Lumps; lump++) Colors[lump] = last;
        }

        private sealed class Comparer : System.Collections.Generic.IComparer<int>
        {
            public static readonly Comparer Instance = new Comparer();
            private long[] values;

            public Comparer With(long[] amounts)
            {
                values = amounts;
                return this;
            }

            public int Compare(int a, int b)
            {
                int c = values[b].CompareTo(values[a]);
                return c != 0 ? c : a.CompareTo(b);
            }
        }
    }
}
