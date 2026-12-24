using System;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;

namespace PlanetHarvest.Buildings
{
    /// <summary>What a sorter outlet hands out (<see cref="SorterRules"/>). Values are save data: append only.</summary>
    public enum SorterMode
    {
        /// <summary>The outlet hands out nothing.</summary>
        Off = 0,
        /// <summary>Only the materials of its mask.</summary>
        Filter = 1,
        /// <summary>A share of every material no filter outlet claims, by weight (two outlets of weight 1 = 50/50).</summary>
        Share = 2,
        /// <summary>Everything that neither a filter nor a share outlet takes.</summary>
        Rest = 3,
        /// <summary>Like a share, but served in order: the lower its number (the weight), the earlier; the next one gets what is left (#299).</summary>
        Priority = 4,
        /// <summary>Like a share, but whichever target has more room gets the next load (#299).</summary>
        Space = 5,
        /// <summary>Only what the outlets a material belongs to do not take (#299).</summary>
        Overflow = 6
    }

    /// <summary>What the whole sorter does. Values are save data: append only.</summary>
    public enum SorterDevice
    {
        /// <summary>Not chosen on the device (older saves): the modes of its outlets say it, see <see cref="SorterRules.Splits"/>.</summary>
        FromOutlets = 0,
        /// <summary>The player chooses which materials leave through which outlet.</summary>
        Sort = 1,
        /// <summary>Everything is divided among the outlets in a ratio.</summary>
        Split = 2
    }

    /// <summary>
    /// Sorter (ENTSCHEIDUNGEN.md #238, #299, pure): one chain comes in, three outlets A/B/C are beam sources that chains link to
    /// like any store. The player switches the device between two modes: <b>sort</b> (each outlet names its materials, one may
    /// take the rest) and <b>split</b> (every material is divided in the ratio of the parts of the outlets; a part of 0 hands out
    /// nothing). The rules of both are kept, so switching back and forth loses nothing. In either mode an outlet has a limit
    /// per minute and what happens while it is blocked: skip it (the others go on) or wait for it.
    /// Underneath, each outlet has a mode (<see cref="SorterMode"/>), a material mask (filter) and a weight (share, or place in
    /// the order). The window sets only filter and rest; the other modes are rules of older saves and keep working. A device
    /// that splits reads as share outlets (<see cref="Mode"/>).
    /// A material goes to the filter outlets naming it; if none does, to the share, priority and space outlets; if there are
    /// none, to the rest outlets; an overflow outlet takes what those do not. Among several outlets of one material the
    /// hand-out follows <see cref="SorterSplit"/>. The inlet takes only materials some outlet hands out, each up to
    /// <see cref="BufferCubicMetres"/> of waiting room.
    /// The configuration is saved as <see cref="ConfigLength"/> numbers: mode, mask, weight per outlet (all there was before
    /// version 28), then limit and waiting per outlet, then "contract first" (<see cref="OutletLength"/> numbers), then the mode
    /// of the device and the part of each outlet. Shorter ones of older saves mean 0 for the rest and work as before.
    /// </summary>
    public static class SorterRules
    {
        public const int Outlets = 3, Fields = 3, OldLength = Outlets * Fields;
        private const int RateField = OldLength, WaitField = RateField + Outlets, ContractField = WaitField + Outlets;
        /// <summary>Length before the device had a mode of its own.</summary>
        public const int OutletLength = ContractField + 1;
        private const int DeviceField = OutletLength, PartField = DeviceField + 1;
        public const int ConfigLength = PartField + Outlets;
        public const int MaxWeight = 9;
        /// <summary>Largest part of an outlet; the slider sets parts that add up to it (percent) in steps of <see cref="PartStep"/>.</summary>
        public const int Whole = 100, PartStep = 5;
        /// <summary>Waiting room per material (m³) and the whole buffer of a sorter (every material at once).</summary>
        public const int BufferCubicMetres = 200, StorageCubicMetres = BufferCubicMetres * (HarvestInventory.MaterialSlots - 1);
        private const long BufferVolume = BufferCubicMetres * HarvestInventory.CubicMetre;
        /// <summary>An overflow outlet also hands out what waits above this, however busy the other outlets are (cm³).</summary>
        public const long SpillVolume = BufferVolume / 10 * 9;
        /// <summary>Bits of every material a mask may name.</summary>
        public static readonly int ValidMask = ((1 << HarvestInventory.MaterialSlots) - 1) & ~1;

