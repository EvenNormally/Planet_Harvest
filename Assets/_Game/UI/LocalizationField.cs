using System.Collections.Generic;

namespace PlanetHarvest.UI
{
    public static partial class Localization
    {
        /// <summary>
        /// Texts of the field HUD in the look of the machines' displays (ENTSCHEIDUNGEN.md #328 ff.): the key list
        /// ("what can I do now"), the aim card, the status chips and the find feed. Keys are never part of these texts;
        /// the key list puts the bound key in front (<see cref="ActionGuide"/>). German is the authoring language.
        /// </summary>
        private static readonly Dictionary<string, (string de, string en)> FieldTexts = new Dictionary<string, (string, string)>
        {
            ["unit.percent"] = ("{0} %", "{0} %"),
            ["device.tab.Overview"] = ("Übersicht", "Overview"),
            ["device.flow.in"] = ("Eingang", "Inlet"),
            ["device.flow.out"] = ("Ausgang", "Outlet"),
            ["device.flow.count"] = ("{0} verbunden", "{0} linked"),
            ["device.flow.open"] = ("offen", "open"),
            ["device.gauge.load"] = ("Last", "Load"),
            ["device.gauge.fill"] = ("Füllung", "Fill"),
            ["settings.motion"] = ("Bewegung reduzieren", "Reduce motion"),

            // Key list: one or two words per action
            ["guide.allKeys"] = ("ALLE TASTEN", "ALL KEYS"),
            ["guide.hold"] = ("{0} (halten)", "{0} (hold)"),
            ["guide.open"] = ("Öffnen", "Open"),
            ["guide.take"] = ("{0} m³ übernehmen", "Take {0} m³"),
            ["guide.toStation"] = ("Zur Raumstation", "To the space station"),
            ["guide.toPlanet"] = ("Zum Planeten", "To the planet"),
            ["guide.destinations"] = ("Ziel wählen", "Choose destination"),
            ["guide.ride"] = ("{0} fahren", "Ride {0}"),
            ["guide.dismount"] = ("Absteigen", "Get off"),
            ["guide.liftRim"] = ("Zum Grubenrand", "To the pit rim"),
            ["guide.liftDeck"] = ("Zur Plattform", "To the platform"),
            ["guide.bank"] = ("Upgrade-Bank", "Upgrade bank"),
            ["guide.unload"] = ("{0} m³ abladen", "Unload {0} m³"),
            ["guide.terminal"] = ("Versand", "Shipping"),
            ["guide.binLoad"] = ("{0} einladen", "Load {0}"),
            ["guide.arcade"] = ("Spielen", "Play"),
            ["guide.mine"] = ("{0} abbauen", "Mine {0}"),
            ["guide.use"] = ("{0} benutzen", "Use {0}"),
            ["guide.harvest"] = ("Pflanze ernten", "Harvest plant"),
            ["guide.throw"] = ("{0} werfen", "Throw {0}"),
            ["guide.pin"] = ("{0} bauen", "Build {0}"),
            ["guide.scan"] = ("Scannen", "Scan"),
            ["guide.cancel"] = ("Abbrechen", "Cancel"),
            ["guide.option"] = ("Form wechseln", "Change shape"),
            ["guide.filter"] = ("Scanfilter", "Scan filter"),
            ["guide.buildPlan"] = ("Bauplan", "Build plan"),
            ["guide.inventory"] = ("Inventar", "Inventory"),
            ["guide.help"] = ("Alle Tasten", "All keys"),
            ["guide.slots"] = ("Werkzeug wählen", "Choose tool"),
            ["guide.sonar"] = ("Erzpeilung", "Ore bearing"),
            ["guide.quickThrow"] = ("Dynamit werfen", "Throw dynamite"),
            ["guide.collector"] = ("Sammler rufen", "Call collector"),
            ["guide.beam"] = ("Kette bauen", "Build chain"),
            ["guide.link"] = ("Verbinden", "Link"),
            ["guide.robot"] = ("Roboter setzen", "Place robot"),
            ["guide.giant"] = ("Großroboter setzen", "Place giant robot"),
            ["guide.demolish"] = ("Abreißen", "Demolish"),
            ["guide.logistics"] = ("Logistikmodus", "Logistics mode"),
            ["guide.skills"] = ("Skilltree", "Skill tree"),
            ["guide.sprint"] = ("Sprinten", "Sprint"),
            ["guide.jump"] = ("Springen", "Jump"),
            ["guide.thrust"] = ("Schubdüsen", "Thrusters"),
            ["guide.dash"] = ("Sprintstoß", "Dash"),
            ["guide.settings"] = ("Einstellungen", "Settings"),
            ["guide.pause"] = ("Pause", "Pause"),

            // Why an action is greyed
            ["guide.reason.notNow"] = ("gerade nicht möglich", "not possible right now"),
            ["guide.reason.packFull"] = ("Rucksack voll", "backpack full"),
            ["guide.reason.packEmpty"] = ("Rucksack leer", "backpack empty"),
            ["guide.reason.heart"] = ("unzerstörbar", "indestructible"),
            ["guide.reason.tooHard"] = ("zu hart", "too hard"),
            ["guide.reason.nothingToLoad"] = ("nichts davon dabei", "none of it with you"),
            ["guide.reason.binFull"] = ("Container voll", "container full"),

            // Aim card and context line
            ["guide.dynamiteInfo"] = ("Dynamit: {0} übrig  ·  Krater {1} m", "Dynamite: {0} left  ·  crater {1} m"),
            ["guide.packFree"] = ("Rucksack: noch {0} m³ frei", "Backpack: {0} m³ free"),
            ["guide.hardness"] = ("Härte {0}", "Hardness {0}"),
            ["guide.spot.padPlanet"] = ("Raumstation und Feldteleporter", "Space station and field teleporters"),
            ["guide.spot.padStation"] = ("Zurück zum Planeten", "Back to the planet"),
            ["guide.spot.vehicle"] = ("Steht bereit", "Ready to ride"),
            ["guide.spot.lift"] = ("Grav-Lift", "Grav lift"),
            ["guide.spot.liftInfo"] = ("Zwischen Plattform und Grubenrand", "Between platform and pit rim"),
            ["guide.spot.bank"] = ("Upgrade-Bank", "Upgrade bank"),
            ["guide.spot.bankInfo"] = ("Werkzeuge, Upgrades, Fahrzeuge", "Tools, upgrades, vehicles"),
            ["guide.spot.intake"] = ("Annahme-Trichter", "Intake hopper"),
            ["guide.spot.terminal"] = ("Versandterminal", "Shipping terminal"),
            ["guide.spot.terminalInfo"] = ("Container in den Orbit schicken", "Send containers into orbit"),
            ["guide.spot.bin"] = ("Container {0}", "{0} container"),
            ["guide.spot.arcade"] = ("Arcade-Automat", "Arcade cabinet"),
            ["guide.spot.arcadeInfo"] = ("Eine Runde Pause", "A round off duty"),
            ["guide.spot.plant"] = ("Pflanze", "Plant"),
            ["guide.spot.plantInfo"] = ("Gibt Biomasse", "Yields biomass"),

            // Contract strip, status chips, backpack bar, find feed
            ["hud.need"] = ("{0}/{1}", "{0}/{1}"),
            ["hud.needShare"] = ("{0} %", "{0} %"),
            ["hud.chip.planet"] = ("{0:0.00} %", "{0:0.00} %"),
            ["hud.chip.credits"] = ("{0} Cr", "{0} cr"),
            ["hud.chip.cabinReady"] = ("Kabine bereit", "Cabin ready"),
            ["hud.chip.cabinDown"] = ("Kabine kommt zurück", "Cabin returning"),
            ["hud.chip.cabinUp"] = ("{0} fährt hoch", "{0} going up"),
            ["hud.chip.queue"] = ("{0} warten", "{0} queued"),
            ["hud.chip.waiting"] = ("{0} m³ am Lift", "{0} m³ at the lift"),
            ["hud.chip.problems"] = ("{0} Störungen", "{0} problems"),
            ["hud.chip.robots"] = ("Roboter {0}/{1}", "Robots {0}/{1}"),
            ["hud.chip.robotsFull"] = ("Roboter {0}/{1}  ·  {2} voll", "Robots {0}/{1}  ·  {2} full"),
            ["hud.chip.robotsStuck"] = ("Roboter {0}/{1}  ·  {2} ohne Abnehmer", "Robots {0}/{1}  ·  {2} without taker"),
            ["hud.packLoad"] = ("{0} / {1} m³", "{0} / {1} m³"),
            ["hud.packFull"] = ("{0}  ·  voll", "{0}  ·  full"),
            ["hud.gain"] = ("+{0:0.#} m³ {1}", "+{0:0.#} m³ {1}"),
            ["hud.gainNew"] = ("Neu: {0}", "New: {0}"),
            // --- device parts: rules (storage, merger, junction, sorter)
            // --- device parts: fleet (dock, collector, courier, workshop, depot)
            // --- device parts: panels (links, teleports, help, route)
            // --- station (shipping, bank, minigames, world labels)
            // --- menus: field (inventory, character, skills, logistics)
            // --- menus: frame (build plan, pause, settings, title, ending, lobby)
        };
    }
}
