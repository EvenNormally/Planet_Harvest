using PlanetHarvest.Mining;

namespace PlanetHarvest.Logistics
{
    /// <summary>What limits a tractor-beam chain right now (plan section 6.3).</summary>
    public enum BeamBottleneck
    {
        /// <summary>Nothing to judge (no segment yet).</summary>
        None,
        /// <summary>A node sends at its full tier amount every step: its segment (or hand-over) is the limit.</summary>
        Section,
        /// <summary>The target refused or took only part of the head packet (container full, wrong material).</summary>
        Target,
        /// <summary>A segment or the hand-over is out of range: packets there are frozen.</summary>
        Interrupted,
        /// <summary>Every piece has spare capacity: the chain gets less than it could carry.</summary>
        NoInflow,
        /// <summary>The chain has masts but no port or endpoint yet.</summary>
        NoTarget
    }

    /// <summary>
    /// Status of one chain for the HUD (plan section 6.3/8 S1/E1). Plain data, built without allocation by
    /// <see cref="BeamNetwork.Status"/>. Nodes are numbered as the player counts them (<see cref="BeamLine.MastNumber"/>):
    /// 0 = funnel or junction at the start, k = mast k. In a chain that starts at a mast its first node is number 1, so the
    /// hand-over is always number <see cref="Masts"/>. A node's piece is what it sends.
    /// </summary>
    public struct BeamLineStatus
    {
        /// <summary>Delivered volume, sliding over about ten seconds, in m³ per minute.</summary>
        public float CubicMetresPerMinute;
        public BeamBottleneck Bottleneck;
        /// <summary>Node whose piece limits the chain (-1 for <see cref="BeamBottleneck.None"/>).</summary>
        public int BottleneckNode;
        /// <summary>Tier of <see cref="BottleneckNode"/> (0 = Mk I), -1 when there is none.</summary>
        public int BottleneckTier;
        /// <summary>Volume waiting before the bottleneck (hopper included), cm³.</summary>
        public long Backlog;
        /// <summary>Sending node of the first broken piece, -1 when the chain is whole.</summary>
        public int BreakNode;
        /// <summary>Distance across the break and the reach the sending node has there (metres).</summary>
        public float BreakDistance, BreakRange;
        /// <summary>Port the chain feeds (0 = none) or endpoint id (0 = none).</summary>
        public int Port, Endpoint;
        /// <summary>Material of the port; None for endpoints (they take several materials) or no target.</summary>
        public MaterialId Material;
        public bool Connected;
        /// <summary>Masts of the chain, a first mast included (<see cref="BeamLine.Masts"/>).</summary>
        public int Masts;
    }
}
