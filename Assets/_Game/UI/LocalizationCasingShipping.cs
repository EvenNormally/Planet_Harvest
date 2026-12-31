using System.Collections.Generic;

namespace PlanetHarvest.UI
{
    public static partial class Localization
    {
        /// <summary>
        /// New texts of the "Gehäuse" look (ENTSCHEIDUNGEN.md #594 ff.) for the loading stand of the cannon. German is the authoring
        /// language.
        /// </summary>
        private static readonly Dictionary<string, (string de, string en)> CasingShippingTexts = new Dictionary<string, (string, string)>
        {
            // Head of the window and the running stage.
            ["ship.place"] = ("Orbitalkanone · Stufe {0} von {1}", "Orbital cannon · stage {0} of {1}"),
            ["ship.placeDone"] = ("Orbitalkanone · alle Stufen geliefert", "Orbital cannon · every stage delivered"),
            ["ship.stage"] = ("Stufe {0}", "Stage {0}"),
            ["ship.inBarrel"] = ("{0} von {1} Kapseln im Rohr", "{0} of {1} capsules in the barrel"),
            ["ship.doneHint"] = ("Weitere Lieferungen werden sofort verkauft.", "Further deliveries are sold on the spot."),
            // The ring of containers and the barrel.
            ["ship.ring"] = ("Kapseln der Stufe", "Stage capsules"),
            ["ship.load"] = ("{0} / {1} m³", "{0} / {1} m³"),
            ["ship.locked"] = ("Verschlossen · wird sofort verkauft", "Closed · sold on the spot"),
            ["ship.barrel"] = ("Kanone", "Cannon"),
            // Key figures.
            ["ship.payName"] = ("Fracht", "Freight"),
            ["ship.bonusName"] = ("Bonus", "Bonus"),
            ["ship.gain"] = ("+{0} Cr", "+{0} Cr"),
            ["ship.soldName"] = ("Sofortverkauf", "Sold on the spot"),
            ["ship.soldValue"] = ("{0} Cr für {1} m³", "{0} Cr for {1} m³"),
        };
    }
}
