using System;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using UnityEngine;

namespace PlanetHarvest.Buildings
{
    /// <summary>
    /// A store as the source of beam chains (pure, <see cref="IBeamSource"/>): a merger or drone receiver (outlet 0), one of
    /// the outlets of a store (<see cref="StorageRules"/>, #297) or one of the three outlets of a sorter (#238). Linked chain hoppers within <see cref="BufferRules.IntakeRadius"/> of the
    /// outlet are fed from the building's content, only with what their target takes, never a chain that ends at this same
    /// building (the network compares the ids). A sorter outlet hands out only the materials its rules give it, shared
    /// with the other outlets by weight (<see cref="SorterSplit"/>). The scene sets <see cref="OutletPosition"/> from the
    /// model's <c>Port_Out</c> points (world) whenever the building is placed, moved or lowered. Not available while the
    /// building is paused (moving, switched off, without support).
    /// </summary>
    public sealed class BufferSource : IBeamSource
    {
        private readonly BuildingLedger ledger;
        private readonly FreightProgram program;
        private readonly Func<float> clock;

        public BufferSource(BuildingLedger ledger, int buildingId, FreightProgram program, int outlet = 0, Func<float> clock = null)
        {
            this.ledger = ledger ?? throw new ArgumentNullException(nameof(ledger));
            this.program = program;
            if (buildingId <= 0) throw new ArgumentOutOfRangeException(nameof(buildingId));
            if (outlet < 0 || outlet >= BeamLinks.MaxOutlets) throw new ArgumentOutOfRangeException(nameof(outlet));
            SourceId = buildingId;
            Outlet = outlet;
            this.clock = clock ?? (() => 0f);
        }

        public int SourceId { get; }
        public BeamDevice Device => BeamDevice.Building;
        public int Outlet { get; }
        public Vector3 OutletPosition { get; set; }
        public float SupplyRange => BufferRules.IntakeRadius;

        /// <summary>Kinds that hand out to chains through this class.</summary>
        public static bool Hands(BuildingKind kind) =>
            StorageRules.IsStore(kind) || kind == BuildingKind.Merger || kind == BuildingKind.Sorter || kind == BuildingKind.DroneReceiver;

        /// <summary>The building behind the source, or null once it is gone (or this outlet does not exist for it).</summary>
        public Building Current
        {
            get
            {
                var building = ledger.Find(SourceId);
                if (building == null || building.Content == null || !Hands(building.Kind)) return null;
                if (StorageRules.IsStore(building.Kind)) return Outlet < StorageRules.Outputs(building.Kind, building.Level) ? building : null;
                return Outlet == 0 || building.Kind == BuildingKind.Sorter ? building : null;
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

        public bool Stopped => Current?.Paused ?? true;

        /// <summary>Like <see cref="Holds"/> for display: asks nothing of the sorter's split.</summary>
        public bool Contains(MaterialId material)
        {
            var building = Current;
            if (building == null || building.Content.AmountOf(material) <= 0 || !BufferRules.Takes(program, material)) return false;
            if (StorageRules.IsStore(building.Kind)) return StorageRules.Offers(building, Outlet, material) > 0;
            return building.Kind != BuildingKind.Sorter || (SorterRules.Candidates(building.Config, material) & (1 << Outlet)) != 0;
        }

        public bool Holds(MaterialId material)
        {
            var building = Current;
            if (building == null || !BufferRules.Takes(program, material)) return false;
            // An empty store still counts who asked: a less important outlet waits for a hungry one.
            if (StorageRules.IsStore(building.Kind)) return StorageRules.Holds(building, Outlet, material, clock());
            if (building.Content.AmountOf(material) <= 0) return false;
            if (building.Kind != BuildingKind.Sorter) return true;
            float now = clock();
            building.Split.Ask(Outlet, material, now);
            return building.Split.MayHandOut(building.Config, Outlet, material, now);
        }

        public long Supply(HarvestInventory hopper, MaterialId material, long limit)
        {
            var building = Current;
            if (building == null || building.Paused || hopper == null) return 0;
            if (StorageRules.IsStore(building.Kind)) return StorageRules.Supply(building, Outlet, hopper, material, limit, clock());
            if (building.Kind != BuildingKind.Sorter) return BufferRules.Supply(building.Content, hopper, material, limit);
            if (!building.Split.MayHandOut(building.Config, Outlet, material, clock())) return 0;
            long moved = BufferRules.Supply(building.Content, hopper, material, 
                Math.Min(limit, SorterSplit.StepFor(hopper.Capacity, SorterRules.Alone(building.Config, Outlet, material))));
            building.Split.Note(Outlet, moved, SorterRules.Weight(building.Config, Outlet));
            return moved;
        }
    }
}
