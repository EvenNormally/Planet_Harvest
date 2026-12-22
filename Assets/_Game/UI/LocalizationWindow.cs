using System.Collections.Generic;

namespace PlanetHarvest.UI
{
    public static partial class Localization
    {
        /// <summary>
        /// Texts of the device window without tabs (ENTSCHEIDUNGEN.md #348 ff.): action bar, footer lines and the faces of the devices. German is the authoring language.
        /// </summary>
        private static readonly Dictionary<string, (string de, string en)> WindowTexts = new Dictionary<string, (string, string)>
        {
            // Key line: key and action, key that closes.
            ["window.keys"] = ("{0} {1}   {2} Schließen", "{0} {1}   {2} Close"),
            ["window.close"] = ("{0} Schließen", "{0} Close"),
            // What a symbol of the action bar does.
            ["window.move"] = ("Versetzen, kostenlos", "Move, free of charge"),
            ["window.help"] = ("So geht's", "How it works"),
            ["window.back"] = ("Anleitung schließen", "Close the guide"),
            // Unit behind a big number: "12 / 400 m³".
            ["window.ofVolume"] = ("/ {0} m³", "/ {0} m³"),
            // --- faces: hangar, survey, mast
            ["hangar.of"] = ("/ {0}", "/ {0}"),
            ["hangar.out"] = ("Drohnen unterwegs", "Drones out"),
            ["hangar.volume"] = ("m³", "m³"),
            ["hangar.left"] = ("Rest der Insel", "Left of the island"),
            ["hangar.ready"] = ("Bereit", "Ready"),
            ["radar.north"] = ("N", "N"),
            ["radar.nearest"] = ("Nächster Fund", "Nearest find"),
            ["radar.marked"] = ("Markiert", "Marked"),
            ["radar.search"] = ("Sucht noch", "Searching"),
            ["radar.none"] = ("Nichts gefunden", "Nothing found"),
            ["radar.metre"] = ("m", "m"),
            ["radar.away"] = ("entfernt", "away"),
            ["mast.loop"] = ("Warteschleife", "Holding loop"),
            ["mast.free"] = ("frei", "free"),
            ["mast.more"] = ("+{0}", "+{0}"),
            ["mast.sources"] = ("Quellen", "Sources"),
            ["mast.rate"] = ("m³/min", "m³/min"),
            ["mast.ofRate"] = ("/ {0} m³/min", "/ {0} m³/min"),
            ["mast.atMost"] = ("höchstens", "at most"),
            ["mast.refund"] = ("Erstattet {0} Cr", "Refunds {0} Cr"),
            // --- faces: water
            ["face.water.volume"] = ("m³", "m³"),
            ["face.water.capacity"] = ("von {0:N0} m³", "of {0:N0} m³"),
            ["face.water.perMinute"] = ("m³/min", "m³/min"),
        };
    }
}
