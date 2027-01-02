using System.Collections.Generic;
using System.Globalization;
using PlanetHarvest.Buildings;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using UnityEngine;

namespace PlanetHarvest.UI
{
    /// <summary>One connection of a device, standing or possible: a source of a chain, a chain's target, or a drone route.</summary>
    public struct DeviceLink
    {
        public BeamLine Line;
        /// <summary>True: the chain's target (<see cref="Port"/> or <see cref="Endpoint"/>); false: its source (<see cref="Source"/>).</summary>
        public bool IsTarget;
        public BeamLinkRef Source;
        public int Port, Endpoint;
        /// <summary>Drone route: the building at its other end (0 for beams).</summary>
        public int Partner;
        public string Name, State;
        public SheetTone Tone;
        /// <summary>Only for possible connections: it can be made now.</summary>
        public bool Possible;
        public float Distance;
    }

    /// <summary>
    /// Connections of a building, chain or robot for its window (ENTSCHEIDUNGEN.md #246): what is linked and what it does,
    /// and every partner that could be linked with its distance or the reason why not. Reads only; changes go through
    /// <see cref="EarthMining.LinkSource(BeamLine, BeamLinkRef, bool)"/> and <see cref="EarthMining.SetLineTarget(BeamLine, int, int)"/>.
    /// </summary>
    public static class DeviceLinks
    {
        private static readonly List<BeamLinkRef> outlets = new List<BeamLinkRef>(4);

        public static string LineName(EarthMining mining, BeamLine line)
        {
            if (!string.IsNullOrEmpty(line?.Name)) return line.Name;
            var lines = mining.Beams.Lines;
            for (int i = 0; i < lines.Count; i++) if (lines[i] == line) return Localization.Format("device.chain", i + 1);
            return string.Empty;
        }

        public static bool HasInlet(EarthMining mining, in DeviceTarget target) =>
            (target.Kind == DeviceKind.Node && mining.Beams.JunctionOf(target.Line, target.Node) == null) ||
            (target.Kind == DeviceKind.Building && mining.Buildings.Ledger.Find(target.Id) is Building b &&
             (BuildingSheet.HasInlet(b.Kind) || b.Kind == BuildingKind.DroneReceiver));

        public static bool HasOutlet(EarthMining mining, in DeviceTarget target) => target.Kind == DeviceKind.Robot || (target.Kind == DeviceKind.Node && HasInlet(mining, target)) ||
            (mining.Buildings.Ledger.Find(target.Id) is Building b && (BuildingSheet.HasOutlet(b.Kind) || b.Kind == BuildingKind.DroneSender));

        /// <summary>The other end is chosen in the routes part, not by linking a chain.</summary>
        public static bool ByDrone(EarthMining mining, in DeviceTarget target, bool incoming) => target.Kind == DeviceKind.Building &&
            mining.Buildings.Ledger.Find(target.Id)?.Kind == (incoming ? BuildingKind.DroneReceiver : BuildingKind.DroneSender);

        /// <summary>Standing connections on one side of the device.</summary>
        public static void Existing(EarthMining mining, in DeviceTarget target, bool incoming, List<DeviceLink> into)
        {
            into.Clear();
            var beams = mining.Beams;
            if (ByDrone(mining, target, incoming)) { Routes(mining, target.Id, incoming, into); return; }
            if (!beams) return;
            if (target.Kind == DeviceKind.Node)
            {
                if (!incoming) { if (target.Line.HasTarget) into.Add(Target(mining, target.Line, LinkHud.TargetName(mining, target.Line))); return; }
                for (int i = 0; i < target.Line.FeederList.Count; i++)
                    into.Add(Feed(mining, target.Line, target.Line.FeederList[i], LinkHud.SourceName(mining, target.Line.FeederList[i])));
                return;
            }
            var lines = beams.Lines;
            for (int l = 0; l < lines.Count; l++)
            {
                var line = lines[l];
                if (incoming)
                {
                    if (line.EndpointId == target.Id) into.Add(Target(mining, line, LineName(mining, line)));
                    continue;
                }
                Outlets(mining, target);
                for (int o = 0; o < outlets.Count; o++)
                    for (int f = 0; f < line.FeederList.Count; f++)
                        if (line.FeederList[f] == outlets[o])
                            into.Add(Feed(mining, line, outlets[o], Lettered(mining, outlets[o], LineName(mining, line) + " → " + LinkHud.TargetName(mining, line))));
            }
        }

