using System;
using System.Collections.Generic;
using System.Text;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Progression;
using UnityEngine;

namespace PlanetHarvest.Logistics
{
    /// <summary>
    /// A route as the player wants it: where it starts, the points in between, where it ends. Preview, host and guest
    /// request use the same order, and the network plans it the same way each time. Plain fields (JsonUtility).
    /// </summary>
    [Serializable]
    public sealed class RouteOrder
    {
        /// <summary>Start at a standing node: chain id, node and the node count the player saw. 0 = no.</summary>
        public int startLine, startNode, startNodes;
        /// <summary>Start at the outlet of a device: the first mast stands in its reach and draws from it. device 0 / id 0 = no.</summary>
        public BeamLinkRef source;
        /// <summary>Points on the ground, planet-local. Without a start they begin with the first mast.</summary>
        public Vector3[] points = Array.Empty<Vector3>();
        /// <summary>End at a standing mast (it becomes a junction): chain id, node and the node count the player saw.</summary>
        public int endLine, endNode, endNodes;
        /// <summary>End at a port or an endpoint; all zero = open end (nothing is linked by itself).</summary>
        public int port, endpoint;
        public int tier;
        public bool water;
        /// <summary>Height of hover nodes (Mk IV) above the ground.</summary>
        public float hover;

        public bool HasSource => source.id > 0;
        public bool HasEnd => endLine > 0 || port > 0 || endpoint > 0;
    }

    /// <summary>What a <see cref="RouteOrder"/> comes to: places, price, length, and the one reason when it does not work.</summary>
    public sealed class RoutePlan
    {
        /// <summary>New masts, planet-local. The first one begins a chain of its own when <see cref="NewLine"/> is set.</summary>
        public readonly List<RouteNode> Nodes = new List<RouteNode>();
        public bool Valid => Reason == null;
        public string Reason;
        public object Argument;
        /// <summary>Index of the node that cannot stand, -1 when the reason is another one.</summary>
        public int BadNode = -1;
        public bool Water;
        /// <summary>The route is a new chain: its first node is a mast (fed by the source of the order, if any).</summary>
        public bool NewLine;
        /// <summary>Never: a route sets masts only, funnels are built one by one. The preview of the tool still asks.</summary>
        public bool Hopper => false;
        public int Tier, Price;
        /// <summary>New junctions among the price (start, end).</summary>
        public int Junctions;
        /// <summary>Metres of beam.</summary>
        public float Length;
        /// <summary>Foot the route goes on from, when it starts at a standing node.</summary>
        public Vector3 Start;
        public bool HasStart;
        /// <summary>What the last mast hands over to (world), if anything.</summary>
        public Vector3 End;
        public bool HasEnd;
        /// <summary>Port or endpoint the finished route delivers to; both 0 for an open end or a junction.</summary>
        public int Port, Endpoint;
        public int Masts => Nodes.Count;

        internal BeamLine Line, Into;
        internal bool Extends;

        internal void Clear()
        {
            Nodes.Clear();
            Reason = null;
            Argument = null;
            BadNode = -1;
            NewLine = Water = HasStart = HasEnd = Extends = false;
            Tier = Price = Junctions = Port = Endpoint = 0;
            Length = 0;
            Line = Into = null;
        }

        internal bool Fail(string reason, object argument = null)
        {
            Reason = reason;
            Argument = argument;
            return false;
        }
    }

    /// <summary>
    /// Routes (plan chapter 6.1): a chain planned as a whole and built in one go or not at all, and what is done to a whole
    /// chain afterwards: raise its tier, turn it around, take it down from a mast on, name it.
    /// </summary>
    public sealed partial class BeamNetwork
    {
        /// <summary>Longest name of a route.</summary>
        public const int MaxName = 24;
        private readonly RoutePlan routeWork = new RoutePlan();
        private readonly List<RouteNode> planned = new List<RouteNode>();
        private readonly List<Vector3> way = new List<Vector3>();
        // Context of the site check, set only during one planning run.
        private float siteHover;
        private RoutePlan sitePlan;
        private RouteSite mastSite;

