using System.Collections.Generic;

namespace PlanetHarvest.UI
{
    public static partial class Localization
    {
        /// <summary>
        /// New texts of the "Gehäuse" look (ENTSCHEIDUNGEN.md #594 ff.) for the device faces: stores, tanks, pumps, hub, funnel. German is the authoring
        /// language.
        /// </summary>
        private static readonly Dictionary<string, (string de, string en)> CasingStoreTexts = new Dictionary<string, (string, string)>
        {
            // Ball tank: room that is left.
            ["store.free"] = ("Frei", "Free"),
        };
    }
}