        private static readonly int[] standard = Default();

        /// <summary>A new sorter: everything to outlet A.</summary>
        public static int[] Default() => Lift(new[] { (int)SorterMode.Rest, 0, 1, (int)SorterMode.Off, 0, 1, (int)SorterMode.Off, 0, 1 });

        /// <summary>The configuration to use (read only): a valid saved one, else the default (older saves, null).</summary>
        public static int[] OrDefault(int[] config) => Valid(config) ? config : standard;

        /// <summary>A copy in the current length.</summary>
        public static int[] Lift(int[] config)
        {
            var lifted = new int[ConfigLength];
            Array.Copy(config, lifted, Math.Min(config.Length, ConfigLength));
            return lifted;
        }

        /// <summary>A length some version of the game saved.</summary>
        public static bool KnownLength(int length) => length == ConfigLength || length == OutletLength || length == OldLength;

        public static bool Valid(int[] config)
        {
            if (config == null || !KnownLength(config.Length)) return false;
            for (int o = 0; o < Outlets; o++)
            {
                int mode = config[o * Fields], mask = config[o * Fields + 1], weight = config[o * Fields + 2];
                if (mode < (int)SorterMode.Off || mode > (int)SorterMode.Overflow) return false;
                if ((mask & ~ValidMask) != 0 || weight < 1 || weight > MaxWeight) return false;
                if (config.Length == OldLength) continue;
                if (config[RateField + o] < 0 || config[RateField + o] > StorageRules.MaxRate) return false;
                if (config[WaitField + o] < 0 || config[WaitField + o] > 1) return false;
            }
            if (config.Length == OldLength) return true;
            if (config[ContractField] < 0 || config[ContractField] > 1) return false;
            if (config.Length == OutletLength) return true;
            if (config[DeviceField] < (int)SorterDevice.FromOutlets || config[DeviceField] > (int)SorterDevice.Split) return false;
            for (int o = 0; o < Outlets; o++) if (config[PartField + o] < 0 || config[PartField + o] > Whole) return false;
            // A device that splits hands out through at least one outlet.
            return config[DeviceField] != (int)SorterDevice.Split || Sum(config) > 0;
        }

        private static int Sum(int[] config) => config[PartField] + config[PartField + 1] + config[PartField + 2];

        private static int Extra(int[] config, int field) => (config = OrDefault(config)).Length > field ? config[field] : 0;

        /// <summary>What the outlet does now: its own mode, on a device set to split a share (or off with a part of 0).</summary>
        public static SorterMode Mode(int[] config, int outlet) => ModeOf(OrDefault(config), outlet);

        /// <param name="config">Checked already.</param>
        private static SorterMode ModeOf(int[] config, int outlet) => !SetToSplit(config) ? (SorterMode)config[outlet * Fields]
            : config[PartField + outlet] > 0 ? SorterMode.Share : SorterMode.Off;

        private static bool SetToSplit(int[] config) => config.Length > DeviceField && config[DeviceField] == (int)SorterDevice.Split;
        public static int Mask(int[] config, int outlet) => OrDefault(config)[outlet * Fields + 1];
        /// <summary>Weight of a share outlet, place in the order of a priority outlet (1 = first).</summary>
        public static int Weight(int[] config, int outlet) => OrDefault(config)[outlet * Fields + 2];
        /// <summary>Most the outlet hands out (m³ per minute, 0 = no limit).</summary>
        public static int Rate(int[] config, int outlet) => Extra(config, RateField + outlet);
        /// <summary>While this outlet is blocked the others wait for it instead of skipping it.</summary>
        public static bool Waits(int[] config, int outlet) => Extra(config, WaitField + outlet) != 0;
        /// <summary>Material the current contract still needs leaves before everything else.</summary>
        public static bool ContractFirst(int[] config) => Extra(config, ContractField) != 0;

        // ------------------------------------------------------------------ the mode of the device

