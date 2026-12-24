using System;
using PlanetHarvest.Mining;

namespace PlanetHarvest.Progression
{
    /// <summary>
    /// The stage list saves up to version 32 were written with (18 stages), frozen in code. Those saves store or derive a
    /// bare stage index, so every migration step up to version 32 has to count with this list and never with the contract
    /// asset, which changes. <see cref="StageAfterV32"/> then maps the index to the list of version 33
    /// (<see cref="StageGate"/>, 12 stages). Migration data only: never edit it, the next change of the list freezes the
    /// next program beside it.
    /// </summary>
    public static class LegacyProgram
    {
        /// <summary>Completed stages of the version 33 list by completed stages of the version 32 list (0 … 18).</summary>
        private static readonly int[] StagesV33 = { 0, 1, 1, 2, 3, 4, 4, 5, 5, 6, 7, 7, 8, 9, 10, 10, 11, 11, 12 };

        /// <summary>Stages of the version 32 list.</summary>
        public static int CountV32 => StagesV33.Length - 1;

        /// <summary>
        /// The program that saves up to version 32 refer to, with the materials of <paramref name="current"/>. Only the
        /// campaign was renumbered: any other program (pure tests) is its own predecessor and comes back unchanged.
        /// </summary>
        public static FreightProgram V32(FreightProgram current) =>
            IsCampaign(current) ? new FreightProgram(current.Materials, ContractsV32()) : current;

        /// <summary>True for the campaign of version 33: the stages of <see cref="StageGate.Ids"/> in their order.</summary>
        public static bool IsCampaign(FreightProgram program)
        {
            if (program == null || program.Contracts.Count != StageGate.Ids.Length) return false;
            for (int i = 0; i < StageGate.Ids.Length; i++)
                if (program.Contracts[i].Id != StageGate.Ids[i]) return false;
            return true;
        }

        /// <summary>
        /// Completed stages of the version 33 list for a save with <paramref name="completed"/> stages of the version 32
        /// list. Never decreasing, so "rewarded ≤ completed" survives the mapping.
        /// </summary>
        public static int StageAfterV32(int completed)
        {
            if ((uint)completed >= (uint)StagesV33.Length) throw new ArgumentOutOfRangeException(nameof(completed));
            return StagesV33[completed];
        }

        private static ContractSpec[] ContractsV32() => new[]
        {
            Stage("landevertrag", "Landevertrag", "Akt 1", 10, (MaterialId.Soil, 20), (MaterialId.Stone, 12)),
            Stage("tragwerk", "Tragwerk", "Akt 1", 15, (MaterialId.IronOre, 4), (MaterialId.Stone, 12)),
            Stage("stromleitungen", "Stromleitungen", "Akt 1", 20, (MaterialId.CopperOre, 5), (MaterialId.Soil, 10)),
            Stage("orbitalsensoren", "Orbitalsensoren", "Akt 1", 30, (MaterialId.Quartz, 3), (MaterialId.CopperOre, 2)),
            Stage("lastenlift", "Lastenlift", "Akt 2", 40, (MaterialId.Stone, 60), (MaterialId.IronOre, 8)),
            Stage("sortierhalle", "Sortierhalle", "Akt 2", 50, (MaterialId.Soil, 40), (MaterialId.CopperOre, 6), (MaterialId.Stone, 30)),
            Stage("kuehlkreislauf", "Kühlkreislauf", "Akt 3", 60, (MaterialId.Water, 20), (MaterialId.IronOre, 6)),
            Stage("biolabor", "Biolabor", "Akt 3", 70, (MaterialId.Water, 20), (MaterialId.Biomass, 10), (MaterialId.CopperOre, 4)),
            Stage("kristallresonator", "Kristallresonator", "Akt 3", 100, (MaterialId.Crystal, 6), (MaterialId.Quartz, 4)),
            Stage("titantraeger", "Titanträger", "Akt 4", 120, (MaterialId.Titanium, 8), (MaterialId.Stone, 30)),
            Stage("quarzlinsen", "Quarzlinsen", "Akt 4", 140, (MaterialId.Quartz, 6), (MaterialId.Crystal, 4)),
            Stage("industriehalle", "Industriehalle", "Akt 4", 180, (MaterialId.Titanium, 12), (MaterialId.IronOre, 10), (MaterialId.CopperOre, 6)),
            Stage("goldkontakte", "Goldkontakte", "Akt 5", 400, (MaterialId.Gold, 300), (MaterialId.CopperOre, 1500)),
            Stage("alienlegierung", "Alien-Legierung", "Akt 5", 600, (MaterialId.AlienAlloy, 500), (MaterialId.Titanium, 1500)),
            Stage("orbitalring", "Orbitalring", "Akt 5", 900, (MaterialId.Stone, 60000), (MaterialId.IronOre, 8000), (MaterialId.Titanium, 3000)),
            Stage("kernbohrung", "Kernbohrung", "Akt 6", 1500, (MaterialId.CoreMaterial, 200), (MaterialId.AlienAlloy, 600)),
            Stage("planetenschale", "Planetenschale", "Akt 6", 2500, (MaterialId.Stone, 400000), (MaterialId.Soil, 150000)),
            Stage("letzte_lieferung", "Letzte Lieferung", "Akt 6", 5000, (MaterialId.CoreMaterial, 3000), (MaterialId.Gold, 2000), (MaterialId.Crystal, 1200))
        };

        private static ContractSpec Stage(string id, string title, string act, int bonus, params (MaterialId material, int cubicMetres)[] needs)
        {
            var requirements = new MaterialRequirement[needs.Length];
            for (int i = 0; i < needs.Length; i++) requirements[i] = new MaterialRequirement(needs[i].material, needs[i].cubicMetres);
            return new ContractSpec(id, title, act, bonus, requirements);
        }
    }
}
