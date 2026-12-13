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

    /// <summary>Read-only view of the links of a network (pure; the scene's network and the tests implement it).</summary>
    public interface IBeamLinkGraph
    {
        int LineCount { get; }
        /// <summary>Building id of the endpoint the line delivers to; 0 for a port or no target.</summary>
        int TargetBuilding(int line);
        int FeederCount(int line);
        BeamLinkRef Feeder(int line, int index);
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
        /// <summary>Outlets one device may have (sorter: three).</summary>
        public const int MaxOutlets = 4;

        /// <summary>
        /// Why a source may not be linked to a line (localization key), or null. Checked in this order: the source must
        /// exist, the line must not have it already, the line must have room for another source, the source must not be
        /// the line's own target, the outlet must be in reach of the line's first node, and no circle may arise.
        /// </summary>
        public static string FeedProblem(bool sourceKnown, bool alreadyLinked, int feeders, bool ownTarget, float distance,
            float range, bool circle, bool mediumDiffers = false)
        {
            if (!sourceKnown) return "link.noSource";
            if (mediumDiffers) return "link.medium";
            if (alreadyLinked) return "link.already";
            if (feeders >= MaxFeeders) return "link.maxFeeders";
            if (ownTarget) return "link.ownTarget";
            if (!(distance <= range)) return "link.tooFar";
            if (circle) return "link.circle";
            return null;
        }

        /// <summary>
        /// True when building <paramref name="from"/> delivers (over one or more lines and buildings) into building
        /// <paramref name="to"/>, or both are the same. Ports end every path. Allocates a small visited set (only on a
        /// link action, never per frame).
        /// </summary>
        public static bool Reaches(IBeamLinkGraph graph, int from, int to)
        {
            if (from <= 0 || to <= 0) return false;
            if (from == to) return true;
            if (graph == null) return false;
            var visited = new HashSet<int> { from };
            var open = new Stack<int>();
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