        /// <summary>
        /// The device splits (else it sorts). Rules of older saves name no mode: they split when every outlet that is on has a
        /// share, everything else counts as sorting.
        /// </summary>
        public static bool Splits(int[] config)
        {
            config = OrDefault(config);
            if (config.Length > DeviceField && config[DeviceField] != (int)SorterDevice.FromOutlets) return SetToSplit(config);
            return OnlyShares(config);
        }

        private static bool OnlyShares(int[] config)
        {
            bool share = false;
            for (int o = 0; o < Outlets; o++)
            {
                var mode = (SorterMode)config[o * Fields];
                if (mode == SorterMode.Share) share = true;
                else if (mode != SorterMode.Off) return false;
            }
            return share;
        }

        /// <summary>Part of an outlet in the ratio (any scale, only the ratio counts); 0 = it has no share.</summary>
        public static int Part(int[] config, int outlet)
        {
            config = OrDefault(config);
            return SetToSplit(config) ? config[PartField + outlet] : (SorterMode)config[outlet * Fields] == SorterMode.Share ? config[outlet * Fields + 2] : 0;
        }

        /// <summary>
        /// Share of an outlet in whole percent for display. The outlets always add up to 100: what rounding down leaves goes to
        /// the largest remainders (1 : 1 : 1 reads 34, 33, 33).
        /// </summary>
        public static int Percent(int[] config, int outlet)
        {
            int part = Part(config, outlet), sum = 0;
            for (int o = 0; o < Outlets; o++) sum += Part(config, o);
            if (part == 0) return 0;
            int rest = part * Whole % sum, left = Whole, before = 0;
            for (int o = 0; o < Outlets; o++)
            {
                int other = Part(config, o) * Whole;
                left -= other / sum;
                if (other % sum > rest || (other % sum == rest && o < outlet)) before++;
            }
            return part * Whole / sum + (before < left ? 1 : 0);
        }

        /// <summary>
        /// How many average shares an outlet gets: 1 for every outlet of an even split, 1.4 and 0.6 at 70 : 30. 1 for an outlet
        /// without a share.
        /// </summary>
        public static double ShareWeight(int[] config, int outlet)
        {
            int part = Part(config, outlet), sum = 0, sharing = 0;
            if (part == 0) return 1;
            for (int o = 0; o < Outlets; o++)
            {
                int other = Part(config, o);
                sum += other;
                if (other > 0) sharing++;
            }
            return part * sharing / (double)sum;
        }

        /// <summary>A copy that splits in this ratio; null when a part is out of range or all are 0.</summary>
        public static int[] WithSplit(int[] config, int a, int b, int c)
        {
            var next = Lift(OrDefault(config));
            next[DeviceField] = (int)SorterDevice.Split;
            next[PartField] = a;
            next[PartField + 1] = b;
            next[PartField + 2] = c;
            return Valid(next) ? next : null;
        }

        /// <summary>
        /// A copy that splits or sorts; null when the device does that already. The rules of the other mode stay stored: the
        /// ratio comes back as it was (the first time half and half on A and B), and so do the materials. Rules that knew only
        /// shares start sorting like a new sorter, everything through A.
        /// </summary>
        public static int[] WithDevice(int[] config, bool split)
        {
            config = OrDefault(config);
            if (Splits(config) == split) return null;
            var next = Lift(config);
            if (split) return Sum(next) > 0 ? WithSplit(next, next[PartField], next[PartField + 1], next[PartField + 2]) : WithSplit(next, Whole / 2, Whole / 2, 0);
            for (int o = 0; o < Outlets; o++) next[PartField + o] = Part(config, o);
            next[DeviceField] = (int)SorterDevice.Sort;
            if (OnlyShares(next))
                for (int o = 0; o < Outlets; o++) SetRule(next, o, o == 0 ? SorterMode.Rest : SorterMode.Off, 0);
            return next;
        }

        private static void SetRule(int[] config, int outlet, SorterMode mode, int mask)
        {
            config[outlet * Fields] = (int)mode;
            config[outlet * Fields + 1] = mask;
        }

