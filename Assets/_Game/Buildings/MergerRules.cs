using System;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;

namespace PlanetHarvest.Buildings
{
    /// <summary>How the inlets of a merger share its room when there is too little for all (saved as a number).</summary>
    public enum MergerMode
    {
        Even = 0,
        /// <summary>The lower an inlet's number, the earlier it is served; the next ones get what is left.</summary>
        Priority = 1,
        /// <summary>By weight.</summary>
        Share = 2
    }

    /// <summary>
    /// Merger (ENTSCHEIDUNGEN.md #238, #299, pure): up to <see cref="MaxInputs"/> chains deliver into a small store, chains
    /// linked to its outlet draw from it like from a buffer store. Takes every program material; partly when full. The rules
    /// matter only while more arrives than fits: until then every inlet delivers all it has. Inlets are named by the id of their chain, like those of a store (#297).
    /// </summary>
    public static class MergerRules
    {
        public const int MaxInputs = 4, MaxWeight = 9;
        /// <summary>Store size per level (m³).</summary>
        public static readonly int[] StorageCubicMetres = { 40, 160 };

        private const int FormatNumber = 1, ModeField = 1, InletField = 2, InletFields = 4;
        public const int ConfigLength = InletField + MaxInputs * InletFields;

        private static readonly int[] standard = Default();

        /// <summary>All inlets open and served evenly.</summary>
        public static int[] Default()
        {
            var config = new int[ConfigLength];
            config[0] = FormatNumber;
            for (int i = 0; i < MaxInputs; i++) config[InletField + i * InletFields + 2] = 1;
            return config;
        }

        /// <summary>The rules to use (read only); the default for missing or foreign ones.</summary>
        public static int[] OrDefault(int[] config) => config != null && config.Length == ConfigLength ? config : standard;

        public static bool Valid(int[] config)
        {
            if (config == null || config.Length != ConfigLength || config[0] != FormatNumber) return false;
            if (config[ModeField] < 0 || config[ModeField] > (int)MergerMode.Share) return false;
            for (int i = 0; i < MaxInputs; i++)
            {
                int at = InletField + i * InletFields;
                if (config[at] < 0 || config[at + 1] < 0 || config[at + 1] > 1 || config[at + 2] < 1 || config[at + 2] > MaxWeight) return false;
                if (config[at + 3] < 0 || config[at + 3] > StorageRules.MaxRate) return false;
                for (int j = 0; j < i; j++) if (config[at] != 0 && config[InletField + j * InletFields] == config[at]) return false;
            }
            return true;
        }

        public static MergerMode Mode(int[] config) => (MergerMode)OrDefault(config)[ModeField];

        private static int At(int[] config, int line)
        {
            for (int i = 0; line > 0 && i < MaxInputs; i++) if (config[InletField + i * InletFields] == line) return InletField + i * InletFields;
            return -1;
        }

        private static int Read(int[] config, int line, int field, int otherwise)
        {
            config = OrDefault(config);
            int at = At(config, line);
            return at < 0 ? otherwise : config[at + field];
        }

        public static bool InletOn(int[] config, int line) => Read(config, line, 1, 0) == 0;
        /// <summary>Weight of an inlet, or its place in the order (1 = first).</summary>
        public static int Weight(int[] config, int line) => Read(config, line, 2, 1);
        /// <summary>Most the inlet takes (m³ per minute, 0 = no limit).</summary>
        public static int Rate(int[] config, int line) => Read(config, line, 3, 0);

        public static int[] WithMode(int[] config, MergerMode mode)
        {
            var copy = (int[])OrDefault(config).Clone();
            copy[ModeField] = (int)mode;
            return copy;
        }

        /// <summary>Rules of the inlet of a chain; rules of chains that no longer arrive make room.</summary>
        public static int[] WithInlet(int[] config, int line, bool on, int weight, int rate, System.Collections.Generic.IReadOnlyList<int> arriving)
        {
            var copy = (int[])OrDefault(config).Clone();
            for (int i = 0; arriving != null && i < MaxInputs; i++)
            {
                int known = copy[InletField + i * InletFields];
                bool alive = known == line;
                for (int a = 0; a < arriving.Count; a++) alive |= arriving[a] == known;
                if (known != 0 && !alive) Put(copy, InletField + i * InletFields, 0, true, 1, 0);
            }
            int at = At(copy, line);
            for (int i = 0; at < 0 && i < MaxInputs; i++) if (copy[InletField + i * InletFields] == 0) at = InletField + i * InletFields;
            if (at >= 0) Put(copy, at, line, on, weight, rate);
            return copy;
        }

