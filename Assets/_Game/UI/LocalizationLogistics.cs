using System.Collections.Generic;

namespace PlanetHarvest.UI
{
    public static partial class Localization
    {
        /// <summary>
        /// Texts of the logistics overhaul (ENTSCHEIDUNGEN.md #233 ff.: links, robot boxes, merger, sorter rules, water
        /// beams, drone stations). German is the authoring language. Keys must not repeat keys of the other tables.
        /// </summary>
        private static readonly Dictionary<string, (string de, string en)> LogisticsTexts = new Dictionary<string, (string, string)>
        {
            // Link mode (#233): {0}/{1} of link.hint are the bound keys as chips (apply, back/finish).
            ["link.title"] = ("Verknüpfen", "Link"),
            ["link.hint"] = ("{0} Ausführen   {1} Zurück / Beenden   [O] Beenden", "{0} Apply   {1} Back / finish   [O] Finish"),
            ["link.pickLine"] = ("Trichter anvisieren: Quellen verbinden  ·  Mast anvisieren: Ziel setzen  ·  Roboterkiste: versetzen",
                "Aim at a hopper: link sources  ·  aim at a mast: set the target  ·  robot box: move it"),
            ["link.boxPick"] = ("Kiste aufnehmen und versetzen", "Pick up the box and move it"),
            ["link.boxPlace"] = ("Kiste hier abstellen", "Set the box down here"),
            ["link.boxCarry"] = ("Boden anvisieren, um die Kiste abzustellen", "Aim at the ground to set the box down"),
            ["link.feedMode"] = ("Kette {0} · Quellen {1}/{2}", "Chain {0} · sources {1}/{2}"),
            ["link.targetMode"] = ("Kette {0} · Ziel: {1}", "Chain {0} · target: {1}"),
            ["link.selectLine"] = ("Kette {0} wählen", "Select chain {0}"),
            ["link.connect"] = ("{0} als Quelle verbinden", "Link {0} as a source"),
            ["link.disconnect"] = ("Quelle {0} lösen", "Unlink source {0}"),
            ["link.setTarget"] = ("Ziel {0} setzen", "Set target {0}"),
            ["link.clearTarget"] = ("Ziel {0} lösen", "Clear target {0}"),
            ["link.none"] = ("Nichts Verknüpfbares anvisiert", "Nothing linkable aimed at"),
            ["link.aimSource"] = ("Quelle anvisieren (Kiste, Lager, Pumpe, Tank …)", "Aim at a source (box, store, pump, tank …)"),
            ["link.aimTarget"] = ("Ziel anvisieren (Port, Lager, Zusammenführer, Sortierer …)", "Aim at a target (port, store, merger, sorter …)"),
            ["link.noTargetYet"] = ("kein Ziel", "no target"),
            ["link.port"] = ("Port {0}", "Port {0}"),
            ["link.robotBox"] = ("Roboterkiste", "Robot box"),
            ["link.outlet"] = ("{0} · Auslass {1}", "{0} · outlet {1}"),
            ["link.sourcesOf"] = ("Quellen: {0}", "Sources: {0}"),
            ["link.sourcesNone"] = ("Quellen: keine", "Sources: none"),
            ["link.interrupted"] = ("unterbrochen", "interrupted"),
            // Refusals (BeamLinks.FeedProblem, BeamNetwork.TargetProblem).
            ["link.noSource"] = ("Keine Quelle", "No source"),
            ["link.already"] = ("Schon verbunden", "Already linked"),
            ["link.maxFeeders"] = ("Höchstens 8 Quellen je Kette", "At most 8 sources per chain"),
            ["link.ownTarget"] = ("Das ist das Ziel dieser Kette", "That is this chain's target"),
            ["link.tooFar"] = ("Auslass außer Reichweite des Trichters", "Outlet out of the hopper's reach"),
            ["link.circle"] = ("Das ergäbe einen Kreislauf", "That would make a loop"),
            ["link.noLine"] = ("Kette nicht mehr vorhanden", "Chain no longer exists"),
            ["link.noTarget"] = ("Kein gültiges Ziel", "Not a valid target"),
            ["link.targetDistance"] = ("Ziel {0} m entfernt · Reichweite {1} m", "Target {0} m away · reach {1} m"),
            // Results.
            ["link.linked"] = ("Quelle verbunden", "Source linked"),
            ["link.unlinked"] = ("Quelle gelöst", "Source unlinked"),
            ["link.targetSet"] = ("Ziel gesetzt", "Target set"),
            ["link.targetCleared"] = ("Ziel gelöst · die Kette nimmt nichts mehr auf", "Target cleared · the chain takes nothing in"),
            ["link.lineSelected"] = ("Kette {0} gewählt", "Chain {0} selected"),
            ["panel.link"] = ("Verknüpfen", "Link"),
            // Robot box (#237).
            ["box.hint"] = ("Kiste · {0} · {1}/{2} m³ · {3} · [E] in den Rucksack", "Box · {0} · {1}/{2} m³ · {3} · [E] into the backpack"),
            ["box.chains"] = ("{0} Kette(n) verknüpft", "{0} chain(s) linked"),
            ["box.noChain"] = ("keine Kette verknüpft [O]", "no chain linked [O]"),
            ["box.empty"] = ("Die Kiste ist leer", "The box is empty"),
            ["box.packFull"] = ("Rucksack voll", "Backpack full"),
            ["box.moved"] = ("Kiste versetzt", "Box moved"),
            ["box.inZone"] = ("Nicht in der Zone: dort wird gegraben", "Not inside the zone: it is dug there"),
            ["box.tooFar"] = ("Höchstens {0} m neben der Zone", "At most {0} m beside the zone"),
            ["box.moveHint"] = ("Kiste versetzen · {0} Setzen   {1} Abbrechen", "Move box · {0} place   {1} cancel"),
        };
    }
}