        // ------------------------------------------------------------------ planning
        /// <summary>Works an order out. Returns true when the whole route can be built (credits aside).</summary>
        public bool PlanRoute(RouteOrder order, RoutePlan plan)
        {
            plan.Clear();
            if (order == null) return plan.Fail("place.gridChanged");
            if (!Unlocked) return plan.Fail("place.locked");
            plan.Tier = Mathf.Clamp(order.tier, 0, License);
            var points = order.points ?? Array.Empty<Vector3>();
            if (points.Length > RoutePlanner.MaxPoints) return plan.Fail("route.maxPoints", RoutePlanner.MaxPoints);
            float extent = planet.Data.Radius * 2;
            foreach (var point in points)
                if (!(point.sqrMagnitude < extent * extent) || point.sqrMagnitude < 1) return plan.Fail("place.noGround");
            siteHover = BeamTiers.Hovers(plan.Tier) ? Mathf.Clamp(order.hover, 0, BeamTiers.HoverMaxHeight) : 0;
            way.Clear();
            way.AddRange(points);
            // The masts of the last run are no neighbours of this one.
            planned.Clear();
            sitePlan = plan;
            mastSite ??= MastSite;
            try { return PlanStart(order, plan) && PlanWay(order, plan); }
            finally { sitePlan = null; }
        }

        private bool PlanStart(RouteOrder order, RoutePlan plan)
        {
            if (order.startLine > 0)
            {
                var line = FindLine(order.startLine);
                if (line == null || line.NodeCount != order.startNodes || order.startNode < 0 || order.startNode >= line.NodeCount)
                    return plan.Fail("place.gridChanged");
                plan.Line = line;
                plan.Water = line.Water;
                plan.Start = line.Nodes[order.startNode];
                plan.HasStart = true;
                // The open or broken-off end of a chain simply goes on; everywhere else a branch starts.
                plan.Extends = order.startNode == line.MastCount && line.JunctionAt(order.startNode) == null && !IsConnected(line);
                if (plan.Extends)
                {
                    if (line.MediumOpen && order.HasEnd) plan.Water = MediumOf(order);
                    return true;
                }
                string problem = BranchProblem(line, order.startNode, out int price, out object argument);
                if (problem != null) return plan.Fail(problem, argument);
                plan.Price += price;
                if (price > 0) plan.Junctions++;
                return true;
            }
            // A new chain: its first node is a mast, fed by the source it starts at or standing free.
            if (ChainsFull) return plan.Fail("place.maxChains");
            plan.NewLine = true;
            RouteNode first;
            if (order.HasSource)
            {
                var source = FindSource(order.source);
                if (source == null) return plan.Fail("link.noSource");
                plan.Water = source.Water;
                bool aims = EndPoint(order, out Vector3 end);
                if (way.Count == 0 && !aims) return plan.Fail("route.needPoint");
                // The first point is the first mast when the outlet reaches it; else one is set beside the outlet.
                first = way.Count > 0 ? Site(way[0], PlaceableKind.TractorMast) : default;
                if (way.Count > 0 && first.Reason == null && Supplies(source, first)) way.RemoveAt(0);
                else first = way.Count > 0 ? FirstMastAt(source, way[0], false) : FirstMastAt(source, end, order.endLine == 0);
            }
            else
            {
                if (way.Count == 0) return plan.Fail("route.needPoint");
                plan.Water = MediumOf(order);
                first = Site(way[0], PlaceableKind.TractorMast);
                way.RemoveAt(0);
            }
            if (first.Reason == null && NodeStandsAt(first.Foot)) first.Reason = "place.blocked";
            first.Fixed = true;
            plan.Nodes.Add(first);
            plan.Price += MastPriceOf(plan.Tier);
            if (first.Reason == null) return true;
            plan.BadNode = 0;
            return plan.Fail(first.Reason, first.Argument);
        }

        /// <summary>Medium of an empty chain that ends where the order ends; with an open end the one the order names.</summary>
        private bool MediumOf(RouteOrder order)
        {
            if (order.endLine > 0) return FindLine(order.endLine)?.Water ?? order.water;
            if (order.port > 0) return PortMaterial(order.port) == MaterialId.Water;
            var endpoint = FindEndpoint(order.endpoint);
            return endpoint != null ? endpoint.Water : order.water;
        }

