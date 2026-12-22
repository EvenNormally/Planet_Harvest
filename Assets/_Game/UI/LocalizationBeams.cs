using System.Collections.Generic;

namespace PlanetHarvest.UI
{
    public static partial class Localization
    {
        /// <summary>
        /// Texts of the directly linked beam network (ENTSCHEIDUNGEN.md #348 ff.): mast tool, free masts, sources and targets chosen by click. German is the authoring language.
        /// </summary>
        private static readonly Dictionary<string, (string de, string en)> BeamTexts = new Dictionary<string, (string, string)>
        {
            ["link.funnelByHand"] = ("Der Trichter wird nur von Hand befüllt · Kette mit einem Mast am Gebäude beginnen",
                "The hopper is filled by hand only · start the chain with a mast at the building"),
            ["link.needsMast"] = ("Erst einen Mast setzen", "Place a mast first"),
            ["beam.sourceTooFar"] = ("Zu weit vom Ausgang der Quelle ({0:0.#} m)", "Too far from the source's outlet ({0:0.#} m)"),
            ["beam.junctionFirst"] = ("Am ersten Mast geht kein Abzweig ab · nächsten Mast nehmen", "No branch at the first mast · use the next one"),
            // Mast tool: what the next click does.
            ["beam.toolIdle"] = ("Quelle, Mast oder Boden anvisieren", "Aim at a source, a mast or the ground"),
            ["beam.toolPlace"] = ("Mast setzen", "Place a mast"),
            ["beam.toolPlaceSource"] = ("Mast setzen · Quelle: {0}", "Place a mast · source: {0}"),
            ["beam.toolPlaceTarget"] = ("Mast setzen · Ziel: {0}", "Place a mast · target: {0}"),
            ["beam.toolPlaceToward"] = ("Mast setzen · bis {0} fehlen {1} m", "Place a mast · {1} m short of {0}"),
            ["beam.toolFunnel"] = ("Trichter setzen · von Hand befüllen", "Place the hopper · filled by hand"),
            ["beam.toolSource"] = ("Quelle: {0}", "Source: {0}"),
            ["beam.toolFeed"] = ("Quelle verbinden: {0}", "Link source: {0}"),
            ["beam.toolContinue"] = ("Kette fortsetzen", "Continue this chain"),
            ["beam.toolTarget"] = ("Ziel: {0}", "Target: {0}"),
            ["beam.toolWant"] = ("Ziel merken: {0}", "Remember target: {0}"),
            // Mast tool: what a click did.
            ["beam.toolSourceChosen"] = ("Quelle: {0} · jetzt den ersten Mast setzen", "Source: {0} · now place the first mast"),
            ["beam.toolWanted"] = ("Ziel: {0} · Masten bis dorthin setzen", "Target: {0} · place masts up to it"),
            ["beam.toolWantFirst"] = ("Ziel: {0} · zuerst Quelle oder Mast wählen", "Target: {0} · choose a source or a mast first"),
            ["beam.toolChainEnded"] = ("Kette beendet", "Chain ended"),
            // Key line of the mast tool without an open chain: {0} confirm, {1} cancel, {2} snap (chips), {3} on or off.
            ["build.hintMastFree"] = ("{0} Wählen oder setzen   {1} Bauen beenden   {2} Raster {3}", "{0} Choose or place   {1} Stop building   {2} Snap {3}"),
            // Key list: the world map has its own key.
            ["guide.map"] = ("Weltkarte", "World map"),
        };
    }
}
