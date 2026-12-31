using System.Collections.Generic;

namespace PlanetHarvest.UI
{
    public static partial class Localization
    {
        /// <summary>
        /// New texts of the "Gehäuse" look (ENTSCHEIDUNGEN.md #594 ff.) for the inventory and build plan. German is the authoring
        /// language.
        /// </summary>
        private static readonly Dictionary<string, (string de, string en)> CasingInventoryTexts = new Dictionary<string, (string, string)>
        {
            ["inv.showAll"] = ("Alle", "All"),
            ["inv.showOres"] = ("Erze", "Ores"),
            ["inv.showLiquid"] = ("Flüssig", "Liquid"),
            ["inv.showOrganic"] = ("Bio", "Organic"),
            ["inv.collectedHeading"] = ("Gesammelte Ressourcen", "Collected resources"),
            ["inv.equipmentHeading"] = ("Ausrüstung", "Equipment"),
            ["inv.upgradesHeading"] = ("Aktive Upgrades", "Active upgrades"),
            ["inv.emptyHeading"] = ("Rucksack leer", "Backpack empty"),
            ["inv.ofCapacity"] = ("/ {0} m³", "/ {0} m³"),
        };
    }
}
