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
            ["bank.rideHint"] = ("[E] am Fahrzeug: aufsteigen / absteigen", "[E] at the vehicle: ride / get off"),
            ["bank.robot"] = ("Präzisionsroboter", "Precision robot"),
            ["bank.robotHint"] = ("Baut einen Bereich selbstständig ab. Auf dem Planeten mit J platzieren.",
                "Mines an area on its own. Place it on the planet with J."),
            ["bank.onPlanet"] = ("Auf dem Planeten (J)", "On the planet (J)"),
            ["bank.act"] = ("Freischaltung in Akt {0}", "Unlocks in act {0}"),
            ["bank.prepared"] = ("Großmaschine · in Vorbereitung", "Heavy machine · in preparation"),
            ["bank.soon"] = ("Bald", "Soon"),
            ["bank.locked"] = ("Gesperrt", "Locked"),
            ["bank.footer"] = ("[1–3] Werkzeug   [4–6] Upgrade   [7–9] neue Werkzeuge   [Esc] Zurück",
                "[1–3] Tool   [4–6] Upgrade   [7–9] New tools   [Esc] Back"),
            ["teleport.toStation"] = ("[E] Teleport zur Raumstation", "[E] Teleport to the space station"),
            ["teleport.toPlanet"] = ("[E] Teleport zurück zum Planeten", "[E] Teleport back to the planet"),
            ["teleport.aboard"] = ("Upgrade-Bank vorn · Teleporter zum Planeten hinten", "Upgrade bank ahead · teleporter to the planet behind"),
            ["vehicle.mount"] = ("[E] {0} fahren", "[E] Ride {0}"),
            ["vehicle.riding"] = ("Fahren mit [WASD]  ·  [E] absteigen", "Drive with [WASD]  ·  [E] get off"),
            ["hud.contractDone"] = ("Auftrag erfüllt! +{0} Credits", "Contract fulfilled! +{0} credits"),
            ["hud.logisticsTier"] = ("Logistikstufe {0}: Container und Kabine fassen jetzt das {1}-Fache", "Logistics tier {0}: containers and cabin now hold {1} times as much"),
            ["hud.keys"] = ("Tab  Inventar & Crew     R  Bohrform", "Tab  Inventory & crew     R  drill shape"),
            ["scanner.locked"] = ("Restscanner nach allen Aufträgen", "Residue scanner after all contracts"),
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
            ["place.robotBase"] = ("Schutzzone um Lift und Teleporter", "Protected zone around lift and teleporter"),
            ["place.sentToHost"] = ("Bauauftrag an den Host ...", "Build request sent to the host ..."),
            // Placement reasons of the build mode (plan 3.3); exactly one is shown in the HUD.
            ["place.lockedAfter"] = ("Freischaltung nach {0} erfüllten Aufträgen", "Unlocks after {0} contracts"),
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
            ["build.hint"] = ("[LMB]/[E] Bauen   [RMB]/[Esc] Abbrechen   [Q]/[R] Drehen   [G] Raster {0}",
                "[LMB]/[E] Build   [RMB]/[Esc] Cancel   [Q]/[R] Rotate   [G] Snap {0}"),
            ["build.price"] = ("{0} · {1} Credits", "{0} · {1} credits"),
            ["build.built"] = ("{0} gebaut", "{0} built"),
            ["build.hintMast"] = ("Auf einen Port am Elevator, den Boden oder ins Freie zielen · [LMB]/[E] Bauen · [RMB] Zurück · [Q]/[R] Drehen · [G] Raster {0}",
                "Aim at an elevator port, the ground or into the open · [LMB]/[E] Build · [RMB] Back · [Q]/[R] Turn · [G] Snap {0}"),
            ["build.intakeSite"] = ("Annahmetrichter anvisiert · Bauplatz in der Einlassgasse freihalten und näher herangehen", "Intake targeted · clear a mast site in the intake lane and move closer"),
            ["build.intakeLink"] = ("Bauen verbindet mit dem Lift", "Build to link to the elevator"),
            ["build.intakeDistance"] = ("Lift-Einlass {0:F1} m · Reichweite {1} m", "Elevator intake {0:F1} m · range {1} m"),
            ["build.liftConnected"] = ("Traktorstrahl mit dem Space Elevator verbunden", "Tractor beam linked to the space elevator"),
            ["build.portConnected"] = ("Kette am Port {0} angeschlossen · Trichter nimmt jetzt {0}", "Chain linked to the {0} port · its hopper now takes {0}"),
            ["build.portLink"] = ("Bauen schließt an den Port {0} an", "Build to link to the {0} port"),
            ["build.sorterLink"] = ("Bauen schließt an den Sortierer an · die Kette darf gemischt laden", "Build to link to the sorter · the chain may carry a mixture"),
            ["build.storeLink"] = ("Bauen schließt an das Lager oder den Zusammenführer an", "Build to link to the store or merger"),
            ["build.storeConnected"] = ("Kette ist mit dem Pufferlager verbunden", "Chain connected to the buffer store"),
            ["sorter.connected"] = ("Kette ist mit dem Sortierer verbunden und trägt, was seine Regeln verteilen", "Chain connected to the sorter, it carries what its rules hand out"),
            ["build.portDistance"] = ("Nächster Port {0:F1} m · Port-Reichweite {1} m", "Nearest port {0:F1} m · port range {1} m"),
            ["build.portUnusable"] = ("Port nicht nutzbar: {0}", "Port unusable: {0}"),
            ["build.portReserve"] = ("Reserveplatz ohne Material", "reserve plot without a material"),
            ["build.portLocked"] = ("Material noch nicht freigeschaltet", "material not unlocked yet"),
            ["build.portTaken"] = ("schon mit einer anderen Kette verbunden", "already linked to another chain"),
            ["build.portFull"] = ("Port voll auf dieser Logistikstufe", "port full at this logistics tier"),
            ["build.portMaterial"] = ("Kette trägt noch anderes Material", "chain still carries another material"),
            ["build.portNeedsHopper"] = ("Erst einen Sammeltrichter setzen, dann zum Port bauen", "Place a collector hopper first, then build towards the port"),
            ["build.noPortSite"] = ("Kein freier Mastplatz vor dem Port in Reichweite · näher herangehen", "No free mast site in front of the port within reach · move closer"),
            ["platform.heading"] = ("Plattform", "Platform"),
            ["platform.lowerButton"] = ("Plattform absenken", "Lower platform"),
            ["platform.lowering"] = ("Plattform wird abgesenkt", "Lowering the platform"),
            ["platform.requested"] = ("Absenken angefordert · wartet auf die Kabine", "Lowering requested · waiting for the cabin"),
            ["platform.status.ready"] = ("Unter Plattform und Rampen ist alles abgebaut · {0:F1} m Absenken möglich", "Everything under the platform and ramps is mined · {0:F1} m lowering possible"),
            ["platform.status.rock"] = ("Fels unter der Plattform · erst alles darunter abbauen", "Rock under the platform · mine everything beneath it first"),
            ["platform.status.stairsRock"] = ("Fels unter den Rampen · auch unter den Treppen abbauen", "Rock under the ramps · mine beneath the stairs as well"),
            ["platform.status.onHeart"] = ("Die Plattform ruht auf dem Planetenherz", "The platform rests on the planet heart"),
            ["platform.status.busy"] = ("Plattform senkt sich · {0:F1} m", "Platform sinking · {0:F1} m"),
            ["platform.warning"] = ("Achtung: Die Plattform senkt sich gleich um {0:F1} m · Kabine wartet", "Warning: the platform is about to sink by {0:F1} m · cabin waits"),
            ["platform.sinking"] = ("Plattform senkt sich um {0:F1} m", "Platform sinking by {0:F1} m"),
            ["platform.landed"] = ("Plattform steht auf neuer Höhe · {0:F1} m unter der Landung", "Platform stands on its new level · {0:F1} m below the landing"),
            ["platform.anchor"] = ("Ankerpfeiler freigelegt · {0} m³ direkt in den Orbit", "Anchor pillar released · {0} m³ straight into orbit"),
            ["platform.lift"] = ("Brücke eingefahren · der Grav-Lift am Grubenrand bringt dich hinauf (E)", "Bridge retracted · the grav lift at the pit rim takes you up (E)"),
            ["platform.rescued"] = ("Du standest unter der Plattform · zurück aufs Deck gesetzt", "You stood under the platform · put back on the deck"),
            ["platform.vehicleRescued"] = ("Fahrzeug unter der Plattform aufs Deck gehoben.", "Vehicle under the platform lifted onto the deck."),
            ["place.maxChains"] = ("Jeder Port hat schon eine Kette", "Every port already has a chain"),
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
                !TestWorldTexts.TryGetValue(key, out entry)) return key;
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
            }
        }
    }
}
