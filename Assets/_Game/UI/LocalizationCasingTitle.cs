using System.Collections.Generic;

namespace PlanetHarvest.UI
{
    public static partial class Localization
    {
        /// <summary>
        /// New texts of the "Gehäuse" look (ENTSCHEIDUNGEN.md #594 ff.) for the title screen and lobby cards. German is the authoring
        /// language.
        /// </summary>
        private static readonly Dictionary<string, (string de, string en)> CasingTitleTexts = new Dictionary<string, (string, string)>
        {
            // The yellow key on a card of the slot page (a used slot shows "title.continue").
            ["title.start"] = ("Starten", "Start"),
            ["title.openLobby"] = ("Lobby öffnen", "Open lobby"),
            // Start question of the lobby room: the slot that was chosen on the title holds a save ("title.slotEmpty" when not).
            ["lobby.slotUsed"] = ("Spielstand vorhanden", "Save found"),
        };
    }
}
