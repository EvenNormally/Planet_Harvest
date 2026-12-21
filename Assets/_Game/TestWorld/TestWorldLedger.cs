using System;
using PlanetHarvest.Mining;

namespace PlanetHarvest.TestWorld
{
    /// <summary>
    /// Material account of the whole test world (pure). A developer session skips the balance check of the save, so the
    /// test world keeps its own: booked = mined + put back + conjured − discarded, per material. Mined is what is missing
    /// in the ground now (plus water and plants); a reset puts cells back that had been booked before.
    /// </summary>
    public sealed class TestWorldLedger
    {
        private readonly long[] conjured = new long[HarvestInventory.MaterialSlots], discarded = new long[HarvestInventory.MaterialSlots],
            restored = new long[HarvestInventory.MaterialSlots];

        public void Conjure(MaterialId material, long volume) => conjured[(int)material] += volume;
        public void Discard(MaterialId material, long volume) => discarded[(int)material] += volume;
        public void Restore(MaterialId material, long volume) => restored[(int)material] += volume;

        /// <summary>A whole store that a reset threw away.</summary>
        public void Discard(HarvestInventory store)
        {
            for (int m = 1; m < discarded.Length; m++) discarded[m] += store.AmountOf((MaterialId)m);
        }

        public long Conjured(MaterialId material) => conjured[(int)material];
        public long Discarded(MaterialId material) => discarded[(int)material];
        public long Restored(MaterialId material) => restored[(int)material];

        /// <summary>What has to be booked in backpacks, stores, chains and orbit when <paramref name="mined"/> is missing in the ground.</summary>
        public long Expected(MaterialId material, long mined) =>
            mined + restored[(int)material] + conjured[(int)material] - discarded[(int)material];

        /// <summary>Accepts the present state as correct (start of the world, after a load, after foreign cheats).</summary>
        public void Rebase(Func<MaterialId, long> booked, Func<MaterialId, long> mined)
        {
            Array.Clear(discarded, 0, discarded.Length);
            Array.Clear(restored, 0, restored.Length);
            for (int m = 1; m < conjured.Length; m++) conjured[m] = booked((MaterialId)m) - mined((MaterialId)m);
        }
    }
}
