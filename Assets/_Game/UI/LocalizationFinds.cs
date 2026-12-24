using System.Collections.Generic;

namespace PlanetHarvest.UI
{
    public static partial class Localization
    {
        /// <summary>Texts of the landmarks on the sea floor. German is the authoring language.</summary>
        private static readonly Dictionary<string, (string de, string en)> FindTexts = new Dictionary<string, (string, string)>
        {
            ["find.discovered"] = ("Vom Meeresgrund aufgetaucht: {0}", "Emerged from the seabed: {0}"),
            ["find.unknown"] = ("Unbekannter Fund", "Unknown find"),
            ["find.unknownHint"] = ("Wasserstand senken, um ihn freizulegen", "Lower the water level to uncover it"),
            ["find.model.Sea_LeviathanRibs"] = ("Leviathan-Gerippe", "Leviathan skeleton"),
            ["find.about.Sea_LeviathanRibs"] = ("Rippen eines Riesen, der einst durch dieses Meer zog", "Ribs of a giant that once roamed this sea"),
            ["find.model.Sea_PearlShell"] = ("Perlmuschel", "Pearl shell"),
            ["find.about.Sea_PearlShell"] = ("Uralte Riesenmuschel, ihre Perle schimmert noch immer", "An ancient giant shell, its pearl still shimmering"),
            ["find.model.Sea_VentField"] = ("Schlotfeld", "Vent field"),
            ["find.about.Sea_VentField"] = ("Schlote, aus denen heißes Wasser vom Planetenkern strömte", "Chimneys where hot water rose from the planet's core"),
            ["find.model.Sea_TideOrgan"] = ("Gezeitenorgel", "Tide organ"),
            ["find.about.Sea_TideOrgan"] = ("Die Küstenbewohner ließen das Meer darauf spielen", "The coast people let the sea play it"),
            ["find.model.Sea_SunkenGate"] = ("Versunkenes Tor", "Sunken gate"),
            ["find.about.Sea_SunkenGate"] = ("Älter als die Städte an der Küste. Wohin es führte, weiß niemand", "Older than the cities on the coast. Nobody knows where it led"),
            ["find.model.Sea_ProbeWreck"] = ("Sondenwrack", "Probe wreck"),
            ["find.about.Sea_ProbeWreck"] = ("Jemand hat diesen Planeten lange vor uns erkundet", "Someone explored this planet long before us"),
        };
    }
}
