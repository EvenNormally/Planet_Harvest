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
    /// with the other outlets in their ratio (<see cref="SorterSplit"/>). The scene sets <see cref="OutletPosition"/> from the
    /// model's <c>Port_Out</c> points (world) whenever the building is placed, moved or lowered. Not available while the
    /// building is paused (moving, switched off, without support).
    /// </summary>
    public sealed class BufferSource : IBeamSource
    {
        private readonly BuildingLedger ledger;
        private readonly FreightProgram program;
        private readonly Func<float> clock;
        private readonly Func<MaterialId, bool> wanted;

        /// <param name="wanted">Whether the current contract still needs a material (sorter rule "contract first").</param>
        public BufferSource(BuildingLedger ledger, int buildingId, FreightProgram program, int outlet = 0, Func<float> clock = null,
            Func<MaterialId, bool> wanted = null)
        {
            this.wanted = wanted;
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
            StorageRules.IsStore(kind) || kind == BuildingKind.Merger || kind == BuildingKind.Sorter || kind == BuildingKind.DroneReceiver ||
            kind == BuildingKind.CargoDock || kind == BuildingKind.CollectorStation;

        /// <summary>The building behind the source, or null once it is gone (or this outlet does not exist for it).</summary>
        public Building Current
        {
            get
            {
                var building = ledger.Find(SourceId);
                if (building == null || building.Content == null || !Hands(building.Kind)) return null;
                if (StorageRules.IsStore(building.Kind)) return Outlet < StorageRules.Outputs(building.Kind, building.Level) ? building : null;
                if (building.Kind == BuildingKind.CargoDock) return Outlet < DockRules.Ports(building.Level) ? building : null;
                if (building.Kind == BuildingKind.CollectorStation) return Outlet < CollectorRules.Outlets(building.Level) ? building : null;
                return Outlet == 0 || building.Kind == BuildingKind.Sorter ? building : null;
            }
        }

        public bool Available
        {
            get
            {
                var building = Current;
                return building != null && !building.Paused && building.Content.Amount > 0 &&
                       (building.Kind != BuildingKind.CargoDock || DockRules.Outflows(building));
            }
        }

        public bool Stopped => Current?.Paused ?? true;

        /// <summary>Like <see cref="Holds"/> for display: asks nothing of the sorter's split.</summary>
        public bool Contains(MaterialId material)
        {
            var building = Current;
            if (building == null || building.Content.AmountOf(material) <= 0 || !BufferRules.Takes(program, material)) return false;
            if (StorageRules.IsStore(building.Kind)) return StorageRules.Offers(building, Outlet, material) > 0;
            if (building.Kind == BuildingKind.CargoDock) return DockRules.Outflows(building);
            return building.Kind != BuildingKind.Sorter || SorterRules.Serves(building.Config, Outlet, material);
        }

        public bool Holds(MaterialId material)
        {
            var building = Current;
            if (building == null || !BufferRules.Takes(program, material)) return false;
            // An empty store still counts who asked: a less important outlet waits for a hungry one.
            if (StorageRules.IsStore(building.Kind)) return StorageRules.Holds(building, Outlet, material, clock());
            if (building.Kind == BuildingKind.CargoDock) return DockRules.Outflows(building) && building.Content.AmountOf(material) > 0;
            long waiting = building.Content.AmountOf(material);
            if (building.Kind != BuildingKind.Sorter) return waiting > 0;
            if (!SorterRules.Serves(building.Config, Outlet, material)) return false;
            float now = clock();
            var split = building.Split;
            split.Ask(Outlet, material, now);
            if (waiting <= 0)
            {
                // Nothing there: an outlet with priority goes short, so the next load is its own.
                split.Served(Outlet, material, 1, 0, now);
                return false;
            }
            if (!split.MayHandOut(building.Config, Outlet, material, now, waiting)) return false;
            if (!WaitsForContract(building, material, now) && building.Outflow.Allowance(Outlet + 1, SorterRules.Rate(building.Config, Outlet), now) > 0) return true;
            split.HoldBack(Outlet, material, now);
            return false;
        }

        /// <summary>Material of the current contract waits and this outlet's chain takes it: everything else comes later.</summary>
        private bool WaitsForContract(Building sorter, MaterialId material, float now)
        {
            if (wanted == null || !SorterRules.ContractFirst(sorter.Config) || wanted(material)) return false;
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
            {
                var other = (MaterialId)m;
                if (other != material && sorter.Content.AmountOf(other) > 0 && sorter.Split.Asked(Outlet, other, now) && wanted(other) &&
                    sorter.Split.MayHandOut(sorter.Config, Outlet, other, now, sorter.Content.AmountOf(other))) return true;
            }
            return false;
        }

        /// <summary>What the building behind the source takes in at the moment (m³ per minute).</summary>
        public float Rate => Current?.Inflow.TotalRate(clock()) ?? 0;

        public long Supply(HarvestInventory hopper, MaterialId material, long limit)
        {
            var building = Current;
            if (building == null || building.Paused || hopper == null) return 0;
            if (StorageRules.IsStore(building.Kind)) return StorageRules.Supply(building, Outlet, hopper, material, limit, clock());
            float now = clock();
            if (building.Kind == BuildingKind.CargoDock)
            {
                long docked = DockRules.Supply(building, program, hopper, material, limit);
                building.Outflow.Count(Outlet + 1, docked, now);
                return docked;
            }
            if (building.Kind != BuildingKind.Sorter)
            {
                long plain = BufferRules.Supply(building.Content, hopper, material, limit);
                building.Outflow.Count(Outlet + 1, plain, now);
                return plain;
            }
            var config = building.Config;
            var split = building.Split;
            split.SetRoom(Outlet, material, limit, now);
            long waiting = building.Content.AmountOf(material);
            if (!split.MayHandOut(config, Outlet, material, now, waiting, true)) return 0;
            bool spill = (SorterRules.Candidates(config, material) & (1 << Outlet)) == 0;
            // An overflow beside outlets that still take the material gets only what the waiting room cannot hold.
            if (spill && TakenElsewhere(building, material, now)) limit = Math.Min(limit, waiting - SorterRules.SpillVolume);
            limit = Math.Min(limit, waiting - split.Reserved(config, Outlet, material, now));
            var mode = SorterRules.Mode(config, Outlet);
            long allowance = building.Outflow.Allowance(Outlet + 1, SorterRules.Rate(config, Outlet), now);
            double weight = mode == SorterMode.Share ? SorterRules.ShareWeight(config, Outlet) : 1;
            long step = SorterSplit.StepFor(hopper.Capacity, SorterRules.Alone(config, Outlet, material) || mode == SorterMode.Priority || spill, weight);
            long asked = Math.Min(Math.Min(limit, step), hopper.FreeFor(material)), take = Math.Min(asked, allowance);
            long moved = BufferRules.Supply(building.Content, hopper, material, take);
            split.Served(Outlet, material, take, moved, now);
            if (allowance < asked) split.HoldBack(Outlet, material, now);
            // Only shares keep score: what an outlet took in order or as overflow is no debt of the others.
            split.Note(Outlet, mode == SorterMode.Share ? moved : 0, weight, material, now,
                allowance < asked && !SorterRules.Waits(config, Outlet));
            if (moved > 0) split.Handed(Outlet);
            building.Outflow.Note(Outlet + 1, 1, material, 0, moved, now);
            return moved;
        }

        private static bool TakenElsewhere(Building sorter, MaterialId material, float now)
        {
            int candidates = SorterRules.Candidates(sorter.Config, material);
            for (int o = 0; o < SorterRules.Outlets; o++)
                if ((candidates & (1 << o)) != 0 && sorter.Split.Asked(o, material, now)) return true;
            return false;
        }
    }
}
