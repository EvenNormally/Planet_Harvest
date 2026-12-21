using System.Collections.Generic;
using PlanetHarvest.Buildings;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Rules of a store (part of the building window, ENTSCHEIDUNGEN.md #297): page "materials" with allowed, stock, minimum
    /// and maximum per material (a silo chooses its one material there), page "ports" with mode, priority, limit per minute
    /// and fill level per outlet and on/off, priority and limit per arriving chain. Every change goes through
    /// <see cref="EarthMining.ConfigureStorage(int, int[])"/> (a guest asks the host).
    /// </summary>
    public sealed class StoragePart : DevicePart
    {
        public const string PartName = "Lagerregeln";
        public const string PagePrefix = "Lagerseite:", MaterialPrefix = "LagerMaterial:", MinPrefix = "LagerMindest:", MaxPrefix = "LagerHöchst:",
            OutletPrefix = "LagerAusgang:", InletPrefix = "LagerEingang:";
        private const int Rows = HarvestInventory.MaterialSlots - 1, Ports = StorageRules.MaxPorts;
        private const float ListY = 38, HeadHeight = 22;

        /// <summary>A value between − and + (also used by the sorter and merger rules).</summary>
        internal sealed class Stepper
        {
            public GameObject Root;
            public TextMeshProUGUI Value;
        }

        private sealed class MaterialRow
        {
            public RectTransform Box;
            public MaterialId Material;
            public Button Allowed;
            public TextMeshProUGUI Name, Stock;
            public Stepper Min, Max;
        }

        private sealed class PortRow
        {
            public RectTransform Box;
            public int Line;
            public TextMeshProUGUI Title, State, ModeLabel, PriorityLabel, FillLabel;
            public Button Mode, Priority, Fill;
            public Stepper Rate;
        }

        private readonly MaterialRow[] materials = new MaterialRow[Rows];
        private readonly PortRow[] outlets = new PortRow[Ports], inlets = new PortRow[Ports];
        private readonly List<int> arriving = new List<int>(Ports);
        private RectTransform materialPage, portPage;
        private Button materialTab, portTab;
        private TextMeshProUGUI materialTabLabel, portTabLabel, hint, headMaterial, headStock, headMin, headMax, headOut, headIn, noInlet;
        private bool showPorts;

        protected override string ObjectName => PartName;
        public override GameObject First => materialTab.gameObject;

        // ------------------------------------------------------------------ building the part

        protected override void Build(float w, float h)
        {
            (materialTab, materialTabLabel) = Pill(root, PagePrefix + 0, 0, 0, 130, 28, 12, () => Page(false));
            (portTab, portTabLabel) = Pill(root, PagePrefix + 1, 138, 0, 130, 28, 12, () => Page(true));
            hint = Text(root, "Hinweis", 280, 0, w - 284, 30, 12, UiKit.Muted, TextRole.Body);
            materialPage = PageRoot("Materialien", w, h);
            portPage = PageRoot("Anschlüsse", w, h);

            headMaterial = Text(materialPage, "KopfMaterial", 12, 0, 170, HeadHeight, 12, UiKit.Cyan, TextRole.Heading, true);
            headStock = Text(materialPage, "KopfBestand", 196, 0, 90, HeadHeight, 12, UiKit.Cyan, TextRole.Heading, true, TextAlignmentOptions.MidlineRight);
            headMin = Text(materialPage, "KopfMindest", 306, 0, 180, HeadHeight, 12, UiKit.Cyan, TextRole.Heading, true, TextAlignmentOptions.Center);
            headMax = Text(materialPage, "KopfHöchst", 506, 0, 180, HeadHeight, 12, UiKit.Cyan, TextRole.Heading, true, TextAlignmentOptions.Center);
            float step = Mathf.Min(32, (h - ListY - HeadHeight - 2) / Rows);
            for (int i = 0; i < Rows; i++)
            {
                int index = i;
                var row = new MaterialRow { Box = ScreenKit.Panel(materialPage, "Zeile", 0, HeadHeight + 2 + i * step, w, step - 3, 10).rectTransform };
                float inner = step - 3;
                (row.Allowed, row.Name) = Pill(row.Box, MaterialPrefix + i, 6, 2, 178, inner - 4, 11, () => Toggle(index));
                row.Stock = Text(row.Box, "Bestand", 196, 0, 90, inner, 12, UiKit.Paper, TextRole.Value, true, TextAlignmentOptions.MidlineRight);
                row.Min = MakeStepper(row.Box, MinPrefix + i, 306, inner, direction => Stock(index, direction, true));
                row.Max = MakeStepper(row.Box, MaxPrefix + i, 506, inner, direction => Stock(index, direction, false));
                materials[i] = row;
            }

            headOut = Text(portPage, "KopfAusgänge", 12, 0, w - 24, HeadHeight, 12, UiKit.Cyan, TextRole.Heading, true);
            const float portStep = 46;
            float inletY = HeadHeight + 2 + Ports * portStep + 6;
            headIn = Text(portPage, "KopfEingänge", 12, inletY, w - 24, HeadHeight, 12, UiKit.Cyan, TextRole.Heading, true);
            noInlet = Text(portPage, "KeinEingang", 12, inletY + HeadHeight + 4, w - 24, 26, 12, UiKit.Muted, TextRole.Body);
            for (int i = 0; i < Ports; i++)
            {
                outlets[i] = MakePort(OutletPrefix + i, HeadHeight + 2 + i * portStep, w, portStep - 5, i, true);
                inlets[i] = MakePort(InletPrefix + i, inletY + HeadHeight + 2 + i * portStep, w, portStep - 5, i, false);
            }
        }

        private RectTransform PageRoot(string name, float w, float h)
        {
            var page = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            page.SetParent(root, false);
            page.anchorMin = page.anchorMax = page.pivot = new Vector2(0, 1);
            page.anchoredPosition = new Vector2(0, -ListY);
            page.sizeDelta = new Vector2(w, h - ListY);
            return page;
        }

        internal static Stepper MakeStepper(RectTransform parent, string name, float x, float h, System.Action<int> step)
        {
            var box = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            box.SetParent(parent, false);
            box.anchorMin = box.anchorMax = box.pivot = new Vector2(0, 1);
            box.anchoredPosition = new Vector2(x, 0);
            box.sizeDelta = new Vector2(180, h);
            float size = Mathf.Min(26, h - 4), y = (h - size) * .5f;
            var (_, down) = Pill(box, name + ":-", 0, y, 34, size, 14, () => step(-1));
            var (_, up) = Pill(box, name + ":+", 146, y, 34, size, 14, () => step(1));
            down.text = "−";
            up.text = "+";
            return new Stepper { Root = box.gameObject, Value = Text(box, "Wert", 36, 0, 108, h, 12, UiKit.Paper, TextRole.Value, true, TextAlignmentOptions.Center) };
        }

        private PortRow MakePort(string name, float y, float w, float h, int index, bool outlet)
        {
            var row = new PortRow { Box = ScreenKit.Panel(portPage, name, 0, y, w, h, 12).rectTransform };
            if (outlet) UiKit.Box(row.Box, 0, 0, 7, h, BuildingModels.OutletColor(index)).name = "Farbe";
            row.Title = Text(row.Box, "Name", 16, 2, 150, h * .5f, 13, UiKit.Paper, TextRole.Heading, true);
            row.Title.overflowMode = TextOverflowModes.Truncate;
            row.State = Text(row.Box, "Zustand", 16, h * .5f - 1, 150, h * .5f, 11, UiKit.Muted, TextRole.Body);
            row.State.overflowMode = TextOverflowModes.Truncate;
            float py = (h - 28) * .5f;
            (row.Mode, row.ModeLabel) = Pill(row.Box, name + ":Art", 172, py, 100, 28, 12, () => Mode(index, outlet));
            (row.Priority, row.PriorityLabel) = Pill(row.Box, name + ":Vorrang", 278, py, 96, 28, 12, () => Priority(index, outlet));
            row.Rate = MakeStepper(row.Box, name + ":Rate", 384, h, direction => Rate(index, outlet, direction));
            if (outlet) (row.Fill, row.FillLabel) = Pill(row.Box, name + ":Füllstand", 574, py, 118, 28, 12, () => Fill(index));
            return row;
        }

        // ------------------------------------------------------------------ changes

        private Building Store => mining.Buildings.Ledger.Find(target.Id);

        private void Page(bool ports)
        {
            showPorts = ports;
            window.Redraw();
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
            Apply(store.Kind == BuildingKind.Silo ? StorageRules.WithOnly(store.Config, StorageRules.Only(store.Config) == material ? MaterialId.None : material)
                : StorageRules.WithAllowed(store.Config, material, !StorageRules.Allowed(store.Config, material)));
        }

        private void Stock(int index, int direction, bool min)
        {
            var store = Store;
            var material = materials[index].Material;
            if (store == null || material == MaterialId.None) return;
            int capacity = (int)(store.Content.Capacity / HarvestInventory.CubicMetre);
            int value = StorageRules.StepOf(StorageRules.StockSteps, min ? StorageRules.Min(store.Config, material) : StorageRules.Max(store.Config, material), direction);
            value = Mathf.Min(value, capacity);
            Apply(min ? StorageRules.WithMin(store.Config, material, value) : StorageRules.WithMax(store.Config, material, value));
        }

        private void Outlet(int outlet, OutletMode mode, int priority, int rate, int fill) =>
            Apply(StorageRules.WithOutlet(Store.Config, outlet, mode, priority, rate, fill));

        private void Inlet(int index, bool on, int priority, int rate)
        {
            if (inlets[index].Line > 0) Apply(StorageRules.WithInlet(Store.Config, inlets[index].Line, on, priority, rate, arriving));
        }

        private void Mode(int index, bool outlet)
        {
            var c = Store?.Config;
            if (outlet)
                Outlet(index, (OutletMode)(((int)StorageRules.Mode(c, index) + 1) % 3), StorageRules.OutletPriority(c, index), StorageRules.OutletRate(c, index),
                    StorageRules.OutletFill(c, index));
            else
                Inlet(index, !StorageRules.InletOn(c, inlets[index].Line), StorageRules.InletPriority(c, inlets[index].Line), StorageRules.InletRate(c, inlets[index].Line));
        }

        private void Priority(int index, bool outlet)
        {
            var c = Store?.Config;
            int now = outlet ? StorageRules.OutletPriority(c, index) : StorageRules.InletPriority(c, inlets[index].Line);
            int next = now % StorageRules.LowestPriority + 1;
            if (outlet) Outlet(index, StorageRules.Mode(c, index), next, StorageRules.OutletRate(c, index), StorageRules.OutletFill(c, index));
            else Inlet(index, StorageRules.InletOn(c, inlets[index].Line), next, StorageRules.InletRate(c, inlets[index].Line));
        }

        private void Rate(int index, bool outlet, int direction)
        {
            var c = Store?.Config;
            int now = outlet ? StorageRules.OutletRate(c, index) : StorageRules.InletRate(c, inlets[index].Line);
            int next = StorageRules.StepOf(StorageRules.RateSteps, now, direction);
            if (outlet) Outlet(index, StorageRules.Mode(c, index), StorageRules.OutletPriority(c, index), next, StorageRules.OutletFill(c, index));
            else Inlet(index, StorageRules.InletOn(c, inlets[index].Line), StorageRules.InletPriority(c, inlets[index].Line), next);
        }

        private void Fill(int index)
        {
            var c = Store?.Config;
            int now = StorageRules.OutletFill(c, index), next = StorageRules.StepOf(StorageRules.FillSteps, now, 1);
            Outlet(index, StorageRules.Mode(c, index), StorageRules.OutletPriority(c, index), StorageRules.OutletRate(c, index), next == now ? 0 : next);
        }

        // ------------------------------------------------------------------ texts

        protected override void Fill()
        {
            var store = Store;
            if (store == null) return;
            materialTabLabel.text = Localization.Text("storage.page.materials");
            portTabLabel.text = Localization.Text("storage.page.ports");
            ScreenKit.SetActive(materialTab, materialTabLabel, !showPorts);
            ScreenKit.SetActive(portTab, portTabLabel, showPorts);
            hint.text = Localization.Text(showPorts ? "storage.hint.ports" : store.Kind == BuildingKind.Silo ? "storage.hint.silo" : "storage.hint.materials");
            if (materialPage.gameObject.activeSelf == showPorts) materialPage.gameObject.SetActive(!showPorts);
            if (portPage.gameObject.activeSelf != showPorts) portPage.gameObject.SetActive(showPorts);
            if (showPorts) FillPorts(store);
            else FillMaterials(store);
        }

        private void FillMaterials(Building store)
        {
            headMaterial.text = Localization.Text(store.Kind == BuildingKind.Silo ? "storage.head.choose" : "storage.head.allowed");
            headStock.text = Localization.Text("storage.head.stock");
            headMin.text = Localization.Text("storage.head.min");
            headMax.text = Localization.Text("storage.head.max");
            var program = mining.Elevator.Freight.Program.Materials;
            int used = 0;
            for (int i = 0; i < program.Count && used < Rows; i++)
            {
                var material = program[i].Id;
                if (!HarvestInventory.IsResource(material) || material == MaterialId.Water) continue;
                var row = materials[used++];
                row.Material = material;
                Show(row.Box, true);
                bool silo = store.Kind == BuildingKind.Silo;
                bool on = silo ? StorageRules.Only(store.Config) == material : StorageRules.Allowed(store.Config, material);
                row.Name.text = material.Name();
                ScreenKit.SetActive(row.Allowed, row.Name, on);
                row.Stock.text = Localization.Format("storage.volume", store.Content.AmountOf(material) / HarvestInventory.CubicMetre);
                int min = StorageRules.Min(store.Config, material), max = StorageRules.Max(store.Config, material);
                if (row.Min.Root.activeSelf != on) row.Min.Root.SetActive(on);
                if (row.Max.Root.activeSelf != on) row.Max.Root.SetActive(on);
                row.Min.Value.text = min == 0 ? Localization.Text("storage.none") : Localization.Format("storage.volume", min);
                row.Max.Value.text = max == 0 ? Localization.Text("storage.none") : Localization.Format("storage.volume", max);
            }
            for (int i = used; i < Rows; i++)
            {
                materials[i].Material = MaterialId.None;
                Show(materials[i].Box, false);
            }
        }

        private void FillPorts(Building store)
        {
            int count = StorageRules.Outputs(store.Kind, store.Level), inputs = StorageRules.Inputs(store.Kind, store.Level);
            var config = store.Config;
            headOut.text = Localization.Format("storage.head.outlets", count);
            headIn.text = Localization.Format("storage.head.inlets", inputs);
            for (int o = 0; o < Ports; o++)
            {
                var row = outlets[o];
                Show(row.Box, o < count);
                if (o >= count) continue;
                int chains = mining.Beams ? mining.Beams.LinkCount(new BeamLinkRef(BeamDevice.Building, store.Id, o)) : 0;
                var mode = StorageRules.Mode(config, o);
                row.Title.text = Localization.Format("sorter.outlet", (char)('A' + o));
                row.State.text = chains > 0 ? Measured(store.Outflow.Rate(o + 1, Time.time)) : Localization.Text("sorter.noChain");
                row.ModeLabel.text = Localization.Text("storage.mode." + (int)mode);
                ScreenKit.SetActive(row.Mode, row.ModeLabel, mode != OutletMode.Off);
                row.PriorityLabel.text = Localization.Format("storage.priority", StorageRules.OutletPriority(config, o));
                row.Rate.Value.text = RateText(StorageRules.OutletRate(config, o));
                int fill = StorageRules.OutletFill(config, o);
                row.FillLabel.text = fill == 0 ? Localization.Text("storage.fillAlways") : Localization.Format("storage.fillFrom", fill);
            }
            arriving.Clear();
            var lines = mining.Beams ? mining.Beams.Lines : null;
            for (int l = 0; lines != null && l < lines.Count; l++)
            {
                if (lines[l].EndpointId != store.Id || arriving.Count >= Ports) continue;
                var row = inlets[arriving.Count];
                int line = row.Line = lines[l].Id;
                arriving.Add(line);
                bool on = StorageRules.InletOn(config, line);
                Show(row.Box, true);
                row.Title.text = DeviceLinks.LineName(mining, lines[l]);
                row.State.text = on ? Measured(store.Inflow.Rate(line, Time.time)) : Localization.Text("storage.inlet.off");
                row.ModeLabel.text = Localization.Text(on ? "storage.on" : "storage.off");
                ScreenKit.SetActive(row.Mode, row.ModeLabel, on);
                row.PriorityLabel.text = Localization.Format("storage.priority", StorageRules.InletPriority(config, line));
                row.Rate.Value.text = RateText(StorageRules.InletRate(config, line));
            }
            for (int i = arriving.Count; i < Ports; i++)
            {
                inlets[i].Line = 0;
                Show(inlets[i].Box, false);
            }
            Show(noInlet.rectTransform, arriving.Count == 0);
            noInlet.text = Localization.Text("storage.noInlet");
        }

        internal static string RateText(int rate) => rate == 0 ? Localization.Text("storage.noLimit") : Localization.Format("storage.rate", rate);

        /// <summary>Measured rate of a port; a guest does not measure.</summary>
        internal static string Measured(EarthMining mining, float rate) =>
            mining.Crew.IsGuest ? Localization.Text("storage.linked") : Localization.Format("storage.measured", Mathf.RoundToInt(rate));

        private string Measured(float rate) => Measured(mining, rate);

        internal static void Show(RectTransform box, bool visible)
        {
            if (box.gameObject.activeSelf != visible) box.gameObject.SetActive(visible);
        }
    }
}
