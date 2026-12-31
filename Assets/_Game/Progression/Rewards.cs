using PlanetHarvest.Art;

namespace PlanetHarvest.Progression
{
    /// <summary>
    /// What an achievement puts into the wardrobe of this player: looks only, never credits or material. Derived from the
    /// achievements of the profile, so there is nothing to save and nothing to send.
    /// </summary>
    public static class Rewards
    {
        /// <summary>The achievement behind a building palette; false for the ones everybody has.</summary>
        public static bool Needs(BuildingColours colours, out AchievementId id)
        {
            switch (colours)
            {
                case BuildingColours.Halfway: id = AchievementId.Half; return true;
                case BuildingColours.SeaFloor: id = AchievementId.AllSeaFinds; return true;
                case BuildingColours.Heart: id = AchievementId.Finale; return true;
                default: id = default; return false;
            }
        }

        public static bool Unlocked(BuildingColours colours) => !Needs(colours, out var id) || AchievementMemory.Current.Has(id);

        /// <summary>Palette an achievement brings; false when it brings none.</summary>
        public static bool PaletteOf(AchievementId id, out BuildingColours colours)
        {
            for (int i = 0; i < BuildingPalette.Count; i++)
            {
                colours = (BuildingColours)i;
                if (Needs(colours, out var needed) && needed == id) return true;
            }
            colours = BuildingPalette.Default;
            return false;
        }

        private static readonly AchievementId[] FaceDeeds = { AchievementId.FirstCity, AchievementId.AllCities, AchievementId.AllSites };

        /// <summary>The achievement behind a face of <see cref="Characters.FaceTemplates.Earned"/> (same order).</summary>
        public static AchievementId FaceDeed(int face) => FaceDeeds[face];
        public static bool FaceUnlocked(int face) => AchievementMemory.Current.Has(FaceDeeds[face]);

        /// <summary>Face an achievement brings; null when it brings none.</summary>
        public static Characters.FaceTemplates.Template FaceOf(AchievementId id)
        {
            int at = System.Array.IndexOf(FaceDeeds, id);
            return at >= 0 ? Characters.FaceTemplates.Earned[at] : null;
        }
    }
}