        /// <summary>Planet-local place of what the order ends at.</summary>
        private bool EndPoint(RouteOrder order, out Vector3 local)
        {
            local = default;
            if (order.endLine > 0)
            {
                var into = FindLine(order.endLine);
                if (into == null || order.endNode < 0 || order.endNode >= into.NodeCount) return false;
                local = into.Nodes[order.endNode];
                return true;
            }
            if (order.port > 0 && order.port <= PortCount) { local = placement.ToLocal(PortPoint(order.port)); return true; }
            var endpoint = FindEndpoint(order.endpoint);
            if (endpoint == null) return false;
            local = placement.ToLocal(endpoint.InletPosition);
            return true;
        }

        private bool PlanWay(RouteOrder order, RoutePlan plan)
        {
            Vector3 start = plan.HasStart ? plan.Start : plan.Nodes[0].Foot;
            float first = plan.HasStart ? RangeOf(plan.Line.Tier(order.startNode)) : RangeOf(plan.Tier);
            var end = default(RouteEnd);
            string problem = null;
            object argument = null;
            if (order.HasEnd)
            {
                if (!EndPoint(order, out end.At)) return plan.Fail(order.endLine > 0 ? "place.gridChanged" : "link.noTarget");
                problem = order.endLine > 0 ? JoinProblem(order, plan, out argument) : HandOverProblem(order, plan);
                if (problem != null) { plan.End = planet.transform.TransformPoint(end.At); plan.HasEnd = true; return plan.Fail(problem, argument); }
                end.Kind = order.endLine > 0 ? RouteEndKind.Mast : RouteEndKind.Device;
                end.Range = PortRangeOf(plan.Tier) - LinkSlack;
                end.Emitter = OrbHeight;
            }
            // One mast is enough between a source and its target. A lone mast without either is no route.
            end.FromStart = plan.NewLine && (order.HasSource || order.HasEnd);
            bool stands = RoutePlanner.Plan(start, way, first - LinkSlack, RangeOf(plan.Tier) - LinkSlack, Settings.MinimumSpacing, mastSite, planned, end);
            plan.Nodes.AddRange(planned);
            plan.Price += planned.Count * MastPriceOf(plan.Tier);
            Vector3 at = start;
            foreach (var node in planned) { plan.Length += Vector3.Distance(at, node.Foot); at = node.Foot; }
            if (end.Kind != RouteEndKind.Open)
            {
                plan.End = planet.transform.TransformPoint(end.At);
                plan.HasEnd = true;
                if (stands) plan.Length += Vector3.Distance(at, end.At);
            }
            if (!stands)
            {
                if (planned.Count == 0) return plan.Fail("route.needPoint");
                var bad = planned[planned.Count - 1];
                plan.BadNode = plan.Nodes.Count - 1;
                return plan.Fail(bad.Reason, bad.Argument);
            }
            // A bare beam between two junctions would hold both of them in place.
            if (planned.Count == 0 && plan.HasStart && !plan.Extends) return plan.Fail("route.needPoint");
            if (TotalMasts + plan.Masts > Settings.MaximumMasts) return plan.Fail("place.maxMasts");
            if (order.port > 0) plan.Port = order.port;
            else if (order.endpoint > 0) plan.Endpoint = order.endpoint;
            return true;
        }

        /// <summary>The chain that will deliver: the extended one with what it carries, else an empty one of the same medium.</summary>
        private BeamLine Carrier(RoutePlan plan)
        {
            if (plan.Extends) return plan.Line;
            carrier ??= new BeamLine(Settings, elevator.Freight);
            carrier.Water = plan.Water;
            return carrier;
        }

        private BeamLine carrier;

        private string HandOverProblem(RouteOrder order, RoutePlan plan)
        {
            if (order.port > 0) return PortProblem(Carrier(plan), order.port);
            if (BeamJunction.IsJunction(order.endpoint)) return "link.noTarget";
            string problem = EndpointProblem(Carrier(plan), FindEndpoint(order.endpoint));
            return problem ?? (Closes(order, plan, order.endpoint) ? "link.circle" : null);
        }

