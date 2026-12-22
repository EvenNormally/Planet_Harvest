using System;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;

namespace PlanetHarvest.Buildings
{
    /// <summary>What an outlet of a store hands out (saved as a number).</summary>
    public enum OutletMode
    {
        /// <summary>Everything above the minimum stock.</summary>
        Normal = 0,
        /// <summary>Only what is above the maximum stock, or what would fill the store to the brim.</summary>
        Overflow = 1,
        Off = 2
    }

    /// <summary>
    /// Rules of a store: buffer store, material silo and industrial store (pure, plan LOGISTIKNETZ §9.5, ENTSCHEIDUNGEN.md
    /// #297). Per material: allowed or not, minimum stock (chains leave it alone, a player may take it) and maximum stock.
    /// Per outlet: mode, priority, limit per minute, fill level from which it hands out. Per inlet: on/off, priority, limit
    /// per minute; inlets are named by the id of their chain, which never changes. A silo keeps exactly one material, chosen
    /// by the player. Without saved rules a store takes and hands out everything, as before version 28.
    /// <para>With an overflow outlet the store takes a little more than its maximum (<see cref="Margin"/>) and passes exactly
    /// that on, so the maximum itself stays in the store.</para>
    /// </summary>
    public static class StorageRules
    {
        private const int Materials = HarvestInventory.MaterialSlots - 1;
        /// <summary>Ports a rule set names on each side.</summary>
        public const int MaxPorts = 4;
        private const int FormatNumber = 1;
        private const int OnlyField = 1, BlockedField = 2, MinField = 3, MaxField = MinField + Materials, OutletField = MaxField + Materials,
            OutletFields = 4, InletField = OutletField + MaxPorts * OutletFields, InletFields = 4;
        public const int ConfigLength = InletField + MaxPorts * InletFields;
        /// <summary>Largest amounts a rule may name (m³, m³ per minute).</summary>
        public const int MaxStock = 160000, MaxRate = 20000;
        public const int LowestPriority = 4;
        /// <summary>Most an overflow store takes above its maximum (m³); small stores a tenth of their size.</summary>
        private const int MarginCubicMetres = 80;

        /// <summary>Values the window steps through for stocks and for limits per minute (0 = none).</summary>
        public static readonly int[] StockSteps =
        {
            0, 50, 100, 150, 200, 300, 400, 500, 750, 1000, 1500, 2000, 3000, 4000, 5000, 7500, 10000, 15000, 20000, 30000, 40000, 60000,
            80000, 100000, 130000, 160000
        };
        public static readonly int[] RateSteps = { 0, 30, 60, 120, 240, 480, 960, 1920, 3000, 4800, 9600 };
        public static readonly int[] FillSteps = { 0, 25, 50, 75, 90 };

        public static bool IsStore(BuildingKind kind) => kind == BuildingKind.Buffer || kind == BuildingKind.Silo || kind == BuildingKind.GreatStore;

        /// <summary>Chains that may deliver into a store of a level.</summary>
        public static int Inputs(BuildingKind kind, int level) => kind == BuildingKind.GreatStore ? 4 : kind == BuildingKind.Silo ? 2
            : kind == BuildingKind.Buffer ? Math.Max(1, Math.Min(level + 1, 3)) : 0;

        /// <summary>Outlets a store of a level has (chain sources A, B, …).</summary>
        public static int Outputs(BuildingKind kind, int level) => kind == BuildingKind.GreatStore ? 4
            : kind == BuildingKind.Silo || kind == BuildingKind.Buffer ? level > 0 ? 2 : 1 : 0;

        // ------------------------------------------------------------------ the rules as numbers

        /// <summary>Everything allowed, no stocks, all ports on.</summary>
        public static int[] Default()
        {
            var config = new int[ConfigLength];
            config[0] = FormatNumber;
            for (int o = 0; o < MaxPorts; o++) config[OutletField + o * OutletFields + 1] = 1;
            for (int i = 0; i < MaxPorts; i++) config[InletField + i * InletFields + 2] = 1;
            return config;
        }

        private static readonly int[] standard = Default();

        /// <summary>The rules to use (read only); the default for missing or foreign ones.</summary>
        public static int[] OrDefault(int[] config) => config != null && config.Length == ConfigLength ? config : standard;

