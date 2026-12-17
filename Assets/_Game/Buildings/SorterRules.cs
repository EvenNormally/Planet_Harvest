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
        Rest = 3
    }

    /// <summary>
    /// Sorter (ENTSCHEIDUNGEN.md #238, pure): one chain comes in, three outlets A/B/C are beam sources that chains link to
    /// like any store. Each outlet has a mode (<see cref="SorterMode"/>), a material mask (filter) and a weight (share).
    /// A material goes to the filter outlets naming it; if none does, to the share outlets; if there are none, to the rest
    /// outlets. Among several outlets of one material the hand-out follows the weights (<see cref="SorterSplit"/>). The
    /// inlet takes only materials some outlet hands out, each up to <see cref="BufferCubicMetres"/> of waiting room.
    /// The configuration is saved as <see cref="ConfigLength"/> numbers: mode, mask, weight per outlet.
    /// </summary>
    public static class SorterRules
    {
        public const int Outlets = 3, Fields = 3, ConfigLength = Outlets * Fields;
        public const int MaxWeight = 9;
        /// <summary>Waiting room per material (m³) and the whole buffer of a sorter (every material at once).</summary>
        public const int BufferCubicMetres = 200, StorageCubicMetres = BufferCubicMetres * (HarvestInventory.MaterialSlots - 1);
        private const long BufferVolume = BufferCubicMetres * HarvestInventory.CubicMetre;
        /// <summary>Bits of every material a mask may name.</summary>
        public static readonly int ValidMask = ((1 << HarvestInventory.MaterialSlots) - 1) & ~1;

        /// <summary>A new sorter: everything to outlet A.</summary>
        public static int[] Default() => new[] { (int)SorterMode.Rest, 0, 1, (int)SorterMode.Off, 0, 1, (int)SorterMode.Off, 0, 1 };

        /// <summary>The configuration to use: a valid saved one, else the default (older saves, null).</summary>
        public static int[] OrDefault(int[] config) => Valid(config) ? config : Default();

        public static bool Valid(int[] config)
        {
            if (config == null || config.Length != ConfigLength) return false;
            for (int o = 0; o < Outlets; o++)
            {
                int mode = config[o * Fields], mask = config[o * Fields + 1], weight = config[o * Fields + 2];
                if (mode < (int)SorterMode.Off || mode > (int)SorterMode.Rest) return false;
                if ((mask & ~ValidMask) != 0 || weight < 1 || weight > MaxWeight) return false;
            }
            return true;
        }

        public static SorterMode Mode(int[] config, int outlet) => (SorterMode)OrDefault(config)[outlet * Fields];
        public static int Mask(int[] config, int outlet) => OrDefault(config)[outlet * Fields + 1];
        public static int Weight(int[] config, int outlet) => OrDefault(config)[outlet * Fields + 2];

        public static int Bit(MaterialId material) => material > MaterialId.None && (int)material < HarvestInventory.MaterialSlots ? 1 << (int)material : 0;

        /// <summary>A copy with one outlet changed; null when the values are out of range.</summary>
        public static int[] With(int[] config, int outlet, SorterMode mode, int mask, int weight)
        {
            if (outlet < 0 || outlet >= Outlets) return null;
            var next = (int[])OrDefault(config).Clone();
            next[outlet * Fields] = (int)mode;
            next[outlet * Fields + 1] = mask;
            next[outlet * Fields + 2] = weight;
            return Valid(next) ? next : null;
        }

        /// <summary>
        /// Outlets (bit per outlet) a material goes to: the filter outlets naming it; else the share outlets; else the rest
        /// outlets; 0 = none (the inlet refuses the material).
        /// </summary>
        public static int Candidates(int[] config, MaterialId material)
        {
            config = OrDefault(config);
            int bit = Bit(material);
            if (bit == 0) return 0;
            int filter = 0, share = 0, rest = 0;
            for (int o = 0; o < Outlets; o++)
            {
                switch ((SorterMode)config[o * Fields])
                {
                    case SorterMode.Filter: if ((config[o * Fields + 1] & bit) != 0) filter |= 1 << o; break;
                    case SorterMode.Share: share |= 1 << o; break;
                    case SorterMode.Rest: rest |= 1 << o; break;
                }
            }
            return filter != 0 ? filter : share != 0 ? share : rest;
        }

        /// <summary><paramref name="outlet"/> is the only outlet the material goes to: there is nothing to share.</summary>
        public static bool Alone(int[] config, int outlet, MaterialId material) =>
            (uint)outlet < Outlets && Candidates(config, material) == 1 << outlet;

        /// <summary>
        /// First waiting material that only outlets without a chain (<paramref name="linkedMask"/>) would hand out, and the
        /// first of those outlets; -1 when everything can leave.
        /// </summary>
        public static int Stuck(int[] config, HarvestInventory buffer, int linkedMask, out MaterialId material)
        {
            material = MaterialId.None;
            if (buffer == null) return -1;
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
            {
                if (buffer.AmountOf((MaterialId)m) < HarvestInventory.CubicMetre) continue;
                int candidates = Candidates(config, (MaterialId)m);
                if (candidates == 0 || (candidates & linkedMask) != 0) continue;
                material = (MaterialId)m;
                for (int o = 0; o < Outlets; o++) if ((candidates & (1 << o)) != 0) return o;
            }
            return -1;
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
    /// Runtime share of a sorter's outlets (not saved): every outlet counts what it handed out divided by its weight. An
    /// outlet may hand out a material while it is not ahead of another live outlet of that material by more than
    /// <see cref="Slack"/>. An outlet whose chain did not ask for a material within <see cref="AliveSeconds"/> (no link, out
    /// of reach, full) does not hold the others back, so a blocked outlet never stops the sorter. One that comes back starts
    /// level with the others instead of taking everything until it has caught up.
    /// </summary>
    public sealed class SorterSplit
    {
        public const float AliveSeconds = 1.5f;
        /// <summary>How far (m³ per weight unit) one outlet may run ahead of another.</summary>
        public const double Slack = 2;
        /// <summary>Least an outlet that shares a material hands out in one go (cm³), so the split stays fine.</summary>
        public const long Step = 2 * HarvestInventory.CubicMetre;

        /// <summary>
        /// Most an outlet hands out in one go (cm³). It grows with the hopper it fills (an eighth of it), so a sorter never
        /// slows down a Mk III or Mk IV chain; an outlet that shares with nobody has no limit.
        /// </summary>
        public static long StepFor(long hopperCapacity, bool alone) => alone ? long.MaxValue : Math.Max(Step, hopperCapacity / 8);

        private readonly double[] score = new double[SorterRules.Outlets];
        private readonly float[,] asked = new float[SorterRules.Outlets, HarvestInventory.MaterialSlots];

        public SorterSplit()
        {
            for (int o = 0; o < SorterRules.Outlets; o++)
                for (int m = 0; m < HarvestInventory.MaterialSlots; m++) asked[o, m] = float.NegativeInfinity;
        }

        public double Score(int outlet) => score[outlet];

        /// <summary>Outlet that handed out last (-1 = none yet; host only, the sorter head turns to it).</summary>
        public int LastOutlet { get; private set; } = -1;

        private bool Alive(int outlet, int material, float now) => now - asked[outlet, material] <= AliveSeconds;

        /// <summary>A chain of <paramref name="outlet"/> asks for a material at time <paramref name="now"/> (s).</summary>
        public void Ask(int outlet, MaterialId material, float now)
        {
            int m = (int)material;
            if ((uint)outlet >= SorterRules.Outlets || (uint)m >= HarvestInventory.MaterialSlots) return;
            if (!Alive(outlet, m, now))
            {
                // Coming back: level with the lowest live outlet of the material (never backwards).
                double lowest = double.MaxValue;
                for (int o = 0; o < SorterRules.Outlets; o++)
                    if (o != outlet && Alive(o, m, now)) lowest = Math.Min(lowest, score[o]);
                if (lowest < double.MaxValue) score[outlet] = Math.Max(score[outlet], lowest);
            }
            asked[outlet, m] = now;
        }

        /// <summary>Whether <paramref name="outlet"/> may hand out <paramref name="material"/> now (it must be a candidate).</summary>
        public bool MayHandOut(int[] config, int outlet, MaterialId material, float now)
        {
            int candidates = SorterRules.Candidates(config, material);
            if ((uint)outlet >= SorterRules.Outlets || (candidates & (1 << outlet)) == 0) return false;
            int m = (int)material;
            for (int o = 0; o < SorterRules.Outlets; o++)
            {
                if (o == outlet || (candidates & (1 << o)) == 0 || !Alive(o, m, now)) continue;
                if (score[outlet] > score[o] + Slack) return false;
            }
            return true;
        }

        /// <summary>Counts a hand-out of <paramref name="moved"/> cm³ by an outlet of weight <paramref name="weight"/>.</summary>
        public void Note(int outlet, long moved, int weight)
        {
            if ((uint)outlet >= SorterRules.Outlets || moved <= 0) return;
            LastOutlet = outlet;
            score[outlet] += moved / (double)HarvestInventory.CubicMetre / Math.Max(1, weight);
            // Keep the numbers small: only differences matter.
            double lowest = Math.Min(score[0], Math.Min(score[1], score[2]));
            if (lowest > 1e6) for (int o = 0; o < SorterRules.Outlets; o++) score[o] -= lowest;
        }
    }

    /// <summary>
    /// Merger (ENTSCHEIDUNGEN.md #238, pure): up to <see cref="MaxInputs"/> chains deliver into a small store, chains linked
    /// to its outlet draw from it like from a buffer store. Takes every program material; partly when full.
    /// </summary>
    public static class MergerRules
    {
        public const int MaxInputs = 4;
        /// <summary>Store size per level (m³).</summary>
        public static readonly int[] StorageCubicMetres = { 40, 160 };
    }
}

namespace PlanetHarvest.Buildings
{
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
            if (parts.Length != SorterRules.ConfigLength) return null;
            var config = new int[parts.Length];
            for (int i = 0; i < parts.Length; i++)
                if (!int.TryParse(parts[i], System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out config[i]))
                    return null;
            return SorterRules.Valid(config) ? config : null;
        }
    }
}
