using System.Collections.Generic;

namespace PlanetHarvest.UI
{
    public static partial class Localization
    {
        /// <summary>
        /// New texts of the "Gehäuse" look (ENTSCHEIDUNGEN.md #594 ff.) for the skills, upgrade room, teleport, wardrobe. German is the authoring
        /// language.
        /// </summary>
        private static readonly Dictionary<string, (string de, string en)> CasingStationTexts = new Dictionary<string, (string, string)>
        {
            // Captions shared by the skills and the upgrade room.
            ["upgrade.level"] = ("Stufe", "Level"),
            ["upgrade.price"] = ("Preis", "Price"),
            ["upgrade.now"] = ("Jetzt", "Now"),
            ["upgrade.next"] = ("Nächste Stufe", "Next level"),
            ["upgrade.effect"] = ("Wirkung", "Effect"),
            ["upgrade.about"] = ("Beschreibung", "Description"),
            // Skills.
            ["skill.keys"] = ("{0} Reiter   {1} Auswählen   {2} Schließen", "{0} Tabs   {1} Select   {2} Close"),
            // Teleporter destinations.
            ["teleport.travel"] = ("Reisen", "Travel"),
        };
    }
}
