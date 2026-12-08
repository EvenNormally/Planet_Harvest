using System;
using System.Collections.Generic;
using System.IO;

namespace PlanetHarvest.Logistics
{
    /// <summary>State of the one pump of saves before version 22 (read for the migration only).</summary>
    public enum PumpState
    {
        NotBuilt = 0,
        Stopped = 1,
        Pumping = 2,
        Full = 3,
        Dry = 4
    }

    /// <summary>
    /// Lake and pump of saves before version 22 (read for the migration only): the lake's rest (-1 = untouched), the
    /// pump's state and what its tank held.
    /// </summary>
    [Serializable]
    public sealed class WaterSnapshot
    {
        public long reservoirRemaining = -1;
        public PumpState pump;
        public long tank;
        public float timer;
    }

    /// <summary>Saved water state: the volume (cm³) drawn from every water body, in the order of the field's lakes.</summary>
    [Serializable]
    public sealed class WaterWorksSnapshot
    {
        public long[] drawn;
    }

    /// <summary>
    /// The finite water bodies of a planet (mountain lake, further lakes, sea), one reservoir each in the order of
    /// <c>EarthPlanetField.Lakes</c>. No fluid simulation: only the volume drawn per body is tracked, and the water
    /// level of a body follows from its fill (<c>WaterBasins</c>). The drawn volume is the state (not the rest), so a
    /// save stays meaningful when a nominal volume is retuned. Water only ever moves from a body into an inventory, so
    /// the total stays constant.
    /// </summary>
    public sealed class WaterWorks
    {
        private readonly long[] capacity, drawn;

        /// <summary>Changes with every draw and restore (level display, network sync).</summary>
        public int Revision { get; private set; }
        public int Count => capacity.Length;

        /// <param name="capacities">Nominal volume of every body in cm³.</param>
        public WaterWorks(IReadOnlyList<long> capacities)
        {
            if (capacities == null) throw new ArgumentNullException(nameof(capacities));
            capacity = new long[capacities.Count];
            drawn = new long[capacities.Count];
            for (int i = 0; i < capacity.Length; i++)
            {
                if (capacities[i] < 1) throw new ArgumentOutOfRangeException(nameof(capacities));
                capacity[i] = capacities[i];
            }
        }

        private bool Has(int body) => (uint)body < (uint)capacity.Length;

        public long Capacity(int body) => Has(body) ? capacity[body] : 0;
        public long Drawn(int body) => Has(body) ? drawn[body] : 0;
        public long Remaining(int body) => Has(body) ? capacity[body] - drawn[body] : 0;
        /// <summary>Remaining share of a body, 1 = untouched, 0 = empty (also for unknown bodies).</summary>
        public double Fill(int body) => Has(body) ? (double)(capacity[body] - drawn[body]) / capacity[body] : 0;

        /// <summary>Everything drawn so far (the water line of the material balance).</summary>
        public long TotalDrawn
        {
            get
            {
                long sum = 0;
                for (int i = 0; i < drawn.Length; i++) sum += drawn[i];
                return sum;
            }
        }

        /// <summary>Takes up to <paramref name="volume"/> from a body and returns what was actually available.</summary>
        public long Draw(int body, long volume)
        {
            if (!Has(body) || volume <= 0) return 0;
            long taken = Math.Min(volume, capacity[body] - drawn[body]);
            if (taken <= 0) return 0;
            drawn[body] += taken;
            Revision++;
            return taken;
        }

        /// <summary>
        /// Developer mode only: sets the remaining share of a body directly. Water appears or vanishes without a booking,
        /// so the caller marks the save (<c>DeveloperMode.Tainted</c>).
        /// </summary>
        public void DeveloperSetFill(int body, double fill)
        {
            if (!Has(body)) return;
            fill = Math.Max(0, Math.Min(1, fill));
            long value = capacity[body] - (long)Math.Round(capacity[body] * fill);
            if (value == drawn[body]) return;
            drawn[body] = value;
            Revision++;
        }

        public WaterWorksSnapshot Capture() => new WaterWorksSnapshot { drawn = (long[])drawn.Clone() };

        /// <summary>Restores a validated state; a missing state or missing bodies mean untouched water.</summary>
        public void Restore(WaterWorksSnapshot state)
        {
            bool changed = false;
            for (int i = 0; i < drawn.Length; i++)
            {
                long value = state?.drawn != null && i < state.drawn.Length ? state.drawn[i] : 0;
                if (value < 0 || value > capacity[i]) throw new ArgumentOutOfRangeException(nameof(state));
                changed |= drawn[i] != value;
                drawn[i] = value;
            }
            if (changed) Revision++;
        }

        /// <summary>Checks a saved state against the nominal volumes (cm³): nothing negative, nothing beyond a body.</summary>
        public static void Validate(WaterWorksSnapshot state, IReadOnlyList<long> capacities)
        {
            if (state?.drawn == null) return;
            if (capacities == null || state.drawn.Length > capacities.Count)
                throw new InvalidDataException("Ungültiger Wasserstand: unbekannter Wasserkörper.");
            for (int i = 0; i < state.drawn.Length; i++)
                if (state.drawn[i] < 0 || state.drawn[i] > capacities[i])
                    throw new InvalidDataException("Ungültiger Wasserstand.");
        }

        /// <summary>Water removed from all bodies according to a snapshot (0 when absent).</summary>
        public static long Drawn(WaterWorksSnapshot state)
        {
            if (state?.drawn == null) return 0;
            long sum = 0;
            for (int i = 0; i < state.drawn.Length; i++) sum += state.drawn[i];
            return sum;
        }
    }
}