        public static bool Valid(BuildingKind kind, int[] config)
        {
            if (!IsStore(kind) || config == null || config.Length != ConfigLength || config[0] != FormatNumber) return false;
            int only = config[OnlyField];
            if (only != 0 && (kind != BuildingKind.Silo || !Solid((MaterialId)only))) return false;
            if ((config[BlockedField] & ~SorterRules.ValidMask) != 0) return false;
            for (int m = 1; m <= Materials; m++)
            {
                int min = Min(config, (MaterialId)m), max = Max(config, (MaterialId)m);
                if (min < 0 || min > MaxStock || max < 0 || max > MaxStock || (max > 0 && min > max)) return false;
            }
            for (int o = 0; o < MaxPorts; o++)
            {
                int at = OutletField + o * OutletFields;
                if (config[at] < 0 || config[at] > (int)OutletMode.Off || !ValidPort(config[at + 1], config[at + 2])) return false;
                if (config[at + 3] < 0 || config[at + 3] > 100) return false;
            }
            for (int i = 0; i < MaxPorts; i++)
            {
                int at = InletField + i * InletFields;
                if (config[at] < 0 || config[at + 1] < 0 || config[at + 1] > 1 || !ValidPort(config[at + 2], config[at + 3])) return false;
                for (int j = 0; j < i; j++) if (config[at] != 0 && config[InletField + j * InletFields] == config[at]) return false;
            }
            return true;
        }

        private static bool ValidPort(int priority, int rate) => priority >= 1 && priority <= LowestPriority && rate >= 0 && rate <= MaxRate;

        private static bool Solid(MaterialId material) => HarvestInventory.IsResource(material) && material != MaterialId.Water;

        /// <summary>Material a silo keeps (None = not chosen yet, and for every other store).</summary>
        public static MaterialId Only(int[] config) => (MaterialId)OrDefault(config)[OnlyField];
        public static bool Allowed(int[] config, MaterialId material) => (OrDefault(config)[BlockedField] & SorterRules.Bit(material)) == 0;
        /// <summary>Minimum and maximum stock in m³ (maximum 0 = none).</summary>
        public static int Min(int[] config, MaterialId material) => OrDefault(config)[MinField + (int)material - 1];
        public static int Max(int[] config, MaterialId material) => OrDefault(config)[MaxField + (int)material - 1];
        public static OutletMode Mode(int[] config, int outlet) => (OutletMode)OrDefault(config)[OutletField + outlet * OutletFields];
        public static int OutletPriority(int[] config, int outlet) => OrDefault(config)[OutletField + outlet * OutletFields + 1];
        public static int OutletRate(int[] config, int outlet) => OrDefault(config)[OutletField + outlet * OutletFields + 2];
        public static int OutletFill(int[] config, int outlet) => OrDefault(config)[OutletField + outlet * OutletFields + 3];

        private static int InletAt(int[] config, int line)
        {
            for (int i = 0; line > 0 && i < MaxPorts; i++) if (config[InletField + i * InletFields] == line) return InletField + i * InletFields;
            return -1;
        }

        public static bool InletOn(int[] config, int line) => InletAt(config = OrDefault(config), line) is int at && (at < 0 || config[at + 1] == 0);
        public static int InletPriority(int[] config, int line) => InletAt(config = OrDefault(config), line) is int at && at >= 0 ? config[at + 2] : 1;
        public static int InletRate(int[] config, int line) => InletAt(config = OrDefault(config), line) is int at && at >= 0 ? config[at + 3] : 0;

        // ------------------------------------------------------------------ changed copies (the ledger checks them)

        private static int[] With(int[] config, int field, int value)
        {
            var copy = (int[])OrDefault(config).Clone();
            copy[field] = value;
            return copy;
        }

        public static int[] WithOnly(int[] config, MaterialId material) => With(config, OnlyField, (int)material);

        public static int[] WithAllowed(int[] config, MaterialId material, bool allowed)
        {
            int mask = OrDefault(config)[BlockedField];
            return With(config, BlockedField, allowed ? mask & ~SorterRules.Bit(material) : mask | SorterRules.Bit(material));
        }

        /// <summary>New stocks of a material; the one changed last pushes the other along so that minimum ≤ maximum.</summary>
        public static int[] WithMin(int[] config, MaterialId material, int min)
        {
            var copy = With(config, MinField + (int)material - 1, min);
            int max = Max(copy, material);
            if (max > 0 && max < min) copy[MaxField + (int)material - 1] = min;
            return copy;
        }

        public static int[] WithMax(int[] config, MaterialId material, int max)
        {
            var copy = With(config, MaxField + (int)material - 1, max);
            if (max > 0 && Min(copy, material) > max) copy[MinField + (int)material - 1] = max;
            return copy;
        }

        public static int[] WithOutlet(int[] config, int outlet, OutletMode mode, int priority, int rate, int fill)
        {
            var copy = With(config, OutletField + outlet * OutletFields, (int)mode);
            copy[OutletField + outlet * OutletFields + 1] = priority;
            copy[OutletField + outlet * OutletFields + 2] = rate;
            copy[OutletField + outlet * OutletFields + 3] = fill;
            return copy;
        }

