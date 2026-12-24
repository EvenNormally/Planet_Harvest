using System;
using PlanetHarvest.Progression;
using Gate = PlanetHarvest.Progression.StageGate;

namespace PlanetHarvest.Logistics
{
    /// <summary>
    /// Tractor-beam tiers Mk I-IV (index 0-3) as a pure table (plan section 6.1; Mk IV, the hover node, ENTSCHEIDUNGEN.md
    /// #197). The tier numbers are save and network data: append, never renumber. Every node of a chain (hopper, mast)
    /// has its own tier; it applies to what the node sends: the next segment, or for the last mast the hand-over to the
    /// target. Mk I is never read from the tables below: its range, port range, hopper size and prices come from
    /// <see cref="BeamSettings"/> (TractorBeam.asset), its step amount is <see cref="BeamChain.Lump"/>. Mk II and III are
    /// fixed here and never fall below Mk I. Mk IV nodes hover (<see cref="Hovers"/>): they never sink and are built up to
    /// <see cref="HoverMaxHeight"/> above the ground.
    /// </summary>
    public static class BeamTiers
    {
        public const int MkI = 0, MkII = 1, MkIII = 2, MkIV = 3;
        public const int Count = 4;
        /// <summary>Highest anchor of a hover node above the ground under it when it is built or moved (metres).</summary>
        public const float HoverMaxHeight = 12;
        public const int Highest = Count - 1;

        // Index 0 (Mk I) is a placeholder; Mk I values come from BeamSettings / BeamChain.Lump.
        // Mk IV (#197): 40 m³ per step = 4 800 m³/min, reach 20 m, hopper and prices × 4 of Mk III, licence after the Dry Sea stage.
        private static readonly int[] StepFactors = { 1, 4, 16, 40 };
        /// <summary>A water line carries this many times the volume of a solid line of the same tier (#244).</summary>
        public const int WaterFactor = 5;
        private static readonly float[] NodeRanges = { 0, 12, 16, 20 };
        private static readonly float[] PortRanges = { 0, 13, 16, 20 };
        private static readonly int[] HopperSizes = { 0, 24, 96, 384 };
        private static readonly int[] MastPrices = { 0, 160, 640, 2560 };
        private static readonly int[] HopperPrices = { 0, 120, 480, 1920 };
        private static readonly int[] LicensePrices = { 0, 600, 6000, 40000 };
        private static readonly int[] LicenseContractCounts = { 0, Gate.FirstEbb, Gate.GreatEbb, Gate.DrySea };
        private static readonly string[] Numerals = { "I", "II", "III", "IV" };

        public static bool IsValid(int tier) => tier >= 0 && tier <= Highest;

        /// <summary>True for hovering nodes (Mk IV): no ground support, they never sink.</summary>
        public static bool Hovers(int tier) => tier >= MkIV;

        /// <summary>
        /// Hover rule (#197): a hover node's anchor may lie at most <see cref="HoverMaxHeight"/> above the ground below it
        /// when it is built or moved (<paramref name="heightAboveGround"/> &lt; 0: no ground found below = too high).
        /// Returns the localization key of the problem or null.
        /// </summary>
        public static string HoverProblem(float heightAboveGround) =>
            heightAboveGround < 0 || heightAboveGround > HoverMaxHeight + .05f ? "place.hoverTooHigh" : null;
        public static int Clamp(int tier) => tier < 0 ? 0 : tier > Highest ? Highest : tier;

        /// <summary>Roman numeral of a tier ("I" … "IV") for "Mk {0}" texts; no allocation.</summary>
        public static string Numeral(int tier) => Numerals[Clamp(tier)];

        /// <summary>Volume a node sends per beam step (cm³): 1 / 4 / 16 / 40 m³.</summary>
        public static long StepVolume(int tier) => BeamChain.Lump * StepFactors[Clamp(tier)];

        /// <summary>The same for a water line: 5 / 20 / 80 / 200 m³.</summary>
        public static long StepVolume(int tier, bool water) => water ? StepVolume(tier) * WaterFactor : StepVolume(tier);

        /// <summary>Largest packet of solid material a slot can ever hold (cm³).</summary>
        public static long MaxStepVolume => StepVolume(Highest);

        /// <summary>Largest packet of one material a slot can ever hold (cm³).</summary>
        public static long MaxStepVolumeOf(Mining.MaterialId material) => StepVolume(Highest, material == Mining.MaterialId.Water);

        public static int StepCubicMetres(int tier) => StepFactors[Clamp(tier)];

        /// <summary>Throughput of a tier in m³ per minute (120 / 480 / 1 920 / 4 800 at 0.5 s per step).</summary>
        public static float CubicMetresPerMinute(int tier, float stepSeconds) =>
            stepSeconds > 0 ? StepFactors[Clamp(tier)] * 60f / stepSeconds : 0;

