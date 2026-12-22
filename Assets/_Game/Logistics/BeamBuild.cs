using System;

namespace PlanetHarvest.Logistics
{
    /// <summary>What a build click of the beam tool sets. The numbers are network format: append only.</summary>
    public enum BeamPart
    {
        /// <summary>The caller does not say (older callers): a funnel when no chain is open, else the next mast.</summary>
        Auto = 0,
        /// <summary>A funnel for loading by hand: always a chain of its own.</summary>
        Funnel = 1,
        /// <summary>A mast: extends the open chain, else (or with a source) starts a new one.</summary>
        Mast = 2
    }

    /// <summary>
    /// Rules of building tractor beams (pure, EditMode-tested), the same for host, guest and preview: what a click sets, which
    /// first node is a funnel, and how many chains a network takes. Nothing links by itself: a chain gets a source or a target
    /// only when the player names one.
    /// </summary>
    public static class BeamBuild
    {
        /// <summary>
        /// The first node of a chain is a funnel, unless the chain starts at a junction mast or at a mast of its own.
        /// Every other node is a mast.
        /// </summary>
        public static bool IsFunnel(int node, bool branch, bool mastStart) => node == 0 && !branch && !mastStart;

        /// <summary>What a click sets: the part the caller named, or for <see cref="BeamPart.Auto"/> what the open chain asks for.</summary>
        public static BeamPart Resolve(BeamPart part, bool chainOpen, bool hasSource) =>
            part == BeamPart.Funnel || part == BeamPart.Mast ? part : chainOpen || hasSource ? BeamPart.Mast : BeamPart.Funnel;

        /// <summary>The click starts a new chain: a funnel always, a mast without an open chain or when it draws from a source.</summary>
        public static bool StartsChain(BeamPart part, bool chainOpen, bool hasSource) =>
            Resolve(part, chainOpen, hasSource) == BeamPart.Funnel || !chainOpen || hasSource;

        /// <summary>Most chains with a target: one per port and endpoint, and what may leave the junction masts.</summary>
        public static int ChainLimit(int ports, int endpoints, int junctions) =>
            Math.Max(1, ports) + endpoints + junctions * BeamJunction.MaxOutlets;

        /// <summary>
        /// No new chain may start: the chains that have a target fill <see cref="ChainLimit"/>. Free-standing masts and
        /// funnels do not count, they are only bounded by the number of masts a network may have.
        /// </summary>
        public static bool ChainsFull(int targeted, int free, int limit, int maximumMasts) => targeted >= limit || free >= maximumMasts;

        /// <summary>
        /// The medium of a chain is still open: no source, no target and nothing in it. Its first source or target decides;
        /// afterwards it is fixed. A chain that starts at a junction mast has the medium of the mast.
        /// </summary>
        public static bool MediumOpen(bool branch, int feeders, bool hasTarget, long load) => !branch && feeders == 0 && !hasTarget && load == 0;
    }
}
