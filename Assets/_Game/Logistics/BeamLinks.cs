using System;
using System.Collections.Generic;

namespace PlanetHarvest.Logistics
{
    /// <summary>
    /// Kind of device behind a beam source. The numbers are save and network format (<see cref="BeamLinkRef.device"/>):
    /// never renumber, only append.
    /// </summary>
    public enum BeamDevice
    {
        /// <summary>A grid building (buffer store, pump, ball tank, merger, sorter outlet, drone receiver); id = building id.</summary>
        Building = 0,
        /// <summary>The box of a mining robot; id = the robot's stable id.</summary>
        RobotBox = 1
    }

    /// <summary>
    /// One explicit feed connection of a beam line (ENTSCHEIDUNGEN.md #233): a source (device, id, outlet) hands its
    /// material into the line's first node. Saved per line; equality over all three fields.
    /// </summary>
    [Serializable]
    public struct BeamLinkRef : IEquatable<BeamLinkRef>
    {
        /// <summary><see cref="BeamDevice"/> value.</summary>
        public int device;
        /// <summary>Stable id of the device within its kind (&gt; 0).</summary>
        public int id;
        /// <summary>Outlet of the device (sorter A/B/C = 0/1/2; 0 for every single-outlet device).</summary>
        public int outlet;

        public BeamLinkRef(BeamDevice device, int id, int outlet = 0)
        {
            this.device = (int)device;
            this.id = id;
            this.outlet = outlet;
        }

        public BeamDevice Device => (BeamDevice)device;
        public bool IsBuilding => device == (int)BeamDevice.Building;
        public bool Valid => id > 0 && outlet >= 0 && outlet < BeamLinks.MaxOutlets && (device == 0 || device == 1);

        public bool Equals(BeamLinkRef other) => device == other.device && id == other.id && outlet == other.outlet;
        public override bool Equals(object obj) => obj is BeamLinkRef other && Equals(other);
        public override int GetHashCode() => unchecked((device * 397 ^ id) * 31 + outlet);
        public static bool operator ==(BeamLinkRef a, BeamLinkRef b) => a.Equals(b);
        public static bool operator !=(BeamLinkRef a, BeamLinkRef b) => !a.Equals(b);
        public override string ToString() => $"{Device}:{id}.{outlet}";
    }

    /// <summary>What a link between a source and a chain does right now (HUD, building window, beam look; not saved).</summary>
    public enum BeamLinkState
    {
        /// <summary>Material runs from the source into the chain.</summary>
        Flowing,
        /// <summary>Everything fits, the source just holds nothing.</summary>
        Empty,
        /// <summary>The chain's first node is full: its target or its beam takes no more.</summary>
        Full,
        /// <summary>The source holds only material the chain's target does not take.</summary>
        Refused,
        /// <summary>The chain has no target, or its last mast does not reach it.</summary>
        NoTarget,
        /// <summary>The source stands still (paused, being moved, without support).</summary>
        Stopped,
        /// <summary>The outlet is out of the hopper's reach.</summary>
        TooFar,
        /// <summary>The source does not exist (any more, or not yet after loading).</summary>
        Missing
    }

    /// <summary>Read-only view of the links of a network (pure; the scene's network and the tests implement it).</summary>
    public interface IBeamLinkGraph
    {
        int LineCount { get; }
        /// <summary>Building id of the endpoint the line delivers to; 0 for a port or no target.</summary>
        int TargetBuilding(int line);
        int FeederCount(int line);
        BeamLinkRef Feeder(int line, int index);
        /// <summary>Connections between two buildings without a chain (courier routes: sender to receiver).</summary>
        int RouteCount => 0;
        void Route(int index, out int from, out int to) { from = 0; to = 0; }
    }

    /// <summary>
    /// Rules of the explicit beam connections (pure, EditMode-tested; ENTSCHEIDUNGEN.md #233). A line has up to
    /// <see cref="MaxFeeders"/> sources and exactly one target (port or endpoint). Several lines come together only at a
    /// merger, one line splits only at a sorter. Material may never run in a circle: a building must not feed a line
    /// that ends (directly or over further buildings) at itself.
    /// </summary>
    public static class BeamLinks
    {
        /// <summary>Sources one line may draw from.</summary>
        public const int MaxFeeders = 8;
        /// <summary>Most chains any building takes at once (merger, ball tank, drone sender); bound of a save.</summary>
        public const int MaxInputs = 4;
        /// <summary>Outlets one device may have (sorter: three).</summary>
        public const int MaxOutlets = 4;

        /// <summary>Localization key: a funnel takes no source, it is loaded by hand.</summary>
        public const string FunnelProblem = "link.funnelByHand";

        /// <summary>
        /// Why a source may not be linked to a line (localization key), or null. Checked in this order: the source must
        /// exist, the line must not have it already, it must not start at a funnel (loaded by hand only; sources linked there
        /// in older saves stay), the line must have room for another source, the source must not be the line's own target, the
        /// outlet must be in reach of the line's first node, and no circle may arise.
        /// </summary>
        public static string FeedProblem(bool sourceKnown, bool alreadyLinked, int feeders, bool ownTarget, float distance,
            float range, bool circle, bool mediumDiffers = false, bool funnel = false)
        {
            if (!sourceKnown) return "link.noSource";
            if (funnel && !alreadyLinked) return FunnelProblem;
            if (mediumDiffers) return "link.medium";
            if (alreadyLinked) return "link.already";
            if (feeders >= MaxFeeders) return "link.maxFeeders";
            if (ownTarget) return "link.ownTarget";
            if (!(distance <= range)) return "link.tooFar";
            if (circle) return "link.circle";
            return null;
        }