        /// <summary>Why the route may not end at a standing mast; the same rules as <see cref="MergeProblem"/>, before anything is built.</summary>
        private string JoinProblem(RouteOrder order, RoutePlan plan, out object argument)
        {
            argument = null;
            var into = FindLine(order.endLine);
            int node = order.endNode;
            if (into.NodeCount != order.endNodes) return "place.gridChanged";
            string problem = JunctionProblem(into, node, out argument);
            if (problem != null) return problem;
            if (!Carrier(plan).TakesMedium(into.Water)) return "link.medium";
            plan.Into = into;
            var junction = JunctionOf(into, node);
            var carried = Carrier(plan);
            if (junction == null)
            {
                plan.Price += JunctionPriceOf(into.Tier(node));
                plan.Junctions++;
                // Back into the same chain only further down: a bypass, not a circle.
                if (into == plan.Line) { if (plan.Extends || node <= order.startNode) return "link.circle"; }
                else if (into.Port == 0 && Closes(order, plan, into.EndpointId)) return "link.circle";
                return CarriesRefused(carried, into) ? "build.portMaterial" : null;
            }
            int links = junction.Arriving.Count + junction.Leaving.Count;
            // The branch itself may start at this very junction only by going round in a circle.
            if (links >= BeamJunction.MaxLinks) return "beam.junctionFull";
            if (Closes(order, plan, junction.Logic.EndpointId)) return "link.circle";
            return CarriesRefused(carried, junction.Logic) ? "build.portMaterial" : null;
        }

        /// <summary>Whether a building or junction already delivers to where the route starts.</summary>
        private bool Closes(RouteOrder order, RoutePlan plan, int target)
        {
            if (target <= 0) return false;
            if (plan.Line == null) return order.source.IsBuilding && order.HasSource && BeamLinks.Reaches(this, target, order.source.id);
            var shared = plan.Line.JunctionAt(order.startNode);
            return shared != null ? BeamLinks.Reaches(this, target, shared.EndpointId) : BeamLinks.TargetMakesCircle(this, lines.IndexOf(plan.Line), target);
        }

        // ------------------------------------------------------------------ places
        private RouteNode MastSite(Vector3 local) => Site(local, PlaceableKind.TractorMast);

        /// <summary>Metres above a planned point from which the ground is looked for.</summary>
        private const float SiteProbe = 14;

        /// <summary>A node of the route near a planet-local point: on the ground or deck there, judged like a single one.</summary>
        private RouteNode Site(Vector3 local, PlaceableKind kind)
        {
            var node = new RouteNode { Foot = local };
            Vector3 world = planet.transform.TransformPoint(local), up = Up(world), foot, normal;
            // From just above, so a deck or an island counts; inside a hill from far above.
            bool open = !planet.Data.IsSolid(Vector3Int.FloorToInt(placement.ToLocal(world + up * SiteProbe)));
            if (open && placement.BuildGround.Cast(world + up * SiteProbe, -up, SiteProbe * 3, out float depth, out normal)) foot = world + up * (SiteProbe - depth);
            else if (!placement.Surface(local, out foot, out normal)) { node.Reason = "place.noGround"; return node; }
            PlacementResult result;
            if (BeamTiers.Hovers(sitePlan.Tier))
            {
                foot += up * siteHover;
                var request = placement.Request(kind, foot, 0);
                string problem = HoverPlacement(foot, default, 0, ref request, out float height);
                result = problem != null ? PlacementResult.Invalid(problem, height) : placement.Evaluate(request, null, null, true, true);
            }
            else result = placement.Evaluate(placement.Request(kind, foot, 0, normal), null, null, true, true);
            if (result.Valid) result = HeightRule(result, kind);
            node.Foot = placement.ToLocal(result.Valid ? result.Pose.position : foot);
            node.Foundation = result.Valid ? result.FoundationDepth : 0;
            node.Reason = result.Valid ? null : result.Reason ?? "place.blocked";
            node.Argument = result.Argument;
            if (node.Reason != null) return node;
            // Not on top of another node of the same route (it does not stand there yet).
            foreach (var other in sitePlan.Nodes) if (Vector3.Distance(other.Foot, node.Foot) < Settings.MinimumSpacing) node.Reason = "place.tooClose";
            foreach (var other in planned) if (Vector3.Distance(other.Foot, node.Foot) < Settings.MinimumSpacing) node.Reason = "place.tooClose";
            return node;
        }

        /// <summary>A planned first mast stands in reach of the outlet.</summary>
        private bool Supplies(IBeamSource source, in RouteNode node) =>
            Vector3.Distance(MastEmitter(planet.transform.TransformPoint(node.Foot)), source.OutletPosition) <= source.SupplyRange - LinkSlack;

