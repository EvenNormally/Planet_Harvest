using System.Collections.Generic;
using PlanetHarvest.Buildings;
using PlanetHarvest.Mining;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Rules of a merger (part of the building window, ENTSCHEIDUNGEN.md #299): evenly, in order or by share, and per arriving
    /// chain on/off, its weight or place, its limit per minute and what it measures. Every change goes through
    /// <see cref="EarthMining.ConfigureStorage(int, int[])"/> (a guest asks the host).
    /// </summary>
    public sealed class MergerPart : DevicePart
    {
        public const string PartName = "Zuflussregeln";
        public const string ModePrefix = "ZuflussArt:", RowPrefix = "Zufluss:";
        private const int Modes = 3;

        private sealed class Row
        {
            public RectTransform Box;
            public int Line;
            public TextMeshProUGUI Title, State, OnLabel;
            public Button On;
            public StoragePart.Stepper Weight, Rate;
        }

        private readonly Button[] modes = new Button[Modes];
        private readonly TextMeshProUGUI[] modeLabels = new TextMeshProUGUI[Modes];
        private readonly Row[] rows = new Row[MergerRules.MaxInputs];
        private readonly List<int> arriving = new List<int>(MergerRules.MaxInputs);
        private TextMeshProUGUI explain, none, outflow;

        protected override string ObjectName => PartName;
        public override GameObject First => modes[0].gameObject;

        protected override void Build(float w, float h)
        {
            float width = (w - 16) / Modes;
            for (int i = 0; i < Modes; i++)
            {
                var mode = (MergerMode)i;
                (modes[i], modeLabels[i]) = Pill(root, ModePrefix + i, i * (width + 8), 0, width, 32, 14, () => Apply(MergerRules.WithMode(Config, mode)));
            }
            explain = Text(root, "Erklärung", 4, 38, w - 8, 34, 12, UiKit.Muted, TextRole.Body);
            const float rowsY = 78, step = 62;
            for (int i = 0; i < rows.Length; i++)
            {
                int index = i;
                var row = rows[i] = new Row { Box = ScreenKit.Panel(root, "Zufluss", 0, rowsY + i * step, w, step - 6, 14).rectTransform };
                float inner = step - 6, middle = (inner - 30) * .5f;
                row.Title = Text(row.Box, "Name", 16, 4, 180, 26, 14, UiKit.Paper, TextRole.Heading, true);
                row.Title.overflowMode = TextOverflowModes.Truncate;
                row.State = Text(row.Box, "Zustand", 16, 29, 180, 22, 12, UiKit.Mint, TextRole.Value);
                (row.On, row.OnLabel) = Pill(row.Box, RowPrefix + i, 204, middle, 80, 30, 12, () => Toggle(index));
                row.Weight = StoragePart.MakeStepper(row.Box, RowPrefix + i + ":Rang", 304, inner, direction => Weight(index, direction));
                row.Rate = StoragePart.MakeStepper(row.Box, RowPrefix + i + ":Rate", 506, inner, direction => Rate(index, direction));
            }
            none = Text(root, "KeinZufluss", 4, rowsY, w - 8, 28, 13, UiKit.Muted, TextRole.Body);
            outflow = Text(root, "Abfluss", 4, rowsY + rows.Length * step + 4, w - 8, 28, 13, UiKit.Mint, TextRole.Value, true);
        }

        private Building Merger => mining.Buildings.Ledger.Find(target.Id);
        private int[] Config => Merger?.Config;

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
            explain.text = Localization.Text("merger.explain." + (int)mode);
            arriving.Clear();
            var lines = mining.Beams ? mining.Beams.Lines : null;
            for (int l = 0; lines != null && l < lines.Count; l++)
            {
                if (lines[l].EndpointId != merger.Id || arriving.Count >= rows.Length) continue;
                var row = rows[arriving.Count];
                int line = row.Line = lines[l].Id;
                arriving.Add(line);
                StoragePart.Show(row.Box, true);
                bool on = MergerRules.InletOn(config, line);
                row.Title.text = DeviceLinks.LineName(mining, lines[l]);
                row.State.text = on ? StoragePart.Measured(mining, merger.Inflow.Rate(line, Time.time)) : Localization.Text("storage.inlet.off");
                row.OnLabel.text = Localization.Text(on ? "storage.on" : "storage.off");
                ScreenKit.SetActive(row.On, row.OnLabel, on);
                if (row.Weight.Root.activeSelf != (mode != MergerMode.Even)) row.Weight.Root.SetActive(mode != MergerMode.Even);
                row.Weight.Value.text = Localization.Format(mode == MergerMode.Priority ? "storage.priority" : "merger.weight", MergerRules.Weight(config, line));
                row.Rate.Value.text = StoragePart.RateText(MergerRules.Rate(config, line));
            }
            for (int i = arriving.Count; i < rows.Length; i++)
            {
                rows[i].Line = 0;
                StoragePart.Show(rows[i].Box, false);
            }
            StoragePart.Show(none.rectTransform, arriving.Count == 0);
            none.text = Localization.Text("storage.noInlet");
            outflow.text = mining.Crew.IsGuest ? string.Empty : Localization.Format("merger.outflow", Mathf.RoundToInt(merger.Outflow.Rate(1, Time.time)));
        }
    }
}
