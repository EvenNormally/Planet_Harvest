using System;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets.Placement;
using UnityEngine;

namespace PlanetHarvest.Buildings
{
    /// <summary>
    /// A pump's tank or a ball tank as the source of beam chains (pure, <see cref="IBeamSource"/>, pattern
    /// <see cref="BufferSource"/>): chain hoppers within <see cref="PumpRules.SupplyRange"/> of its outlet whose target
    /// takes water are fed from its content. Not available while the building is paused or empty.
    /// </summary>
    public sealed class WaterSource : IBeamSource
    {
        private readonly BuildingLedger ledger;

        public WaterSource(BuildingLedger ledger, int buildingId)
        {
            this.ledger = ledger ?? throw new ArgumentNullException(nameof(ledger));
            if (buildingId <= 0) throw new ArgumentOutOfRangeException(nameof(buildingId));
            SourceId = buildingId;
        }

        public int SourceId { get; }
        public BeamDevice Device => BeamDevice.Building;
        public int Outlet => 0;
        public Vector3 OutletPosition { get; set; }
        /// <summary>Reach of the outlet; a floating pump reaches far, it lies out on the water (#239).</summary>
        public float SupplyRange => Current is Building building ? PumpRules.SupplyRangeOf(building.Kind) : PumpRules.SupplyRange;
        /// <summary>Pumps and ball tanks feed water lines only.</summary>
        public bool Water => true;

        /// <summary>The building behind the source, or null once it is gone.</summary>
        public Building Current
        {
            get
            {
                var building = ledger.Find(SourceId);
                return building != null && PumpRules.HoldsWater(building.Kind) && building.Content != null ? building : null;
            }
        }

        public bool Available
        {
            get
            {
                var building = Current;
                // A switched-off pump still hands out what its tank holds; only moving and lost support stop it.
                return building != null && !building.Moving && building.Support != SupportState.Lost && building.Content.Amount > 0;
            }
        }

        public bool Stopped
        {
            get
            {
                var building = Current;
                return building == null || building.Moving || building.Support == SupportState.Lost;
            }
        }

        public bool Holds(MaterialId material)
        {
            var building = Current;
            return material == MaterialId.Water && building != null && building.Content.AmountOf(material) > 0;
        }

        public long Supply(HarvestInventory hopper, MaterialId material, long limit)
        {
            var building = Current;
            if (building == null || hopper == null || material != MaterialId.Water || limit <= 0 || !Available) return 0;
            return building.Content.TransferTo(hopper, MaterialId.Water, limit);
        }
    }
}
