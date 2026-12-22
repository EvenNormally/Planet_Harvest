using System.Collections.Generic;
using PlanetHarvest.Buildings;
using PlanetHarvest.Machines;
using PlanetHarvest.Mining;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Settings of a collection drone station (part of the building window, ENTSCHEIDUNGEN.md #306): radius, threshold, one
    /// material or all, every box in the circle or only the chosen ones, and the boxes in the circle with their fill and a
    /// switch each. Every change goes through <see cref="EarthMining.ConfigureStorage(int, int[])"/> (a guest asks the host).
    /// </summary>
    public sealed class CollectorPart : DevicePart
    {
        public const string PartName = "Sammelbereich";
        public const string ModePrefix = "SammelArt:", RowPrefix = "SammelKiste:", MaterialButton = "SammelMaterial", RadiusName = "SammelRadius",
            ThresholdName = "SammelSchwelle";
        private const int Rows = 6, RadiusStep = 10, ThresholdStep = 10;

        private sealed class Row
        {
            public RectTransform Box;
            public int Crate;
            public TextMeshProUGUI Title, State, OnLabel;
            public Button On;
        }

        private readonly Button[] modes = new Button[2];
        private readonly TextMeshProUGUI[] modeLabels = new TextMeshProUGUI[2];
        private readonly Row[] rows = new Row[Rows];
        private readonly List<int> shownCrates = new List<int>(Rows);
        private StoragePart.Stepper radius, threshold;
        private Button material;
        private TextMeshProUGUI materialLabel, explain, heading, none, footer;

        protected override string ObjectName => PartName;
        public override GameObject First => modes[0].gameObject;

        protected override void Build(float w, float h)
        {
            var settings = ScreenKit.Panel(root, "Einstellungen", 0, 0, w, 44, 14).rectTransform;
            radius = StoragePart.MakeStepper(settings, RadiusName, 12, 44, direction => Apply(CollectorRules.With(Config, CollectorRules.RadiusField,
                Mathf.Clamp(CollectorRules.Radius(Config, Level) + direction * RadiusStep, RadiusStep, CollectorRules.RadiusOf(Level)))));
            threshold = StoragePart.MakeStepper(settings, ThresholdName, 214, 44, direction => Apply(CollectorRules.With(Config, CollectorRules.ThresholdField,
                Mathf.Clamp(CollectorRules.Threshold(Config) + direction * ThresholdStep, 0, 100))));
            (material, materialLabel) = Pill(settings, MaterialButton, 416, 6, w - 428, 32, 13, NextMaterial);
            float half = (w - 8) * .5f;
            for (int i = 0; i < 2; i++)
            {
                int mode = i;
                (modes[i], modeLabels[i]) = Pill(root, ModePrefix + i, i * (half + 8), 52, half, 32, 14,
                    () => Apply(CollectorRules.With(Config, CollectorRules.ModeField, mode)));
            }
            explain = Text(root, "Erklärung", 4, 88, w - 8, 34, 12, UiKit.Muted, TextRole.Body);
            heading = Text(root, "Kisten", 4, 124, w - 8, 26, 15, UiKit.Paper, TextRole.Heading, true);
            const float rowsY = 152, step = 46;
            for (int i = 0; i < Rows; i++)
            {
                int index = i;
                var row = rows[i] = new Row { Box = ScreenKit.Panel(root, "Kiste", 0, rowsY + i * step, w, step - 6, 12).rectTransform };
                row.Title = Text(row.Box, "Name", 14, 2, w - 220, 20, 13, UiKit.Paper, TextRole.Heading, true);
                row.Title.overflowMode = TextOverflowModes.Truncate;
                row.State = Text(row.Box, "Zustand", 14, 20, w - 220, 18, 11, UiKit.Mint, TextRole.Value);
                (row.On, row.OnLabel) = Pill(row.Box, RowPrefix + i, w - 196, 5, 184, 30, 12, () => Toggle(index));
            }
            none = Text(root, "KeineKiste", 4, rowsY, w - 8, 40, 13, UiKit.Muted, TextRole.Body);
            footer = Text(root, "Drohnen", 4, rowsY + Rows * step + 2, w - 8, 26, 13, UiKit.Mint, TextRole.Value, true);
        }

        private Building Station => mining.Buildings.Ledger.Find(target.Id);
        private int[] Config => Station?.Config;
        private int Level => Station?.Level ?? 0;

        private void Apply(int[] config)
        {
            if (config == null) { mining.Notify(Localization.Text("collector.listFull")); return; }
            mining.ConfigureStorage(target.Id, config);
            window.Redraw();
        }

        private void Toggle(int index)
        {
            int crate = rows[index].Crate;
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

        protected override void Fill()
        {
            var station = Station;
            if (station == null) return;
            var config = station.Config;
            int level = station.Level, reach = CollectorRules.Radius(config, level);
            radius.Value.text = Localization.Format("collector.radius", reach);
            threshold.Value.text = Localization.Format("collector.threshold", CollectorRules.Threshold(config));
            var only = CollectorRules.Material(config);
            materialLabel.text = only == MaterialId.None ? Localization.Text("dock.material.all") : Localization.Format("dock.material", only.Name());
            ScreenKit.SetActive(material, materialLabel, only != MaterialId.None);
            bool listed = CollectorRules.OnlyListed(config);
            for (int i = 0; i < 2; i++)
            {
                modeLabels[i].text = Localization.Text("collector.mode." + i);
                ScreenKit.SetActive(modes[i], modeLabels[i], (i == 1) == listed);
            }
            explain.text = Localization.Text("collector.explain." + (listed ? 1 : 0));

            var pad = mining.Buildings.PadOf(station.Id);
            var crates = mining.Buildings.Crates;
            shownCrates.Clear();
            int inReach = 0;
            for (int i = 0; pad.HasValue && i < crates.Count; i++)
            {
                if (!CollectorRules.InReach(pad.Value, crates[i], reach)) continue;
                inReach++;
                if (shownCrates.Count >= Rows) continue;
                var row = rows[shownCrates.Count];
                shownCrates.Add(crates[i].Key);
                row.Crate = crates[i].Key;
                StoragePart.Show(row.Box, true);
                var hopper = crates[i].Hopper;
                int fill = hopper != null && hopper.Capacity > 0 ? Mathf.RoundToInt((float)(100.0 * hopper.Amount / hopper.Capacity)) : 0;
                row.Title.text = CrateName(crates[i].Key);
                row.State.text = Localization.Format("collector.crateState", fill, Mathf.RoundToInt((crates[i].Local - pad.Value).magnitude),
                    CrateClaims.Claimed(mining.Buildings.Ledger.Collectors, crates[i].Key));
                bool works = CollectorRules.Selected(config, crates[i].Key);
                row.OnLabel.text = Localization.Text(works ? "collector.on" : "collector.off");
                ScreenKit.SetActive(row.On, row.OnLabel, works);
            }
            for (int i = shownCrates.Count; i < Rows; i++)
            {
                rows[i].Crate = 0;
                StoragePart.Show(rows[i].Box, false);
            }
            heading.text = Localization.Format("collector.crates", inReach);
            StoragePart.Show(none.rectTransform, inReach == 0);
            none.text = Localization.Text("collector.noCrate");
            footer.text = Localization.Format("collector.drones", CollectorRules.Away(mining.Buildings.Ledger.Collectors, station.Id),
                CollectorRules.DronesOf(level), CollectorRules.LoadOf(level), Mathf.RoundToInt(CollectorRules.SpeedOf(level)));
        }
    }
}