        /// <summary>
        /// The first mast of a route that starts at a device: in reach of its outlet, on the side the route leaves. With
        /// <paramref name="device"/> the goal is the inlet the route ends at: a place that reaches both ends comes first.
        /// </summary>
        private RouteNode FirstMastAt(IBeamSource source, Vector3 goal, bool device)
        {
            Vector3 outlet = placement.ToLocal(source.OutletPosition);
            var inlet = new RouteEnd { At = goal, Emitter = OrbHeight };
            float range = PortRangeOf(sitePlan.Tier) - LinkSlack;
            var refused = default(RouteNode);
            var near = default(RouteNode);
            bool found = false;
            for (float along = 3; along <= source.SupplyRange; along += 1.5f)
            for (int side = 0; side < 5; side++)
            {
                float aside = side == 0 ? 0 : (side + 1) / 2 * (side % 2 == 1 ? 2 : -2);
                Vector3 place = RoutePlanner.Along(outlet, goal, along, aside);
                // Once a place is found, only those that save the second mast are worth a look at the ground.
                if (found && inlet.Distance(place) > range) continue;
                var node = Site(place, PlaceableKind.TractorMast);
                if (node.Reason == null && !Supplies(source, node))
                {
                    node.Reason = "beam.sourceTooFar";
                    node.Argument = Vector3.Distance(MastEmitter(planet.transform.TransformPoint(node.Foot)), source.OutletPosition);
                }
                if (node.Reason == null)
                {
                    if (!device || inlet.Distance(node.Foot) <= range) return node;
                    if (!found) near = node;
                    found = true;
                }
                else if (refused.Reason == null) refused = node;
            }
            return found ? near : refused;
        }

        // ------------------------------------------------------------------ building
        /// <summary>
        /// Plans the order again and builds all of it, or nothing: one price, one answer. <paramref name="built"/> is the chain
        /// that was built or extended. The reason is localized.
        /// </summary>
        public bool TryBuildRoute(RouteOrder order, EarthFreight wallet, out BeamLine built, out string reason)
        {
            built = null;
            if (Replica) { reason = UI.Localization.Text("place.hostOnly"); return false; }
            var plan = routeWork;
            if (!PlanRoute(order, plan)) { reason = UI.Localization.Format(plan.Reason, plan.Argument); return false; }
            if (wallet.Credits < plan.Price) { reason = UI.Localization.Format("place.credits", plan.Price); return false; }
            var before = Active;
            BeamLine line, into = plan.Into;
            int node = order.endNode, next = 0;
            if (plan.NewLine)
            {
                line = new BeamLine(Settings, elevator.Freight) { Water = plan.Water, Id = nextLine++, MastStart = true };
                line.Chain.TrySetTier(0, plan.Tier);
                lines.Add(line);
                AddNode(line, plan.Nodes[next++]);
            }
            else if (plan.Extends)
            {
                line = plan.Line;
                line.Into?.ForgetInlet(line.Id);
                Release(line);
                line.Sink.Material = MaterialId.None;
            }
            else
            {
                bool splits = plan.Line.JunctionAt(order.startNode) == null;
                // Cannot fail: the plan asked the same rule, and nothing happened in between.
                if (!TryBranch(plan.Line, order.startNode, wallet, out reason)) return false;
                line = Active;
                if (splits && into == plan.Line)
                {
                    foreach (var other in lines) if (other.From == line.From && other != line) into = other;
                    node -= order.startNode;
                }
            }
            if (plan.Masts > 0) wallet.Spend(plan.Masts * MastPriceOf(plan.Tier));
            for (; next < plan.Nodes.Count; next++)
            {
                line.Chain.AddSegment(plan.Tier);
                AddNode(line, plan.Nodes[next]);
            }
            SetActive(line);
            reason = null;
            if (into != null)
            {
                if (!TryMerge(line, into, node, wallet, out reason)) { Rewired(); built = line; return false; }
            }
            else if (plan.Port > 0 || plan.Endpoint > 0) Bind(line, plan.Port, FindEndpoint(plan.Endpoint));
            // The plan checked reach, medium and circle.
            if (plan.NewLine && order.HasSource) TryLinkFeeder(line, order.source, out _);
            SetActive(!line.HasTarget ? line : before != null && lines.Contains(before) && !before.HasTarget ? before : null);
            DropEmptyBranches();
            Rewired();
            built = line;
            return true;
        }

