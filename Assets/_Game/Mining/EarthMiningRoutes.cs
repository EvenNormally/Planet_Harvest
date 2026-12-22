using PlanetHarvest.Buildings;
using PlanetHarvest.Logistics;
using UnityEngine;

namespace PlanetHarvest.Mining
{
    /// <summary>What is done to a whole route from the window of one of its nodes.</summary>
    public enum RouteAction
    {
        /// <summary>Raises every node to the next tier of the weakest one.</summary>
        Upgrade,
        /// <summary>The route runs the other way.</summary>
        Reverse,
        /// <summary>Takes the route down from this node to its end.</summary>
        RemoveFrom,
        /// <summary>Takes all of it down.</summary>
        Remove
    }

    public enum RouteAimKind { None, Ground, Node, Port, Device }

    /// <summary>What the crosshair rests on while a route is planned (data only).</summary>
    public struct RouteAim
    {
        public RouteAimKind Kind;
        /// <summary>Aimed point (world).</summary>
        public Vector3 Point, Normal;
        public BeamLine Line;
        public int Node, Port;
        /// <summary>Building or robot box, its outlet nearest to the point, and its endpoint (0 = takes nothing).</summary>
        public BeamDevice Device;
        public int Id, Endpoint;
        public BeamLinkRef Source;
        public bool HasSource;

        /// <summary>The same object (or the ground again, wherever).</summary>
        public bool Same(in RouteAim other) => Kind == other.Kind && Line == other.Line && Node == other.Node && Port == other.Port &&
            Device == other.Device && Id == other.Id && Source == other.Source;
    }

    /// <summary>Routes (ENTSCHEIDUNGEN.md #294): host and solo calls, and the ones the local player makes (a guest asks the host).</summary>
    public sealed partial class EarthMining
    {
        /// <summary>Builds a planned route in one go (host and solo); the result goes to crew member <paramref name="owner"/>.</summary>
        public bool BuildRoute(RouteOrder order, int owner)
        {
            long credits = Elevator.Freight.Credits;
            if (!Beams.TryBuildRoute(order, Elevator.Freight, out var line, out string reason)) { SayTo(owner, reason); return false; }
            // An open end just stands there; a click on its last mast with the mast tool goes on.
            if (!line.HasTarget) Beams.TryEndOpen(line);
            NoticeTo(owner, line.HasTarget ? "route.built" : "route.builtOpen", (credits - Elevator.Freight.Credits).ToString());
            return true;
        }

        /// <summary>Local player: builds a planned route (a guest sends the order, the host plans it again).</summary>
        public bool BuildRoute(RouteOrder order)
        {
            if (Crew.IsGuest) { Crew.RequestRoute(order); return true; }
            return BuildRoute(order, RiderId);
        }

        /// <summary>
        /// What the crosshair means for a route within <see cref="LinkReach"/>: a port, a standing node (hopper or mast), a
        /// building or robot box, or the ground (decks included). No allocation.
        /// </summary>
        public bool AimRoute(out RouteAim aim)
        {
            aim = default;
            var eye = view.transform;
            bool hitSomething = Physics.Raycast(eye.position, eye.forward, out var hit, LinkReach,
                Planets.Placement.PhysicsLayers.InteractionMask, QueryTriggerInteraction.Ignore);
            int port = hitSomething ? BuildPlanner.PortOf(hit.collider) : 0;
            if (hitSomething) { aim.Point = hit.point; aim.Normal = hit.normal; }
            if (port > 0)
            {
                aim.Kind = RouteAimKind.Port;
                aim.Port = port;
                return true;
            }
            if ((hitSomething && NodeOf(hit.collider, out var line, out int node)) ||
                NodeOnRay(eye.position, eye.forward, hitSomething ? hit.distance + .5f : LinkReach, out line, out node))
            {
                aim.Kind = RouteAimKind.Node;
                aim.Line = line;
                aim.Node = node;
                aim.Point = planet.transform.TransformPoint(line.NodeLocal(node));
                aim.Normal = (aim.Point - planet.transform.position).normalized;
                return true;
            }
            if (!hitSomething) return false;
            if (DeviceAt(in hit, ref aim)) return true;
            if (hit.collider.GetComponentInParent<Voxel.VoxelPlanet>() != planet && !(Modules && Modules.ModuleOf(hit.collider) > 0)) return false;
            aim.Kind = RouteAimKind.Ground;
            return true;
        }

