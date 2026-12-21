using PlanetHarvest.Buildings;
using PlanetHarvest.Mining;
using PlanetHarvest.Vehicles;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Settings of a cargo dock (part of the building window, ENTSCHEIDUNGEN.md #305): unload or load, one material or all,
    /// the vehicle on the pad with its hold and the dock's buffer as bars. Every change goes through
    /// <see cref="EarthMining.ConfigureStorage(int, int[])"/> (a guest asks the host).
    /// </summary>
    public sealed class DockPart : DevicePart
    {
        public const string PartName = "Frachtdock";
        public const string ModePrefix = "DockArt:", MaterialButton = "DockMaterial";
        private const int Modes = 2;
        private const float BarHeight = 22;

        private readonly Button[] modes = new Button[Modes];
        private readonly TextMeshProUGUI[] modeLabels = new TextMeshProUGUI[Modes];
        private Button material;
        private TextMeshProUGUI explain, materialLabel, vehicle, holdText, storeText, hint;
        private Image holdFill, storeFill;
        private float barWidth;

        protected override string ObjectName => PartName;
        public override GameObject First => modes[0].gameObject;

        protected override void Build(float w, float h)
        {
            float width = (w - 8) / Modes;
            for (int i = 0; i < Modes; i++)
            {
                var mode = (DockMode)i;
                (modes[i], modeLabels[i]) = Pill(root, ModePrefix + i, i * (width + 8), 0, width, 34, 15, () => Apply(DockRules.WithMode(Config, mode)));
            }
            explain = Text(root, "Erklärung", 4, 40, w - 8, 40, 12, UiKit.Muted, TextRole.Body);
            (material, materialLabel) = Pill(root, MaterialButton, 0, 86, w, 32, 14, NextMaterial);
            var panel = ScreenKit.Panel(root, "Fahrzeug", 0, 130, w, 176, 14).rectTransform;
            vehicle = Text(panel, "Name", 16, 8, w - 32, 28, 16, UiKit.Paper, TextRole.Heading, true);
            barWidth = w - 32;
            holdText = Text(panel, "Laderaum", 16, 42, w - 32, 22, 13, UiKit.Muted, TextRole.Value);
            holdFill = Bar(panel, 16, 66);
            storeText = Text(panel, "Puffer", 16, 98, w - 32, 22, 13, UiKit.Muted, TextRole.Value);
            storeFill = Bar(panel, 16, 122);
            hint = Text(root, "Hinweis", 4, 316, w - 8, 44, 12, UiKit.Muted, TextRole.Body);
        }

        private Image Bar(RectTransform parent, float x, float y)
        {
            var back = UiKit.Box(parent, x, y, barWidth, BarHeight, UiKit.DeepTile);
            back.name = "Balken";
            UiKit.Round(back, 8);
            var fill = UiKit.Box(back.rectTransform, 0, 0, barWidth, BarHeight, UiKit.Mint);
            fill.name = "Füllung";
            UiKit.Round(fill, 8);
            return fill;
        }

        private Building Dock => mining.Buildings.Ledger.Find(target.Id);
        private int[] Config => Dock?.Config;

        private void Apply(int[] config)
        {
            mining.ConfigureStorage(target.Id, config);
            window.Redraw();
        }

        /// <summary>All materials, then every material of the program in turn.</summary>
        private void NextMaterial()
        {
            var program = mining.Elevator ? mining.Elevator.Freight.Program : null;
            if (program == null) return;
            var current = DockRules.Material(Config);
            int at = -1;
            for (int i = 0; i < program.Materials.Count; i++) if (program.Materials[i].Id == current) at = i;
            var next = at + 1 < program.Materials.Count ? program.Materials[at + 1].Id : MaterialId.None;
            Apply(DockRules.WithMaterial(Config, next));
        }

        private void SetBar(Image fill, long amount, long capacity)
        {
            float share = capacity > 0 ? Mathf.Clamp01((float)((double)amount / capacity)) : 0;
            fill.rectTransform.sizeDelta = new Vector2(Mathf.Max(0, barWidth * share), BarHeight);
            fill.enabled = share > 0;
        }

        protected override void Fill()
        {
            var dock = Dock;
            if (dock == null) return;
            var mode = DockRules.Mode(dock.Config);
            for (int i = 0; i < Modes; i++)
            {
                modeLabels[i].text = Localization.Text("dock.mode." + i);
                ScreenKit.SetActive(modes[i], modeLabels[i], i == (int)mode);
            }
            explain.text = Localization.Text("dock.explain." + (int)mode);
            var only = DockRules.Material(dock.Config);
            materialLabel.text = only == MaterialId.None ? Localization.Text("dock.material.all") : Localization.Format("dock.material", only.Name());
            ScreenKit.SetActive(material, materialLabel, only != MaterialId.None);

            const long unit = HarvestInventory.CubicMetre;
            var content = dock.Content;
            storeText.text = Localization.Format("dock.store", content.Amount / unit, content.Capacity / unit);
            SetBar(storeFill, content.Amount, content.Capacity);
            if (mining.Buildings.TryDocked(dock, out var kind))
            {
                var hold = mining.Vehicles.Cargo(kind);
                vehicle.text = VehicleBay.Spec(kind).Name;
                holdText.text = Localization.Format("dock.hold", hold.Amount / unit, hold.Capacity / unit);
                SetBar(holdFill, hold.Amount, hold.Capacity);
            }
            else
            {
                vehicle.text = Localization.Text("dock.noVehicle");
                holdText.text = Localization.Text("dock.holdNone");
                SetBar(holdFill, 0, 1);
            }
            hint.text = Localization.Text("dock.hint");
        }
    }
}
