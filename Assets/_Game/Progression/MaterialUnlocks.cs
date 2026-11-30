using System;
using PlanetHarvest.Mining;

namespace PlanetHarvest.Progression
{
    /// <summary>
    /// Central unlock state of the deliverable materials (one bit per <see cref="MaterialId"/>). A material unlocks when
    /// (a) the first contract that asks for it becomes the current one (its stage is reached) or (b) a crew member
    /// picks it up for the first time (discovery), so early ore never sits in a backpack without a container. Elevator
    /// containers, the ore list, the inventory grid, the shipping menu and the hopper sorting all read this one state.
    /// </summary>
    public sealed class MaterialUnlocks
    {
        private readonly FreightProgram program;
        private readonly int[] stages = new int[HarvestInventory.MaterialSlots];

        /// <summary>Bit mask of unlocked materials (bit = (int)MaterialId). Save and network data.</summary>
        public int Mask { get; private set; }
        /// <summary>Changes with every newly unlocked material.</summary>
        public int Revision { get; private set; }
        /// <summary>The material that unlocked last (toast, HUD highlight), or None.</summary>
        public MaterialId Latest { get; private set; }

        public MaterialUnlocks(FreightProgram program)
        {
            this.program = program ?? throw new ArgumentNullException(nameof(program));
            for (int i = 0; i < stages.Length; i++) stages[i] = Stage(program, (MaterialId)i);
        }

        /// <summary>
        /// Index of the first contract that asks for the material (0 = from the start), or -1 when no contract needs it
        /// and only discovery unlocks it. Derived from the contract asset, so the data decides the order.
        /// </summary>
        public static int Stage(FreightProgram program, MaterialId material)
        {
            if (program == null || !program.Contains(material)) return -1;
            for (int i = 0; i < program.Contracts.Count; i++)
                foreach (var requirement in program.Contracts[i].Requirements)
                    if (requirement.Material == material) return i;
            return -1;
        }

        public int StageOf(MaterialId material) => HarvestInventory.IsResource(material) ? stages[(int)material] : -1;

        public bool IsUnlocked(MaterialId material) =>
            HarvestInventory.IsResource(material) && (Mask & (1 << (int)material)) != 0;

        public int Count
        {
            get { int count = 0; for (int m = Mask; m != 0; m &= m - 1) count++; return count; }
        }

        /// <summary>Unlocks one material of the program. Returns true if it was locked before.</summary>
        public bool Unlock(MaterialId material)
        {
            if (!program.Contains(material) || IsUnlocked(material)) return false;
            Mask |= 1 << (int)material;
            Latest = material;
            Revision++;
            return true;
        }

        /// <summary>Unlocks every material whose stage is reached: contracts [0, completed] are active or done.</summary>
        public int Refresh(int completedContracts)
        {
            int added = 0;
            foreach (var spec in program.Materials)
            {
                int stage = stages[(int)spec.Id];
                if (stage >= 0 && stage <= completedContracts && Unlock(spec.Id)) added++;
            }
            return added;
        }

        /// <summary>Discovery: every program material the pack holds unlocks.</summary>
        public int Discover(HarvestInventory pack)
        {
            if (pack == null || pack.Amount == 0) return 0;
            int added = 0;
            foreach (var spec in program.Materials)
                if (pack.AmountOf(spec.Id) > 0 && Unlock(spec.Id)) added++;
            return added;
        }

        /// <summary>Restores a saved mask; bits outside the program are rejected.</summary>
        public void Restore(int mask)
        {
            if (!IsValid(program, mask)) throw new ArgumentException("Ungültige Freischaltungen.", nameof(mask));
            if (mask == Mask) return;
            Mask = mask;
            Revision++;
        }

        public static bool IsValid(FreightProgram program, int mask)
        {
            for (int bit = 0; bit < 31; bit++)
                if ((mask & (1 << bit)) != 0 && !program.Contains((MaterialId)bit)) return false;
            return mask >= 0;
        }

        /// <summary>
        /// Unlocks of an older save (version 7): everything already delivered, stored at the elevator or in a backpack,
        /// and everything the completed or the current contract asks for.
        /// </summary>
        public static int Migrate(FreightProgram program, long[] delivered, long[] stored, int completedContracts, params long[][] packs)
        {
            var unlocks = new MaterialUnlocks(program);
            unlocks.Refresh(completedContracts);
            foreach (var spec in program.Materials)
            {
                int id = (int)spec.Id;
                bool held = Has(delivered, id) || Has(stored, id);
                if (packs != null) foreach (var pack in packs) held |= Has(pack, id);
                if (held) unlocks.Unlock(spec.Id);
            }
            return unlocks.Mask;
        }

        private static bool Has(long[] values, int id) => values != null && id < values.Length && values[id] > 0;
    }
}
