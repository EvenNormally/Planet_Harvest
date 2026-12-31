using System.Collections.Generic;

namespace PlanetHarvest.UI
{
    public static partial class Localization
    {
        /// <summary>
        /// Texts around what a stage unlocks: the reveal after the shot, the word "new" on the cards of the menus and the
        /// preview of the running stage. German is the authoring language.
        /// </summary>
        private static readonly Dictionary<string, (string de, string en)> UnlockTexts = new Dictionary<string, (string, string)>
        {
            // Names of what a stage opens
            ["unlock.route"] = ("Strahlstrecke", "Beam route"),
            ["unlock.kit"] = ("Bausatz: {0} Teile", "Construction kit: {0} parts"),
            ["unlock.upgrades"] = ("{0} neue Ausbaustufen", "{0} new upgrades"),
            ["unlock.pack"] = ("Rucksack {0} m³", "Backpack {0} m³"),
            ["unlock.hardness"] = ("Gestein der Härte {0}", "Rock of hardness {0}"),
            ["unlock.extra"] = ("{0}: jetzt {1}", "{0}: now {1}"),
            ["unlock.lines"] = ("{0} Ketten je Port", "{0} chains per port"),
            ["unlock.sea"] = ("Meer: Anteil {0} von {1}", "Sea: share {0} of {1}"),
            // Where it is found
            ["unlock.at.plan"] = ("im Bauplan", "in the build plan"),
            ["unlock.at.wall"] = ("an der Werkzeugwand", "at the tool wall"),
            ["unlock.at.upgrades"] = ("im Ausbauraum", "in the upgrade room"),
            ["unlock.at.workshop"] = ("in der Werkstatt", "at the workshop"),
            ["unlock.at.skills"] = ("bei den Fähigkeiten", "with the skills"),
            ["unlock.at.cannon"] = ("an der Kanone", "at the cannon"),
            ["unlock.at.once"] = ("ab sofort", "from now on"),
            // The reveal
            ["unlock.title"] = ("Freigeschaltet · Stufe {0}", "Unlocked · stage {0}"),
            ["unlock.more"] = ("+{0} weitere", "+{0} more"),
            ["unlock.next"] = ("Als Nächstes: {0} · {1}", "Next up: {0} · {1}"),
            ["unlock.nextNone"] = ("Alle Stufen geschafft · jetzt der Rest des Planeten", "All stages done · now the rest of the planet"),
            // Marks in the menus
            ["unlock.new"] = ("NEU", "NEW"),
            ["unlock.withStage"] = ("mit dieser Stufe", "with this stage"),
            ["unlock.stageOpens"] = ("Diese Stufe öffnet", "This stage opens"),
        };
    }
}