        /// <summary>
        /// Sorting: a click on a material of an outlet. It joins or leaves the materials the outlet names; an outlet without
        /// named materials (off, a mode of older saves) starts with this one. On the rest outlet the click fetches the material
        /// back from the outlets that name it. Null = nothing to change.
        /// </summary>
        public static int[] WithMaterial(int[] config, int outlet, MaterialId material)
        {
            int bit = Bit(material);
            config = OrDefault(config);
            if ((uint)outlet >= Outlets || bit == 0 || Splits(config)) return null;
            var next = Lift(config);
            next[DeviceField] = (int)SorterDevice.Sort;
            var mode = (SorterMode)next[outlet * Fields];
            if (mode != SorterMode.Rest)
            {
                SetRule(next, outlet, SorterMode.Filter, mode == SorterMode.Filter ? next[outlet * Fields + 1] ^ bit : bit);
                return next;
            }
            bool named = false;
            for (int o = 0; o < Outlets; o++)
            {
                if ((SorterMode)next[o * Fields] != SorterMode.Filter || (next[o * Fields + 1] & bit) == 0) continue;
                next[o * Fields + 1] &= ~bit;
                named = true;
            }
            return named ? next : null;
        }

        /// <summary>
        /// Sorting: makes an outlet the one for the rest, or takes that away again. There is one at most: the outlet that had the
        /// rest goes back to the materials it named, and older modes that take unnamed material too name nothing.
        /// </summary>
        public static int[] WithRest(int[] config, int outlet)
        {
            config = OrDefault(config);
            if ((uint)outlet >= Outlets || Splits(config)) return null;
            var next = Lift(config);
            next[DeviceField] = (int)SorterDevice.Sort;
            bool had = (SorterMode)next[outlet * Fields] == SorterMode.Rest;
            for (int o = 0; o < Outlets; o++)
            {
                var mode = (SorterMode)next[o * Fields];
                if (mode == SorterMode.Rest) next[o * Fields] = (int)SorterMode.Filter;
                else if (o != outlet && (mode == SorterMode.Share || mode == SorterMode.Priority || mode == SorterMode.Space)) SetRule(next, o, SorterMode.Filter, 0);
            }
            if (!had) next[outlet * Fields] = (int)SorterMode.Rest;
            return next;
        }

        // ------------------------------------------------------------------ single fields

        private static int[] With(int[] config, int field, int value)
        {
            var next = Lift(OrDefault(config));
            next[field] = value;
            return Valid(next) ? next : null;
        }

        public static int[] WithRate(int[] config, int outlet, int rate) => With(config, RateField + outlet, rate);
        public static int[] WithWaits(int[] config, int outlet, bool waits) => With(config, WaitField + outlet, waits ? 1 : 0);
        public static int[] WithContractFirst(int[] config, bool first) => With(config, ContractField, first ? 1 : 0);

        public static int Bit(MaterialId material) => material > MaterialId.None && (int)material < HarvestInventory.MaterialSlots ? 1 << (int)material : 0;

        /// <summary>
        /// A copy with one outlet changed; null when the values are out of range. The modes of the outlets then say what the
        /// device does (<see cref="SorterDevice.FromOutlets"/>).
        /// </summary>
        public static int[] With(int[] config, int outlet, SorterMode mode, int mask, int weight)
        {
            if (outlet < 0 || outlet >= Outlets) return null;
            var next = Lift(OrDefault(config));
            next[outlet * Fields] = (int)mode;
            next[outlet * Fields + 1] = mask;
            next[outlet * Fields + 2] = weight;
            next[DeviceField] = (int)SorterDevice.FromOutlets;
            return Valid(next) ? next : null;
        }

        /// <summary>
        /// Outlets (bit per outlet) a material goes to: the filter outlets naming it; else the share, priority and space
        /// outlets; else the rest outlets; else the overflow outlets; 0 = none (the inlet refuses the material).
        /// </summary>
        public static int Candidates(int[] config, MaterialId material)
        {
            config = OrDefault(config);
            int bit = Bit(material);
            if (bit == 0) return 0;
            int filter = 0, share = 0, rest = 0, overflow = 0;
            for (int o = 0; o < Outlets; o++)
            {
                switch (ModeOf(config, o))
                {
                    case SorterMode.Filter: if ((config[o * Fields + 1] & bit) != 0) filter |= 1 << o; break;
                    case SorterMode.Share:
                    case SorterMode.Priority:
                    case SorterMode.Space: share |= 1 << o; break;
                    case SorterMode.Rest: rest |= 1 << o; break;
                    case SorterMode.Overflow: overflow |= 1 << o; break;
                }
            }
            return filter != 0 ? filter : share != 0 ? share : rest != 0 ? rest : overflow;
        }

