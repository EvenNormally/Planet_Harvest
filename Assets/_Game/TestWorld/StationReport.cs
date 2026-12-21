using System;
using System.Collections.Generic;
using PlanetHarvest.Mining;

namespace PlanetHarvest.TestWorld
{
    /// <summary>Lamp of a station or row, worst last (the station shows the worst of its rows).</summary>
    public enum StationState : byte { Off, Info, Ok, Running, Wrong }

    public enum StationUnit : byte { None, CubicMetres, PerMinute, Metres, MetresPerSecond, Degrees, Milliseconds, YesNo }

    /// <summary>One expected-versus-actual line. Key and argument are localization keys or material ids, no built text.</summary>
    public readonly struct StationRow
    {
        public readonly string Key;
        public readonly MaterialId Material;
        public readonly double Expected, Actual;
        public readonly bool HasExpected;
        public readonly StationUnit Unit;
        public readonly StationState State;

        public StationRow(string key, MaterialId material, double expected, double actual, bool hasExpected, StationUnit unit, StationState state)
        {
            Key = key;
            Material = material;
            Expected = expected;
            Actual = actual;
            HasExpected = hasExpected;
            Unit = unit;
            State = state;
        }
    }

    /// <summary>Measured lines of one station; refilled in place, so a refresh allocates nothing once the list has grown.</summary>
    public sealed class StationReport
    {
        private readonly List<StationRow> rows = new List<StationRow>(16);
        public IReadOnlyList<StationRow> Rows => rows;
        public StationState State { get; private set; }
        /// <summary>A guest knows neither what the host conjured nor its running throughput: both are shown without an expectation.</summary>
        internal bool Observer;

        public void Clear()
        {
            rows.Clear();
            State = StationState.Off;
        }

        private void Add(string key, MaterialId material, double expected, double actual, bool has, StationUnit unit, StationState state)
        {
            if (Observer && has && (unit == StationUnit.CubicMetres || unit == StationUnit.PerMinute))
            {
                has = false;
                state = StationState.Info;
            }
            rows.Add(new StationRow(key, material, expected, actual, has, unit, state));
            if (state > State) State = state;
        }

        /// <summary>Must match now.</summary>
        public void Compare(string key, double expected, double actual, StationUnit unit = StationUnit.CubicMetres, double tolerance = 1e-3,
            MaterialId material = MaterialId.None) =>
            Add(key, material, expected, actual, true, unit, Math.Abs(expected - actual) <= tolerance ? StationState.Ok : StationState.Wrong);

        /// <summary>Grows towards the expected value: below it is still running, above it is wrong.</summary>
        public void Reach(string key, double expected, double actual, StationUnit unit = StationUnit.CubicMetres, double tolerance = 1e-3,
            MaterialId material = MaterialId.None) =>
            Add(key, material, expected, actual, true, unit, Math.Abs(expected - actual) <= tolerance ? StationState.Ok
                : actual < expected ? StationState.Running : StationState.Wrong);

        /// <summary>A yes/no rule that must hold; <paramref name="pending"/> = cannot be judged yet.</summary>
        public void Check(string key, bool holds, bool pending = false) =>
            Add(key, MaterialId.None, 1, holds ? 1 : 0, true, StationUnit.YesNo, holds ? StationState.Ok : pending ? StationState.Running : StationState.Wrong);

        /// <summary>A value without an expectation.</summary>
        public void Info(string key, double actual, StationUnit unit = StationUnit.None, MaterialId material = MaterialId.None) =>
            Add(key, material, 0, actual, false, unit, StationState.Info);
    }

    /// <summary>
    /// Material account of a station (pure): what the test world conjured into it against what can still be found there
    /// or was handed on. Nothing may be missing; more than was conjured means that a player or a machine added some.
    /// </summary>
    public sealed class StationAudit
    {
        private readonly long[] fed = new long[HarvestInventory.MaterialSlots], present = new long[HarvestInventory.MaterialSlots];

        public void Feed(MaterialId material, long volume) => fed[(int)material] += volume;
        public long Fed(MaterialId material) => fed[(int)material];
        public long Present(MaterialId material) => present[(int)material];
        public long Missing(MaterialId material) => Math.Max(0, fed[(int)material] - present[(int)material]);

        public long FedTotal
        {
            get
            {
                long sum = 0;
                foreach (long v in fed) sum += v;
                return sum;
            }
        }

        /// <summary>Starts over: nothing was conjured yet.</summary>
        public void Clear()
        {
            Array.Clear(fed, 0, fed.Length);
            Array.Clear(present, 0, present.Length);
        }

        /// <summary>Begins a count; every holding is added with <see cref="Count(HarvestInventory)"/>.</summary>
        public void BeginCount() => Array.Clear(present, 0, present.Length);

        public void Count(HarvestInventory store)
        {
            if (store == null) return;
            for (int m = 1; m < present.Length; m++) present[m] += store.AmountOf((MaterialId)m);
        }

        public void Count(MaterialId material, long volume)
        {
            if (HarvestInventory.IsResource(material)) present[(int)material] += volume;
        }

        /// <summary>The last count becomes the expectation (after loading a save, or a new measurement).</summary>
        public void Rebase() => Array.Copy(present, fed, fed.Length);

        /// <summary>One balance line per material that was conjured.</summary>
        public void Report(StationReport report, string key)
        {
            for (int m = 1; m < fed.Length; m++)
            {
                if (fed[m] <= 0) continue;
                double expected = fed[m] / (double)HarvestInventory.CubicMetre, actual = present[m] / (double)HarvestInventory.CubicMetre;
                // More than was conjured is allowed (filled by hand); missing material never is.
                if (present[m] > fed[m]) report.Info(key, actual, StationUnit.CubicMetres, (MaterialId)m);
                else report.Compare(key, expected, actual, StationUnit.CubicMetres, 1e-6, (MaterialId)m);
            }
        }
    }
}
