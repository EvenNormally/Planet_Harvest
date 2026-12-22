using System;
using PlanetHarvest.Mining;

namespace PlanetHarvest.Progression
{
    /// <summary>
    /// Orbit totals per material and the campaign stage. A stage (contract) completes only when the cannon's shot with
    /// its containers arrives (<see cref="CompleteStage"/>); everything else that goes up is a sale and counts for the
    /// totals alone (<see cref="RecordSale"/>). Nothing carries over between stages (ENTSCHEIDUNGEN.md #362).
    /// </summary>
    public sealed class ContractLedger
    {
        private readonly FreightProgram program;
        private readonly long[] delivered = new long[HarvestInventory.MaterialSlots];

        /// <summary>Number of stages whose shot has arrived, counted from the first.</summary>
        public int Completed { get; private set; }
        /// <summary>Number of contracts whose completion bonus has already been paid.</summary>
        public int Rewarded { get; private set; }
        public int Count => program.Contracts.Count;
        public bool AllComplete => Completed == Count;
        public ContractSpec Current => AllComplete ? null : program.Contracts[Completed];

        public ContractLedger(FreightProgram program)
        {
            this.program = program ?? throw new ArgumentNullException(nameof(program));
        }

        public long Delivered(MaterialId material) => HarvestInventory.IsResource(material) ? delivered[(int)material] : 0;

        public long TotalDelivered
        {
            get { long sum = 0; foreach (long amount in delivered) sum += amount; return sum; }
        }

        /// <summary>Books volume that went up without belonging to a stage (sale, device delivery beyond the stage).</summary>
        public void RecordSale(MaterialId material, long volume)
        {
            if (!program.Contains(material)) throw new ArgumentOutOfRangeException(nameof(material));
            if (volume < 0) throw new ArgumentOutOfRangeException(nameof(volume));
            delivered[(int)material] = checked(delivered[(int)material] + volume);
        }

        /// <summary>
        /// The shot of the current stage arrived: books its volumes (<paramref name="shipped"/> per
        /// <see cref="MaterialId"/>) and advances the stage. Returns the completion bonus that became due.
        /// </summary>
        public long CompleteStage(long[] shipped)
        {
            if (AllComplete) throw new InvalidOperationException("Keine offene Stufe.");
            if (shipped == null || shipped.Length != delivered.Length) throw new ArgumentException("Ungültige Ladung.", nameof(shipped));
            for (int i = 0; i < delivered.Length; i++)
            {
                if (shipped[i] < 0) throw new ArgumentOutOfRangeException(nameof(shipped));
                delivered[i] = checked(delivered[i] + shipped[i]);
            }
            Completed++;
            long bonus = 0;
            while (Rewarded < Completed) bonus += program.Contracts[Rewarded++].BonusCredits;
            return bonus;
        }

        /// <summary>Restores totals and stage from a save. <paramref name="rewarded"/> must not exceed the stage.</summary>
        public void Restore(long[] deliveredByMaterial, int completed, int rewarded)
        {
            if (deliveredByMaterial == null || deliveredByMaterial.Length != delivered.Length)
                throw new ArgumentException("Ungültige Liefermengen.", nameof(deliveredByMaterial));
            if (completed < 0 || completed > Count) throw new ArgumentOutOfRangeException(nameof(completed));
            if (rewarded < 0 || rewarded > completed) throw new ArgumentOutOfRangeException(nameof(rewarded));
            for (int i = 0; i < delivered.Length; i++)
            {
                if (deliveredByMaterial[i] < 0) throw new ArgumentOutOfRangeException(nameof(deliveredByMaterial));
                delivered[i] = deliveredByMaterial[i];
            }
            Completed = completed;
            Rewarded = rewarded;
        }

        public long[] CaptureDelivered() => (long[])delivered.Clone();

        /// <summary>
        /// Saves before version 31 derived the stage from the totals: every delivered cm³ was assigned to at most one
        /// contract, in contract order, and a contract consumed exactly its minimum amounts. Returns the number of
        /// contracts those totals completed. Migration only.
        /// </summary>
        public static int CountCompleted(FreightProgram program, long[] deliveredByMaterial) =>
            LegacyCount(program, deliveredByMaterial, null);

        /// <summary>
        /// As <see cref="CountCompleted"/>; <paramref name="unassigned"/> receives what the completed contracts left over
        /// per material (the part of it the next contract asks for was its progress). Migration only.
        /// </summary>
        public static int LegacyCount(FreightProgram program, long[] deliveredByMaterial, long[] unassigned)
        {
            if (program == null) throw new ArgumentNullException(nameof(program));
            if (deliveredByMaterial == null || deliveredByMaterial.Length != HarvestInventory.MaterialSlots)
                throw new ArgumentException("Ungültige Liefermengen.", nameof(deliveredByMaterial));
            unassigned ??= new long[HarvestInventory.MaterialSlots];
            if (unassigned.Length != deliveredByMaterial.Length) throw new ArgumentException("Ungültiger Puffer.", nameof(unassigned));
            for (int i = 0; i < unassigned.Length; i++)
            {
                if (deliveredByMaterial[i] < 0) throw new ArgumentOutOfRangeException(nameof(deliveredByMaterial));
                unassigned[i] = deliveredByMaterial[i];
            }
            int completed = 0;
            var contracts = program.Contracts;
            for (int c = 0; c < contracts.Count; c++)
            {
                var requirements = contracts[c].Requirements;
                for (int i = 0; i < requirements.Count; i++)
                    if (unassigned[(int)requirements[i].Material] < requirements[i].Volume) return completed;
                for (int i = 0; i < requirements.Count; i++)
                    unassigned[(int)requirements[i].Material] -= requirements[i].Volume;
                completed++;
            }
            return completed;
        }
    }
}