        /// <summary>
        /// Building or robot box under a hit, with its outlet nearest to the hit point and its endpoint (routes and the mast
        /// tool). Fills the device part of <paramref name="aim"/>; false when it is neither. No allocation.
        /// </summary>
        internal bool DeviceAt(in RaycastHit hit, ref RouteAim aim)
        {
            var building = hit.collider.GetComponentInParent<BuildingMarker>();
            var device = hit.collider.GetComponentInParent<BeamSourceMarker>();
            if (building && Buildings && Buildings.Hint(building.Id).Valid)
            {
                aim.Device = BeamDevice.Building;
                aim.Id = building.Id;
                aim.Endpoint = Beams.FindEndpoint(building.Id) != null ? building.Id : 0;
            }
            else if (device)
            {
                aim.Device = device.Device;
                aim.Id = device.Id;
            }
            if (aim.Id <= 0) return false;
            aim.Kind = RouteAimKind.Device;
            float nearest = float.MaxValue;
            var sources = Beams.Sources;
            for (int i = 0; i < sources.Count; i++)
            {
                var source = sources[i];
                if (source.Device != aim.Device || source.SourceId != aim.Id) continue;
                float distance = (source.OutletPosition - hit.point).sqrMagnitude;
                if (distance >= nearest) continue;
                nearest = distance;
                aim.Source = BeamNetwork.LinkOf(source);
                aim.HasSource = true;
            }
            return true;
        }

        /// <summary>An action on a whole route, named by one of its nodes (host and solo).</summary>
        public bool ChangeRoute(BeamLine line, int node, RouteAction action, HarvestInventory pack, int owner)
        {
            if (Beams == null || LineIndex(line) < 0 || node < 0 || node >= line.NodeCount) { NoticeTo(owner, "place.gridChanged"); return false; }
            string reason;
            switch (action)
            {
                case RouteAction.Upgrade:
                    int tier = Beams.NextRouteTier(line);
                    if (!Beams.TryUpgradeRoute(line, tier, Elevator.Freight, out reason)) { SayTo(owner, reason); return false; }
                    NoticeTo(owner, "route.upgraded", BeamTiers.Numeral(tier));
                    return true;
                case RouteAction.Reverse:
                    if (!Beams.TryReverseRoute(line, Elevator.Freight, out reason)) { SayTo(owner, reason); return false; }
                    NoticeTo(owner, "route.reversed");
                    return true;
                case RouteAction.RemoveFrom:
                case RouteAction.Remove:
                    int from = action == RouteAction.Remove ? 0 : node;
                    System.Array.Clear(load, 0, load.Length);
                    Beams.AddLoadFrom(line, from, load);
                    removeReason = null;
                    var outcome = RemoveWithLoad(load, line.NodeLocal(node), pack,
                        into => Beams.TryRemoveFrom(line, from, Elevator.Freight, into, out removeReason), out long toPack, out long toCapsule);
                    return ReportRemoval(outcome, owner, toPack, toCapsule, "route.removed", "build.partRemovedLoad", removeReason);
                default: return false;
            }
        }

        /// <summary>Local player: an action on a whole route (a guest asks the host).</summary>
        public bool ChangeRoute(BeamLine line, int node, RouteAction action)
        {
            if (Crew.IsGuest) { Crew.RequestBeamNode("beam_route", line, node, (int)action); return true; }
            return ChangeRoute(line, node, action, Inventory, RiderId);
        }

        /// <summary>Local player: names a route (a guest asks the host).</summary>
        public bool NameRoute(BeamLine line, string name)
        {
            if (Crew.IsGuest) { Crew.RequestRouteName(line, name); return true; }
            return Beams.TryNameRoute(line, name);
        }
    }
}
