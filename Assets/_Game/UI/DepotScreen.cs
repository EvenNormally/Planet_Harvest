using System.Collections.Generic;
using PlanetHarvest.Audio;
using PlanetHarvest.Buildings;
using PlanetHarvest.Machines;
using PlanetHarvest.Mining;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Robot list of a depot, and the face of a single robot. The list shows on its glass how many places are taken and
    /// one row per robot: its picture, a lamp with its state, the progress of its order and the fill of its box; a click
    /// opens the robot. Select the robot or its box next to the instrument to start, stop or collect. The plot, shaft
    /// and filter open their choices, with the keys for recall and the beam below them.
    /// Every change goes through <see cref="EarthMining"/> (a guest asks the host).
    /// </summary>
    public sealed class DepotScreen : DevicePart
    {
        public const string PartName = "Roboterdepot";
        public const int MaxRows = 15;
        /// <summary>Row of the list; the number counts through all robots.</summary>
        public const string RowPrefix = "DepotRoboter:";
        /// <summary>The rows and keys of a single robot.</summary>
        public const string AreaRow = "DepotArea:0", DepthRow = "DepotDepth:0", FilterRow = "DepotFilter:0", RecallButton = "DepotRecall:0",
            LinkButton = "DepotLink:0";
        private const int Fleets = 3;
        private const float ListWidth = 456, ListHeight = 400, OrderWidth = 408, GlassHeight = 246, RowHeight = 60, RowGap = 6;
        private const float SettingsY = GlassHeight + CasingKit.Gap, SettingStep = CasingKit.Row + RowGap;

        private const float BoardWidth = 584, DepotHeight = 422, OrderGlass = 390, Mid = BoardWidth * .5f;
        private const float HoodWidth = 280, HoodHeight = 140, HoodTop = 12, DialWidth = 228, DialTop = 36, DialHeight = 164;
        private const float Wing = 138, Padding = 10, ActionsTop = 10, ActionHeight = 202, CaptionY = 138, ActionY = 160;
        private const float ChestWidth = 130, ChestHeight = 112, ChestTop = 12, WindowX = 17, WindowY = 36, WindowW = 104, WindowH = 59;
        private const float OptionsTop = 222, OptionWidth = 182, OptionHeight = 158, OptionStride = 190, HalfOption = OptionWidth * .5f;
        private const float LabelY = 108, ChoiceY = 129, Mark = 14, ZoneWidth = 128, ZoneHeight = 96, ShaftWidth = 118, ShaftHeight = 106;
        private const float Valve = 84, Sample = 50, KeyTop = OrderGlass + CasingKit.Gap;
        private const float GateWidth = 318, GateHeight = 166, GateY = 148, GateLabel = 32;

        private sealed class Row
        {
            public DeviceTarget Robot;
            public Button Button;
            public Image Picture, Lamp;
            public TextMeshProUGUI Name, State, Share, Load;
            public CasingGlide Progress;
            public UiShape Box;
            public int PercentSeen = -1, Revision = -1;
            public long LoadSeen = -1, RoomSeen = -1;
        }

        private readonly Row[] rows = new Row[MaxRows];
        private readonly TextMeshProUGUI[] counterLabels = new TextMeshProUGUI[Fleets];
        private readonly CasingGlide[] counterBars = new CasingGlide[Fleets];
        /// <summary>What the filter page lists: the materials of the program a robot can be told to mine.</summary>
        private readonly List<MaterialId> filterable = new List<MaterialId>();
        private RectTransform list, order;
        private ScrollRect scroll;
        private TextMeshProUGUI empty;
        private Sprite garage;
        private Button build;
        private Image body, filterPicture, areaArrow;
        private TextMeshProUGUI buildLabel;
        private Vessel stock;
        private CasingDial dial;
        private CasingStat depth, load;
        private UiShape loadMix;
        private CasingDropdown area, reach, filter;
        private CasingKey recall, link;
        private int shownRobot = -1, revision = -1, percentSeen = -1, depthSeen = -1, chosenSeen = -1;
        private long loadSeen = -1, roomSeen = -1;

        protected override string ObjectName => PartName;
        public override bool Glazed => false;

        /// <summary>The window asks for the size before it fills the face, so this reads the device it is about to show.</summary>
        public override Vector2 Size
        {
            get
            {
                bool single = mining && mining.Device.Kind == DeviceKind.Robot;
                if (garage) return new Vector2(BoardWidth, single ? KeyTop + CasingKit.KeyHeight : DepotHeight);
                return single ? new Vector2(OrderWidth, KeysY(HasFilter(mining.Device.Fleet)) + CasingKit.KeyHeight)
                    : new Vector2(ListWidth, ListHeight);
            }
        }

        public override GameObject First => target.Kind == DeviceKind.Robot ? area.Button.interactable ? area.gameObject : reach.gameObject
            : rows[0].Button.gameObject.activeSelf ? rows[0].Button.gameObject : build ? build.gameObject : null;

        public override bool Offers(SheetFix fix) => garage && (mining.Device.Kind == DeviceKind.Robot
            ? fix == SheetFix.LinkOut || (fix == SheetFix.SwitchOn && mining.AtDevice(mining.Device)) : fix == SheetFix.Build);

        private bool HasFilter(RobotFleet kind) => mining.FleetOf(kind) is MiningRobotFleet fleet && fleet && fleet.Spec.Filter;
        private static float KeysY(bool filtered) => SettingsY + SettingStep * (filtered ? 2 : 1);

        protected override void Build(float w, float h)
        {
            var hood = DeviceArtLibrary.Get("Depot/MeterHood");
            var chest = DeviceArtLibrary.Get("Depot/RobotChest");
            var plot = DeviceArtLibrary.Get("Depot/DigArea");
            var shaft = DeviceArtLibrary.Get("Depot/MineLayers");
            var valve = DeviceArtLibrary.Get("Frachtdock/FilterValve");
            if (hood && chest && plot && shaft && valve) garage = DeviceArtLibrary.Get("Depot/DepotFront");
            BuildList(garage ? BoardWidth : ListWidth, garage ? DepotHeight : ListHeight);
            if (garage) BuildBoard(hood, chest, plot, shaft, valve);
            else BuildOrder(OrderWidth);
            BindOrder(garage ? BoardWidth : OrderWidth);
        }

        private void BuildList(float w, float h)
        {
            const float pad = 12, fleetSize = 60;
            float top = garage ? 96 : 64;
            list = CasingKit.Pane(root, "Roboterliste", 0, 0, w, h, false).rectTransform;
            float cell = (w - pad * 2 - CasingKit.Gap * (Fleets - 1)) / Fleets;
            for (int i = 0; i < Fleets; i++)
            {
                var tile = CasingKit.Tile(list, "Bestand", pad + i * (cell + CasingKit.Gap), pad, cell, top - pad - CasingKit.Gap).rectTransform;
                float at = garage ? fleetSize + 6 : 10;
                if (garage)
                {
                    var icon = GameIcons.Build(i == 0 ? "robot" : i == 1 ? "sweeper" : "giant");
                    CasingKit.Picture(tile, "Typ", icon, 4, 8, fleetSize, fleetSize, Color.white);
                }
                counterLabels[i] = CasingKit.Text(tile, "Anzahl", at, garage ? 17 : 4, cell - at - 10, 20, 13, CasingKit.Cream, TextRole.Caption, true);
                counterBars[i] = CasingGauges.Bar(tile, "Plätze", at, garage ? 46 : 28, cell - at - 10, 7, 1, CasingKit.Readout);
            }
            scroll = CasingControls.Scroll(list, "Liste", 8, top, w - 16, h - top - 8);
            float width = w - 16 - CasingControls.ScrollInset;
            for (int i = 0; i < MaxRows; i++) rows[i] = MakeRow(i, width);
            empty = CasingKit.Text(list, "Leer", 32, top + 16, w - 64, garage ? 28 : 48, 15, CasingKit.Dim, TextRole.Body, false, TextAlignmentOptions.Top);
            if (!garage) return;
            var hit = CasingKit.Box(list, Mid - GateWidth * .5f, GateY, GateWidth, GateHeight + GateLabel, Color.clear);
            hit.name = BuildingScreen.FixButton;
            var gates = CasingKit.Picture(hit.rectTransform, "Halle", garage, 0, 0, GateWidth, GateHeight, Color.white);
            buildLabel = CasingKit.Text(hit.rectTransform, "Bauplan", 0, GateHeight, GateWidth, GateLabel, 18, CasingKit.Readout,
                TextRole.Value, true, TextAlignmentOptions.Center);
            build = CasingControls.DiagramKey(gates, () => window.ActivateFix(), hit: hit);
        }

        private Row MakeRow(int index, float w)
        {
            const float boxWidth = 78, shareWidth = 58, gap = 14;
            float boxX = w - boxWidth - 8, shareX = boxX - gap - shareWidth;
            var row = new Row();
            row.Button = CasingControls.ListRow(scroll.content, RowPrefix + index, 0, index * RowHeight, w, RowHeight - 2, () => Open(row),
                ButtonVoice.Pick, scroll);
            var rect = (RectTransform)row.Button.transform;
            if (index > 0) CasingKit.Hair(rect, 6, -1.5f, w - 12, 1);
            float size = garage ? 52 : 42, at = size + 14;
            row.Picture = CasingKit.Picture(rect, "Roboterbild", null, 6, (RowHeight - 2 - size) * .5f, size, size, Color.white);
            row.Name = CasingKit.Text(rect, "Roboter", at, 7, shareX - at - 8, 22, 15, CasingKit.Cream, TextRole.Value, true);
            row.Lamp = CasingKit.Lamp(rect, "Zustandslampe", at + 1, 34, 12);
            row.State = CasingKit.Text(rect, "Zustand", at + 21, 30, shareX - at - 29, 20, 13, CasingKit.Dim, TextRole.Caption);
            row.Share = CasingKit.Text(rect, "Anteil", shareX, 9, shareWidth, 20, 15, CasingKit.Readout, TextRole.Value, true);
            row.Progress = CasingGauges.Bar(rect, "Fortschritt", shareX, 36, shareWidth, 8, 1, CasingKit.Readout);
            row.Load = CasingKit.Text(rect, "Kisteninhalt", boxX, 9, boxWidth, 20, 12, CasingKit.Cream, TextRole.Caption, true);
            row.Box = UiGauges.Stack(rect, "Kistenfüllung", boxX, 36, boxWidth, 8);
            row.Button.gameObject.SetActive(false);
            return row;
        }

        private void BuildOrder(float w)
        {
            const float pad = 12, tileY = 180, tileHeight = 56;
            order = FaceParts.Area(root, "Auftrag", 0, 0, w, KeysY(true) + CasingKit.KeyHeight);
            var glass = CasingKit.Pane(order, "Auftragsbild", 0, 0, w, GlassHeight).rectTransform;
            dial = CasingGauges.Dial(glass, "Fortschritt", 54, 10, w - 108, 164, 11, 240, 32);
            float tile = (w - pad * 2 - CasingKit.Gap) * .5f;
            depth = CasingGauges.Stat(glass, "Tiefe", pad, tileY, tile, tileHeight, IconKit.Get(Icon.Measure), true);
            load = CasingGauges.Stat(glass, "Kiste", pad + tile + CasingKit.Gap, tileY, tile, tileHeight, IconKit.Get(Icon.Backpack), true);
            // The box shows what lies in it, so its bar is made of the colours of the materials.
            load.Bar.gameObject.SetActive(false);
            loadMix = UiGauges.Stack(load.Tile.rectTransform, "Kistenfüllung", 10, tileHeight - 15, tile - 20, 6);

            float half = (w - CasingKit.Gap) * .5f;
            area = CasingControls.Dropdown(order, AreaRow, 0, SettingsY, half, CasingKit.Row, Localization.Text("depot.size"));
            reach = CasingControls.Dropdown(order, DepthRow, half + CasingKit.Gap, SettingsY, half, CasingKit.Row, Localization.Text("depot.depth"));
            // Several materials at once: the row opens a page instead of a list.
            filter = CasingControls.Dropdown(order, FilterRow, 0, SettingsY + SettingStep, w, CasingKit.Row, Localization.Text("depot.nextFilter"),
                IconKit.Get(Icon.Gem));
        }

        private void BuildBoard(Sprite hood, Sprite chest, Sprite plot, Sprite shaft, Sprite valve)
        {
            order = FaceParts.Area(root, "Auftrag", 0, 0, BoardWidth, KeyTop + CasingKit.KeyHeight);
            var glass = CasingKit.Pane(order, "Auftragsbild", 0, 0, BoardWidth, OrderGlass, false).rectTransform;
            CasingKit.Picture(glass, "Messwerk", hood, Mid - HoodWidth * .5f, HoodTop, HoodWidth, HoodHeight, Color.white);
            dial = CasingGauges.Dial(glass, "Fortschritt", Mid - DialWidth * .5f, DialTop, DialWidth, DialHeight, 7, 180, 32);
            dial.Readout.Root.anchoredPosition += Vector2.down * 10;
            BuildActions(glass, chest);
            CasingKit.Hair(glass, Padding + 2, OptionsTop - 6, BoardWidth - 2 * (Padding + 2), 1);

            area = Option(glass, AreaRow, plot, ZoneWidth, ZoneHeight, out areaArrow);
            reach = Option(glass, DepthRow, shaft, ShaftWidth, ShaftHeight, out _);
            filter = Option(glass, FilterRow, valve, Valve, Valve, out _);
            filterPicture = CasingKit.Picture(filter.Symbol.rectTransform, "Material", null, (Valve - Sample) * .5f, (Valve - Sample) * .5f,
                Sample, Sample, Color.white);
            const float rulerW = 20, rulerTop = 6, rulerH = 86;
            // A scale reads upwards. In this shaft the marker starts at the surface and descends.
            depth = new CasingStat
            {
                Caption = reach.Caption, Value = reach.Value,
                Bar = CasingGauges.Scale(reach.Symbol.rectTransform, "Bohrtiefe", (ShaftWidth - rulerW) * .5f, rulerTop, rulerW, rulerH)
            };
        }

        private void BuildActions(RectTransform glass, Sprite chest)
        {
            const float machine = 128, key = 20;
            var start = CasingKit.Box(glass, Padding, ActionsTop, Wing, ActionHeight, Color.clear);
            var left = start.rectTransform;
            body = CasingKit.Picture(left, "Maschine", null, (Wing - machine) * .5f, 4, machine, machine, Color.white);
            var run = CasingKit.Text(left, "Schalten", 0, CaptionY, Wing, 22, 16, CasingKit.Cream, TextRole.Value, true, TextAlignmentOptions.Center);
            var cap = UiGauges.KeyCap(left, "Taste", (Wing - key) * .5f, ActionY + 4, key);
            MainOnGlass(start, body, run, cap);

            var take = CasingKit.Box(glass, BoardWidth - Padding - Wing, ActionsTop, Wing, ActionHeight, Color.clear);
            var right = take.rectTransform;
            var box = CasingKit.Picture(right, "Kiste", chest, (Wing - ChestWidth) * .5f, ChestTop, ChestWidth, ChestHeight, Color.white);
            stock = UiFaces.Container(right, "Kistenfüllung", WindowX, WindowY, WindowW, WindowH);
            stock.Wall = 1;
            load = new CasingStat { Value = CasingKit.Text(right, "Inhalt", 0, CaptionY, Wing, 22, 16, CasingKit.Readout,
                TextRole.Value, true, TextAlignmentOptions.Center) };
            var collect = CasingKit.Text(right, "Entnehmen", 0, ActionY, Wing, 24, 15, CasingKit.Cream, TextRole.Value, true, TextAlignmentOptions.Center);
            SecondOnGlass(take, box, collect, null);
        }

        private static CasingDropdown Option(RectTransform glass, string name, Sprite art, float width, float height, out Image arrow)
        {
            var hit = CasingKit.Box(glass, 0, OptionsTop, OptionWidth, OptionHeight, Color.clear);
            hit.name = name;
            var row = hit.rectTransform;
            var part = CasingKit.Picture(row, "Bild", art, HalfOption - width * .5f, (LabelY - height) * .5f, width, height, Color.white);
            var title = CasingKit.Text(row, "Name", 0, LabelY, OptionWidth, 20, 14, CasingKit.Cream, TextRole.Caption, false, TextAlignmentOptions.Center);
            var value = CasingKit.Text(row, "Wert", Mark + 4, ChoiceY, OptionWidth - 2 * (Mark + 4), 24, 16, CasingKit.Readout,
                TextRole.Value, true, TextAlignmentOptions.Center);
            arrow = CasingKit.Picture(row, "Pfeil", CasingArt.Glyph(CasingGlyph.ChevronDown), OptionWidth - Mark - 3, ChoiceY + 5, Mark, Mark, CasingKit.Readout);
            return CasingControls.DiagramDropdown(hit, part, null, title, value);
        }

        private void LayoutOptions(bool filtered, bool sizes)
        {
            const float centreX = Mid - HalfOption;
            float offset = filtered ? OptionStride : OptionStride * .65f;
            area.GetComponent<RectTransform>().anchoredPosition = new Vector2(centreX - offset, -OptionsTop);
            reach.GetComponent<RectTransform>().anchoredPosition = new Vector2(filtered ? centreX : centreX + offset, -OptionsTop);
            filter.GetComponent<RectTransform>().anchoredPosition = new Vector2(centreX + OptionStride, -OptionsTop);
            FaceParts.Show(areaArrow, sizes);
        }

        private void BindOrder(float w)
        {
            float half = (w - CasingKit.Gap) * .5f;
            area.Bind(() => Robot?.Spec.Sides.Count ?? 0, AreaText, () => IndexOf(Robot?.Spec.Sides, Robot?.Zone.Side ?? 0), ChooseArea);
            reach.Bind(() => Robot?.Spec.Depths.Count ?? 0, index => RobotText.ShortDepth(Robot.Spec.Depths[index]),
                () => IndexOf(Robot?.Spec.Depths, Robot?.ChosenDepth ?? 0), ChooseDepth, showOption: !garage);
            filter.Button.onClick.AddListener(OpenFilter);
            recall = CasingControls.Key(order, RecallButton, 0, 0, half, CasingKit.KeyHeight, Recall, KeyLook.Plain, ButtonVoice.Click, 15);
            link = CasingControls.Key(order, LinkButton, 0, 0, half, CasingKit.KeyHeight, Link, KeyLook.Plain, ButtonVoice.Click, 15);
            order.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ what a click does

        /// <summary>The robot whose window is open, or null (the list, or a robot that was just taken away).</summary>
        private MiningRobot Robot
        {
            get
            {
                if (target.Kind != DeviceKind.Robot) return null;
                int index = mining.RobotIndex(target);
                return index >= 0 && mining.FleetOf(target.Fleet) is MiningRobotFleet fleet && fleet ? fleet.RobotOrNull(index) : null;
            }
        }

        private void Open(Row row)
        {
            if (mining.DeviceExists(row.Robot)) mining.OpenDevice(row.Robot);
            else window.Redraw();
        }

        private static int IndexOf(IReadOnlyList<int> options, int value)
        {
            for (int i = 0; options != null && i < options.Count; i++) if (options[i] == value) return i;
            return -1;
        }

        /// <summary>A size as its width on the ground: measured for the zone it has, in proportion for the others.</summary>
        private string AreaText(int index)
        {
            var robot = Robot;
            var zone = robot.Zone;
            float width = mining.FleetOf(target.Fleet).Grid.Width(in zone, robot.Stand.magnitude);
            return Localization.Format("fleet.zone", Mathf.RoundToInt(width * robot.Spec.Sides[index] / Mathf.Max(1, zone.Side)));
        }

        private void ChooseArea(int index)
        {
            var robot = Robot;
            if (robot != null && index < robot.Spec.Sides.Count) Configure(robot.Spec.Sides[index], robot.ChosenDepth, robot.Filter);
        }

        private void ChooseDepth(int index)
        {
            var robot = Robot;
            if (robot != null && index < robot.Spec.Depths.Count) Configure(robot.Zone.Side, robot.Spec.Depths[index], robot.Filter);
        }

        private void OpenFilter()
        {
            var robot = Robot;
            if (robot == null || !robot.Spec.Filter) return;
            filterable.Clear();
            var materials = mining.Elevator.Freight.Program.Materials;
            for (int i = 0; i < materials.Count; i++) if (MaterialFilter.Only(materials[i].Id) != 0) filterable.Add(materials[i].Id);
            int now = robot.Filter;
            window.Pick.Open(Localization.Text("works.filter.title"), filterable.Count, i => filterable[i].Name(), i => GameIcons.Material(filterable[i]),
                i => (now & MaterialFilter.Bit(filterable[i])) != 0, ApplyFilter);
        }

        /// <summary>Sends the filter once; no material and every material both mean "everything".</summary>
        private void ApplyFilter(bool[] chosen, int count)
        {
            var robot = Robot;
            if (robot == null) return;
            int mask = MaterialFilter.All, on = 0;
            for (int i = 0; i < count && i < filterable.Count; i++)
            {
                if (!chosen[i]) continue;
                mask = MaterialFilter.With(mask, filterable[i], true);
                on++;
            }
            if (on == filterable.Count) mask = MaterialFilter.All;
            if (mask != robot.Filter) Configure(robot.Zone.Side, robot.ChosenDepth, mask);
        }

        private void Configure(int side, int depthLimit, int materials)
        {
            mining.ConfigureRobot(target.Fleet, mining.RobotIndex(target), side, depthLimit, materials);
            window.Redraw();
        }

        private void Recall()
        {
            if (Robot == null) return;
            mining.RecallRobot(target.Fleet, mining.RobotIndex(target));
            window.Redraw();
        }

        /// <summary>The mast tool with the box of the robot as the source of the new chain.</summary>
        private void Link()
        {
            if (Robot != null) mining.StartBeamAt(target, false);
        }

        // ------------------------------------------------------------------ filling

        protected override void Fill()
        {
            bool single = target.Kind == DeviceKind.Robot;
            FaceParts.Show(list, !single);
            FaceParts.Show(order, single);
            if (single)
            {
                var robot = Robot;
                if (robot != null) FillOrder(robot);
            }
            else FillList();
        }

        private void FillList()
        {
            int used = 0;
            for (int f = (int)RobotFleet.Precision; f <= (int)RobotFleet.Giant; f++)
            {
                var fleet = mining.FleetOf((RobotFleet)f);
                Count(f - (int)RobotFleet.Precision, fleet);
                if (!fleet) continue;
                for (int i = 0; i < fleet.Count && used < MaxRows; i++) Fill(rows[used++], fleet, (RobotFleet)f, i);
            }
            for (int i = 0; i < MaxRows; i++) FaceParts.Show(rows[i].Button, i < used);
            CasingControls.SetScrollHeight(scroll, used * RowHeight);
            if (garage)
            {
                FaceParts.Show(scroll, used > 0);
                FaceParts.Show(build, used == 0);
                if (used == 0) buildLabel.text = Localization.Text("fix.Build");
            }
            FaceParts.Show(empty, used == 0);
            if (used == 0) empty.text = Localization.Text("depot.none");
        }

        /// <summary>Places of a robot type: one segment each, filled ones are taken.</summary>
        private void Count(int slot, MiningRobotFleet fleet)
        {
            int count = fleet ? fleet.Count : 0, limit = fleet ? fleet.Limit : 0;
            counterLabels[slot].text = Localization.Format("fleet.count." + slot, count, limit);
            var bar = counterBars[slot];
            int places = Mathf.Max(1, limit);
            if (bar.Shape.Count != places)
            {
                bar.Shape.Count = places;
                bar.Shape.Thickness = places > 1 ? 3 : 0;
            }
            bar.Set(limit > 0 ? count / (float)limit : 0);
        }

        private void Fill(Row row, MiningRobotFleet robots, RobotFleet fleet, int index)
        {
            var robot = robots.Robot(index);
            var device = DeviceTarget.Robot(fleet, robot.Id);
            bool other = !row.Robot.Same(device);
            if (other || row.Revision != Localization.Revision)
            {
                row.Robot = device;
                row.Revision = Localization.Revision;
                row.PercentSeen = -1;
                row.LoadSeen = row.RoomSeen = -1;
                row.Picture.sprite = GameIcons.Build(DeviceText.EntryId(mining, device));
            }
            // The number is the place in the fleet: it moves up when a robot before it is taken away.
            row.Name.text = Localization.Format("collector.crate", Localization.Text(robots.Spec.NameKey), index + 1);
            CasingKit.SetLamp(row.Lamp, RobotText.StateTone(robot.Status), robot.Status == RobotStatus.NoTaker);
            row.State.text = robot.End == RobotEnd.Recalled ? Localization.Text("robot.recalled") : RobotText.State(robot);
            if (other) row.Progress.Snap(robot.Progress);
            else row.Progress.Set(robot.Progress);
            int percent = Mathf.RoundToInt(robot.Progress * 100);
            if (percent != row.PercentSeen)
            {
                row.PercentSeen = percent;
                row.Share.text = Localization.Format("unit.percent", percent);
            }
            FaceParts.Mix(row.Box, robot.Hopper);
            const long unit = HarvestInventory.CubicMetre;
            long held = robot.Hopper.Amount / unit, room = robot.Hopper.Capacity / unit;
            if (held == row.LoadSeen && room == row.RoomSeen) return;
            row.LoadSeen = held;
            row.RoomSeen = room;
            row.Load.text = Localization.Format("device.fill", held, room);
        }

        private void FillOrder(MiningRobot robot)
        {
            var spec = robot.Spec;
            int key = target.Id * 8 + (int)target.Fleet;
            bool other = shownRobot != key, renamed = revision != Localization.Revision;
            if (other || renamed)
            {
                shownRobot = key;
                revision = Localization.Revision;
                percentSeen = depthSeen = chosenSeen = -1;
                loadSeen = roomSeen = -1;
                float y = garage ? KeyTop : KeysY(spec.Filter), half = ((garage ? BoardWidth : OrderWidth) - CasingKit.Gap) * .5f;
                recall.Place(0, y, half);
                link.Place(half + CasingKit.Gap, y, half);
                recall.SetText(Localization.Text("depot.recall"));
                link.SetText(Localization.Text("fix.LinkOut"));
                FaceParts.Name(area, Localization.Text("depot.size"));
                FaceParts.Name(reach, Localization.Text("depot.depth"));
                if (garage)
                {
                    body.sprite = GameIcons.Build(DeviceText.EntryId(mining, target));
                    LayoutOptions(spec.Filter, spec.Sides.Count > 1);
                }
                else
                {
                    depth.SetCaption(Localization.Text("depot.depth"));
                    load.SetCaption(Localization.Text("device.content"));
                }
            }

            int percent = Mathf.RoundToInt(robot.Progress * 100), metres = Mathf.RoundToInt(robot.Depth), chosen = robot.ChosenDepth;
            float dug = chosen == RobotSpec.Unlimited ? robot.Progress : robot.Depth / Mathf.Max(1, chosen);
            if (garage) dug = 1 - Mathf.Clamp01(dug);
            if (other)
            {
                dial.Glide.Snap(robot.Progress);
                depth.Bar.Snap(dug);
            }
            else
            {
                dial.Glide.Set(robot.Progress);
                depth.Bar.Set(dug);
            }
            dial.Fill = robot.Status == RobotStatus.Working ? CasingKit.Readout : RobotText.StateTone(robot.Status);
            if (percent != percentSeen)
            {
                percentSeen = percent;
                dial.Readout.Set(Localization.Format("unit.count", percent), "%", Localization.Text("fleet.progress"));
            }
            if (metres != depthSeen || chosen != chosenSeen)
            {
                depthSeen = metres;
                chosenSeen = chosen;
                string value = chosen == RobotSpec.Unlimited ? Localization.Format("unit.m", metres) : Localization.Format("works.depth", metres, chosen);
                if (garage && chosen == RobotSpec.Unlimited) value += " · " + RobotText.ShortDepth(chosen);
                depth.Set(value);
            }
            if (garage) UiFaces.Layers(stock, robot.Hopper);
            else FaceParts.Mix(loadMix, robot.Hopper);
            const long unit = HarvestInventory.CubicMetre;
            long held = robot.Hopper.Amount / unit, room = robot.Hopper.Capacity / unit;
            if (held != loadSeen || room != roomSeen)
            {
                loadSeen = held;
                roomSeen = room;
                load.Set(Localization.Format("device.fill", held, room));
            }

            area.Refresh();
            bool sizes = spec.Sides.Count > 1;
            if (area.Button.interactable != sizes) area.Button.interactable = sizes;
            if (!garage) reach.Write(RobotText.ShortDepth(chosen));
            FaceParts.Show(filter, spec.Filter);
            if (spec.Filter)
            {
                if (other || renamed) FaceParts.Name(filter, Localization.Text("depot.nextFilter"));
                FillFilter(robot.Filter);
            }
            bool leaves = robot.State != RobotState.Finished;
            if (recall.Button.interactable != leaves) recall.Button.interactable = leaves;
        }

        /// <summary>"alles", the one material with its picture, or how many there are.</summary>
        private void FillFilter(int mask)
        {
            var materials = mining.Elevator.Freight.Program.Materials;
            var only = MaterialId.None;
            int named = 0;
            for (int i = 0; mask != MaterialFilter.All && i < materials.Count; i++)
            {
                if ((mask & MaterialFilter.Bit(materials[i].Id)) == 0) continue;
                if (named++ == 0) only = materials[i].Id;
            }
            filter.Write(named == 0 ? Localization.Text("works.filter.all") : named == 1 ? only.Name() : Localization.Format("works.filter.some", named));
            var symbol = garage ? filterPicture : filter.Symbol;
            symbol.sprite = named == 1 ? GameIcons.Material(only) : IconKit.Get(Icon.Gem);
        }
    }

    /// <summary>Small helpers the faces of the "Gehäuse" look share.</summary>
    internal static class FaceParts
    {
        public static void Show(Component part, bool on)
        {
            if (part.gameObject.activeSelf != on) part.gameObject.SetActive(on);
        }

        /// <summary>Empty rectangle that groups parts; positions are layout pixels from the top left of the parent.</summary>
        public static RectTransform Area(RectTransform parent, string name, float x, float y, float w, float h)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(w, h);
            return rect;
        }

        /// <summary>
        /// Writes the caption of a setting row and moves its seam and its value behind it. A face is built while it is
        /// hidden, where a text cannot be measured, and the language can change: so faces call this when they fill.
        /// </summary>
        public static void Name(CasingDropdown row, string caption) => row.SetCaption(caption);

        /// <summary>What lies in a store as one bar in the colours of its materials.</summary>
        public static void Mix(UiShape bar, HarvestInventory content)
        {
            int part = 0;
            for (int m = 1; content != null && content.Capacity > 0 && m < HarvestInventory.MaterialSlots && part < UiShape.MaxParts; m++)
            {
                long amount = content.AmountOf((MaterialId)m);
                if (amount > 0) bar.SetPart(part++, (float)((double)amount / content.Capacity), IconKit.MaterialColor((MaterialId)m));
            }
            bar.TrimParts(part);
        }
    }
}
