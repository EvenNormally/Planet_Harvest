using System.Collections.Generic;

namespace PlanetHarvest.UI
{
    public static partial class Localization
    {
        /// <summary>
        /// Texts of the world map (ENTSCHEIDUNGEN.md #348 ff.): globe, legend, markers and the side column. German is the authoring language.
        /// </summary>
        private static readonly Dictionary<string, (string de, string en)> MapTexts = new Dictionary<string, (string, string)>
        {
            ["map.title"] = ("Weltkarte", "World map"),
            // The bound controls come in as arguments (InputHints).
            ["map.keys"] = ("{0} Drehen   {1} Zoom   {2} Öffnen   {4} Rucksack   {3} Schließen", "{0} Turn   {1} Zoom   {2} Open   {4} Backpack   {3} Close"),
            ["map.toMe"] = ("Zu mir", "To me"),
            ["map.refresh"] = ("Neu aufnehmen", "New snapshot"),
            ["map.legend"] = ("Strahlen", "Beams"),
            ["map.problems"] = ("Probleme ({0})", "Problems ({0})"),
            // Info card
            ["map.group"] = ("{0} Objekte", "{0} objects"),
            ["map.groupHint"] = ("Liegen dicht beieinander", "Close together"),
            ["map.elevator"] = ("Orbitalkanone", "Orbital cannon"),
            ["map.elevatorState"] = ("Schießt jede Stufe in den Orbit", "Shoots every stage into orbit"),
            ["map.driven"] = ("Gefahren von {0}", "Driven by {0}"),
            ["map.parked"] = ("Steht bereit", "Ready to ride"),
            ["map.mate"] = ("Crewmitglied", "Crew member"),
            ["map.self"] = ("Du", "You"),
            ["map.selfState"] = ("Dein Standort", "Your position"),
        };
    }
}