        /// <summary>Everything that could be linked on one side: possible ones first, then by distance.</summary>
        public static void Candidates(EarthMining mining, in DeviceTarget target, bool incoming, List<DeviceLink> into)
        {
            into.Clear();
            var beams = mining.Beams;
            if (!beams) return;
            if (target.Kind == DeviceKind.Node)
            {
                var line = target.Line;
                if (incoming)
                {
                    for (int s = 0; s < beams.Sources.Count; s++)
                    {
                        var link = BeamNetwork.LinkOf(beams.Sources[s]);
                        if (beams.Sources[s].Water == line.Water && !Contains(line, link)) into.Add(FeedOption(mining, line, link, LinkHud.SourceName(mining, link)));
                    }
                }
                else
                {
                    for (int port = 1; port <= beams.PortCount; port++)
                    {
                        var material = beams.PortMaterial(port);
                        if (port == line.Port || material == MaterialId.None || (material == MaterialId.Water) != line.Water) continue;
                        into.Add(TargetOption(mining, line, port, 0, Localization.Format("link.port", material.Name()), beams.PortPoint(port)));
                    }
                    for (int e = 0; e < beams.Endpoints.Count; e++)
                    {
                        var endpoint = beams.Endpoints[e];
                        if (endpoint is BeamJunction || endpoint.EndpointId == line.EndpointId || endpoint.Water != line.Water) continue;
                        into.Add(TargetOption(mining, line, 0, endpoint.EndpointId, BuildingName(mining, endpoint.EndpointId), endpoint.InletPosition));
                    }
                }
            }
            else if (incoming)
            {
                var endpoint = beams.FindEndpoint(target.Id);
                for (int l = 0; endpoint != null && l < beams.Lines.Count; l++)
                {
                    var line = beams.Lines[l];
                    if (line.EndpointId == target.Id || line.Water != endpoint.Water) continue;
                    string name = LineName(mining, line);
                    // Linking takes the chain away from where it delivers now: the row says so.
                    if (line.HasTarget) name = Localization.Format("device.chainNow", name, LinkHud.TargetName(mining, line));
                    into.Add(TargetOption(mining, line, 0, target.Id, name, endpoint.InletPosition));
                }
            }
            else
            {
                Outlets(mining, target);
                for (int o = 0; o < outlets.Count; o++)
                {
                    var source = beams.FindSource(outlets[o]);
                    for (int l = 0; source != null && l < beams.Lines.Count; l++)
                    {
                        var line = beams.Lines[l];
                        if (line.Water != source.Water || Contains(line, outlets[o])) continue;
                        into.Add(FeedOption(mining, line, outlets[o], Lettered(mining, outlets[o], LineName(mining, line) + " → " + LinkHud.TargetName(mining, line))));
                    }
                }
            }
            into.Sort((a, b) => a.Possible != b.Possible ? (a.Possible ? -1 : 1) : a.Distance.CompareTo(b.Distance));
        }

        /// <summary>Makes or takes off a connection (a guest asks the host).</summary>
        public static bool Apply(EarthMining mining, in DeviceLink link, bool unlink) => link.Line != null &&
            (link.IsTarget ? mining.SetLineTarget(link.Line, unlink ? 0 : link.Port, unlink ? 0 : link.Endpoint)
                : mining.LinkSource(link.Line, link.Source, unlink));

        // ------------------------------------------------------------------ rows

        private static DeviceLink Target(EarthMining mining, BeamLine line, string name)
        {
            var status = mining.DeviceStatus(DeviceTarget.Of(line, 0));
            return new DeviceLink { Line = line, IsTarget = true, Port = line.Port, Endpoint = line.EndpointId, Name = name,
                State = DeviceText.Status(status), Tone = status.Tone };
        }