        /// <summary>
        /// Rules of the inlet of chain <paramref name="line"/>. <paramref name="arriving"/> names the chains that deliver now:
        /// rules of chains that are gone make room.
        /// </summary>
        public static int[] WithInlet(int[] config, int line, bool on, int priority, int rate, System.Collections.Generic.IReadOnlyList<int> arriving)
        {
            var copy = (int[])OrDefault(config).Clone();
            for (int i = 0; arriving != null && i < MaxPorts; i++)
            {
                int known = copy[InletField + i * InletFields];
                bool alive = known == line;
                for (int a = 0; a < arriving.Count; a++) alive |= arriving[a] == known;
                if (known != 0 && !alive) Put(copy, InletField + i * InletFields, 0, true, 1, 0);
            }
            int at = InletAt(copy, line);
            for (int i = 0; at < 0 && i < MaxPorts; i++) if (copy[InletField + i * InletFields] == 0) at = InletField + i * InletFields;
            if (at >= 0) Put(copy, at, line, on, priority, rate);
            return copy;
        }

        private static void Put(int[] config, int at, int line, bool on, int priority, int rate)
        {
            config[at] = line;
            config[at + 1] = on ? 0 : 1;
            config[at + 2] = priority;
            config[at + 3] = rate;
        }

        /// <summary>The next value of a ladder above (+1) or below (−1) a value.</summary>
        public static int StepOf(int[] steps, int value, int direction)
        {
            if (direction > 0)
            {
                for (int i = 0; i < steps.Length; i++) if (steps[i] > value) return steps[i];
                return steps[steps.Length - 1];
            }
            for (int i = steps.Length - 1; i >= 0; i--) if (steps[i] < value) return steps[i];
            return steps[0];
        }

        // ------------------------------------------------------------------ material

        /// <summary>Whether the store takes a material at all. A silo takes nothing before its material is chosen or while another one is left.</summary>
        public static bool Takes(Building store, FreightProgram program, MaterialId material)
        {
            if (!BufferRules.Takes(program, material) || material == MaterialId.Water || !Allowed(store.Config, material)) return false;
            if (store.Kind != BuildingKind.Silo) return true;
            return Only(store.Config) == material && store.Content.Amount == store.Content.AmountOf(material);
        }

        private static bool Overflows(int[] config, BuildingKind kind, int level)
        {
            int outlets = Outputs(kind, level);
            for (int o = 0; o < outlets; o++) if (Mode(config, o) == OutletMode.Overflow) return true;
            return false;
        }

        /// <summary>What an overflow store takes above its maximum, and keeps free below its capacity (cm³).</summary>
        public static long Margin(long capacity) => Math.Min(MarginCubicMetres * HarvestInventory.CubicMetre, capacity / 10);

        /// <summary>
        /// Volume of a material the store wants to take (cm³); long.MaxValue without a maximum: a store that is full stops
        /// every material alike, so there is nothing to hold back.
        /// </summary>
        public static long Room(Building store, MaterialId material)
        {
            int max = Max(store.Config, material);
            if (max <= 0) return long.MaxValue;
            long limit = max * HarvestInventory.CubicMetre;
            if (Overflows(store.Config, store.Kind, store.Level)) limit += Margin(store.Content.Capacity);
            return Math.Max(0, limit - store.Content.AmountOf(material));
        }

        /// <summary>
        /// What outlet <paramref name="outlet"/> may hand out of a material right now (cm³), before priorities and limits per
        /// minute: the stock above the minimum, for an overflow outlet only what is above the maximum or the free rest.
        /// </summary>
        public static long Offers(Building store, int outlet, MaterialId material)
        {
            if (outlet < 0 || outlet >= Outputs(store.Kind, store.Level)) return 0;
            var mode = Mode(store.Config, outlet);
            if (mode == OutletMode.Off) return 0;
            var content = store.Content;
            long amount = content.AmountOf(material), offer = amount - Min(store.Config, material) * HarvestInventory.CubicMetre;
            if (offer <= 0) return 0;
            int fill = OutletFill(store.Config, outlet);
            if (fill > 0 && content.Amount < content.Capacity / 100 * fill) return 0;
            if (mode == OutletMode.Normal) return offer;
            int max = Max(store.Config, material);
            long above = max > 0 ? amount - max * HarvestInventory.CubicMetre : 0;
            return Math.Max(0, Math.Min(offer, Math.Max(above, content.Amount - (content.Capacity - Margin(content.Capacity)))));
        }

