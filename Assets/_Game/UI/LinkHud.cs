using System.Text;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// HUD text of the link mode (#233): the chosen chain with its sources or target, the aimed object with what LMB does
    /// (or why it is refused), and the controls with the keys really bound. Rebuilt only when
    /// <see cref="EarthMining.LinkRevision"/>, the language or the bindings change.
    /// </summary>
    public static class LinkHud
    {
        public const string ApplyAction = "Build/Confirm", BackAction = "Build/Cancel";
        private const string Ok = "#78E8B0", Refused = "#FF7A68", Amber = "#F0BA42", Muted = "#C4CCDE";
        private static readonly StringBuilder text = new StringBuilder(256);

        /// <summary>The controls with the keys really bound, as a key line for <see cref="ActionGuide.Parse(string, System.Collections.Generic.List{GuideRow})"/>.</summary>
        public static string KeyLine() => Localization.Format("link.hint", InputHints.Chip(ApplyAction), InputHints.Chip(BackAction));

        /// <summary>Body and keys in one text.</summary>
        public static string Compose(EarthMining mining) => Body(mining) + "\n<size=85%>" + UiText.Keys(KeyLine()) + "</size>";

        /// <summary>The chosen chain, the aimed object with what the confirm key does, and the linked sources. No keys.</summary>
        public static string Body(EarthMining mining)
        {
            text.Clear();
            text.Append(Localization.Text("link.title")).Append("  ·  ");
            var line = mining.LinkLine;
            var beams = mining.Beams;
            if (line != null && beams)
            {
                int number = IndexOf(beams, line) + 1;
                if (mining.LinkFeeds) text.Append(Localization.Format("link.feedMode", number, line.FeederList.Count, BeamLinks.MaxFeeders));
                else text.Append(Localization.Format("link.targetMode", number, TargetName(mining, line)));
                text.Append("  ·  ");
            }
            var aim = mining.LinkAimed;
            if (mining.CarriedBox >= 0 && aim.Kind == LinkAimKind.None)
                text.Append("<color=").Append(Muted).Append('>').Append(Localization.Text("link.boxCarry")).Append("</color>");
            else if (aim.Kind == LinkAimKind.None)
                text.Append("<color=").Append(Muted).Append('>')
                    .Append(Localization.Text(line == null ? "link.pickLine" : mining.LinkFeeds ? "link.aimSource" : "link.aimTarget"))
                    .Append("</color>");
            else if (aim.Kind == LinkAimKind.Node)
                text.Append("<color=").Append(Ok).Append('>')
                    .Append(Localization.Format("link.selectLine", IndexOf(beams, aim.Line) + 1)).Append("</color>");
            else
            {
                string action = aim.Kind == LinkAimKind.Box ? Localization.Text("link.boxPick")
                    : aim.Kind == LinkAimKind.BoxPlace ? Localization.Text("link.boxPlace")
                    : aim.Kind == LinkAimKind.Source ? Localization.Format(aim.Undo ? "link.disconnect" : "link.connect", aim.Name)
                    : Localization.Format(aim.Undo ? "link.clearTarget" : "link.setTarget", aim.Name);
                if (aim.Allowed) text.Append("<color=").Append(aim.Undo ? Amber : Ok).Append('>').Append(action).Append("</color>");
                else
                {
                    text.Append(aim.Name).Append("  ·  <color=").Append(Refused).Append('>');
                    if (aim.ProblemArgument != null)
                    {
                        var parts = aim.ProblemArgument.Split('|');
                        text.Append(parts.Length > 1 ? Localization.Format(aim.Problem, parts[0], parts[1]) : Localization.Format(aim.Problem, parts[0]));
                    }
                    else text.Append(Localization.Text(aim.Problem));
                    text.Append("</color>");
                }
            }
            if (line != null && mining.LinkFeeds && beams) AppendSources(mining, line);
            return text.ToString();
        }

        /// <summary>Name of a chain's target (port material, building) or "no target".</summary>
        public static string TargetName(EarthMining mining, BeamLine line)
        {
            if (line.Port > 0)
            {
                var material = mining.Beams.PortMaterial(line.Port);
                return Localization.Format("link.port", material != Mining.MaterialId.None ? material.Name() : line.Port.ToString());
            }
            if (line.Into != null) return Localization.Text("beam.junction") + " " + line.Into.Id;
            if (line.EndpointId > 0 && mining.Buildings)
            {
                var hint = mining.Buildings.Hint(line.EndpointId);
                if (hint.Valid) return Localization.Text(hint.NameKey);
            }
            return Localization.Text("link.noTargetYet");
        }

        /// <summary>What a link does right now, in words ("running", "waiting: source empty", "14.2 m away, reach 12 m" …).</summary>
        public static string StateText(BeamNetwork beams, BeamLine line, in BeamLinkRef link)
        {
            var state = beams.FeedState(line, link);
            var source = state == BeamLinkState.TooFar ? beams.FindSource(link) : null;
            return source != null ? Localization.Format("link.tooFarBy", beams.FeedDistance(line, source), source.SupplyRange)
                : Localization.Text("link.state." + (int)state);
        }

        /// <summary>Second line: every linked source with what its link does.</summary>
        private static void AppendSources(EarthMining mining, BeamLine line)
        {
            var feeders = line.FeederList;
            text.Append("\n<size=85%>");
            if (feeders.Count == 0) { text.Append(Localization.Text("link.sourcesNone")).Append("</size>"); return; }
            var names = new StringBuilder(96);
            for (int i = 0; i < feeders.Count; i++)
            {
                if (i > 0) names.Append(", ");
                names.Append(SourceName(mining, feeders[i]));
                var state = mining.Beams.FeedState(line, feeders[i]);
                names.Append(" (<color=").Append(state == BeamLinkState.Flowing ? Ok : state == BeamLinkState.Empty ? Muted : Amber).Append('>')
                    .Append(StateText(mining.Beams, line, feeders[i])).Append("</color>)");
            }
            text.Append(Localization.Format("link.sourcesOf", names.ToString())).Append("</size>");
        }

        public static string SourceName(EarthMining mining, in BeamLinkRef link)
        {
            if (link.Device == BeamDevice.RobotBox) return Localization.Text("link.robotBox");
            string name = mining.Buildings && mining.Buildings.Hint(link.id).Valid ? Localization.Text(mining.Buildings.Hint(link.id).NameKey)
                : Localization.Text("link.noSource");
            bool lettered = link.outlet > 0 || (mining.Buildings && mining.Buildings.Ledger.Find(link.id)?.Kind == Buildings.BuildingKind.Sorter);
            return lettered ? Localization.Format("link.outlet", name, (char)('A' + link.outlet)) : name;
        }

        private static int IndexOf(BeamNetwork beams, BeamLine line)
        {
            var lines = beams.Lines;
            for (int i = 0; i < lines.Count; i++) if (lines[i] == line) return i;
            return -1;
        }
    }
}