        private static DeviceLink Feed(EarthMining mining, BeamLine line, in BeamLinkRef source, string name)
        {
            var state = mining.Beams.FeedState(line, source);
            return new DeviceLink { Line = line, Source = source, Name = name, State = LinkHud.StateText(mining.Beams, line, source),
                Tone = state == BeamLinkState.Flowing ? SheetTone.Good : state == BeamLinkState.Empty ? SheetTone.Idle : SheetTone.Warning };
        }

        private static DeviceLink FeedOption(EarthMining mining, BeamLine line, in BeamLinkRef link, string name)
        {
            var beams = mining.Beams;
            var source = beams.FindSource(link);
            string problem = beams.FeedProblem(line, link);
            float distance = beams.FeedDistance(line, source);
            return new DeviceLink { Line = line, Source = link, Name = name, Distance = distance, Possible = problem == null,
                Tone = problem == null ? SheetTone.Good : SheetTone.Idle,
                State = Reason(problem, distance, source.SupplyRange) };
        }

        private static DeviceLink TargetOption(EarthMining mining, BeamLine line, int port, int endpoint, string name, Vector3 point)
        {
            var beams = mining.Beams;
            string problem = beams.TargetProblem(line, port, endpoint, out object argument);
            float distance = Vector3.Distance(beams.Orb(line, line.MastCount), point);
            if (argument is Vector2 span) distance = span.x;
            return new DeviceLink { Line = line, IsTarget = true, Port = port, Endpoint = endpoint, Name = name, Distance = distance,
                Possible = problem == null, Tone = problem == null ? SheetTone.Good : SheetTone.Idle,
                State = Reason(problem, distance, argument is Vector2 reach ? reach.y : 0) };
        }

        /// <summary>"8 m", "14.2 m away, reach 12 m" or the rule that forbids it.</summary>
        private static string Reason(string problem, float distance, float range)
        {
            if (problem == null) return Localization.Format("device.metres", distance.ToString("0.#", CultureInfo.CurrentCulture));
            if ((problem == "link.tooFar" || problem == "build.portDistance") && range > 0) return Localization.Format("link.tooFarBy", distance, range);
            return Localization.Text(problem);
        }

        private static void Routes(EarthMining mining, int id, bool incoming, List<DeviceLink> into)
        {
            var ledger = mining.Buildings.Ledger;
            for (int i = 0; i < ledger.Count; i++)
            {
                var sender = ledger[i];
                if (sender.Kind != BuildingKind.DroneSender) continue;
                int receiver = CourierRules.Target(sender.Config);
                if (incoming ? receiver != id : sender.Id != id || ledger.Find(receiver) == null) continue;
                string problem = CourierRules.Problem(ledger, sender);
                int partner = incoming ? sender.Id : receiver;
                into.Add(new DeviceLink { Partner = partner, Name = BuildingName(mining, partner), Tone = problem == null ? SheetTone.Good : SheetTone.Warning,
                    State = problem != null ? Localization.Text(problem) : Localization.Format("device.dronesAway", CourierRules.Away(ledger.Couriers, sender.Id)) });
            }
        }

        private static string BuildingName(EarthMining mining, int id)
        {
            var hint = mining.Buildings.Hint(id);
            return hint.Valid ? Localization.Text(hint.NameKey) : Localization.Text("link.noTargetYet");
        }

        private static string Lettered(EarthMining mining, in BeamLinkRef outlet, string name) =>
            outlet.IsBuilding && BuildingSheet.Outlets(mining.Buildings.Ledger.Find(outlet.id)) > 1 ? (char)('A' + outlet.outlet) + ":  " + name : name;

        private static void Outlets(EarthMining mining, in DeviceTarget target)
        {
            outlets.Clear();
            if (target.Kind == DeviceKind.Robot)
            {
                int index = mining.RobotIndex(target);
                if (index >= 0) outlets.Add(mining.FleetOf(target.Fleet).BoxLink(index));
                return;
            }
            int count = BuildingSheet.Outlets(mining.Buildings.Ledger.Find(target.Id));
            for (int o = 0; o < count; o++) outlets.Add(new BeamLinkRef(BeamDevice.Building, target.Id, o));
        }

