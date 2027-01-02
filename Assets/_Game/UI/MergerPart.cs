using System.Collections.Generic;
using PlanetHarvest.Audio;
using PlanetHarvest.Buildings;
using PlanetHarvest.Mining;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Face of a merger (part of the building window, ENTSCHEIDUNGEN.md #299, #594 ff.). On its glass the four inlets with
    /// lamp, sender and measured rate, their pipes into the store (the dashes are the thicker, the more a chain brings),
    /// the store with its material layers and what leaves it, made up of the colours of the inlets. Each connected valve
    /// opens or closes the inlet. Its weight or place and its limit per minute follow directly below. Every change goes
    /// through <see cref="EarthMining.ConfigureStorage(int, int[])"/> (a guest asks the host).
    /// </summary>
    public sealed class MergerPart : DevicePart
    {
        public const string PartName = "Zuflussregeln";
        public const string ModePrefix = "ZuflussArt:", RowPrefix = "Zufluss:";
        private const int Modes = 3;
        private const float Width = 576, GlassHeight = 182, ModeY = 190, RowsY = 242, RowStep = 40, RowHeight = 36;
        private const float ToggleX = 30, WeightX = 88, StepperWidth = 240, RateX = Width - StepperWidth;
        // On the glass: a station and two lines per inlet, the bus of the pipes, the store.
        private const float LaneY = 25, LaneStep = 43, StationSize = 32, NameX = 68, NameWidth = 164;
        private const float BusX = 290, VesselX = 336, VesselY = 8, VesselWidth = 110, VesselHeight = 98, OutY = VesselY + VesselHeight * .5f;

        private const float GlassTop = 52, Inset = 10, FirstInlet = 25, Pitch = 85, ValveX = 343, ValveSize = 42;
        private const float SettingsWidth = 362, RankWidth = 190, Riser = 393, TankX = 426, TankTop = 80, TankWidth = 136, TankHeight = 146;
        private const float CentreX = TankX + TankWidth * .5f, CentreY = TankTop + TankHeight * .5f, DrainY = 32;
        private const float ReadoutX = 409, ReadoutWidth = Width - ReadoutX - Inset;

        private sealed class Row
        {
            public int Line;
            // On the glass
            public TextMeshProUGUI Name, State;
            public string NameSeen;
            public Image Lamp, Shutter;
            public Button Valve;
            public CasingFlow Pipe, Flow;
            // Below the inlet, or in a separate row in the fallback layout
            public CasingToggle On;
            public RectTransform Settings, Free;
            public TextMeshProUGUI FreeLabel;
            public CasingStepper Weight, Rate;
        }

        private readonly Row[] rows = new Row[MergerRules.MaxInputs];
        private readonly List<int> arriving = new List<int>(MergerRules.MaxInputs);
        private readonly float[] rates = new float[MergerRules.MaxInputs];
        private CasingSwitch mode;
        private CasingFlow outPipe, outFlow;
        private TextMeshProUGUI outflow;
        private UiShape shares;
        private Vessel vessel;
        private CasingReadout amount;
        private Written amountSeen, outflowSeen;

        protected override string ObjectName => PartName;
        public override Vector2 Size => new Vector2(Width, RowsY + MergerRules.MaxInputs * RowStep - (RowStep - RowHeight));
        public override bool Glazed => false;
        public override GameObject First => mode.Buttons[0].gameObject;

        // ------------------------------------------------------------------ building the part

        protected override void Build(float w, float h)
        {
            var combiner = DeviceArtLibrary.Get("Zusammenfuehrer/Combiner");
            var tube = DeviceArtLibrary.Get("Zusammenfuehrer/FeedTube");
            var socket = DeviceArtLibrary.Get("Sortierer/Outlet");
            bool painted = combiner && tube && socket;
            mode = CasingControls.Switch(root, "ZuflussRegel", 0, painted ? 0 : ModeY, w, CasingKit.Row, Modes, at => Apply(MergerRules.WithMode(Config, (MergerMode)at)));
            for (int i = 0; i < Modes; i++) mode.Buttons[i].name = ModePrefix + i;
            if (painted)
            {
                BuildDiagram(CasingKit.Pane(root, "Glas", 0, GlassTop, w, h - GlassTop, glare: false).rectTransform, combiner, socket, tube);
                return;
            }
            BuildGlass(CasingKit.Pane(root, "Glas", 0, 0, w, GlassHeight).rectTransform);
            for (int i = 0; i < rows.Length; i++) BuildSettings(rows[i], i);
        }

        // Each valve is at the head of its own branch. Only connected inlets have settings.
        private void BuildDiagram(RectTransform glass, Sprite combiner, Sprite socket, Sprite tube)
        {
            var merge = new Vector2(Riser, CentreY);
            var store = new Vector2(TankX + 4, CentreY);
            var leave = new Vector2(CentreX, TankTop + 4);
            var target = new Vector2(CentreX, DrainY);
            for (int i = 0; i < rows.Length; i++)
            {
                float y = FirstInlet + i * Pitch;
                if (i > 0) FlowFace.Tube(glass, tube, Riser, y - Pitch * .5f, Pitch + 5, true);
                FlowFace.Tube(glass, tube, (ValveX + Riser) * .5f, y, Riser - ValveX + 8);
            }
            FlowFace.Tube(glass, tube, (Riser + TankX) * .5f, CentreY, TankX - Riser + 8);
            FlowFace.Tube(glass, tube, CentreX, (DrainY + TankTop) * .5f, TankTop - DrainY + 10, true);
            for (int i = 0; i < rows.Length; i++)
            {
                float y = FirstInlet + i * Pitch;
                var colour = BuildingModels.OutletColor(i);
                var row = rows[i] = new Row();
                row.Flow = FlowFace.Route(glass, "Fluss", colour, true, 4,
                    new Vector2(ValveX, y), new Vector2(Riser, y), merge, store);
                if (i > 0) CasingKit.Hair(glass, Inset, y - FirstInlet + 1, SettingsWidth, 1);
                var number = CasingKit.Text(glass, "Nummer", Inset, y - 14, 24, 28, 18, colour, TextRole.Value, true, TextAlignmentOptions.Center);
                number.text = (i + 1).ToString();
                row.Lamp = CasingKit.Lamp(glass, "Lampe", 38, y - 8, 16);
                row.Name = CasingKit.Text(glass, "Name", 62, y - 11, 140, 22, 15, CasingKit.Cream, TextRole.Caption, true);
                row.State = CasingKit.Text(glass, "Zustand", 206, y - 11, 110, 22, 12, CasingKit.Dim, TextRole.Caption, false, TextAlignmentOptions.Right);
                row.State.enableAutoSizing = true;
                row.State.fontSizeMax = 12;
                row.State.fontSizeMin = 10;
                BuildValve(glass, row, i, socket, y);
                BuildSteppers(glass, row, i, Inset, y + 23, SettingsWidth, 0, RankWidth, RankWidth + 6, SettingsWidth - RankWidth - 6);
                row.Weight.Value.fontSize = row.Rate.Value.fontSize = 13;
            }
            outFlow = FlowFace.Route(glass, "Fluss", CasingKit.Readout, true, 4, leave, target);
            CasingGauges.Node(glass, "Ausgang", CentreX - 20, DrainY - 20, 40, IconKit.Get(Icon.ActUnload));
            CasingKit.Picture(glass, "Sammler", combiner, TankX, TankTop, TankWidth, TankHeight, Color.white);
            vessel = UiFaces.Container(glass, "Zwischenlager", TankX + 21, TankTop + 33, 94, 77);
            vessel.Chamfer = 8;
            vessel.Wall = 0;
            amount = CasingGauges.Readout(glass, "Menge", ReadoutX, 233, ReadoutWidth, 19, TextAlignmentOptions.Center);
            outflow = CasingKit.Text(glass, "Abfluss", ReadoutX, 281, ReadoutWidth, 34, 13, CasingKit.Cream, TextRole.Caption, false, TextAlignmentOptions.Center);
            outflow.textWrappingMode = TextWrappingModes.Normal;
            shares = UiGauges.Stack(glass, "Anteile", ReadoutX, 321, ReadoutWidth, 8);
        }

        private void BuildValve(RectTransform glass, Row row, int index, Sprite socket, float y)
        {
            var part = CasingKit.Picture(glass, RowPrefix + index, socket, ValveX - ValveSize * .5f, y - ValveSize * .5f,
                ValveSize, ValveSize, Color.white);
            var frame = CasingKit.Picture(part.rectTransform, "Fokus", UiKit.Ring, 4, 6, 34, 34, CasingKit.Readout);
            row.Valve = CasingControls.DiagramKey(part, () => Toggle(index), frame, ButtonVoice.None);
            row.Shutter = CasingKit.Picture(part.rectTransform, "Ventil", null, 12, 14, 18, 18, CasingKit.Cream);
        }

        private void BuildSteppers(RectTransform parent, Row row, int index, float x, float y, float width, float rankX,
            float rankWidth, float rateX, float rateWidth)
        {
            row.Settings = CasingKit.Box(parent, x, y, width, RowHeight, Color.clear).rectTransform;
            row.Settings.name = "Einstellungen";
            row.Weight = CasingControls.Stepper(row.Settings, RowPrefix + index + ":Rang", rankX, 0, rankWidth, RowHeight, () => Weight(index, -1), () => Weight(index, 1));
            row.Rate = CasingControls.Stepper(row.Settings, RowPrefix + index + ":Rate", rateX, 0, rateWidth, RowHeight, () => Rate(index, -1), () => Rate(index, 1));
        }

        private void BuildGlass(RectTransform glass)
        {
            Vector2 merge = new Vector2(BusX, OutY), store = new Vector2(VesselX + 3, OutY);
            for (int i = 0; i < rows.Length; i++)
            {
                float y = LaneY + i * LaneStep;
                rows[i] = new Row { Pipe = FlowFace.Route(glass, "Rohr", CasingKit.Track, false, 10, new Vector2(NameX + NameWidth + 4, y), new Vector2(BusX, y), merge, store) };
            }
            Vector2 leave = new Vector2(VesselX + VesselWidth - 3, OutY), target = new Vector2(502, OutY);
            outPipe = FlowFace.Route(glass, "Rohr", CasingKit.Track, false, 10, leave, target);
            // All dashes lie over all pipes.
            for (int i = 0; i < rows.Length; i++)
            {
                float y = LaneY + i * LaneStep;
                rows[i].Flow = FlowFace.Route(glass, "Fluss", BuildingModels.OutletColor(i), true, 4, new Vector2(NameX + NameWidth + 4, y), new Vector2(BusX, y), merge, store);
            }
            outFlow = FlowFace.Route(glass, "Fluss", CasingKit.Readout, true, 4, leave, target);

            for (int i = 0; i < rows.Length; i++)
            {
                var row = rows[i];
                float y = LaneY + i * LaneStep;
                FlowFace.Station(glass, "Eingang", 8, y - StationSize * .5f, StationSize, (i + 1).ToString(), BuildingModels.OutletColor(i));
                row.Lamp = CasingKit.Lamp(glass, "Lampe", 46, y - 7, 14);
                row.Name = CasingKit.Text(glass, "Name", NameX, y - 18, NameWidth, 19, 14, CasingKit.Cream, TextRole.Caption, true);
                row.State = CasingKit.Text(glass, "Zustand", NameX, y + 1, NameWidth, 16, 12, CasingKit.Dim, TextRole.Caption);
            }
            const float right = Width - VesselX - 10;
            vessel = UiFaces.Container(glass, "Zwischenlager", VesselX, VesselY, VesselWidth, VesselHeight);
            CasingGauges.Node(glass, "Ausgang", 496, OutY - 19, 38, IconKit.Get(Icon.ActUnload));
            amount = CasingGauges.Readout(glass, "Menge", VesselX, 109, right, 20);
            // What leaves: one part per inlet in its colour, as wide as its share of what arrives.
            outflow = CasingKit.Text(glass, "Abfluss", VesselX, 152, right, 16, 12, CasingKit.Cream, TextRole.Caption);
            shares = UiGauges.Stack(glass, "Anteile", VesselX, 169, right, 6);
        }

        /// <summary>The settings of an inlet; where no chain arrives, the row only says so.</summary>
        private void BuildSettings(Row row, int index)
        {
            float y = RowsY + index * RowStep;
            var number = CasingKit.Text(root, "Nummer", 2, y, 24, RowHeight, 16, CasingKit.Cream, TextRole.Value, true, TextAlignmentOptions.Center);
            number.text = (index + 1).ToString();
            BuildSteppers(root, row, index, 0, y, Width, WeightX, StepperWidth, RateX, StepperWidth);
            row.On = CasingControls.Toggle(row.Settings, RowPrefix + index, ToggleX, 6, () => Toggle(index), voice: ButtonVoice.None);
            row.Free = CasingKit.Sunk(root, "Frei", ToggleX, y, Width - ToggleX, RowHeight).rectTransform;
            row.FreeLabel = CasingKit.Text(row.Free, "Text", 14, 0, Width - ToggleX - 28, RowHeight, 14, CasingKit.Dim, TextRole.Caption);
        }

        // ------------------------------------------------------------------ changes

        private Building Merger => mining.Buildings.Ledger.Find(target.Id);
        private int[] Config => mining.ShownConfig(target.Id);

        private void Apply(int[] config)
        {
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
            bool on = !MergerRules.InletOn(Config, line);
            UiSound.Toggle(on);
            Set(index, on, MergerRules.Weight(Config, line), MergerRules.Rate(Config, line));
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

        // ------------------------------------------------------------------ texts

        protected override void Fill()
        {
            var merger = Merger;
            if (merger == null) return;
            var config = Config;
            var rule = MergerRules.Mode(config);
            for (int i = 0; i < Modes; i++) mode.SetText(i, Localization.Text("merger.mode." + i));
            mode.Set((int)rule);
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
                bool on = MergerRules.InletOn(config, line), moving = on && StoragePart.Moving(mining, lines[l], rates[i]);
                Name(row, DeviceLinks.LineName(mining, lines[l]), true);
                FlowFace.Write(row.State, on ? StoragePart.Measured(mining, rates[i]) : Localization.Text("storage.inlet.off"));
                FlowFace.Signal(row.Lamp, on, false, moving);
                FlowFace.Run(row.Pipe, row.Flow, on, moving);
                row.Flow.Shape.Thickness = most > 0 ? Mathf.Lerp(2, 6, rates[i] / most) : 3;
                if (row.Valve)
                {
                    row.Shutter.sprite = CasingArt.Glyph(on ? CasingGlyph.Check : CasingGlyph.Cross);
                    row.Shutter.color = on ? CasingKit.Readout : CasingKit.Cream;
                }
                else row.On.Set(on);
                FillWeight(row.Weight, rule, on, weight, open, weights);
                row.Rate.Write(StoragePart.RateText(MergerRules.Rate(config, line)));
            }
            for (int i = 0; i < rows.Length; i++)
            {
                bool used = i < arriving.Count;
                StoragePart.Show(rows[i].Settings, used);
                if (rows[i].Valve)
                {
                    rows[i].Valve.interactable = used;
                    rows[i].Valve.targetGraphic.raycastTarget = used;
                    rows[i].Shutter.enabled = used;
                }
                else StoragePart.Show(rows[i].Free, !used);
                if (!used) FillFree(rows[i]);
            }
            FillStore(merger.Content);
            FillOutflow(merger);
            int parts = arrives > 0 ? arriving.Count : 0;
            for (int i = 0; i < parts; i++) shares.SetPart(i, rates[i] / arrives, BuildingModels.OutletColor(i));
            shares.TrimParts(parts);
        }

        private static void Name(Row row, string name, bool linked)
        {
            row.Name.color = linked ? CasingKit.Cream : CasingKit.Dim;
            if (row.NameSeen == name) return;
            row.NameSeen = name;
            StoragePart.WriteName(row.Name, name);
        }

        private static void FillFree(Row row)
        {
            string free = Localization.Text("merger.free");
            row.Line = 0;
            Name(row, free, false);
            FlowFace.Write(row.State, string.Empty);
            if (row.FreeLabel) FlowFace.Write(row.FreeLabel, free);
            FlowFace.Signal(row.Lamp, false, false, false);
            FlowFace.Run(row.Pipe, row.Flow, false, false);
        }

        private void FillStore(HarvestInventory content)
        {
            UiFaces.Layers(vessel, content);
            if (content == null) return;
            if (amountSeen.Changed(StockView.Tenths(content.Amount), content.Capacity))
                amount.Set(StockView.Volume(content.Amount), Localization.Format("window.ofVolume", content.Capacity / HarvestInventory.CubicMetre),
                    Localization.Text("device.content"));
            amount.Colour = content.Free <= 0 ? CasingKit.LampWarn : CasingKit.Readout;
        }

        /// <summary>Only the host measures what leaves; a guest sees the pipe run while packets are on the chain.</summary>
        private void FillOutflow(Building merger)
        {
            bool guest = mining.Crew.IsGuest;
            float rate = guest ? 0 : merger.Outflow.Rate(1, Time.time);
            var chain = StoragePart.ChainFrom(mining, merger.Id, 0);
            FlowFace.Run(outPipe, outFlow, chain != null, chain != null && StoragePart.Moving(mining, chain, rate));
            int shown = Mathf.RoundToInt(rate);
            if (outflowSeen.Changed(guest ? -1 : shown))
                outflow.text = guest ? Localization.Text("rules.outflowHost") : Localization.Format("merger.outflow", shown);
        }

        /// <summary>
        /// Value of an inlet's part: evenly = the same share for every open inlet (nothing to set), by share = its weight and
        /// what that makes, in order = its place.
        /// </summary>
        private static void FillWeight(CasingStepper stepper, MergerMode mode, bool on, int weight, int open, int weights)
        {
            float share = !on ? 0 : mode == MergerMode.Even ? 1f / open : weight / (float)weights;
            int percent = Mathf.RoundToInt(share * 100);
            StoragePart.Show((RectTransform)stepper.Less.transform, mode != MergerMode.Even);
            StoragePart.Show((RectTransform)stepper.More.transform, mode != MergerMode.Even);
            stepper.Write(mode == MergerMode.Priority ? Localization.Format("storage.priority", weight)
                : mode == MergerMode.Share ? Localization.Format("rules.weightShare", weight, percent) : Localization.Format("unit.percent", percent));
        }
    }
}
