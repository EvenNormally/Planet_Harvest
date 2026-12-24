using System.Collections.Generic;
using PlanetHarvest.Buildings;
using PlanetHarvest.Mining;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Face of a merger (part of the building window, ENTSCHEIDUNGEN.md #299): evenly, in order or by share, and one lane per
    /// arriving chain with lamp, flow dashes (the thicker, the more it brings), on/off, a segment bar for its weight or place
    /// and its limit per minute; below, over the rest of the face, the store they run into as a vessel with material layers
    /// and what leaves it, made up of the lanes' colours. Every change goes through
    /// <see cref="EarthMining.ConfigureStorage(int, int[])"/> (a guest asks the host).
    /// </summary>
    public sealed class MergerPart : DevicePart
    {
        public const string PartName = "Zuflussregeln";
        public const string ModePrefix = "ZuflussArt:", RowPrefix = "Zufluss:";
        private const int Modes = 3;
        private const float LanesY = 36, LaneHeight = 62, LaneStep = 66;
        private const float VesselX = 10, VesselY = 8, VesselWidth = 136, SideX = 160;

        private sealed class Row
        {
            public RectTransform Box;
            public int Line;
            public TextMeshProUGUI Title, State, OnLabel;
            public Button On;
            public Image Lamp;
            public FlowDashes Flow;
            public StoragePart.Stepper Weight, Rate;
        }

        private readonly Button[] modes = new Button[Modes];
        private readonly TextMeshProUGUI[] modeLabels = new TextMeshProUGUI[Modes];
        private readonly Row[] rows = new Row[MergerRules.MaxInputs];
        private readonly List<int> arriving = new List<int>(MergerRules.MaxInputs);
        private readonly float[] rates = new float[MergerRules.MaxInputs];
        private TextMeshProUGUI outflow;
        private RectTransform outflowBox, outflowArrow;
        private UiShape outflowBar;
        private Vessel vessel;
        private BigNumber amount;
        private Written amountSeen;
        private float height, placed = -1;

        protected override string ObjectName => PartName;
        public override GameObject First => modes[0].gameObject;

        protected override void Build(float w, float h)
        {
            float width = (w - 12) / Modes;
            for (int i = 0; i < Modes; i++)
            {
                var mode = (MergerMode)i;
                (modes[i], modeLabels[i]) = Pill(root, ModePrefix + i, i * (width + 6), 0, width, 28, 12, () => Apply(MergerRules.WithMode(Config, mode)));
                StoragePart.Tight(modeLabels[i], 4, width - 8, 28);
            }
            for (int i = 0; i < rows.Length; i++)
            {
                int index = i;
                var box = ScreenKit.Panel(root, "Zufluss", 0, LanesY + i * LaneStep, w, LaneHeight, 14).rectTransform;
                var row = rows[i] = new Row { Box = box };
                UiKit.Box(box, 0, 8, 4, LaneHeight - 16, BuildingModels.OutletColor(i)).name = "Farbe";
                row.Lamp = UiGauges.Lamp(box, "Lampe", 12, 10);
                row.Title = Text(box, "Name", 30, 5, 118, 22, 13, UiKit.Paper, TextRole.Caption, true);
                row.Flow = UiGauges.Flow(box, "Fluss", 152, 12, 56, 8, UiKit.Cyan, 5);
                row.State = Text(box, "Zustand", 216, 5, 124, 22, 12, UiKit.Paper, TextRole.Caption);
                (row.On, row.OnLabel) = Pill(box, RowPrefix + i, w - 66, 5, 58, 24, 12, () => Toggle(index));
                StoragePart.Tight(row.OnLabel, 4, 50, 24);
                row.Weight = StoragePart.MakeStepper(box, RowPrefix + i + ":Rang", 12, 33, 196, 24, 24, direction => Weight(index, direction), MergerRules.MaxWeight);
                row.Rate = StoragePart.MakeStepper(box, RowPrefix + i + ":Rate", w - 158, 33, 150, 24, 24, direction => Rate(index, direction));
            }
            // The store and what leaves it: one part per lane in its colour, as wide as its share of what arrives.
            height = h;
            outflowBox = ScreenKit.Panel(root, "Abflussfeld", 0, LanesY, w, h - LanesY, 14).rectTransform;
            vessel = UiFaces.Container(outflowBox, "Zwischenlager", VesselX, VesselY, VesselWidth, h - LanesY - 2 * VesselY);
            amount = UiFaces.Number(outflowBox, "Menge", SideX, 4, w - SideX - 12, 30);
            var arrow = UiKit.Picture(outflowBox, "Richtung", IconKit.Get(Icon.ActUnload), SideX, 0, 15, 15);
            arrow.color = UiKit.Muted;
            outflowArrow = arrow.rectTransform;
            outflow = Text(outflowBox, "Abfluss", SideX + 20, 0, w - SideX - 32, 18, 12, UiKit.Paper, TextRole.Caption, true);
            outflowBar = UiGauges.Stack(outflowBox, "Anteile", SideX, 0, w - SideX - 12, 10);
        }

        /// <summary>The field below the last lane takes all the room that is left; the fewer chains arrive, the larger the vessel.</summary>
        private void Place(int lanes)
        {
            float top = LanesY + lanes * LaneStep, h = height - top;
            if (placed == top) return;
            placed = top;
            outflowBox.anchoredPosition = new Vector2(0, -top);
            outflowBox.sizeDelta = new Vector2(outflowBox.sizeDelta.x, h);
            vessel.rectTransform.sizeDelta = new Vector2(VesselWidth, h - 2 * VesselY);
            outflowArrow.anchoredPosition = new Vector2(SideX, -(h - 38));
            outflow.rectTransform.anchoredPosition = new Vector2(SideX + 20, -(h - 40));
            outflowBar.rectTransform.anchoredPosition = new Vector2(SideX, -(h - 19));
        }

        private Building Merger => mining.Buildings.Ledger.Find(target.Id);
        /// <summary>What this guest asked the host for a moment ago: the next click builds on it (<see cref="AskedRules"/>).</summary>
        private readonly AskedRules asked = new AskedRules();
        private int[] Config => asked.Over(target.Id, Merger?.Config, Time.unscaledTime);

        private void Apply(int[] config)
        {
            if (mining.Crew && mining.Crew.IsGuest) asked.Ask(target.Id, config, Time.unscaledTime);
            mining.ConfigureStorage(target.Id, config);
            window.Redraw();
        }

        private void Set(int index, bool on, int weight, int rate)
        {
            if (rows[index].Line > 0) Apply(MergerRules.WithInlet(Config, rows[index].Line, on, weight, rate, arriving));
        }

        private void Toggle(int index)
        {
            int line = rows[index].Line;
            Set(index, !MergerRules.InletOn(Config, line), MergerRules.Weight(Config, line), MergerRules.Rate(Config, line));
        }

        private void Weight(int index, int direction)
        {
            int line = rows[index].Line;
            Set(index, MergerRules.InletOn(Config, line), Mathf.Clamp(MergerRules.Weight(Config, line) + direction, 1, MergerRules.MaxWeight), MergerRules.Rate(Config, line));
        }

        private void Rate(int index, int direction)
        {
            int line = rows[index].Line;
            Set(index, MergerRules.InletOn(Config, line), MergerRules.Weight(Config, line),
                StorageRules.StepOf(StorageRules.RateSteps, MergerRules.Rate(Config, line), direction));
        }

        protected override void Fill()
        {
            var merger = Merger;
            if (merger == null) return;
            var config = merger.Config;
            var mode = MergerRules.Mode(config);
            for (int i = 0; i < Modes; i++)
            {
                modeLabels[i].text = Localization.Text("merger.mode." + i);
                ScreenKit.SetActive(modes[i], modeLabels[i], i == (int)mode);
            }
            arriving.Clear();
            var lines = mining.Beams ? mining.Beams.Lines : null;
            // First pass: what arrives and what the weights add up to; the lanes show their shares of it.
            float arrives = 0, most = 0;
            int open = 0, weights = 0;
            for (int l = 0; lines != null && l < lines.Count; l++)
            {
                if (lines[l].EndpointId != merger.Id || arriving.Count >= rows.Length) continue;
                int line = lines[l].Id;
                float rate = rates[arriving.Count] = merger.Inflow.Rate(line, Time.time);
                arriving.Add(line);
                arrives += rate;
                most = Mathf.Max(most, rate);
                if (!MergerRules.InletOn(config, line)) continue;
                open++;
                weights += MergerRules.Weight(config, line);
            }
            for (int i = 0, l = 0; i < arriving.Count; i++, l++)
            {
                while (lines[l].Id != arriving[i]) l++;
                var row = rows[i];
                int line = row.Line = arriving[i], weight = MergerRules.Weight(config, line);
                StoragePart.Show(row.Box, true);
                bool on = MergerRules.InletOn(config, line), moving = on && StoragePart.Moving(mining, lines[l], rates[i]);
                StoragePart.WriteName(row.Title, DeviceLinks.LineName(mining, lines[l]));
                row.State.text = on ? StoragePart.Measured(mining, rates[i]) : Localization.Text("storage.inlet.off");
                StoragePart.Signal(row.Lamp, on, false, moving);
                StoragePart.Dashes(row.Flow, on, moving);
                row.Flow.Shape.Thickness = most > 0 ? Mathf.Lerp(2, 8, rates[i] / most) : 3;
                row.OnLabel.text = Localization.Text(on ? "storage.on" : "storage.off");
                ScreenKit.SetActive(row.On, row.OnLabel, on);
                row.Weight.Adjustable(mode != MergerMode.Even);
                FillWeight(row.Weight, mode, on, weight, open, weights);
                row.Rate.Value.text = StoragePart.RateText(MergerRules.Rate(config, line));
            }
            for (int i = arriving.Count; i < rows.Length; i++)
            {
                rows[i].Line = 0;
                StoragePart.Show(rows[i].Box, false);
            }
            Place(arriving.Count);
            FillStore(merger.Content);
            outflow.text = mining.Crew.IsGuest ? Localization.Text("rules.outflowHost")
                : Localization.Format("merger.outflow", Mathf.RoundToInt(merger.Outflow.Rate(1, Time.time)));
            int parts = arrives > 0 ? arriving.Count : 0;
            for (int i = 0; i < parts; i++) outflowBar.SetPart(i, rates[i] / arrives, BuildingModels.OutletColor(i));
            outflowBar.TrimParts(parts);
        }

        private void FillStore(HarvestInventory content)
        {
            UiFaces.Layers(vessel, content);
            if (content == null) return;
            if (amountSeen.Changed(StockView.Tenths(content.Amount), content.Capacity))
                amount.Set(StockView.Volume(content.Amount), Localization.Format("window.ofVolume", content.Capacity / HarvestInventory.CubicMetre),
                    Localization.Text("device.content"));
            amount.Colour = content.Free <= 0 ? UiKit.Selection : UiKit.Paper;
        }

        /// <summary>
        /// Text and segments of a lane's part: evenly = the same share for every open inlet, by share = its weight and what that
        /// makes, in order = the longer the bar, the earlier it is served.
        /// </summary>
        private static void FillWeight(StoragePart.Stepper stepper, MergerMode mode, bool on, int weight, int open, int weights)
        {
            float share = !on ? 0 : mode == MergerMode.Even ? 1f / open : weight / (float)weights;
            int percent = Mathf.RoundToInt(share * 100);
            stepper.Value.text = mode == MergerMode.Priority ? Localization.Format("storage.priority", weight)
                : mode == MergerMode.Share ? Localization.Format("rules.weightShare", weight, percent) : Localization.Format("unit.percent", percent);
            stepper.Gauge.Set(mode == MergerMode.Priority ? (MergerRules.MaxWeight + 1 - weight) / (float)MergerRules.MaxWeight
                : mode == MergerMode.Share ? weight / (float)MergerRules.MaxWeight : share);
            stepper.Gauge.Shape.color = on ? UiKit.Orange : UiKit.Steel;
        }
    }
}
