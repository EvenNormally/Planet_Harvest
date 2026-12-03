using System;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Mining
{
    /// <summary>
    /// Shared capacity across all contents, measured in integer cm³. An optional ore compartment (skill "carry.ore")
    /// adds <see cref="OreReserve"/> = share × <see cref="Capacity"/> of room for non-bulk material only. Invariants:
    /// <see cref="BulkAmount"/> ≤ <see cref="Capacity"/> and <see cref="Amount"/> ≤ <see cref="Capacity"/> +
    /// <see cref="OreReserve"/>. Without a reserve everything behaves as a plain shared capacity.
    /// </summary>
    public sealed class HarvestInventory
    {
        public const long CubicMetre = 1000000;
        private readonly long[] amounts = new long[MaterialSlots];
        private readonly MaterialId? acceptedMaterial;
        /// <summary>Ore compartment share in permille of the base capacity (0 = none).</summary>
        private int orePermille;
        internal bool InTransit { get; set; }
        public long Amount { get; private set; }
        public int Revision { get; private set; }
        /// <summary>Base capacity (bulk and ore share it); the ore compartment comes on top.</summary>
        public long Capacity { get; private set; }
        /// <summary>Volume of bulk material (<see cref="IsBulk"/>) in the inventory.</summary>
        public long BulkAmount { get; private set; }
        /// <summary>Extra room for non-bulk material (ore compartment); 0 without the skill.</summary>
        public long OreReserve => ReserveOf(Capacity, orePermille);
        /// <summary>Ore compartment share (0 … 1) this inventory uses.</summary>
        public float OreShare => orePermille / 1000f;
        /// <summary>Part of the contents that sits in the ore compartment (above the base capacity; HUD).</summary>
        public long OreInReserve => Math.Max(0, Math.Min(OreReserve, Amount - Capacity));
        /// <summary>
        /// Free room for bulk material: the smaller of the free base part and the free total. Conservative for callers
        /// that do not know the material; <see cref="FreeFor"/> gives the room for one material.
        /// </summary>
        public long Free => Math.Min(Capacity - BulkAmount, Capacity + OreReserve - Amount);
        /// <summary>Free room for non-bulk material (base part and ore compartment together).</summary>
        public long FreeForOre => Capacity + OreReserve - Amount;

        /// <summary>
        /// Bulk material: soil, stone, regolith, water and biomass. It never uses the ore compartment; everything else
        /// that is a resource (ores, quartz, crystal, gold, titanium, alien alloy, core material) may.
        /// </summary>
        public static bool IsBulk(MaterialId material) =>
            material == MaterialId.Regolith || material == MaterialId.Stone || material == MaterialId.Soil ||
            material == MaterialId.Water || material == MaterialId.Biomass;

        /// <summary>Ore compartment of a base capacity at a share (0 … 1), cm³ (rounded down).</summary>
        public static long ReserveFor(long capacity, float share) => ReserveOf(capacity, Permille(share));

        private static int Permille(float share)
        {
            if (!(share > 0)) return 0;
            if (share > 10) share = 10;
            return (int)Math.Round(share * 1000);
        }

        // capacity × permille / 1000 without overflow for very large (developer) capacities.
        private static long ReserveOf(long capacity, int permille) =>
            capacity <= 0 || permille <= 0 ? 0 : capacity / 1000 * permille + capacity % 1000 * permille / 1000;

        /// <summary>Free room for exactly this material (0 for non-resources and materials this inventory refuses).</summary>
        public long FreeFor(MaterialId material)
        {
            if (!IsResource(material) || (acceptedMaterial.HasValue && acceptedMaterial != material)) return 0;
            return IsBulk(material) ? Free : FreeForOre;
        }

        private bool Holds(long capacity, int permille) =>
            capacity > 0 && capacity >= BulkAmount && capacity + ReserveOf(capacity, permille) >= Amount;

        /// <summary>
        /// Sets the ore compartment share (0 … 1). Throws like <see cref="Resize"/> if the contents would no longer fit;
        /// the share then stays unchanged.
        /// </summary>
        public void SetOreShare(float share)
        {
            int permille = Permille(share);
            if (permille == orePermille) return;
            if (!Holds(Capacity, permille)) throw new ArgumentOutOfRangeException(nameof(share));
            orePermille = permille;
            Revision++;
        }

        /// <summary>
        /// Sets share and base capacity together and never loses content: the capacity becomes
        /// <paramref name="capacity"/> or, if the contents need more, the smallest capacity that still holds them
        /// (bulk within the base part, everything within base part and reserve).
        /// </summary>
        public void Fit(long capacity, float share)
        {
            int permille = Permille(share);
            long needed = Math.Max(1, BulkAmount);
            if (Amount > 0)
            {
                // Smallest c with c + c·p/1000 ≥ Amount: start at the exact quotient, correct the rounding upwards.
                long estimate = permille > 0 ? Amount / (1000 + permille) * 1000 + Amount % (1000 + permille) * 1000 / (1000 + permille) : Amount;
                if (estimate < 1) estimate = 1;
                while (estimate + ReserveOf(estimate, permille) < Amount) estimate++;
                while (estimate > 1 && estimate - 1 + ReserveOf(estimate - 1, permille) >= Amount) estimate--;
                needed = Math.Max(needed, estimate);
            }
            long target = Math.Max(capacity, needed);
            if (target == Capacity && permille == orePermille) return;
            orePermille = permille;
            Capacity = target;
            Revision++;
        }

        public HarvestInventory(long capacity = CubicMetre, MaterialId? acceptedMaterial = null)
        {
            if (capacity <= 0) throw new ArgumentOutOfRangeException(nameof(capacity));
            if (acceptedMaterial.HasValue && !IsResource(acceptedMaterial.Value))
                throw new ArgumentOutOfRangeException(nameof(acceptedMaterial));
            Capacity = capacity;
            this.acceptedMaterial = acceptedMaterial;
        }

        /// <summary>Number of per-material slots; arrays indexed by <see cref="MaterialId"/> use this length.</summary>
        public const int MaterialSlots = (int)MaterialId.CoreMaterial + 1;

        public static bool IsResource(MaterialId material) =>
            material >= MaterialId.Regolith && material <= MaterialId.CoreMaterial;

        public long AmountOf(MaterialId material) => IsResource(material) ? amounts[(int)material] : 0;

        public bool TryAdd(long amount) => TryAdd(MaterialId.Regolith, amount);

        internal bool TryMine(VoxelData terrain, Vector3Int cell, long volume, out MaterialId material)
        {
            material = MaterialId.None;
            if (terrain == null || InTransit || volume <= 0) return false;
            var resource = terrain.MaterialAt(cell);
            // Room per material: bulk only in the base part, ore also in the ore compartment. A cell that does not fit stays.
            if (!IsResource(resource) || (acceptedMaterial.HasValue && acceptedMaterial != resource) || volume > FreeFor(resource)) return false;
            if (!terrain.TryRemove(cell, out material)) return false;
            amounts[(int)material] += volume;
            Amount += volume;
            if (IsBulk(material)) BulkAmount += volume;
            Revision++;
            return true;
        }

        public bool TryAdd(MaterialId material, long amount)
        {
            if (InTransit || !IsResource(material) || (acceptedMaterial.HasValue && acceptedMaterial != material)
                || amount <= 0 || amount > FreeFor(material)) return false;
            amounts[(int)material] += amount;
            Amount += amount;
            if (IsBulk(material)) BulkAmount += amount;
            Revision++;
            return true;
        }

        public long TransferTo(HarvestInventory destination, MaterialId material = MaterialId.Regolith) =>
            TransferTo(destination, material, long.MaxValue);

        /// <summary>Moves up to <paramref name="limit"/> of one material. Returns the moved volume.</summary>
        public long TransferTo(HarvestInventory destination, MaterialId material, long limit)
        {
            if (InTransit || destination == null || ReferenceEquals(this, destination) || limit <= 0) return 0;
            long moved = Math.Min(Math.Min(AmountOf(material), destination.FreeFor(material)), limit);
            if (!destination.TryAdd(material, moved)) return 0;
            amounts[(int)material] -= moved;
            Amount -= moved;
            if (IsBulk(material)) BulkAmount -= moved;
            Revision++;
            return moved;
        }

        /// <summary>Grows the capacity; never shrinks it. The ore compartment share stays.</summary>
        public void Expand(long capacity)
        {
            if (capacity > Capacity) Resize(capacity);
        }

        /// <summary>
        /// Sets the base capacity (the ore compartment share stays). It may not drop below the contents: bulk must fit
        /// the base part, everything must fit base part and reserve.
        /// </summary>
        public void Resize(long capacity)
        {
            if (!Holds(capacity, orePermille)) throw new ArgumentOutOfRangeException(nameof(capacity));
            Capacity = capacity;
            Revision++;
        }

        internal void Empty()
        {
            Array.Clear(amounts, 0, amounts.Length);
            Amount = 0;
            BulkAmount = 0;
            Revision++;
        }
    }
}
