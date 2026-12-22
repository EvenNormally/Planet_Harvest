using PlanetHarvest.Buildings;
using PlanetHarvest.Logistics;
using PlanetHarvest.Machines;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Core
{
    /// <summary>
    /// Building blocks of the developer scenes (<see cref="IndustryScenario"/>, <see cref="TestWorld.StationKit"/>): places
    /// grid buildings, chain nodes and robots through the same host calls a player's build goes through (registry, beam
    /// network, robot fleets), so prices, rules and refusals are the real ones. Set-up only (allocates freely). Every
    /// refusal leaves its localized reason in <see cref="LastReason"/>. Host or solo only.
    /// </summary>
    internal class ScenarioKit
    {
        public readonly EarthMining Miner;
        public readonly VoxelPlanet Planet;
        /// <summary>Reason of the last refused step (localized, or a short developer text); null after a success.</summary>
        public string LastReason;

        public ScenarioKit(EarthMining miner)
        {
            Miner = miner;
            Planet = miner.Planet;
        }

        public EarthFreight Freight => Miner.Elevator.Freight;

        /// <summary>Radial up at a world point (gravity points to the planet centre).</summary>
        public Vector3 Up(Vector3 world) => (world - Planet.transform.position).normalized;

        /// <summary>Planet-local point to world and back.</summary>
        public Vector3 World(Vector3 local) => Planet.transform.TransformPoint(local);
        public Vector3 Local(Vector3 world) => Planet.transform.InverseTransformPoint(world);

        /// <summary>Ground (world) below a planet-local point, along the radial direction; false without ground.</summary>
        public bool Ground(Vector3 local, out Vector3 world, out Vector3 normal) =>
            Miner.Placement.Surface(local.normalized, out world, out normal);

        /// <summary>
        /// Places a grid building on the ground below the planet-local point <paramref name="local"/>, its front facing
        /// along <paramref name="facing"/> (planet-local, projected onto the ground). Returns the id (0 if refused) and the
        /// world pose of its operating point.
        /// </summary>
        public int PlaceBuildingAt(BuildingKind kind, Vector3 local, Vector3 facing, out Vector3 pose)
        {
            pose = default;
            if (!Ground(local, out var world, out _)) { LastReason = "kein Boden"; return 0; }
            Vector3 aim = Local(world);
            Vector3 up = aim.normalized;
            Vector3 tangent = Vector3.ProjectOnPlane(facing, up);
            if (tangent.sqrMagnitude < 1e-4f) tangent = Vector3.ProjectOnPlane(Vector3.forward, up);
            var query = new BuildQuery { Kind = kind, Aim = aim, Direction = tangent.normalized };
            Vector3 eye = world + Planet.transform.TransformDirection(up) * 1.6f;
            int id = Miner.Buildings.PlaceFor(query, eye, 0, Miner.RiderId, out var check);
            if (id <= 0) { LastReason = check.Reason; return 0; }
            LastReason = null;
            pose = check.HasPose ? check.Pose.position : world;
            return id;
        }

        /// <summary>Raises a building by <paramref name="steps"/> levels; false at the first refused step (reason kept).</summary>
        public bool Upgrade(int id, int steps)
        {
            if (id <= 0) return false;
            for (int i = 0; i < steps; i++)
                if (!Miner.Buildings.UpgradeFor(id, -1, Miner.RiderId))
                {
                    LastReason = Miner.Buildings.LastReason ?? "Aufwertung abgelehnt";
                    return false;
                }
            return true;
        }

        /// <summary>Places a robot of the fleet's planned order in the zone under a ground point.</summary>
        public bool PlaceRobot(MiningRobotFleet fleet, Vector3 ground, Vector3 normal)
        {
            var zone = ZoneSnap.Under(fleet.Grid, fleet.Spec, Local(ground), fleet.PlannedSide);
            bool placed = fleet.TryPlace(fleet.Planned(in zone), ground, out string reason, 0, normal);
            LastReason = placed ? null : reason;
            return placed;
        }

        /// <summary>
        /// Builds the next chain node on the ground below <paramref name="world"/> (its planet-local direction). Nothing links
        /// by itself: a mast with a <paramref name="source"/> starts a chain that draws from it, and the chain gets the aimed
        /// port or endpoint only when this node reaches it (else it stays open).
        /// </summary>
        public bool BuildNode(Vector3 world, int aimedPort, BeamPart part = BeamPart.Auto, BeamLinkRef source = default, int aimedEndpoint = 0)
        {
            if (!Ground(Local(world), out var ground, out var normal)) { LastReason = "kein Boden"; return false; }
            return Miner.Beams.TryBuild(ground, Freight, out LastReason, 0, normal, default, 0, false, aimedPort, part, source, aimedEndpoint);
        }

        /// <summary>The last mast of the open chain, placed by the port rule next to port <paramref name="port"/> and bound to it.</summary>
        public bool PortMast(int port)
        {
            var beams = Miner.Beams;
            var plan = beams.PlanPortMast(port, beams.PortPoint(port), default, 0, 0, out var target, out var normal, BeamPart.Mast);
            if (!plan.Valid) { LastReason = plan.Reason; return false; }
            return beams.TryBuild(target, Freight, out LastReason, 0, normal, default, 0, false, port, BeamPart.Mast);
        }

        /// <summary>Tears down an unconnected chain (refund). False if it stays open: then no further chain may be started.</summary>
        public bool Abandon(BeamLine line)
        {
            var beams = Miner.Beams;
            for (int guard = 0; guard < 80 && beams.Active == line; guard++)
                if (!beams.TryRemoveLast(Freight)) break;
            return beams.Active != line;
        }

        /// <summary>Ground direction from <paramref name="from"/> to <paramref name="to"/> (world, tangent to the sphere).</summary>
        public Vector3 Flat(Vector3 from, Vector3 to) => Vector3.ProjectOnPlane(to - from, Up(from));
    }
}
