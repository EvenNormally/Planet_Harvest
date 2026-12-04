using System;
using PlanetHarvest.Logistics;
using PlanetHarvest.Machines;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Progression;
using UnityEngine;

namespace PlanetHarvest.Buildings
{
    /// <summary>
    /// Beam endpoint and sink of a buffer store or sorter (pure; no MonoBehaviour). The scene creates one per standing
    /// buffer or sorter, sets <see cref="InletPosition"/> from the model's <c>Port_In</c> point (world) whenever the
    /// building is placed, moved or lowered, and registers it with <c>BeamNetwork.RegisterEndpoint</c> (unregister on
    /// removal). The endpoint id is the building id (stable, never reused). Availability follows the building: not paused
    /// (moving, switched off, without support), and a sorter only while coupled to a reserve port (<see cref="Building.Link"/>).
    /// </summary>
    public sealed class BuildingEndpoint : IBeamEndpoint, IBeamSink
    {
        private readonly BuildingLedger ledger;
        private readonly EarthFreight freight;

        public BuildingEndpoint(BuildingLedger ledger, int buildingId, EarthFreight freight)
        {
            this.ledger = ledger ?? throw new ArgumentNullException(nameof(ledger));
            this.freight = freight ?? throw new ArgumentNullException(nameof(freight));
            if (buildingId <= 0) throw new ArgumentOutOfRangeException(nameof(buildingId));
            EndpointId = buildingId;
        }

        public int EndpointId { get; }
        /// <summary>World position of the beam inlet (set by the scene).</summary>
        public Vector3 InletPosition { get; set; }
        public IBeamSink Sink => this;

        /// <summary>The building behind the endpoint, or null once it is gone.</summary>
        public Building Current
        {
            get
            {
                var building = ledger.Find(EndpointId);
                return building != null && (building.Kind == BuildingKind.Buffer || building.Kind == BuildingKind.Sorter) ? building : null;
            }
        }

        public bool Available
        {
            get
            {
                var building = Current;
                if (building == null || building.Paused) return false;
                return building.Kind != BuildingKind.Sorter || building.Link > 0;
            }
        }

        public bool Takes(MaterialId material)
        {
            var building = Current;
            if (building == null) return false;
            return building.Kind == BuildingKind.Sorter ? SorterRules.Takes(freight, material) : BufferRules.Takes(freight.Program, material);
        }

        /// <summary>Takes up to <paramref name="volume"/> of an arriving packet (partly when full); 0 while unavailable.</summary>
        public long Accept(HarvestInventory source, MaterialId material, long volume)
        {
            var building = Current;
            if (building == null || !Available) return 0;
            return building.Kind == BuildingKind.Sorter
                ? SorterRules.Accept(freight, source, material, volume)
                : BufferRules.Accept(building.Content, freight.Program, source, material, volume);
        }
    }

    /// <summary>
    /// Robot taker for every buffer store of a ledger (pure, <see cref="IRobotTaker"/>): a robot unloads from its stand
    /// into each working buffer within <see cref="BufferRules.InReach"/>. Positions are the buffers' canonical poses in
    /// world space through <see cref="PlanetToWorld"/> (the scene sets it to the planet's localToWorldMatrix). Register it
    /// next to the beam network with the robots. No allocation.
    /// </summary>
    public sealed class BufferTakers : IRobotTaker
    {
        private readonly BuildingLedger ledger;
        private readonly BuildSites sites;
        private readonly FreightProgram program;

        public BufferTakers(BuildingLedger ledger, BuildSites sites, FreightProgram program)
        {
            this.ledger = ledger ?? throw new ArgumentNullException(nameof(ledger));
            this.sites = sites ?? throw new ArgumentNullException(nameof(sites));
            this.program = program ?? throw new ArgumentNullException(nameof(program));
        }

        public Matrix4x4 PlanetToWorld { get; set; } = Matrix4x4.identity;

        public bool Takes(MaterialId material, Vector3 world, float range)
        {
            if (!BufferRules.Takes(program, material)) return false;
            for (int i = 0; i < ledger.Count; i++)
                if (InReach(ledger[i], world, range)) return true;
            return false;
        }

        public long Feed(HarvestInventory source, Vector3 world, float range)
        {
            if (source == null || source.Amount == 0) return 0;
            long moved = 0;
            for (int i = 0; i < ledger.Count && source.Amount > 0; i++)
            {
                var building = ledger[i];
                if (InReach(building, world, range)) moved += BufferRules.Feed(building.Content, program, source);
            }
            return moved;
        }

        private bool InReach(Building building, Vector3 world, float range)
        {
            if (building.Kind != BuildingKind.Buffer || building.Paused || building.Content == null) return false;
            if (!BuildRules.TryPose(building, sites, PlanetToWorld, out Pose pose)) return false;
            return BufferRules.InReach(Vector3.Distance(pose.position, world), range);
        }
    }
}
