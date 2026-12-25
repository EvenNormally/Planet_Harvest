using PlanetHarvest.Audio;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Face of a mast or hover node (ENTSCHEIDUNGEN.md #294): the route it belongs to. On top its name; then start and
    /// target as two tiles, each with the one thing that can be done there (take the link off, or start the mast tool at
    /// this open end); under them the chain as a row of points (one per node, larger with its tier, the weakest ones and
    /// the bottleneck in ochre) with dashes that run while material moves; what it carries and how much; and the functions
    /// of the whole route: raise every node, turn it around, take it down from this mast on or as a whole. A route with
    /// several sources opens them as a list. Every change goes through <see cref="EarthMining"/> (a guest asks the host).
    /// </summary>
    public sealed class RoutePart : DevicePart
    {
        public const string PartName = "Strecke";
        public const string UpgradeButton = "Strecke:Aufrüsten", ReverseButton = "Strecke:Umdrehen", RemoveFromButton = "Strecke:AbHier",
            RemoveButton = "Strecke:Ganz", NameField = "Strecke:Name", RenameButton = "Strecke:Benennen";
        public const string CutStartButton = "Strecke:StartLösen", LinkStartButton = "Strecke:StartVerbinden", CutTargetButton = "Strecke:ZielLösen",
            LinkTargetButton = "Strecke:ZielVerbinden", SourcePrefix = "Strecke:QuelleLösen:", CloseSourcesButton = "Strecke:QuellenZu";
        private const float ConfirmSeconds = 4;
        private const float BodyY = 36, ChainHeight = 160, FreightY = 167, FreightHeight = 78, RowsY = 252, RowStep = 58, Gap = 8;
        private const float EndHeight = 80, EndTextX = 50, SourceStep = 41;
        /// <summary>Points in the row; a longer chain puts several nodes into one point and shows the weakest of them.</summary>
        private const int MaxPoints = 22, MaxMaterials = 6;
        private const float PointY = 118, PointsX = 26, SmallPoint = 13, PointGrowth = 3;

        /// <summary>One end of the route: picture, name, and the button that fits (one of the two is shown).</summary>
        private sealed class End
        {
            public Image Picture;
            public TextMeshProUGUI Name, More, CutLabel, LinkLabel;
            public Button Cut, Link;
        }

        private sealed class SourceRow
        {
            public RectTransform Box;
            public Image Picture;
            public TextMeshProUGUI Name, CutLabel;
            public Button Cut;
        }

        private readonly Button[] buttons = new Button[4];
        private readonly TextMeshProUGUI[] labels = new TextMeshProUGUI[4], notes = new TextMeshProUGUI[4];
        private readonly Image[] symbols = new Image[4];
        private readonly Image[] points = new Image[MaxPoints], materials = new Image[MaxMaterials];
        private readonly SourceRow[] sources = new SourceRow[BeamLinks.MaxFeeders];
        private End start, goal;
        private RectTransform body, list;
        private TMP_InputField field;
        private TextMeshProUGUI renameLabel, placeholder, facts, limit, backlogName, backlogValue, listTitle;
        private RectTransform here, marker;
        private FlowDashes dashes;
        private Glide flow, backlog;
        private BigNumber amount;
        private float pointsWidth;
        private BeamLine shown;
        private bool listOpen;
        private int asked = -1, endsSeen, rateSeen = -1, capacitySeen = -1, revisionSeen = -1;
        private long backlogSeen = -1, roomSeen = -1;
        private float askedUntil;

        protected override string ObjectName => PartName;
        public override GameObject First => listOpen ? sources[0].Cut.gameObject : buttons[0].gameObject;
        /// <summary>The name is being typed: keys belong to the field.</summary>
        public bool Editing => field && field.isFocused;

        protected override void Build(float w, float h)
        {
            const float renameWidth = 104;
            float fieldWidth = w - renameWidth - 6;
            var box = UiKit.Box(root, 0, 0, fieldWidth, 28, UiKit.Slate);
            box.name = NameField;
            UiKit.Round(box, 14);
            box.raycastTarget = true;
            field = box.gameObject.AddComponent<TMP_InputField>();
            field.textViewport = box.rectTransform;
            field.textComponent = Text(box.rectTransform, "Text", 12, 0, fieldWidth - 24, 28, 14, UiKit.Paper, TextRole.Value, true);
            placeholder = Text(box.rectTransform, "Platzhalter", 12, 0, fieldWidth - 24, 28, 14, UiKit.Muted, TextRole.Value, true);
            field.placeholder = placeholder;
            field.lineType = TMP_InputField.LineType.SingleLine;
            field.characterLimit = BeamNetwork.MaxName;
            field.onSubmit.AddListener(_ => Rename());
            (_, renameLabel) = Pill(root, RenameButton, w - renameWidth, 0, renameWidth, 28, 12, Rename);

            body = Group("Streckenbild", BodyY, w, h - BodyY);
            BuildChain(w);
            BuildFreight(w);
            BuildFunctions(w);
            BuildSources(w, h - BodyY);
        }

        private RectTransform Group(string name, float y, float w, float h)
        {
            var rect = UiKit.Box(root, 0, y, w, h, Color.clear).rectTransform;
            rect.name = name;
            return rect;
        }

        /// <summary>Start and target, under them the points on a line whose dashes run while material moves.</summary>
        private void BuildChain(float w)
        {
            var chain = ScreenKit.Panel(body, "Kette", 0, 0, w, ChainHeight, 16).rectTransform;
            float width = (w - 3 * Gap) * .5f;
            start = MakeEnd(chain, "Start", Gap, width, CutStartButton, LinkStartButton, CutStart, () => Connect(true));
            goal = MakeEnd(chain, "Ziel", w - Gap - width, width, CutTargetButton, LinkTargetButton, CutTarget, () => Connect(false));
            pointsWidth = w - PointsX * 2;
            dashes = UiGauges.Flow(chain, "Fluss", PointsX, PointY - 4, pointsWidth, 8, UiKit.Cyan, 18);
            // Light plate behind the point of the node this window belongs to.
            var halo = UiKit.Box(chain, 0, 0, SmallPoint, SmallPoint, UiKit.Paper);
            halo.name = "Hier";
            here = halo.rectTransform;
            for (int i = 0; i < MaxPoints; i++)
            {
                points[i] = UiKit.Box(chain, 0, 0, 0, 0, UiKit.Cyan);
                points[i].name = "Punkt";
            }
            marker = UiKit.Picture(chain, "Engpass", IconKit.Get(Icon.StateTriangle, UiKit.Selection), 0, 0, 14, 14).rectTransform;
            facts = Text(chain, "Kennzahlen", 12, ChainHeight - 22, 232, 17, 12, UiKit.Muted, TextRole.Caption);
            limit = Text(chain, "Engpass:Text", w - 12 - 156, ChainHeight - 22, 156, 17, 12, UiKit.Selection, TextRole.Caption, true,
                TextAlignmentOptions.MidlineRight);
        }

        private static End MakeEnd(RectTransform parent, string name, float x, float w, string cutName, string linkName,
            UnityEngine.Events.UnityAction cut, UnityEngine.Events.UnityAction link)
        {
            var tile = UiKit.Box(parent, x, Gap, w, EndHeight, UiKit.DeepTile);
            tile.name = name + ":Kachel";
            UiKit.Round(tile, 14);
            var box = tile.rectTransform;
            var end = new End { Picture = UiKit.Picture(box, "Bild", null, 6, 5, 40, 40) };
            end.Name = Text(box, name, EndTextX, 4, w - EndTextX - 6, 42, 14, UiKit.Paper, TextRole.Body, true);
            end.More = Text(box, "Weitere", 6, 50, 40, 24, 15, UiKit.Cyan, TextRole.Caption, true, TextAlignmentOptions.Center);
            (end.Cut, end.CutLabel, _) = PartTile.Make(box, cutName, EndTextX, 50, w - EndTextX - 8, 24, Icon.StateCross, cut);
            (end.Link, end.LinkLabel, _) = PartTile.Make(box, linkName, EndTextX, 50, w - EndTextX - 8, 24, Icon.ActLink, link);
            return end;
        }

        /// <summary>Left the throughput, right what is on the way and how much of it waits.</summary>
        private void BuildFreight(float w)
        {
            var box = ScreenKit.Panel(body, "Fracht", 0, FreightY, w, FreightHeight, 16).rectTransform;
            const float left = 196, right = 214;
            amount = UiFaces.Number(box, "Durchsatz", 12, 4, left - 12, 32);
            flow = UiGauges.Segments(box, "Durchsatz:Balken", 12, FreightHeight - 14, left - 12, 7, 16, UiKit.Orange);
            for (int i = 0; i < MaxMaterials; i++) materials[i] = UiKit.Picture(box, "Material", null, right + i * 32, 8, 28, 28);
            backlogName = Text(box, "Rückstau", right, 44, 70, 18, 12, UiKit.Muted, TextRole.Caption);
            backlogValue = Text(box, "Rückstau:Wert", right + 72, 44, w - right - 72 - 12, 18, 12, UiKit.Paper, TextRole.Caption, true,
                TextAlignmentOptions.MidlineRight);
            backlog = UiGauges.Segments(box, "Rückstau:Balken", right, FreightHeight - 14, w - right - 12, 7, 16, UiKit.Selection);
        }

        private void BuildFunctions(float w)
        {
            string[] names = { UpgradeButton, ReverseButton, RemoveFromButton, RemoveButton };
            Icon[] icons = { Icon.ActUpgrade, Icon.ActRotate, Icon.StateCross, Icon.StateCross };
            float width = (w - Gap) * .5f;
            for (int i = 0; i < buttons.Length; i++)
            {
                var action = (RouteAction)i;
                float x = i % 2 * (width + Gap), y = RowsY + i / 2 * RowStep;
                (buttons[i], labels[i], symbols[i]) = PartTile.Make(body, names[i], x, y, width, 28, icons[i], () => Do(action));
                notes[i] = Text(body, "Hinweis", x + 4, y + 28, width - 8, 30, 11, UiKit.Muted, TextRole.Hint, false, TextAlignmentOptions.TopLeft);
            }
        }

        /// <summary>Lies over the picture of the route while several sources are to be taken off one by one.</summary>
        private void BuildSources(float w, float h)
        {
            list = ScreenKit.Panel(root, "Quellen", 0, BodyY, w, h, 16).rectTransform;
            listTitle = Text(list, "Überschrift", 12, 6, w - 60, 24, 14, UiKit.Paper, TextRole.Caption, true);
            PartTile.Symbol(list, CloseSourcesButton, w - 34, 5, 26, Icon.StateCross, () => ShowSources(false), ButtonVoice.Back);
            for (int i = 0; i < sources.Length; i++)
            {
                int index = i;
                var tile = UiKit.Box(list, Gap, 36 + i * SourceStep, w - 2 * Gap, SourceStep - 4, UiKit.DeepTile);
                tile.name = "Quelle";
                UiKit.Round(tile, 12);
                var row = sources[i] = new SourceRow { Box = tile.rectTransform };
                row.Picture = UiKit.Picture(row.Box, "Bild", null, 7, 4, 29, 29);
                row.Name = Text(row.Box, "Name", 44, 4, w - 44 - 140, 29, 13, UiKit.Paper, TextRole.Caption, true);
                (row.Cut, row.CutLabel, _) = PartTile.Make(row.Box, SourcePrefix + i, w - 2 * Gap - 114, 5, 108, 27, Icon.StateCross, () => CutSource(index));
            }
            list.gameObject.SetActive(false);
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
            window.Redraw(listOpen);
        }

        private void ShowSources(bool open)
        {
            listOpen = open;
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
                endsSeen = 0;
                listOpen = false;
                field.DeactivateInputField();
                field.SetTextWithoutNotify(line.Name ?? string.Empty);
            }
            else if (!field.isFocused && !string.IsNullOrEmpty(line.Name) && field.text != line.Name) field.SetTextWithoutNotify(line.Name);
            if (revisionSeen != Localization.Revision)
            {
                // Another language: everything that is only written on a change is written again.
                revisionSeen = Localization.Revision;
                endsSeen = 0;
                rateSeen = capacitySeen = -1;
                backlogSeen = roomSeen = -1;
            }
            renameLabel.text = Localization.Text("route.rename");
            placeholder.text = DeviceLinks.LineName(mining, line);
            if (line.FeederList.Count < 2) listOpen = false;
            StoragePart.Show(body, !listOpen);
            StoragePart.Show(list, listOpen);
            FillEnds(line, beams);
            if (listOpen) return;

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
            int tier = beams.NextRouteTier(line);
            bool highest = tier > BeamTiers.Highest;
            int price = highest ? 0 : beams.RouteUpgradePrice(line, tier);
            string problem = highest ? Localization.Text("device.highest")
                : tier > beams.License ? Localization.Format("beam.licenseNeeded", BeamTiers.Numeral(tier))
                : mining.Elevator.Freight.Credits < price ? Localization.Format("place.credits", price) : null;
            Row(RouteAction.Upgrade, highest ? Localization.Text("route.upgradeMax") : Localization.Format("route.upgradeTo", BeamTiers.Numeral(tier), price),
                problem, problem == null);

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
            int i = (int)action;
            labels[i].text = label;
            labels[i].color = Asked(action) ? UiKit.Pink : UiKit.Paper;
            labels[i].alpha = usable ? 1 : .45f;
            var tint = symbols[i].color;
            tint.a = usable ? 1 : .45f;
            symbols[i].color = tint;
            notes[i].text = note ?? string.Empty;
            buttons[i].interactable = usable;
        }

        // ------------------------------------------------------------------ start and target

        /// <summary>Everything the two tiles and the list show, as one number: they are written again only when it changes.</summary>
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
            if (count > 0) Write(start, SourcePicture(line.FeederList[0]), LinkHud.SourceName(mining, line.FeederList[0]), true);
            // A branch draws from its junction: that link is cut in the junction's own window.
            else if (line.Branch) Write(start, GameIcons.Build("mast"), Localization.Text("beam.junction") + " " + line.From.Id, true);
            else if (line.IsFunnel(0)) Write(start, GameIcons.Build(line.Water ? "waterbeam" : "hopper"),
                Localization.Text(line.Water ? "building.waterbeam" : "building.hopper"), true);
            else Write(start, IconKit.Get(Icon.StateQuestion, UiKit.Muted), Localization.Text("mast.free"), false);
            start.More.text = count > 1 ? Localization.Format("mast.more", count - 1) : string.Empty;
            StoragePart.Show((RectTransform)start.Cut.transform, count > 0);
            // A funnel is filled by hand and takes no source: nothing to connect there.
            StoragePart.Show((RectTransform)start.Link.transform, count == 0 && !line.Branch && !line.IsFunnel(0));

            Write(goal, TargetPicture(line, beams), LinkHud.TargetName(mining, line), line.HasTarget);
            StoragePart.Show((RectTransform)goal.Cut.transform, line.HasTarget);
            StoragePart.Show((RectTransform)goal.Link.transform, !line.HasTarget);

            listTitle.text = Localization.Text("mast.sources");
            for (int i = 0; i < sources.Length; i++)
            {
                var row = sources[i];
                StoragePart.Show(row.Box, i < count);
                if (i >= count) continue;
                row.Picture.sprite = SourcePicture(line.FeederList[i]);
                row.Name.text = LinkHud.SourceName(mining, line.FeederList[i]);
                row.CutLabel.text = Localization.Text("device.disconnect");
            }
        }

        private static void Write(End end, Sprite picture, string name, bool there)
        {
            end.Picture.sprite = picture;
            end.Name.text = name;
            end.Name.color = there ? UiKit.Paper : UiKit.Selection;
            end.CutLabel.text = Localization.Text("device.disconnect");
            end.LinkLabel.text = Localization.Text("device.connect");
        }

        private Sprite SourcePicture(in BeamLinkRef link) => link.Device == BeamDevice.RobotBox ? GameIcons.Build("robot") : BuildingPicture(link.id);

        private Sprite TargetPicture(BeamLine line, BeamNetwork beams)
        {
            if (line.Port > 0)
            {
                var material = beams.PortMaterial(line.Port);
                return material != MaterialId.None ? GameIcons.Material(material) : GameIcons.Build("elevatorBase");
            }
            if (line.Into != null) return GameIcons.Build("mast");
            return line.EndpointId > 0 ? BuildingPicture(line.EndpointId) : IconKit.Get(Icon.StateQuestion, UiKit.Muted);
        }

        private Sprite BuildingPicture(int id)
        {
            var building = mining.Buildings ? mining.Buildings.Ledger.Find(id) : null;
            return building != null ? GameIcons.Build(building.Entry.Id) : IconKit.Get(Icon.StateQuestion, UiKit.Muted);
        }

        // ------------------------------------------------------------------ the row of points

        private void FillChain(BeamLine line, in BeamLineStatus status, int weakest, bool mixed)
        {
            int nodes = line.NodeCount, count = Mathf.Min(nodes, MaxPoints);
            // In a long chain the points stay apart.
            float most = count > 1 ? pointsWidth / (count - 1) - 3 : float.MaxValue;
            for (int i = 0; i < MaxPoints; i++)
            {
                bool there = i < count;
                if (points[i].gameObject.activeSelf != there) points[i].gameObject.SetActive(there);
                if (!there) continue;
                int tier = BeamTiers.Highest;
                for (int n = 0; n < nodes; n++) if (PointOf(n, nodes, count) == i) tier = Mathf.Min(tier, line.Tier(n));
                float size = Mathf.Min(SmallPoint + tier * PointGrowth, most);
                Put(points[i].rectTransform, X(i, count), PointY, size);
                // Only a difference is worth a warning: a chain of one tier has no weak spot.
                points[i].color = mixed && tier == weakest ? UiKit.Selection : UiKit.Cyan;
            }
            int own = PointOf(Mathf.Clamp(target.Node, 0, nodes - 1), nodes, count);
            Put(here, X(own, count), PointY, points[own].rectTransform.sizeDelta.x + 6);

            // The status counts masts; a chain that begins with a mast counts its first node as 1.
            int jammed = status.BottleneckNode < 0 ? -1 : status.BottleneckNode - (line.MastStart ? 1 : 0);
            bool jam = status.Bottleneck == BeamBottleneck.Section || status.Bottleneck == BeamBottleneck.Target ||
                status.Bottleneck == BeamBottleneck.Interrupted;
            jam &= jammed >= 0 && jammed < nodes;
            if (marker.gameObject.activeSelf != jam) marker.gameObject.SetActive(jam);
            if (jam) marker.anchoredPosition = new Vector2(X(PointOf(jammed, nodes, count), count) - 7, -(PointY - 28));
            limit.text = !jam ? string.Empty : status.Bottleneck == BeamBottleneck.Target ? Localization.Text("route.limitTarget")
                : status.BottleneckNode == 0 ?Localization.Text("route.limitStart") : Localization.Format("route.limitMast", status.BottleneckNode);
            facts.text = Localization.Format("route.chain", line.Masts, BeamTiers.Numeral(weakest));

            bool runs = StoragePart.Moving(mining, line, status.CubicMetresPerMinute), many = count > 1;
            if (dashes.gameObject.activeSelf != many) dashes.gameObject.SetActive(many);
            dashes.Rate = runs ? 1 : 0;
            dashes.Shape.color = status.Bottleneck == BeamBottleneck.Interrupted ? UiKit.Selection : runs ? UiKit.Cyan : UiKit.Steel;
        }

        /// <summary>Point that stands for a node: its own, or in a long chain the one its stretch shares.</summary>
        private static int PointOf(int node, int nodes, int count) => nodes <= count ? node : node * (count - 1) / (nodes - 1);

        /// <summary>A single mast stands in the middle, between its two ends.</summary>
        private float X(int point, int count) => PointsX + (count > 1 ? pointsWidth * point / (count - 1) : pointsWidth * .5f);

        private static void Put(RectTransform rect, float x, float y, float size)
        {
            rect.anchoredPosition = new Vector2(x - size * .5f, -(y - size * .5f));
            if (Mathf.Approximately(rect.sizeDelta.x, size)) return;
            rect.sizeDelta = new Vector2(size, size);
            UiKit.Round(rect.GetComponent<Image>(), Mathf.Min(11, size * .5f));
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
            flow.Shape.color = share >= LogisticsStats.BusyShare ? UiKit.Selection : UiKit.Orange;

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
                backlogValue.color = held > 0 ? UiKit.Selection : UiKit.Paper;
            }

            int used = 0;
            for (int m = 1; m < HarvestInventory.MaterialSlots && used < MaxMaterials; m++)
            {
                var material = (MaterialId)m;
                if (chain.Hopper.AmountOf(material) + chain.Lane.AmountOf(material) <= 0) continue;
                materials[used].sprite = GameIcons.Material(material);
                if (!materials[used].gameObject.activeSelf) materials[used].gameObject.SetActive(true);
                used++;
            }
            for (; used < MaxMaterials; used++) if (materials[used].gameObject.activeSelf) materials[used].gameObject.SetActive(false);
        }
    }
}
