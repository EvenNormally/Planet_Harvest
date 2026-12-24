using System;
using System.Collections.Generic;
using System.IO;
using PlanetHarvest.Buildings;
using PlanetHarvest.Logistics;

namespace PlanetHarvest.Progression
{
    /// <summary>
    /// Bought licences of one upgrade line in a save or network state. The line is named by its text id, so the order of
    /// <see cref="BuildingCatalog.UpgradeLines"/> may change; licences are bought in order, so the highest stage says all.
    /// </summary>
    [Serializable]
    public sealed class LicenseSnapshot
    {
        public string line;
        /// <summary>Highest licensed stage (1 = the first upgrade).</summary>
        public int level;
    }

    /// <summary>
    /// Licences for the stages of buildings and machines, bought once aboard the station: stage k (k ≥ 1) of any device of
    /// a line needs the licence (line, k) besides the stage gate of the catalogue. The price per device on the ground stays
    /// as it is. Stages of one line are licensed in order. The tractor beam is the line <see cref="BeamLine"/>, but its state
    /// stays with <see cref="BeamNetwork.License"/> (<see cref="BeamLicence"/> reads it): it is never kept or saved here.
    /// Shared by the crew. Pure.
    /// </summary>
    public sealed class UpgradeLicenses
    {
        public const string BeamLine = BuildCardFacts.BeamLine;
        /// <summary>A licence costs this many times what the stage costs at one device.</summary>
        public const int PriceFactor = 4;
        /// <summary>Reason shown on the ground while the licence is missing (localization key, no argument).</summary>
        public const string NeededKey = "license.needed";

        /// <summary>Highest licensed stage per line; a line without a licence has no entry.</summary>
        private readonly Dictionary<string, int> levels = new Dictionary<string, int>(StringComparer.Ordinal);
        private LicenseSnapshot[] captured;

        /// <summary>Changes with every licence.</summary>
        public int Revision { get; private set; }
        /// <summary>Reads the licensed beam tier (0 = Mk I) from the beam network; null = Mk I.</summary>
        public Func<int> BeamLicence { get; set; }

        // ------------------------------------------------------------------ catalogue

        public static bool IsLine(string line)
        {
            if (string.IsNullOrEmpty(line)) return false;
            var lines = BuildingCatalog.UpgradeLines;
            for (int i = 0; i < lines.Count; i++) if (string.Equals(lines[i], line, StringComparison.Ordinal)) return true;
            return false;
        }

        /// <summary>Highest stage of a line that can be licensed; 0 for an unknown line.</summary>
        public static int Highest(string line)
        {
            if (!IsLine(line)) return 0;
            if (line == BeamLine) return BeamTiers.Highest;
            return BuildingCatalog.TryGet(line, out var entry) ? entry.Tiers - 1 : 0;
        }

        /// <summary>One-time price of the licence (line, level); 0 outside the range.</summary>
        public static int LicensePrice(string line, int level)
        {
            if (level < 1 || level > Highest(line)) return 0;
            if (line == BeamLine) return BeamTiers.LicensePrice(level);
            return BuildingCatalog.TryGet(line, out var entry) ? entry.Price(level) * PriceFactor : 0;
        }

        /// <summary>Completed stages of the cannon a licence asks for: the gate of the stage itself.</summary>
        public static int LicenseContracts(string line, int level)
        {
            if (level < 1 || level > Highest(line)) return 0;
            if (line == BeamLine) return BeamTiers.LicenseContracts(level);
            return BuildingCatalog.TryGet(line, out var entry) ? entry.UnlockContracts(level) : 0;
        }

        // ------------------------------------------------------------------ state

        /// <summary>Highest licensed stage of a line (0 = none; beam: 0 = Mk I).</summary>
        public int Level(string line)
        {
            if (line == BeamLine) return BeamLicence != null ? BeamTiers.Clamp(BeamLicence()) : 0;
            return line != null && levels.TryGetValue(line, out int level) ? level : 0;
        }

        /// <summary>Stage 0 is the device itself and needs none; a line without licences is always covered.</summary>
        public bool Covers(string line, int level) => level < 1 || !IsLine(line) || Level(line) >= level;

        /// <summary>
        /// Why the next licence of a line cannot be bought (localization key; <paramref name="argument"/> fills it), or
        /// null. Keys: "place.invalid", "building.maxLevel", "bank.lockedAfter" (gate), "place.credits" (price).
        /// </summary>
        public string Problem(string line, int completedContracts, long credits, out object argument)
        {
            argument = null;
            if (!IsLine(line)) return "place.invalid";
            int next = Level(line) + 1;
            if (next > Highest(line)) return "building.maxLevel";
            int contracts = LicenseContracts(line, next), price = LicensePrice(line, next);
            if (completedContracts < contracts) { argument = contracts; return "bank.lockedAfter"; }
            if (credits < price) { argument = price; return "place.credits"; }
            return null;
        }