        /// <summary>The overflow outlets (bit per outlet).</summary>
        public static int OverflowMask(int[] config)
        {
            int mask = 0;
            for (int o = 0; o < Outlets; o++) if (Mode(config, o) == SorterMode.Overflow) mask |= 1 << o;
            return mask;
        }

        /// <summary>The outlet may ever hand out the material: as its candidate or as an overflow.</summary>
        public static bool Serves(int[] config, int outlet, MaterialId material) => (uint)outlet < Outlets &&
            ((Candidates(config, material) | (Candidates(config, material) != 0 ? OverflowMask(config) : 0)) & (1 << outlet)) != 0;

        /// <summary><paramref name="outlet"/> is the only outlet the material goes to: there is nothing to share.</summary>
        public static bool Alone(int[] config, int outlet, MaterialId material) =>
            (uint)outlet < Outlets && Candidates(config, material) == 1 << outlet;

        /// <summary><see cref="Stuck"/>: the material waits inside and no outlet names it at all.</summary>
        public const int NoOutlet = Outlets;

        /// <summary>
        /// First waiting material that only outlets without a chain (<paramref name="linkedMask"/>) would hand out, and the
        /// first of those outlets; -1 when everything can leave. <see cref="NoOutlet"/> when a material waits that no outlet
        /// names: it came in under other rules (the device was splitting, or the rule was changed) and stays until one does.
        /// </summary>
        public static int Stuck(int[] config, HarvestInventory buffer, int linkedMask, out MaterialId material)
        {
            material = MaterialId.None;
            if (buffer == null) return -1;
            var unnamed = MaterialId.None;
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
            {
                if (buffer.AmountOf((MaterialId)m) < HarvestInventory.CubicMetre) continue;
                int candidates = Candidates(config, (MaterialId)m);
                if (candidates == 0)
                {
                    if (unnamed == MaterialId.None) unnamed = (MaterialId)m;
                    continue;
                }
                if (((candidates | OverflowMask(config)) & linkedMask) != 0) continue;
                material = (MaterialId)m;
                for (int o = 0; o < Outlets; o++) if ((candidates & (1 << o)) != 0) return o;
            }
            material = unnamed;
            return unnamed == MaterialId.None ? -1 : NoOutlet;
        }

        /// <summary>The sorter takes a program material that some outlet hands out.</summary>
        public static bool Takes(FreightProgram program, int[] config, MaterialId material) =>
            program != null && HarvestInventory.IsResource(material) && program.Contains(material) && Candidates(config, material) != 0;

        /// <summary>Waiting room left for a material (cm³).</summary>
        public static long Room(HarvestInventory buffer, MaterialId material) =>
            buffer == null ? 0 : Math.Max(0, BufferVolume - buffer.AmountOf(material));

        /// <summary>Beam intake into the waiting room (partly when full). Returns the moved volume.</summary>
        public static long Accept(HarvestInventory buffer, FreightProgram program, int[] config, HarvestInventory source,
            MaterialId material, long volume)
        {
            if (buffer == null || source == null || volume <= 0 || !Takes(program, config, material)) return 0;
            long room = Room(buffer, material);
            return room > 0 ? source.TransferTo(buffer, material, Math.Min(volume, room)) : 0;
        }
    }