        private static void Put(int[] config, int at, int line, bool on, int weight, int rate)
        {
            config[at] = line;
            config[at + 1] = on ? 0 : 1;
            config[at + 2] = weight;
            config[at + 3] = rate;
        }

        /// <summary>Beam intake of the chain <paramref name="line"/>; returns the moved volume.</summary>
        public static long Accept(Building merger, FreightProgram program, int line, HarvestInventory source, MaterialId material, long volume, float now)
        {
            if (source == null || volume <= 0 || !InletOn(merger.Config, line) || !BufferRules.Takes(program, material)) return 0;
            var content = merger.Content;
            long wanted = Math.Min(volume, merger.Inflow.Allowance(line, Rate(merger.Config, line), now));
            long quota = merger.Inlets.Quota(line, Mode(merger.Config), Weight(merger.Config, line), wanted, content.Free, content.Capacity, now);
            long moved = wanted > 0 && quota > 0 ? source.TransferTo(content, material, Math.Min(wanted, quota)) : 0;
            merger.Inlets.Note(line, moved, wanted < volume, now);
            merger.Inflow.Note(line, 1, material, 0, moved, now);
            return moved;
        }
    }

    /// <summary>Runtime state of a merger's inlets (not saved): what each one delivered while room was short, per weight.</summary>
    public sealed class InletSplit
    {
        private struct Inlet
        {
            public int Line, Weight;
            public double Score;
            public float AskedAt;
            public long Wanted;
        }

        private readonly Inlet[] inlets = new Inlet[MergerRules.MaxInputs];
        private float shortAt = float.NegativeInfinity;

        private int IndexOf(int line)
        {
            int oldest = 0;
            for (int i = 0; i < inlets.Length; i++)
            {
                if (inlets[i].Line == line) return i;
                if (inlets[i].Line == 0 || (inlets[oldest].Line != 0 && inlets[i].AskedAt < inlets[oldest].AskedAt)) oldest = i;
            }
            inlets[oldest] = new Inlet { Line = line, Weight = 1, AskedAt = float.NegativeInfinity };
            return oldest;
        }

        private bool Alive(int i, float now) => inlets[i].Line != 0 && now - inlets[i].AskedAt <= SorterSplit.AliveSeconds;

        /// <summary>Another inlet than <paramref name="me"/> that asked lately and delivered least per weight; double.MaxValue = none.</summary>
        private double Lowest(int me, float now)
        {
            double lowest = double.MaxValue;
            for (int i = 0; i < inlets.Length; i++) if (i != me && Alive(i, now)) lowest = Math.Min(lowest, inlets[i].Score);
            return lowest;
        }

        /// <summary>
        /// How much the inlet may deliver now (cm³). While everything fits: all of it. After a packet did not fit, an even or
        /// weighted inlet waits as soon as it is ahead of another one by an eighth of the merger. In priority mode a later
        /// inlet always leaves free what the earlier ones brought last.
        /// </summary>
        public long Quota(int line, MergerMode mode, int weight, long wanted, long free, long capacity, float now)
        {
            int me = IndexOf(line);
            if (mode == MergerMode.Even) weight = 1;
            double lowest = Lowest(me, now);
            long ahead = 0;
            for (int i = 0; i < inlets.Length; i++)
                if (i != me && Alive(i, now) && inlets[i].Weight < weight) ahead += inlets[i].Wanted;
            // One that comes back starts level with the others.
            if (!Alive(me, now) && lowest < double.MaxValue) inlets[me].Score = Math.Max(inlets[me].Score, lowest);
            inlets[me].AskedAt = now;
            inlets[me].Weight = weight;
            inlets[me].Wanted = wanted;
            if (mode == MergerMode.Priority) return Math.Max(0, free - ahead);
            if (wanted > free) shortAt = now;
            if (now - shortAt > SorterSplit.AliveSeconds)
            {
                for (int i = 0; i < inlets.Length; i++) inlets[i].Score = 0;
                return long.MaxValue;
            }
            double lead = capacity / 8 / (double)HarvestInventory.CubicMetre;
            return lowest == double.MaxValue || inlets[me].Score <= lowest + lead / weight ? long.MaxValue : 0;
        }

        /// <summary>The inlet delivered a volume; one held back by its own limit per minute does not make the others wait.</summary>
        public void Note(int line, long moved, bool limited, float now)
        {
            int me = IndexOf(line);
            inlets[me].Score += moved / (double)HarvestInventory.CubicMetre / Math.Max(1, inlets[me].Weight);
            double lowest = limited ? Lowest(me, now) : double.MaxValue;
            if (lowest < double.MaxValue) inlets[me].Score = Math.Max(inlets[me].Score, lowest);
        }
    }
}