        /// <summary>Beam intake of the chain <paramref name="line"/>; returns the moved volume.</summary>
        public static long Accept(Building store, FreightProgram program, int line, HarvestInventory source, MaterialId material, long volume, float now)
        {
            if (source == null || volume <= 0 || !InletOn(store.Config, line) || !Takes(store, program, material)) return 0;
            int priority = InletPriority(store.Config, line), rate = InletRate(store.Config, line);
            var flow = store.Inflow;
            if (flow.Yields(line, priority, material, now)) return 0;
            long wanted = Math.Min(volume, flow.Allowance(line, rate, now));
            long moved = wanted > 0 ? source.TransferTo(store.Content, material, Math.Min(wanted, Room(store, material))) : 0;
            flow.Note(line, priority, material, wanted, moved, now);
            return moved;
        }

        /// <summary>Whether the outlet has something for a chain that asks for a material; a hungry outlet makes lower ones wait.</summary>
        public static bool Holds(Building store, int outlet, MaterialId material, float now)
        {
            if (outlet < 0 || outlet >= Outputs(store.Kind, store.Level) || Mode(store.Config, outlet) == OutletMode.Off) return false;
            int priority = OutletPriority(store.Config, outlet);
            if (Offers(store, outlet, material) <= 0)
            {
                // Only a normal outlet waits for new material; an overflow outlet has nothing to claim.
                if (Mode(store.Config, outlet) == OutletMode.Normal) store.Outflow.Note(outlet + 1, priority, material, 1, 0, now);
                return false;
            }
            return !store.Outflow.Yields(outlet + 1, priority, material, now) &&
                   store.Outflow.Allowance(outlet + 1, OutletRate(store.Config, outlet), now) > 0;
        }

        /// <summary>Hands up to <paramref name="limit"/> of a material into a chain hopper; returns the moved volume.</summary>
        public static long Supply(Building store, int outlet, HarvestInventory hopper, MaterialId material, long limit, float now)
        {
            if (hopper == null || limit <= 0 || !Holds(store, outlet, material, now)) return 0;
            long wanted = Math.Min(Math.Min(limit, hopper.FreeFor(material)), store.Outflow.Allowance(outlet + 1, OutletRate(store.Config, outlet), now));
            long moved = wanted > 0 ? store.Content.TransferTo(hopper, material, Math.Min(wanted, Offers(store, outlet, material))) : 0;
            store.Outflow.Note(outlet + 1, OutletPriority(store.Config, outlet), material, wanted, moved, now);
            return moved;
        }

        /// <summary>Backpack unloading: every material the store takes, up to its maximum. Returns the moved volume.</summary>
        public static long Feed(Building store, FreightProgram program, HarvestInventory pack)
        {
            long moved = 0;
            for (int m = 1; pack != null && m < HarvestInventory.MaterialSlots; m++)
                if (pack.AmountOf((MaterialId)m) > 0 && Takes(store, program, (MaterialId)m))
                    moved += pack.TransferTo(store.Content, (MaterialId)m, Room(store, (MaterialId)m));
            return moved;
        }
    }

    /// <summary>
    /// Runtime state of the ports on one side of a building (not saved): the volume a port with a limit per minute may still
    /// move, and which ports got less than they wanted. A port of lower priority waits while a more important one went short
    /// of the same material within <see cref="ShortSeconds"/>. Ports are named by any positive number. No allocation after
    /// the first use of a port.
    /// </summary>
    public sealed class PortFlow
    {
        /// <summary>How long a port that went short holds back the less important ones.</summary>
        public const float ShortSeconds = 1.5f;
        /// <summary>A limited port may save up the volume of this many seconds.</summary>
        private const float BurstSeconds = 2;

        private struct Port
        {
            public int Id, Priority;
            public double Tokens;
            public float FilledAt;
        }

        /// <summary>Whole seconds the measured rate looks back.</summary>
        public const int MeterSeconds = 10;

        private readonly Port[] ports;
        private readonly float[] shortAt;
        // Meter: one volume per port and second, with the second it belongs to.
        private readonly long[] volumes;
        private readonly int[] seconds;

        public PortFlow(int capacity)
        {
            ports = new Port[capacity];
            shortAt = new float[capacity * HarvestInventory.MaterialSlots];
            volumes = new long[capacity * (MeterSeconds + 1)];
            seconds = new int[capacity * (MeterSeconds + 1)];
        }

