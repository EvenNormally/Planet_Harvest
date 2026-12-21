using System.Collections.Generic;
using PlanetHarvest.Buildings;

namespace PlanetHarvest.TestWorld
{
    /// <summary>
    /// What a station takes from the limits of the game (masts, buildings per kind, giant robots). The sum over all
    /// stations that stand at the same time must stay within them (pure, checked by a test and shown in the window).
    /// </summary>
    public sealed class StationBudget
    {
        /// <summary>Masts of all chains together (#74); the test world does not raise the limit.</summary>
        public const int MastLimit = BuildingCatalog.MastLimit;

        private readonly Dictionary<BuildingKind, int> buildings = new Dictionary<BuildingKind, int>();
        public int Masts { get; private set; }
        public int Chains { get; private set; }
        public IReadOnlyDictionary<BuildingKind, int> Buildings => buildings;

        public static StationBudget None => new StationBudget();

        public StationBudget Beam(int chains, int masts)
        {
            Chains += chains;
            Masts += masts;
            return this;
        }

        public StationBudget Build(BuildingKind kind, int count = 1)
        {
            buildings.TryGetValue(kind, out int have);
            buildings[kind] = have + count;
            return this;
        }

        public void Add(StationBudget other)
        {
            Beam(other.Chains, other.Masts);
            foreach (var pair in other.buildings) Build(pair.Key, pair.Value);
        }

        public int Of(BuildingKind kind) => buildings.TryGetValue(kind, out int count) ? count : 0;
    }
}
