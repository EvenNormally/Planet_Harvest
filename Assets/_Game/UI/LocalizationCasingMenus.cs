using System.Collections.Generic;

namespace PlanetHarvest.UI
{
    public static partial class Localization
    {
        /// <summary>
        /// New texts of the "Gehäuse" look (ENTSCHEIDUNGEN.md #594 ff.) for the pause menu and settings. German is the authoring
        /// language.
        /// </summary>
        private static readonly Dictionary<string, (string de, string en)> CasingMenuTexts = new Dictionary<string, (string, string)>
        {
            // Pause menu: the page of the crew.
            ["pause.multiplayer"] = ("Mehrspieler", "Multiplayer"),
            ["pause.address"] = ("IP-Adresse des Hosts", "IP address of the host"),
            ["pause.hostKeeps"] = ("Der Spielstand liegt beim Host.", "The host keeps the save."),
            // Settings: the page of what is rarely changed.
            ["settings.advanced"] = ("Erweitert", "Advanced"),
        };
    }
}
