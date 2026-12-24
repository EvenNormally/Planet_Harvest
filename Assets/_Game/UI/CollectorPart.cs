using PlanetHarvest.Buildings;
using PlanetHarvest.Machines;
using PlanetHarvest.Mining;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Face of a collection drone station (part of the building window, ENTSCHEIDUNGEN.md #306): the circle as a map (the
    /// ring shows how much of the possible radius is used, the dots are the robot boxes in it), radius, threshold, one
    /// material or all, the drones as pips, the station's own store as a bar by material, every box or only the chosen ones,
    /// and the boxes as tiles with their fill; a click on a tile takes a box out or in. Every change goes through
    /// <see cref="EarthMining.ConfigureStorage(int, int[])"/> (a guest asks the host).
    /// </summary>
    public sealed class CollectorPart : DevicePart
    {
        public const string PartName = "Sammelbereich";
        public const string ModePrefix = "SammelArt:", RowPrefix = "SammelKiste:", MaterialButton = "SammelMaterial", RadiusName = "SammelRadius",
            ThresholdName = "SammelSchwelle";
        /// <summary>One tile per robot the planet can hold (5 precision robots, 4 sweepers, 6 giants).</summary>
        private const int Tiles = 15, PerLine = 3, RadiusStep = 10, ThresholdStep = 10, MostDrones = 6, MostClaims = 2;
        private const float MapSize = 128, DotSize = 9, StepperWidth = 256;

        private sealed class Tile
        {
            public int Crate;
            public Button Button;
            public TextMeshProUGUI Title, Share;
            public Glide Fill;
            public Image Dot;
            public readonly Image[] Claims = new Image[MostClaims];
        }

        private readonly Button[] modes = new Button[2];
        private readonly TextMeshProUGUI[] modeLabels = new TextMeshProUGUI[2];
        private readonly Tile[] tiles = new Tile[Tiles];
        private Image[] drones;
        private Image stationIcon, materialIcon;
        private Glide ring;
        private Button material;
        private TextMeshProUGUI radius, threshold, materialLabel, heading, legend, none, droneLabel, storeName, storeText;
        private UiShape storeBar;
        private Written storeSeen;

        protected override string ObjectName => PartName;
        public override GameObject First => modes[0].gameObject;

        protected override void Build(float w, float h)
        {
            const float station = 34;
            var settings = ScreenKit.Panel(root, "Einstellungen", 0, 0, w, 176, 14).rectTransform;
            ring = UiGauges.Ring(settings, "Umkreis", 10, 8, MapSize, UiKit.Cyan, 5);
            stationIcon = UiKit.Picture(settings, "Station", null, 10 + (MapSize - station) * .5f, 8 + (MapSize - station) * .5f, station, station);
            float x = w - StepperWidth - 10;
            radius = Stepper(settings, RadiusName, x, 8, direction => Apply(CollectorRules.With(Config, CollectorRules.RadiusField,
                Mathf.Clamp(CollectorRules.Radius(Config, Level) + direction * RadiusStep, RadiusStep, CollectorRules.RadiusOf(Level)))));
            threshold = Stepper(settings, ThresholdName, x, 40, direction => Apply(CollectorRules.With(Config, CollectorRules.ThresholdField,
                Mathf.Clamp(CollectorRules.Threshold(Config) + direction * ThresholdStep, 0, 100))));
            (material, materialLabel) = Pill(settings, MaterialButton, x, 72, StepperWidth, 28, 12, NextMaterial);
            materialIcon = UiKit.Picture((RectTransform)material.transform, "Material", null, 9, 5, 18, 18);
            drones = ScreenKit.Pips(settings, 16, 150, MostDrones, 16);
            droneLabel = Text(settings, "Drohnen", x, 104, StepperWidth, 20, 12, UiKit.Paper, TextRole.Caption);
            storeName = Text(settings, "Lager", x, 126, 90, 20, 12, UiKit.Cyan, TextRole.Caption, true);
            storeText = Text(settings, "Lagermenge", x + 94, 126, StepperWidth - 94, 20, 13, UiKit.Paper, TextRole.Caption, true, TextAlignmentOptions.MidlineRight);
            storeBar = UiGauges.Stack(settings, "Lagerbalken", x, 149, StepperWidth, 16);

            float half = (w - 8) * .5f;
            for (int i = 0; i < 2; i++)
            {
                int mode = i;
                (modes[i], modeLabels[i]) = Pill(root, ModePrefix + i, i * (half + 8), 182, half, 28, 12,
                    () => Apply(CollectorRules.With(Config, CollectorRules.ModeField, mode)));
            }
            heading = Text(root, "Kisten", 2, 213, 210, 16, 12, UiKit.Cyan, TextRole.Caption, true);
            legend = Text(root, "Legende", 214, 213, w - 216, 16, 11, UiKit.Muted, TextRole.Caption, false, TextAlignmentOptions.MidlineRight);
            const float tilesY = 232, gap = 5;
            float width = (w - gap * (PerLine - 1)) / PerLine, step = (h - tilesY + gap) / (Tiles / PerLine);
            for (int i = 0; i < Tiles; i++) tiles[i] = MakeTile(settings, i, i % PerLine * (width + gap), tilesY + i / PerLine * step, width, step - gap);
            none = Text(root, "KeineKiste", 2, tilesY + 2, w - 4, 50, 13, UiKit.Muted, TextRole.Body, false, TextAlignmentOptions.TopLeft);
        }

        private Tile MakeTile(RectTransform map, int index, float x, float y, float w, float h)
        {
            var tile = new Tile();
            (tile.Button, tile.Title) = Pill(root, RowPrefix + index, x, y, w, h, 12, () => Toggle(index));
            var box = (RectTransform)tile.Button.transform;
            UiText.Apply(tile.Title, TextRole.Caption, 12);
            tile.Title.name = "Name";
            tile.Title.alignment = TextAlignmentOptions.MidlineLeft;
            tile.Title.rectTransform.anchoredPosition = new Vector2(8, -1);
            tile.Title.rectTransform.sizeDelta = new Vector2(w - 50, 16);
            tile.Share = Text(box, "Zustand", w - 41, 1, 35, 16, 11, UiKit.Paper, TextRole.Caption, true, TextAlignmentOptions.MidlineRight);
            tile.Fill = UiGauges.Segments(box, "Füllung", 8, 18, w - 36, 5, 8, UiKit.Orange);
            for (int i = 0; i < MostClaims; i++)
            {
                // A drone at this box or on its way to it.
                var claim = tile.Claims[i] = UiKit.Box(box, w - 23 + i * 8, 18, 6, 6, UiKit.Cyan);
                claim.name = "Drohne";
                UiKit.Round(claim, 6);
            }
            tile.Dot = UiKit.Box(map, 0, 0, DotSize, DotSize, UiKit.Mint);
            tile.Dot.name = "Kistenpunkt";
            UiKit.Round(tile.Dot, 6);
            return tile;
        }

        /// <summary>"−  value  +" in one line; returns the value label.</summary>
        private static TextMeshProUGUI Stepper(RectTransform parent, string name, float x, float y, System.Action<int> step)
        {
            const float height = 28, button = 38;
            var box = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            box.SetParent(parent, false);
            box.anchorMin = box.anchorMax = box.pivot = new Vector2(0, 1);
            box.anchoredPosition = new Vector2(x, -y);
            box.sizeDelta = new Vector2(StepperWidth, height);
            var (_, down) = Pill(box, name + ":-", 0, 0, button, height, 14, () => step(-1));
            var (_, up) = Pill(box, name + ":+", StepperWidth - button, 0, button, height, 14, () => step(1));
            down.text = "−";
            up.text = "+";
            return Text(box, "Wert", button + 4, 0, StepperWidth - 2 * button - 8, height, 13, UiKit.Paper, TextRole.Value, true, TextAlignmentOptions.Center);
        }

        private Building Station => mining.Buildings.Ledger.Find(target.Id);
        /// <summary>What this guest asked the host for a moment ago: the next click builds on it (<see cref="AskedRules"/>).</summary>
        private readonly AskedRules asked = new AskedRules();
        private int[] Config => asked.Over(target.Id, Station?.Config, Time.unscaledTime);
        private int Level => Station?.Level ?? 0;

        private void Apply(int[] config)
        {
            if (config == null) { mining.Notify(Localization.Text("collector.listFull")); return; }
            if (mining.Crew && mining.Crew.IsGuest) asked.Ask(target.Id, config, Time.unscaledTime);
            mining.ConfigureStorage(target.Id, config);
            window.Redraw();
        }

        private void Toggle(int index)
        {
            int crate = tiles[index].Crate;
            if (crate > 0) Apply(CollectorRules.WithListed(Config, crate, !CollectorRules.Listed(Config, crate)));
        }

        private void NextMaterial()
        {
            var program = mining.Elevator ? mining.Elevator.Freight.Program : null;
            if (program == null) return;
            var current = CollectorRules.Material(Config);
            int at = -1;
            for (int i = 0; i < program.Materials.Count; i++) if (program.Materials[i].Id == current) at = i;
            var next = at + 1 < program.Materials.Count ? program.Materials[at + 1].Id : MaterialId.None;
            Apply(CollectorRules.With(Config, CollectorRules.MaterialField, (int)next));
        }

        /// <summary>Name of a robot box: robot class and number.</summary>
        public static string CrateName(int crate)
        {
            RobotBox.TryParse(crate, out var kind, out int robot);
            return Localization.Format("collector.crate", Localization.Text("collector.class." + (int)kind), robot);
        }

        /// <summary>The same, short enough for a tile.</summary>
        private static string ShortName(int crate)
        {
            RobotBox.TryParse(crate, out var kind, out int robot);
            return Localization.Format("fleet.crate." + (int)kind, robot);
        }

        private static void Switch(Component part, bool on)
        {
            if (part.gameObject.activeSelf != on) part.gameObject.SetActive(on);
        }

        protected override void Fill()
        {
            var station = Station;
            if (station == null) return;
            var config = station.Config;
            int level = station.Level, reach = CollectorRules.Radius(config, level);
            radius.text = Localization.Format("collector.radius", reach);
            threshold.text = Localization.Format("collector.threshold", CollectorRules.Threshold(config));
            ring.Set(reach / (float)CollectorRules.RadiusOf(level));
            stationIcon.sprite = GameIcons.Build(station.Entry.Id);
            var only = CollectorRules.Material(config);
            materialLabel.text = only == MaterialId.None ? Localization.Text("dock.material.all") : Localization.Format("dock.material", only.Name());
            materialIcon.enabled = only != MaterialId.None;
            if (only != MaterialId.None) materialIcon.sprite = GameIcons.Material(only);
            ScreenKit.SetActive(material, materialLabel, only != MaterialId.None);
            bool listed = CollectorRules.OnlyListed(config);
            for (int i = 0; i < 2; i++)
            {
                modeLabels[i].text = Localization.Text("collector.mode." + i);
                ScreenKit.SetActive(modes[i], modeLabels[i], (i == 1) == listed);
            }
            FillStore(station.Content);

            var collectors = mining.Buildings.Ledger.Collectors;
            int away = CollectorRules.Away(collectors, station.Id), owned = CollectorRules.DronesOf(level);
            for (int i = 0; i < MostDrones; i++) Switch(drones[i], i < owned);
            ScreenKit.SetPips(drones, away);
            droneLabel.text = Localization.Format("fleet.drones", away, owned, Mathf.RoundToInt(CollectorRules.SpeedOf(level)));

            int inReach = FillCrates(station, config, reach);
            heading.text = Localization.Format("collector.crates", inReach);
            legend.text = inReach > 0 ? Localization.Text("fleet.legend") : string.Empty;
            Switch(none, inReach == 0);
            none.text = Localization.Text("collector.noCrate");
        }

        /// <summary>What the drones have brought home so far.</summary>
        private void FillStore(HarvestInventory content)
        {
            if (content == null || content.Capacity <= 0) return;
            const long unit = HarvestInventory.CubicMetre;
            int part = 0;
            for (int m = 1; m < HarvestInventory.MaterialSlots && part < UiShape.MaxParts; m++)
            {
                long amount = content.AmountOf((MaterialId)m);
                if (amount > 0) storeBar.SetPart(part++, (float)((double)amount / content.Capacity), IconKit.MaterialColor((MaterialId)m));
            }
            storeBar.TrimParts(part);
            storeText.color = content.Free <= 0 ? UiKit.Selection : UiKit.Paper;
            if (!storeSeen.Changed(content.Amount / unit, content.Capacity)) return;
            storeName.text = Localization.Text("storage.head.stock");
            storeText.text = Localization.Format("device.fill", content.Amount / unit, content.Capacity / unit);
        }

        /// <summary>Tiles and map dots of the boxes in the circle; returns how many there are.</summary>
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
                if (used >= Tiles) continue;
                var tile = tiles[used++];
                tile.Crate = crate.Key;
                Switch(tile.Button, true);
                Switch(tile.Dot, true);
                var hopper = crate.Hopper;
                float fill = hopper != null && hopper.Capacity > 0 ? (float)((double)hopper.Amount / hopper.Capacity) : 0;
                bool works = CollectorRules.Selected(config, crate.Key);
                tile.Title.text = ShortName(crate.Key);
                ScreenKit.SetActive(tile.Button, tile.Title, works);
                tile.Title.color = works ? UiKit.Paper : UiKit.Muted;
                tile.Share.text = Localization.Format("unit.percent", Mathf.RoundToInt(fill * 100));
                tile.Fill.Set(fill);
                tile.Fill.Shape.color = works ? UiKit.Orange : UiKit.Steel;
                int claimed = CrateClaims.Claimed(collectors, crate.Key);
                for (int c = 0; c < MostClaims; c++) Switch(tile.Claims[c], c < claimed);

                Vector3 offset = crate.Local - pad.Value;
                var at = new Vector2(Vector3.Dot(offset, east), Vector3.Dot(offset, north)) / Mathf.Max(1, reach);
                at = Vector2.ClampMagnitude(at, 1) * (MapSize * .5f - 4 - DotSize * .5f);
                tile.Dot.rectTransform.anchoredPosition = new Vector2(10 + (MapSize - DotSize) * .5f + at.x, -(8 + (MapSize - DotSize) * .5f) + at.y);
                tile.Dot.color = works ? UiKit.Mint : UiKit.Steel;
            }
            for (int i = used; i < Tiles; i++)
            {
                tiles[i].Crate = 0;
                Switch(tiles[i].Button, false);
                Switch(tiles[i].Dot, false);
            }
            return inReach;
        }
    }
}
