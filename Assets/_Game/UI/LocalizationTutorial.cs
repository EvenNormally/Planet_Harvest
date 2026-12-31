using System.Collections.Generic;

namespace PlanetHarvest.UI
{
    public static partial class Localization
    {
        /// <summary>
        /// Texts of the tutorial (Progression/Tutorial): one "tip." text per step for the next-step card, measured by
        /// UiLayoutPlayTests.EveryTipFitsTheNextStepCard, so at most three arguments each. Keys arrive as arguments
        /// (UI/TutorialText), never as fixed letters; a ".pad" variant stands in where a gamepad has no key for the way.
        /// German is the authoring language.
        /// </summary>
        private static readonly Dictionary<string, (string de, string en)> TutorialTexts = new Dictionary<string, (string, string)>
        {
            // --- chapter 1: the landing contract
            ["tip.move"] = ("[{0}] laufen, [{1}] sprinten, [{2}] springen. Gegen Fels laufen und [{2}] halten: klettern.",
                "[{0}] to walk, [{1}] to sprint, [{2}] to jump. Walk against rock and hold [{2}]: climb."),
            ["tip.mine"] = ("[{0}] auf den Boden: 1 Klick = 1 m³ in den Rucksack. Halten wirkt erst mit dem Saugrüssel.",
                "[{0}] on the ground: 1 click = 1 m³ into your backpack. Holding needs the suction trunk."),
            ["tip.gather"] = ("Die Leiste oben links zeigt, was die Stufe braucht. Für den Landevertrag: Erde von der Oberfläche, Stein liegt gleich darunter.",
                "The strip at the top left shows what the stage needs. For the landing contract: soil from the surface, stone lies right below."),
            ["tip.unload"] = ("Über die Brücke zum Annahme-Trichter der Kanone, dort [{0}] halten: Was die Stufe braucht, füllt ihre Kapseln.",
                "Cross the bridge to the cannon's intake hopper and hold [{0}]: what the stage needs fills its capsules."),
            ["tip.fill"] = ("Die Kapseln sind noch nicht voll. Hol, was fehlt, und lade wieder am Annahme-Trichter ab.",
                "The capsules are not full yet. Fetch what is missing and unload at the intake hopper again."),
            ["tip.arm"] = ("Der Laderarm bringt die vollen Kapseln ins Rohr, das dauert etwa eine Minute. Was du jetzt am Trichter abgibst, wird sofort verkauft.",
                "The loader arm carries the full capsules into the barrel, about a minute. What you hand in at the hopper now is sold at once."),
            ["tip.fire"] = ("Alles im Rohr! Am Feuerpult auf dem Deck [{0}] halten. Jede Stufe hat genau einen Schuss.",
                "All in the barrel! Hold [{0}] at the firing console on the deck. Every stage has exactly one shot."),
            ["tip.shot"] = ("Der Schuss fliegt: Die Prämie kommt bei der Ankunft, dann öffnet die nächste Stufe. Erz so lange behalten, jetzt würde es nur verkauft.",
                "The shot is on its way: the reward comes on arrival, then the next stage opens. Keep ore until then, now it would only be sold."),

            // --- chapter 2: the intake hopper pays between the stages
            ["tip.sell"] = ("Der Annahme-Trichter zahlt sofort, was die Stufe nicht braucht oder ihre volle Kapsel nicht fasst. So verdienst du zwischen den Stufen: Verkaufe eine Ladung.",
                "The intake hopper pays at once for what the stage does not need or its full capsule cannot hold. That is how you earn between stages: sell a load."),
            ["tip.stand"] = ("[{0}] am Fuß des Rohrs öffnet den Ladestand: jede Kapsel, der Laderarm und die Summe deiner Verkäufe.",
                "[{0}] at the foot of the barrel opens the loading station: every capsule, the loader arm and the sum of your sales."),

            // --- chapter 3: upgrades at the station
            ["tip.teleport"] = ("Der Teleporter steht auf dem Balkon hinter dem Annahme-Trichter: [{0}] auf dem Feld, dann die Orbitalstation wählen.",
                "The teleporter stands on the balcony behind the intake hopper: [{0}] on the pad, then choose the orbital station."),
            ["tip.cupola"] = ("Geh in die Kuppel der Station. Ihre Klappen sind noch zu: Dahinter liegt der Planet, den du abbaust.",
                "Walk into the cupola of the station. Its shutters are still closed: behind them lies the planet you are mining."),
            ["tip.toolstage"] = ("Station, Ausbauraum: [{0}] am Pult Werkzeugstufen und die nächste Stufe deines Werkzeugs kaufen ({1} Cr). Sie baut mehr je Klick ab.",
                "Station, upgrade room: [{0}] at the tool stages desk and buy the next stage of your tool ({1} Cr). It cuts more per click."),
            ["tip.backpack"] = ("Im Ausbauraum der Station: [{0}] am Pult Rucksack und die nächste Größe kaufen ({1} Cr). Mehr je Gang heißt weniger Wege.",
                "In the station's upgrade room: [{0}] at the backpack desk and buy the next size ({1} Cr). More per trip means fewer trips."),
            ["tip.skills"] = ("Neue Werkzeuge hängen an der Werkzeugwand der Station (ansehen, [{0}]) und kommen mit den Stufen. [{1}] öffnet überall die Fähigkeiten.",
                "New tools hang on the station's tool wall (look, [{0}]) and come with the stages. [{1}] opens the skills anywhere."),
            ["tip.skills.pad"] = ("Neue Werkzeuge hängen an der Werkzeugwand der Station (ansehen, [{0}]) und kommen mit den Stufen. Sieh dir dort einmal die Fähigkeiten an.",
                "New tools hang on the station's tool wall (look, [{0}]) and come with the stages. Have a look at the skills there."),
            ["tip.return"] = ("Zurück zum Planeten: [{0}] auf dem Teleporterfeld der Station.",
                "Back to the planet: [{0}] on the station's teleporter pad."),

            // --- chapter 4: the first tractor line
            ["tip.funnel"] = ("[{0}] öffnet den Bauplan: unter Logistik den Sammeltrichter wählen und nahe der Kanone setzen ({1} Cr). Mit ihm beginnt eine Traktorleitung.",
                "[{0}] opens the build plan: choose the collector hopper under Logistics and place it near the cannon ({1} Cr). A tractor line starts with it."),
            ["tip.masts"] = ("[{0}] nimmt das Mastwerkzeug: den Sammeltrichter anklicken, dann Masten setzen, höchstens {1} m auseinander ({2} Cr je Mast).",
                "[{0}] takes the mast tool: click the collector hopper, then place masts, at most {1} m apart ({2} Cr per mast)."),
            ["tip.masts.pad"] = ("Bauplan, Logistik, Mast: den Sammeltrichter anklicken, dann Masten setzen, höchstens {1} m auseinander ({2} Cr je Mast).",
                "Build plan, Logistics, mast: click the collector hopper, then place masts, at most {1} m apart ({2} Cr per mast)."),
            ["tip.port"] = ("Mit dem Mastwerkzeug einen Port an der Kanone anklicken, höchstens {0} m vom letzten Mast. Nichts verknüpft sich von selbst.",
                "Click a port at the cannon with the mast tool, at most {0} m from the last mast. Nothing links itself."),
            ["tip.feed"] = ("[{0}] am Sammeltrichter öffnet sein Fenster, noch einmal [{0}] wirft den Rucksack ein. Die Leitung trägt nur das Material ihres Ports.",
                "[{0}] at the collector hopper opens its window, [{0}] again throws your backpack in. The line carries only the material of its port."),
            ["tip.overview"] = ("[{0}] färbt jede Leitung nach ihrem Zustand: grün läuft, orange staut sich, rot ist unterbrochen.",
                "[{0}] colours every line by its state: green runs, orange is backed up, red is broken."),
            ["tip.overview.pad"] = ("Die Logistikübersicht im Inventar zeigt jede Leitung mit ihrem Zustand: läuft, staut sich oder ist unterbrochen.",
                "The logistics overview in the inventory shows every line with its state: running, backed up or broken."),

            // --- chapter 5: building
            ["tip.place"] = ("Im Bauplan [{0}] ein Teil wählen, etwa eine Bodenplatte unter Konstruktion. In der Vorschau baut [{1}], [{2}] bricht ab.",
                "Choose a part in the build plan [{0}], for example a floor plate under Construction. In the preview [{1}] builds, [{2}] cancels."),
            ["tip.remove"] = ("[{0}] startet den Abbaumodus: Was du anvisierst und anklickst, verschwindet, und du bekommst den vollen Preis zurück. Probier es aus.",
                "[{0}] starts the dismantling mode: what you aim at and click is removed, and you get the full price back. Try it."),
            ["tip.remove.pad"] = ("Abbauen im Bauplan startet den Abbaumodus: Was du anvisierst, verschwindet, und du bekommst den vollen Preis zurück. Probier es aus.",
                "Dismantle in the build plan starts the dismantling mode: what you aim at is removed, and you get the full price back. Try it."),
            ["tip.window"] = ("[{0}] an Sammeltrichter, Mast oder Gebäude öffnet sein Fenster: Es zeigt, was das Gerät gerade tut und was ihm fehlt.",
                "[{0}] at a collector hopper, mast or building opens its window: it shows what the device is doing and what it lacks."),
            ["tip.onward"] = ("Das war die Einführung. Jede Stufe schaltet Werkzeuge, Gebäude und Fahrzeuge frei, der Bauplan zeigt, was kommt. Nachlesen: Pause, Anleitung.",
                "That was the introduction. Every stage unlocks tools, buildings and vehicles, the build plan shows what is coming. Read it again: Pause, Guide."),

            // Short of credits: {0} what is missing, {1} what for.
            ["tip.short"] = ("Für {1} fehlen noch {0} Cr. Verkaufe am Annahme-Trichter, was die Stufe nicht braucht.",
                "{1} needs {0} Cr more. Sell what the stage does not need at the intake hopper."),
            ["tutorial.goal.toolstage"] = ("die Werkzeugstufe", "The tool stage"),
            ["tutorial.goal.backpack"] = ("den größeren Rucksack", "The larger backpack"),
            ["tutorial.goal.funnel"] = ("den Sammeltrichter", "The collector hopper"),
            ["tutorial.goal.masts"] = ("den ersten Mast", "The first mast"),

            // Card heading, messages and the page in the pause menu.
            ["tutorial.heading"] = ("KAPITEL {0}/{1} · {2}", "CHAPTER {0}/{1} · {2}"),
            ["tutorial.chapter.0"] = ("Landevertrag", "Landing contract"),
            ["tutorial.chapter.1"] = ("Trichter", "Hopper"),
            ["tutorial.chapter.2"] = ("Ausbau", "Upgrades"),
            ["tutorial.chapter.3"] = ("Traktorleitung", "Tractor line"),
            ["tutorial.chapter.4"] = ("Bauen", "Building"),
            ["tutorial.chapterDone"] = ("Kapitel geschafft: {0}", "Chapter done: {0}"),
            ["tutorial.done"] = ("Einführung abgeschlossen", "Introduction complete"),
            ["tutorial.title"] = ("Anleitung", "Guide"),
            ["tutorial.subtitle"] = ("Die ersten Schritte, Kapitel für Kapitel", "The first steps, chapter by chapter"),
            ["tutorial.progress"] = ("{0} / {1}", "{0} / {1}"),
            ["tutorial.tipsOn"] = ("Hinweise im HUD: an", "Hints in the HUD: on"),
            ["tutorial.tipsOff"] = ("Hinweise im HUD: aus", "Hints in the HUD: off"),
            ["tutorial.close"] = ("Schließen", "Close"),
            ["tutorial.mark.teleporter"] = ("Teleporter", "Teleporter"),
            ["tutorial.mark.cupola"] = ("Kuppel", "Cupola"),
            ["frame.tutorial"] = ("Anleitung", "Guide"),
        };
    }
}
