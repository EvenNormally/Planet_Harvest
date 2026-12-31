using PlanetHarvest.Buildings;
using PlanetHarvest.Mining;
using PlanetHarvest.Vehicles;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Face of a cargo dock (part of the building window, ENTSCHEIDUNGEN.md #305, #594 ff.). On its glass the transfer as a
    /// picture: the vehicle on the pad in a ring that runs down with the time left, the dock beside it, under each its hold
    /// or buffer as a vessel with material layers, and between them a pipe that runs the way the material goes. Below:
    /// unload or load, and the material it moves (a page of the window lists them). Every change goes through
    /// <see cref="EarthMining.ConfigureStorage(int, int[])"/> (a guest asks the host).
    /// </summary>
    public sealed class DockPart : DevicePart
    {
        public const string PartName = "Frachtdock";
        public const string ModePrefix = "DockArt:", MaterialButton = "DockMaterial";
        private const int Modes = 2;
        private const float Width = 560, GlassHeight = 216, RowY = GlassHeight + CasingKit.Gap, ModeWidth = 264;
        private const float SideWidth = 172, RingSize = 74, LeftX = 12, RightX = Width - 12 - SideWidth, VesselY = 104, VesselHeight = 80;

        private CasingSwitch modes;
        private CasingDropdown material;
        private TextMeshProUGUI vehicle, buffer, holdText, storeText, time;
        private Image vehicleIcon, dockIcon, direction;
        private Glide ring;
        private CasingFlow pipe, flow;
        private Vessel hold, store;
        private Written holdSeen, storeSeen, materialNamed;
        /// <summary>Materials the open page offers, after "all".</summary>
        private readonly MaterialId[] offered = new MaterialId[HarvestInventory.MaterialSlots];
        // The countdown ring measures against the longest time seen for this vehicle and this direction.
        private int countedDock, countedVehicle = -1, countedMode;
        private float longest;

        protected override string ObjectName => PartName;
        public override Vector2 Size => new Vector2(Width, RowY + CasingKit.Row);
        public override bool Glazed => false;
        public override GameObject First => modes.Buttons[0].gameObject;

        protected override void Build(float w, float h)
        {
            var glass = CasingKit.Pane(root, "Glas", 0, 0, w, GlassHeight).rectTransform;
            const float centre = (SideWidth - RingSize) * .5f, picture = RingSize - 34, flowY = VesselY + VesselHeight * .5f, textY = VesselY + VesselHeight + 5;
            Vector2 left = new Vector2(LeftX + SideWidth - 3, flowY), right = new Vector2(RightX + 3, flowY);
            pipe = FlowFace.Route(glass, "Rohr", CasingKit.Track, false, 16, left, right);
            flow = FlowFace.Route(glass, "Umladestrom", CasingKit.Readout, true, 6, left, right);
            direction = CasingGauges.Node(glass, "Richtung", w * .5f - 19, flowY - 19, 38, CasingArt.Glyph(CasingGlyph.ChevronRight));
            // Turned about its middle when the dock loads the vehicle.
            var turn = direction.rectTransform;
            turn.anchoredPosition += new Vector2(turn.sizeDelta.x * .5f, -turn.sizeDelta.y * .5f);
            turn.pivot = new Vector2(.5f, .5f);

            ring = UiGauges.Ring(glass, "Restzeit-Ring", LeftX + centre, 8, RingSize, CasingKit.Readout, 6);
            vehicleIcon = CasingKit.Picture(glass, "Fahrzeugbild", null, LeftX + centre + 17, 25, picture, picture, Color.white);
            dockIcon = CasingKit.Picture(glass, "Dockbild", null, RightX + centre, 8, RingSize, RingSize, Color.white);
            vehicle = CasingKit.Text(glass, "Name", LeftX, 83, SideWidth, 19, 14, CasingKit.Cream, TextRole.Caption, true, TextAlignmentOptions.Center);
            buffer = CasingKit.Text(glass, "Puffername", RightX, 83, SideWidth, 19, 14, CasingKit.Cream, TextRole.Caption, true, TextAlignmentOptions.Center);
            hold = UiFaces.Container(glass, "Laderaumbalken", LeftX, VesselY, SideWidth, VesselHeight);
            store = UiFaces.Container(glass, "Pufferbalken", RightX, VesselY, SideWidth, VesselHeight);
            holdText = CasingKit.Text(glass, "Laderaum", LeftX, textY, SideWidth, 20, 15, CasingKit.Readout, TextRole.Caption, true, TextAlignmentOptions.Center);
            storeText = CasingKit.Text(glass, "Puffer", RightX, textY, SideWidth, 20, 15, CasingKit.Readout, TextRole.Caption, true, TextAlignmentOptions.Center);
            const float gap = LeftX + SideWidth + 4;
            time = CasingKit.Text(glass, "Restzeit", gap, 30, Width - 2 * gap, 32, 24, CasingKit.Cream, TextRole.Caption, true, TextAlignmentOptions.Center);

            modes = CasingControls.Switch(root, "Dockart", 0, RowY, ModeWidth, CasingKit.Row, Modes, at => Apply(DockRules.WithMode(Config, (DockMode)at)));
            for (int i = 0; i < Modes; i++) modes.Buttons[i].name = ModePrefix + i;
            // More materials than a list holds: the row opens the page of the window instead of one.
            material = CasingControls.Dropdown(root, MaterialButton, ModeWidth + CasingKit.Gap, RowY, w - ModeWidth - CasingKit.Gap, CasingKit.Row,
                Localization.Text("dock.cargo"));
            material.Button.onClick.AddListener(OpenMaterials);
        }

        private Building Dock => mining.Buildings.Ledger.Find(target.Id);
        private int[] Config => mining.ShownConfig(target.Id);

        private void Apply(int[] config)
        {
            mining.ConfigureStorage(target.Id, config);
            window.Redraw();
        }

        /// <summary>All materials, or one of the program (a dock never moves water).</summary>
        private void OpenMaterials()
        {
            var program = mining.Elevator ? mining.Elevator.Freight.Program : null;
            if (program == null) return;
            int count = 0;
            offered[count++] = MaterialId.None;
            for (int i = 0; i < program.Materials.Count && count < offered.Length; i++)
            {
                var id = program.Materials[i].Id;
                if (HarvestInventory.IsResource(id) && id != MaterialId.Water) offered[count++] = id;
            }
            var now = DockRules.Material(Config);
            window.Pick.Open(Localization.Text("storage.head.choose"), count, i => MaterialText(offered[i]),
                i => offered[i] == MaterialId.None ? IconKit.Get(Icon.ActList) : GameIcons.Material(offered[i]), i => offered[i] == now, TakeMaterial, true);
        }

        private void TakeMaterial(bool[] states, int count)
        {
            for (int i = 0; i < count; i++)
            {
                if (!states[i]) continue;
                if (offered[i] != DockRules.Material(Config)) Apply(DockRules.WithMaterial(Config, offered[i]));
                return;
            }
        }

        private static string MaterialText(MaterialId id) => id == MaterialId.None ? Localization.Text("dock.all") : id.Name();

        /// <summary>Layers and volume of a store; one that is not there (no vehicle) is an empty vessel without a number.</summary>
        private static void SetStore(Vessel vessel, TextMeshProUGUI label, ref Written seen, HarvestInventory content)
        {
            const long unit = HarvestInventory.CubicMetre;
            UiFaces.Layers(vessel, content);
            if (!seen.Changed(content != null ? content.Amount / unit : -1, content != null ? content.Capacity : 0)) return;
            label.text = content != null ? Localization.Format("device.fill", content.Amount / unit, content.Capacity / unit) : string.Empty;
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
            var mode = DockRules.Mode(Config);
            for (int i = 0; i < Modes; i++) modes.SetText(i, Localization.Text("dock.mode." + i));
            modes.Set((int)mode);
            if (materialNamed.Changed(0)) FlowFace.Name(material, Localization.Text("dock.cargo"));
            material.Write(MaterialText(DockRules.Material(Config)));

            dockIcon.sprite = GameIcons.Build(dock.Entry.Id);
            FlowFace.Write(buffer, Localization.Text("fleet.buffer"));
            SetStore(store, storeText, ref storeSeen, dock.Content);

            bool docked = mining.Buildings.TryDocked(dock, out var kind);
            var cargo = docked ? mining.Vehicles.Cargo(kind) : null;
            vehicleIcon.sprite = docked ? GameIcons.VehiclePicture(kind) : IconKit.Get(Icon.StateQuestion);
            vehicleIcon.color = docked ? Color.white : (Color)CasingKit.GlassLine;
            FlowFace.Write(vehicle, docked ? VehicleBay.Spec(kind).Name : Localization.Text("fleet.noVehicle"));
            vehicle.color = docked ? CasingKit.Cream : CasingKit.Dim;
            SetStore(hold, holdText, ref holdSeen, cargo);
            FillTransfer(dock, cargo, docked ? (int)kind : -1, mode);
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
            ring.Shape.color = seconds > 0 ? CasingKit.Readout : CasingKit.LampOk;
            FlowFace.Run(pipe, flow, hold != null, runs);
            bool loads = mode == DockMode.Load;
            flow.Shape.SetPoint(0, (loads ? RightX + 3 : LeftX + SideWidth - 3) / Width, (VesselY + VesselHeight * .5f) / GlassHeight);
            flow.Shape.SetPoint(1, (loads ? LeftX + SideWidth - 3 : RightX + 3) / Width, (VesselY + VesselHeight * .5f) / GlassHeight);
            direction.rectTransform.localRotation = Quaternion.Euler(0, 0, loads ? 180 : 0);
            direction.color = runs ? CasingKit.Readout : blocked ? CasingKit.LampWarn : CasingKit.Dim;

            string text = string.Empty;
            if (hold != null)
                text = dock.Paused ? Localization.Text("fleet.paused")
                    : runs ? Localization.Format("fleet.seconds", Mathf.CeilToInt(seconds))
                    : blocked ? Localization.Text(mode == DockMode.Unload ? "fleet.bufferFull" : "fleet.bufferEmpty")
                    : done ? Localization.Text("fleet.done") : string.Empty;
            FlowFace.Write(time, text);
            time.color = blocked && !runs ? CasingKit.LampWarn : runs || !done ? CasingKit.Cream : CasingKit.LampOk;
        }
    }
}
