using System.Collections.Generic;

namespace PlanetHarvest.UI
{
    public static partial class Localization
    {
        /// <summary>
        /// New texts of the "Gehäuse" look (ENTSCHEIDUNGEN.md #594 ff.) for the device faces: robots, workshop, collector, survey, hangar, teleporter, plain face, guide. German is the authoring
        /// language.
        /// </summary>
        private static readonly Dictionary<string, (string de, string en)> CasingWorkTexts = new Dictionary<string, (string, string)>
        {
            // One robot: its filter, and how deep it is.
            ["works.filter.title"] = ("Nur diese abbauen (leer: alles)", "Mine only these (none: all)"),
            ["works.filter.all"] = ("alles", "everything"),
            ["works.filter.some"] = ("{0} Materialien", "{0} materials"),
            ["works.depth"] = ("{0} / {1} m", "{0} / {1} m"),
            // Workshop.
            ["works.order"] = ("Bestellen", "Order"),
            // Collection drone station, hangar.
            ["works.collector.material"] = ("Welches Material abholen?", "Collect which material?"),
            ["works.drones"] = ("Drohnen unterwegs", "Drones under way"),
            ["works.drones.value"] = ("{0} / {1} · {2} m/s", "{0} / {1} · {2} m/s"),
            ["works.share"] = ("{0} / {1}", "{0} / {1}"),
            ["hangar.job"] = ("Bergung", "Salvage"),
            ["hangar.none"] = ("Kein Auftrag", "No assignment"),
            ["hangar.capsule"] = ("Frachtkapsel", "Salvage capsule"),
            ["hangar.unknown"] = ("–", "–"),
            // Survey station.
            ["works.survey.distance"] = ("Von der Station", "From station"),
            ["works.survey.rest"] = ("Vorkommen", "Deposit"),
        };
    }
}
