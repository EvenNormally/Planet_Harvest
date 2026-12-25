using PlanetHarvest.Audio;
using PlanetHarvest.Machines;
using PlanetHarvest.Mining;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Robot list of a depot, and the face of a single robot. A row of the list shows the state as a symbol, the progress
    /// of the order and the fill of the box as bars; its tiles carry the chosen zone, depth and filter, and a click takes
    /// the next choice. A depot with many robots turns pages. A robot's own window shows the same as one large picture:
    /// progress as a ring, the shaft it digs, its box with the material in it, and the same tiles below. Every change goes
    /// through <see cref="EarthMining"/> (a guest asks the host).
    /// </summary>
    public sealed class DepotScreen : DevicePart
    {
        public const string PartName = "Roboterdepot";
        public const int MaxRows = 15;
        public const string PageButton = "DepotSeite";
        private const int PerPage = 6, Fleets = 3;
        private const float ListY = 30;
        /// <summary>Single robot: height of its picture, and the settings below it.</summary>
        private const float OrderHeight = 326, SettingsY = 334, SettingsHeight = 70, TileX = 6, TileGap = 4, TileHeight = 21;
        private static readonly float[] TileWidths = { 88, 88, 128 };

        private sealed class Row
        {
            public RobotFleet Fleet;
            public int Index;
            public RectTransform Root;
            /// <summary>Everything but the tiles; a single robot shows it large instead.</summary>
            public RectTransform Info;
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
        private readonly TextMeshProUGUI[] settingNames = new TextMeshProUGUI[3];
        private TextMeshProUGUI empty, pageLabel;
        private Button pageButton;
        private RectTransform order;
        private Image digger, orderState;
        private Glide ring, shaft;
        private Vessel box;
        private BigNumber progress, depth, load;
        private float rowHeight;
        private bool singleLaid;
        private int page, shownRobot, revision = -1, percentSeen = -1, depthSeen = -1;
        private long loadSeen = -1, roomSeen = -1;

        protected override string ObjectName => PartName;
        public override GameObject First => rows[page * PerPage].Root.gameObject.activeSelf ? rows[page * PerPage].Size.gameObject : null;

        protected override void Build(float w, float h)
        {
            const float cell = 112, step = 120;
            for (int i = 0; i < Fleets; i++)
            {
                var box = counters[i] = Rect(root, "Bestand", i * step, 0, cell, 26);
                counterLabels[i] = Text(box, "Anzahl", 2, 0, cell - 2, 16, 12, UiKit.Paper, TextRole.Caption, true);
                counterBars[i] = UiGauges.Segments(box, "Plätze", 2, 18, cell - 10, 6, 1, UiKit.Orange);
            }
            (pageButton, pageLabel) = Pill(root, PageButton, w - 52, 1, 52, 24, 12, NextPage, ButtonVoice.Tab);
            empty = Text(root, "Leer", 2, ListY + 4, w - 4, 40, 13, UiKit.Muted, TextRole.Body, false, TextAlignmentOptions.TopLeft);
            float rowStep = (h - ListY + 4) / PerPage;
            rowHeight = rowStep - 4;
            for (int i = 0; i < MaxRows; i++) rows[i] = MakeRow(i, ListY + i % PerPage * rowStep, w, rowHeight);
            BuildOrder(w);
        }

        /// <summary>
        /// The face of one robot: left the progress with its state inside the ring, in the middle the robot on its shaft,
        /// which fills downwards, right its box; under each the number that belongs to it.
        /// </summary>
        private void BuildOrder(float w)
        {
            order = ScreenKit.Panel(root, "Auftragsbild", 0, 0, w, OrderHeight, 18).rectTransform;
            const float column = 128, middleX = 144, rightX = 280, numbersY = 262, shaftY = 84, shaftHeight = 168, shaftWidth = 52;
            ring = UiGauges.Ring(order, "Fortschrittsring", 14, 76, 120, UiKit.Orange, 11);
            orderState = UiKit.Picture(order, "Zustandsbild", null, 14 + 34, 76 + 34, 52, 52);
            digger = UiKit.Picture(order, "Roboterbild", null, middleX + (column - 68) * .5f, 12, 68, 68);
            shaft = UiGauges.Column(order, "Schacht", 0, 0, shaftWidth, shaftHeight, UiKit.Orange);
            // Dug from the top: the column stands on its head.
            var dug = (RectTransform)shaft.transform;
            dug.pivot = new Vector2(.5f, .5f);
            dug.anchoredPosition = new Vector2(middleX + column * .5f, -(shaftY + shaftHeight * .5f));
            dug.localScale = new Vector3(1, -1, 1);
            box = UiFaces.Container(order, "Kiste", rightX + 10, 22, column - 20, shaftY + shaftHeight - 22);
            progress = UiFaces.Number(order, "Fortschritt", 10, numbersY, column, 28, TextAlignmentOptions.Center);
            depth = UiFaces.Number(order, "Tiefe", middleX, numbersY, column, 28, TextAlignmentOptions.Center);
            load = UiFaces.Number(order, "Kisteninhalt", rightX - 4, numbersY, w - rightX, 28, TextAlignmentOptions.Center);
            float x = TileX;
            for (int i = 0; i < settingNames.Length; i++)
            {
                settingNames[i] = Text(root, "Einstellung", x + 5, SettingsY + 5, TileWidths[i] - 10, 18, 12, UiKit.Muted, TextRole.Caption);
                x += TileWidths[i] + TileGap;
            }
        }

        /// <summary>The first row lies in the list, or as the settings under the picture of a single robot.</summary>
        private void Lay(bool single)
        {
            foreach (var name in settingNames) if (name.gameObject.activeSelf != single) name.gameObject.SetActive(single);
            if (singleLaid == single) return;
            singleLaid = single;
            var row = rows[0];
            StoragePart.Show(row.Info, !single);
            float h = single ? SettingsHeight : rowHeight;
            row.Root.anchoredPosition = new Vector2(0, single ? -SettingsY : -ListY);
            row.Root.sizeDelta = new Vector2(row.Root.sizeDelta.x, h);
            // The names stand above the tiles, so the row lies under them.
            if (single) row.Root.SetAsFirstSibling();
            float tile = single ? 36 : TileHeight, y = h - tile - (single ? 7 : 3);
            Raise(row.Size, row.SizeLabel, y, tile);
            Raise(row.Depth, row.DepthLabel, y, tile);
            Raise(row.NextFilter, row.FilterLabel, y, tile);
            Raise(row.Recall, row.RecallLabel, y, tile);
            row.FilterIcon.rectTransform.anchoredPosition = new Vector2(7, -(tile - 15) * .5f);
        }

        private static void Raise(Button button, TextMeshProUGUI label, float y, float h)
        {
            var rect = (RectTransform)button.transform;
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, -y);
            rect.sizeDelta = new Vector2(rect.sizeDelta.x, h);
            label.rectTransform.sizeDelta = new Vector2(label.rectTransform.sizeDelta.x, h - 2);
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
            var info = row.Info = Rect(row.Root, "Angaben", 0, 0, w, h);
            row.State = UiKit.Picture(info, "Zustandssymbol", null, 8, 5, 15, 15);
            row.Label = Text(info, "Roboter", 28, 3, 146, 18, 12, UiKit.Paper, TextRole.Caption, true);
            row.StateLabel = Text(info, "Zustand", 178, 3, w - 178 - 10, 18, 12, UiKit.Muted, TextRole.Caption, false, TextAlignmentOptions.MidlineRight);
            // Left the progress of the order, right the box with what lies in it.
            row.Progress = UiGauges.Segments(info, "Fortschritt", 10, 24, 126, 8, 10, UiKit.Orange);
            row.ProgressLabel = Text(info, "Anteil", 140, 20, 40, 16, 11, UiKit.Paper, TextRole.Caption, true, TextAlignmentOptions.MidlineRight);
            UiKit.Picture(info, "Kiste", IconKit.Get(Icon.ActUnload), 192, 21, 13, 13);
            row.Box = UiGauges.Stack(info, "Kistenfüllung", 210, 24, 106, 8);
            row.BoxLabel = Text(info, "Kisteninhalt", 320, 20, w - 320 - 10, 16, 11, UiKit.Paper, TextRole.Caption, true, TextAlignmentOptions.MidlineRight);

            const float pill = TileHeight;
            float top = h - pill - 3, x = TileX;
            (row.Size, row.SizeLabel) = Choice(row.Root, "DepotArea:" + index, "Fläche", x, top, TileWidths[0], pill, () => ChangeSize(row), ButtonVoice.Step);
            x += TileWidths[0] + TileGap;
            (row.Depth, row.DepthLabel) = Choice(row.Root, "DepotDepth:" + index, "Tiefe", x, top, TileWidths[1], pill, () => ChangeDepth(row), ButtonVoice.Step);
            x += TileWidths[1] + TileGap;
            (row.NextFilter, row.FilterLabel) = Choice(row.Root, "DepotFilter:" + index, "Filter", x, top, TileWidths[2], pill, () => ChangeFilter(row), ButtonVoice.Step);
            row.FilterIcon = UiKit.Picture((RectTransform)row.NextFilter.transform, "Material", null, 7, 3, 15, 15);
            x += TileWidths[2] + TileGap;
            (row.Recall, row.RecallLabel) = Choice(row.Root, "DepotRecall:" + index, "Rückruf", x, top, w - x - 10, pill, () => Recall(row));
            row.Root.gameObject.SetActive(false);
            return row;
        }

        /// <summary>Tile that carries the chosen value; a click takes the next one.</summary>
        private static (Button button, TextMeshProUGUI label) Choice(RectTransform parent, string name, string labelName, float x, float y, float w,
            float h, UnityEngine.Events.UnityAction action, ButtonVoice voice = ButtonVoice.Click)
        {
            var tile = Pill(parent, name, x, y, w, h, 12, action, voice);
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
            Lay(single);
            if (single)
            {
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
            bool other = shownRobot != target.Id * 8 + (int)target.Fleet;
            if (other || revision != Localization.Revision)
            {
                shownRobot = target.Id * 8 + (int)target.Fleet;
                revision = Localization.Revision;
                percentSeen = depthSeen = -1;
                loadSeen = roomSeen = -1;
                digger.sprite = GameIcons.Build(DeviceText.EntryId(mining, target));
                settingNames[0].text = Localization.Text("depot.size");
                settingNames[1].text = Localization.Text("depot.depth");
            }
            settingNames[2].text = robot.Spec.Filter ? Localization.Text("depot.nextFilter") : string.Empty;
            int chosen = robot.ChosenDepth;
            float dug = chosen == RobotSpec.Unlimited ? robot.Progress : robot.Depth / Mathf.Max(1, chosen);
            if (other)
            {
                ring.Snap(robot.Progress);
                shaft.Snap(dug);
            }
            else
            {
                ring.Set(robot.Progress);
                shaft.Set(dug);
            }
            orderState.sprite = IconKit.Get(RobotText.StateIcon(robot.Status), RobotText.StateTone(robot.Status));
            UiFaces.Layers(box, robot.Hopper);

            const long unit = HarvestInventory.CubicMetre;
            int percent = Mathf.RoundToInt(robot.Progress * 100), metres = Mathf.RoundToInt(robot.Depth);
            long held = robot.Hopper.Amount / unit, room = robot.Hopper.Capacity / unit;
            if (percent != percentSeen)
            {
                percentSeen = percent;
                progress.Set(Localization.Format("unit.percent", percent), null, Localization.Text("fleet.progress"));
            }
            if (metres != depthSeen)
            {
                depthSeen = metres;
                depth.Set(Localization.Format("unit.count", metres), Localization.Text("radar.metre"), Localization.Text("depot.depth"));
            }
            if (held == loadSeen && room == roomSeen) return;
            loadSeen = held;
            roomSeen = room;
            load.Set(Localization.Format("unit.count", held), Localization.Format("window.ofVolume", room), Localization.Text("device.content"));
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