        private static void AddNode(BeamLine line, in RouteNode node)
        {
            line.Nodes.Add(node.Foot);
            line.Yaws.Add(0);
            line.Foundations.Add(node.Foundation);
            line.FallSpeeds.Add(0);
        }

        // ------------------------------------------------------------------ whole chain: tier
        /// <summary>Price to raise every node of a chain to a tier (nodes already there cost nothing); 0 = nothing to do.</summary>
        public int RouteUpgradePrice(BeamLine line, int tier)
        {
            int price = 0;
            if (line != null && tier <= BeamTiers.Highest)
                for (int node = 0; node < line.NodeCount; node++) price += Math.Max(0, UpgradePrice(line, node, tier));
            return price;
        }

        /// <summary>The tier the whole chain would be raised to next: one above its weakest node, at most the standing licence.</summary>
        public int NextRouteTier(BeamLine line)
        {
            int lowest = BeamTiers.Highest;
            for (int node = 0; node < line.NodeCount; node++) lowest = Math.Min(lowest, line.Tier(node));
            return lowest + 1;
        }

        /// <summary>Raises every node below <paramref name="tier"/> to it for one price, or none. The reason is localized.</summary>
        public bool TryUpgradeRoute(BeamLine line, int tier, EarthFreight wallet, out string reason)
        {
            if (Replica) { reason = UI.Localization.Text("place.hostOnly"); return false; }
            if (line == null || !lines.Contains(line)) { reason = UI.Localization.Text("place.gridChanged"); return false; }
            int price = tier < 0 ? 0 : RouteUpgradePrice(line, tier);
            if (price == 0) { reason = UI.Localization.Text("bank.maxed"); return false; }
            if (tier > License) { reason = UI.Localization.Format("beam.licenseNeeded", BeamTiers.Numeral(tier)); return false; }
            if (!wallet.Spend(price)) { reason = UI.Localization.Format("place.credits", price); return false; }
            // A higher tier always takes: hoppers and loops only grow.
            for (int node = 0; node < line.NodeCount; node++) if (line.Tier(node) < tier) SetNodeTier(line, node, tier);
            line.LinksDirty = true;
            line.LayoutRevision++;
            LayoutRevision++;
            reason = null;
            return true;
        }

        // ------------------------------------------------------------------ whole chain: direction
        /// <summary>Endpoint of the device beside the first node the turned chain could deliver to, 0 = none (open end).</summary>
        private int ReturnTarget(BeamLine line, out bool lost)
        {
            lost = false;
            foreach (var link in line.Feeders)
            {
                lost = true;
                var endpoint = link.IsBuilding ? FindEndpoint(link.id) : null;
                if (endpoint == null || endpoint is BeamJunction || EndpointProblem(Empty(line.Water), endpoint) != null) continue;
                if (Vector3.Distance(MastEmitter(Foot(line, 0)), endpoint.InletPosition) > PortRangeOf(line.Tier(0))) continue;
                lost = false;
                return link.id;
            }
            return 0;
        }

        private BeamLine Empty(bool water)
        {
            carrier ??= new BeamLine(Settings, elevator.Freight);
            carrier.Water = water;
            return carrier;
        }

        /// <summary>Outlet of the building the chain delivers to that could feed the turned chain (its last mast becomes the first), or null.</summary>
        private IBeamSource ReturnSource(BeamLine line)
        {
            if (line.Endpoint == null || line.Into != null) return null;
            Vector3 emitter = MastEmitter(Foot(line, line.MastCount));
            IBeamSource best = null;
            float nearest = float.MaxValue;
            foreach (var source in sources)
            {
                if (source.Device != BeamDevice.Building || source.SourceId != line.EndpointId || source.Water != line.Water) continue;
                float distance = Vector3.Distance(emitter, source.OutletPosition);
                if (distance > source.SupplyRange || distance >= nearest) continue;
                nearest = distance;
                best = source;
            }
            return best;
        }

        /// <summary>
        /// The turned chain begins with a funnel again: it had one and ends open. In every other case a mast begins it (fed by
        /// the building it delivered to, or free) or the junction it ended at.
        /// </summary>
        private bool TurnsToFunnel(BeamLine line, IBeamSource source) => line.IsFunnel(0) && line.Into == null && source == null;

