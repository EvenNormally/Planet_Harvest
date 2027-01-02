using PlanetHarvest.Audio;
using PlanetHarvest.Buildings;
using PlanetHarvest.Machines;
using PlanetHarvest.Mining;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Collection station (#306). The dial shows the current reach and projects each robot box onto the ground plane.
    /// Focusing a row marks its dot on the map. The filter wheel, drone and cargo box control the station. Every change
    /// goes through <see cref="EarthMining.ConfigureStorage(int, int[])"/> (a guest asks the host).
    /// </summary>
    public sealed class CollectorPart : DevicePart
    {
        public const string PartName = "Sammelbereich";
        public const string ModePrefix = "SammelArt:", RowPrefix = "SammelKiste:", MaterialButton = "SammelMaterial", RadiusName = "SammelRadius",
            ThresholdName = "SammelSchwelle";
        /// <summary>One row per robot the planet can hold (5 precision robots, 4 sweepers, 6 giants).</summary>
        private const int Rows = 15, RadiusStep = 10, ThresholdStep = 10, MostClaims = 2;
        private const float Width = 600, GlassHeight = 282, Line = 40, LineGap = 6, Height = GlassHeight + CasingKit.Gap + Line * 2 + LineGap;
        private const float MapAt = 12, MapSize = 192, DotSize = 11, RowHeight = 34;

        private const float Edge = 10, Dish = 208, Sweep = 154, Centre = Edge + Dish * .5f, Locator = 21;
        private const float ControlsTop = Edge + Dish + CasingKit.Gap, Cell = 186, Half = Cell * .5f, CellHeight = 142;
        private const float PanelHeight = ControlsTop + CellHeight + Edge, InfoY = 76, KeyY = 117;
        private const float ChestW = 86, ChestH = 74, ViewW = 68, ViewY = 21, ViewH = 38;

        private sealed class Row
        {
            public int Crate, PercentSeen = -1;
            public Button Button;
            public TextMeshProUGUI Title, Share;
            public CasingGlide Fill;
            public Image Dot, Frame, Tick, Robot, Beacon;
            public PointerWatch Watch;
            public readonly Image[] Claims = new Image[MostClaims];
        }

        private readonly Row[] rows = new Row[Rows];
        private readonly MaterialId[] offered = new MaterialId[HarvestInventory.MaterialSlots];
        private Image stationIcon, sample, lamp;
        private Vessel stock;
        private Glide ring;
        private CasingStepper radius, threshold;
        private CasingSwitch mode;
        private CasingDropdown material;
        private CasingStat drones, store;
        private UiShape storeMix;
        private ScrollRect scroll;
        private TextMeshProUGUI heading, none;
        private int revision = -1;
        private long storeSeen = -1, roomSeen = -1;

        protected override string ObjectName => PartName;
        public override Vector2 Size => new Vector2(Width, Height + (HasMain ? PanelHeight - GlassHeight : 0));
        public override bool Offers(SheetFix fix) => HasMain && (fix == SheetFix.SwitchOn || fix == SheetFix.Take);
        public override bool Glazed => false;
        public override GameObject First => mode.Buttons[0].gameObject;

        protected override void Build(float w, float h)
        {
            const float listY = 36, statHeight = 56, statY = GlassHeight - statHeight - 10;
            var dish = DeviceArtLibrary.Get("Sammler/ScannerDish");
            var wheel = DeviceArtLibrary.Get("Frachtdock/FilterValve");
            var drone = DeviceArtLibrary.Get("Empfaenger/ParcelCopter");
            var chest = DeviceArtLibrary.Get("Depot/RobotChest");
            bool painted = dish && wheel && drone && chest;
            float paneHeight = painted ? PanelHeight : GlassHeight;
            var glass = CasingKit.Pane(root, "Umgebung", 0, 0, w, paneHeight, false).rectTransform;
            if (painted)
            {
                CasingKit.Picture(glass, "Radar", dish, Edge, Edge, Dish, Dish, Color.white);
                BuildControls(glass, wheel, drone, chest);
            }
            else
            {
                float stat = (w - 12 * 2 - CasingKit.Gap) * .5f;
                drones = CasingGauges.Stat(glass, "Drohnen", 12, statY, stat, statHeight, IconKit.Get(Icon.Drone), true);
                store = CasingGauges.Stat(glass, "Lager", 12 + stat + CasingKit.Gap, statY, stat, statHeight, IconKit.Get(Icon.Backpack), true);
                store.Bar.gameObject.SetActive(false);
                storeMix = UiGauges.Stack(store.Tile.rectTransform, "Lagerbalken", 10, statHeight - 15, stat - 20, 6);
            }

            float station = painted ? 52 : 44, middle = painted ? Centre : MapAt + MapSize * .5f;
            float size = painted ? Sweep : MapSize, at = middle - size * .5f;
            ring = UiGauges.Ring(glass, "Umkreis", at, at, size, CasingKit.Readout, painted ? 3 : 6);
            stationIcon = CasingKit.Picture(glass, "Station", null, middle - station * .5f, middle - station * .5f, station, station, Color.white);
            float listX = (painted ? Edge + Dish : MapAt + MapSize) + 14, listWidth = w - listX - 12;
            heading = CasingKit.Text(glass, "Kisten", listX + 2, 10, listWidth - 4, 22, 14, CasingKit.Cream, TextRole.Caption, true);
            scroll = CasingControls.Scroll(glass, "Kistenliste", listX, listY, listWidth, (painted ? ControlsTop : statY) - listY - 8);
            for (int i = 0; i < Rows; i++) rows[i] = MakeRow(glass, i, listWidth - CasingControls.ScrollInset);
            none = CasingKit.Text(glass, "KeineKiste", listX + 16, listY + 12, listWidth - 32, 64, 14, CasingKit.Dim, TextRole.Body, false,
                TextAlignmentOptions.TopLeft);

            const float choiceWidth = 224;
            float y = paneHeight + CasingKit.Gap, half = (w - CasingKit.Gap) * .5f;
            radius = CasingControls.Stepper(root, RadiusName, 0, y, half, Line, () => StepRadius(-1), () => StepRadius(1));
            threshold = CasingControls.Stepper(root, ThresholdName, half + CasingKit.Gap, y, half, Line, () => StepThreshold(-1), () => StepThreshold(1));
            y += Line + LineGap;
            mode = CasingControls.Switch(root, "SammelArt", 0, y, painted ? w : w - choiceWidth - CasingKit.Gap, Line, 2,
                index => Apply(CollectorRules.With(Config, CollectorRules.ModeField, index)));
            for (int i = 0; i < mode.Buttons.Length; i++) mode.Buttons[i].name = ModePrefix + i;
            if (!painted)
            {
                material = CasingControls.Dropdown(root, MaterialButton, w - choiceWidth, y, choiceWidth, Line, string.Empty, IconKit.Get(Icon.Gem));
                sample = material.Symbol;
            }
            material.Button.onClick.AddListener(OpenMaterials);
        }

        private void BuildControls(RectTransform glass, Sprite wheel, Sprite drone, Sprite chest)
        {
            const float dial = 86, symbol = 42, key = 20, droneWidth = 112, droneHeight = 63;
            var filter = CasingKit.Box(glass, Edge, ControlsTop, Cell, CellHeight, Color.clear);
            filter.name = MaterialButton;
            var left = filter.rectTransform;
            var knob = CasingKit.Picture(left, "Ventil", wheel, Half - dial * .5f, 9, dial, dial, Color.white);
            sample = CasingKit.Picture(left, "Probe", null, Half - symbol * .5f, 9 + (dial - symbol) * .5f, symbol, symbol, Color.white);
            var choice = CasingKit.Text(left, "Auswahl", 3, KeyY, Cell - 24, 22, 15, CasingKit.Readout, TextRole.Value, true, TextAlignmentOptions.Center);
            choice.enableAutoSizing = true;
            choice.fontSizeMin = 12;
            choice.fontSizeMax = 15;
            CasingKit.Picture(left, "Pfeil", CasingArt.Glyph(CasingGlyph.ChevronDown), Cell - 18, KeyY + 4, 14, 14, CasingKit.Readout);
            material = CasingControls.DiagramDropdown(filter, knob, null, null, choice);

            var power = CasingKit.Box(glass, Width * .5f - Half, ControlsTop, Cell, CellHeight, Color.clear);
            var middle = power.rectTransform;
            var craft = CasingKit.Picture(middle, "Drohne", drone, Half - droneWidth * .5f, 0, droneWidth, droneHeight, Color.white);
            drones = Readout(middle);
            drones.Bar = CasingGauges.Bar(middle, "Im Flug", 24, 66, Cell - 48, 6, 1, CasingKit.Readout);
            lamp = CasingKit.Lamp(middle, "Betrieb", 16, KeyY + 4);
            var toggle = CasingKit.Text(middle, "Schalten", 34, KeyY, Cell - 46, 22, 15, CasingKit.Cream, TextRole.Value, true, TextAlignmentOptions.Center);
            SwitchOnGlass(power, craft, toggle);

            var take = CasingKit.Box(glass, Width - Edge - Cell, ControlsTop, Cell, CellHeight, Color.clear);
            var right = take.rectTransform;
            var box = CasingKit.Picture(right, "Kiste", chest, Half - ChestW * .5f, 0, ChestW, ChestH, Color.white);
            stock = UiFaces.Container(right, "Kistenfüllung", Half - ViewW * .5f, ViewY, ViewW, ViewH);
            stock.Wall = 1;
            store = Readout(right);
            var collect = CasingKit.Text(right, "Entnehmen", 2, KeyY, Cell - key - 10, 22, 15, CasingKit.Cream, TextRole.Value, true, TextAlignmentOptions.Center);
            MainOnGlass(take, box, collect, UiGauges.KeyCap(right, "Taste", Cell - key - 4, KeyY + 1, key));
        }

        private static CasingStat Readout(RectTransform parent) => new CasingStat
        {
            Caption = CasingKit.Text(parent, "Name", 0, InfoY, Cell, 19, 13, CasingKit.Dim, TextRole.Caption, false, TextAlignmentOptions.Center),
            Value = CasingKit.Text(parent, "Wert", 0, InfoY + 19, Cell, 22, 16, CasingKit.Readout, TextRole.Value, true, TextAlignmentOptions.Center)
        };

        private Row MakeRow(RectTransform map, int index, float w)
        {
            const float check = 20, share = 46, claim = 16;
            float claimsX = w - MostClaims * (claim + 2) - 6, shareX = claimsX - share - 8, barX = HasMain ? 159 : 146;
            var row = new Row();
            row.Button = CasingControls.ListRow(scroll.content, RowPrefix + index, 0, index * RowHeight, w, RowHeight - 2, () => Toggle(index),
                ButtonVoice.None, scroll);
            var rect = (RectTransform)row.Button.transform;
            (row.Frame, row.Tick) = CasingControls.Check(rect, "Wahl", 8, (RowHeight - 2 - check) * .5f, check);
            float nameX = HasMain ? 62 : 38;
            if (HasMain)
            {
                row.Robot = CasingKit.Picture(rect, "Maschine", null, 31, 2, 28, 28, Color.white);
                row.Watch = row.Button.gameObject.AddComponent<PointerWatch>();
                row.Beacon = CasingKit.Picture(map, "Ortung", UiKit.Ring, 0, 0, Locator, Locator, CasingKit.Cream);
            }
            row.Title = CasingKit.Text(rect, "Name", nameX, 0, barX - nameX - 5, RowHeight - 2, 14, CasingKit.Cream, TextRole.Value, true);
            row.Fill = CasingGauges.Bar(rect, "Füllung", barX, (RowHeight - 2 - 8) * .5f, shareX - barX - 8, 8, 1, CasingKit.Readout);
            row.Share = CasingKit.Text(rect, "Zustand", shareX, 0, share, RowHeight - 2, 13, CasingKit.Cream, TextRole.Value, true,
                TextAlignmentOptions.MidlineRight);
            for (int i = 0; i < MostClaims; i++)
                // A drone at this box or on its way to it.
                row.Claims[i] = CasingKit.Picture(rect, "Drohne", IconKit.Get(Icon.Drone, CasingKit.Readout), claimsX + i * (claim + 2),
                    (RowHeight - 2 - claim) * .5f, claim, claim, Color.white);
            row.Dot = CasingKit.Picture(map, "Kistenpunkt", CasingArt.Light, 0, 0, DotSize, DotSize, CasingKit.LampOk);
            return row;
        }

        private Building Station => mining.Buildings.Ledger.Find(target.Id);
        private int[] Config => mining.ShownConfig(target.Id);
        private int Level => Station?.Level ?? 0;

        private void Apply(int[] config)
        {
            if (config == null) { mining.Notify(Localization.Text("collector.listFull")); return; }
            mining.ConfigureStorage(target.Id, config);
            window.Redraw();
        }

        private void StepRadius(int direction) => Apply(CollectorRules.With(Config, CollectorRules.RadiusField,
            Mathf.Clamp(CollectorRules.Radius(Config, Level) + direction * RadiusStep, RadiusStep, CollectorRules.RadiusOf(Level))));

        private void StepThreshold(int direction) => Apply(CollectorRules.With(Config, CollectorRules.ThresholdField,
            Mathf.Clamp(CollectorRules.Threshold(Config) + direction * ThresholdStep, 0, 100)));

        private void Toggle(int index)
        {
            int crate = rows[index].Crate;
            if (crate <= 0) return;
            bool on = !CollectorRules.Listed(Config, crate);
            UiSound.Toggle(on);
            Apply(CollectorRules.WithListed(Config, crate, on));
        }

        /// <summary>Everything, or exactly one material that a collection drone can carry.</summary>
        private void OpenMaterials()
        {
            var program = mining.Elevator ? mining.Elevator.Freight.Program : null;
            if (program == null || Station == null) return;
            int entries = 1;
            offered[0] = MaterialId.None;
            for (int i = 0; i < program.Materials.Count && entries < offered.Length; i++)
            {
                var id = program.Materials[i].Id;
                // CollectorRules.Valid rejects water. Keep the order of the remaining entries in the freight program.
                if (HarvestInventory.IsResource(id) && id != MaterialId.Water) offered[entries++] = id;
            }
            var now = CollectorRules.Material(Config);
            window.Pick.Open(Localization.Text("works.collector.material"), entries,
                index => index == 0 ? Localization.Text("dock.material.all") : offered[index].Name(),
                index => index == 0 ? IconKit.Get(Icon.Gem) : GameIcons.Material(offered[index]),
                index => offered[index] == now, TakeMaterial, true);
        }

        private void TakeMaterial(bool[] chosen, int count)
        {
            for (int i = 0; i < count; i++)
            {
                if (!chosen[i]) continue;
                Apply(CollectorRules.With(Config, CollectorRules.MaterialField, (int)offered[i]));
                return;
            }
        }

        /// <summary>Name of a robot box: robot class and number.</summary>
        public static string CrateName(int crate)
        {
            RobotBox.TryParse(crate, out var kind, out int robot);
            return Localization.Format("collector.crate", Localization.Text("collector.class." + (int)kind), robot);
        }

        /// <summary>The same, short enough for a row.</summary>
        private static string ShortName(int crate)
        {
            RobotBox.TryParse(crate, out var kind, out int robot);
            return Localization.Format("fleet.crate." + (int)kind, robot);
        }

        protected override void Fill()
        {
            var station = Station;
            if (station == null) return;
            if (revision != Localization.Revision)
            {
                revision = Localization.Revision;
                storeSeen = roomSeen = -1;
                foreach (var row in rows) row.PercentSeen = -1;
                drones.SetCaption(Localization.Text("works.drones"));
                store.SetCaption(Localization.Text("storage.head.stock"));
            }
            var config = Config;
            int level = station.Level, reach = CollectorRules.Radius(config, level), most = CollectorRules.RadiusOf(level), full = CollectorRules.Threshold(config);
            radius.Write(Localization.Format("collector.radius", reach));
            radius.Allow(reach > RadiusStep, reach < most);
            threshold.Write(Localization.Format("collector.threshold", full));
            threshold.Allow(full > 0, full < 100);
            ring.Set(reach / (float)most);
            stationIcon.sprite = GameIcons.Build(station.Entry.Id);
            var only = CollectorRules.Material(config);
            bool one = only != MaterialId.None;
            material.Write(one ? Localization.Format("dock.material", only.Name()) : Localization.Text("dock.material.all"));
            sample.sprite = one ? GameIcons.Material(only) : IconKit.Get(Icon.Gem);
            for (int i = 0; i < mode.Buttons.Length; i++) mode.SetText(i, Localization.Text("collector.mode." + i));
            mode.Set(CollectorRules.OnlyListed(config) ? 1 : 0);
            FillStore(station.Content);

            int away = CollectorRules.Away(mining.Buildings.Ledger.Collectors, station.Id), owned = CollectorRules.DronesOf(level);
            if (lamp) FlowFace.Signal(lamp, !mining.ShownSwitchedOff(station), station.Content.Free <= 0, away > 0);
            if (drones.Bar.Shape.Count != owned)
            {
                drones.Bar.Shape.Count = Mathf.Max(1, owned);
                drones.Bar.Shape.Thickness = owned > 1 ? 4 : 0;
            }
            drones.Set(Localization.Format("works.drones.value", away, owned, Mathf.RoundToInt(CollectorRules.SpeedOf(level))),
                away / (float)Mathf.Max(1, owned));

            int inReach = FillCrates(station, config, reach);
            heading.text = Localization.Format("collector.crates", inReach);
            FaceParts.Show(none, inReach == 0);
            none.text = Localization.Text("collector.noCrate");
        }

        /// <summary>What the drones have brought home so far.</summary>
        private void FillStore(HarvestInventory content)
        {
            if (content == null || content.Capacity <= 0) return;
            const long unit = HarvestInventory.CubicMetre;
            if (stock) UiFaces.Layers(stock, content);
            else FaceParts.Mix(storeMix, content);
            store.Value.color = content.Free <= 0 ? CasingKit.LampWarn : CasingKit.Cream;
            long held = content.Amount / unit, room = content.Capacity / unit;
            if (held == storeSeen && room == roomSeen) return;
            storeSeen = held;
            roomSeen = room;
            store.Set(Localization.Format("device.fill", held, room));
        }

        /// <summary>Rows and map dots of the boxes in the circle; returns how many there are.</summary>
        private int FillCrates(Building station, int[] config, int reach)
        {
            var pad = mining.Buildings.PadOf(station.Id);
            var crates = mining.Buildings.Crates;
            var collectors = mining.Buildings.Ledger.Collectors;
            int inReach = 0, used = 0;
            // Map axes on the ground around the pad: up is away from the planet's centre.
            Vector3 up = pad.HasValue ? pad.Value.normalized : Vector3.up;
            Vector3 east = Vector3.Cross(Mathf.Abs(up.y) < .95f ? Vector3.up : Vector3.right, up).normalized, north = Vector3.Cross(up, east);
            for (int i = 0; pad.HasValue && i < crates.Count; i++)
            {
                var crate = crates[i];
                if (!CollectorRules.InReach(pad.Value, crate, reach)) continue;
                inReach++;
                if (used >= Rows) continue;
                var row = rows[used++];
                row.Crate = crate.Key;
                FaceParts.Show(row.Button, true);
                FaceParts.Show(row.Dot, true);
                var hopper = crate.Hopper;
                float fill = hopper != null && hopper.Capacity > 0 ? (float)((double)hopper.Amount / hopper.Capacity) : 0;
                bool works = CollectorRules.Selected(config, crate.Key);
                row.Title.text = ShortName(crate.Key);
                row.Title.color = works ? CasingKit.Cream : CasingKit.Dim;
                CasingControls.SetCheck(row.Frame, row.Tick, works);
                int percent = Mathf.RoundToInt(fill * 100);
                if (percent != row.PercentSeen)
                {
                    row.PercentSeen = percent;
                    row.Share.text = Localization.Format("unit.percent", percent);
                }
                row.Fill.Set(fill);
                row.Fill.Shape.color = works ? CasingKit.Readout : UiKit.Steel;
                int claimed = CrateClaims.Claimed(collectors, crate.Key);
                for (int c = 0; c < MostClaims; c++) FaceParts.Show(row.Claims[c], c < claimed);

                Vector3 offset = crate.Local - pad.Value;
                var at = new Vector2(Vector3.Dot(offset, east), Vector3.Dot(offset, north)) / Mathf.Max(1, reach);
                float extent = HasMain ? Sweep * .5f - 4 : MapSize * .5f - 6;
                float middle = (HasMain ? Centre : MapAt + MapSize * .5f) - DotSize * .5f;
                at = Vector2.ClampMagnitude(at, 1) * (extent - DotSize * .5f);
                if (row.Robot)
                {
                    row.Robot.sprite = GameIcons.Build(crate.Class == RobotClass.Giant ? "giant" : crate.Class == RobotClass.Sweeper ? "sweeper" : "robot");
                    bool focused = row.Watch.Over || EventSystem.current && EventSystem.current.currentSelectedGameObject == row.Button.gameObject;
                    FaceParts.Show(row.Beacon, focused);
                    if (focused)
                    {
                        const float centre = Centre - Locator * .5f;
                        row.Beacon.rectTransform.anchoredPosition = new Vector2(centre + at.x, -centre + at.y);
                    }
                }
                row.Dot.rectTransform.anchoredPosition = new Vector2(middle + at.x, -middle + at.y);
                row.Dot.color = works ? CasingKit.LampOk : UiKit.Steel;
            }
            for (int i = used; i < Rows; i++)
            {
                rows[i].Crate = 0;
                FaceParts.Show(rows[i].Button, false);
                FaceParts.Show(rows[i].Dot, false);
                if (rows[i].Beacon) FaceParts.Show(rows[i].Beacon, false);
            }
            CasingControls.SetScrollHeight(scroll, used * RowHeight);
            return inReach;
        }
    }
}
