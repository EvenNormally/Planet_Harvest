using System.Collections.Generic;
using PlanetHarvest.Core;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// German/English texts for the settings, scanner and ending screens and the key hints. Missing keys fall back
    /// to German, then to the key itself, so a gap never shows an empty label.
    /// </summary>
    public static partial class Localization
    {
        private static GameLanguage language = GameLanguage.German;

        /// <summary>Current language; every change bumps <see cref="Revision"/> so cached labels refresh.</summary>
        public static GameLanguage Language
        {
            get => language;
            set
            {
                if (language == value) return;
                language = value;
                Revision++;
            }
        }

        /// <summary>Changes whenever the language changes (labels built once compare it to re-translate).</summary>
        public static int Revision { get; private set; }

        private static readonly Dictionary<string, (string de, string en)> Texts = new Dictionary<string, (string, string)>
        {
            ["settings.title"] = ("Einstellungen", "Settings"),
            ["settings.volume"] = ("Lautstärke", "Volume"),
            ["settings.quality"] = ("Grafik", "Graphics"),
            ["settings.uiScale"] = ("UI-Skalierung", "UI scale"),
            ["settings.language"] = ("Sprache", "Language"),
            ["settings.languageName"] = ("Deutsch", "English"),
            ["settings.rebind"] = ("Interagieren neu belegen", "Rebind interact"),
            ["settings.rebindWait"] = ("Taste drücken ...", "Press a key ..."),
            ["settings.reset"] = ("Belegung zurücksetzen", "Reset bindings"),
            ["settings.close"] = ("Schließen", "Close"),
            ["settings.hint"] = ("[F10] Einstellungen   [Esc] Zurück", "[F10] Settings   [Esc] Back"),
            ["settings.default"] = ("Standard", "Default"),
            ["settings.bloom"] = ("Leuchteffekte (Bloom)", "Glow effects (bloom)"),
            ["settings.on"] = ("An", "On"),
            ["settings.off"] = ("Aus", "Off"),
            ["settings.shader"] = ("Grafik · Shader einstellen", "Graphics · Adjust shaders"),
            ["bank.tools"] = ("Werkzeuge", "Tools"),
            ["bank.close"] = ("Zurück", "Back"),
            ["bank.toolRoom"] = ("Werkzeugwand", "Tool wall"),
            ["bank.upgradeRoom"] = ("Ausbauraum", "Upgrade room"),
            ["bank.toolStages"] = ("Werkzeugstufen", "Tool stages"),
            ["bank.pack"] = ("Rucksack", "Backpack"),
            ["bank.vehicles"] = ("Fahrzeuge", "Vehicles"),
            ["bank.machines"] = ("Maschinen", "Machines"),
            ["bank.beam"] = ("Traktorstrahl", "Tractor beam"),
            ["bank.notOwned"] = ("Nicht im Besitz", "Not owned"),
            ["station.deskFar"] = ("Nur am passenden Pult der Raumstation", "Only at the matching desk of the space station"),
            ["vehicle.buyAtWorkshop"] = ("Kauf in der Werkstatt am Boden", "Sold at the workshop on the planet"),
            ["vehicle.stagesAboard"] = ("Ausbau im Ausbauraum der Station", "Upgrades in the station's upgrade room"),
            ["license.needed"] = ("Lizenz im Ausbauraum der Station", "Licence in the station's upgrade room"),
            ["license.bought"] = ("Lizenz erworben: {0} Stufe {1}", "Licence bought: {0} level {1}"),
            ["license.buy"] = ("Lizenz Stufe {0}", "Licence level {0}"),
            ["license.first"] = ("Erst Mk {0}", "Mk {0} first"),
            ["license.perDevice"] = ("danach {0} Cr je Gerät am Boden", "then {0} cr per device on the planet"),
            ["license.all"] = ("Alle Stufen lizenziert", "All levels licensed"),
            ["bank.buy"] = ("Kaufen", "Buy"),
            ["bank.equip"] = ("Ausrüsten", "Equip"),
            ["bank.equipped"] = ("Ausgerüstet", "Equipped"),
            ["bank.owned"] = ("Im Besitz", "Owned"),
            ["bank.maxed"] = ("Höchste Stufe", "Max level"),
            ["bank.level"] = ("Stufe {0}/{1}", "Level {0}/{1}"),
            ["bank.lockedAfter"] = ("Nach Stufe {0} der Kanone", "After cannon stage {0}"),
            ["bank.locked"] = ("Gesperrt", "Locked"),
            ["teleport.toStation"] = ("[E] Teleport zur Raumstation", "[E] Teleport to the space station"),
            ["teleport.toPlanet"] = ("[E] Teleport zurück zum Planeten", "[E] Teleport back to the planet"),
            ["teleport.aboard"] = ("Werkzeugwand und Ausbauraum vorn · Teleporter zum Planeten hinten", "Tool wall and upgrade room ahead · teleporter to the planet behind"),
            ["vehicle.mount"] = ("[E] {0} fahren", "[E] Ride {0}"),
            ["vehicle.riding"] = ("Fahren mit [WASD]  ·  [E] absteigen", "Drive with [WASD]  ·  [E] get off"),
            ["hud.contractDone"] = ("Auftrag erfüllt! +{0} Credits", "Contract fulfilled! +{0} credits"),
            ["hud.keys"] = ("Tab  Inventar & Crew     R  Bohrform", "Tab  Inventory & crew     R  drill shape"),
            ["scanner.locked"] = ("Restscanner nach der Stufe Legierungsschmelze", "Residue scanner after the alloy smelter stage"),
            ["scanner.none"] = ("Restscanner: kein Material in Reichweite", "Residue scanner: no material in range"),
            ["scanner.found"] = ("Restscanner: {0} in {1:F0} m", "Residue scanner: {0} at {1:F0} m"),
            // Placement (Planets/Placement): reasons and build mode.
            ["place.noGround"] = ("Kein Boden unter dem Bauplatz", "No ground below the site"),
            ["place.overhang"] = ("Bauplatz ragt über eine Kante", "Site hangs over an edge"),
            ["place.wall"] = ("Nicht an Wänden bauen", "Cannot build on walls"),
            ["place.ceiling"] = ("Nur unter freiem Himmel bauen (Decke über dem Platz)", "Build only under open sky (ceiling above)"),
            ["place.reach"] = ("Zu weit entfernt", "Too far away"),
            ["place.slope"] = ("Zu steil ({0}°)", "Too steep ({0}°)"),
            ["place.foundation"] = ("Fundament wäre zu hoch ({0:F1} m)", "Foundation would be too tall ({0:F1} m)"),
            ["place.uneven"] = ("Boden zu uneben", "Ground too uneven"),
            ["place.protected"] = ("Geschützte Zone (Basis)", "Protected zone (base)"),
            ["place.water"] = ("Nicht im Wasser bauen", "Cannot build in water"),
            ["place.blocked"] = ("Platz belegt", "Space occupied"),
            ["place.player"] = ("Crew steht im Weg", "Crew member in the way"),
            ["place.ok"] = ("Bauplatz frei", "Site is clear"),
            ["place.locked"] = ("Freischaltung nach dem Landevertrag", "Unlocks after the landing contract"),
            ["place.maxMasts"] = ("Maximale Mastzahl erreicht", "Maximum number of masts reached"),
            ["place.tooFar"] = ("Zu weit vom letzten Mast ({0:F0} m)", "Too far from the last mast ({0:F0} m)"),
            ["place.tooClose"] = ("Zu nah am letzten Mast", "Too close to the last mast"),
            ["place.credits"] = ("{0} Credits nötig", "{0} credits needed"),
            ["place.robotBase"] = ("Schutzzone um Kanone und Teleporter", "Protected zone around cannon and teleporter"),
            ["place.sentToHost"] = ("Bauauftrag an den Host ...", "Build request sent to the host ..."),
            // Placement reasons of the build mode (plan 3.3); exactly one is shown in the HUD.
            ["place.lockedAfter"] = ("Freischaltung nach Stufe {0} der Kanone", "Unlocks after cannon stage {0}"),
            ["place.exitBlocked"] = ("Ausfahrt blockiert", "Exit blocked"),
            ["place.areaTaken"] = ("In dieser Zone arbeitet schon ein Roboter", "A robot already works in this zone"),
            ["place.noSupport"] = ("Kein tragender Boden", "No load-bearing ground"),
            ["place.siteEdge"] = ("Am Rand des Baufelds – näher zur Mitte oder weiter weg bauen", "At the edge of the build site – build closer to its middle or further away"),
            ["place.gridChanged"] = ("Raster hat sich geändert – erneut zielen", "The grid has changed – aim again"),
            ["place.limit"] = ("Limit erreicht ({0})", "Limit reached ({0})"),
            ["place.needsDepot"] = ("Roboterdepot nötig", "Robot depot needed"),
            ["place.portRange"] = ("Port außer Reichweite ({0:F1} m > {1} m)", "Port out of range ({0:F1} m > {1} m)"),
            ["build.hopper"] = ("Sammeltrichter", "Collector hopper"),
            ["build.mast"] = ("Traktormast {0}", "Tractor mast {0}"),
            ["build.robot"] = ("Präzisionsroboter", "Precision robot"),
            // Key lines of the beam tool: {0} confirm, {1} cancel, {2} snap (bound keys as chips), {3} on or off.
            ["build.hint"] = ("{0} Bauen   {1} Abbrechen   {2} Raster {3}", "{0} Build   {1} Cancel   {2} Snap {3}"),
            ["build.price"] = ("{0} · {1} Credits", "{0} · {1} credits"),
            ["build.built"] = ("{0} gebaut", "{0} built"),
            ["build.hintMast"] = ("{0} Wählen oder setzen   {1} Kette beenden   {2} Raster {3}", "{0} Choose or place   {1} End the chain   {2} Snap {3}"),
            ["build.portConnected"] = ("Kette mit dem Port {0} verbunden", "Chain linked to the {0} port"),
            ["build.storeConnected"] = ("Kette mit dem Gebäude verbunden", "Chain linked to the building"),
            ["sorter.connected"] = ("Kette ist mit dem Sortierer verbunden und trägt, was seine Regeln verteilen", "Chain connected to the sorter, it carries what its rules hand out"),
            ["build.portDistance"] = ("Ziel {0:F1} m entfernt · Reichweite {1:0.#} m", "Target {0:F1} m away · reach {1:0.#} m"),
            ["build.portReserve"] = ("Reserveplatz ohne Material", "reserve plot without a material"),
            ["build.portLocked"] = ("Material noch nicht freigeschaltet", "material not unlocked yet"),
            ["build.portTaken"] = ("schon mit einer anderen Kette verbunden", "already linked to another chain"),
            ["build.portFull"] = ("Port voll auf dieser Logistikstufe", "port full at this logistics tier"),
            ["build.portMaterial"] = ("Kette trägt noch anderes Material", "chain still carries another material"),
            ["build.noPortSite"] = ("Kein freier Mastplatz vor dem Port in Reichweite · näher herangehen", "No free mast site in front of the port within reach · move closer"),
            ["platform.heading"] = ("Plattform", "Platform"),
            ["platform.lowerButton"] = ("Plattform absenken", "Lower platform"),
            ["platform.lowering"] = ("Plattform wird abgesenkt", "Lowering the platform"),
            ["platform.requested"] = ("Absenken angefordert · wartet auf Laderarm und Schuss", "Lowering requested · waiting for loader arm and shot"),
            ["platform.status.ready"] = ("Unter Plattform und Rampen ist alles abgebaut · {0:F1} m Absenken möglich", "Everything under the platform and ramps is mined · {0:F1} m lowering possible"),
            ["platform.status.rock"] = ("Fels unter der Plattform · erst alles darunter abbauen", "Rock under the platform · mine everything beneath it first"),
            ["platform.status.stairsRock"] = ("Fels unter den Rampen · auch unter den Treppen abbauen", "Rock under the ramps · mine beneath the stairs as well"),
            ["platform.status.onHeart"] = ("Die Plattform ruht auf dem Planetenherz", "The platform rests on the planet heart"),
            ["platform.status.busy"] = ("Plattform senkt sich · {0:F1} m", "Platform sinking · {0:F1} m"),
            ["platform.warning"] = ("Achtung: Die Plattform senkt sich gleich um {0:F1} m · Laderarm und Kanone ruhen", "Warning: the platform is about to sink by {0:F1} m · loader arm and cannon rest"),
            ["platform.sinking"] = ("Plattform senkt sich um {0:F1} m", "Platform sinking by {0:F1} m"),
            ["platform.landed"] = ("Plattform steht auf neuer Höhe · {0:F1} m unter der Landung", "Platform stands on its new level · {0:F1} m below the landing"),
            ["platform.anchor"] = ("Ankerpfeiler freigelegt · {0} m³ direkt in den Orbit", "Anchor pillar released · {0} m³ straight into orbit"),
            ["platform.lift"] = ("Brücke eingefahren · der Grav-Lift am Grubenrand bringt dich hinauf (E)", "Bridge retracted · the grav lift at the pit rim takes you up (E)"),
            ["platform.rescued"] = ("Du standest unter der Plattform · zurück aufs Deck gesetzt", "You stood under the platform · put back on the deck"),
            ["platform.vehicleRescued"] = ("Fahrzeug unter der Plattform aufs Deck gehoben.", "Vehicle under the platform lifted onto the deck."),
            ["place.maxChains"] = ("Höchstzahl an Ketten erreicht", "Maximum number of chains reached"),
            ["build.robotPlaced"] = ("Präzisionsroboter gräbt", "Precision robot digging"),
            ["build.removed"] = ("Letztes Teil abgebaut", "Last part removed"),
            ["build.removeBlocked"] = ("Abbau erst bei leerem Abschnitt", "Remove only when the section is empty"),
            ["build.cancelled"] = ("Bauen abgebrochen", "Building cancelled"),
            ["ending.title"] =("Planet geerntet!", "Planet harvested!"),
            ["ending.subtitle"] = ("Der letzte Brocken ist im Orbit. Die Firma ist ... fast zufrieden.",
                "The last chunk is in orbit. The company is ... almost pleased."),
            ["ending.orbit"] = ("Im Orbit", "In orbit"),
            ["ending.credits"] = ("Credits", "Credits"),
            ["ending.contracts"] = ("Aufträge", "Contracts"),
            ["ending.time"] = ("Spielzeit", "Play time"),
            ["ending.continue"] = ("[Esc] Weiter abbauen", "[Esc] Keep mining"),
            ["ending.crew"] = ("Crew: die Alien-Abbaucrew · Ein Spiel des Planet-Harvest-Teams",
                "Crew: the alien mining crew · A game by the Planet Harvest team"),
        };

        public static string Text(string key)
        {
            if (key == null) return string.Empty;
            if (!Texts.TryGetValue(key, out var entry) && !GameTexts.TryGetValue(key, out entry) && !LogisticsTexts.TryGetValue(key, out entry) &&
                !DeviceTexts.TryGetValue(key, out entry) && !LookTexts.TryGetValue(key, out entry) && !FieldTexts.TryGetValue(key, out entry) &&
                !TestWorldTexts.TryGetValue(key, out entry) && !BeamTexts.TryGetValue(key, out entry) && !WindowTexts.TryGetValue(key, out entry) &&
                !MapTexts.TryGetValue(key, out entry) && !SiteTexts.TryGetValue(key, out entry) &&
                !FindTexts.TryGetValue(key, out entry) && !FunTexts.TryGetValue(key, out entry) &&
                !TutorialTexts.TryGetValue(key, out entry) && !CasingTexts.TryGetValue(key, out entry) && !CasingText(key, out entry)) return key;
            return Language == GameLanguage.English && !string.IsNullOrEmpty(entry.en) ? entry.en : entry.de;
        }

        /// <summary>
        /// Translates a German text that comes from game data (material, contract, tool, upgrade and vehicle names in
        /// ScriptableObjects and catalogs). Unknown texts are shown as they are.
        /// </summary>
        public static string Data(string german)
        {
            if (string.IsNullOrEmpty(german) || Language != GameLanguage.English) return german ?? string.Empty;
            return DataTexts.TryGetValue(german, out var english) ? english : german;
        }

        /// <summary>For tests: whether a data text has an English translation.</summary>
        public static bool HasData(string german) => DataTexts.ContainsKey(german);

        public static string Format(string key, params object[] values) => string.Format(Text(key), values);

        /// <summary>
        /// A large whole number in groups of three ("2 209 354"), from five digits on; smaller numbers stay as they are.
        /// The gap is a no-break space, so a number never wraps and reads the same in both languages.
        /// </summary>
        public static string Number(long value)
        {
            if (value > -10000 && value < 10000) return value.ToString(System.Globalization.CultureInfo.InvariantCulture);
            return value.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture).Replace(',', '\u00A0');
        }

        /// <summary>Texts the windows of the "Gehäuse" look added, one table per group of screens.</summary>
        private static bool CasingText(string key, out (string de, string en) entry) =>
            CasingMenuTexts.TryGetValue(key, out entry) ||
            CasingTitleTexts.TryGetValue(key, out entry) ||
            CasingInventoryTexts.TryGetValue(key, out entry) ||
            CasingStationTexts.TryGetValue(key, out entry) ||
            CasingMapTexts.TryGetValue(key, out entry) ||
            CasingShippingTexts.TryGetValue(key, out entry) ||
            CasingFlowTexts.TryGetValue(key, out entry) ||
            CasingStoreTexts.TryGetValue(key, out entry) ||
            CasingWorkTexts.TryGetValue(key, out entry) ||
            CasingSortTexts.TryGetValue(key, out entry) ||
            UnlockTexts.TryGetValue(key, out entry) ||
            LogbookTexts.TryGetValue(key, out entry);

        /// <summary>For tests: every key has both languages.</summary>
        public static IEnumerable<KeyValuePair<string, (string de, string en)>> All
        {
            get
            {
                foreach (var entry in Texts) yield return entry;
                foreach (var entry in GameTexts) yield return entry;
                foreach (var entry in LogisticsTexts) yield return entry;
                foreach (var entry in DeviceTexts) yield return entry;
                foreach (var entry in LookTexts) yield return entry;
                foreach (var entry in FieldTexts) yield return entry;
                foreach (var entry in TestWorldTexts) yield return entry;
                foreach (var entry in BeamTexts) yield return entry;
                foreach (var entry in WindowTexts) yield return entry;
                foreach (var entry in MapTexts) yield return entry;
                foreach (var entry in SiteTexts) yield return entry;
                foreach (var entry in FindTexts) yield return entry;
                foreach (var entry in FunTexts) yield return entry;
                foreach (var entry in TutorialTexts) yield return entry;
                foreach (var entry in CasingTexts) yield return entry;
                foreach (var entry in CasingMenuTexts) yield return entry;
                foreach (var entry in CasingTitleTexts) yield return entry;
                foreach (var entry in CasingInventoryTexts) yield return entry;
                foreach (var entry in CasingStationTexts) yield return entry;
                foreach (var entry in CasingMapTexts) yield return entry;
                foreach (var entry in CasingShippingTexts) yield return entry;
                foreach (var entry in CasingFlowTexts) yield return entry;
                foreach (var entry in CasingStoreTexts) yield return entry;
                foreach (var entry in CasingWorkTexts) yield return entry;
                foreach (var entry in CasingSortTexts) yield return entry;
                foreach (var entry in UnlockTexts) yield return entry;
                foreach (var entry in LogbookTexts) yield return entry;
            }
        }
    }
}