        /// <summary>
        /// Buys the next licence of a building line (host and solo); the price is booked exactly once. The beam line is
        /// bought from its network (<see cref="BeamNetwork.TryBuyLicense"/>) and refused here.
        /// </summary>
        public bool TryBuy(string line, EarthFreight wallet, out string problem, out object argument)
        {
            if (wallet == null) throw new ArgumentNullException(nameof(wallet));
            argument = null;
            if (line == BeamLine) { problem = "place.invalid"; return false; }
            problem = Problem(line, wallet.CompletedContracts, wallet.Credits, out argument);
            if (problem != null) return false;
            int next = Level(line) + 1, price = LicensePrice(line, next);
            if (!wallet.Spend(price)) { problem = "place.credits"; argument = price; return false; }
            Set(line, next);
            return true;
        }

        /// <summary>
        /// Grants every building licence whose gate is open at <paramref name="completedContracts"/> without a price
        /// (developer mode, test world, measuring scenarios). The beam line stays as it is.
        /// </summary>
        public void GrantAll(int completedContracts = int.MaxValue)
        {
            var lines = BuildingCatalog.UpgradeLines;
            for (int i = 0; i < lines.Count; i++)
            {
                if (lines[i] == BeamLine) continue;
                int level = Level(lines[i]);
                while (level < Highest(lines[i]) && LicenseContracts(lines[i], level + 1) <= completedContracts) level++;
                if (level > Level(lines[i])) Set(lines[i], level);
            }
        }

        private void Set(string line, int level)
        {
            levels[line] = level;
            captured = null;
            Revision++;
        }

        // ------------------------------------------------------------------ save and network

        /// <summary>
        /// Licences in the order of the catalogue, never null. The array is kept until a licence changes; callers only read it.
        /// </summary>
        public LicenseSnapshot[] Capture()
        {
            if (captured != null) return captured;
            var list = new List<LicenseSnapshot>(levels.Count);
            var lines = BuildingCatalog.UpgradeLines;
            for (int i = 0; i < lines.Count; i++)
                if (levels.TryGetValue(lines[i], out int level)) list.Add(new LicenseSnapshot { line = lines[i], level = level });
            return captured = list.ToArray();
        }

        /// <summary>Takes over a validated state (null = none). The same state again changes nothing.</summary>
        public void Restore(LicenseSnapshot[] state)
        {
            int count = state?.Length ?? 0;
            bool same = count == levels.Count;
            for (int i = 0; same && i < count; i++) same = levels.TryGetValue(state[i].line, out int level) && level == state[i].level;
            if (same) return;
            levels.Clear();
            for (int i = 0; i < count; i++) levels[state[i].line] = state[i].level;
            captured = null;
            Revision++;
        }

        /// <summary>Throws <see cref="InvalidDataException"/> for unknown or repeated lines, the beam line and stages out of range.</summary>
        public static void Validate(LicenseSnapshot[] state)
        {
            if (state == null) return;
            for (int i = 0; i < state.Length; i++)
            {
                var entry = state[i];
                if (entry == null || entry.line == BeamLine || !IsLine(entry.line) || entry.level < 1 || entry.level > Highest(entry.line))
                    throw new InvalidDataException("Ungültige Ausbaulizenz.");
                for (int k = 0; k < i; k++)
                    if (state[k].line == entry.line) throw new InvalidDataException("Doppelte Ausbaulizenz.");
            }
        }

        /// <summary>
        /// Licences of a save from before they existed (version 33): every stage a standing building of the line has reached
        /// counts as bought, with all stages below. No credits move; the beam licence is saved with its network.
        /// </summary>
        public static LicenseSnapshot[] FromStanding(BuildingSnapshot[] standing)
        {
            var result = new List<LicenseSnapshot>();
            var lines = BuildingCatalog.UpgradeLines;
            for (int i = 0; standing != null && i < lines.Count; i++)
            {
                if (lines[i] == BeamLine || !BuildingCatalog.TryGet(lines[i], out var entry)) continue;
                int highest = 0;
                foreach (var building in standing)
                    if (building != null && building.kind == (int)entry.Kind) highest = Math.Max(highest, building.level);
                highest = Math.Min(highest, Highest(lines[i]));
                if (highest > 0) result.Add(new LicenseSnapshot { line = lines[i], level = highest });
            }
            return result.ToArray();
        }
    }
}