    /// <summary>
    /// Runtime state of a sorter's outlets (not saved): every outlet counts what it handed out of a material divided by its
    /// weight (its part of the ratio, 1 = an average share, <see cref="SorterRules.ShareWeight"/>), so equal counts mean the
    /// ratio holds. A share outlet may hand out a material while it is not ahead of another live outlet of that material by more than
    /// <see cref="Slack"/>. An outlet whose chain did not ask for a material within <see cref="AliveSeconds"/> (no link, out
    /// of reach, full) does not hold the others back unless the player told them to wait for it. One that comes back starts
    /// level with the others instead of taking everything until it has caught up. Priority outlets hold back all others of
    /// their material while they go short; a space outlet waits while the target of another one has more room; an overflow
    /// outlet starts once nobody else asked for a material for <see cref="AliveSeconds"/> or the waiting room is nearly full.
    /// </summary>
    public sealed class SorterSplit
    {
        public const float AliveSeconds = 1.5f;
        /// <summary>How far (m³ per weight unit) one outlet may run ahead of another.</summary>
        public const double Slack = 2;
        /// <summary>Least an outlet that shares a material hands out in one go (cm³), so the split stays fine.</summary>
        public const long Step = 2 * HarvestInventory.CubicMetre;

        /// <summary>
        /// Most an outlet may hand out in one go (cm³): an eighth of the chain's hopper, at least <see cref="Step"/>. Fast
        /// tiers have big hoppers; without this the split would limit them to a fraction of their throughput. An outlet
        /// that shares with nobody has no limit, one with less than an average share (<paramref name="weight"/> below 1) takes
        /// smaller steps.
        /// </summary>
        public static long StepFor(long hopperCapacity, bool alone, double weight = 1) =>
            alone ? long.MaxValue : Math.Max(Step, (long)(hopperCapacity / 8 * Math.Min(1, weight)));

        /// <summary>Per material: a mixed chain is divided material by material, not only in its total.</summary>
        private readonly double[,] score = new double[SorterRules.Outlets, HarvestInventory.MaterialSlots];
        private readonly float[,] asked = new float[SorterRules.Outlets, HarvestInventory.MaterialSlots], shortAt = new float[SorterRules.Outlets, HarvestInventory.MaterialSlots];
        private readonly long[,] room = new long[SorterRules.Outlets, HarvestInventory.MaterialSlots], wanted = new long[SorterRules.Outlets, HarvestInventory.MaterialSlots];
        private readonly float[,] roomAt = new float[SorterRules.Outlets, HarvestInventory.MaterialSlots], heldAt = new float[SorterRules.Outlets, HarvestInventory.MaterialSlots];
        private readonly float[] arrived = new float[HarvestInventory.MaterialSlots];
        private readonly bool[] spilling = new bool[HarvestInventory.MaterialSlots];

        public SorterSplit()
        {
            for (int o = 0; o < SorterRules.Outlets; o++)
                for (int m = 0; m < HarvestInventory.MaterialSlots; m++) asked[o, m] = shortAt[o, m] = roomAt[o, m] = heldAt[o, m] = float.NegativeInfinity;
        }

        public double Score(int outlet, MaterialId material) => score[outlet, (int)material];

        /// <summary>Outlet that handed out last (-1 = none yet; host only, the sorter head turns to it).</summary>
        public int LastOutlet { get; private set; } = -1;

        private bool Alive(int outlet, int material, float now) => now - asked[outlet, material] <= AliveSeconds;

        /// <summary>A chain of the outlet asked for the material a moment ago.</summary>
        public bool Asked(int outlet, MaterialId material, float now) => Alive(outlet, (int)material, now);

        /// <summary>A material arrives in an empty waiting room: the outlets it belongs to get their chance before the overflow.</summary>
        public void Arrived(MaterialId material, float now) => arrived[(int)material] = now;

        /// <summary>A chain of <paramref name="outlet"/> asks for a material at time <paramref name="now"/> (s).</summary>
        public void Ask(int outlet, MaterialId material, float now)
        {
            int m = (int)material;
            if ((uint)outlet >= SorterRules.Outlets || (uint)m >= HarvestInventory.MaterialSlots) return;
            if (!Alive(outlet, m, now)) Level(outlet, m, now);
            asked[outlet, m] = now;
        }

