using System.Text;
using PlanetHarvest.Audio;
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
    /// <summary>Texts of sorter rules (screen, benchmark report).</summary>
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
                case SorterMode.Share: return Localization.Format("unit.percent", SorterRules.Percent(config, outlet));
                case SorterMode.Priority: return Localization.Format("storage.priority", SorterRules.Weight(config, outlet));
                default: return Localization.Text("sorter.mode." + (int)mode);
            }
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
    /// Face of a sorter (part of the building window, ENTSCHEIDUNGEN.md #238). On top the two modes of the device as large
    /// tiles, "sort" and "split", beside them "contract first"; below what waits inside, a bin per material (each has its own
    /// buffer in a sorter, a full bin turns its frame ochre). Then the page of the mode, one lane per outlet A/B/C with its
    /// lamp, flow dashes and target, its limit per minute and what happens while it is blocked:
    /// sort: the program materials as symbol tiles (a click names one, those that leave elsewhere are dimmed) and the tile
    /// "rest", which one outlet can have; split: the ratio as a bar with two handles (<see cref="RatioBar"/>) and the percent
    /// of each outlet as a number. An outlet that is blocked or has no chain gets an ochre frame. Modes of single outlets from
    /// older saves are only named; the next click on the outlet replaces them. Every change goes through
    /// <see cref="EarthMining.ConfigureSorter(int, int[])"/> (a guest asks the host).
    /// </summary>
    public sealed class SorterScreen : DevicePart
    {
        public const string PartName = "Sortierregeln";
        public const string SortButton = "Sortierer:Sortieren", SplitButton = "Sortierer:Splitten", HalvesButton = "Sortierer:5050",
            ThirdsButton = "Sortierer:Drittel", RatioName = "Sortierer:Verhältnis";
        public const string RestPrefix = "SorterRest:", MaterialPrefix = "SorterMaterial:";
        public const int MaterialButtons = HarvestInventory.MaterialSlots - 1;
        /// <summary>Field with the bins of the content.</summary>
        public const string BinsName = "Sortierbestand";
        private const float ModeWidth = 132, ModeHeight = 34, BinsY = 38, BinsHeight = 37, PageY = 79, RatioHeight = 112, RatioInset = 20;
        private const float LaneGap = 4, MaterialX = 11, MaterialGap = 3, SymbolSize = 18, Tile = 24;
        private const float BinWidth = 9, BinIcon = 18, WidestBin = 48;

        /// <summary>What waits inside of one material: its symbol and a column that is full at the buffer of a material.</summary>
        private sealed class Bin
        {
            public RectTransform Box;
            public Image Symbol, Full;
            public Glide Column;
            public MaterialId Material;
        }

        /// <summary>An outlet on one of the two pages; what belongs to the other page stays null.</summary>
        private sealed class OutletRow
        {
            public TextMeshProUGUI Title, State, Measured, WaitLabel;
            public Image Lamp, Warning;
            public FlowDashes Flow;
            public Button Wait;
            public StoragePart.Stepper Rate;
            // Split
            public TextMeshProUGUI Percent;
            // Sort
            public Button Rest;
            public TextMeshProUGUI RestLabel, Explain, Peek;
            public Button[] Materials;
            public TextMeshProUGUI[] MaterialLabels;
            public Image[] MaterialSymbols;
            public MaterialId[] MaterialIds;
            /// <summary>Tiles laid out so far, and the one under the pointer or focus (-1 = none).</summary>
            public int Placed, Looked = -1;
        }

        private readonly OutletRow[] sortRows = new OutletRow[SorterRules.Outlets], splitRows = new OutletRow[SorterRules.Outlets];
        private readonly Bin[] bins = new Bin[MaterialButtons];
        private int binsPlaced = -1, shownSorter;
        private RectTransform sortPage, splitPage;
        private Button sort, split, contract;
        private TextMeshProUGUI sortLabel, splitLabel, contractLabel, ratioHint, halvesLabel, thirdsLabel;
        private RatioBar ratio;
        private float width, filledAt;

        protected override string ObjectName => PartName;
        public override GameObject First => (splitPage.gameObject.activeSelf ? split : sort).gameObject;

        protected override void Build(float w, float h)
        {
            width = w;
            (sort, sortLabel) = Pill(root, SortButton, 0, 0, ModeWidth, ModeHeight, 14, () => Apply(SorterRules.WithDevice(Config, false)), ButtonVoice.Tab);
            StoragePart.Face(sort, sortLabel, IconKit.Get(Icon.ActList), 16);
            (split, splitLabel) = Pill(root, SplitButton, ModeWidth + 4, 0, ModeWidth, ModeHeight, 14, () => Apply(SorterRules.WithDevice(Config, true)), ButtonVoice.Tab);
            StoragePart.Face(split, splitLabel, IconKit.Get(Icon.ActFlow), 16);
            // An extra of both modes: smaller, and set apart from the choice.
            const float extra = 2 * ModeWidth + 16;
            (contract, contractLabel) = Pill(root, "Sortierer:Auftrag", extra, (ModeHeight - 26) * .5f, w - extra, 26, 12,
                ToggleContract, ButtonVoice.None);
            StoragePart.Face(contract, contractLabel, IconKit.Get(Icon.ActUpgrade), 14);
            BuildBins(w);

            sortPage = Page("Seite:Sortieren", w, h - PageY);
            float step = (h - PageY + LaneGap) / SorterRules.Outlets;
            for (int o = 0; o < SorterRules.Outlets; o++) sortRows[o] = MakeSortRow(o, o * step, w, step - LaneGap);

            splitPage = Page("Seite:Splitten", w, h - PageY);
            BuildRatio(w);
            float top = RatioHeight + LaneGap;
            step = (h - PageY - top + LaneGap) / SorterRules.Outlets;
            for (int o = 0; o < SorterRules.Outlets; o++) splitRows[o] = MakeSplitRow(o, top + o * step, w, step - LaneGap);
            splitPage.gameObject.SetActive(false);
        }

        private RectTransform Page(string name, float w, float h)
        {
            var page = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            page.SetParent(root, false);
            page.anchorMin = page.anchorMax = page.pivot = Vector2.up;
            page.anchoredPosition = new Vector2(0, -PageY);
            page.sizeDelta = new Vector2(w, h);
            return page;
        }

        /// <summary>The ratio: a sentence, the slider, and two common ratios as tiles.</summary>
        private void BuildRatio(float w)
        {
            const float gap = 4;
            var field = ScreenKit.Panel(splitPage, "Verhältnis", 0, 0, w, RatioHeight, 14).rectTransform;
            ratioHint = Text(field, "Erklärung", 12, 4, w - 24, 20, 12, UiKit.Muted, TextRole.Caption);
            ratio = RatioBar.Make(field, RatioName, RatioInset, 28, w - 2 * RatioInset, 42);
            ratio.Moved += ShowRatio;
            ratio.Changed += () => Apply(SorterRules.WithSplit(Config, ratio.Share(0), ratio.Share(1), ratio.Share(2)));
            float tile = (w - 24 - gap) * .5f;
            Button preset;
            (preset, halvesLabel) = Pill(field, HalvesButton, 12, 78, tile, 26, 12, () => Preset(1, 1, 0));
            StoragePart.Tight(halvesLabel, 6, tile - 12, 26);
            // Exact thirds; the slider itself only knows steps of 5 %.
            (preset, thirdsLabel) = Pill(field, ThirdsButton, 12 + tile + gap, 78, tile, 26, 12, () => Preset(1, 1, 1));
            StoragePart.Tight(thirdsLabel, 6, tile - 12, 26);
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

        /// <summary>What a lane shows on both pages: where the outlet leads, what it measures, its limit and what a blockade does.</summary>
        private OutletRow MakeRow(RectTransform page, string prefix, int outlet, float y, float w, float h, float bottomY, out RectTransform box)
        {
            var row = new OutletRow();
            box = ScreenKit.Panel(page, "Ausgang", 0, y, w, h, 14).rectTransform;
            UiKit.Box(box, 0, 8, 4, h - 16, BuildingModels.OutletColor(outlet)).name = "Farbe";
            row.Warning = UiKit.Box(box, 0, 0, w, h, UiKit.Selection);
            row.Warning.name = "Warnrahmen";
            UiKit.Outline(row.Warning, 14);

            row.Lamp = UiGauges.Lamp(box, "Lampe", 12, 8);
            row.Title = Text(box, "Name", 30, 3, 74, 22, 13, UiKit.Paper, TextRole.Caption, true);
            row.Flow = UiGauges.Flow(box, "Fluss", 108, 11, 34, 6, UiKit.Cyan, 3);
            row.State = Text(box, "Zustand", 150, 3, w - 150 - 114, 22, 12, UiKit.Paper, TextRole.Caption);

            row.Measured = Text(box, "Gemessen", 12, bottomY, 104, Tile, 12, UiKit.Paper, TextRole.Caption);
            row.Rate = StoragePart.MakeStepper(box, prefix + "Rate:" + outlet, 120, bottomY, 136, Tile, 22, direction => Rate(outlet, direction));
            (row.Wait, row.WaitLabel) = Pill(box, prefix + "Wait:" + outlet, w - 156, bottomY, 148, Tile, 12,
                () => ToggleWait(outlet), ButtonVoice.None);
            StoragePart.Tight(row.WaitLabel, 4, 140, Tile);
            return row;
        }

        private OutletRow MakeSplitRow(int outlet, float y, float w, float h)
        {
            var row = MakeRow(splitPage, "Split", outlet, y, w, h, h - Tile - 6, out var box);
            row.Percent = Text(box, "Prozent", w - 108, 2, 96, 28, 20, UiKit.Paper, TextRole.Value, true, TextAlignmentOptions.MidlineRight);
            return row;
        }

        private OutletRow MakeSortRow(int outlet, float y, float w, float h)
        {
            const float sentenceY = 54;
            var row = MakeRow(sortPage, "Sorter", outlet, y, w, h, h - Tile - 4, out var box);
            (row.Rest, row.RestLabel) = Pill(box, RestPrefix + outlet, w - 108, 3, 100, Tile, 12, () => Apply(SorterRules.WithRest(Config, outlet)));
            StoragePart.Tight(row.RestLabel, 4, 92, Tile);

            row.Materials = new Button[MaterialButtons];
            row.MaterialLabels = new TextMeshProUGUI[MaterialButtons];
            row.MaterialSymbols = new Image[MaterialButtons];
            row.MaterialIds = new MaterialId[MaterialButtons];
            for (int i = 0; i < MaterialButtons; i++)
            {
                int index = i;
                (row.Materials[i], row.MaterialLabels[i]) = Pill(box, MaterialPrefix + outlet + ":" + i, MaterialX, 29, 30, 25, 11,
                    () => Apply(SorterRules.WithMaterial(Config, outlet, row.MaterialIds[index])));
                row.MaterialSymbols[i] = UiKit.Picture((RectTransform)row.Materials[i].transform, "Symbol", null, 4, 1.5f, SymbolSize, SymbolSize);
                // The tiles carry no names: the one looked at (pointer, keyboard, gamepad) is named at the end of the line below.
                var look = row.Materials[i].gameObject.AddComponent<EventTrigger>();
                On(look, EventTriggerType.PointerEnter, () => Look(row, index));
                On(look, EventTriggerType.Select, () => Look(row, index));
                On(look, EventTriggerType.PointerExit, () => Leave(row, index));
                On(look, EventTriggerType.Deselect, () => Leave(row, index));
                row.Materials[i].gameObject.SetActive(false);
            }
            row.Explain = Text(box, "Erklärung", 12, sentenceY, 250, 22, 12, UiKit.Muted, TextRole.Caption);
            row.Peek = Text(box, "Materialname", 270, sentenceY, w - 278, 22, 12, UiKit.Cyan, TextRole.Caption, true, TextAlignmentOptions.MidlineRight);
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


        private int[] Config => SorterRules.OrDefault(mining.ShownConfig(target.Id));

        private void Rate(int outlet, int direction) =>
            Apply(SorterRules.WithRate(Config, outlet, StorageRules.StepOf(StorageRules.RateSteps, SorterRules.Rate(Config, outlet), direction)));

        private void ToggleContract()
        {
            bool on = !SorterRules.ContractFirst(Config);
            UiSound.Toggle(on);
            Apply(SorterRules.WithContractFirst(Config, on));
        }

        private void ToggleWait(int outlet)
        {
            bool on = !SorterRules.Waits(Config, outlet);
            UiSound.Toggle(on);
            Apply(SorterRules.WithWaits(Config, outlet, on));
        }

        private void Preset(int a, int b, int c)
        {
            // Another ratio than the one the slider may still be waiting for.
            ratio.Forget();
            Apply(SorterRules.WithSplit(Config, a, b, c));
        }

        /// <summary>Null: the click changes nothing (a mode that is on already, a material that leaves there anyway).</summary>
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
            // A guest sees its own click at once, the host's answer replaces it.
            var config = Config;
            var program = mining.Elevator.Freight.Program;
            bool splits = SorterRules.Splits(config);
            sortLabel.text = Localization.Text("sorter.device.sort");
            splitLabel.text = Localization.Text("sorter.device.split");
            ScreenKit.SetActive(sort, sortLabel, !splits);
            ScreenKit.SetActive(split, splitLabel, splits);
            contractLabel.text = Localization.Text("sorter.contractFirst");
            ScreenKit.SetActive(contract, contractLabel, SorterRules.ContractFirst(config));
            // A window that closed under the pointer gets no "left the tile": forget the name when it opens again.
            if (Time.unscaledTime - filledAt > 1)
                for (int o = 0; o < SorterRules.Outlets; o++) Leave(sortRows[o], sortRows[o].Looked);
            filledAt = Time.unscaledTime;
            if (shownSorter != building.Id)
            {
                shownSorter = building.Id;
                ratio.Forget();
            }
            FillBins(program, building.Content);
            StoragePart.Show(sortPage, !splits);
            StoragePart.Show(splitPage, splits);
            if (splits) FillSplit(config, building);
            else for (int o = 0; o < SorterRules.Outlets; o++) FillSort(sortRows[o], o, config, program, building);
        }

        private void FillSplit(int[] config, Building building)
        {
            ratioHint.text = Localization.Text("sorter.ratio");
            halvesLabel.text = Localization.Text("sorter.preset5050");
            thirdsLabel.text = Localization.Text("sorter.presetThirds");
            ratio.Set(SorterRules.Percent(config, 0), SorterRules.Percent(config, 1));
            ShowRatio();
            for (int o = 0; o < SorterRules.Outlets; o++) FillRow(splitRows[o], o, config, building, SorterRules.Part(config, o) > 0);
        }

        /// <summary>The numbers follow the handles while they move.</summary>
        private void ShowRatio()
        {
            for (int o = 0; o < SorterRules.Outlets; o++)
            {
                int share = ratio.Share(o);
                splitRows[o].Percent.text = Localization.Format("unit.percent", share);
                splitRows[o].Percent.color = share > 0 ? UiKit.Paper : UiKit.Muted;
            }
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

        /// <summary>The parts both pages have; <paramref name="on"/> = the outlet hands anything out.</summary>
        private void FillRow(OutletRow row, int outlet, int[] config, Building building, bool on)
        {
            int chains = mining.Beams ? mining.Beams.LinkCount(new BeamLinkRef(BeamDevice.Building, building.Id, outlet)) : 0;
            var chain = chains > 0 ? StoragePart.ChainFrom(mining, building.Id, outlet) : null;
            float rate = building.Outflow.Rate(outlet + 1, Time.time);
            bool linked = chains > 0, blocked = on && linked && Blocked(building, config, outlet, rate);
            bool warning = on && (!linked || blocked), moving = on && linked && StoragePart.Moving(mining, chain, rate);
            row.Title.text = Localization.Format("sorter.outlet", (char)('A' + outlet));
            StoragePart.WriteName(row.State, !linked ? Localization.Text("sorter.noChain")
                : chains == 1 && chain != null ? LinkHud.TargetName(mining, chain) : Localization.Format("sorter.chains", chains));
            row.State.color = warning ? UiKit.Selection : linked ? UiKit.Paper : UiKit.Muted;
            StoragePart.Signal(row.Lamp, on, warning, moving);
            StoragePart.Dashes(row.Flow, on, moving);
            StoragePart.Show(row.Warning.rectTransform, warning);

            row.Measured.text = !linked ? string.Empty : blocked ? Localization.Text("rules.blocked") : StoragePart.Measured(mining, rate);
            row.Measured.color = blocked ? UiKit.Selection : UiKit.Paper;
            row.Rate.Value.text = StoragePart.RateText(SorterRules.Rate(config, outlet));
            bool waits = SorterRules.Waits(config, outlet);
            // Nobody waits for an outlet that is off or only takes what is left.
            StoragePart.Show((RectTransform)row.Wait.transform, on && SorterRules.Mode(config, outlet) != SorterMode.Overflow);
            row.WaitLabel.text = Localization.Text(waits ? "rules.blocked.wait" : "rules.blocked.skip");
            ScreenKit.SetActive(row.Wait, row.WaitLabel, waits);
        }

        private void FillSort(OutletRow row, int outlet, int[] config, FreightProgram program, Building building)
        {
            var mode = SorterRules.Mode(config, outlet);
            int mask = SorterRules.Mask(config, outlet);
            bool rest = mode == SorterMode.Rest, nothing = mode == SorterMode.Off || (mode == SorterMode.Filter && mask == 0);
            FillRow(row, outlet, config, building, !nothing);
            row.RestLabel.text = Localization.Text("sorter.mode." + (int)SorterMode.Rest);
            ScreenKit.SetActive(row.Rest, row.RestLabel, rest);
            row.Explain.text = nothing ? Localization.Text("sorter.noFilter")
                : rest || mode == SorterMode.Filter ? Localization.Text("rules.sorter." + (int)mode)
                : Localization.Format("sorter.legacy", SorterText.Outlet(config, outlet, program));
            row.Explain.color = UiKit.Muted;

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
