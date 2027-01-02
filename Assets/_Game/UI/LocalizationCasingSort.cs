using System.Collections.Generic;

namespace PlanetHarvest.UI
{
    public static partial class Localization
    {
        /// <summary>
        /// New texts of the "Gehäuse" look (ENTSCHEIDUNGEN.md #594 ff.) for the device faces: sorter, merger, junction
        /// mast, cargo dock and stores. German is the authoring language.
        /// </summary>
        private static readonly Dictionary<string, (string de, string en)> CasingSortTexts = new Dictionary<string, (string, string)>
        {
            ["flow.a"] = ("A", "A"),
            ["flow.b"] = ("B", "B"),
            ["flow.c"] = ("C", "C"),
            ["flow.d"] = ("D", "D"),
            ["sorter.precedence"] = ("Priorität", "Priority"),
            ["sorter.equal"] = ("Alles gleich", "All equal"),
            ["sorter.materials"] = ("{0} Materialien", "{0} materials"),
            ["sorter.pick"] = ("Materialien für Ausgang {0}", "Materials for outlet {0}"),
            ["sorter.halves"] = ("50 : 50", "50 : 50"),
            ["sorter.thirds"] = ("1 : 1 : 1", "1 : 1 : 1"),
            ["merger.free"] = ("Eingang frei", "Inlet free"),
            ["storage.editLimits"] = ("Grenzwerte einstellen", "Set limits"),
            ["dock.cargo"] = ("Material", "Material"),
            ["dock.all"] = ("Alle Materialien", "All materials"),
        };
    }
}