        /// <summary>Level with the lowest live outlet of the material (never backwards).</summary>
        private void Level(int outlet, int m, float now)
        {
            double lowest = double.MaxValue;
            for (int o = 0; o < SorterRules.Outlets; o++)
                if (o != outlet && Alive(o, m, now)) lowest = Math.Min(lowest, score[o, m]);
            if (lowest < double.MaxValue) score[outlet, m] = Math.Max(score[outlet, m], lowest);
        }

        /// <summary>The outlet's target had this much room for the material when its chain asked.</summary>
        public void SetRoom(int outlet, MaterialId material, long volume, float now)
        {
            room[outlet, (int)material] = volume;
            roomAt[outlet, (int)material] = now;
        }

        /// <summary>The outlet asks but may not take now (its limit per minute, contract material first): its room does not count.</summary>
        public void HoldBack(int outlet, MaterialId material, float now) => heldAt[outlet, (int)material] = now;

        /// <summary>
        /// The outlet wanted a volume and got some of it. What a priority outlet asked for last stays reserved for it while it
        /// asks: an outlet after it gets only what waits beyond that, whichever is served first within a step.
        /// </summary>
        public void Served(int outlet, MaterialId material, long volume, long moved, float now)
        {
            wanted[outlet, (int)material] = volume;
            shortAt[outlet, (int)material] = moved < volume ? now : float.NegativeInfinity;
        }

        /// <summary>
        /// What the priority outlets before <paramref name="outlet"/> keep for themselves of a material (cm³); long.MaxValue while
        /// one the player wants to wait for is blocked.
        /// </summary>
        public long Reserved(int[] config, int outlet, MaterialId material, float now)
        {
            int candidates = SorterRules.Candidates(config, material), m = (int)material;
            if ((candidates & (1 << outlet)) == 0) return 0;
            var mode = SorterRules.Mode(config, outlet);
            int place = SorterRules.Weight(config, outlet);
            long reserved = 0;
            for (int o = 0; o < SorterRules.Outlets; o++)
            {
                if (o == outlet || (candidates & (1 << o)) == 0 || SorterRules.Mode(config, o) != SorterMode.Priority) continue;
                int ahead = SorterRules.Weight(config, o);
                if (mode == SorterMode.Priority && (ahead > place || (ahead == place && o > outlet))) continue;
                if (!Alive(o, m, now))
                {
                    if (SorterRules.Waits(config, o)) return long.MaxValue;
                    continue;
                }
                reserved += now - shortAt[o, m] <= AliveSeconds ? long.MaxValue / 4 : wanted[o, m];
            }
            return reserved;
        }

        /// <summary>
        /// Whether <paramref name="outlet"/> may hand out <paramref name="material"/> now. <paramref name="waiting"/> is what
        /// waits of it; <paramref name="rooms"/> also compares the room at the targets (once it is known for this outlet).
        /// </summary>
        public bool MayHandOut(int[] config, int outlet, MaterialId material, float now, long waiting = 0, bool rooms = false)
        {
            if ((uint)outlet >= SorterRules.Outlets) return false;
            int candidates = SorterRules.Candidates(config, material), m = (int)material, bit = 1 << outlet;
            if ((candidates & bit) == 0) return candidates != 0 && SorterRules.Mode(config, outlet) == SorterMode.Overflow && Spills(config, candidates, m, now, waiting);
            var mode = SorterRules.Mode(config, outlet);
            for (int o = 0; o < SorterRules.Outlets; o++)
            {
                if (o == outlet || (candidates & (1 << o)) == 0) continue;
                bool alive = Alive(o, m, now);
                // A blocked outlet the player wants to wait for counts as if it were asking all the time.
                bool counts = alive || SorterRules.Waits(config, o);
                if (!counts) continue;
                var other = SorterRules.Mode(config, o);
                if (other == SorterMode.Priority) continue;
                else if (mode == SorterMode.Space && other == SorterMode.Space)
                {
                    if (!alive) return false;
                    if (!rooms || now - heldAt[o, m] <= AliveSeconds) continue;
                    // One whose room is not known yet gets the first load, or it would never be asked for it.
                    if (now - roomAt[o, m] > AliveSeconds || (room[o, m] > room[outlet, m] && room[o, m] - room[outlet, m] > Step)) return false;
                }
                else if (mode == other && score[outlet, m] > score[o, m] + Slack) return false;
            }
            return waiting > Reserved(config, outlet, material, now);
        }

