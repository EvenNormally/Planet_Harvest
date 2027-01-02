using System.Collections.Generic;
using PlanetHarvest.Audio;
using PlanetHarvest.Buildings;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Face of a store (part of the building window, ENTSCHEIDUNGEN.md #297, #594 ff.): one glass and below it a switch with
    /// three positions, so every page is one click away. "Stock" is what it opens on: the store as a large vessel with its
    /// content as material layers, the amount as a digital value and a tile per material. "Materials" is a list with a line
    /// per material (check box = allowed, stock bar with a mark for minimum and maximum, both set with − and +; a silo
    /// chooses its one material there). "Ports" is a list with a lane per outlet and arriving chain (lamp, mode, rank,
    /// limit per minute, fill level). Every change goes through <see cref="EarthMining.ConfigureStorage(int, int[])"/>
    /// (a guest asks the host).
    /// </summary>
    public sealed class StoragePart : DevicePart
    {
        public const string PartName = "Lagerregeln";
        public const string PagePrefix = "Lagerseite:", MaterialPrefix = "LagerMaterial:", MinPrefix = "LagerMindest:", MaxPrefix = "LagerHöchst:",
            OutletPrefix = "LagerAusgang:", InletPrefix = "LagerEingang:";
        public const string VesselName = "Lagerbehälter", ChooseButton = "LagerWahl";
        /// <summary>Pages by the number in the name of their button; the switch shows them in the order of <see cref="Order"/>.</summary>
        public const int MaterialPage = 0, PortPage = 1, StockPage = 2;
        private static readonly int[] Order = { StockPage, MaterialPage, PortPage };
        private static readonly string[] PageKeys = { "storage.head.stock", "storage.page.materials", "storage.page.ports" };
        private static readonly string[] ModeKeys = { "storage.mode.0", "storage.mode.1", "storage.mode.2" };
        private const int Rows = HarvestInventory.MaterialSlots - 1, Ports = StorageRules.MaxPorts;

        // The glass, the switch below it.
        private const float Width = 520, GlassHeight = 360, Height = GlassHeight + CasingKit.Gap + CasingKit.Row;
        private const float Edge = 16, VesselWidth = 216, SideX = 250;
        // Inspection windows in the three painted bodies, relative to the stock key.
        private const float BodyHeight = 294, CaptionY = 298;
        private static readonly Rect BufferWindow = new Rect(38, 79, 140, 171);
        private static readonly Rect SiloWindow = new Rect(50, 74, 97, 183);
        private static readonly Rect WarehouseWindow = new Rect(33, 59, 150, 195);
        private const float Socket = 36, Ring = 30, SocketValueX = 44, ArrowSize = 14;
        // Both lists: headings above, the explanation below. The rows start ListX + 4 from the edge of the glass.
        private const float ListX = 8, ListY = 28, ListHeight = 286, HintY = ListY + ListHeight + 5, HintHeight = 34;
        private const float ListWidth = Width - ListX * 2, RowWidth = ListWidth - CasingControls.ScrollInset, HeadX = ListX + 4;
        // Columns of a material line.
        private const float RowStep = 46, NameX = 78, NameWidth = 126, MinX = 214, MaxX = 350, StepperWidth = 130, StepperHeight = 34;
        // A port lane: name and state, below them its settings in columns.
        private const float SectionHeight = 24, LaneStep = 70, ControlY = 28, ControlHeight = 36;
        private const float ModeX = 10, ModeWidth = 140, RankX = 154, RankWidth = 84, RateX = 242, RateWidth = 118, FillX = 364, FillWidth = 114;

        private sealed class MaterialRow
        {
            public RectTransform Box;
            public MaterialId Material;
            public Button Allowed;
            public Image Symbol, Frame, Tick;
            public TextMeshProUGUI Name, Stock, Closed;
            public Glide Bar;
            public CasingStepper Min, Max;
            public Written StockSeen, MinSeen, MaxSeen;
        }

        private sealed class PortRow
        {
            public RectTransform Box;
            public int Line;
            public Image Lamp, Shutter;
            public TextMeshProUGUI Title, State, OnLabel;
            public string Named;
            public CasingDropdown Mode, Rank, Fill;
            public CasingToggle On;
            public CasingStepper Rate;
            public CasingFlow Flow;
            public Written TitleSeen, StateSeen, ModeSeen, RankSeen, RateSeen, FillSeen;
        }

        /// <summary>What the state of a lane says.</summary>
        private const int StateNoChain = 0, StateClosed = 1, StateMeasured = 2;

        private readonly MaterialRow[] materials = new MaterialRow[Rows];
        private readonly PortRow[] outlets = new PortRow[Ports], inlets = new PortRow[Ports];
        private readonly List<int> arriving = new List<int>(Ports);
        private RectTransform glass, stockPage, materialPage, portPage;
        private ScrollRect materialList, portList;
        private CasingSwitch pages;
        private TextMeshProUGUI hint, headMaterial, headStock, headMin, headMax, headOut, headIn, noInlet;
        private readonly TextMeshProUGUI[] captions = new TextMeshProUGUI[4];
        private Written scaleSeen, outSeen, inSeen;
        private Vessel vessel;
        private StockView stock;
        private CasingKey choose;
        private Sprite buffer, siloBody, warehouse, socket, tube;
        private Image body;
        private Button stockKey;
        private TextMeshProUGUI bodyCaption;
        private bool toTop;
        private int page = StockPage, shownStore;

        /// <summary>Page shown now, and the number of material layers in the vessel (tests).</summary>
        public int ShownPage => page;
        public int Layers { get; private set; }

        protected override string ObjectName => PartName;
        public override Vector2 Size => new Vector2(Width, Height);
        public override bool Glazed => false;
        public override GameObject First => stockKey && page == StockPage ? stockKey.gameObject
            : choose != null && choose.Object.activeInHierarchy ? choose.Object : pages.Buttons[PlaceOf(page)].gameObject;

        private static int PlaceOf(int which) => System.Array.IndexOf(Order, which);

        // ------------------------------------------------------------------ building the part

        protected override void Build(float w, float h)
        {
            glass = CasingKit.Pane(root, "Glas", 0, 0, w, GlassHeight, false).rectTransform;
            stockPage = Holder(glass, "Bestand", 0, 0, w, GlassHeight);
            materialPage = Holder(glass, "Materialien", 0, 0, w, GlassHeight);
            portPage = Holder(glass, "Anschlüsse", 0, 0, w, GlassHeight);
            hint = CasingKit.Text(glass, "Hinweis", ListX + 4, HintY, ListWidth - 8, HintHeight, 12, CasingKit.Dim, TextRole.Body);
            BuildStock(w);
            BuildMaterials();
            BuildPorts();

            pages = CasingControls.Switch(root, "Lagerseiten", 0, GlassHeight + CasingKit.Gap, w, CasingKit.Row, Order.Length, place => Page(Order[place]));
            for (int i = 0; i < Order.Length; i++) pages.Buttons[i].name = PagePrefix + Order[i];
            root.gameObject.AddComponent<FaceWatch>().Hidden = Hidden;
        }

        private static RectTransform Holder(RectTransform parent, string name, float x, float y, float w, float h)
        {
            var holder = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            holder.SetParent(parent, false);
            holder.anchorMin = holder.anchorMax = holder.pivot = Vector2.up;
            holder.anchoredPosition = new Vector2(x, -y);
            holder.sizeDelta = new Vector2(w, h);
            return holder;
        }

        private static TextMeshProUGUI Head(RectTransform parent, string name, float x, float y, float w, TextAlignmentOptions alignment) =>
            CasingKit.Text(parent, name, x, y, w, 18, 12, CasingKit.Dim, TextRole.Caption, true, alignment);

        /// <summary>The store itself: the vessel on the left, beside it the amount and what it is made of.</summary>
        private void BuildStock(float w)
        {
            const float height = GlassHeight - Edge * 2;
            stock = new StockView(stockPage, SideX, Edge, w - SideX - Edge, height, 40);
            buffer = DeviceArtLibrary.Get("Lager/BufferCabinet");
            siloBody = DeviceArtLibrary.Get("Lager/SiloCabinet");
            warehouse = DeviceArtLibrary.Get("Lager/WarehouseCabinet");
            socket = DeviceArtLibrary.Get("Sortierer/Outlet");
            tube = DeviceArtLibrary.Get("Zusammenfuehrer/FeedTube");
            if (!buffer || !siloBody || !warehouse || !socket || !tube)
            {
                vessel = UiFaces.Container(stockPage, VesselName, Edge, Edge, VesselWidth, height);
                choose = CasingControls.Key(stockPage, ChooseButton, SideX, GlassHeight - Edge - CasingKit.KeyHeight, w - SideX - Edge, CasingKit.KeyHeight,
                    () => Page(MaterialPage), KeyLook.Plain, ButtonVoice.Tab);
                return;
            }

            var hit = CasingKit.Box(stockPage, Edge, Edge, VesselWidth, height, Color.clear);
            hit.name = ChooseButton;
            body = CasingKit.Picture(hit.rectTransform, "Behälter", buffer, 0, 0, VesselWidth, BodyHeight, Color.white);
            vessel = UiFaces.Container(hit.rectTransform, VesselName, BufferWindow.x, BufferWindow.y, BufferWindow.width, BufferWindow.height);
            vessel.Wall = 0;
            vessel.Chamfer = 10;
            bodyCaption = CasingKit.Text(hit.rectTransform, "Beschriftung", 0, CaptionY, VesselWidth, height - CaptionY, 15,
                CasingKit.Readout, TextRole.Value, true, TextAlignmentOptions.Center);
            stockKey = CasingControls.DiagramKey(body, FocusMaterial, voice: ButtonVoice.Tab, hit: hit);
        }

        // Open the existing page on the silo's material or the first stored resource. An empty store starts at the top.
        private void FocusMaterial()
        {
            var store = Store;
            if (store == null) return;
            var only = StorageRules.Only(Config);
            Page(MaterialPage);
            var events = EventSystem.current;
            if (!events) return;
            var first = materials[0];
            for (int i = 0; i < materials.Length; i++)
            {
                var row = materials[i];
                if (row.Material == MaterialId.None) break;
                if (only != MaterialId.None ? row.Material != only : store.Content.AmountOf(row.Material) == 0) continue;
                first = row;
                break;
            }
            if (first.Material != MaterialId.None) events.SetSelectedGameObject(first.Allowed.gameObject);
        }

        private void BuildMaterials()
        {
            headMaterial = Head(materialPage, "KopfMaterial", HeadX + 8, 7, 62, TextAlignmentOptions.MidlineLeft);
            headStock = Head(materialPage, "KopfBestand", HeadX + NameX, 7, NameWidth + 10, TextAlignmentOptions.MidlineLeft);
            headMin = Head(materialPage, "KopfMindest", HeadX + MinX + 12, 7, StepperWidth - 14, TextAlignmentOptions.MidlineLeft);
            headMax = Head(materialPage, "KopfHöchst", HeadX + MaxX + 12, 7, StepperWidth - 14, TextAlignmentOptions.MidlineLeft);
            // The same marks as on the stock bars, so the heading is their legend.
            CasingKit.Box(materialPage, HeadX + MinX + 4, 10, 3, 12, UiKit.Selection).name = "MarkeMindest";
            CasingKit.Box(materialPage, HeadX + MaxX + 4, 10, 3, 12, UiKit.Paper).name = "MarkeHöchst";
            materialList = CasingControls.Scroll(materialPage, "Materialliste", ListX, ListY, ListWidth, ListHeight);
            for (int i = 0; i < Rows; i++) materials[i] = MakeMaterial(i);
        }

        /// <summary>One material: check box, picture and name (one click area), its stock with a bar, minimum and maximum.</summary>
        private MaterialRow MakeMaterial(int index)
        {
            var row = new MaterialRow { Box = Holder(materialList.content, "Zeile", 0, index * RowStep, RowWidth, RowStep) };
            if (index > 0) CasingKit.Hair(row.Box, 6, 0, RowWidth - 12, 1);
            row.Allowed = CasingControls.ListRow(row.Box, MaterialPrefix + index, 2, 3, MinX - 8, RowStep - 5, () => Toggle(index), ButtonVoice.None);
            var area = (RectTransform)row.Allowed.transform;
            (row.Frame, row.Tick) = CasingControls.Check(area, "Erlaubt", 8, 9);
            row.Symbol = CasingKit.Picture(area, "Symbol", null, 38, 5, 32, 32, Color.white);
            row.Name = CasingKit.Text(area, "Name", NameX - 2, 1, NameWidth, 19, 14, CasingKit.Cream, TextRole.Value, true);
            row.Stock = CasingKit.Text(area, "Bestand", NameX - 2, 20, NameWidth, 14, 12, CasingKit.Cream, TextRole.Caption);
            row.Bar = Bar(area, "Bestandsbalken", NameX - 2, 34, NameWidth - 4, 5, UiKit.Orange);
            const float y = (RowStep - StepperHeight) * .5f;
            row.Min = CasingControls.Stepper(row.Box, MinPrefix + index, MinX, y, StepperWidth, StepperHeight, () => Stock(index, -1, true), () => Stock(index, 1, true));
            row.Max = CasingControls.Stepper(row.Box, MaxPrefix + index, MaxX, y, StepperWidth, StepperHeight, () => Stock(index, -1, false), () => Stock(index, 1, false));
            row.Closed = CasingKit.Text(row.Box, "Gesperrt", MinX, 0, MaxX + StepperWidth - MinX, RowStep, 13, CasingKit.Dim, TextRole.Caption, false,
                TextAlignmentOptions.Center);
            RowInView.Follow(materialList, row.Box);
            return row;
        }

        private void BuildPorts()
        {
            captions[0] = Head(portPage, "KopfArt", HeadX + ModeX, 7, ModeWidth, TextAlignmentOptions.Center);
            captions[1] = Head(portPage, "KopfRang", HeadX + RankX, 7, RankWidth, TextAlignmentOptions.Center);
            captions[2] = Head(portPage, "KopfGrenze", HeadX + RateX, 7, RateWidth, TextAlignmentOptions.Center);
            captions[3] = Head(portPage, "KopfFüllung", HeadX + FillX, 7, FillWidth, TextAlignmentOptions.Center);
            portList = CasingControls.Scroll(portPage, "Anschlussliste", ListX, ListY, ListWidth, ListHeight);
            var content = portList.content;
            headOut = Section(content, "KopfAusgänge");
            headIn = Section(content, "KopfEingänge");
            noInlet = CasingKit.Text(content, "KeinEingang", 10, 0, RowWidth - 20, 22, 13, CasingKit.LampWarn, TextRole.Caption);
            for (int i = 0; i < Ports; i++)
            {
                outlets[i] = MakePort(OutletPrefix + i, SectionHeight + i * LaneStep, i, true);
                inlets[i] = MakePort(InletPrefix + i, 0, i, false);
            }
        }

        private static TextMeshProUGUI Section(RectTransform content, string name) =>
            CasingKit.Text(content, name, 10, 0, RowWidth - 20, SectionHeight, 14, CasingKit.Readout, TextRole.Value, true);

        /// <summary>One port: its lamp, name and state, below them its settings. An outlet has a mode and a fill level, an inlet is open or closed.</summary>
        private PortRow MakePort(string name, float y, int index, bool outlet)
        {
            var row = new PortRow { Box = Holder(portList.content, name, 0, y, RowWidth, LaneStep) };
            if (outlet) CasingKit.Box(row.Box, 0, 5, 4, LaneStep - 10, BuildingModels.OutletColor(index)).name = "Farbe";
            row.Lamp = CasingKit.Lamp(row.Box, "Lampe", 12, 7, 14);
            CasingKit.Picture(row.Box, "Richtung", IconKit.Get(outlet ? Icon.ActUnload : Icon.ActLoad), 33, 6, 16, 16, CasingKit.Dim);
            row.Title = CasingKit.Text(row.Box, "Name", 56, 4, 244, 20, 15, CasingKit.Cream, TextRole.Value, true);
            row.State = CasingKit.Text(row.Box, "Zustand", 304, 4, RowWidth - 312, 20, 13, CasingKit.Dim, TextRole.Caption, false, TextAlignmentOptions.MidlineRight);
            if (body) BuildValve(row, name + ":Art", index, outlet);
            if (outlet)
            {
                if (!body) row.Mode = Choice(row.Box, name + ":Art", ModeX, ModeWidth);
                row.Mode.Bind(() => ModeKeys.Length, m => Localization.Text(ModeKeys[m]), () => (int)StorageRules.Mode(Known, index), m => SetMode(index, (OutletMode)m));
                row.Fill = Choice(row.Box, name + ":Füllstand", FillX, FillWidth);
                row.Fill.Bind(() => StorageRules.FillSteps.Length, s => Localization.Format("unit.percent", StorageRules.FillSteps[s]),
                    () => FillStep(StorageRules.OutletFill(Known, index)), s => SetFill(index, StorageRules.FillSteps[s]));
            }
            else
            {
                if (body) FlowFace.Tube(row.Box, tube, FillX + FillWidth * .5f, ControlY + ControlHeight * .5f, FillWidth - 12);
                else
                {
                    row.On = CasingControls.Toggle(row.Box, name + ":Art", ModeX + 6, ControlY + 6, () => SwitchInlet(index));
                    row.OnLabel = CasingKit.Text(row.Box, "An", ModeX + 62, ControlY, ModeWidth - 62, ControlHeight, 15, CasingKit.Cream, TextRole.Value, true);
                    Line(row.Box, "Rohr", CasingKit.Track, false, 8);
                }
                row.Flow = Line(row.Box, "Fluss", CasingKit.Readout, true, 3);
            }
            row.Rank = Choice(row.Box, name + ":Vorrang", RankX, RankWidth);
            row.Rank.Bind(() => StorageRules.LowestPriority, p => Localization.Format("rules.number", p + 1),
                () => (outlet ? StorageRules.OutletPriority(Known, index) : StorageRules.InletPriority(Known, inlets[index]?.Line ?? 0)) - 1,
                p => SetPriority(index, outlet, p + 1));
            row.Rate = CasingControls.Stepper(row.Box, name + ":Rate", RateX, ControlY, RateWidth, ControlHeight, () => StepRate(index, outlet, -1), () => StepRate(index, outlet, 1));
            CasingKit.Hair(row.Box, 6, LaneStep - 1, RowWidth - 12, 1);
            RowInView.Follow(portList, row.Box);
            return row;
        }

        private void BuildValve(PortRow row, string name, int index, bool outlet)
        {
            var hit = CasingKit.Box(row.Box, ModeX, ControlY, ModeWidth, ControlHeight, Color.clear);
            hit.name = name;
            var area = hit.rectTransform;
            var valve = CasingKit.Picture(area, "Anschluss", socket, 0, 0, Socket, Socket, Color.white);
            var focus = CasingKit.Picture(area, "Fokus", UiKit.Ring, 2, 4, Ring, Ring, CasingKit.Readout);
            row.Shutter = CasingKit.Picture(area, "Ventil", null, 10, 12, 14, 14, CasingKit.Cream);
            var label = CasingKit.Text(area, "Wert", SocketValueX, 0, ModeWidth - SocketValueX - ArrowSize - 8,
                ControlHeight, 15, CasingKit.Cream, TextRole.Value, true);
            if (outlet)
            {
                CasingKit.Picture(area, "Pfeil", CasingArt.Glyph(CasingGlyph.ChevronDown),
                    ModeWidth - ArrowSize - 4, (ControlHeight - ArrowSize) * .5f, ArrowSize, ArrowSize, CasingKit.Cream);
                row.Mode = CasingControls.DiagramDropdown(hit, valve, focus, row.Title, label);
            }
            else
            {
                row.OnLabel = label;
                CasingControls.DiagramKey(valve, () => SwitchInlet(index), focus, hit: hit);
            }
        }

        private static void SetValve(PortRow row, bool on)
        {
            row.Shutter.sprite = CasingArt.Glyph(on ? CasingGlyph.Check : CasingGlyph.Cross);
            row.Shutter.color = on ? CasingKit.Readout : CasingKit.Cream;
        }

        private static CasingDropdown Choice(RectTransform box, string name, float x, float w) =>
            CasingControls.Dropdown(box, name, x, ControlY, w, ControlHeight, null);

        /// <summary>Straight pipe in the last column of an inlet.</summary>
        private static CasingFlow Line(RectTransform box, string name, Color32 colour, bool dashed, float thickness)
        {
            var line = CasingGauges.Path(box, name, FillX + 6, ControlY + 8, FillWidth - 12, ControlHeight - 16, colour, dashed, thickness);
            line.Shape.SetPoint(0, 0, .5f);
            line.Shape.SetPoint(1, 1, .5f);
            return line;
        }

        // ------------------------------------------------------------------ pieces shared by the rule parts

        /// <summary>Lying tank column: fills from the left and carries the marks of <see cref="UiShape.SetMark"/>.</summary>
        internal static Glide Bar(RectTransform parent, string name, float x, float y, float w, float h, Color32 colour)
        {
            var bar = UiGauges.Column(parent, name, x + w, y, h, w, colour);
            bar.transform.localRotation = Quaternion.Euler(0, 0, -90);
            return bar;
        }

        /// <summary>Writes a name a player may have chosen (up to 24 letters); one that is too long for its place ends in a full stop.</summary>
        internal static void WriteName(TextMeshProUGUI label, string name)
        {
            float room = label.rectTransform.sizeDelta.x - 2;
            string shown = name;
            for (int length = name.Length - 1; length > 1 && Smallest(label, shown) > room; length--) shown = name.Substring(0, length).TrimEnd() + ".";
            label.text = shown;
        }

        private static float Smallest(TextMeshProUGUI label, string text) =>
            label.GetPreferredValues(text, 9999, 0).x * label.fontSizeMin / label.fontSizeMax;

        /// <summary>Material runs through a chain: measured by the host, seen by a guest at the packets on the way.</summary>
        internal static bool Moving(EarthMining mining, BeamLine line, float rate) => mining.Crew.IsGuest ? line != null && line.Chain.LumpCount > 0 : rate > 0;

        /// <summary>First chain that starts at an outlet of a building (null = none).</summary>
        internal static BeamLine ChainFrom(EarthMining mining, int building, int outlet)
        {
            if (!mining.Beams) return null;
            var link = new BeamLinkRef(BeamDevice.Building, building, outlet);
            var lines = mining.Beams.Lines;
            for (int i = 0; i < lines.Count; i++) if (lines[i].Feeds(link)) return lines[i];
            return null;
        }

        /// <summary>Lamp of a lane: grey = off, ochre = nothing can move here, green = runs, cyan = ready.</summary>
        internal static void Signal(Image lamp, bool on, bool warning, bool moving) =>
            UiGauges.SetLamp(lamp, !on ? UiKit.Steel : warning ? UiKit.Selection : moving ? UiKit.Mint : UiKit.Cyan, false);

        internal static void Dashes(FlowDashes flow, bool on, bool moving)
        {
            flow.Rate = moving ? 1 : 0;
            flow.Shape.color = on && moving ? UiKit.Cyan : UiKit.Steel;
        }

        private static void PlaceAt(RectTransform rect, float y)
        {
            if (rect.anchoredPosition.y != -y) rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, -y);
        }

        private static void Write(TextMeshProUGUI label, string text)
        {
            if (label.text != text) label.text = text;
        }

        // ------------------------------------------------------------------ changes

        private Building Store => mining.Buildings.Ledger.Find(target.Id);
        /// <summary>The rules the next change starts from.</summary>
        private int[] Config => mining.ShownConfig(target.Id);
        /// <summary>The same for the lists, which ask already while the face is built and has no store yet (null = the standard rules).</summary>
        private int[] Known => target.Id > 0 ? Config : null;

        private void Page(int which)
        {
            if (page != which) toTop = true;
            page = which;
            window.Redraw();
        }

        /// <summary>The window closed or shows another device: the next time it opens on the stock. The guide only covers the page.</summary>
        private void Hidden()
        {
            if (!window.HelpShown || mining.Menu != FieldMenu.Building) page = StockPage;
        }

        private void Apply(int[] config)
        {
            mining.ConfigureStorage(target.Id, config);
            window.Redraw();
        }

        private void Toggle(int index)
        {
            var store = Store;
            var material = materials[index].Material;
            if (store == null || material == MaterialId.None) return;
            bool silo = store.Kind == BuildingKind.Silo, on = silo ? StorageRules.Only(Config) != material : !StorageRules.Allowed(Config, material);
            UiSound.Toggle(on);
            Apply(silo ? StorageRules.WithOnly(Config, on ? material : MaterialId.None) : StorageRules.WithAllowed(Config, material, on));
        }

        private void Stock(int index, int direction, bool min)
        {
            var store = Store;
            var material = materials[index].Material;
            if (store == null || material == MaterialId.None) return;
            int capacity = (int)(store.Content.Capacity / HarvestInventory.CubicMetre);
            int value = StorageRules.StepOf(StorageRules.StockSteps, min ? StorageRules.Min(Config, material) : StorageRules.Max(Config, material), direction);
            value = Mathf.Min(value, capacity);
            Apply(min ? StorageRules.WithMin(Config, material, value) : StorageRules.WithMax(Config, material, value));
        }

        private void Outlet(int outlet, OutletMode mode, int priority, int rate, int fill) =>
            Apply(StorageRules.WithOutlet(Config, outlet, mode, priority, rate, fill));

        private void Inlet(int index, bool on, int priority, int rate)
        {
            if (inlets[index].Line > 0) Apply(StorageRules.WithInlet(Config, inlets[index].Line, on, priority, rate, arriving));
        }

        private void SetMode(int index, OutletMode mode)
        {
            var c = Config;
            if (StorageRules.Mode(c, index) == mode) return;
            Outlet(index, mode, StorageRules.OutletPriority(c, index), StorageRules.OutletRate(c, index), StorageRules.OutletFill(c, index));
        }

        private void SwitchInlet(int index)
        {
            var c = Config;
            int line = inlets[index].Line;
            Inlet(index, !StorageRules.InletOn(c, line), StorageRules.InletPriority(c, line), StorageRules.InletRate(c, line));
        }

        private void SetPriority(int index, bool outlet, int priority)
        {
            var c = Config;
            int line = inlets[index].Line;
            if (priority == (outlet ? StorageRules.OutletPriority(c, index) : StorageRules.InletPriority(c, line))) return;
            if (outlet) Outlet(index, StorageRules.Mode(c, index), priority, StorageRules.OutletRate(c, index), StorageRules.OutletFill(c, index));
            else Inlet(index, StorageRules.InletOn(c, line), priority, StorageRules.InletRate(c, line));
        }

        private void StepRate(int index, bool outlet, int direction)
        {
            var c = Config;
            int line = inlets[index].Line;
            int now = outlet ? StorageRules.OutletRate(c, index) : StorageRules.InletRate(c, line);
            int next = StorageRules.StepOf(StorageRules.RateSteps, now, direction);
            if (outlet) Outlet(index, StorageRules.Mode(c, index), StorageRules.OutletPriority(c, index), next, StorageRules.OutletFill(c, index));
            else Inlet(index, StorageRules.InletOn(c, line), StorageRules.InletPriority(c, line), next);
        }

        private void SetFill(int index, int fill)
        {
            var c = Config;
            if (StorageRules.OutletFill(c, index) == fill) return;
            Outlet(index, StorageRules.Mode(c, index), StorageRules.OutletPriority(c, index), StorageRules.OutletRate(c, index), fill);
        }

        private static int FillStep(int fill) => System.Array.IndexOf(StorageRules.FillSteps, fill);

        // ------------------------------------------------------------------ texts

        protected override void Fill()
        {
            var store = Store;
            if (store == null) return;
            if (shownStore != store.Id)
            {
                shownStore = store.Id;
                page = StockPage;
            }
            for (int i = 0; i < Order.Length; i++) pages.SetText(i, Localization.Text(PageKeys[i]));
            pages.Set(PlaceOf(page));
            Show(stockPage, page == StockPage);
            Show(materialPage, page == MaterialPage);
            Show(portPage, page == PortPage);
            // The stock is a picture that needs no explanation.
            Show(hint.rectTransform, page != StockPage);
            // The hint belongs to the page it explains (the pages lie on one another).
            var owner = page == PortPage ? portPage : materialPage;
            if (page != StockPage && hint.transform.parent != owner) hint.transform.SetParent(owner, false);
            if (page != StockPage)
                Write(hint, Localization.Text(page == PortPage ? "rules.hint.ports" : store.Kind == BuildingKind.Silo ? "storage.hint.silo" : "rules.hint.materials"));
            if (page == PortPage) FillPorts(store);
            else if (page == MaterialPage) FillMaterials(store);
            else FillStock(store);
            toTop = false;
        }

        private void FillStock(Building store)
        {
            var content = store.Content;
            bool silo = store.Kind == BuildingKind.Silo;
            var only = silo ? StorageRules.Only(Config) : MaterialId.None;
            Layers = UiFaces.Layers(vessel, content);
            stock.Fill(content, only);
            stock.Amount.Colour = content.Free <= 0 ? CasingKit.LampWarn : CasingKit.Readout;

            // Minimum and maximum belong to one material; on a stack of several nobody could tell whose line it is.
            var marked = silo ? only : stock.Sole;
            float whole = Mathf.Max(1, content.Capacity / (float)HarvestInventory.CubicMetre);
            int min = marked != MaterialId.None ? StorageRules.Min(Config, marked) : 0, max = marked != MaterialId.None ? StorageRules.Max(Config, marked) : 0;
            vessel.SetMark(0, min > 0 ? Mathf.Min(1, min / whole) : -1);
            vessel.SetMark(1, max > 0 ? Mathf.Min(1, max / whole) : -1);

            bool unset = silo && only == MaterialId.None;
            if (!body)
            {
                choose.Show(unset);
                if (unset) choose.SetText(Localization.Text("storage.head.choose"));
                return;
            }
            var image = silo ? siloBody : store.Kind == BuildingKind.GreatStore ? warehouse : buffer;
            if (body.sprite != image)
            {
                body.sprite = image;
                var pane = silo ? SiloWindow : store.Kind == BuildingKind.GreatStore ? WarehouseWindow : BufferWindow;
                vessel.rectTransform.anchoredPosition = new Vector2(pane.x, -pane.y);
                vessel.rectTransform.sizeDelta = pane.size;
            }
            Write(bodyCaption, Localization.Text(unset ? "storage.head.choose" : "storage.editLimits"));
        }

        private static bool Listed(MaterialId material) => HarvestInventory.IsResource(material) && material != MaterialId.Water;

        /// <summary>
        /// Right end of all stock bars (m³): the first round amount that holds every stock and every rule, never more than the
        /// store. On the scale of the whole store a big one would show nothing but empty bars.
        /// </summary>
        private static int Scale(Building store, int[] rules)
        {
            const int smallest = 100;
            long largest = smallest;
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
            {
                var material = (MaterialId)m;
                if (!Listed(material)) continue;
                largest = System.Math.Max(largest, store.Content.AmountOf(material) / HarvestInventory.CubicMetre);
                largest = System.Math.Max(largest, Mathf.Max(StorageRules.Min(rules, material), StorageRules.Max(rules, material)));
            }
            long capacity = System.Math.Max(1, store.Content.Capacity / HarvestInventory.CubicMetre);
            var steps = StorageRules.StockSteps;
            for (int i = 0; i < steps.Length; i++) if (steps[i] >= largest) return (int)System.Math.Min(steps[i], capacity);
            return (int)capacity;
        }

        private void FillMaterials(Building store)
        {
            bool silo = store.Kind == BuildingKind.Silo;
            var config = Config;
            int scale = Scale(store, config), capacity = (int)(store.Content.Capacity / HarvestInventory.CubicMetre);
            Write(headMaterial, Localization.Text(silo ? "rules.head.choose" : "storage.head.allowed"));
            if (scaleSeen.Changed(scale)) headStock.text = Localization.Format("rules.head.stock", scale);
            Write(headMin, Localization.Text("rules.head.min"));
            Write(headMax, Localization.Text("rules.head.max"));
            var program = mining.Elevator.Freight.Program.Materials;
            int used = 0;
            for (int i = 0; i < program.Count && used < Rows; i++)
            {
                var material = program[i].Id;
                if (!Listed(material)) continue;
                var row = materials[used++];
                row.Material = material;
                Show(row.Box, true);
                bool on = silo ? StorageRules.Only(config) == material : StorageRules.Allowed(config, material);
                var picture = GameIcons.Material(material);
                if (row.Symbol.sprite != picture) row.Symbol.sprite = picture;
                Dim(row.Symbol, !on);
                Write(row.Name, material.Name());
                row.Name.color = on ? CasingKit.Cream : CasingKit.Dim;
                CasingControls.SetCheck(row.Frame, row.Tick, on);

                long amount = store.Content.AmountOf(material);
                int min = StorageRules.Min(config, material), max = StorageRules.Max(config, material);
                if (row.StockSeen.Changed(amount / HarvestInventory.CubicMetre)) row.Stock.text = Localization.Format("storage.volume", amount / HarvestInventory.CubicMetre);
                // At the maximum nothing more comes in: the number says so in the colour of a warning.
                row.Stock.color = on && max > 0 && amount >= max * HarvestInventory.CubicMetre ? CasingKit.LampWarn : on || amount > 0 ? CasingKit.Cream : CasingKit.Dim;
                row.Bar.Shape.color = IconKit.MaterialColor(material);
                row.Bar.Set((float)(amount / (double)HarvestInventory.CubicMetre / scale));
                row.Bar.Shape.SetMark(0, on && min > 0 ? Mathf.Min(1, min / (float)scale) : -1);
                row.Bar.Shape.SetMark(1, on && max > 0 ? Mathf.Min(1, max / (float)scale) : -1);

                Show(row.Min.Rect, on);
                Show(row.Max.Rect, on);
                if (row.MinSeen.Changed(min)) row.Min.Write(StockText(min));
                if (row.MaxSeen.Changed(max)) row.Max.Write(StockText(max));
                row.Min.Allow(min > 0, min < capacity);
                row.Max.Allow(max > 0, max < capacity);
                Show(row.Closed.rectTransform, !on && !silo);
                Write(row.Closed, Localization.Text("rules.takesNone"));
            }
            for (int i = used; i < Rows; i++)
            {
                materials[i].Material = MaterialId.None;
                Show(materials[i].Box, false);
            }
            CasingControls.SetScrollHeight(materialList, used * RowStep, toTop);
        }

        private static string StockText(int value) => value == 0 ? Localization.Text("storage.none") : Localization.Format("rules.number", value);

        internal static void Dim(Image picture, bool dim)
        {
            var colour = Color.white;
            colour.a = dim ? .45f : 1;
            if (picture.color != colour) picture.color = colour;
        }

        private void FillPorts(Building store)
        {
            int count = StorageRules.Outputs(store.Kind, store.Level), inputs = StorageRules.Inputs(store.Kind, store.Level), linked = 0;
            var config = Config;
            for (int o = 0; o < Ports; o++)
            {
                var row = outlets[o];
                Show(row.Box, o < count);
                if (o >= count) continue;
                var chain = ChainFrom(mining, store.Id, o);
                if (chain != null) linked++;
                var mode = StorageRules.Mode(config, o);
                bool on = mode != OutletMode.Off;
                float rate = store.Outflow.Rate(o + 1, Time.time);
                if (row.TitleSeen.Changed(o)) row.Title.text = Localization.Format("sorter.outlet", (char)('A' + o));
                WriteState(row, chain != null ? StateMeasured : StateNoChain, rate);
                row.State.color = chain == null && on ? CasingKit.LampWarn : CasingKit.Dim;
                Light(row.Lamp, on, chain == null, Moving(mining, chain, rate));
                if (row.ModeSeen.Changed((int)mode))
                {
                    row.Mode.Refresh();
                    if (body) SetValve(row, on);
                }
                FillLimits(row, StorageRules.OutletPriority(config, o), StorageRules.OutletRate(config, o));
                int fill = StorageRules.OutletFill(config, o);
                if (!row.FillSeen.Changed(fill)) continue;
                row.Fill.Refresh();
                // Rules may name a level between the steps of the list.
                if (FillStep(fill) < 0) row.Fill.Write(Localization.Format("unit.percent", fill));
            }
            if (outSeen.Changed(linked, count)) headOut.text = Localization.Format("rules.head.outlets", linked, count);
            Write(captions[0], Localization.Text("rules.head.mode"));
            Write(captions[1], Localization.Text("rules.head.rank"));
            Write(captions[2], Localization.Text("rules.head.limit"));
            Write(captions[3], Localization.Text("device.gauge.fill"));

            float inletY = SectionHeight + count * LaneStep + 6;
            PlaceAt(headIn.rectTransform, inletY);
            arriving.Clear();
            var lines = mining.Beams ? mining.Beams.Lines : null;
            for (int l = 0; lines != null && l < lines.Count; l++)
            {
                if (lines[l].EndpointId != store.Id || arriving.Count >= Ports) continue;
                var row = inlets[arriving.Count];
                PlaceAt(row.Box, inletY + SectionHeight + arriving.Count * LaneStep);
                int line = row.Line = lines[l].Id;
                arriving.Add(line);
                bool on = StorageRules.InletOn(config, line);
                float rate = store.Inflow.Rate(line, Time.time);
                bool moving = on && Moving(mining, lines[l], rate);
                Show(row.Box, true);
                string name = DeviceLinks.LineName(mining, lines[l]);
                if (row.Named != name)
                {
                    row.Named = name;
                    WriteName(row.Title, name);
                }
                WriteState(row, on ? StateMeasured : StateClosed, rate);
                Light(row.Lamp, on, false, moving);
                if (body)
                {
                    FlowFace.Run(null, row.Flow, on, moving);
                    SetValve(row, on);
                }
                else
                {
                    row.Flow.Rate = moving ? 1.6f : 0;
                    row.Flow.Shape.color = moving ? CasingKit.Readout : CasingKit.Track;
                    row.On.Set(on);
                }
                Write(row.OnLabel, Localization.Text(on ? "storage.on" : "storage.off"));
                FillLimits(row, StorageRules.InletPriority(config, line), StorageRules.InletRate(config, line));
            }
            for (int i = arriving.Count; i < Ports; i++)
            {
                inlets[i].Line = 0;
                Show(inlets[i].Box, false);
            }
            if (inSeen.Changed(arriving.Count, inputs)) headIn.text = Localization.Format("rules.head.inlets", arriving.Count, inputs);
            Show(noInlet.rectTransform, arriving.Count == 0);
            PlaceAt(noInlet.rectTransform, inletY + SectionHeight);
            Write(noInlet, Localization.Text("storage.noInlet"));
            CasingControls.SetScrollHeight(portList, inletY + SectionHeight + Mathf.Max(28, arriving.Count * LaneStep), toTop);
        }

        /// <summary>Rank and limit per minute, which outlets and inlets share.</summary>
        private static void FillLimits(PortRow row, int priority, int rate)
        {
            if (row.RankSeen.Changed(priority)) row.Rank.Refresh();
            if (row.RateSeen.Changed(rate)) row.Rate.Write(Limit(rate));
            row.Rate.Allow(rate > 0, rate < StorageRules.RateSteps[StorageRules.RateSteps.Length - 1]);
        }

        /// <summary>State of a lane; only the host measures, so a guest reads that instead of a number.</summary>
        private void WriteState(PortRow row, int state, float rate)
        {
            int shown = state != StateMeasured ? 0 : mining.Crew.IsGuest ? -1 : Mathf.RoundToInt(rate);
            if (!row.StateSeen.Changed(state, shown)) return;
            row.State.text = state == StateNoChain ? Localization.Text("sorter.noChain") : state == StateClosed ? Localization.Text("rules.closed")
                : Measured(mining, rate);
        }

        /// <summary>Lamp of a lane: grey = off, ochre = nothing can move here, green = runs, cyan = ready.</summary>
        private static void Light(Image lamp, bool on, bool warning, bool moving) =>
            CasingKit.SetLamp(lamp, !on ? CasingKit.Track : warning ? CasingKit.LampWarn : moving ? CasingKit.LampOk : CasingKit.Readout, false);

        private static string Limit(int rate) => rate == 0 ? Localization.Text("rules.noLimit") : Localization.Format("rules.number", rate);

        internal static string RateText(int rate) => rate == 0 ? Localization.Text("storage.noLimit") : Localization.Format("storage.rate", rate);

        /// <summary>Measured rate of a port; only the host measures, so a guest is told that instead of a number.</summary>
        internal static string Measured(EarthMining mining, float rate) =>
            mining.Crew.IsGuest ? Localization.Text("rules.hostOnly") : Localization.Format("junction.rate", Mathf.RoundToInt(rate));

        internal static void Show(RectTransform box, bool visible)
        {
            if (box.gameObject.activeSelf != visible) box.gameObject.SetActive(visible);
        }
    }

    /// <summary>Scrolls a list to the row whose control keyboard or gamepad moved onto (<see cref="CasingInView"/> for rows with several controls).</summary>
    internal sealed class RowInView : MonoBehaviour, ISelectHandler
    {
        public ScrollRect Scroll;
        /// <summary>The row, a direct child of the list's content.</summary>
        public RectTransform Row;

        /// <summary>Every button of <paramref name="row"/> brings the row into view when it is selected.</summary>
        public static void Follow(ScrollRect scroll, RectTransform row)
        {
            foreach (var button in row.GetComponentsInChildren<Button>(true))
            {
                var follow = button.gameObject.AddComponent<RowInView>();
                follow.Scroll = scroll;
                follow.Row = row;
            }
        }

        public void OnSelect(BaseEventData eventData)
        {
            if (!Scroll || !Row || eventData is PointerEventData) return;
            var content = Scroll.content;
            float view = Scroll.viewport.rect.height, top = -Row.anchoredPosition.y, bottom = top + Row.rect.height, at = content.anchoredPosition.y;
            if (top < at) at = top;
            else if (bottom > at + view) at = bottom - view;
            content.anchoredPosition = new Vector2(content.anchoredPosition.x, Mathf.Clamp(at, 0, Mathf.Max(0, content.rect.height - view)));
        }
    }

    /// <summary>Tells a face that it is no longer shown (the window closed, another device or the guide took its place).</summary>
    internal sealed class FaceWatch : MonoBehaviour
    {
        public System.Action Hidden;

        private void OnDisable() => Hidden?.Invoke();
    }

    /// <summary>
    /// Remembers the numbers a label was written from, so a refresh with the same numbers writes (and allocates) nothing.
    /// Keep it in a field that is not readonly.
    /// </summary>
    internal struct Written
    {
        private long first, second;
        private int language;
        private bool seen;

        /// <summary>The label has to be written: another number, another language or the first time.</summary>
        public bool Changed(long a, long b = 0)
        {
            if (seen && first == a && second == b && language == Localization.Revision) return false;
            first = a;
            second = b;
            language = Localization.Revision;
            return seen = true;
        }
    }

    /// <summary>
    /// What a store holds, in numbers, to stand beside its vessel on the glass: the amount as a digital value with the
    /// capacity, below it a tile per material (its layer's colour, picture, name, m³; two columns without names where
    /// there is no room). A single material gets one large tile with its name instead, because its volume is the value.
    /// </summary>
    internal sealed class StockView
    {
        public const string ChipName = "Materialchip", SingleName = "Materialkachel";
        private const int Most = HarvestInventory.MaterialSlots - 1;
        private const float Gap = 5, LargestStep = 45, LeastNamedStep = 33, NamedWidth = 236, VolumeWidth = 82, SingleHeight = 88, SingleIcon = 60,
            ChipIcon = 28;

        private sealed class Chip
        {
            public Image Tile, Colour, Symbol;
            public TextMeshProUGUI Name, Volume;
            public Written Seen;
        }

        private readonly Chip[] chips = new Chip[Most];
        private readonly RectTransform single;
        private readonly Image singleColour, singleSymbol;
        private readonly TextMeshProUGUI singleName;
        private readonly float left, top, width, height;
        private Written total, named;
        private int placed = -1;

        public CasingReadout Amount { get; }
        /// <summary>The one material in the store (None: empty or mixed).</summary>
        public MaterialId Sole { get; private set; }

        public StockView(RectTransform parent, float x, float y, float w, float h, int numberSize)
        {
            Amount = CasingGauges.Readout(parent, "Menge", x + 2, y, w - 2, numberSize);
            float number = Amount.Root.sizeDelta.y + 8;
            left = x;
            top = y + number;
            width = w;
            height = h - number;
            for (int i = 0; i < Most; i++)
            {
                var chip = chips[i] = new Chip { Tile = CasingKit.Tile(parent, ChipName, x, top, w, LargestStep - Gap) };
                var box = chip.Tile.rectTransform;
                chip.Colour = CasingKit.Box(box, 5, 6, 4, 10, UiKit.Steel);
                chip.Colour.name = "Farbe";
                chip.Symbol = CasingKit.Picture(box, "Material", null, 13, 0, ChipIcon, ChipIcon, Color.white);
                chip.Name = CasingKit.Text(box, "Name", 0, 0, 10, 20, 14, CasingKit.Cream, TextRole.Value);
                chip.Volume = CasingKit.Text(box, "Menge", 0, 0, 10, 20, 14, CasingKit.Cream, TextRole.Caption, true);
                box.gameObject.SetActive(false);
            }
            single = CasingKit.Tile(parent, SingleName, x, top, w, SingleHeight).rectTransform;
            singleColour = CasingKit.Box(single, 7, 10, 4, SingleHeight - 20, UiKit.Steel);
            singleColour.name = "Farbe";
            singleSymbol = CasingKit.Picture(single, "Material", null, 18, (SingleHeight - SingleIcon) * .5f, SingleIcon, SingleIcon, Color.white);
            const float nameX = 18 + SingleIcon + 10;
            singleName = CasingKit.Text(single, "Name", nameX, 4, w - nameX - 8, SingleHeight - 8, 18, CasingKit.Cream, TextRole.Body, true);
            single.gameObject.SetActive(false);
        }

        /// <summary>Shows a content; <paramref name="only"/> is the material an empty store waits for (None = any).</summary>
        /// <param name="boundless">The store takes any amount (funnel): no "of … m³" behind the number.</param>
        public void Fill(HarvestInventory content, MaterialId only = MaterialId.None, bool boundless = false)
        {
            const long unit = HarvestInventory.CubicMetre;
            if (total.Changed(Tenths(content.Amount), boundless ? 0 : content.Capacity))
                Amount.Set(Volume(content.Amount), boundless ? "m³" : Localization.Format("window.ofVolume", content.Capacity / unit),
                    Localization.Text("device.content"));
            int used = 0;
            var last = MaterialId.None;
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
                if (content.AmountOf((MaterialId)m) > 0)
                {
                    used++;
                    last = (MaterialId)m;
                }
            Sole = used == 1 ? last : MaterialId.None;

            var alone = used == 0 ? only : Sole;
            StoragePart.Show(single, alone != MaterialId.None);
            if (alone != MaterialId.None && named.Changed((int)alone))
            {
                singleSymbol.sprite = GameIcons.Material(alone);
                singleColour.color = IconKit.MaterialColor(alone);
                singleName.text = alone.Name();
            }

            int shown = used > 1 ? used : 0;
            Place(shown);
            for (int m = 1, i = 0; i < shown; m++)
            {
                long held = content.AmountOf((MaterialId)m);
                if (held <= 0) continue;
                var chip = chips[i++];
                if (!chip.Seen.Changed(Tenths(held), m)) continue;
                chip.Symbol.sprite = GameIcons.Material((MaterialId)m);
                chip.Colour.color = IconKit.MaterialColor((MaterialId)m);
                chip.Name.text = ((MaterialId)m).Name();
                chip.Volume.text = Localization.Format("unit.m3", Volume(held));
            }
        }

        /// <summary>A column with names while there is room, else two without; many materials move closer together instead of leaving the glass.</summary>
        private void Place(int count)
        {
            if (placed == count) return;
            placed = count;
            bool names = width >= NamedWidth && count * LeastNamedStep <= height + Gap;
            int columns = names ? 1 : 2, rows = Mathf.Max(1, (count + columns - 1) / columns);
            float step = Mathf.Min(LargestStep, (height + Gap) / rows), h = step - Gap, w = (width - Gap * (columns - 1)) / columns;
            float icon = Mathf.Min(ChipIcon, h - 4), textX = 13 + icon + (names ? 8 : 4);
            for (int i = 0; i < Most; i++)
            {
                var chip = chips[i];
                StoragePart.Show(chip.Tile.rectTransform, i < count);
                if (i >= count) continue;
                Set(chip.Tile.rectTransform, left + i % columns * (w + Gap), top + i / columns * step, w, h);
                CasingKit.Slice(chip.Tile, CasingArt.Tile);
                Set(chip.Colour.rectTransform, 5, 6, 4, h - 12);
                Set(chip.Symbol.rectTransform, 13, (h - icon) * .5f, icon, icon);
                StoragePart.Show(chip.Name.rectTransform, names);
                if (names) Set(chip.Name.rectTransform, textX, 0, w - textX - VolumeWidth - 12, h);
                Set(chip.Volume.rectTransform, names ? w - VolumeWidth - 8 : textX, 0, names ? VolumeWidth : w - textX - 5, h);
                chip.Volume.alignment = names ? TextAlignmentOptions.MidlineRight : TextAlignmentOptions.MidlineLeft;
            }
        }

        private static void Set(RectTransform rect, float x, float y, float w, float h)
        {
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(w, h);
        }

        /// <summary>Cubic metres, with a decimal below ten.</summary>
        internal static string Volume(long held) => (held / (double)HarvestInventory.CubicMetre).ToString(held < 10 * HarvestInventory.CubicMetre ? "0.#" : "0");

        /// <summary>What <see cref="Volume"/> can tell apart: tenths below ten cubic metres, whole ones above.</summary>
        internal static long Tenths(long held)
        {
            const long unit = HarvestInventory.CubicMetre;
            return held < 10 * unit ? (held + unit / 20) / (unit / 10) : (held + unit / 2) / unit * 10;
        }
    }
}
