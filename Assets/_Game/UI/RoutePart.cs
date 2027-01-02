using PlanetHarvest.Audio;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Face of a mast or hover node ("Gehäuse" look, ENTSCHEIDUNGEN.md #294, #594): the route it belongs to. On top its
    /// name; on the glass start and target as the two ends of a pipe, on it one point per node (larger with its tier, the
    /// weakest ones and the bottleneck in ochre) with dashes that run while material moves, and below what it carries and
    /// how much. Each end connects or takes off its link. The keys on the paint turn the route around or take it down
    /// from this mast on or as a whole. A route with several sources opens
    /// them on a page. Every change goes through <see cref="EarthMining"/> (a guest asks the host).
    /// </summary>
    public sealed class RoutePart : DevicePart
    {
        public const string PartName = "Strecke";
        public const string ReverseButton = "Strecke:Umdrehen", RemoveFromButton = "Strecke:AbHier",
            RemoveButton = "Strecke:Ganz", NameField = "Strecke:Name", RenameButton = "Strecke:Benennen";
        public const string CutStartButton = "Strecke:StartLösen", LinkStartButton = "Strecke:StartVerbinden", CutTargetButton = "Strecke:ZielLösen",
            LinkTargetButton = "Strecke:ZielVerbinden", SourcePrefix = "Strecke:QuelleLösen:", CloseSourcesButton = "Strecke:QuellenZu";
        private const float ConfirmSeconds = 4;
        private const float Width = 568, Gap = CasingKit.Gap, Half = (Width - Gap) * .5f;
        private const float NameHeight = 40, RenameWidth = 150;
        private const float GlassY = NameHeight + Gap, FreightY = 134, FreightHeight = 84, GlassHeight = FreightY + FreightHeight + 12;
        private const float EndsY = GlassY + GlassHeight + Gap, KeysY = EndsY + CasingKit.Row + Gap, KeyHeight = 40, NoteHeight = 42;
        /// <summary>Middle of the start's picture from the left edge (the target mirrors it), its size, and the names below.</summary>
        private const float NodeX = 100, NodeSize = 64, PathY = 52, TextWidth = 176, TextY = 88, TextHeight = 40;
        /// <summary>Points in the row; a longer chain puts several nodes into one point and shows the weakest of them.</summary>
        private const int MaxPoints = 22, MaxMaterials = 6;
        /// <summary>The pipe between the pictures, and the stretch of it on which the points stand.</summary>
        private const float PipeX = NodeX + NodeSize * .5f, PipeWidth = Width - PipeX * 2, PointsX = PipeX + 20, PointsWidth = Width - PointsX * 2;
        private const float SmallPoint = 17, PointGrowth = 4;
        private const float SourcesY = 54, SourceStep = 44;
        private const float RailWidth = 278, RailHeight = 32, RailX = (Width - RailWidth) * .5f, Channel = 16;
        private const float GateX = 94, GateY = 66, GateWidth = 120, GateHeight = 110, Device = 74, FocusRing = 84;
        private const float GateHit = 172, GateHitHeight = 172, GateLabel = 114, GateNameHeight = 31, GateVerb = 146;
        private const float RailInset = 28, UnderRail = 100, DirectionTop = 147, DirectionSize = 22;
        private const float BoardHeight = GlassHeight + CasingKit.Row + Gap, BoardFreight = BoardHeight - 12 - FreightHeight;

        /// <summary>One end of the route. A painted socket or, without the art, one of two keys below it.</summary>
        private sealed class End
        {
            public Image Picture;
            public TextMeshProUGUI Name, More, Verb;
            public CasingKey Cut, Link;
            public Button Control;
            public bool Links;
        }

        private sealed class SourceRow
        {
            public RectTransform Box;
            public Image Picture;
            public TextMeshProUGUI Name;
            public CasingKey Cut;
        }

        private readonly CasingKey[] keys = new CasingKey[3];
        private readonly TextMeshProUGUI[] notes = new TextMeshProUGUI[3];
        private readonly Image[] points = new Image[MaxPoints], materials = new Image[MaxMaterials];
        private readonly SourceRow[] sources = new SourceRow[BeamLinks.MaxFeeders];
        private End start, goal;
        private Sprite gate;
        private float Axis => gate ? GateY : PathY;
        private RectTransform page;
        private TMP_InputField field;
        private CasingKey rename;
        private TextMeshProUGUI placeholder, facts, limit, backlogName, backlogValue, pageTitle;
        private RectTransform here, marker;
        private CasingFlow dashes;
        private CasingGlide flow, backlog;
        private CasingReadout amount;
        private BeamLine shown;
        private int asked = -1, endsSeen, sourcesSeen, rateSeen = -1, capacitySeen = -1, revisionSeen = -1;
        private long backlogSeen = -1, roomSeen = -1;
        private float askedUntil;

        protected override string ObjectName => PartName;
        public override Vector2 Size => new Vector2(Width, KeysY + KeyHeight + 2 + NoteHeight);
        public override bool Glazed => false;
        /// <summary>The keys that link source and target stand in the face itself, the missing one in yellow.</summary>
        public override bool Offers(Buildings.SheetFix fix) => fix == Buildings.SheetFix.LinkIn || fix == Buildings.SheetFix.LinkOut;
        /// <summary>The key of the target; a route always shows one of the two.</summary>
        public override GameObject First => ListOpen ? sources[0].Cut.Object : goal.Control ? goal.Control.gameObject
            : goal.Cut.Object.activeSelf ? goal.Cut.Object : goal.Link.Object;
        /// <summary>The name is being typed: keys belong to the field.</summary>
        public bool Editing => field && field.isFocused;
        /// <summary>The page with the sources covers the face.</summary>
        private bool ListOpen => page && Casing.Page == page;

        protected override void Build(float w, float h)
        {
            field = CasingControls.Field(root, NameField, 0, 0, w - RenameWidth - Gap, NameHeight, BeamNetwork.MaxName, out placeholder);
            field.onSubmit.AddListener(_ => Rename());
            rename = CasingControls.Key(root, RenameButton, w - RenameWidth, 0, RenameWidth, NameHeight, Rename, size: 15);

            var rail = DeviceArtLibrary.Get("Strecke/RelayRail");
            if (rail) gate = DeviceArtLibrary.Get("Strecke/BeamGate");
            var glass = CasingKit.Pane(root, "Streckenbild", 0, GlassY, w, gate ? BoardHeight : GlassHeight, !gate).rectTransform;
            BuildChain(glass, w, rail);
            BuildFreight(glass, w, gate ? BoardFreight : FreightY);
            if (!gate)
            {
                start.Cut = EndKey(CutStartButton, 0, CutStart, Icon.StateCross);
                start.Link = EndKey(LinkStartButton, 0, () => Connect(true), Icon.ActLink);
                goal.Cut = EndKey(CutTargetButton, Half + Gap, CutTarget, Icon.StateCross);
                goal.Link = EndKey(LinkTargetButton, Half + Gap, () => Connect(false), Icon.ActLink);
            }
            BuildFunctions(w);
        }

        /// <summary>Start and target with a pipe between them, whose dashes run while material moves; on it the points.</summary>
        private void BuildChain(RectTransform glass, float w, Sprite rail)
        {
            if (gate)
            {
                CasingKit.Picture(glass, "Schiene", rail, RailX, GateY - RailHeight * .5f, RailWidth, RailHeight, Color.white);
                CasingKit.Picture(glass, "Richtung", CasingArt.Glyph(CasingGlyph.ChevronRight), (w - DirectionSize) * .5f,
                    DirectionTop, DirectionSize, DirectionSize, CasingKit.Cream);
            }
            else
            {
                var pipe = CasingGauges.Path(glass, "Rohr", PipeX, PathY - 8, PipeWidth, 16, CasingKit.Track, false, 10);
                pipe.Shape.SetPoint(0, 0, .5f);
                pipe.Shape.SetPoint(1, 1, .5f);
            }
            float x = gate ? RailX + Channel : PipeX;
            dashes = CasingGauges.Path(glass, "Fluss", x, Axis - 8, w - x * 2, 16, CasingKit.GlassLine, true, 4);
            dashes.Shape.SetPoint(0, 0, .5f);
            dashes.Shape.SetPoint(1, 1, .5f);
            start = gate ? MakeGate(glass, "Start", GateX, true) : MakeEnd(glass, "Start", NodeX);
            goal = gate ? MakeGate(glass, "Ziel", w - GateX, false) : MakeEnd(glass, "Ziel", w - NodeX);
            // Light ring behind the point of the node this window belongs to.
            here = MakePoint(glass, "Hier").rectTransform;
            for (int i = 0; i < MaxPoints; i++) points[i] = MakePoint(glass, "Punkt");
            marker = CasingKit.Picture(glass, "Engpass", IconKit.Get(Icon.StateTriangle, CasingKit.LampWarn), 0, 0, 14, 14, Color.white).rectTransform;
            float middle = gate ? GateX + GateHit * .5f + 6 : NodeX + TextWidth * .5f + 8;
            float header = gate ? middle : PipeX + 8;
            limit = CasingKit.Text(glass, "Engpass:Text", header, gate ? 8 : 4, w - header * 2, 18, 13, CasingKit.LampWarn,
                TextRole.Caption, true, TextAlignmentOptions.Center);
            facts = CasingKit.Text(glass, "Kennzahlen", middle, gate ? UnderRail : TextY, w - middle * 2, TextHeight, 13, CasingKit.Dim,
                TextRole.Body, false, TextAlignmentOptions.Center);
        }

        /// <summary>A single hit area covers the socket, its device and the action written below.</summary>
        private End MakeGate(RectTransform glass, string name, float middle, bool incoming)
        {
            const float edge = 8, centre = GateHit * .5f, top = GateY - edge;
            var hit = CasingKit.Box(glass, middle - centre, edge, GateHit, GateHitHeight, Color.clear);
            var zone = hit.rectTransform;
            var frame = CasingKit.Picture(zone, "Fassung", gate, centre - GateWidth * .5f, top - GateHeight * .5f, GateWidth, GateHeight, Color.white);
            var focus = CasingKit.Picture(zone, "Fokus", UiKit.Ring, centre - FocusRing * .5f, top - FocusRing * .5f,
                FocusRing, FocusRing, CasingKit.Readout);
            var end = new End
            {
                Picture = CasingKit.Picture(zone, name + ":Bild", null, centre - Device * .5f, top - Device * .5f, Device, Device, Color.white),
                Name = CasingKit.Text(zone, name, 2, GateLabel, GateHit - 4, GateNameHeight, 15, CasingKit.Cream, TextRole.Body, true, TextAlignmentOptions.Center),
                More = CasingKit.Text(zone, name + ":Weitere", 0, 0, 36, 24, 15, CasingKit.Readout, TextRole.Caption, true, TextAlignmentOptions.Center),
                Verb = CasingKit.Text(zone, "Befehl", 0, GateVerb, GateHit, 24, 15, CasingKit.Readout, TextRole.Value, true, TextAlignmentOptions.Center)
            };
            end.Control = CasingControls.DiagramKey(frame, () =>
            {
                if (end.Links) Connect(incoming);
                else if (incoming) CutStart();
                else CutTarget();
            }, focus, hit: hit);
            // A junction or a funnel is a fixed source, not a faded or missing device.
            var colours = end.Control.colors;
            colours.disabledColor = Color.white;
            end.Control.colors = colours;
            return end;
        }

        private static void GateAction(End end, bool incoming, bool cuts, bool links, bool primary, string word)
        {
            end.Links = links;
            end.Control.interactable = cuts || links;
            end.Control.gameObject.name = incoming
                ? cuts ? CutStartButton : links ? LinkStartButton : "Ursprung"
                : cuts ? CutTargetButton : LinkTargetButton;
            Put(end.Verb, cuts || links ? word : string.Empty);
            Tint(end.Verb, primary ? CasingKit.Primary : CasingKit.Readout);
        }

        private static End MakeEnd(RectTransform glass, string name, float middle) => new End
        {
            Picture = CasingGauges.Node(glass, name + ":Bild", middle - NodeSize * .5f, PathY - NodeSize * .5f, NodeSize, null),
            Name = CasingKit.Text(glass, name, middle - TextWidth * .5f, TextY, TextWidth, TextHeight, 15, CasingKit.Cream, TextRole.Body, true, TextAlignmentOptions.Center),
            More = CasingKit.Text(glass, name + ":Weitere", middle - NodeSize * .5f - 38, PathY - 12, 34, 24, 15, CasingKit.Readout, TextRole.Caption, true,
                TextAlignmentOptions.MidlineRight)
        };

        private static Image MakePoint(RectTransform glass, string name)
        {
            var point = CasingKit.Box(glass, 0, 0, 0, 0, CasingKit.Cream);
            point.name = name;
            point.sprite = CasingArt.Light;
            return point;
        }

        /// <summary>Left the throughput, right what is on the way and how much of it waits.</summary>
        private void BuildFreight(RectTransform glass, float w, float y)
        {
            const float edge = 12, left = 256, pad = 12, barY = FreightHeight - 20;
            float right = w - edge * 2 - left - Gap;
            var rate = CasingKit.Tile(glass, "Durchsatz", edge, y, left, FreightHeight).rectTransform;
            amount = CasingGauges.Readout(rate, "Menge", pad, 6, left - pad * 2, 26);
            flow = CasingGauges.Bar(rate, "Durchsatz:Balken", pad, barY, left - pad * 2, 9, 12, CasingKit.Readout);
            var freight = CasingKit.Tile(glass, "Fracht", edge + left + Gap, y, right, FreightHeight).rectTransform;
            for (int i = 0; i < MaxMaterials; i++)
            {
                materials[i] = CasingKit.Picture(freight, "Material", null, pad + i * 34, 7, 28, 28, Color.white);
                materials[i].gameObject.SetActive(false);
            }
            backlogName = CasingKit.Text(freight, "Rückstau", pad, 39, 90, 20, 13, CasingKit.Dim, TextRole.Caption);
            backlogValue = CasingKit.Text(freight, "Rückstau:Wert", pad + 94, 39, right - pad * 2 - 94, 20, 14, CasingKit.Cream, TextRole.Caption, true,
                TextAlignmentOptions.MidlineRight);
            backlog = CasingGauges.Bar(freight, "Rückstau:Balken", pad, barY, right - pad * 2, 9, 12, CasingKit.LampWarn);
        }

        private CasingKey EndKey(string name, float x, UnityAction action, Icon icon)
        {
            var key = CasingControls.Key(root, name, x, EndsY, Half, CasingKit.Row, action, size: 15);
            key.SetSymbol(IconKit.Get(icon, CasingKit.Cream));
            key.Show(false);
            return key;
        }

        private void BuildFunctions(float w)
        {
            string[] names = { ReverseButton, RemoveFromButton, RemoveButton };
            float width = (w - Gap * 2) / keys.Length;
            for (int i = 0; i < keys.Length; i++)
            {
                var action = (RouteAction)i;
                float x = i * (width + Gap);
                keys[i] = CasingControls.Key(root, names[i], x, KeysY, width, KeyHeight, () => Do(action), size: 14);
                notes[i] = CasingKit.Text(root, "Hinweis", x + 4, KeysY + KeyHeight + 2, width - 8, NoteHeight, 12, CasingKit.Cream, TextRole.Hint, false,
                    TextAlignmentOptions.Top);
            }
        }

        /// <summary>The page on which several sources are taken off one by one; it has room for as many as a chain can have.</summary>
        private void BuildSources(float w)
        {
            page = Casing.AddPage("Quellen");
            var pane = CasingKit.Pane(page, "Glas", 0, 0, w, Size.y, false);
            CasingKit.Stretch(pane.rectTransform, 0, 0, 0, 0);
            var glass = pane.rectTransform;
            CasingControls.Glyph(glass, CloseSourcesButton, 10, 10, 34, CasingGlyph.Back, () => ShowSources(false), ButtonVoice.Back);
            CasingKit.Hair(glass, 54, 14, 1.5f, 26);
            pageTitle = CasingKit.Text(glass, "Überschrift", 66, 9, w - 80, 34, 20, CasingKit.Cream, TextRole.Heading, true);
            const float edge = 12, height = SourceStep - 4, cut = 136;
            float width = w - edge * 2;
            for (int i = 0; i < sources.Length; i++)
            {
                int index = i;
                var row = sources[i] = new SourceRow { Box = CasingKit.Tile(glass, "Quelle", edge, SourcesY + i * SourceStep, width, height).rectTransform };
                row.Picture = CasingKit.Picture(row.Box, "Bild", null, 10, 5, 30, 30, Color.white);
                row.Name = CasingKit.Text(row.Box, "Name", 50, 0, width - 50 - cut - 12, height, 15, CasingKit.Cream, TextRole.Value, true);
                row.Cut = CasingControls.Key(row.Box, SourcePrefix + i, width - cut - 4, 3, cut, height - 6, () => CutSource(index), size: 14);
                row.Cut.SetSymbol(IconKit.Get(Icon.StateCross, CasingKit.Cream));
            }
        }

        // ------------------------------------------------------------------ changes

        private void Rename()
        {
            if (target.Line == null) return;
            mining.NameRoute(target.Line, field.text);
            window.Redraw();
        }

        private void CutStart()
        {
            var line = target.Line;
            if (line == null || line.FeederList.Count == 0) return;
            if (line.FeederList.Count > 1) ShowSources(true);
            else CutSource(0);
        }

        private void CutSource(int index)
        {
            var line = target.Line;
            if (line == null || index >= line.FeederList.Count) return;
            mining.LinkSource(line, line.FeederList[index], true);
            window.Redraw(ListOpen);
        }

        private void ShowSources(bool open)
        {
            if (open && !page) BuildSources(Width);
            Casing.Show(open ? page : null);
            window.Redraw(true);
        }

        private void CutTarget()
        {
            if (target.Line == null) return;
            mining.SetLineTarget(target.Line, 0, 0);
            window.Redraw();
        }

        /// <summary>Goes into the world with the mast tool at the open end of this route.</summary>
        private void Connect(bool incoming)
        {
            var line = target.Line;
            if (line != null) mining.StartBeamAt(DeviceTarget.Of(line, incoming ? 0 : line.NodeCount - 1), incoming);
        }

        /// <summary>Taking down asks first: the second click within a few seconds does it.</summary>
        private void Do(RouteAction action)
        {
            bool removes = action == RouteAction.RemoveFrom || action == RouteAction.Remove;
            if (removes && !mining.AtDevice(target))
            {
                mining.Notify(Localization.Text("device.tooFar"));
                window.Redraw();
                return;
            }
            if (removes && !Asked(action))
            {
                asked = (int)action;
                askedUntil = Time.unscaledTime + ConfirmSeconds;
                window.Redraw();
                return;
            }
            asked = -1;
            mining.ChangeRoute(target.Line, target.Node, action);
            window.Redraw();
        }

        private bool Asked(RouteAction action) => asked == (int)action && Time.unscaledTime <= askedUntil;

        // ------------------------------------------------------------------ filling

        protected override void Fill()
        {
            var line = target.Line;
            var beams = mining.Beams;
            if (line == null || !beams) return;
            bool other = line != shown;
            if (other)
            {
                shown = line;
                asked = -1;
                endsSeen = sourcesSeen = 0;
                field.DeactivateInputField();
                field.SetTextWithoutNotify(line.Name ?? string.Empty);
            }
            else if (!field.isFocused && !string.IsNullOrEmpty(line.Name) && field.text != line.Name) field.SetTextWithoutNotify(line.Name);
            if (revisionSeen != Localization.Revision)
            {
                // Another language: everything that is only written on a change is written again.
                revisionSeen = Localization.Revision;
                endsSeen = sourcesSeen = 0;
                rateSeen = capacitySeen = -1;
                backlogSeen = roomSeen = -1;
            }
            if (ListOpen && line.FeederList.Count < 2) Casing.Show(null);
            if (ListOpen)
            {
                // The face lies behind the page; it is written again when it is back.
                FillSources(line);
                return;
            }
            rename.SetText(Localization.Text("route.rename"));
            Put(placeholder, DeviceLinks.LineName(mining, line));
            FillEnds(line, beams);

            int weakest = BeamTiers.Highest, strongest = 0;
            for (int n = 0; n < line.NodeCount; n++)
            {
                weakest = Mathf.Min(weakest, line.Tier(n));
                strongest = Mathf.Max(strongest, line.Tier(n));
            }
            var status = beams.Status(line);
            FillChain(line, status, weakest, weakest < strongest);
            FillFreight(line, status, BeamTiers.CubicMetresPerMinute(weakest, beams.Settings.StepSeconds, line.Water), other);
            FillFunctions(line, beams);
        }

        private void FillFunctions(BeamLine line, BeamNetwork beams)
        {
            string turn = beams.ReverseProblem(line, out int cost, out object argument);
            Row(RouteAction.Reverse, cost > 0 && turn == null ? Localization.Format("route.reversePrice", cost) : Localization.Text("route.reverse"),
                turn != null ? Localization.Format(turn, argument) : null, turn == null);

            bool part = target.Node > 0 && line.JunctionAt(target.Node) == null;
            Row(RouteAction.RemoveFrom, Localization.Text(Asked(RouteAction.RemoveFrom) ? "device.demolishSure" : "route.removeFrom"),
                part ? Localization.Format("mast.refund", beams.RefundFrom(line, target.Node)) : Localization.Text("route.removeFromMast"), part);
            Row(RouteAction.Remove, Localization.Text(Asked(RouteAction.Remove) ? "device.demolishSure" : "route.removeAll"),
                Localization.Format("mast.refund", beams.RefundFrom(line, 0)), true);
        }

        private void Row(RouteAction action, string label, string note, bool usable)
        {
            var key = keys[(int)action];
            key.SetText(label);
            Color tone = Asked(action) ? CasingKit.LampFault : CasingKit.Cream;
            tone.a = usable ? 1 : .45f;
            if (key.Label.color != tone) key.Label.color = tone;
            if (key.Button.interactable != usable) key.Button.interactable = usable;
            Put(notes[(int)action], note ?? string.Empty);
        }

        // ------------------------------------------------------------------ start and target

        /// <summary>Everything the two ends and the list show, as one number: they are written again only when it changes.</summary>
        private static int EndsOf(BeamLine line)
        {
            int hash = 17;
            for (int i = 0; i < line.FeederList.Count; i++)
            {
                var link = line.FeederList[i];
                hash = hash * 31 + (int)link.Device;
                hash = hash * 31 + link.id;
                hash = hash * 31 + link.outlet;
            }
            hash = hash * 31 + line.Port;
            hash = hash * 31 + line.EndpointId;
            hash = hash * 31 + (line.Branch ? 1 : 0);
            return hash == 0 ? 1 : hash;
        }

        private void FillEnds(BeamLine line, BeamNetwork beams)
        {
            int ends = EndsOf(line);
            if (ends == endsSeen) return;
            endsSeen = ends;
            int count = line.FeederList.Count;
            // A funnel is filled by hand and takes no source, the link of a branch is cut at its junction.
            bool cuts = count > 0, links = count == 0 && !line.Branch && !line.IsFunnel(0);
            if (cuts) Write(start, SourcePicture(line.FeederList[0]), LinkHud.SourceName(mining, line.FeederList[0]), true);
            else if (line.Branch) Write(start, GameIcons.Build("mast"), Localization.Text("beam.junction") + " " + line.From.Id, true);
            else if (line.IsFunnel(0)) Write(start, GameIcons.Build(line.Water ? "waterbeam" : "hopper"),
                Localization.Text(line.Water ? "building.waterbeam" : "building.hopper"), true);
            else Write(start, IconKit.Get(Icon.StateQuestion, CasingKit.Dim), Localization.Text("mast.free"), false);
            Put(start.More, count > 1 ? Localization.Format("mast.more", count - 1) : string.Empty);
            Write(goal, TargetPicture(line, beams), LinkHud.TargetName(mining, line), line.HasTarget);

            // The open end is what the route needs next: its key is the yellow one, the target before the start.
            string source = count > 1 ? Localization.Format("mast.sourcesOpen", count) : Localization.Text("mast.cutStart");
            if (gate)
            {
                GateAction(start, true, cuts, links, links && line.HasTarget, cuts ? source : Localization.Text("mast.linkStart"));
                GateAction(goal, false, line.HasTarget, !line.HasTarget, !line.HasTarget, Localization.Text(line.HasTarget ? "mast.cutTarget" : "mast.linkTarget"));
                return;
            }
            Offer(start.Cut, cuts, source);
            Offer(start.Link, links, Localization.Text("mast.linkStart"));
            Paint(start.Link, line.HasTarget);
            // Without a key for the start the one for the target takes the whole row.
            float x = cuts || links ? Half + Gap : 0;
            goal.Cut.Place(x, EndsY, Width - x);
            goal.Link.Place(x, EndsY, Width - x);
            Offer(goal.Cut, line.HasTarget, Localization.Text("mast.cutTarget"));
            Offer(goal.Link, !line.HasTarget, Localization.Text("mast.linkTarget"));
            Paint(goal.Link, true);
        }

        /// <summary>Shows a key with its word, or hides it. A key measures its word only while it is shown.</summary>
        private static void Offer(CasingKey key, bool there, string text)
        {
            key.Show(there);
            if (!there) return;
            key.SetText(text);
            key.Refit();
        }

        private static void Paint(CasingKey key, bool main)
        {
            key.SetLook(main ? KeyLook.Primary : KeyLook.Plain);
            key.SetSymbol(IconKit.Get(Icon.ActLink, main ? CasingKit.OnPrimary : CasingKit.Cream));
        }

        /// <summary>The page with the sources, one row with its key per source.</summary>
        private void FillSources(BeamLine line)
        {
            int ends = EndsOf(line);
            if (ends == sourcesSeen) return;
            sourcesSeen = ends;
            Put(pageTitle, Localization.Text("mast.sources"));
            int count = line.FeederList.Count;
            for (int i = 0; i < sources.Length; i++)
            {
                var row = sources[i];
                Show(row.Box, i < count);
                if (i >= count) continue;
                Put(row.Picture, SourcePicture(line.FeederList[i]));
                Put(row.Name, LinkHud.SourceName(mining, line.FeederList[i]));
                Offer(row.Cut, true, Localization.Text("device.disconnect"));
            }
        }

        private static void Write(End end, Sprite picture, string name, bool there)
        {
            Put(end.Picture, picture);
            Put(end.Name, name);
            end.Name.color = there ? CasingKit.Cream : CasingKit.LampWarn;
        }

        private Sprite SourcePicture(in BeamLinkRef link)
        {
            if (link.Device != BeamDevice.RobotBox) return BuildingPicture(link.id);
            Machines.RobotBox.TryParse(link.id, out var type, out _);
            return GameIcons.Build(type == Machines.RobotClass.Giant ? "giant" : type == Machines.RobotClass.Sweeper ? "sweeper" : "robot");
        }

        private Sprite TargetPicture(BeamLine line, BeamNetwork beams)
        {
            if (line.Port > 0)
            {
                var material = beams.PortMaterial(line.Port);
                return material != MaterialId.None ? GameIcons.Material(material) : GameIcons.Build("elevatorBase");
            }
            if (line.Into != null) return GameIcons.Build("mast");
            return line.EndpointId > 0 ? BuildingPicture(line.EndpointId) : IconKit.Get(Icon.StateQuestion, CasingKit.Dim);
        }

        private Sprite BuildingPicture(int id)
        {
            var building = mining.Buildings ? mining.Buildings.Ledger.Find(id) : null;
            return building != null ? GameIcons.Build(building.Entry.Id) : IconKit.Get(Icon.StateQuestion, CasingKit.Dim);
        }

        // ------------------------------------------------------------------ the row of points

        private void FillChain(BeamLine line, in BeamLineStatus status, int weakest, bool mixed)
        {
            int nodes = line.NodeCount, count = Mathf.Min(nodes, MaxPoints);
            // In a long chain the points stay apart.
            float most = count > 1 ? Span / (count - 1) - 3 : float.MaxValue;
            for (int i = 0; i < MaxPoints; i++)
            {
                bool there = i < count;
                if (points[i].gameObject.activeSelf != there) points[i].gameObject.SetActive(there);
                if (!there) continue;
                int tier = BeamTiers.Highest;
                for (int n = 0; n < nodes; n++) if (PointOf(n, nodes, count) == i) tier = Mathf.Min(tier, line.Tier(n));
                float size = Mathf.Min(SmallPoint + tier * PointGrowth, most);
                Lay(points[i].rectTransform, X(i, count), size);
                // Only a difference is worth a warning: a chain of one tier has no weak spot.
                Tint(points[i], mixed && tier == weakest ? CasingKit.LampWarn : CasingKit.Readout);
            }
            int own = PointOf(Mathf.Clamp(target.Node, 0, nodes - 1), nodes, count);
            Lay(here, X(own, count), points[own].rectTransform.sizeDelta.x + 10);

            // The status counts masts; a chain that begins with a mast counts its first node as 1.
            int jammed = status.BottleneckNode < 0 ? -1 : status.BottleneckNode - (line.MastStart ? 1 : 0);
            bool jam = status.Bottleneck == BeamBottleneck.Section || status.Bottleneck == BeamBottleneck.Target ||
                status.Bottleneck == BeamBottleneck.Interrupted;
            jam &= jammed >= 0 && jammed < nodes;
            if (marker.gameObject.activeSelf != jam) marker.gameObject.SetActive(jam);
            if (jam) marker.anchoredPosition = new Vector2(X(PointOf(jammed, nodes, count), count) - 7, -(Axis - (gate ? 36 : 28)));
            Put(limit, !jam ? string.Empty : status.Bottleneck == BeamBottleneck.Target ? Localization.Text("route.limitTarget")
                : status.BottleneckNode == 0 ? Localization.Text("route.limitStart") : Localization.Format("route.limitMast", status.BottleneckNode));
            Put(facts, Localization.Format("route.chain", line.Masts, BeamTiers.Numeral(weakest)));

            // The displayed rate averages several seconds. A full destination or broken link stops the dashes immediately.
            bool runs = status.Connected && status.BreakNode < 0 && !line.Chain.Blocked && Moving(line, status.CubicMetresPerMinute);
            dashes.Rate = runs ? 1.5f : 0;
            Tint(dashes.Shape, status.Bottleneck == BeamBottleneck.Interrupted ? CasingKit.LampWarn : runs ? CasingKit.Readout : CasingKit.GlassLine);
        }

        /// <summary>Only the host measures; a guest sees that something is on the way.</summary>
        private bool Moving(BeamLine line, float rate) => mining.Crew.IsGuest ? line.Chain.LumpCount > 0 : rate > 0;

        /// <summary>Point that stands for a node: its own, or in a long chain the one its stretch shares.</summary>
        private static int PointOf(int node, int nodes, int count) => nodes <= count ? node : node * (count - 1) / (nodes - 1);

        /// <summary>A single mast stands in the middle, between its two ends.</summary>
        private float X(int point, int count) => (gate ? RailX + RailInset : PointsX) + (count > 1 ? Span * point / (count - 1) : Span * .5f);

        private float Span => gate ? RailWidth - 2 * RailInset : PointsWidth;

        /// <summary>Puts a point onto the pipe, its middle at <paramref name="x"/>.</summary>
        private void Lay(RectTransform rect, float x, float size)
        {
            rect.anchoredPosition = new Vector2(x - size * .5f, -(Axis - size * .5f));
            if (!Mathf.Approximately(rect.sizeDelta.x, size)) rect.sizeDelta = new Vector2(size, size);
        }

        // ------------------------------------------------------------------ throughput and freight

        private void FillFreight(BeamLine line, in BeamLineStatus status, float capacity, bool snap)
        {
            const long unit = HarvestInventory.CubicMetre;
            var chain = line.Chain;
            float share = capacity > 0 ? status.CubicMetresPerMinute / capacity : 0;
            // Everything the chain can hold: its hopper and every place on its beams.
            long room = chain.Hopper.Capacity;
            for (int i = 0; i < chain.SlotCount; i++) room += chain.SlotCapacity(i);
            float jam = room > 0 ? (float)((double)status.Backlog / room) : 0;
            if (snap)
            {
                flow.Snap(share);
                backlog.Snap(jam);
            }
            else
            {
                flow.Set(share);
                backlog.Set(jam);
            }
            Tint(flow.Shape, share >= LogisticsStats.BusyShare ? CasingKit.LampWarn : CasingKit.Readout);

            // Only the host measures; a guest sees what the chain can do.
            int rate = mining.Beams.Replica ? -2 : Mathf.RoundToInt(status.CubicMetresPerMinute), most = Mathf.RoundToInt(capacity);
            if (rate != rateSeen || most != capacitySeen)
            {
                rateSeen = rate;
                capacitySeen = most;
                if (rate < 0) amount.Set(Localization.Format("unit.count", most), Localization.Text("mast.rate"), Localization.Text("mast.atMost"));
                else amount.Set(Localization.Format("unit.count", rate), Localization.Format("mast.ofRate", most), Localization.Text("route.flow"));
            }
            long held = status.Backlog / unit, whole = room / unit;
            if (held != backlogSeen || whole != roomSeen)
            {
                backlogSeen = held;
                roomSeen = whole;
                backlogName.text = Localization.Text("route.backlog");
                backlogValue.text = Localization.Format("device.fill", held, whole);
                backlogValue.color = held > 0 ? CasingKit.LampWarn : CasingKit.Cream;
            }

            int used = 0;
            for (int m = 1; m < HarvestInventory.MaterialSlots && used < MaxMaterials; m++)
            {
                var material = (MaterialId)m;
                if (chain.Hopper.AmountOf(material) + chain.Lane.AmountOf(material) <= 0) continue;
                Show(materials[used], true);
                Put(materials[used++], GameIcons.Material(material));
            }
            for (; used < MaxMaterials; used++) Show(materials[used], false);
        }

        // ------------------------------------------------------------------ helpers

        private static void Show(Component part, bool on)
        {
            if (part.gameObject.activeSelf != on) part.gameObject.SetActive(on);
        }

        private static void Put(TextMeshProUGUI label, string text)
        {
            if (label.text != text) label.text = text;
        }

        private static void Put(Image picture, Sprite sprite)
        {
            if (picture.sprite != sprite) picture.sprite = sprite;
            if (picture.enabled != (bool)sprite) picture.enabled = sprite;
        }

        private static void Tint(Graphic graphic, Color32 colour)
        {
            if (!((Color32)graphic.color).Equals(colour)) graphic.color = colour;
        }
    }
}
