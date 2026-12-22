using System;
using System.Collections.Generic;
using System.Text;
using PlanetHarvest.Mining;

namespace PlanetHarvest.Core
{
    /// <summary>Lines of the material balance: every cubic metre is in exactly one of them. Runtime only, not saved.</summary>
    public enum BalancePool
    {
        Backpacks,
        /// <summary>Stage containers on the deck of the cannon.</summary>
        Containers,
        /// <summary>Container on the loader arm, containers in the barrel and the flying shot (name kept from the elevator cabin).</summary>
        Cabin,
        Orbit,
        /// <summary>Hoppers and packets of the beam network.</summary>
        Beams,
        /// <summary>Robot boxes (= robot hoppers) of every fleet.</summary>
        Robots,
        Vehicles,
        Capsules,
        /// <summary>Building stores and the loads of courier drones under way.</summary>
        Buildings,
        /// <summary>Buffers of the salvage drones.</summary>
        Drones
    }

    /// <summary>
    /// Running check of the material balance (pure; development and test world). The full check of a save only says that
    /// something is wrong; this one compares two moments and names the pools that changed in between, so a loss or a
    /// doubled booking is found where it happens. The first call sets the baseline; a reported drift becomes the new one
    /// and is not reported again.
    /// </summary>
    public sealed class LiveLedger
    {
        public const int Pools = (int)BalancePool.Drones + 1;

        public readonly struct Drift
        {
            public readonly MaterialId Material;
            /// <summary>Volume that appeared (positive) or vanished (negative) since the last check, cm³.</summary>
            public readonly long Volume;
            /// <summary>Pools that changed since the last check, with their change in m³.</summary>
            public readonly string Changes;

            public Drift(MaterialId material, long volume, string changes)
            {
                Material = material;
                Volume = volume;
                Changes = changes;
            }

            public override string ToString() => $"{Material}: {Volume} cm³ ({Changes})";
        }

        private readonly long[,] last = new long[HarvestInventory.MaterialSlots, Pools];
        private readonly long[] offset = new long[HarvestInventory.MaterialSlots];
        private readonly long[] now = new long[Pools];
        private readonly StringBuilder text = new StringBuilder();
        private bool started;

        /// <summary>Forgets the baseline (after loading, or when material was added on purpose).</summary>
        public void Restart() => started = false;

        /// <summary>
        /// Reads every pool through <paramref name="booked"/> and compares the sum with <paramref name="expected"/> (mined,
        /// drawn and harvested volume). Adds one entry per material that drifted since the last call to
        /// <paramref name="drifts"/> and returns their number.
        /// </summary>
        public int Check(Func<MaterialId, BalancePool, long> booked, Func<MaterialId, long> expected, ICollection<Drift> drifts)
        {
            if (booked == null) throw new ArgumentNullException(nameof(booked));
            if (expected == null) throw new ArgumentNullException(nameof(expected));
            int found = 0;
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
            {
                var material = (MaterialId)m;
                long total = 0;
                for (int p = 0; p < Pools; p++) total += now[p] = booked(material, (BalancePool)p);
                long difference = total - expected(material);
                if (started && difference != offset[m])
                {
                    text.Clear();
                    for (int p = 0; p < Pools; p++)
                    {
                        long change = now[p] - last[m, p];
                        if (change == 0) continue;
                        if (text.Length > 0) text.Append(", ");
                        text.Append((BalancePool)p).Append(change > 0 ? " +" : " ")
                            .Append((change / (double)HarvestInventory.CubicMetre).ToString("0.######", System.Globalization.CultureInfo.InvariantCulture));
                    }
                    drifts?.Add(new Drift(material, difference - offset[m], text.Length > 0 ? text.ToString() : "ground"));
                    found++;
                }
                offset[m] = difference;
                for (int p = 0; p < Pools; p++) last[m, p] = now[p];
            }
            started = true;
            return found;
        }
    }
}
