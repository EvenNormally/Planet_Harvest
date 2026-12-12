using System;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using UnityEngine;

namespace PlanetHarvest.Buildings
{
    /// <summary>
    /// A buffer store as the source of beam chains (pure, <see cref="IBeamSource"/>): hoppers within
    /// <see cref="BufferRules.IntakeRadius"/> of its outlet are fed from its content (<see cref="BufferRules.Supply"/>),
    /// only with what their target takes, never a chain that ends at this same buffer (the network compares the ids).
    /// The scene sets <see cref="OutletPosition"/> from the model's <c>Port_Out</c> point (world) whenever the building
    /// is placed, moved or lowered. Not available while the building is paused (moving, switched off, without support).
    /// </summary>
    public sealed class BufferSource : IBeamSource
    {
        private readonly BuildingLedger ledger;
        private readonly FreightProgram program;

        public BufferSource(BuildingLedger ledger, int buildingId, FreightProgram program)
        {
            this.ledger = ledger ?? throw new ArgumentNullException(nameof(ledger));
            this.program = program;
            if (buildingId <= 0) throw new ArgumentOutOfRangeException(nameof(buildingId));
            SourceId = buildingId;
        }

        public int SourceId { get; }
        public BeamDevice Device => BeamDevice.Building;
        public int Outlet => 0;
        public Vector3 OutletPosition { get; set; }
        public float SupplyRange => BufferRules.IntakeRadius;

        /// <summary>The buffer behind the source, or null once it is gone.</summary>
        public Building Current
        {
            get
            {
                var building = ledger.Find(SourceId);
                return building != null && building.Kind == BuildingKind.Buffer && building.Content != null ? building : null;
            }
        }

        public bool Available
        {
            get
            {
                var building = Current;
                return building != null && !building.Paused && building.Content.Amount > 0;
            }
        }

        public bool Holds(MaterialId material)
        {
            var building = Current;
            return building != null && building.Content.AmountOf(material) > 0 && BufferRules.Takes(program, material);
        }

        public long Supply(HarvestInventory hopper, MaterialId material, long limit)
        {
            var building = Current;
            if (building == null || building.Paused || hopper == null) return 0;
            return BufferRules.Supply(building.Content, hopper, material, limit);
        }
    }
}
