using System;
using PlanetHarvest.Mining;

namespace PlanetHarvest.Progression
{
    /// <summary>
    /// The sea is emptied in stages of the cannon (ENTSCHEIDUNGEN.md #490): "Erste Ebbe", "Große Ebbe" and "Trockenes
    /// Meer" each ask for a share of it, and the crew may draw from the sea only what the stages up to the running one
    /// ask for. So the sea cannot be sold off before a stage needs it, and its level drops step by step with the
    /// campaign. Lakes are not part of the plan. Pure: host, guest and loading derive the limit from the stage and the
    /// program, nothing is saved or sent for it.
    /// </summary>
    public static class SeaPlan
    {
        /// <summary>
        /// Share the crew may draw beyond what the sea stages so far ask for: water that seeps away on the way (a tank
        /// taken down, a backpack emptied elsewhere) must not leave a stage short. The surplus is sold like any other.
        /// </summary>
        public const double Slack = .02;

        /// <summary>Contract ids of the sea stages, in order.</summary>
        public static readonly string[] StageIds =
            { StageGate.Ids[StageGate.FirstEbb - 1], StageGate.Ids[StageGate.GreatEbb - 1], StageGate.Ids[StageGate.DrySea - 1] };

        public static bool IsSeaStage(ContractSpec contract)
        {
            if (contract == null) return false;
            for (int i = 0; i < StageIds.Length; i++)
                if (contract.Id == StageIds[i]) return true;
            return false;
        }

        /// <summary>Water (cm³) a stage asks for.</summary>
        public static long WaterOf(ContractSpec contract)
        {
            if (contract == null) return 0;
            var requirements = contract.Requirements;
            for (int i = 0; i < requirements.Count; i++)
                if (requirements[i].Material == MaterialId.Water) return requirements[i].Volume;
            return 0;
        }

        /// <summary>
        /// Volume (cm³) the crew may have drawn from the sea in total after <paramref name="completed"/> stages: what the
        /// finished sea stages and the running one ask for, plus <see cref="Slack"/>. Everything once no sea stage lies
        /// ahead any more (the last one runs or is done), and in programs without sea stages.
        /// </summary>
        public static long Allowance(FreightProgram program, int completed, long seaCapacity)
        {
            if (program == null || seaCapacity <= 0) return Math.Max(0, seaCapacity);
            var contracts = program.Contracts;
            long sum = 0;
            bool ahead = false;
            for (int i = 0; i < contracts.Count; i++)
            {
                if (!IsSeaStage(contracts[i])) continue;
                if (i <= completed) sum += WaterOf(contracts[i]);
                else ahead = true;
            }
            return ahead ? Math.Min(seaCapacity, sum + (long)(sum * Slack)) : seaCapacity;
        }

        /// <summary>Volume (cm³) that has to stay in the sea for the stages still ahead.</summary>
        public static long Reserve(FreightProgram program, int completed, long seaCapacity) =>
            Math.Max(0, seaCapacity - Allowance(program, completed, seaCapacity));

        /// <summary>
        /// Share of the sea (0 … 1) that is left when the allowance is used up: the water line the running stage ends at.
        /// </summary>
        public static double TargetFill(FreightProgram program, int completed, long seaCapacity) =>
            seaCapacity > 0 ? (double)Reserve(program, completed, seaCapacity) / seaCapacity : 0;

        /// <summary>Index (0-based) of the next sea stage from <paramref name="completed"/> on, or -1.</summary>
        public static int NextStage(FreightProgram program, int completed)
        {
            if (program == null) return -1;
            var contracts = program.Contracts;
            for (int i = Math.Max(0, completed); i < contracts.Count; i++)
                if (IsSeaStage(contracts[i])) return i;
            return -1;
        }
    }
}