        /// <summary>
        /// Why a chain cannot run the other way (localization key), or null: both ends must carry the new direction (a device
        /// that gives where it took and takes where it gave, a junction with other links, or nothing), every node must reach
        /// back, and no circle may arise. <paramref name="price"/> is what hopper and mast changing places costs (negative:
        /// comes back).
        /// </summary>
        public string ReverseProblem(BeamLine line, out int price, out object argument)
        {
            price = 0;
            argument = null;
            if (line == null || !lines.Contains(line)) return "place.gridChanged";
            // A hopper straight at a junction may turn (it becomes a branch with one mast); a lone node or a bare beam may not.
            if (line.MastCount == 0 || line.Branch && line.OwnMasts == 0) return "route.reverseShort";
            int last = line.MastCount;
            if (line.Port > 0) return "route.reversePort";
            var source = ReturnSource(line);
            if (line.EndpointId > 0 && line.Into == null && source == null) return "route.reverseEnd";
            int target = ReturnTarget(line, out bool lost);
            if (lost) return "route.reverseStart";
            // Neither junction may be left without a way in or a way out.
            if (line.Into != null && (line.Into.Outlets.Count >= BeamJunction.MaxOutlets || FindJunction(line.Into.Id).Arriving.Count < 2)) return "route.reverseJunction";
            if (line.From != null && FindJunction(line.From.Id).Leaving.Count < 2) return "route.reverseJunction";
            for (int node = 0; node < last; node++)
            {
                float distance = Vector3.Distance(Foot(line, node), Foot(line, node + 1));
                if (distance > RangeOf(line.Tier(node + 1)) + LinkSlack) { argument = distance; return "place.tooFar"; }
            }
            if (line.Chain.HopperCapacityFor(line.Tier(last)) < line.Chain.Hopper.Amount) return "route.reverseHopper";
            if (ReversedCircle(line, line.From != null ? line.From.EndpointId : target, line.Into != null ? line.Into.EndpointId : source?.SourceId ?? 0)) return "link.circle";
            bool funnel = TurnsToFunnel(line, source);
            if (funnel && !ReverseSite(line).Valid) return "route.reverseSite";
            for (int node = 0; node <= last; node++)
            {
                if (line.JunctionAt(node) != null) continue;
                bool hopperNow = line.IsFunnel(node), hopperThen = funnel && node == last;
                price += (hopperThen ? HopperPriceOf(line.Tier(node)) : MastPriceOf(line.Tier(node))) - (hopperNow ? HopperPriceOf(line.Tier(node)) : MastPriceOf(line.Tier(node)));
            }
            return null;
        }

        /// <summary>The hopper of the turned chain in place of its last mast.</summary>
        private PlacementResult ReverseSite(BeamLine line)
        {
            int last = line.MastCount;
            var request = placement.Request(PlaceableKind.BeamHopper, Foot(line, last), line.Yaws[last]);
            if (BeamTiers.Hovers(line.Tier(last))) request.InAir = true;
            return placement.Evaluate(request, null, last < line.NodeRoots.Count ? line.NodeRoots[last] : null, true, true);
        }

        private bool ReversedCircle(BeamLine line, int target, int source)
        {
            if (target <= 0 || source <= 0) return false;
            // Judged without the chain itself, which runs the other way then.
            var feeders = line.Feeders.ToArray();
            var from = line.From;
            line.Feeders.Clear();
            line.From = null;
            bool circle = BeamLinks.Reaches(this, target, source);
            line.From = from;
            line.Feeders.AddRange(feeders);
            return circle;
        }

        /// <summary>Lets a chain run the other way; its packets stay where they are. The reason is localized.</summary>
        public bool TryReverseRoute(BeamLine line, EarthFreight wallet, out string reason)
        {
            if (Replica) { reason = UI.Localization.Text("place.hostOnly"); return false; }
            string problem = ReverseProblem(line, out int price, out object argument);
            if (problem != null) { reason = UI.Localization.Format(problem, argument); return false; }
            if (price > 0 && !wallet.Spend(price)) { reason = UI.Localization.Format("place.credits", price); return false; }
            if (price < 0) wallet.Refund(-price);
            var before = Active;
            var source = ReturnSource(line);
            int target = ReturnTarget(line, out _);
            BeamJunction from = line.From, into = line.Into;
            bool funnel = TurnsToFunnel(line, source);
            float foundation = funnel ? ReverseSite(line).FoundationDepth : 0;
            into?.ForgetInlet(line.Id);
            Release(line);
            line.Sink.Material = MaterialId.None;
            line.Feeders.Clear();
            line.Chain.TryReverse();
            line.Nodes.Reverse();
            line.Yaws.Reverse();
            line.Foundations.Reverse();
            line.FallSpeeds.Reverse();
            if (funnel) line.Foundations[0] = foundation;
            line.From = into;
            line.MastStart = into == null && !funnel;
            if (from != null) { line.EndpointId = from.EndpointId; line.Endpoint = from; }
            else if (target > 0) { line.EndpointId = target; line.Endpoint = FindEndpoint(target); }
            if (source != null) line.Feeders.Add(LinkOf(source));
            SetActive(line.HasTarget ? before == line ? null : before : before ?? line);
            Rewired();
            reason = null;
            return true;
        }

