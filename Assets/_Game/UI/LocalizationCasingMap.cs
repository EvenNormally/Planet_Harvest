using System.Collections.Generic;

namespace PlanetHarvest.UI
{
    public static partial class Localization
    {
        /// <summary>
        /// New texts of the "Gehäuse" look (ENTSCHEIDUNGEN.md #594 ff.) for the world map, guide page, minigame, ending, shader panel. German is the authoring
        /// language.
        /// </summary>
        private static readonly Dictionary<string, (string de, string en)> CasingMapTexts = new Dictionary<string, (string, string)>
        {
            ["map.all"] = ("Alle", "All"),
            ["mini.scoreName"] = ("Punkte", "Score"),
            ["mini.timeName"] = ("Zeit", "Time"),
            ["mini.newRound"] = ("Neue Runde", "New round"),
            ["look.groupCaption"] = ("Gruppe", "Group"),
            ["look.presets"] = ("Presets", "Presets"),
        };
    }
}
