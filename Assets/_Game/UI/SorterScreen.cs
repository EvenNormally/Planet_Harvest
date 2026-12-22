using System.Text;
using PlanetHarvest.Buildings;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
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
    /// Rules of a sorter (part of the building window, ENTSCHEIDUNGEN.md #238): one lane per outlet A/B/C with its lamp, flow
    /// dashes and target, its mode (<see cref="SorterMode"/>), the program materials as symbol tiles (a click assigns one, the
    /// ones it does not hand out are dimmed), the weight of a share or place of a priority outlet as a segment bar, the limit
    /// per minute and what happens while it is blocked. An outlet that is blocked or has no chain gets an ochre frame. On top
    /// "contract first" and two presets: 50/50 on A and B, everything to A; below them what waits inside, a bin per material
    /// (each material has its own buffer in a sorter, a full bin turns its frame ochre). Every change goes through
    /// <see cref="EarthMining.ConfigureSorter(int, int[])"/> (a guest asks the host).
    /// </summary>
    public sealed class SorterScreen : DevicePart
    {
        public const string PartName = "Sortierregeln";
        public const int MaterialButtons = HarvestInventory.MaterialSlots - 1;
        /// <summary>Field with the bins of the content.</summary>
        public const string BinsName = "Sortierbestand";
        private const float BinsY = 30, BinsHeight = 37, ListY = 71, MaterialX = 11, MaterialGap = 3, SymbolSize = 18;
        private const float BinWidth = 9, BinIcon = 18, WidestBin = 48;

        /// <summary>What waits inside of one material: its symbol and a column that is full at the buffer of a material.</summary>
        private sealed class Bin
        {
            public RectTransform Box;
            public Image Symbol, Full;
            public Glide Column;
            public MaterialId Material;
        }

        private sealed class OutletRow
        {
            public TextMeshProUGUI Title, State, Explain, Peek;
            public Image Lamp, Warning;
            public FlowDashes Flow;
            public Button Mode, Wait;
            public TextMeshProUGUI ModeLabel, WaitLabel, Measured;
            public StoragePart.Stepper Weight, Rate;
            public readonly Button[] Materials = new Button[MaterialButtons];
            public readonly TextMeshProUGUI[] MaterialLabels = new TextMeshProUGUI[MaterialButtons];
            public readonly Image[] MaterialSymbols = new Image[MaterialButtons];
            public readonly MaterialId[] MaterialIds = new MaterialId[MaterialButtons];
            /// <summary>Tiles laid out so far, and the one under the pointer or focus (-1 = none).</summary>
            public int Placed, Looked = -1;
        }

        private readonly OutletRow[] rows = new OutletRow[SorterRules.Outlets];
        private readonly Bin[] bins = new Bin[MaterialButtons];
        private int binsPlaced = -1;
        private Button contract;
        private TextMeshProUGUI contractLabel, fiftyLabel, restLabel;
        private float width, filledAt;

        protected override string ObjectName => PartName;
        public override GameObject First => rows[0].Mode.gameObject;

        protected override void Build(float w, float h)
        {
            const float order = 174, all = 110;
            float fifty = w - order - all - 8;
            width = w;
            (contract, contractLabel) = Pill(root, "Sortierer:Auftrag", 0, 0, order, 26, 12,
                () => Apply(SorterRules.WithContractFirst(Config, !SorterRules.ContractFirst(Config))));
            StoragePart.Face(contract, contractLabel, IconKit.Get(Icon.ActUpgrade), 14);
            Button preset;
            (preset, fiftyLabel) = Pill(root, "Sortierer:5050", order + 4, 0, fifty, 26, 12, () => Apply(Preset(true)));
            StoragePart.Tight(fiftyLabel, 4, fifty - 8, 26);
            (preset, restLabel) = Pill(root, "Sortierer:AllesA", w - all, 0, all, 26, 12, () => Apply(Preset(false)));
            StoragePart.Tight(restLabel, 4, all - 8, 26);
            BuildBins(w);
            float step = (h - ListY) / SorterRules.Outlets;
            for (int o = 0; o < SorterRules.Outlets; o++) rows[o] = MakeRow(o, ListY + o * step, w, step - 4);
        }

        private void BuildBins(float w)
        {
            var field = ScreenKit.Panel(root, BinsName, 0, BinsY, w, BinsHeight, 12).rectTransform;
            for (int i = 0; i < MaterialButtons; i++)
            {
                var bin = bins[i] = new Bin { Box = UiKit.Box(field, 0, 0, WidestBin, BinsHeight, Color.clear).rectTransform };
                bin.Box.name = "Fach";
                bin.Symbol = UiKit.Picture(bin.Box, "Material", null, 0, (BinsHeight - BinIcon) * .5f, BinIcon, BinIcon);
                bin.Full = UiKit.Box(bin.Box, BinIcon + 1, 3, BinWidth + 2, BinsHeight - 6, UiKit.Selection);
                bin.Full.name = "Fach voll";
                bin.Column = UiGauges.Column(bin.Box, "Füllung", BinIcon + 2, 4, BinWidth, BinsHeight - 8, UiKit.Orange);
                bin.Box.gameObject.SetActive(false);
            }
        }

        /// <summary>The bins stand in program order like the material tiles below; an empty one is dimmed.</summary>
        private void FillBins(FreightProgram program, HarvestInventory content)
        {
            int used = 0;
            var materials = program.Materials;
            for (int i = 0; i < materials.Count && used < MaterialButtons; i++)
            {
                var material = materials[i].Id;
                if (!HarvestInventory.IsResource(material) || material == MaterialId.Water) continue;
                var bin = bins[used++];
                if (bin.Material != material)
                {
                    bin.Material = material;
                    bin.Symbol.sprite = GameIcons.Material(material);
                    bin.Column.Shape.color = IconKit.MaterialColor(material);
                }
                float fill = content != null ? (float)(content.AmountOf(material) / (double)HarvestInventory.CubicMetre / SorterRules.BufferCubicMetres) : 0;
                bin.Column.Set(fill);
                StoragePart.Dim(bin.Symbol, fill <= 0);
                StoragePart.Show(bin.Full.rectTransform, fill >= .99f);
            }
            if (binsPlaced == used) return;
            binsPlaced = used;
            float step = Mathf.Min(WidestBin, (width - 2 * MaterialX) / Mathf.Max(1, used));
            for (int i = 0; i < MaterialButtons; i++)
            {
                StoragePart.Show(bins[i].Box, i < used);
                bins[i].Box.anchoredPosition = new Vector2(MaterialX + i * step, 0);
            }
        }

        private OutletRow MakeRow(int outlet, float y, float w, float h)
        {
            const float sentenceY = 55, bottomY = 80, tile = 24;
            var row = new OutletRow();
            var box = ScreenKit.Panel(root, "Ausgang", 0, y, w, h, 14).rectTransform;
            UiKit.Box(box, 0, 8, 4, h - 16, BuildingModels.OutletColor(outlet)).name = "Farbe";
            row.Warning = UiKit.Box(box, 0, 0, w, h, UiKit.Selection);
            row.Warning.name = "Warnrahmen";
            UiKit.Outline(row.Warning, 14);

            // Where it goes: lamp, outlet, dashes, target and the mode.
            row.Lamp = UiGauges.Lamp(box, "Lampe", 12, 8);
            row.Title = Text(box, "Name", 30, 3, 74, 22, 13, UiKit.Paper, TextRole.Caption, true);
            row.Flow = UiGauges.Flow(box, "Fluss", 108, 11, 34, 6, UiKit.Cyan, 3);
            row.State = Text(box, "Zustand", 150, 3, w - 150 - 114, 22, 12, UiKit.Paper, TextRole.Caption);
            (row.Mode, row.ModeLabel) = Pill(box, "SorterMode:" + outlet, w - 108, 3, 100, tile, 12, () => NextMode(outlet));
            StoragePart.Tight(row.ModeLabel, 4, 92, tile);

            for (int i = 0; i < MaterialButtons; i++)
            {
                int index = i;
                (row.Materials[i], row.MaterialLabels[i]) = Pill(box, "SorterMaterial:" + outlet + ":" + i, MaterialX, 29, 30, 25, 11, () => Toggle(outlet, index));
                row.MaterialSymbols[i] = UiKit.Picture((RectTransform)row.Materials[i].transform, "Symbol", null, 4, 1.5f, SymbolSize, SymbolSize);
                // The tiles carry no names: the one looked at (pointer, keyboard, gamepad) is named at the end of the line below.
                var look = row.Materials[i].gameObject.AddComponent<EventTrigger>();
                On(look, EventTriggerType.PointerEnter, () => Look(row, index));
                On(look, EventTriggerType.Select, () => Look(row, index));
                On(look, EventTriggerType.PointerExit, () => Leave(row, index));
                On(look, EventTriggerType.Deselect, () => Leave(row, index));
                row.Materials[i].gameObject.SetActive(false);
            }

            // What it gets: a sentence, or the weight or place as a bar.
            row.Explain = Text(box, "Erklärung", 12, sentenceY, 250, tile, 12, UiKit.Muted, TextRole.Caption);
            row.Weight = StoragePart.MakeStepper(box, "SorterWeight:" + outlet, 12, sentenceY, 210, tile, 24, step => Weight(outlet, step), SorterRules.MaxWeight);
            row.Weight.Down.name = "SorterWeightDown:" + outlet;
            row.Weight.Up.name = "SorterWeightUp:" + outlet;
            row.Peek = Text(box, "Materialname", 270, sentenceY, w - 278, tile, 12, UiKit.Cyan, TextRole.Caption, true, TextAlignmentOptions.MidlineRight);

            row.Measured = Text(box, "Gemessen", 12, bottomY, 104, tile, 12, UiKit.Paper, TextRole.Caption);
            row.Rate = StoragePart.MakeStepper(box, "SorterRate:" + outlet, 120, bottomY, 136, tile, 22, direction => Rate(outlet, direction));
            (row.Wait, row.WaitLabel) = Pill(box, "SorterWait:" + outlet, w - 156, bottomY, 148, tile, 12,
                () => Apply(SorterRules.WithWaits(Config, outlet, !SorterRules.Waits(Config, outlet))));
            StoragePart.Tight(row.WaitLabel, 4, 140, tile);
            return row;
        }

        private static void On(EventTrigger trigger, EventTriggerType type, UnityEngine.Events.UnityAction action)
        {
            var entry = new EventTrigger.Entry { eventID = type };
            entry.callback.AddListener(_ => action());
            trigger.triggers.Add(entry);
        }

        private static void Look(OutletRow row, int index)
        {
            row.Looked = index;
            row.Peek.text = row.MaterialIds[index].Name();
        }

        private static void Leave(OutletRow row, int index)
        {
            if (row.Looked != index) return;
            row.Looked = -1;
            row.Peek.text = string.Empty;
        }

        /// <summary>The tiles share the lane's width evenly, however many materials the program has.</summary>
        private void PlaceMaterials(OutletRow row, int used)
        {
            if (row.Placed == used || used == 0) return;
            row.Placed = used;
            float size = Mathf.Min(40, (width - MaterialX - 8 - (used - 1) * MaterialGap) / used);
            for (int i = 0; i < used; i++)
            {
                var tile = (RectTransform)row.Materials[i].transform;
                tile.anchoredPosition = new Vector2(MaterialX + i * (size + MaterialGap), tile.anchoredPosition.y);
                tile.sizeDelta = new Vector2(size, tile.sizeDelta.y);
                row.MaterialSymbols[i].rectTransform.anchoredPosition = new Vector2((size - SymbolSize) * .5f, -1.5f);
            }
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
            // A window that closed under the pointer gets no "left the tile": forget the name when it opens again.
            if (Time.unscaledTime - filledAt > 1)
                for (int o = 0; o < SorterRules.Outlets; o++) Leave(rows[o], rows[o].Looked);
            filledAt = Time.unscaledTime;
            FillBins(program, building.Content);
            for (int o = 0; o < SorterRules.Outlets; o++) FillRow(rows[o], o, config, program, building);
        }

        /// <summary>Material waits for this outlet, but the target of its chain has not asked for any lately (only the host knows).</summary>
        private bool Blocked(Building building, int[] config, int outlet, float rate)
        {
            if (mining.Crew.IsGuest || rate > 0 || building.Content == null || EarthMining.IsSwitchedOff(building)) return false;
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
            {
                var material = (MaterialId)m;
                if (building.Content.AmountOf(material) >= HarvestInventory.CubicMetre && SorterRules.Serves(config, outlet, material) &&
                    !building.Split.Asked(outlet, material, Time.time)) return true;
            }
            return false;
        }

        private void FillRow(OutletRow row, int outlet, int[] config, FreightProgram program, Building building)
        {
            var mode = SorterRules.Mode(config, outlet);
            int chains = mining.Beams ? mining.Beams.LinkCount(new BeamLinkRef(BeamDevice.Building, building.Id, outlet)) : 0;
            var chain = chains > 0 ? StoragePart.ChainFrom(mining, building.Id, outlet) : null;
            float rate = building.Outflow.Rate(outlet + 1, Time.time);
            bool on = mode != SorterMode.Off, linked = chains > 0, blocked = on && linked && Blocked(building, config, outlet, rate);
            bool warning = on && (!linked || blocked), moving = on && linked && StoragePart.Moving(mining, chain, rate);
            row.Title.text = Localization.Format("sorter.outlet", (char)('A' + outlet));
            StoragePart.WriteName(row.State, !linked ? Localization.Text("sorter.noChain")
                : chains == 1 && chain != null ? LinkHud.TargetName(mining, chain) : Localization.Format("sorter.chains", chains));
            row.State.color = warning ? UiKit.Selection : linked ? UiKit.Paper : UiKit.Muted;
            StoragePart.Signal(row.Lamp, on, warning, moving);
            StoragePart.Dashes(row.Flow, on, moving);
            StoragePart.Show(row.Warning.rectTransform, warning);
            row.ModeLabel.text = Localization.Text("sorter.mode." + (int)mode);
            ScreenKit.SetActive(row.Mode, row.ModeLabel, on);

            bool share = mode == SorterMode.Share, weighted = share || mode == SorterMode.Priority;
            int mask = SorterRules.Mask(config, outlet), weight = SorterRules.Weight(config, outlet);
            if (row.Weight.Root.activeSelf != weighted) row.Weight.Root.SetActive(weighted);
            StoragePart.Show(row.Explain.rectTransform, !weighted);
            if (weighted)
            {
                row.Weight.Value.text = share ? Localization.Format("rules.weightShare", weight, Mathf.RoundToInt(SorterText.ShareOf(config, outlet) * 100))
                    : Localization.Format("storage.priority", weight);
                // In an order the longer bar is served earlier.
                row.Weight.Gauge.Set((share ? weight : SorterRules.MaxWeight + 1 - weight) / (float)SorterRules.MaxWeight);
            }
            else
            {
                bool empty = mode == SorterMode.Filter && mask == 0;
                row.Explain.text = Localization.Text(empty ? "sorter.noFilter" : "rules.sorter." + (int)mode);
                row.Explain.color = empty ? UiKit.Selection : UiKit.Muted;
            }

            row.Measured.text = !linked ? string.Empty : blocked ? Localization.Text("rules.blocked") : StoragePart.Measured(mining, rate);
            row.Measured.color = blocked ? UiKit.Selection : UiKit.Paper;
            row.Rate.Value.text = StoragePart.RateText(SorterRules.Rate(config, outlet));
            bool waits = SorterRules.Waits(config, outlet);
            // Nobody waits for an outlet that is off or only takes what is left.
            StoragePart.Show((RectTransform)row.Wait.transform, on && mode != SorterMode.Overflow);
            row.WaitLabel.text = Localization.Text(waits ? "rules.blocked.wait" : "rules.blocked.skip");
            ScreenKit.SetActive(row.Wait, row.WaitLabel, waits);

            int used = 0;
            var materials = program.Materials;
            for (int i = 0; i < materials.Count && used < MaterialButtons; i++)
            {
                var material = materials[i].Id;
                if (!HarvestInventory.IsResource(material) || material == MaterialId.Water) continue;
                row.MaterialIds[used] = material;
                StoragePart.Show((RectTransform)row.Materials[used].transform, true);
                var symbol = row.MaterialSymbols[used];
                var picture = GameIcons.Material(material);
                if (symbol.sprite != picture) symbol.sprite = picture;
                StoragePart.Dim(symbol, !SorterRules.Serves(config, outlet, material));
                ScreenKit.SetActive(row.Materials[used], row.MaterialLabels[used], mode == SorterMode.Filter && (mask & SorterRules.Bit(material)) != 0);
                used++;
            }
            for (int i = used; i < MaterialButtons; i++) StoragePart.Show((RectTransform)row.Materials[i].transform, false);
            PlaceMaterials(row, used);
            if (row.Looked >= 0) Look(row, row.Looked);
        }
    }
}