        /// <summary>
        /// State of a link (pure). The order is what the player has to fix first: a missing or distant source before a
        /// stopped one, then the chain's target, then whether anything can flow.
        /// </summary>
        public static BeamLinkState State(bool sourceKnown, float distance, float range, bool stopped, bool targetReached,
            bool holdsAnything, bool holdsTaken, bool hopperFull)
        {
            if (!sourceKnown) return BeamLinkState.Missing;
            if (!(distance <= range)) return BeamLinkState.TooFar;
            if (stopped) return BeamLinkState.Stopped;
            if (!targetReached) return BeamLinkState.NoTarget;
            if (!holdsAnything) return BeamLinkState.Empty;
            if (!holdsTaken) return BeamLinkState.Refused;
            return hopperFull ? BeamLinkState.Full : BeamLinkState.Flowing;
        }

        /// <summary>The link works by itself; nothing for the player to repair.</summary>
        public static bool Healthy(BeamLinkState state) => state == BeamLinkState.Flowing || state == BeamLinkState.Empty;

        /// <summary>
        /// Order in which chains are served: the one that waited longest first (equal: list order), so two chains at one
        /// source take turns instead of the first one always winning. Insertion sort, no allocation once the list is grown.
        /// </summary>
        public static void ServeOrder(IReadOnlyList<long> lastServed, List<int> order)
        {
            order.Clear();
            for (int i = 0; i < lastServed.Count; i++)
            {
                int at = order.Count;
                while (at > 0 && lastServed[order[at - 1]] > lastServed[i]) at--;
                order.Insert(at, i);
            }
        }

        // Scratch of Reaches (main thread only), so the link mode may ask every few frames without garbage.
        private static readonly HashSet<int> visited = new HashSet<int>();
        private static readonly Stack<int> open = new Stack<int>();

        /// <summary>
        /// True when building <paramref name="from"/> delivers (over one or more lines, courier routes and buildings) into
        /// building <paramref name="to"/>, or both are the same. Ports end every path. Main thread only, no allocation.
        /// </summary>
        public static bool Reaches(IBeamLinkGraph graph, int from, int to)
        {
            if (from <= 0 || to <= 0) return false;
            if (from == to) return true;
            if (graph == null) return false;
            visited.Clear();
            open.Clear();
            visited.Add(from);
            open.Push(from);
            while (open.Count > 0)
            {
                int building = open.Pop();
                for (int l = 0; l < graph.LineCount; l++)
                {
                    int target = graph.TargetBuilding(l);
                    if (target <= 0 || visited.Contains(target) || !FedBy(graph, l, building)) continue;
                    if (target == to) return true;
                    visited.Add(target);
                    open.Push(target);
                }
                for (int r = 0; r < graph.RouteCount; r++)
                {
                    graph.Route(r, out int sender, out int receiver);
                    if (sender != building || receiver <= 0 || visited.Contains(receiver)) continue;
                    if (receiver == to) return true;
                    visited.Add(receiver);
                    open.Push(receiver);
                }
            }
            return false;
        }

        /// <summary>
        /// Whether linking building <paramref name="source"/> to line <paramref name="line"/> closes a circle: the line's
        /// target building already delivers into the source (or is the source).
        /// </summary>
        public static bool FeedMakesCircle(IBeamLinkGraph graph, int line, in BeamLinkRef source)
        {
            if (graph == null || !source.IsBuilding) return false;
            int target = graph.TargetBuilding(line);
            return target > 0 && Reaches(graph, target, source.id);
        }

        /// <summary>
        /// Whether giving line <paramref name="line"/> the target building <paramref name="target"/> closes a circle: the
        /// target already delivers into one of the line's source buildings (or is one of them).
        /// </summary>
        public static bool TargetMakesCircle(IBeamLinkGraph graph, int line, int target)
        {
            if (graph == null || target <= 0) return false;
            for (int i = 0; i < graph.FeederCount(line); i++)
            {
                var feeder = graph.Feeder(line, i);
                if (feeder.IsBuilding && Reaches(graph, target, feeder.id)) return true;
            }
            return false;
        }

        /// <summary>Line <paramref name="line"/> draws from building <paramref name="building"/> (any outlet).</summary>
        public static bool FedBy(IBeamLinkGraph graph, int line, int building)
        {
            for (int i = 0; i < graph.FeederCount(line); i++)
            {
                var feeder = graph.Feeder(line, i);
                if (feeder.IsBuilding && feeder.id == building) return true;
            }
            return false;
        }

        /// <summary>
        /// Checks the saved feeders of one line: at most <see cref="MaxFeeders"/>, every entry valid, none twice. Null and
        /// empty are allowed (no sources; older saves).
        /// </summary>
        public static bool ValidFeeders(BeamLinkRef[] feeders)
        {
            if (feeders == null) return true;
            if (feeders.Length > MaxFeeders) return false;
            for (int i = 0; i < feeders.Length; i++)
            {
                if (!feeders[i].Valid) return false;
                for (int k = 0; k < i; k++) if (feeders[k] == feeders[i]) return false;
            }
            return true;
        }
    }
}
