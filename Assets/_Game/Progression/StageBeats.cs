using PlanetHarvest.Mining;

namespace PlanetHarvest.Progression
{
    public enum BeatKind
    {
        None = 0,
        /// <summary>A material of the stage is complete, others are still missing.</summary>
        MaterialFull = 1,
        /// <summary>The last material is complete: the stage can be fired.</summary>
        AllFull = 2,
        /// <summary>A quarter of a large stage is filled.</summary>
        Quarter = 3
    }

    /// <summary>What just happened on the way to the next shot.</summary>
    public readonly struct StageBeat
    {
        public readonly BeatKind Kind;
        public readonly MaterialId Material;
        /// <summary>Materials still missing, and how many the stage has.</summary>
        public readonly int Open, Total;
        /// <summary>25, 50 or 75.</summary>
        public readonly int Percent;

        public StageBeat(BeatKind kind, MaterialId material, int open, int total, int percent)
        {
            Kind = kind;
            Material = material;
            Open = open;
            Total = total;
            Percent = percent;
        }
    }

    /// <summary>
    /// The moments between two shots: a container is full, and on the long stages (1,000 m³ and more, and those that drain
    /// the sea) every quarter. Compares the freight of now with the freight of the last look, so every machine finds the
    /// same moments in its own state; the first look at a stage and everything after <see cref="Reset"/> is silent. Pure,
    /// allocates nothing.
    /// </summary>
    public sealed class StageBeats
    {
        /// <summary>Stages from this size on also count quarters (m³).</summary>
        public const int LongStage = 1000;

        private int stage = -1, full, quarter;

        /// <summary>Forgets the stage: the next look only takes over (a loaded or joined world).</summary>
        public void Reset() => stage = -1;

        /// <summary>True when something happened since the last look; the more important one if several did.</summary>
        public bool Look(EarthFreight freight, out StageBeat beat)
        {
            beat = default;
            var contract = freight?.Contracts.Current;
            // While the shot flies the containers are empty, but the stage is not done yet.
            if (contract == null || freight.ShotFlying) return false;
            var requirements = contract.Requirements;
            int nowFull = 0, count = 0;
            long progress = 0;
            for (int i = 0; i < requirements.Count; i++)
            {
                var requirement = requirements[i];
                long delivered = freight.StageProgress(requirement.Material);
                progress += delivered < requirement.Volume ? delivered : requirement.Volume;
                if (delivered < requirement.Volume) continue;
                nowFull |= 1 << i;
                count++;
            }
            int nowQuarter = HasQuarters(contract) ? (int)(progress * 4 / contract.RequiredVolume) : 0;
            bool fresh = stage != freight.CompletedContracts;
            int before = full, quarterBefore = quarter;
            stage = freight.CompletedContracts;
            full = nowFull;
            quarter = nowQuarter;
            if (fresh) return false;
            int added = nowFull & ~before;
            if (added != 0)
            {
                int index = 0;
                // Several at once (an arrival of a chain): the last one in the order of the contract is named.
                for (int i = 0; i < requirements.Count; i++) if ((added & 1 << i) != 0) index = i;
                int open = requirements.Count - count;
                beat = new StageBeat(open == 0 ? BeatKind.AllFull : BeatKind.MaterialFull, requirements[index].Material, open, requirements.Count, 0);
                return true;
            }
            if (nowQuarter <= quarterBefore || nowQuarter > 3) return false;
            beat = new StageBeat(BeatKind.Quarter, MaterialId.None, requirements.Count - count, requirements.Count, nowQuarter * 25);
            return true;
        }

        public static bool HasQuarters(ContractSpec contract) =>
            contract != null && (contract.RequiredVolume >= LongStage * HarvestInventory.CubicMetre || SeaPlan.IsSeaStage(contract));
    }
}
