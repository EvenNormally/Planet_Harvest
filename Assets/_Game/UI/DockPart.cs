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
    /// and the transfer as a picture: the vehicle on the pad in a ring that runs down with the time left, the dock with its
    /// buffer, both with a bar by material, and dashes that run the way the material goes. Every change goes through
    /// <see cref="EarthMining.ConfigureStorage(int, int[])"/> (a guest asks the host).
    /// </summary>
    public sealed class DockPart : DevicePart
    {
        public const string PartName = "Frachtdock";
        public const string ModePrefix = "DockArt:", MaterialButton = "DockMaterial";
        private const int Modes = 2;
        private const float SideWidth = 156, RingSize = 84;

        private readonly Button[] modes = new Button[Modes];
        private readonly TextMeshProUGUI[] modeLabels = new TextMeshProUGUI[Modes];
        private Button material;
        private TextMeshProUGUI explain, materialLabel, vehicle, buffer, holdText, storeText, time, hint;
        private Image materialIcon, vehicleIcon, dockIcon;
        private Glide ring;
        private FlowDashes flow;
        private UiShape holdBar, storeBar;
        // The countdown ring measures against the longest time seen for this vehicle and this direction.
        private int countedDock, countedVehicle = -1, countedMode;
        private float longest;

        protected override string ObjectName => PartName;
        public override GameObject First => modes[0].gameObject;

        protected override void Build(float w, float h)
        {
            float width = (w - 8) / Modes;
            for (int i = 0; i < Modes; i++)
            {
                var mode = (DockMode)i;
                (modes[i], modeLabels[i]) = Pill(root, ModePrefix + i, i * (width + 8), 0, width, 30, 13, () => Apply(DockRules.WithMode(Config, mode)));
                var symbol = UiKit.Picture((RectTransform)modes[i].transform, "Symbol", IconKit.Get(i == 0 ? Icon.ActUnload : Icon.ActLoad), 10, 7, 16, 16);
                symbol.color = UiKit.Paper;
                modeLabels[i].rectTransform.anchoredPosition = new Vector2(30, -1);
                modeLabels[i].rectTransform.sizeDelta = new Vector2(width - 60, 28);
            }
            (material, materialLabel) = Pill(root, MaterialButton, 0, 38, w, 28, 12, NextMaterial);
            materialIcon = UiKit.Picture((RectTransform)material.transform, "Material", null, 10, 5, 18, 18);

            var panel = ScreenKit.Panel(root, "Fahrzeug", 0, 76, w, 186, 14).rectTransform;
            float right = w - 12 - SideWidth, centre = (SideWidth - RingSize) * .5f;
            ring = UiGauges.Ring(panel, "Restzeit-Ring", 12 + centre, 12, RingSize, UiKit.Orange, 6);
            vehicleIcon = UiKit.Picture(panel, "Fahrzeugbild", null, 12 + centre + 20, 32, RingSize - 40, RingSize - 40);
            dockIcon = UiKit.Picture(panel, "Dockbild", null, right + centre, 12, RingSize, RingSize);
            vehicle = Text(panel, "Name", 12, 104, SideWidth, 20, 13, UiKit.Paper, TextRole.Caption, true, TextAlignmentOptions.Center);
            buffer = Text(panel, "Puffername", right, 104, SideWidth, 20, 13, UiKit.Paper, TextRole.Caption, true, TextAlignmentOptions.Center);
            holdBar = UiGauges.Stack(panel, "Laderaumbalken", 12, 130, SideWidth, 12);
            storeBar = UiGauges.Stack(panel, "Pufferbalken", right, 130, SideWidth, 12);
            holdText = Text(panel, "Laderaum", 12, 148, SideWidth, 18, 12, UiKit.Muted, TextRole.Caption, false, TextAlignmentOptions.Center);
            storeText = Text(panel, "Puffer", right, 148, SideWidth, 18, 12, UiKit.Muted, TextRole.Caption, false, TextAlignmentOptions.Center);

            float gapX = 12 + SideWidth - centre + 6, gapWidth = right + centre - 6 - gapX;
            flow = UiGauges.Flow(panel, "Umladestrom", gapX, 44, gapWidth, 8, UiKit.Cyan, 8);
            // Mirrored about its middle when the dock loads the vehicle.
            var strip = (RectTransform)flow.transform;
            strip.pivot = new Vector2(.5f, 1);
            strip.anchoredPosition = new Vector2(gapX + gapWidth * .5f, -44);
            time = Text(panel, "Restzeit", gapX, 58, gapWidth, 22, 13, UiKit.Paper, TextRole.Caption, true, TextAlignmentOptions.Center);

            explain = Text(root, "Erklärung", 2, 272, w - 4, 48, 12, UiKit.Muted, TextRole.Body, false, TextAlignmentOptions.TopLeft);
            hint = Text(root, "Hinweis", 2, 326, w - 4, 64, 12, UiKit.Muted, TextRole.Body, false, TextAlignmentOptions.TopLeft);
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

        /// <summary>Bar of a store by material; a store that is not there is an empty track.</summary>
        private static void SetBar(UiShape bar, HarvestInventory store)
        {
            int part = 0;
            for (int m = 1; store != null && store.Capacity > 0 && m < HarvestInventory.MaterialSlots && part < UiShape.MaxParts; m++)
            {
                long amount = store.AmountOf((MaterialId)m);
                if (amount > 0) bar.SetPart(part++, (float)((double)amount / store.Capacity), IconKit.MaterialColor((MaterialId)m));
            }
            bar.TrimParts(part);
        }

        /// <summary>Seconds until the vehicle is empty or full (or the other side can take or give no more) at the dock's rate.</summary>
        private float Seconds(Building dock, HarvestInventory hold, DockMode mode)
        {
            var program = mining.Elevator.Freight.Program;
            var from = mode == DockMode.Unload ? hold : dock.Content;
            var to = mode == DockMode.Unload ? dock.Content : hold;
            long volume = 0;
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
                if (DockRules.Passes(program, dock.Config, (MaterialId)m)) volume += from.AmountOf((MaterialId)m);
            volume = System.Math.Min(volume, to.Free);
            return (float)((double)volume / HarvestInventory.CubicMetre / DockRules.Rate(dock.Level));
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
            var only = DockRules.Material(dock.Config);
            materialLabel.text = only == MaterialId.None ? Localization.Text("dock.material.all") : Localization.Format("dock.material", only.Name());
            materialIcon.enabled = only != MaterialId.None;
            if (only != MaterialId.None) materialIcon.sprite = GameIcons.Material(only);
            ScreenKit.SetActive(material, materialLabel, only != MaterialId.None);

            const long unit = HarvestInventory.CubicMetre;
            var content = dock.Content;
            dockIcon.sprite = GameIcons.Build(dock.Entry.Id);
            buffer.text = Localization.Text("fleet.buffer");
            storeText.text = Localization.Format("device.fill", content.Amount / unit, content.Capacity / unit);
            SetBar(storeBar, content);

            bool docked = mining.Buildings.TryDocked(dock, out var kind);
            var hold = docked ? mining.Vehicles.Cargo(kind) : null;
            vehicleIcon.sprite = IconKit.Get(docked ? WorkshopScreen.IconOf(kind) : Icon.StateQuestion);
            vehicleIcon.color = docked ? Color.white : (Color)UiKit.Steel;
            vehicle.text = docked ? VehicleBay.Spec(kind).Name : Localization.Text("fleet.noVehicle");
            vehicle.color = docked ? UiKit.Paper : UiKit.Muted;
            holdText.text = hold != null ? Localization.Format("device.fill", hold.Amount / unit, hold.Capacity / unit) : string.Empty;
            SetBar(holdBar, hold);
            FillTransfer(dock, hold, docked ? (int)kind : -1, mode);

            explain.text = Localization.Text("dock.explain." + (int)mode);
            hint.text = Localization.Text("dock.hint");
        }

        private void FillTransfer(Building dock, HarvestInventory hold, int kind, DockMode mode)
        {
            var program = mining.Elevator.Freight.Program;
            bool done = hold != null && DockRules.Done(dock, hold, program), blocked = hold != null && DockRules.Blocked(dock, hold, program);
            float seconds = hold != null ? Seconds(dock, hold, mode) : 0;
            bool runs = seconds > 0 && !dock.Paused;
            if (countedDock != dock.Id || countedVehicle != kind || countedMode != (int)mode || seconds <= 0) longest = 0;
            countedDock = dock.Id;
            countedVehicle = kind;
            countedMode = (int)mode;
            longest = Mathf.Max(longest, seconds);

            // Running: the time left. Finished: a full green ring. No vehicle or nothing to move: an empty one.
            ring.Set(seconds > 0 ? seconds / longest : done && !blocked ? 1 : 0);
            ring.Shape.color = seconds > 0 ? UiKit.Orange : UiKit.Mint;
            flow.Rate = runs ? 1.6f : 0;
            flow.Shape.color = runs ? UiKit.Cyan : blocked ? UiKit.Selection : UiKit.Steel;
            flow.transform.localScale = new Vector3(mode == DockMode.Load ? -1 : 1, 1, 1);
            if (hold == null) time.text = string.Empty;
            else if (dock.Paused) time.text = Localization.Text("fleet.paused");
            else if (runs) time.text = Localization.Format("fleet.seconds", Mathf.CeilToInt(seconds));
            else if (blocked) time.text = Localization.Text(mode == DockMode.Unload ? "fleet.bufferFull" : "fleet.bufferEmpty");
            else time.text = done ? Localization.Text("fleet.done") : string.Empty;
            time.color = blocked && !runs ? UiKit.Selection : runs || !done ? UiKit.Paper : UiKit.Mint;
        }
    }
}