        private bool Spills(int[] config, int candidates, int m, float now, long waiting)
        {
            bool taken = false;
            for (int o = 0; o < SorterRules.Outlets; o++)
            {
                if ((candidates & (1 << o)) == 0) continue;
                if (Alive(o, m, now)) taken = true;
                else if (SorterRules.Waits(config, o)) return false;
            }
            if (taken)
            {
                spilling[m] = false;
                return waiting > SorterRules.SpillVolume;
            }
            if (!spilling[m] && now - arrived[m] <= AliveSeconds) return false;
            return spilling[m] = true;
        }

        /// <summary>The outlet handed something out (the sorter head turns to it).</summary>
        public void Handed(int outlet) => LastOutlet = outlet;

        /// <summary>
        /// Counts a hand-out of <paramref name="moved"/> cm³ by an outlet of weight <paramref name="weight"/>. An outlet that
        /// reached its own limit per minute (<paramref name="limited"/>) does not make the others wait.
        /// </summary>
        public void Note(int outlet, long moved, double weight, MaterialId material, float now, bool limited = false)
        {
            int m = (int)material;
            if ((uint)outlet >= SorterRules.Outlets || (uint)m >= HarvestInventory.MaterialSlots) return;
            if (moved > 0)
            {
                LastOutlet = outlet;
                score[outlet, m] += moved / (double)HarvestInventory.CubicMetre / (weight > 0 ? weight : 1);
            }
            if (limited) Level(outlet, m, now);
            // Keep the numbers small: only differences matter.
            double lowest = Math.Min(score[0, m], Math.Min(score[1, m], score[2, m]));
            if (lowest > 1e6) for (int o = 0; o < SorterRules.Outlets; o++) score[o, m] -= lowest;
        }
    }
}

namespace PlanetHarvest.Buildings
{
    /// <summary>
    /// Rules a guest has asked the host for and not heard back about yet (pure). Every request carries the whole
    /// configuration, built from the guest's copy of the state; that copy is a moment old. Without this the second of two
    /// quick clicks would be built on the old state and take the first one back at the host.
    /// </summary>
    public sealed class AskedRules
    {
        /// <summary>After this long without the host's state changing to it, the request counts as refused (s).</summary>
        public const float AnswerSeconds = 2.5f;
        private int[] asked;
        private int device;
        private float at;

        /// <summary>The guest sends <paramref name="config"/> for a device at time <paramref name="now"/> (s).</summary>
        public void Ask(int id, int[] config, float now)
        {
            asked = config;
            device = id;
            at = now;
        }

        /// <summary>
        /// The rules to show and to change next: what was asked for while the answer is open, else what is
        /// <paramref name="known"/> from the host.
        /// </summary>
        public int[] Over(int id, int[] known, float now)
        {
            if (asked == null) return known;
            if (device == id && now - at <= AnswerSeconds && !Same(asked, known)) return asked;
            asked = null;
            return known;
        }

        /// <summary>The host refused the request: the device shows what is known again.</summary>
        public void Forget() => asked = null;

        private static bool Same(int[] a, int[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return a == b;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }
    }

    /// <summary>Sorter rules as network text "mode,mask,weight,…" (guest → host); pure, invariant culture.</summary>
    public static class SorterConfigText
    {
        public static string Format(int[] config)
        {
            if (config == null) return string.Empty;
            var parts = new string[config.Length];
            for (int i = 0; i < config.Length; i++) parts[i] = config[i].ToString(System.Globalization.CultureInfo.InvariantCulture);
            return string.Join(",", parts);
        }

        /// <summary>The rules, or null when the text is no valid configuration.</summary>
        public static int[] Parse(string text)
        {
            if (string.IsNullOrEmpty(text) || text.Length > 128) return null;
            var parts = text.Split(',');
            if (!SorterRules.KnownLength(parts.Length)) return null;
            var config = new int[parts.Length];
            for (int i = 0; i < parts.Length; i++)
                if (!int.TryParse(parts[i], System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out config[i]))
                    return null;
            return SorterRules.Valid(config) ? config : null;
        }
    }
}
