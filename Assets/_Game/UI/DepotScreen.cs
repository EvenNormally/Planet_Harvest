using PlanetHarvest.Machines;
using PlanetHarvest.Mining;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Robot list of a depot, and the order of a single robot in its own window. A row shows the state as a symbol, the
    /// progress of the order and the fill of the box as bars; its tiles carry the chosen zone, depth and filter, and a click
    /// takes the next choice. A depot with many robots turns pages. Every change goes through <see cref="EarthMining"/> (a
    /// guest asks the host).
    /// </summary>
    public sealed class DepotScreen : DevicePart
    {
        public const string PartName = "Roboterdepot";
        public const int MaxRows = 15;
        public const string PageButton = "DepotSeite";
        private const int PerPage = 6, Fleets = 3;
        private const float ListY = 30;

        private sealed class Row
        {
            public RobotFleet Fleet;
            public int Index;
            public RectTransform Root;
            public Image State, FilterIcon;
            public Glide Progress;
            public UiShape Box;
            public TextMeshProUGUI Label, StateLabel, ProgressLabel, BoxLabel, SizeLabel, DepthLabel, FilterLabel, RecallLabel;
            public Button Size, Depth, NextFilter, Recall;
        }

        private readonly Row[] rows = new Row[MaxRows];
        private readonly RectTransform[] counters = new RectTransform[Fleets];
        private readonly TextMeshProUGUI[] counterLabels = new TextMeshProUGUI[Fleets];
        private readonly Glide[] counterBars = new Glide[Fleets];
        private TextMeshProUGUI summary, empty, pageLabel, ringValue, ringName, shaftValue, shaftName;
        private Button pageButton;
        private RectTransform order;
        private Glide ring, shaft;
        private int page;

        protected override string ObjectName => PartName;
        public override GameObject First => rows[page * PerPage].Root.gameObject.activeSelf ? rows[page * PerPage].Size.gameObject : null;

        protected override void Build(float w, float h)
        {
            summary = Text(root, "Depotstufe", 2, 0, w - 4, 26, 12, UiKit.Muted, TextRole.Body);
            const float cell = 112, step = 120;
            for (int i = 0; i < Fleets; i++)
            {
                var box = counters[i] = Rect(root, "Bestand", i * step, 0, cell, 26);
                counterLabels[i] = Text(box, "Anzahl", 2, 0, cell - 2, 16, 12, UiKit.Paper, TextRole.Caption, true);
                counterBars[i] = UiGauges.Segments(box, "Plätze", 2, 18, cell - 10, 6, 1, UiKit.Orange);
            }
            (pageButton, pageLabel) = Pill(root, PageButton, w - 52, 1, 52, 24, 12, NextPage);
            empty = Text(root, "Leer", 2, ListY + 4, w - 4, 40, 13, UiKit.Muted, TextRole.Body, false, TextAlignmentOptions.TopLeft);
            float rowStep = (h - ListY + 4) / PerPage;
            for (int i = 0; i < MaxRows; i++) rows[i] = MakeRow(i, ListY + i % PerPage * rowStep, w, rowStep - 4);
            BuildOrder(ListY + rowStep + 6, w);
        }

        /// <summary>A robot's own window has room below its row: progress as a ring, the shaft as a column that fills downwards.</summary>
        private void BuildOrder(float y, float w)
        {
            order = ScreenKit.Panel(root, "Auftragsbild", 0, y, w, 176, 14).rectTransform;
            ring = UiGauges.Ring(order, "Fortschrittsring", 48, 16, 112, UiKit.Orange, 9);
            ringValue = Text(order, "Fortschritt", 64, 58, 80, 28, 18, UiKit.Paper, TextRole.Heading, true, TextAlignmentOptions.Center);
            ringName = Text(order, "Fortschrittsname", 24, 138, 160, 18, 12, UiKit.Muted, TextRole.Caption, false, TextAlignmentOptions.Center);
            shaft = UiGauges.Column(order, "Schacht", 250, 16, 30, 112, UiKit.Orange);
            // Dug from the top: the column stands on its head.
            var column = (RectTransform)shaft.transform;
            column.pivot = new Vector2(.5f, .5f);
            column.anchoredPosition = new Vector2(265, -72);
            column.localScale = new Vector3(1, -1, 1);
            shaftValue = Text(order, "Tiefe", 292, 58, w - 292 - 10, 28, 14, UiKit.Paper, TextRole.Caption, true);
            shaftName = Text(order, "Tiefenname", 206, 138, 120, 18, 12, UiKit.Muted, TextRole.Caption, false, TextAlignmentOptions.Center);
        }

        private static RectTransform Rect(RectTransform parent, string name, float x, float y, float w, float h)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(w, h);
            return rect;
        }

        private Row MakeRow(int index, float y, float w, float h)
        {
            var row = new Row();
            row.Root = ScreenKit.Panel(root, "Roboterzeile", 0, y, w, h, 12).rectTransform;
            row.State = UiKit.Picture(row.Root, "Zustandssymbol", null, 8, 5, 15, 15);
            row.Label = Text(row.Root, "Roboter", 28, 3, 146, 18, 12, UiKit.Paper, TextRole.Caption, true);
            row.StateLabel = Text(row.Root, "Zustand", 178, 3, w - 178 - 10, 18, 12, UiKit.Muted, TextRole.Caption, false, TextAlignmentOptions.MidlineRight);
            // Left the progress of the order, right the box with what lies in it.
            row.Progress = UiGauges.Segments(row.Root, "Fortschritt", 10, 24, 126, 8, 10, UiKit.Orange);
            row.ProgressLabel = Text(row.Root, "Anteil", 140, 20, 40, 16, 11, UiKit.Paper, TextRole.Caption, true, TextAlignmentOptions.MidlineRight);
            UiKit.Picture(row.Root, "Kiste", IconKit.Get(Icon.ActUnload), 192, 21, 13, 13);
            row.Box = UiGauges.Stack(row.Root, "Kistenfüllung", 210, 24, 106, 8);
            row.BoxLabel = Text(row.Root, "Kisteninhalt", 320, 20, w - 320 - 10, 16, 11, UiKit.Paper, TextRole.Caption, true, TextAlignmentOptions.MidlineRight);

            const float gap = 4, size = 88, depth = 88, filter = 128;
            float pill = 21, top = h - pill - 3, x = 6;
            (row.Size, row.SizeLabel) = Choice(row.Root, "DepotArea:" + index, "Fläche", x, top, size, pill, () => ChangeSize(row));
            x += size + gap;
            (row.Depth, row.DepthLabel) = Choice(row.Root, "DepotDepth:" + index, "Tiefe", x, top, depth, pill, () => ChangeDepth(row));
            x += depth + gap;
            (row.NextFilter, row.FilterLabel) = Choice(row.Root, "DepotFilter:" + index, "Filter", x, top, filter, pill, () => ChangeFilter(row));
            row.FilterIcon = UiKit.Picture((RectTransform)row.NextFilter.transform, "Material", null, 7, 3, 15, 15);
            x += filter + gap;
            (row.Recall, row.RecallLabel) = Choice(row.Root, "DepotRecall:" + index, "Rückruf", x, top, w - x - 10, pill, () => Recall(row));
            row.Root.gameObject.SetActive(false);
            return row;
        }

        /// <summary>Tile that carries the chosen value; a click takes the next one.</summary>
        private static (Button button, TextMeshProUGUI label) Choice(RectTransform parent, string name, string labelName, float x, float y, float w,
            float h, UnityEngine.Events.UnityAction action)
        {
            var tile = Pill(parent, name, x, y, w, h, 12, action);
            UiText.Apply(tile.label, TextRole.Caption, 12);
            tile.label.name = labelName;
            tile.label.rectTransform.anchoredPosition = new Vector2(5, -1);
            tile.label.rectTransform.sizeDelta = new Vector2(w - 10, h - 2);
            return tile;
        }

        private MiningRobot RobotOf(Row row) => mining.FleetOf(row.Fleet) is MiningRobotFleet f && f ? f.RobotOrNull(row.Index) : null;

        /// <summary>The option after <paramref name="value"/>, from the last one back to the first.</summary>
        private static int Next(System.Collections.Generic.IReadOnlyList<int> options, int value)
        {
            for (int i = 0; i < options.Count - 1; i++)
                if (options[i] == value) return options[i + 1];
            return options[0];
        }

        private void NextPage()
        {
            page++; // Fill turns back to the first page behind the last one.
            window.Redraw();
        }

        private void ChangeSize(Row row)
        {
            var robot = RobotOf(row);
            if (robot != null) Configure(row, Next(robot.Spec.Sides, robot.Zone.Side), robot.ChosenDepth, robot.Filter);
        }

        private void ChangeDepth(Row row)
        {
            var robot = RobotOf(row);
            if (robot != null) Configure(row, robot.Zone.Side, Next(robot.Spec.Depths, robot.ChosenDepth), robot.Filter);
        }

        private void ChangeFilter(Row row)
        {
            var robot = RobotOf(row);
            if (robot != null && robot.Spec.Filter)
                Configure(row, robot.Zone.Side, robot.ChosenDepth, RobotText.NextFilter(mining.Elevator.Freight.Program, robot.Filter));
        }

        private void Configure(Row row, int side, int depth, int filter)
        {
            mining.ConfigureRobot(row.Fleet, row.Index, side, depth, filter);
            window.Redraw();
        }

        private void Recall(Row row)
        {
            if (RobotOf(row) == null) return;
            mining.RecallRobot(row.Fleet, row.Index);
            window.Redraw();
        }

        protected override void Fill()
        {
            int used = 0;
            bool single = target.Kind == DeviceKind.Robot;
            for (int i = 0; i < Fleets; i++) if (counters[i].gameObject.activeSelf == single) counters[i].gameObject.SetActive(!single);
            MiningRobot shown = null;
            if (single)
            {
                summary.text = Localization.Text("device.robotSettings");
                int index = mining.RobotIndex(target);
                if (index >= 0)
                {
                    var fleet = mining.FleetOf(target.Fleet);
                    shown = fleet.Robot(index);
                    Fill(ref used, fleet, target.Fleet, index);
                }
            }
            else
            {
                summary.text = string.Empty;
                for (int f = (int)RobotFleet.Precision; f <= (int)RobotFleet.Giant; f++)
                {
                    var fleet = mining.FleetOf((RobotFleet)f);
                    Count(f - (int)RobotFleet.Precision, fleet);
                    if (!fleet) continue;
                    for (int i = 0; i < fleet.Count; i++) Fill(ref used, fleet, (RobotFleet)f, i);
                }
            }
            int pages = Mathf.Max(1, (used + PerPage - 1) / PerPage);
            if (page >= pages) page = 0;
            for (int i = 0; i < MaxRows; i++)
            {
                bool visible = i < used && i / PerPage == page;
                if (rows[i].Root.gameObject.activeSelf != visible) rows[i].Root.gameObject.SetActive(visible);
            }
            if (pageButton.gameObject.activeSelf != pages > 1) pageButton.gameObject.SetActive(pages > 1);
            pageLabel.text = Localization.Format("fleet.page", page + 1, pages);
            if (empty.gameObject.activeSelf != (used == 0)) empty.gameObject.SetActive(used == 0);
            empty.text = Localization.Text("depot.none");
            FillOrder(shown);
        }

        /// <summary>Places of a robot type: one segment each, filled ones are taken.</summary>
        private void Count(int slot, MiningRobotFleet fleet)
        {
            int count = fleet ? fleet.Count : 0, limit = fleet ? fleet.Limit : 0;
            counterLabels[slot].text = Localization.Format("fleet.count." + slot, count, limit);
            counterBars[slot].Shape.Count = Mathf.Max(1, limit);
            counterBars[slot].Set(limit > 0 ? count / (float)limit : 0);
        }

        private void FillOrder(MiningRobot robot)
        {
            bool there = robot != null;
            if (order.gameObject.activeSelf != there) order.gameObject.SetActive(there);
            if (!there) return;
            ring.Set(robot.Progress);
            ringValue.text = Localization.Format("unit.percent", Mathf.RoundToInt(robot.Progress * 100));
            ringName.text = Localization.Text("fleet.progress");
            int chosen = robot.ChosenDepth;
            shaft.Set(chosen == RobotSpec.Unlimited ? robot.Progress : robot.Depth / Mathf.Max(1, chosen));
            shaftValue.text = Localization.Format("unit.m", Mathf.RoundToInt(robot.Depth));
            shaftName.text = Localization.Text("depot.depth");
        }

        private void Fill(ref int used, MiningRobotFleet robots, RobotFleet fleet, int index)
        {
            if (used >= MaxRows) return;
            var robot = robots.Robot(index);
            var spec = robots.Spec;
            var zone = robot.Zone;
            var row = rows[used++];
            row.Fleet = fleet;
            row.Index = index;
            row.State.sprite = IconKit.Get(RobotText.StateIcon(robot.Status), RobotText.StateTone(robot.Status));
            row.Label.text = Localization.Format("collector.crate", Localization.Text(spec.NameKey), index + 1);
            row.StateLabel.text = RobotText.State(robot);
            row.Progress.Set(robot.Progress);
            row.ProgressLabel.text = Localization.Format("unit.percent", Mathf.RoundToInt(robot.Progress * 100));
            var hopper = robot.Hopper;
            int part = 0;
            for (int m = 1; hopper.Capacity > 0 && m < HarvestInventory.MaterialSlots && part < UiShape.MaxParts; m++)
            {
                long amount = hopper.AmountOf((MaterialId)m);
                if (amount > 0) row.Box.SetPart(part++, (float)((double)amount / hopper.Capacity), IconKit.MaterialColor((MaterialId)m));
            }
            row.Box.TrimParts(part);
            row.BoxLabel.text = Localization.Format("device.fill", hopper.Amount / HarvestInventory.CubicMetre, hopper.Capacity / HarvestInventory.CubicMetre);

            row.SizeLabel.text = Localization.Format("fleet.zone", Mathf.RoundToInt(robots.Grid.Width(in zone, robot.Stand.magnitude)));
            row.Size.interactable = spec.Sides.Count > 1;
            row.SizeLabel.color = row.Size.interactable ? UiKit.Paper : UiKit.Muted;
            row.DepthLabel.text = RobotText.ShortDepth(robot.ChosenDepth);
            if (row.NextFilter.gameObject.activeSelf != spec.Filter) row.NextFilter.gameObject.SetActive(spec.Filter);
            if (spec.Filter)
            {
                // One material: its picture and name; everything: the words alone.
                var only = RobotText.FilterMaterial(mining.Elevator.Freight.Program, robot.Filter);
                bool one = only != MaterialId.None;
                row.FilterLabel.text = one ? only.Name() : Localization.Text("depot.filterAll");
                row.FilterIcon.enabled = one;
                if (one) row.FilterIcon.sprite = GameIcons.Material(only);
                var rect = row.FilterLabel.rectTransform;
                float left = one ? 24 : 5, width = ((RectTransform)row.NextFilter.transform).sizeDelta.x;
                rect.anchoredPosition = new Vector2(left, -1);
                rect.sizeDelta = new Vector2(width - left - 5, rect.sizeDelta.y);
            }
            row.Recall.interactable = robot.State != RobotState.Finished;
            row.RecallLabel.color = row.Recall.interactable ? UiKit.Paper : UiKit.Muted;
            row.RecallLabel.text = Localization.Text("depot.recall");
        }
    }
}