        // ------------------------------------------------------------------ whole chain: taking it down
        /// <summary>First node that goes when a chain is taken down from <paramref name="node"/> on; a hopper goes with its first mast's chain only when asked for itself.</summary>
        private static int FirstGone(BeamLine line, int node) => line.Branch && node <= 1 ? 1 : node;

        /// <summary>What <see cref="TryRemoveFrom"/> hands out, per material (added to <paramref name="into"/>).</summary>
        public void AddLoadFrom(BeamLine line, int node, long[] into)
        {
            node = FirstGone(line, node);
            for (int segment = Math.Max(0, node - 1); segment < line.MastCount; segment++) AddLoad(line.Chain, segment, into);
            if (node == 0 || line.Branch && node == 1) AddLoad(line.Chain.Hopper, into);
        }

        /// <summary>Credits that come back for a chain from <paramref name="node"/> on; junctions at its ends stay.</summary>
        public int RefundFrom(BeamLine line, int node)
        {
            int refund = 0;
            for (int k = FirstGone(line, node); k < line.NodeCount; k++) if (line.JunctionAt(k) == null) refund += RefundOf(line, k);
            return refund;
        }

        /// <summary>
        /// Takes down a chain from node <paramref name="node"/> to its end (0 = all of it) with full refund. Junction masts at
        /// its ends stay. What it held goes into <paramref name="spill"/>; nothing changes when that does not fit.
        /// </summary>
        public bool TryRemoveFrom(BeamLine line, int node, EarthFreight wallet, HarvestInventory spill, out string reason)
        {
            if (Replica) { reason = UI.Localization.Text("place.hostOnly"); return false; }
            if (line == null || !lines.Contains(line) || node < 0 || node >= line.NodeCount || node > 0 && line.JunctionAt(node) != null)
            {
                reason = UI.Localization.Text("build.removeBlocked");
                return false;
            }
            Array.Clear(spillLoad, 0, spillLoad.Length);
            AddLoadFrom(line, node, spillLoad);
            if (!Fits(spillLoad, spill)) { reason = UI.Localization.Text("beam.spillFull"); return false; }
            node = FirstGone(line, node);
            int refund = RefundFrom(line, node);
            var before = Active;
            bool whole = node == 0 || line.Branch && node == 1;
            line.Into?.ForgetInlet(line.Id);
            Release(line);
            line.Sink.Material = MaterialId.None;
            // Fits: everything was counted above.
            while (line.Chain.Segments >= Math.Max(1, node)) line.Chain.TryRemoveNode(line.Chain.Segments, spill);
            if (whole)
            {
                MoveAll(line.Chain.Hopper, spill);
                Discard(line);
                SetActive(before == line ? null : before);
            }
            else
            {
                Cut(line, node);
                SetActive(before ?? line);
            }
            wallet.Refund(refund);
            Rewired();
            reason = null;
            return true;
        }

        // ------------------------------------------------------------------ name
        /// <summary>At most <see cref="MaxName"/> characters, without control characters or markup.</summary>
        public static string CleanName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return string.Empty;
            var clean = new StringBuilder(MaxName);
            foreach (char c in name.Trim())
                if (!char.IsControl(c) && !char.IsSurrogate(c) && c != '<' && c != '>' && c != '{' && c != '}' && clean.Length < MaxName) clean.Append(c);
            return clean.ToString().Trim();
        }

        public bool TryNameRoute(BeamLine line, string name)
        {
            if (Replica || line == null || !lines.Contains(line)) return false;
            line.Name = CleanName(name);
            LayoutRevision++;
            return true;
        }
    }
}
