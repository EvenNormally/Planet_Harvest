using System.Collections.Generic;

namespace PlanetHarvest.UI
{
    public static partial class Localization
    {
        /// <summary>
        /// New texts of the "Gehäuse" look (ENTSCHEIDUNGEN.md #594 ff.) for the device faces: drone sender, receiver, sorter, merger, junction, dock, mast. German is the authoring
        /// language.
        /// </summary>
        private static readonly Dictionary<string, (string de, string en)> CasingFlowTexts = new Dictionary<string, (string, string)>
        {
            // Drone sender
            ["courier.load"] = ("Ladung", "Load"),
            ["courier.material"] = ("Material", "Material"),
            ["courier.everything"] = ("Alles", "Everything"),
            ["courier.materialCount"] = ("{0} Materialien", "{0} materials"),
            ["courier.pick"] = ("Nur diese senden (keine Auswahl: alles)", "Send only these (none chosen: everything)"),
            ["courier.build"] = ("Empfänger bauen", "Build a receiver"),
            ["courier.nextStart"] = ("Nächster Start in {0} s", "Next start in {0} s"),
            // Drone receiver
            ["receiver.senders"] = ("Sender", "Senders"),
            ["receiver.flying"] = ("Drohnen", "Drones"),
            ["receiver.free"] = ("Freier Platz", "Free room"),
            ["receiver.none"] = ("Kein Sender", "No sender"),
            // Mast
            ["mast.linkStart"] = ("Start verbinden", "Link a source"),
            ["mast.cutStart"] = ("Quelle lösen", "Unlink the source"),
            ["mast.linkTarget"] = ("Ziel verbinden", "Link a target"),
            ["mast.cutTarget"] = ("Ziel lösen", "Unlink the target"),
            ["mast.sourcesOpen"] = ("Quellen ({0})", "Sources ({0})"),
        };
    }
}