        /// <summary>The same for a water line (600 / 2 400 / 9 600 / 24 000 at 0.5 s per step).</summary>
        public static float CubicMetresPerMinute(int tier, float stepSeconds, bool water) =>
            CubicMetresPerMinute(tier, stepSeconds) * (water ? WaterFactor : 1);

        /// <summary>The lowest tier that carries a rate (m³ per minute); the highest one when none does.</summary>
        public static int TierFor(float rate, float stepSeconds, bool water)
        {
            for (int tier = 0; tier < Highest; tier++) if (CubicMetresPerMinute(tier, stepSeconds, water) >= rate) return tier;
            return Highest;
        }

        /// <summary>Hopper capacity of a tier (cm³); Mk I is <paramref name="mkOneVolume"/> (from the settings).</summary>
        public static long HopperVolume(int tier, long mkOneVolume)
        {
            tier = Clamp(tier);
            return tier == MkI ? mkOneVolume : Math.Max(mkOneVolume, HopperSizes[tier] * BeamChain.Lump);
        }

        public static int HopperCubicMetres(BeamSettings settings, int tier)
        {
            tier = Clamp(tier);
            return tier == MkI ? settings.HopperCubicMetres : Math.Max(settings.HopperCubicMetres, HopperSizes[tier]);
        }

        /// <summary>Reach of a node to the next node (3D foot distance, metres).</summary>
        public static float Range(BeamSettings settings, int tier)
        {
            tier = Clamp(tier);
            return tier == MkI ? settings.Range : Math.Max(settings.Range, NodeRanges[tier]);
        }

        /// <summary>Reach of the last mast's emitter to a port, sorter or buffer inlet (metres).</summary>
        public static float PortRange(BeamSettings settings, int tier)
        {
            tier = Clamp(tier);
            return tier == MkI ? settings.PortRange : Math.Max(settings.PortRange, PortRanges[tier]);
        }

        public static int MastPrice(BeamSettings settings, int tier)
        {
            tier = Clamp(tier);
            return tier == MkI ? settings.MastPrice : MastPrices[tier];
        }

        public static int HopperPrice(BeamSettings settings, int tier)
        {
            tier = Clamp(tier);
            return tier == MkI ? settings.HopperPrice : HopperPrices[tier];
        }

        /// <summary>Price of a node (hopper or mast) at a tier = credits invested in it (refund on removal).</summary>
        public static int NodePrice(BeamSettings settings, bool hopper, int tier) =>
            hopper ? HopperPrice(settings, tier) : MastPrice(settings, tier);

        /// <summary>Upgrade price of a standing node: the difference of the two tier prices.</summary>
        public static int UpgradePrice(BeamSettings settings, bool hopper, int from, int to) =>
            Math.Max(0, NodePrice(settings, hopper, to) - NodePrice(settings, hopper, from));

        /// <summary>One-time licence price of a tier (Mk I: none).</summary>
        public static int LicensePrice(int tier) => LicensePrices[Clamp(tier)];

        /// <summary>Completed contracts needed before a tier's licence can be bought (Mk I: none, the beam unlock applies).</summary>
        public static int LicenseContracts(int tier) => LicenseContractCounts[Clamp(tier)];

        /// <summary>
        /// Why the next licence cannot be bought (localization key; <paramref name="argument"/> fills it), or null.
        /// Keys: "beam.licenseMax", "bank.lockedAfter" (contracts), "place.credits" (price).
        /// </summary>
        public static string LicenseProblem(int owned, int completedContracts, long credits, out object argument)
        {
            argument = null;
            if (owned >= Highest) return "beam.licenseMax";
            int next = Clamp(owned + 1);
            if (completedContracts < LicenseContracts(next))
            {
                argument = LicenseContracts(next);
                return "bank.lockedAfter";
            }
            if (credits < LicensePrice(next))
            {
                argument = LicensePrice(next);
                return "place.credits";
            }
            return null;
        }

        /// <summary>
        /// Buys the next licence tier from <paramref name="wallet"/> (contracts and credits from the freight, like the
        /// beam unlock). On success <paramref name="owned"/> grows by one and the price is booked exactly once.
        /// </summary>
        public static bool TryBuyLicense(EarthFreight wallet, ref int owned, out string problem, out object argument)
        {
            if (wallet == null) throw new ArgumentNullException(nameof(wallet));
            owned = Clamp(owned);
            problem = LicenseProblem(owned, wallet.CompletedContracts, wallet.Credits, out argument);
            if (problem != null) return false;
            int price = LicensePrice(owned + 1);
            if (!wallet.Spend(price))
            {
                argument = price;
                problem = "place.credits";
                return false;
            }
            owned++;
            return true;
        }
    }
}
