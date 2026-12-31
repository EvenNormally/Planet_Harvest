using System.Collections.Generic;

namespace PlanetHarvest.UI
{
    public static partial class Localization
    {
        /// <summary>
        /// Texts of the building blocks of the "Gehäuse" look (ENTSCHEIDUNGEN.md #594 ff.): lists, pages inside a window,
        /// the menu behind "more". German is the authoring language.
        /// </summary>
        private static readonly Dictionary<string, (string de, string en)> CasingTexts = new Dictionary<string, (string, string)>
        {
            // Page that picks from a list.
            ["pick.selected"] = ("{0} ausgewählt", "{0} selected"),
            ["pick.none"] = ("Nichts ausgewählt", "Nothing selected"),
            ["pick.reset"] = ("Zurücksetzen", "Reset"),
            ["pick.apply"] = ("Übernehmen", "Apply"),
            ["pick.cancel"] = ("Abbrechen", "Cancel"),
            ["pick.back"] = ("Zurück", "Back"),
            // The menu behind the three dots of a window.
            ["menu.more"] = ("Mehr", "More"),
            ["menu.move"] = ("Versetzen", "Move"),
            ["menu.demolish"] = ("Abbauen", "Demolish"),
            ["menu.help"] = ("So geht's", "How it works"),
            ["menu.helpBack"] = ("Anleitung schließen", "Close the guide"),
            // Head of a device window.
            ["head.upgrade"] = ("Aufwerten", "Upgrade"),
        };
    }
}
