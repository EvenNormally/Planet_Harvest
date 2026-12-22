using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// The whole route a hopper or mast belongs to (part of the building window, ENTSCHEIDUNGEN.md #294): its name, the
    /// chain as a row of points (one per node, larger with its tier, the weakest ones and the bottleneck in ochre), its
    /// throughput and backlog as bars, and what can be done to it at once: raise every node, turn it around, take it down
    /// from this mast on or as a whole. Every change goes through <see cref="EarthMining"/> (a guest asks the host).
    /// </summary>
    public sealed class RoutePart : DevicePart
    {
        public const string PartName = "Strecke";
        public const string UpgradeButton = "Strecke:Aufrüsten", ReverseButton = "Strecke:Umdrehen", RemoveFromButton = "Strecke:AbHier",
            RemoveButton = "Strecke:Ganz", NameField = "Strecke:Name", RenameButton = "Strecke:Benennen";
        private const float ConfirmSeconds = 4;
        private const float ChainY = 54, ChainHeight = 84, GaugeY = 146, GaugeStep = 21, RowsY = 196, RowStep = 52, TileWidth = 200;
        /// <summary>Points in the row; a longer chain puts several nodes into one point and shows the weakest of them.</summary>
        private const int MaxPoints = 22;
        private const float PointY = 45, PointsX = 24, SmallPoint = 9, PointGrowth = 3;

        private readonly Button[] buttons = new Button[4];
        private readonly TextMeshProUGUI[] labels = new TextMeshProUGUI[4], notes = new TextMeshProUGUI[4];
        private readonly Image[] symbols = new Image[4];
        private readonly Image[] points = new Image[MaxPoints];
        private TMP_InputField field;
        private TextMeshProUGUI heading, renameLabel, placeholder, start, goal, facts, limit, flowName, flowValue, backlogName, backlogValue;
        private RectTransform here, marker;
        private FlowDashes dashes;
        private Glide flow, backlog;
        private float pointsWidth;
        private BeamLine shown;
        private int asked = -1;
        private float askedUntil;

        protected override string ObjectName => PartName;
        public override GameObject First => buttons[0].gameObject;
        /// <summary>The name is being typed: keys belong to the field.</summary>
        public bool Editing => field && field.isFocused;

        protected override void Build(float w, float h)
        {
            const float renameWidth = 104;
            heading = Text(root, "Überschrift", 2, 0, w - 4, 16, 12, UiKit.Cyan, TextRole.Caption, true);
            heading.characterSpacing = 2;
            float fieldWidth = w - renameWidth - 6;
            var box = UiKit.Box(root, 0, 19, fieldWidth, 28, UiKit.Slate);
            box.name = NameField;
            UiKit.Round(box, 14);
            box.raycastTarget = true;
            field = box.gameObject.AddComponent<TMP_InputField>();
            field.textViewport = box.rectTransform;
            field.textComponent = Text(box.rectTransform, "Text", 12, 0, fieldWidth - 24, 28, 13, UiKit.Paper, TextRole.Value);
            placeholder = Text(box.rectTransform, "Platzhalter", 12, 0, fieldWidth - 24, 28, 13, UiKit.Muted, TextRole.Value);
            field.placeholder = placeholder;
            field.lineType = TMP_InputField.LineType.SingleLine;
            field.characterLimit = BeamNetwork.MaxName;
            field.onSubmit.AddListener(_ => Rename());
            (_, renameLabel) = Pill(root, RenameButton, w - renameWidth, 19, renameWidth, 28, 12, Rename);

            BuildChain(w);
            (flowName, flow, flowValue) = Gauge("Durchsatz", GaugeY, w, UiKit.Orange);
            (backlogName, backlog, backlogValue) = Gauge("Rückstau", GaugeY + GaugeStep, w, UiKit.Selection);

            string[] names = { UpgradeButton, ReverseButton, RemoveFromButton, RemoveButton };
            Icon[] icons = { Icon.ActUpgrade, Icon.ActRotate, Icon.StateCross, Icon.StateCross };
            for (int i = 0; i < buttons.Length; i++)
            {
                var action = (RouteAction)i;
                float y = RowsY + i * RowStep;
                (buttons[i], labels[i], symbols[i]) = PartTile.Make(root, names[i], 0, y + 6, TileWidth, 34, icons[i], () => Do(action));
                notes[i] = Text(root, "Hinweis", TileWidth + 10, y, w - TileWidth - 12, 46, 12, UiKit.Muted, TextRole.Body);
            }
        }

        /// <summary>Start and target by name, between them the points on a line whose dashes run while material moves.</summary>
        private void BuildChain(float w)
        {
            var chain = ScreenKit.Panel(root, "Kette", 0, ChainY, w, ChainHeight, 16).rectTransform;
            float half = (w - 32) * .5f;
            start = Text(chain, "Start", 12, 5, half, 18, 12, UiKit.Paper, TextRole.Caption, true);
            goal = Text(chain, "Ziel", w - 12 - half, 5, half, 18, 12, UiKit.Paper, TextRole.Caption, true, TextAlignmentOptions.MidlineRight);
            pointsWidth = w - PointsX * 2;
            dashes = UiGauges.Flow(chain, "Fluss", PointsX, PointY - 2, pointsWidth, 4, UiKit.Cyan, 28);
            // Light plate behind the point of the node this window belongs to.
            var halo = UiKit.Box(chain, 0, 0, SmallPoint, SmallPoint, UiKit.Paper);
            halo.name = "Hier";
            here = halo.rectTransform;
            for (int i = 0; i < MaxPoints; i++)
            {
                points[i] = UiKit.Box(chain, 0, 0, 0, 0, UiKit.Cyan);
                points[i].name = "Punkt";
            }
            marker = UiKit.Picture(chain, "Engpass", IconKit.Get(Icon.StateTriangle, UiKit.Selection), 0, 0, 13, 13).rectTransform;
            facts = Text(chain, "Kennzahlen", 12, ChainHeight - 22, 232, 17, 12, UiKit.Muted, TextRole.Caption);
            limit = Text(chain, "Engpass:Text", w - 12 - 156, ChainHeight - 22, 156, 17, 12, UiKit.Selection, TextRole.Caption, true,
                TextAlignmentOptions.MidlineRight);
        }

        private (TextMeshProUGUI name, Glide bar, TextMeshProUGUI value) Gauge(string name, float y, float w, Color32 colour)
        {
            var label = Text(root, name, 2, y, 92, 18, 12, UiKit.Muted, TextRole.Caption);
            var bar = UiGauges.Segments(root, name + ":Balken", 98, y + 4, w - 98 - 160, 10, 20, colour);
            var value = Text(root, name + ":Wert", w - 152, y, 150, 18, 12, UiKit.Paper, TextRole.Caption, true, TextAlignmentOptions.MidlineRight);
            return (label, bar, value);
        }

        private void Rename()
        {
            if (target.Line == null) return;
            mining.NameRoute(target.Line, field.text);
            window.Redraw();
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
                field.DeactivateInputField();
                field.SetTextWithoutNotify(line.Name ?? string.Empty);
            }
            else if (!field.isFocused && !string.IsNullOrEmpty(line.Name) && field.text != line.Name) field.SetTextWithoutNotify(line.Name);
            heading.text = Localization.Text("route.name");
            renameLabel.text = Localization.Text("route.rename");
            string name = DeviceLinks.LineName(mining, line);
            placeholder.text = name;
            start.text = name;
            goal.text = LinkHud.TargetName(mining, line);
            goal.color = line.HasTarget ? UiKit.Paper : UiKit.Selection;

            int weakest = BeamTiers.Highest, strongest = 0;
            for (int n = 0; n < line.NodeCount; n++)
            {
                weakest = Mathf.Min(weakest, line.Tier(n));
                strongest = Mathf.Max(strongest, line.Tier(n));
            }
            var status = beams.Status(line);
            FillChain(line, status, weakest, weakest < strongest);
            FillGauges(line, status, BeamTiers.CubicMetresPerMinute(weakest, beams.Settings.StepSeconds, line.Water), other);

            int tier = beams.NextRouteTier(line);
            bool highest = tier > BeamTiers.Highest;
            int price = highest ? 0 : beams.RouteUpgradePrice(line, tier);
            long credits = mining.Elevator.Freight.Credits;
            string problem = highest ? Localization.Text("device.highest")
                : tier > beams.License ? Localization.Format("beam.licenseNeeded", BeamTiers.Numeral(tier))
                : credits < price ? Localization.Format("place.credits", price) : null;
            Row(RouteAction.Upgrade, highest ? Localization.Text("route.upgradeMax") : Localization.Format("route.upgradeTo", BeamTiers.Numeral(tier), price),
                problem ?? Localization.Text("route.upgradeNote"), problem == null);

            string turn = beams.ReverseProblem(line, out int cost, out object argument);
            Row(RouteAction.Reverse, cost > 0 && turn == null ? Localization.Format("route.reversePrice", cost) : Localization.Text("route.reverse"),
                turn != null ? Localization.Format(turn, argument) : Localization.Text("route.reverseNote"), turn == null);

            bool part = target.Node > 0 && line.JunctionAt(target.Node) == null;
            Row(RouteAction.RemoveFrom, Localization.Text(Asked(RouteAction.RemoveFrom) ? "device.demolishSure" : "route.removeFrom"),
                part ? Localization.Format("route.refund", beams.RefundFrom(line, target.Node)) : Localization.Text("route.removeFromMast"), part);
            Row(RouteAction.Remove, Localization.Text(Asked(RouteAction.Remove) ? "device.demolishSure" : "route.removeAll"),
                Localization.Format("route.refund", beams.RefundFrom(line, 0)), true);
        }

        private void FillChain(BeamLine line, in BeamLineStatus status, int weakest, bool mixed)
        {
            int nodes = line.NodeCount, count = Mathf.Min(nodes, MaxPoints);
            for (int i = 0; i < MaxPoints; i++)
            {
                bool there = i < count;
                if (points[i].gameObject.activeSelf != there) points[i].gameObject.SetActive(there);
                if (!there) continue;
                int tier = BeamTiers.Highest;
                for (int n = 0; n < nodes; n++) if (PointOf(n, nodes, count) == i) tier = Mathf.Min(tier, line.Tier(n));
                float size = SmallPoint + tier * PointGrowth;
                Put(points[i].rectTransform, X(i, count), PointY, size);
                // Only a difference is worth a warning: a chain of one tier has no weak spot.
                points[i].color = mixed && tier == weakest ? UiKit.Selection : UiKit.Cyan;
            }
            int own = PointOf(Mathf.Clamp(target.Node, 0, nodes - 1), nodes, count);
            Put(here, X(own, count), PointY, points[own].rectTransform.sizeDelta.x + 6);

            bool jam = status.Bottleneck == BeamBottleneck.Section || status.Bottleneck == BeamBottleneck.Target ||
                status.Bottleneck == BeamBottleneck.Interrupted;
            jam &= status.BottleneckNode >= 0 && status.BottleneckNode < nodes;
            if (marker.gameObject.activeSelf != jam) marker.gameObject.SetActive(jam);
            if (jam) marker.anchoredPosition = new Vector2(X(PointOf(status.BottleneckNode, nodes, count), count) - 6.5f, -(PointY - 24));
            limit.text = !jam ? string.Empty : status.Bottleneck == BeamBottleneck.Target ? Localization.Text("route.limitTarget")
                : status.BottleneckNode == 0 ? Localization.Text("route.limitStart") : Localization.Format("route.limitMast", status.BottleneckNode);
            facts.text = Localization.Format("route.chain", line.MastCount, BeamTiers.Numeral(weakest));

            bool runs = status.CubicMetresPerMinute > 0, many = count > 1;
            if (dashes.gameObject.activeSelf != many) dashes.gameObject.SetActive(many);
            dashes.Rate = runs ? 1 : 0;
            dashes.Shape.color = status.Bottleneck == BeamBottleneck.Interrupted ? UiKit.Selection : runs ? UiKit.Cyan : UiKit.Steel;
        }

        /// <summary>Point that stands for a node: its own, or in a long chain the one its stretch shares.</summary>
        private static int PointOf(int node, int nodes, int count) => nodes <= count ? node : node * (count - 1) / (nodes - 1);

        private float X(int point, int count) => PointsX + (count > 1 ? pointsWidth * point / (count - 1) : 0);

        private static void Put(RectTransform rect, float x, float y, float size)
        {
            rect.anchoredPosition = new Vector2(x - size * .5f, -(y - size * .5f));
            if (Mathf.Approximately(rect.sizeDelta.x, size)) return;
            rect.sizeDelta = new Vector2(size, size);
            UiKit.Round(rect.GetComponent<Image>(), Mathf.Min(11, size * .5f));
        }

        private void FillGauges(BeamLine line, in BeamLineStatus status, float capacity, bool snap)
        {
            const long unit = HarvestInventory.CubicMetre;
            var chain = line.Chain;
            float rate = status.CubicMetresPerMinute, share = capacity > 0 ? rate / capacity : 0;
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
            flowName.text = Localization.Text("route.flow");
            flowValue.text = Localization.Format("route.flowOf", Mathf.RoundToInt(rate), Mathf.RoundToInt(capacity));
            backlogName.text = Localization.Text("route.backlog");
            backlogValue.text = Localization.Format("device.fill", status.Backlog / unit, room / unit);
            backlogValue.color = status.Backlog >= unit ? UiKit.Selection : UiKit.Paper;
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
            notes[i].text = note;
            buttons[i].interactable = usable;
        }
    }
}
