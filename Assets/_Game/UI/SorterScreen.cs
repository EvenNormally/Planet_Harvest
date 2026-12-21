using System.Text;
using PlanetHarvest.Buildings;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>Texts of sorter rules (HUD line, screen, benchmark report).</summary>
    public static class SorterText
    {
        /// <summary>"A: Eisenerz, Kupfererz · B: 50 % · C: Rest".</summary>
        public static string Summary(int[] config, FreightProgram program) => Localization.Format("sorter.summary",
            Outlet(config, 0, program), Outlet(config, 1, program), Outlet(config, 2, program));

        /// <summary>What one outlet hands out.</summary>
        public static string Outlet(int[] config, int outlet, FreightProgram program)
        {
            var mode = SorterRules.Mode(config, outlet);
            switch (mode)
            {
                case SorterMode.Filter: return Materials(SorterRules.Mask(config, outlet), program);
                case SorterMode.Share:
                    return Localization.Format("sorter.share", Mathf.RoundToInt(ShareOf(config, outlet) * 100), SorterRules.Weight(config, outlet));
                case SorterMode.Priority: return Localization.Format("storage.priority", SorterRules.Weight(config, outlet));
                default: return Localization.Text("sorter.mode." + (int)mode);
            }
        }

        /// <summary>Share of an outlet among the share outlets (0 … 1).</summary>
        public static float ShareOf(int[] config, int outlet)
        {
            int total = 0;
            for (int o = 0; o < SorterRules.Outlets; o++)
                if (SorterRules.Mode(config, o) == SorterMode.Share) total += SorterRules.Weight(config, o);
            return total > 0 && SorterRules.Mode(config, outlet) == SorterMode.Share ? SorterRules.Weight(config, outlet) / (float)total : 0;
        }

        /// <summary>Material names of a mask in program order (all materials without a program).</summary>
        public static string Materials(int mask, FreightProgram program)
        {
            if (mask == 0) return Localization.Text("sorter.noFilter");
            var text = new StringBuilder(64);
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
            {
                var material = (MaterialId)m;
                if ((mask & SorterRules.Bit(material)) == 0 || (program != null && !program.Contains(material))) continue;
                if (text.Length > 0) text.Append(", ");
                text.Append(material.Name());
            }
            return text.Length > 0 ? text.ToString() : Localization.Text("sorter.noFilter");
        }
    }

    /// <summary>
    /// Rules of a sorter (part of the building window, ENTSCHEIDUNGEN.md #238): one panel per outlet A/B/C with its mode
    /// (<see cref="SorterMode"/>), the weight of a share or place of a priority outlet, the program materials of a filter, the
    /// limit per minute, what happens while it is blocked and what it measures. On top "contract first" and two presets: 50/50
    /// on A and B, everything to A. Every change goes through
    /// <see cref="EarthMining.ConfigureSorter(int, int[])"/> (a guest asks the host).
    /// </summary>
    public sealed class SorterScreen : DevicePart
    {
        public const string PartName = "Sortierregeln";
        public const int MaterialButtons = HarvestInventory.MaterialSlots - 1;
        private const float ListY = 34;

        private sealed class OutletRow
        {
            public TextMeshProUGUI Title, State;
            public Button Mode, Down, Up, Wait;
            public TextMeshProUGUI ModeLabel, DownLabel, UpLabel, WaitLabel, Measured;
            public StoragePart.Stepper Rate;
            public readonly Button[] Materials = new Button[MaterialButtons];
            public readonly TextMeshProUGUI[] MaterialLabels = new TextMeshProUGUI[MaterialButtons];
            public readonly MaterialId[] MaterialIds = new MaterialId[MaterialButtons];
        }

        private readonly OutletRow[] rows = new OutletRow[SorterRules.Outlets];
        private Button contract;
        private TextMeshProUGUI contractLabel, fiftyLabel, restLabel;

        protected override string ObjectName => PartName;
        public override GameObject First => rows[0].Mode.gameObject;

        protected override void Build(float w, float h)
        {
            const float preset = 170;
            (contract, contractLabel) = Pill(root, "Sortierer:Auftrag", 0, 0, w - 2 * preset - 24, 28, 12,
                () => Apply(SorterRules.WithContractFirst(Config, !SorterRules.ContractFirst(Config))));
            (_, fiftyLabel) = Pill(root, "Sortierer:5050", w - 2 * preset - 8, 0, preset, 28, 12, () => Apply(Preset(true)));
            (_, restLabel) = Pill(root, "Sortierer:AllesA", w - preset, 0, preset, 28, 12, () => Apply(Preset(false)));
            float step = (h - ListY) / SorterRules.Outlets;
            for (int o = 0; o < SorterRules.Outlets; o++) rows[o] = MakeRow(o, ListY + o * step, w, step - 6);
        }

        private OutletRow MakeRow(int outlet, float y, float w, float h)
        {
            var row = new OutletRow();
            var box = ScreenKit.Panel(root, "Ausgang", 0, y, w, h, 14).rectTransform;
            var stripe = UiKit.Box(box, 0, 0, 8, h, BuildingModels.OutletColor(outlet));
            stripe.name = "Farbe";
            row.Title = Text(box, "Name", 18, 4, 110, 26, 16, UiKit.Paper, TextRole.Heading, true);
            row.State = Text(box, "Zustand", 130, 4, w - 130 - 330, 26, 12, UiKit.Muted, TextRole.Body);
            row.State.overflowMode = TextOverflowModes.Truncate;
            (row.Mode, row.ModeLabel) = Pill(box, "SorterMode:" + outlet, w - 322, 5, 120, 26, 12, () => NextMode(outlet));
            (row.Down, row.DownLabel) = Pill(box, "SorterWeightDown:" + outlet, w - 196, 5, 92, 26, 12, () => Weight(outlet, -1));
            (row.Up, row.UpLabel) = Pill(box, "SorterWeightUp:" + outlet, w - 98, 5, 92, 26, 12, () => Weight(outlet, 1));
            // Water never comes in here, so two lines of six hold every material.
            const int perLine = 6, lines = 2;
            const float gap = 4;
            const float bottom = 34;
            float height = Mathf.Min(26, (h - 38 - bottom) / lines - gap);
            for (int i = 0; i < MaterialButtons; i++)
            {
                int index = i;
                // The long names stand in the second line, which holds one less.
                int inLine = i < perLine ? perLine : perLine - 1;
                float width = (w - 18 - 8 - (inLine - 1) * gap) / inLine;
                (row.Materials[i], row.MaterialLabels[i]) = Pill(box, "SorterMaterial:" + outlet + ":" + i, 18 + i % perLine * (width + gap),
                    36 + i / perLine * (height + gap), width, height, 11, () => Toggle(outlet, index));
                row.Materials[i].gameObject.SetActive(false);
            }
            row.Measured = Text(box, "Gemessen", 18, h - bottom, 150, 30, 12, UiKit.Mint, TextRole.Value, true);
            row.Rate = StoragePart.MakeStepper(box, "SorterRate:" + outlet, 180, 30, direction => Rate(outlet, direction));
            ((RectTransform)row.Rate.Root.transform).anchoredPosition = new Vector2(180, bottom - h);
            (row.Wait, row.WaitLabel) = Pill(box, "SorterWait:" + outlet, w - 322, h - bottom + 2, 314, 26, 12,
                () => Apply(SorterRules.WithWaits(Config, outlet, !SorterRules.Waits(Config, outlet))));
            return row;
        }

        // ------------------------------------------------------------------ changes

        private int[] Config => SorterRules.OrDefault(mining.Buildings.Ledger.Find(target.Id)?.Config);

        private void NextMode(int outlet)
        {
            var config = Config;
            var mode = (SorterMode)(((int)SorterRules.Mode(config, outlet) + 1) % ((int)SorterMode.Overflow + 1));
            Apply(SorterRules.With(config, outlet, mode, SorterRules.Mask(config, outlet), SorterRules.Weight(config, outlet)));
        }

        private void Weight(int outlet, int step)
        {
            var config = Config;
            int weight = Mathf.Clamp(SorterRules.Weight(config, outlet) + step, 1, SorterRules.MaxWeight);
            Apply(SorterRules.With(config, outlet, SorterRules.Mode(config, outlet), SorterRules.Mask(config, outlet), weight));
        }

        private void Rate(int outlet, int direction) =>
            Apply(SorterRules.WithRate(Config, outlet, StorageRules.StepOf(StorageRules.RateSteps, SorterRules.Rate(Config, outlet), direction)));

        private void Toggle(int outlet, int index)
        {
            var config = Config;
            var material = rows[outlet].MaterialIds[index];
            int mask = SorterRules.Mask(config, outlet) ^ SorterRules.Bit(material);
            // Choosing a material makes the outlet a filter.
            Apply(SorterRules.With(config, outlet, SorterMode.Filter, mask, SorterRules.Weight(config, outlet)));
        }

        /// <summary>50/50 on A and B (C off), or everything to A.</summary>
        private static int[] Preset(bool split)
        {
            if (!split) return SorterRules.Default();
            return SorterRules.With(SorterRules.With(null, 0, SorterMode.Share, 0, 1), 1, SorterMode.Share, 0, 1);
        }

        private void Apply(int[] config)
        {
            if (config == null) return;
            mining.ConfigureSorter(target.Id, config);
            window.Redraw();
        }

        // ------------------------------------------------------------------ texts

        protected override void Fill()
        {
            var building = mining.Buildings.Ledger.Find(target.Id);
            if (building == null) return;
            var config = SorterRules.OrDefault(building.Config);
            var program = mining.Elevator.Freight.Program;
            contractLabel.text = Localization.Text("sorter.contractFirst");
            ScreenKit.SetActive(contract, contractLabel, SorterRules.ContractFirst(config));
            fiftyLabel.text = Localization.Text("sorter.preset5050");
            restLabel.text = Localization.Text("sorter.presetRest");
            for (int o = 0; o < SorterRules.Outlets; o++) FillRow(rows[o], o, config, program, building);
        }

        private void FillRow(OutletRow row, int outlet, int[] config, FreightProgram program, Building building)
        {
            var mode = SorterRules.Mode(config, outlet);
            int chains = mining.Beams ? mining.Beams.LinkCount(new BeamLinkRef(BeamDevice.Building, building.Id, outlet)) : 0;
            row.Title.text = Localization.Format("sorter.outlet", (char)('A' + outlet));
            row.State.text = SorterText.Outlet(config, outlet, program) + "  ·  " +
                (chains > 0 ? Localization.Format("sorter.chains", chains) : Localization.Text("sorter.noChain"));
            row.ModeLabel.text = Localization.Text("sorter.mode." + (int)mode);
            ScreenKit.SetActive(row.Mode, row.ModeLabel, mode != SorterMode.Off);
            bool share = mode == SorterMode.Share || mode == SorterMode.Priority;
            row.Down.gameObject.SetActive(share);
            row.Up.gameObject.SetActive(share);
            row.DownLabel.text = Localization.Text(mode == SorterMode.Priority ? "sorter.placeDown" : "sorter.weightDown");
            row.UpLabel.text = Localization.Text(mode == SorterMode.Priority ? "sorter.placeUp" : "sorter.weightUp");
            row.Measured.text = chains > 0 ? StoragePart.Measured(mining, building.Outflow.Rate(outlet + 1, Time.time)) : string.Empty;
            row.Rate.Value.text = StoragePart.RateText(SorterRules.Rate(config, outlet));
            bool waits = SorterRules.Waits(config, outlet);
            // Nobody waits for an outlet that is off or only takes what is left.
            StoragePart.Show((RectTransform)row.Wait.transform, mode != SorterMode.Off && mode != SorterMode.Overflow);
            row.WaitLabel.text = Localization.Text(waits ? "sorter.blocked.wait" : "sorter.blocked.skip");
            ScreenKit.SetActive(row.Wait, row.WaitLabel, waits);
            int mask = SorterRules.Mask(config, outlet);
            int used = 0;
            var materials = program.Materials;
            for (int i = 0; i < materials.Count && used < MaterialButtons; i++)
            {
                var material = materials[i].Id;
                if (!HarvestInventory.IsResource(material) || material == MaterialId.Water) continue;
                row.MaterialIds[used] = material;
                row.Materials[used].gameObject.SetActive(true);
                row.MaterialLabels[used].text = material.Name();
                ScreenKit.SetActive(row.Materials[used], row.MaterialLabels[used], mode == SorterMode.Filter && (mask & SorterRules.Bit(material)) != 0);
                used++;
            }
            for (int i = used; i < MaterialButtons; i++) row.Materials[i].gameObject.SetActive(false);
        }
    }
}
