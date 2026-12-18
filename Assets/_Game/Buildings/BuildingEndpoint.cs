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
    /// Beam endpoint and sink of a buffer store, sorter or merger (pure; no MonoBehaviour). The scene creates one per
    /// standing building of these kinds, sets <see cref="InletPosition"/> from the model's <c>Port_In</c> point (world)
    /// whenever the building is placed, moved or lowered, and registers it with <c>BeamNetwork.RegisterEndpoint</c>
    /// (unregister on removal). The endpoint id is the building id (stable, never reused). Not available while the building
    /// is paused (moving, switched off, without support). A merger takes up to <see cref="MergerRules.MaxInputs"/> chains,
    /// the others one (#238). A ball tank takes water lines only, up to <see cref="PumpRules.TankInputs"/> of them (#239).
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

        /// <summary>Kinds that take chains.</summary>
        public static bool Receives(BuildingKind kind) =>
            kind == BuildingKind.Buffer || kind == BuildingKind.Sorter || kind == BuildingKind.Merger || kind == BuildingKind.BallTank ||
            kind == BuildingKind.DroneSender;

        /// <summary>The ball tank takes water lines, every other endpoint solid ones (#239).</summary>
        public bool Water => Current?.Kind == BuildingKind.BallTank;

        /// <summary>The building behind the endpoint, or null once it is gone.</summary>
        public Building Current
        {
            get
            {
                var building = ledger.Find(EndpointId);
                return building != null && Receives(building.Kind) ? building : null;
            }
        }

        public bool Available
        {
            get
            {
                var building = Current;
                return building != null && !building.Paused;
            }
        }

        public bool Takes(MaterialId material)
        {
            var building = Current;
            if (building == null) return false;
            if (building.Kind == BuildingKind.BallTank) return material == MaterialId.Water;
            if (material == MaterialId.Water) return false;
            if (building.Kind == BuildingKind.DroneSender) return CourierRules.Carries(freight.Program, building.Config, material);
            return building.Kind == BuildingKind.Sorter ? SorterRules.Takes(freight.Program, building.Config, material)
                : BufferRules.Takes(freight.Program, material);
        }

        public bool Sorts => Current?.Kind == BuildingKind.Sorter;

        public int MaxInputs => Current?.Kind switch
        {
            BuildingKind.Merger => MergerRules.MaxInputs,
            BuildingKind.BallTank => PumpRules.TankInputs,
            BuildingKind.DroneSender => MergerRules.MaxInputs,
            _ => 1
        };

        public long Room(MaterialId material)
        {
            var building = Current;
            if (building == null) return 0;
            if (building.Kind == BuildingKind.BallTank) return material == MaterialId.Water ? building.Content.FreeFor(MaterialId.Water) : 0;
            // A full store or merger stops every material alike: nothing to hold back there.
            return building.Kind == BuildingKind.Sorter ? SorterRules.Room(building.Content, material) : long.MaxValue;
        }

        /// <summary>Takes up to <paramref name="volume"/> of an arriving packet (partly when full); 0 while unavailable.</summary>
        public long Accept(HarvestInventory source, MaterialId material, long volume)
        {
            var building = Current;
            if (building == null || !Available || source == null || volume <= 0) return 0;
            if (building.Kind == BuildingKind.BallTank)
                return material == MaterialId.Water ? source.TransferTo(building.Content, MaterialId.Water, volume) : 0;
            // A drone sender keeps room for the loads its drones bring back, or a returning drone could never land and the
            // sender would stay locked (no drone free, removal refused).
            if (building.Kind == BuildingKind.DroneSender)
            {
                long room = building.Content.Free;
                var couriers = ledger.Couriers;
                for (int i = 0; i < couriers.Count; i++)
                    if (couriers[i].Sender == building.Id && couriers[i].Phase == CourierPhase.Back) room -= couriers[i].Cargo.Amount;
                volume = Math.Min(volume, Math.Max(0, room));
                if (volume <= 0) return 0;
            }
            return building.Kind == BuildingKind.Sorter
                ? SorterRules.Accept(building.Content, freight.Program, building.Config, source, material, volume)
                : BufferRules.Accept(building.Content, freight.Program, source, material, volume);
        }
    }

    /// <summary>
    /// Robot taker for every buffer store of a ledger (pure, <see cref="IRobotTaker"/>): a robot unloads from the edge of its zone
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

        public bool Takes(MaterialId material, in RobotReach reach)
        {
            if (!BufferRules.Takes(program, material)) return false;
            for (int i = 0; i < ledger.Count; i++)
                if (InReach(ledger[i], in reach)) return true;
            return false;
        }

        public long Feed(HarvestInventory source, in RobotReach reach)
        {
            if (source == null || source.Amount == 0) return 0;
            long moved = 0;
            for (int i = 0; i < ledger.Count && source.Amount > 0; i++)
            {
                var building = ledger[i];
                if (InReach(building, in reach)) moved += BufferRules.Feed(building.Content, program, source);
            }
            return moved;
        }

        public bool TryNearest(in RobotReach reach, out Vector3 world)
        {
            world = default;
            float nearest = float.MaxValue;
            for (int i = 0; i < ledger.Count; i++)
            {
                if (!InReach(ledger[i], in reach) || !BuildRules.TryPose(ledger[i], sites, PlanetToWorld, out Pose pose)) continue;
                float distance = reach.Distance(pose.position);
                if (distance >= nearest) continue;
                nearest = distance;
                world = pose.position;
            }
            return nearest < float.MaxValue;
        }

        private bool InReach(Building building, in RobotReach reach)
        {
            if (building.Kind != BuildingKind.Buffer || building.Paused || building.Content == null) return false;
            if (!BuildRules.TryPose(building, sites, PlanetToWorld, out Pose pose)) return false;
            return BufferRules.InReach(reach.Distance(pose.position), reach.Range);
        }
    }
}
