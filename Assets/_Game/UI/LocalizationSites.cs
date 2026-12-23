using System.Collections.Generic;

namespace PlanetHarvest.UI
{
    public static partial class Localization
    {
        /// <summary>Texts of the excavation sites (buried ruins of the coast civilisation). German is the authoring language.</summary>
        private static readonly Dictionary<string, (string de, string en)> SiteTexts = new Dictionary<string, (string, string)>
        {
            ["site.freed"] = ("Freigelegt: {0}  ·  +{1} Credits", "Dug free: {0}  ·  +{1} credits"),
            ["site.cityFreed"] = ("Ganze Stadt freigelegt: {0}  ·  +{1} Credits, {2} Dynamit für jeden", "Whole city dug free: {0}  ·  +{1} credits, {2} dynamite for everyone"),
            ["site.dig"] = ("Grabung: {0}", "Dig: {0}"),
            ["site.percent"] = ("{0} %", "{0}%"),
            ["site.counting"] = ("wird vermessen", "being surveyed"),
            ["site.digHint"] = ("Erde rund um das Bauwerk und im Inneren abtragen", "Remove the earth around and inside the building"),
            ["site.done"] = ("Freigelegt", "Dug free"),
            ["site.open"] = ("Noch verschüttet", "Still buried"),
            ["site.cityState"] = ("{0}  ·  {1} von {2} freigelegt", "{0}  ·  {1} of {2} dug free"),
            ["site.mapGroup"] = ("{0} Grabungsstätten", "{0} excavation sites"),
            // Groups of the baked world
            ["site.group.Hafenstadt"] = ("Hafenstadt", "Harbour city"),
            ["site.group.Schleusenstadt"] = ("Schleusenstadt", "Lock city"),
            ["site.group.Hochstadt"] = ("Hochstadt", "High town"),
            ["site.group.Wildnis"] = ("Wildnis", "Wilderness"),
            // Ruins by model
            ["site.model.Harbor_Lighthouse"] = ("Leuchtturm", "Lighthouse"),
            ["site.model.Harbor_TowerHouse"] = ("Turmhaus", "Tower house"),
            ["site.model.Harbor_Warehouse"] = ("Lagerhaus", "Warehouse"),
            ["site.model.Harbor_MarketHall"] = ("Markthalle", "Market hall"),
            ["site.model.Harbor_House_A"] = ("Fischerhaus", "Fisher's house"),
            ["site.model.Harbor_House_B"] = ("Kapitänshaus", "Captain's house"),
            ["site.model.Harbor_Quay"] = ("Kaimauer", "Quay wall"),
            ["site.model.Harbor_Crane"] = ("Hafenkran", "Harbour crane"),
            ["site.model.Harbor_ShipHull"] = ("Schiffsrumpf", "Ship's hull"),
            ["site.model.Harbor_Gate"] = ("Hafentor", "Harbour gate"),
            ["site.model.Harbor_Workshop"] = ("Bootswerkstatt", "Boat workshop"),
            ["site.model.Lock_Chamber"] = ("Schleusenkammer", "Lock chamber"),
            ["site.model.Lock_Gate"] = ("Schleusentor", "Lock gate"),
            ["site.model.Lock_ControlTower"] = ("Schleusenturm", "Lock control tower"),
            ["site.model.Lock_Aqueduct"] = ("Aquädukt", "Aqueduct"),
            ["site.model.Lock_PumpHouse"] = ("Pumpenhaus", "Pump house"),
            ["site.model.Lock_Stairs"] = ("Schleusentreppe", "Lock stairs"),
            ["site.model.Lock_TerraceHouse_A"] = ("Terrassenhaus", "Terrace house"),
            ["site.model.Lock_TerraceHouse_B"] = ("Hohes Terrassenhaus", "Tall terrace house"),
            ["site.model.Lock_Wall"] = ("Schleusenmauer", "Lock wall"),
            ["site.model.Lock_Portal"] = ("Kanalportal", "Canal portal"),
            ["site.model.Lock_Basin"] = ("Sammelbecken", "Holding basin"),
            ["site.model.High_Observatory"] = ("Sternwarte", "Observatory"),
            ["site.model.High_Temple"] = ("Tempel", "Temple"),
            ["site.model.High_Tower"] = ("Hochturm", "High tower"),
            ["site.model.High_House_A"] = ("Gelehrtenhaus", "Scholar's house"),
            ["site.model.High_House_B"] = ("Ratshaus", "Council house"),
            ["site.model.High_RingWall"] = ("Ringmauer", "Ring wall"),
            ["site.model.High_Stair"] = ("Hochtreppe", "High stairs"),
            ["site.model.High_Plaza"] = ("Platz der Sonnenuhr", "Sundial plaza"),
            ["site.model.High_Archive"] = ("Archiv", "Archive"),
            ["site.model.High_Gate"] = ("Hochtor", "High gate"),
            ["site.model.Wild_Watchtower"] = ("Wachturm", "Watchtower"),
            ["site.model.Wild_Shrine"] = ("Schrein", "Shrine"),
            ["site.model.Wild_AqueductRuin"] = ("Aquäduktrest", "Aqueduct ruin"),
            ["site.model.Wild_Waystone"] = ("Wegstein", "Waystone"),
            ["site.model.Wild_SignalTower"] = ("Signalturm", "Signal tower"),
            ["site.model.Wild_Cistern"] = ("Zisterne", "Cistern"),
        };
    }
}
