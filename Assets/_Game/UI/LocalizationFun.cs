using System.Collections.Generic;

namespace PlanetHarvest.UI
{
    public static partial class Localization
    {
        /// <summary>
        /// Texts of the fun and the furniture (ENTSCHEIDUNGEN.md #543–#548): emotes, sitting, game tables, the furniture
        /// of a base and the doors, the gate and the window of the construction kit. German is the authoring language.
        /// </summary>
        private static readonly Dictionary<string, (string de, string en)> FunTexts = new Dictionary<string, (string, string)>
        {
            // Emote wheel
            ["emote.title"] = ("EMOTES", "EMOTES"),
            ["emote.wave"] = ("Winken", "Wave"),
            ["emote.cheer"] = ("Jubeln", "Cheer"),
            ["emote.dance"] = ("Tanzen", "Dance"),
            ["emote.clap"] = ("Klatschen", "Clap"),
            ["emote.highfive"] = ("High-Five", "High five"),
            ["emote.point"] = ("Zeigen", "Point"),
            ["emote.sit"] = ("Hinsetzen", "Sit down"),
            ["emote.shrug"] = ("Achselzucken", "Shrug"),
            ["emote.release"] = ("Loslassen spielt", "Release to play"),
            // appended to the hint of the lobby room, behind "mouse free"
            ["frame.lobbyEmote"] = (" · [{0}] Emotes", " · [{0}] Emotes"),

            // Key list and aim card
            ["guide.emote"] = ("Emotes", "Emotes"),
            ["guide.emoteEnd"] = ("Emote beenden", "End emote"),
            ["guide.sit"] = ("Hinsetzen", "Sit down"),
            ["guide.standUp"] = ("Aufstehen", "Stand up"),
            ["guide.playTable"] = ("Spielen", "Play"),
            ["guide.leaveTable"] = ("Tisch verlassen", "Leave the table"),
            ["guide.mallet"] = ("Schläger führen", "Move the mallet"),
            ["guide.rods"] = ("Stangen schieben", "Slide the rods"),
            ["guide.kick"] = ("Schießen", "Kick"),
            ["guide.nudge"] = ("{0} anstupsen", "Nudge {0}"),
            ["guide.highFive"] = ("High-Five", "High five"),
            ["guide.spot.mate"] = ("Crewmitglied", "Crew member"),
            ["guide.spot.handUp"] = ("Hebt die Hand", "Raises a hand"),
            ["guide.spot.seatFree"] = ("{0} von {1} Plätzen frei", "{0} of {1} seats free"),
            ["guide.spot.seatFull"] = ("Besetzt", "Taken"),
            ["guide.spot.tableFree"] = ("Bis {0} Punkte · allein gegen den Tisch oder zu zweit", "First to {0} · alone against the table or with a friend"),
            ["guide.spot.tableRunning"] = ("Spiel läuft · {0} : {1}", "Game running · {0} : {1}"),
            ["guide.spot.trampoline"] = ("Draufspringen", "Jump on it"),
            ["fun.seatTaken"] = ("Hier sitzt schon jemand.", "Somebody is sitting here already."),
            ["fun.tableFull"] = ("Beide Seiten sind besetzt.", "Both sides are taken."),
            ["fun.table.score"] = ("{0} : {1}", "{0} : {1}"),

            // Furniture (build plan, tab "Einrichtung")
            ["building.category.furnishing"] = ("Einrichtung", "Furnishing"),
            ["building.bench"] = ("Sitzbank", "Bench"),
            ["building.bench.purpose"] = ("Zwei Plätze zum Hinsetzen", "Two places to sit down"),
            ["building.armchair"] = ("Sessel", "Armchair"),
            ["building.armchair.purpose"] = ("Ein bequemer Platz mit Aussicht", "A comfortable seat with a view"),
            ["building.table"] = ("Tisch", "Table"),
            ["building.table.purpose"] = ("Gehört zwischen zwei Bänke", "Belongs between two benches"),
            ["building.plantpot"] = ("Farn im Kübel", "Potted fern"),
            ["building.plantpot.purpose"] = ("Etwas Grün für die Basis", "Some green for the base"),
            ["building.planttree"] = ("Bäumchen im Kübel", "Potted tree"),
            ["building.planttree.purpose"] = ("Ein kleiner Baum, der nie gefällt wird", "A small tree nobody will ever fell"),
            ["building.flowerbed"] = ("Leuchtblumen", "Glow flowers"),
            ["building.flowerbed.purpose"] = ("Ein Kasten Blumen, die im Dunkeln glimmen", "A planter of flowers that glow in the dark"),
            ["building.lamp"] = ("Stehlampe", "Floor lamp"),
            ["building.lamp.purpose"] = ("Ein warmer Schein für den Feierabend", "A warm glow after the shift"),
            ["building.trampoline"] = ("Trampolin", "Trampoline"),
            ["building.trampoline.purpose"] = ("Wirft jeden hoch, der darauf landet", "Throws up whoever lands on it"),
            ["building.airhockey"] = ("Airhockey-Tisch", "Air hockey table"),
            ["building.airhockey.purpose"] = ("Spiel für zwei, allein gegen den Tisch", "A game for two, or alone against the table"),
            ["building.foosball"] = ("Tischkicker", "Table football"),
            ["building.foosball.purpose"] = ("Spiel für zwei, allein gegen den Tisch", "A game for two, or alone against the table"),
            // every catalogue entry names its connections; furniture has none
            ["building.bench.ports"] = ("Keine Anschlüsse · steht am Boden und auf Decks", "No connections · stands on the ground and on decks"),
            ["building.armchair.ports"] = ("Keine Anschlüsse · steht am Boden und auf Decks", "No connections · stands on the ground and on decks"),
            ["building.table.ports"] = ("Keine Anschlüsse · steht am Boden und auf Decks", "No connections · stands on the ground and on decks"),
            ["building.plantpot.ports"] = ("Keine Anschlüsse · steht am Boden und auf Decks", "No connections · stands on the ground and on decks"),
            ["building.planttree.ports"] = ("Keine Anschlüsse · steht am Boden und auf Decks", "No connections · stands on the ground and on decks"),
            ["building.flowerbed.ports"] = ("Keine Anschlüsse · steht am Boden und auf Decks", "No connections · stands on the ground and on decks"),
            ["building.lamp.ports"] = ("Keine Anschlüsse · steht am Boden und auf Decks", "No connections · stands on the ground and on decks"),
            ["building.trampoline.ports"] = ("Keine Anschlüsse · steht am Boden und auf Decks", "No connections · stands on the ground and on decks"),
            ["building.airhockey.ports"] = ("Keine Anschlüsse · steht am Boden und auf Decks", "No connections · stands on the ground and on decks"),
            ["building.foosball.ports"] = ("Keine Anschlüsse · steht am Boden und auf Decks", "No connections · stands on the ground and on decks"),

            // Doors, gate and window of the construction kit
            ["construct.door"] = ("Schiebetür", "Sliding door"),
            ["construct.door.purpose"] = ("Öffnet sich, wenn jemand davorsteht", "Opens when somebody stands in front of it"),
            ["construct.bardoor"] = ("Gittertür", "Lattice door"),
            ["construct.bardoor.purpose"] = ("Schiebetür mit Durchblick", "Sliding door you can see through"),
            ["construct.gate"] = ("Tor", "Gate"),
            ["construct.gate.purpose"] = ("Zwei Flügel, breit genug für Fahrzeuge", "Two leaves, wide enough for vehicles"),
            ["construct.window"] = ("Fensterwand", "Window wall"),
            ["construct.window.purpose"] = ("Wand mit einer offenen Fensterluke", "Wall with an open window hatch"),
        };
    }
}
