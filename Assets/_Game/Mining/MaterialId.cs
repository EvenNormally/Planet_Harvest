namespace PlanetHarvest.Mining
{
    /// <summary>Stable material keys. The numeric values are save and network data: append, never renumber.</summary>
    public enum MaterialId
    {
        None = 0,
        Regolith = 1,
        Stone = 2,
        Soil = 3,
        IronOre = 4,
        CopperOre = 5,
        Quartz = 6,
        /// <summary>Pumped from finite reservoirs, not part of the voxel terrain.</summary>
        Water = 7,
        /// <summary>Harvested from plants, not part of the voxel terrain.</summary>
        Biomass = 8,
        /// <summary>Glowing crystals lining the crystal cave.</summary>
        Crystal = 9,
        /// <summary>Gold veins in the deep rock zone (from 42 m depth, <c>EarthPlanetField.GoldDepth</c>).</summary>
        Gold = 10,
        /// <summary>Titanium seams in the rock zone (from 28 m depth, <c>EarthPlanetField.TitaniumDepth</c>).</summary>
        Titanium = 11,
        /// <summary>Rare alien-alloy anomalies deep inside the planet.</summary>
        AlienAlloy = 12,
        /// <summary>Glowing core material at the planet centre.</summary>
        CoreMaterial = 13,
        /// <summary>
        /// Indestructible planet heart inside the core shell (radius EarthPlanetField.HeartRadius). Solid terrain, but no
        /// resource: it can never be mined, is not counted in the planet volume and has no inventory slot.
        /// </summary>
        PlanetHeart = 14
    }

    public static class HarvestMaterial
    {
        /// <summary>Display name in the current language.</summary>
        public static string Name(this MaterialId material) => UI.Localization.Data(material.GermanName());

        /// <summary>Authored (German) name, the key for translations.</summary>
        public static string GermanName(this MaterialId material) => material switch
        {
            MaterialId.Regolith => "Regolith",
            MaterialId.Stone => "Stein",
            MaterialId.Soil => "Erde",
            MaterialId.IronOre => "Eisenerz",
            MaterialId.CopperOre => "Kupfererz",
            MaterialId.Quartz => "Quarz",
            MaterialId.Water => "Wasser",
            MaterialId.Biomass => "Biomasse",
            MaterialId.Crystal => "Kristall",
            MaterialId.Gold => "Gold",
            MaterialId.Titanium => "Titan",
            MaterialId.AlienAlloy => "Alien-Legierung",
            MaterialId.CoreMaterial => "Kernmaterial",
            MaterialId.PlanetHeart => "Planetenherz",
            _ => "Luft"
        };

        /// <summary>True for materials of the solid voxel planet, which define the global extraction quota (not the heart).</summary>
        public static bool IsTerrain(this MaterialId material) => (material >= MaterialId.Regolith && material <= MaterialId.Quartz)
            || material == MaterialId.Crystal || (material >= MaterialId.Gold && material <= MaterialId.CoreMaterial);
    }
}