        private static bool Contains(BeamLine line, in BeamLinkRef link)
        {
            for (int i = 0; i < line.FeederList.Count; i++) if (line.FeederList[i] == link) return true;
            return false;
        }
    }

    /// <summary>Names and status sentences of a device, shared by its window and the aim hint.</summary>
    public static class DeviceText
    {
        public static string Status(in SheetStatus status)
        {
            string key = status.Key;
            if (status.A is 1)
            {
                if (key == "sheet.sender.away") key = "sheet.sender.one";
                else if (key == "sheet.collector.flying") key = "sheet.collector.one";
                else if (key == "sheet.workshop.busy") key = "sheet.workshop.one";
            }
            return Localization.Format(key, status.A, status.B, status.C);
        }

        public static Color32 Tone(SheetTone tone) => tone == SheetTone.Good ? UiKit.Mint : tone == SheetTone.Idle ? UiKit.Muted
            : tone == SheetTone.Warning ? UiKit.Selection : UiKit.Pink;

        private static string Hex(SheetTone tone) => ColorUtility.ToHtmlStringRGB(Tone(tone));

        public static string Name(EarthMining mining, in DeviceTarget target)
        {
            switch (target.Kind)
            {
                case DeviceKind.Building: return Localization.Text(mining.Buildings.Hint(target.Id).NameKey);
                case DeviceKind.Node:
                    if (mining.Beams.JunctionOf(target.Line, target.Node) is JunctionMast junction) return Localization.Text("beam.junction") + " " + junction.Id;
                    return target.Line.IsFunnel(target.Node) ? Localization.Text(target.Line.Water ? "building.waterbeam" : "building.hopper") + "  ·  " + DeviceLinks.LineName(mining, target.Line)
                        : Localization.Format("chain.mast", target.Line.MastNumber(target.Node)) + "  ·  " + DeviceLinks.LineName(mining, target.Line);
                default:
                    return Localization.Text(mining.FleetOf(target.Fleet).Spec.NameKey) + " " + (mining.RobotIndex(target) + 1);
            }
        }

        public static string Level(EarthMining mining, in DeviceTarget target)
        {
            if (target.Kind == DeviceKind.Node) return "Mk " + BeamTiers.Numeral(target.Line.Tier(target.Node));
            if (target.Kind != DeviceKind.Building) return string.Empty;
            var hint = mining.Buildings.Hint(target.Id);
            return hint.Tiers > 1 ? Localization.Format("device.level", hint.Level + 1, hint.Tiers) : string.Empty;
        }

        /// <summary>Build plan id (picture, purpose, help).</summary>
        public static string EntryId(EarthMining mining, in DeviceTarget target)
        {
            switch (target.Kind)
            {
                case DeviceKind.Building: return mining.Buildings.Ledger.Find(target.Id).Entry.Id;
                case DeviceKind.Node: return !target.Line.IsFunnel(target.Node) ? BeamTiers.Hovers(target.Line.Tier(target.Node)) ? "hovernode" : "mast" : target.Line.Water ? "waterbeam" : "hopper";
                default: return target.Fleet == RobotFleet.Giant ? "giant" : target.Fleet == RobotFleet.Sweeper ? "sweeper" : "robot";
            }
        }

        /// <summary>The three lines every device shows under the crosshair: name and level, state, the key that opens its window.</summary>
        public static string Aim(EarthMining mining, in DeviceTarget target)
        {
            var status = mining.DeviceStatus(target);
            string level = Level(mining, target);
            return Name(mining, target) + (level.Length > 0 ? "  ·  " + level : string.Empty) +
                "\n<color=#" + Hex(status.Tone) + ">" + Status(status) + "</color>\n" + Localization.Format("device.open", InputHints.Chip(InteractAction));
        }

        public const string InteractAction = "Player/Interact";
    }
}
