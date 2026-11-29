using System.Collections.Generic;
using PlanetHarvest.Core;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// German/English texts for the settings, scanner and ending screens and the key hints. Missing keys fall back
    /// to German, then to the key itself, so a gap never shows an empty label.
    /// </summary>
    public static class Localization
    {
        public static GameLanguage Language { get; set; } = GameLanguage.German;

        private static readonly Dictionary<string, (string de, string en)> Texts = new Dictionary<string, (string, string)>
        {
            ["settings.title"] = ("Einstellungen", "Settings"),
            ["settings.volume"] = ("Lautstärke", "Volume"),
            ["settings.quality"] = ("Grafik", "Graphics"),
            ["settings.uiScale"] = ("UI-Skalierung", "UI scale"),
            ["settings.language"] = ("Sprache", "Language"),
            ["settings.languageName"] = ("Deutsch", "English"),
            ["settings.rebind"] = ("Interagieren neu belegen", "Rebind interact"),
            ["settings.rebindWait"] = ("Taste drücken …", "Press a key …"),
            ["settings.reset"] = ("Belegung zurücksetzen", "Reset bindings"),
            ["settings.close"] = ("Schließen", "Close"),
            ["settings.hint"] = ("F10 Einstellungen   ·   Esc zurück", "F10 settings   ·   Esc back"),
            ["settings.default"] = ("Standard", "Default"),
            ["settings.bloom"] = ("Leuchteffekte (Bloom)", "Glow effects (bloom)"),
            ["settings.on"] = ("An", "On"),
            ["settings.off"] = ("Aus", "Off"),
            ["bank.title"] = ("Upgrade-Bank", "Upgrade bank"),
            ["bank.tools"] = ("Werkzeuge", "Tools"),
            ["bank.upgrades"] = ("Upgrades", "Upgrades"),
            ["bank.garage"] = ("Fahrzeuge & Maschinen", "Vehicles & machines"),
            ["bank.close"] = ("Zurück", "Back"),
            ["bank.buy"] = ("Kaufen", "Buy"),
            ["bank.equip"] = ("Ausrüsten", "Equip"),
            ["bank.equipped"] = ("Ausgerüstet", "Equipped"),
            ["bank.owned"] = ("Im Besitz", "Owned"),
            ["bank.parked"] = ("Parkt an der Basis", "Parked at the base"),
            ["bank.maxed"] = ("Höchste Stufe", "Max level"),
            ["bank.level"] = ("Stufe {0}/{1}", "Level {0}/{1}"),
            ["bank.lockedAfter"] = ("Ab {0} erfüllten Aufträgen", "After {0} contracts"),
            ["bank.rideHint"] = ("E am Fahrzeug: aufsteigen · E: absteigen", "E at the vehicle: ride · E: get off"),
            ["bank.robot"] = ("Bohrroboter", "Drill robot"),
            ["bank.robotHint"] = ("Baut einen Bereich selbstständig ab. Auf dem Planeten mit J platzieren.",
                "Mines an area on its own. Place it on the planet with J."),
            ["bank.onPlanet"] = ("Auf dem Planeten (J)", "On the planet (J)"),
            ["bank.act"] = ("Freischaltung in Akt {0}", "Unlocks in act {0}"),
            ["bank.prepared"] = ("Großmaschine · in Vorbereitung", "Heavy machine · in preparation"),
            ["bank.soon"] = ("Bald", "Soon"),
            ["bank.locked"] = ("Gesperrt", "Locked"),
            ["bank.footer"] = ("1–3 Werkzeug · 4–6 Upgrade · 7–9 neue Werkzeuge · Esc zurück",
                "1–3 tool · 4–6 upgrade · 7–9 new tools · Esc back"),
            ["teleport.toStation"] = ("E   Teleport zur Raumstation", "E   Teleport to the space station"),
            ["teleport.toPlanet"] = ("E   Teleport zurück zum Planeten", "E   Teleport back to the planet"),
            ["teleport.aboard"] = ("Upgrade-Bank vorn · Teleporter zum Planeten hinten", "Upgrade bank ahead · teleporter to the planet behind"),
            ["vehicle.mount"] = ("E   {0} fahren", "E   ride {0}"),
            ["vehicle.riding"] = ("Fahren mit WASD · E absteigen", "Drive with WASD · E get off"),
            ["hud.contractDone"] = ("Auftrag erfüllt! +{0} Credits", "Contract fulfilled! +{0} credits"),
            ["hud.keys"] = ("Tab  Inventar & Crew     R  Bohrform", "Tab  Inventory & crew     R  drill shape"),
            ["scanner.locked"] = ("Restscanner nach allen Aufträgen", "Residue scanner after all contracts"),
            ["scanner.none"] = ("Restscanner: kein Material in Reichweite", "Residue scanner: no material in range"),
            ["scanner.found"] = ("Restscanner: {0} in {1:F0} m", "Residue scanner: {0} at {1:F0} m"),
            ["ending.title"] = ("Planet geerntet!", "Planet harvested!"),
            ["ending.subtitle"] = ("Der letzte Brocken ist im Orbit. Die Firma ist … fast zufrieden.",
                "The last chunk is in orbit. The company is … almost pleased."),
            ["ending.orbit"] = ("Im Orbit", "In orbit"),
            ["ending.credits"] = ("Credits", "Credits"),
            ["ending.contracts"] = ("Aufträge", "Contracts"),
            ["ending.time"] = ("Spielzeit", "Play time"),
            ["ending.continue"] = ("Esc  weiter abbauen", "Esc  keep mining"),
            ["ending.crew"] = ("Crew: die Alien-Abbaucrew · Ein Spiel des Planet-Harvest-Teams",
                "Crew: the alien mining crew · A game by the Planet Harvest team"),
        };

        public static string Text(string key)
        {
            if (!Texts.TryGetValue(key, out var entry)) return key;
            return Language == GameLanguage.English && !string.IsNullOrEmpty(entry.en) ? entry.en : entry.de;
        }

        public static string Format(string key, params object[] values) => string.Format(Text(key), values);

        /// <summary>For tests: every key has both languages.</summary>
        public static IEnumerable<KeyValuePair<string, (string de, string en)>> All => Texts;
    }
}
