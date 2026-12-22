using PlanetHarvest.Mining;

namespace PlanetHarvest.Progression
{
    /// <summary>
    /// Logistics tiers per act (ENTSCHEIDUNGEN.md #124, B-02): with every finished act the elevator's containers, and so
    /// the cabin load per trip, grow by a factor. The cabin still makes one 6-s round trip per container; a stone container
    /// carries 12 / 48 / 120 / 300 / 1200 / 3000 m³ (about 120 … 30 000 m³ per minute). Pure rule: the tier follows from
    /// the completed contracts, so saves and the guest need no extra field.
    /// </summary>
    public static class LogisticsTiers
    {
        /// <summary>(completed contracts needed, container factor): act 1 from the start, act 2 after 4 contracts, …</summary>
        private static readonly (int after, int factor)[] Steps = { (0, 1), (4, 4), (6, 10), (9, 25), (12, 100), (15, 250) };

        public static int Count => Steps.Length;

        /// <summary>Tier 0 … <see cref="Count"/> - 1 after <paramref name="completed"/> contracts.</summary>
        public static int Tier(int completed)
        {
            int tier = 0;
            for (int i = 1; i < Steps.Length; i++) if (completed >= Steps[i].after) tier = i;
            return tier;
        }

        public static int Factor(int completed) => Steps[Tier(completed)].factor;

        /// <summary>Chains a port of the lift takes per tier (E3 of the logistics plan, ENTSCHEIDUNGEN.md #307).</summary>
        private static readonly int[] PortLines = { 1, 1, 2, 2, 3, 4 };

        /// <summary>How many chains may end at one port after <paramref name="completed"/> contracts: 1 / 1 / 2 / 2 / 3 / 4.</summary>
        public static int LinesPerPort(int completed) => PortLines[Tier(completed)];

        /// <summary>Contracts needed for the next tier, or -1 at the top tier.</summary>
        public static int NextAfter(int completed)
        {
            int tier = Tier(completed);
            return tier + 1 < Steps.Length ? Steps[tier + 1].after : -1;
        }

        /// <summary>Container (and cabin) capacity of a material at a campaign stage.</summary>
        public static long Capacity(MaterialSpec spec, int completed) => spec.ContainerCapacity * Factor(completed);
    }
}
