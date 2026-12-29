using System.Collections.Generic;
using PlanetHarvest.Audio;
using PlanetHarvest.Buildings;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Face of a store (part of the building window, ENTSCHEIDUNGEN.md #297). It opens on the page "stock": the store as a
    /// large vessel with its content as material layers, the amount as a big number and a chip per material. Behind it the
    /// rules: page "materials" with one line per material (symbol tile = allowed, stock bar with a mark for minimum and
    /// maximum, both set with − and +; a silo chooses its one material there), page "ports" with one lane per outlet and
    /// arriving chain (lamp, arrow, mode, rank, limit per minute, fill level). Every change goes through
    /// <see cref="EarthMining.ConfigureStorage(int, int[])"/> (a guest asks the host).
    /// </summary>
    public sealed class StoragePart : DevicePart
    {
        public const string PartName = "Lagerregeln";
        public const string PagePrefix = "Lagerseite:", MaterialPrefix = "LagerMaterial:", MinPrefix = "LagerMindest:", MaxPrefix = "LagerHöchst:",
            OutletPrefix = "LagerAusgang:", InletPrefix = "LagerEingang:";
        public const string VesselName = "Lagerbehälter", ChooseButton = "LagerWahl";
        /// <summary>Pages by the number in their tile's name; the tiles stand in the order stock, materials, ports.</summary>
        public const int MaterialPage = 0, PortPage = 1, StockPage = 2;
        private const int Pages = 3;
        private const float StockY = 6, VesselWidth = 212, SideX = 226;
        private const int Rows = HarvestInventory.MaterialSlots - 1, Ports = StorageRules.MaxPorts;
        private const float PageY = 32, HintHeight = 32, HeadHeight = 16, RowHeight = 26, RowStep = 29, LaneHeight = 36, LaneStep = 38;
        // Columns of a material line and of a port lane.
        private const float StockX = 140, StockWidth = 84, MinX = 230, MaxX = 322, StepperWidth = 90;
        private const float ModeX = 150, RankX = 218, RateX = 254, FillX = 352;

        /// <summary>A value between − and +, on request with a gauge under it (also used by the other rule parts).</summary>
        internal sealed class Stepper
        {
            public GameObject Root;
            public TextMeshProUGUI Value;
            public Button Down, Up;
            public Glide Gauge;

            /// <summary>Without its buttons the stepper only shows the value.</summary>
            public void Adjustable(bool on)
            {
                if (Down.gameObject.activeSelf != on) Down.gameObject.SetActive(on);
                if (Up.gameObject.activeSelf != on) Up.gameObject.SetActive(on);
            }
        }

        private sealed class MaterialRow
        {
            public RectTransform Box;
            public MaterialId Material;
            public Button Allowed;
            public Image Symbol;
            public TextMeshProUGUI Name, Stock, Closed;
            public Glide Bar;
            public Stepper Min, Max;
        }

        private sealed class PortRow
        {
            public RectTransform Box;
            public int Line;
            public Image Lamp;
            public TextMeshProUGUI Title, State, ModeLabel, PriorityLabel, FillLabel;
            public Button Mode, Priority, Fill;
            public Glide FillGauge;
            public FlowDashes Flow;
            public Stepper Rate;
        }

        private readonly MaterialRow[] materials = new MaterialRow[Rows];
        private readonly PortRow[] outlets = new PortRow[Ports], inlets = new PortRow[Ports];
        private readonly List<int> arriving = new List<int>(Ports);
        private RectTransform stockPage, materialPage, portPage, inletHead;
        private readonly Button[] tabs = new Button[Pages];
        private readonly TextMeshProUGUI[] tabLabels = new TextMeshProUGUI[Pages];
        private TextMeshProUGUI hint, headMaterial, headStock, headMin, headMax, headOut, headIn, noInlet, chooseLabel;
        private readonly TextMeshProUGUI[] captions = new TextMeshProUGUI[4];
        private Vessel vessel;
        private StockView stock;
        private Button choose;
        private float listHeight;
        private int page = StockPage, shownStore;

        /// <summary>Page shown now, and the number of material layers in the vessel (tests).</summary>
        public int ShownPage => page;
        public int Layers { get; private set; }

        protected override string ObjectName => PartName;
        public override GameObject First => choose.gameObject.activeInHierarchy ? choose.gameObject : tabs[page].gameObject;

        // ------------------------------------------------------------------ building the part

        protected override void Build(float w, float h)
        {
            MakeTab(StockPage, 0, w, Icon.ActLoad);
            MakeTab(MaterialPage, 1, w, Icon.ActList);
            MakeTab(PortPage, 2, w, Icon.ActFlow);
            hint = Text(root, "Hinweis", 2, h - HintHeight, w - 4, HintHeight, 12, UiKit.Muted, TextRole.Body);
            listHeight = h - PageY - HintHeight - HeadHeight - 2;
            BuildStock(w, h);
            materialPage = PageRoot("Materialien", w, h);
            portPage = PageRoot("Anschlüsse", w, h);
            root.gameObject.AddComponent<FaceWatch>().Hidden = Hidden;

            headMaterial = Head(materialPage, "KopfMaterial", 6, 66, TextAlignmentOptions.MidlineLeft);
            headStock = Head(materialPage, "KopfBestand", 74, StockX + StockWidth - 74, TextAlignmentOptions.MidlineRight);
            headMin = Head(materialPage, "KopfMindest", MinX + 12, StepperWidth - 14, TextAlignmentOptions.Center);
            headMax = Head(materialPage, "KopfHöchst", MaxX + 12, StepperWidth - 14, TextAlignmentOptions.Center);
            // The same marks as on the stock bars, so the heading is their legend.
            UiKit.Box(materialPage, MinX + 6, 3, 2, 10, UiKit.Selection).name = "MarkeMindest";
            UiKit.Box(materialPage, MaxX + 6, 3, 2, 10, UiKit.Paper).name = "MarkeHöchst";
            for (int i = 0; i < Rows; i++) materials[i] = MakeMaterial(i, w);

            headOut = Head(portPage, "KopfAusgänge", 6, 138, TextAlignmentOptions.MidlineLeft);
            captions[0] = Head(portPage, "KopfArt", ModeX, 62, TextAlignmentOptions.Center);
            captions[1] = Head(portPage, "KopfRang", RankX - 3, 36, TextAlignmentOptions.Center);
            captions[2] = Head(portPage, "KopfGrenze", RateX, 92, TextAlignmentOptions.Center);
            captions[3] = Head(portPage, "KopfFüllung", FillX, 60, TextAlignmentOptions.Center);
            inletHead = (RectTransform)new GameObject("Eingänge", typeof(RectTransform)).transform;
            inletHead.SetParent(portPage, false);
            inletHead.anchorMin = inletHead.anchorMax = inletHead.pivot = Vector2.up;
            inletHead.sizeDelta = new Vector2(w, HeadHeight);
            headIn = Head(inletHead, "KopfEingänge", 6, 260, TextAlignmentOptions.MidlineLeft);
            noInlet = Text(portPage, "KeinEingang", 6, 0, w - 12, 20, 12, UiKit.Selection, TextRole.Body);
            for (int i = 0; i < Ports; i++)
            {
                outlets[i] = MakePort(OutletPrefix + i, HeadHeight + i * LaneStep, w, i, true);
                inlets[i] = MakePort(InletPrefix + i, 0, w, i, false);
            }
        }

        private void MakeTab(int which, int place, float w, Icon icon)
        {
            const float gap = 8;
            float width = (w - gap * (Pages - 1)) / Pages;
            (tabs[which], tabLabels[which]) = Pill(root, PagePrefix + which, place * (width + gap), 0, width, 26, 12, () => Page(which), ButtonVoice.Tab);
            Face(tabs[which], tabLabels[which], IconKit.Get(icon), 14);
        }

        /// <summary>The store itself: the vessel on the left, beside it the amount and what it is made of.</summary>
        private void BuildStock(float w, float h)
        {
            stockPage = PageRoot("Bestand", w, h);
            float height = h - PageY - StockY;
            vessel = UiFaces.Container(stockPage, VesselName, 0, StockY, VesselWidth, height);
            stock = new StockView(stockPage, SideX, StockY, w - SideX, height, 40);
            (choose, chooseLabel) = Pill(stockPage, ChooseButton, SideX, StockY + height - 48, w - SideX, 48, 14, () => Page(MaterialPage), ButtonVoice.Tab);
        }

        private static TextMeshProUGUI Head(RectTransform parent, string name, float x, float w, TextAlignmentOptions alignment) =>
            Text(parent, name, x, 0, w, HeadHeight, 11, UiKit.Cyan, TextRole.Caption, true, alignment);

        private RectTransform PageRoot(string name, float w, float h)
        {
            var page = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            page.SetParent(root, false);
            page.anchorMin = page.anchorMax = page.pivot = new Vector2(0, 1);
            page.anchoredPosition = new Vector2(0, -PageY);
            page.sizeDelta = new Vector2(w, h - PageY - HintHeight);
            return page;
        }

        /// <summary>One material: symbol tile (light = allowed), stock with its bar, minimum and maximum.</summary>
        private MaterialRow MakeMaterial(int index, float w)
        {
            var row = new MaterialRow { Box = ScreenKit.Panel(materialPage, "Zeile", 0, HeadHeight + 2 + index * RowStep, w, RowHeight, 12).rectTransform };
            (row.Allowed, row.Name) = Pill(row.Box, MaterialPrefix + index, 3, 2, 131, RowHeight - 4, 12, () => Toggle(index), ButtonVoice.None);
            row.Symbol = Face(row.Allowed, row.Name, null, 17);
            row.Stock = Text(row.Box, "Bestand", StockX, 0, StockWidth, 15, 12, UiKit.Paper, TextRole.Caption, true);
            row.Bar = Bar(row.Box, "Bestandsbalken", StockX, 17, StockWidth, 5, UiKit.Orange);
            row.Min = MakeStepper(row.Box, MinPrefix + index, MinX, 2, StepperWidth, RowHeight - 4, 20, direction => Stock(index, direction, true));
            row.Max = MakeStepper(row.Box, MaxPrefix + index, MaxX, 2, StepperWidth, RowHeight - 4, 20, direction => Stock(index, direction, false));
            row.Closed = Text(row.Box, "Gesperrt", MinX, 3, MaxX + StepperWidth - MinX, RowHeight - 6, 12, UiKit.Muted, TextRole.Caption, false,
                TextAlignmentOptions.Center);
            return row;
        }

        private PortRow MakePort(string name, float y, float w, int index, bool outlet)
        {
            const float tile = 24, tileY = (LaneHeight - tile) * .5f;
            var row = new PortRow { Box = ScreenKit.Panel(portPage, name, 0, y, w, LaneHeight, 12).rectTransform };
            if (outlet) UiKit.Box(row.Box, 0, 4, 4, LaneHeight - 8, BuildingModels.OutletColor(index)).name = "Farbe";
            row.Lamp = UiGauges.Lamp(row.Box, "Lampe", 8, 4);
            var arrow = UiKit.Picture(row.Box, "Richtung", IconKit.Get(outlet ? Icon.ActUnload : Icon.ActLoad), 7, 18, 14, 14);
            arrow.color = UiKit.Muted;
            row.Title = Text(row.Box, "Name", 27, 2, ModeX - 31, 17, 12, UiKit.Paper, TextRole.Caption, true);
            row.State = Text(row.Box, "Zustand", 27, 18, ModeX - 31, 16, 11, UiKit.Muted, TextRole.Caption);
            (row.Mode, row.ModeLabel) = Pill(row.Box, name + ":Art", ModeX, tileY, 62, tile, 12, () => Mode(index, outlet), ButtonVoice.Step);
            Tight(row.ModeLabel, 3, 56, tile);
            (row.Priority, row.PriorityLabel) = Pill(row.Box, name + ":Vorrang", RankX, tileY, 30, tile, 12, () => Priority(index, outlet), ButtonVoice.Step);
            Tight(row.PriorityLabel, 3, 24, tile);
            row.Rate = MakeStepper(row.Box, name + ":Rate", RateX, tileY, 92, tile, 20, direction => Rate(index, outlet, direction));
            if (outlet)
            {
                (row.Fill, row.FillLabel) = Pill(row.Box, name + ":Füllstand", FillX, tileY, 60, tile, 12, () => Fill(index), ButtonVoice.Step);
                Tight(row.FillLabel, 18, 40, tile);
                row.FillGauge = UiGauges.Column((RectTransform)row.Fill.transform, "Schwelle", 9, 5, 6, 14, UiKit.Orange);
            }
            else row.Flow = UiGauges.Flow(row.Box, "Fluss", FillX + 4, LaneHeight * .5f - 3, 48, 6, UiKit.Cyan, 4);
            return row;
        }

        // ------------------------------------------------------------------ pieces shared by the rule parts

        /// <summary>Roomy stepper of the first rule windows: 180 wide, centred in a line of height <paramref name="h"/>.</summary>
        internal static Stepper MakeStepper(RectTransform parent, string name, float x, float h, System.Action<int> step)
        {
            float size = Mathf.Min(26, h - 4);
            return MakeStepper(parent, name, x, (h - size) * .5f, 180, size, 34, step);
        }

        /// <summary>Stepper of any size; with <paramref name="segments"/> a segment bar shows the value under its text.</summary>
        internal static Stepper MakeStepper(RectTransform parent, string name, float x, float y, float w, float h, float button, System.Action<int> step,
            int segments = 0)
        {
            var box = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            box.SetParent(parent, false);
            box.anchorMin = box.anchorMax = box.pivot = new Vector2(0, 1);
            box.anchoredPosition = new Vector2(x, -y);
            box.sizeDelta = new Vector2(w, h);
            var stepper = new Stepper { Root = box.gameObject };
            TextMeshProUGUI down, up;
            (stepper.Down, down) = Pill(box, name + ":-", 0, 0, button, h, 14, () => step(-1), ButtonVoice.Step);
            (stepper.Up, up) = Pill(box, name + ":+", w - button, 0, button, h, 14, () => step(1), ButtonVoice.Step);
            Tight(down, 2, button - 4, h);
            Tight(up, 2, button - 4, h);
            down.text = "−";
            up.text = "+";
            float text = segments > 0 ? h - 8 : h;
            stepper.Value = Text(box, "Wert", button + 1, 0, w - 2 * button - 2, text, 12, UiKit.Paper, TextRole.Caption, true, TextAlignmentOptions.Center);
            if (segments > 0) stepper.Gauge = UiGauges.Segments(box, "Anteil", button + 6, h - 7, w - 2 * button - 12, 6, segments, UiKit.Orange);
            return stepper;
        }

        /// <summary>Label of a small tile: nearly the full width, one step above the light strip.</summary>
        internal static void Tight(TextMeshProUGUI label, float x, float w, float h)
        {
            UiText.Apply(label, TextRole.Caption, label.fontSizeMax);
            label.rectTransform.anchoredPosition = new Vector2(x, 0);
            label.rectTransform.sizeDelta = new Vector2(w, h - 2);
        }

        /// <summary>Puts a symbol on the left of a tile and its word beside it.</summary>
        internal static Image Face(Button button, TextMeshProUGUI label, Sprite symbol, float size)
        {
            var tile = (RectTransform)button.transform;
            float w = tile.sizeDelta.x, h = tile.sizeDelta.y;
            var image = UiKit.Picture(tile, "Symbol", symbol, 7, (h - 2 - size) * .5f, size, size);
            Tight(label, size + 11, w - size - 15, h);
            label.alignment = TextAlignmentOptions.MidlineLeft;
            return image;
        }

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

        // ------------------------------------------------------------------ changes

        private Building Store => mining.Buildings.Ledger.Find(target.Id);
        /// <summary>The rules the next change starts from.</summary>
        private int[] Config => mining.ShownConfig(target.Id);

        private void Page(int which)
        {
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

        private void Mode(int index, bool outlet)
        {
            var c = Config;
            if (outlet)
                Outlet(index, (OutletMode)(((int)StorageRules.Mode(c, index) + 1) % 3), StorageRules.OutletPriority(c, index), StorageRules.OutletRate(c, index),
                    StorageRules.OutletFill(c, index));
            else
                Inlet(index, !StorageRules.InletOn(c, inlets[index].Line), StorageRules.InletPriority(c, inlets[index].Line), StorageRules.InletRate(c, inlets[index].Line));
        }

        private void Priority(int index, bool outlet)
        {
            var c = Config;
            int now = outlet ? StorageRules.OutletPriority(c, index) : StorageRules.InletPriority(c, inlets[index].Line);
            int next = now % StorageRules.LowestPriority + 1;
            if (outlet) Outlet(index, StorageRules.Mode(c, index), next, StorageRules.OutletRate(c, index), StorageRules.OutletFill(c, index));
            else Inlet(index, StorageRules.InletOn(c, inlets[index].Line), next, StorageRules.InletRate(c, inlets[index].Line));
        }

        private void Rate(int index, bool outlet, int direction)
        {
            var c = Config;
            int now = outlet ? StorageRules.OutletRate(c, index) : StorageRules.InletRate(c, inlets[index].Line);
            int next = StorageRules.StepOf(StorageRules.RateSteps, now, direction);
            if (outlet) Outlet(index, StorageRules.Mode(c, index), StorageRules.OutletPriority(c, index), next, StorageRules.OutletFill(c, index));
            else Inlet(index, StorageRules.InletOn(c, inlets[index].Line), StorageRules.InletPriority(c, inlets[index].Line), next);
        }

        private void Fill(int index)
        {
            var c = Config;
            int now = StorageRules.OutletFill(c, index), next = StorageRules.StepOf(StorageRules.FillSteps, now, 1);
            Outlet(index, StorageRules.Mode(c, index), StorageRules.OutletPriority(c, index), StorageRules.OutletRate(c, index), next == now ? 0 : next);
        }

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
            tabLabels[StockPage].text = Localization.Text("storage.head.stock");
            tabLabels[MaterialPage].text = Localization.Text("storage.page.materials");
            tabLabels[PortPage].text = Localization.Text("storage.page.ports");
            for (int i = 0; i < Pages; i++) ScreenKit.SetActive(tabs[i], tabLabels[i], i == page);
            Show(stockPage, page == StockPage);
            Show(materialPage, page == MaterialPage);
            Show(portPage, page == PortPage);
            // The stock is a picture that needs no explanation.
            Show(hint.rectTransform, page != StockPage);
            if (page != StockPage)
                hint.text = Localization.Text(page == PortPage ? "rules.hint.ports" : store.Kind == BuildingKind.Silo ? "storage.hint.silo" : "rules.hint.materials");
            if (page == PortPage) FillPorts(store);
            else if (page == MaterialPage) FillMaterials(store);
            else FillStock(store);
        }

        private void FillStock(Building store)
        {
            var content = store.Content;
            bool silo = store.Kind == BuildingKind.Silo;
            var only = silo ? StorageRules.Only(Config) : MaterialId.None;
            Layers = UiFaces.Layers(vessel, content);
            stock.Fill(content, only);
            stock.Amount.Colour = content.Free <= 0 ? UiKit.Selection : UiKit.Paper;

            // Minimum and maximum belong to one material; on a stack of several nobody could tell whose line it is.
            var marked = silo ? only : stock.Sole;
            float whole = Mathf.Max(1, content.Capacity / (float)HarvestInventory.CubicMetre);
            int min = marked != MaterialId.None ? StorageRules.Min(Config, marked) : 0, max = marked != MaterialId.None ? StorageRules.Max(Config, marked) : 0;
            vessel.SetMark(0, min > 0 ? Mathf.Min(1, min / whole) : -1);
            vessel.SetMark(1, max > 0 ? Mathf.Min(1, max / whole) : -1);

            bool unset = silo && only == MaterialId.None;
            Show((RectTransform)choose.transform, unset);
            if (unset) chooseLabel.text = Localization.Text("storage.head.choose");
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
            int scale = Scale(store, Config);
            headMaterial.text = Localization.Text(silo ? "rules.head.choose" : "storage.head.allowed");
            headStock.text = Localization.Format("rules.head.stock", scale);
            headMin.text = Localization.Text("rules.head.min");
            headMax.text = Localization.Text("rules.head.max");
            var program = mining.Elevator.Freight.Program.Materials;
            int used = 0;
            for (int i = 0; i < program.Count && used < Rows; i++)
            {
                var material = program[i].Id;
                if (!Listed(material)) continue;
                var row = materials[used++];
                row.Material = material;
                Show(row.Box, true);
                bool on = silo ? StorageRules.Only(Config) == material : StorageRules.Allowed(Config, material);
                var picture = GameIcons.Material(material);
                if (row.Symbol.sprite != picture) row.Symbol.sprite = picture;
                Dim(row.Symbol, !on);
                row.Name.text = material.Name();
                ScreenKit.SetActive(row.Allowed, row.Name, on);

                long amount = store.Content.AmountOf(material);
                int min = StorageRules.Min(Config, material), max = StorageRules.Max(Config, material);
                row.Stock.text = Localization.Format("storage.volume", amount / HarvestInventory.CubicMetre);
                // At the maximum nothing more comes in: the number says so in warning paint.
                row.Stock.color = on && max > 0 && amount >= max * HarvestInventory.CubicMetre ? UiKit.Selection : on || amount > 0 ? UiKit.Paper : UiKit.Muted;
                row.Bar.Shape.color = IconKit.MaterialColor(material);
                row.Bar.Set((float)(amount / (double)HarvestInventory.CubicMetre / scale));
                row.Bar.Shape.SetMark(0, on && min > 0 ? Mathf.Min(1, min / (float)scale) : -1);
                row.Bar.Shape.SetMark(1, on && max > 0 ? Mathf.Min(1, max / (float)scale) : -1);

                if (row.Min.Root.activeSelf != on) row.Min.Root.SetActive(on);
                if (row.Max.Root.activeSelf != on) row.Max.Root.SetActive(on);
                row.Min.Value.text = min == 0 ? Localization.Text("storage.none") : Localization.Format("rules.number", min);
                row.Max.Value.text = max == 0 ? Localization.Text("storage.none") : Localization.Format("rules.number", max);
                Show(row.Closed.rectTransform, !on && !silo);
                row.Closed.text = Localization.Text("rules.takesNone");
            }
            for (int i = used; i < Rows; i++)
            {
                materials[i].Material = MaterialId.None;
                Show(materials[i].Box, false);
            }
            // More materials than expected move closer together instead of leaving the column.
            float step = Mathf.Min(RowStep, listHeight / Mathf.Max(1, used));
            for (int i = 0; i < used; i++) PlaceAt(materials[i].Box, HeadHeight + 2 + i * step);
        }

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
                row.Title.text = Localization.Format("sorter.outlet", (char)('A' + o));
                row.State.text = chain != null ? Measured(mining, rate) : Localization.Text("sorter.noChain");
                row.State.color = chain == null && on ? UiKit.Selection : UiKit.Muted;
                Signal(row.Lamp, on, chain == null, Moving(mining, chain, rate));
                row.ModeLabel.text = Localization.Text("storage.mode." + (int)mode);
                ScreenKit.SetActive(row.Mode, row.ModeLabel, on);
                row.PriorityLabel.text = Localization.Format("rules.number", StorageRules.OutletPriority(config, o));
                row.Rate.Value.text = Limit(StorageRules.OutletRate(config, o));
                int fill = StorageRules.OutletFill(config, o);
                row.FillLabel.text = Localization.Format("unit.percent", fill);
                row.FillGauge.Set(fill / 100f);
            }
            headOut.text = Localization.Format("rules.head.outlets", linked, count);
            captions[0].text = Localization.Text("rules.head.mode");
            captions[1].text = Localization.Text("rules.head.rank");
            captions[2].text = Localization.Text("rules.head.limit");
            captions[3].text = Localization.Text("device.gauge.fill");

            float inletY = HeadHeight + count * LaneStep + 4;
            PlaceAt(inletHead, inletY);
            arriving.Clear();
            var lines = mining.Beams ? mining.Beams.Lines : null;
            for (int l = 0; lines != null && l < lines.Count; l++)
            {
                if (lines[l].EndpointId != store.Id || arriving.Count >= Ports) continue;
                var row = inlets[arriving.Count];
                PlaceAt(row.Box, inletY + HeadHeight + arriving.Count * LaneStep);
                int line = row.Line = lines[l].Id;
                arriving.Add(line);
                bool on = StorageRules.InletOn(config, line);
                float rate = store.Inflow.Rate(line, Time.time);
                bool moving = on && Moving(mining, lines[l], rate);
                Show(row.Box, true);
                WriteName(row.Title, DeviceLinks.LineName(mining, lines[l]));
                row.State.text = on ? Measured(mining, rate) : Localization.Text("rules.closed");
                Signal(row.Lamp, on, false, moving);
                Dashes(row.Flow, on, moving);
                row.ModeLabel.text = Localization.Text(on ? "storage.on" : "storage.off");
                ScreenKit.SetActive(row.Mode, row.ModeLabel, on);
                row.PriorityLabel.text = Localization.Format("rules.number", StorageRules.InletPriority(config, line));
                row.Rate.Value.text = Limit(StorageRules.InletRate(config, line));
            }
            for (int i = arriving.Count; i < Ports; i++)
            {
                inlets[i].Line = 0;
                Show(inlets[i].Box, false);
            }
            headIn.text = Localization.Format("rules.head.inlets", arriving.Count, inputs);
            Show(noInlet.rectTransform, arriving.Count == 0);
            PlaceAt(noInlet.rectTransform, inletY + HeadHeight + 2);
            noInlet.text = Localization.Text("storage.noInlet");
        }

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
    /// What a store holds, in numbers, to stand beside its vessel: the amount as one big number with the capacity, below
    /// it a chip per material (its layer's colour, symbol, m³). A single material gets one large tile with its name
    /// instead, because its volume is the big number.
    /// </summary>
    internal sealed class StockView
    {
        public const string ChipName = "Materialchip", SingleName = "Materialkachel";
        private const int Most = HarvestInventory.MaterialSlots - 1, Columns = 2;
        private const float Gap = 4, LargestStep = 38, SingleHeight = 88, SingleIcon = 60, ChipIcon = 22;

        private sealed class Chip
        {
            public RectTransform Box;
            public Image Colour, Symbol;
            public TextMeshProUGUI Volume;
            public Written Seen;
        }

        private readonly Chip[] chips = new Chip[Most];
        private readonly RectTransform single;
        private readonly Image singleColour, singleSymbol;
        private readonly TextMeshProUGUI singleName;
        private readonly float left, top, width, height;
        private Written total, named;
        private int placed = -1;

        public BigNumber Amount { get; }
        /// <summary>The one material in the store (None: empty or mixed).</summary>
        public MaterialId Sole { get; private set; }

        public StockView(RectTransform parent, float x, float y, float w, float h, int numberSize)
        {
            Amount = UiFaces.Number(parent, "Menge", x + 2, y, w - 2, numberSize);
            float number = Amount.Root.sizeDelta.y + 8;
            left = x;
            top = y + number;
            width = w;
            height = h - number;
            for (int i = 0; i < Most; i++)
            {
                var box = ScreenKit.Panel(parent, ChipName, x, top, (w - Gap) / Columns, LargestStep - Gap, 10).rectTransform;
                var chip = chips[i] = new Chip { Box = box };
                chip.Colour = UiKit.Box(box, 0, 3, 3, 10, UiKit.Steel);
                chip.Colour.name = "Farbe";
                chip.Symbol = UiKit.Picture(box, "Material", null, 7, 0, ChipIcon, ChipIcon);
                chip.Volume = UiKit.Label(box, UiKit.Font, 0, 0, 10, 10, 13, UiKit.Paper, TextRole.Caption, true);
                chip.Volume.name = "Menge";
                box.gameObject.SetActive(false);
            }
            single = ScreenKit.Panel(parent, SingleName, x, top, w, SingleHeight, 14).rectTransform;
            singleColour = UiKit.Box(single, 0, 8, 4, SingleHeight - 16, UiKit.Steel);
            singleColour.name = "Farbe";
            singleSymbol = UiKit.Picture(single, "Material", null, 12, (SingleHeight - SingleIcon) * .5f, SingleIcon, SingleIcon);
            float nameX = 12 + SingleIcon + 8;
            singleName = UiKit.Label(single, UiKit.Font, nameX, 4, w - nameX - 6, SingleHeight - 8, 16, UiKit.Paper, TextRole.Body, true);
            singleName.name = "Name";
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
                chip.Volume.text = Localization.Format("unit.m3", Volume(held));
            }
        }

        /// <summary>Two columns of chips; many materials move closer together instead of leaving the field.</summary>
        private void Place(int count)
        {
            if (placed == count) return;
            placed = count;
            int rows = Mathf.Max(1, (count + Columns - 1) / Columns);
            float step = Mathf.Min(LargestStep, (height + Gap) / rows), h = step - Gap, w = (width - Gap) / Columns, icon = Mathf.Min(ChipIcon, h - 4);
            for (int i = 0; i < Most; i++)
            {
                var chip = chips[i];
                StoragePart.Show(chip.Box, i < count);
                if (i >= count) continue;
                Set(chip.Box, left + i % Columns * (w + Gap), top + i / Columns * step, w, h);
                Set(chip.Colour.rectTransform, 0, 3, 3, h - 6);
                Set(chip.Symbol.rectTransform, 6, (h - icon) * .5f, icon, icon);
                Set(chip.Volume.rectTransform, icon + 9, 0, w - icon - 11, h);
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