        /// <summary>Counts a volume that went through the port.</summary>
        public void Count(int id, long moved, float now)
        {
            if (moved <= 0) return;
            int second = (int)now + 1, slot = IndexOf(id, now) * (MeterSeconds + 1) + second % (MeterSeconds + 1);
            if (seconds[slot] != second) { seconds[slot] = second; volumes[slot] = 0; }
            volumes[slot] += moved;
        }

        /// <summary>Measured volume of the port over the last ten whole seconds (m³ per minute).</summary>
        public float Rate(int id, float now)
        {
            for (int i = 0; i < ports.Length; i++) if (ports[i].Id == id && id != 0) return RateAt(i, now);
            return 0;
        }

        /// <summary>Measured volume of all ports together.</summary>
        public float TotalRate(float now)
        {
            float sum = 0;
            for (int i = 0; i < ports.Length; i++) if (ports[i].Id != 0) sum += RateAt(i, now);
            return sum;
        }

        private float RateAt(int port, float now)
        {
            long sum = 0;
            int second = (int)now + 1;
            for (int i = 0; i <= MeterSeconds; i++)
            {
                int slot = port * (MeterSeconds + 1) + i, age = second - seconds[slot];
                if (age >= 1 && age <= MeterSeconds) sum += volumes[slot];
            }
            return (float)(sum / (double)HarvestInventory.CubicMetre * (60.0 / MeterSeconds));
        }

        private int IndexOf(int id, float now)
        {
            int free = -1, oldest = 0;
            for (int i = 0; i < ports.Length; i++)
            {
                if (ports[i].Id == id) return i;
                if (free < 0 && ports[i].Id == 0) free = i;
                if (ports[i].FilledAt < ports[oldest].FilledAt) oldest = i;
            }
            int at = free >= 0 ? free : oldest;
            ports[at] = new Port { Id = id, FilledAt = now, Tokens = -1, Priority = 1 };
            for (int m = 0; m < HarvestInventory.MaterialSlots; m++) shortAt[at * HarvestInventory.MaterialSlots + m] = float.NegativeInfinity;
            for (int i = 0; i <= MeterSeconds; i++) seconds[at * (MeterSeconds + 1) + i] = 0;
            Array.Clear(volumes, at * (MeterSeconds + 1), MeterSeconds + 1);
            return at;
        }

        /// <summary>Volume the port may move now (long.MaxValue without a limit).</summary>
        public long Allowance(int id, int cubicMetresPerMinute, float now)
        {
            if (cubicMetresPerMinute <= 0) return long.MaxValue;
            ref var port = ref ports[IndexOf(id, now)];
            double perSecond = cubicMetresPerMinute / 60.0 * HarvestInventory.CubicMetre;
            double most = Math.Max(HarvestInventory.CubicMetre, perSecond * BurstSeconds);
            port.Tokens = port.Tokens < 0 ? most : Math.Min(most, port.Tokens + perSecond * Math.Max(0, now - port.FilledAt));
            port.FilledAt = now;
            return (long)port.Tokens;
        }

        /// <summary>A more important port went short of this material a moment ago.</summary>
        public bool Yields(int id, int priority, MaterialId material, float now)
        {
            for (int i = 0; i < ports.Length; i++)
                if (ports[i].Id != 0 && ports[i].Id != id && ports[i].Priority < priority &&
                    now - shortAt[i * HarvestInventory.MaterialSlots + (int)material] <= ShortSeconds) return true;
            return false;
        }

        /// <summary>The port wanted a volume (within its limit) and moved some of it.</summary>
        public void Note(int id, int priority, MaterialId material, long wanted, long moved, float now)
        {
            int at = IndexOf(id, now);
            ports[at].Priority = priority;
            Count(id, moved, now);
            if (ports[at].Tokens > 0) ports[at].Tokens = Math.Max(0, ports[at].Tokens - moved);
            if (wanted > 0) shortAt[at * HarvestInventory.MaterialSlots + (int)material] = moved < wanted ? now : float.NegativeInfinity;
        }
    }

    /// <summary>Settings of a building as text for the network ("1,0,…"); the ledger checks them for the building's kind.</summary>
    public static class BuildingConfigText
    {
        public const int MaxLength = 768, MaxNumbers = 128;

        public static string Format(int[] config) => SorterConfigText.Format(config);

        /// <summary>The numbers, or null when the text holds anything else.</summary>
        public static int[] Parse(string text)
        {
            if (string.IsNullOrEmpty(text) || text.Length > MaxLength) return null;
            var parts = text.Split(',');
            if (parts.Length > MaxNumbers) return null;
            var config = new int[parts.Length];
            for (int i = 0; i < parts.Length; i++)
                if (!int.TryParse(parts[i], System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out config[i]))
                    return null;
            return config;
        }
    }
}
