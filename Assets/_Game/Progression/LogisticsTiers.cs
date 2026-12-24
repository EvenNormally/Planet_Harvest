using PlanetHarvest.Mining;

namespace PlanetHarvest.Progression
{
    /// <summary>
    /// Logistics tiers per act (ENTSCHEIDUNGEN.md #124, B-02): with every finished act a port takes more beam chains
    /// (<see cref="LinesPerPort"/>). Since the orbital cannon (#364) the tier no longer sizes any container: the
    /// containers of a stage are as large as what the stage asks. <see cref="Factor"/> and <see cref="Capacity"/> are the
    /// figures of the former elevator, kept for the tier table. Pure rule: the tier follows from the completed
    /// contracts, so saves and the guest need no extra field.
    /// </summary>
    public static class LogisticsTiers
    {
        /// <summary>(completed stages needed, container factor): one tier per act, see <see cref="StageGate.ActStarts"/>.</summary>
        private static readonly (int after, int factor)[] Steps =
        {
            (StageGate.ActStarts[0], 1), (StageGate.ActStarts[1], 4), (StageGate.ActStarts[2], 10), (StageGate.ActStarts[3], 25),
            (StageGate.ActStarts[4], 100), (StageGate.ActStarts[5], 250)
        };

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

        /// <summary>Container capacity of a material at a campaign stage under the former elevator (no longer used by the freight rules).</summary>
        public static long Capacity(MaterialSpec spec, int completed) => spec.ContainerCapacity * Factor(completed);
    }
}
