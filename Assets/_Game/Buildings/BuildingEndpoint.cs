using System;
using PlanetHarvest.Logistics;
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
        private readonly Func<float> clock;
        private readonly System.Collections.Generic.Dictionary<int, Inlet> inlets = new System.Collections.Generic.Dictionary<int, Inlet>();

        public BuildingEndpoint(BuildingLedger ledger, int buildingId, EarthFreight freight, Func<float> clock = null)
        {
            this.ledger = ledger ?? throw new ArgumentNullException(nameof(ledger));
            this.freight = freight ?? throw new ArgumentNullException(nameof(freight));
            if (buildingId <= 0) throw new ArgumentOutOfRangeException(nameof(buildingId));
            EndpointId = buildingId;
            this.clock = clock ?? (() => 0f);
        }

        public int EndpointId { get; }
        /// <summary>World position of the beam inlet (set by the scene).</summary>
        public Vector3 InletPosition { get; set; }
        public IBeamSink Sink => this;

        /// <summary>Kinds that take chains.</summary>
        public static bool Receives(BuildingKind kind) =>
            StorageRules.IsStore(kind) || kind == BuildingKind.Sorter || kind == BuildingKind.Merger || kind == BuildingKind.BallTank ||
            kind == BuildingKind.DroneSender || kind == BuildingKind.CargoDock;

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
            if (building.Kind == BuildingKind.CargoDock) return DockRules.Inflows(building) && DockRules.Passes(freight.Program, building.Config, material);
            if (StorageRules.IsStore(building.Kind)) return StorageRules.Takes(building, freight.Program, material);
            return building.Kind == BuildingKind.Sorter ? SorterRules.Takes(freight.Program, building.Config, material)
                : BufferRules.Takes(freight.Program, material);
        }

        public bool Sorts => Current?.Kind == BuildingKind.Sorter;

        public int MaxInputs => Current?.Kind switch
        {
            BuildingKind.Merger => MergerRules.MaxInputs,
            BuildingKind.BallTank => PumpRules.TankInputs,
            BuildingKind.DroneSender => MergerRules.MaxInputs,
            BuildingKind.Sorter => 1,
            BuildingKind.CargoDock => DockRules.Ports(Current.Level),
            _ => Current is Building store ? Math.Max(1, StorageRules.Inputs(store.Kind, store.Level)) : 1
        };

        /// <summary>False while the player closed the inlet of this chain (stores #297, mergers #299).</summary>
        public bool Open(int line)
        {
            var building = Current;
            if (building == null) return true;
            if (building.Kind == BuildingKind.CargoDock) return DockRules.Inflows(building);
            return building.Kind == BuildingKind.Merger ? MergerRules.InletOn(building.Config, line)
                : !StorageRules.IsStore(building.Kind) || StorageRules.InletOn(building.Config, line);
        }

        /// <summary>The inlet of one chain: stores keep a priority and a limit for each.</summary>
        public IBeamSink SinkFor(int line)
        {
            if (!inlets.TryGetValue(line, out var inlet)) inlets[line] = inlet = new Inlet(this, line);
            return inlet;
        }

        private sealed class Inlet : IBeamSink
        {
            private readonly BuildingEndpoint endpoint;
            private readonly int line;

            public Inlet(BuildingEndpoint endpoint, int line)
            {
                this.endpoint = endpoint;
                this.line = line;
            }

            public long Accept(HarvestInventory source, MaterialId material, long volume) => endpoint.Accept(line, source, material, volume);
        }

        public long Room(MaterialId material)
        {
            var building = Current;
            if (building == null) return 0;
            if (building.Kind == BuildingKind.BallTank) return material == MaterialId.Water ? building.Content.FreeFor(MaterialId.Water) : 0;
            if (StorageRules.IsStore(building.Kind)) return StorageRules.Room(building, material);
            if (building.Kind == BuildingKind.CargoDock) return DockRules.Room(building, freight.Program, material);
            // A full merger stops every material alike: nothing to hold back there.
            return building.Kind == BuildingKind.Sorter ? SorterRules.Room(building.Content, material) : long.MaxValue;
        }

        /// <summary>Takes up to <paramref name="volume"/> of an arriving packet (partly when full); 0 while unavailable.</summary>
        public long Accept(HarvestInventory source, MaterialId material, long volume) => Accept(0, source, material, volume);

        private long Accept(int line, HarvestInventory source, MaterialId material, long volume)
        {
            var building = Current;
            if (building == null || !Available || source == null || volume <= 0) return 0;
            if (StorageRules.IsStore(building.Kind))
                return StorageRules.Accept(building, freight.Program, line, source, material, volume, clock());
            if (building.Kind == BuildingKind.Merger)
                return MergerRules.Accept(building, freight.Program, line, source, material, volume, clock());
            if (building.Kind == BuildingKind.BallTank)
                return material == MaterialId.Water ? source.TransferTo(building.Content, MaterialId.Water, volume) : 0;
            if (building.Kind == BuildingKind.CargoDock)
            {
                long docked = DockRules.Accept(building, freight.Program, source, material, volume);
                building.Inflow.Count(Math.Max(1, line), docked, clock());
                return docked;
            }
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
            if (building.Kind != BuildingKind.Sorter) return BufferRules.Accept(building.Content, freight.Program, source, material, volume);
            bool empty = building.Content.AmountOf(material) == 0;
            long moved = SorterRules.Accept(building.Content, freight.Program, building.Config, source, material, volume);
            if (empty && moved > 0) building.Split.Arrived(material, clock());
            building.Inflow.Count(Math.Max(1, line), moved, clock());
            return moved;
        }
    }
}
