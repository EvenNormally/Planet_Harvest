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
    /// Rules screen of a sorter (FieldMenu.Sorter, ENTSCHEIDUNGEN.md #238): E at the sorter opens it
    /// (<see cref="BuildingRegistry.SorterOpened"/>). One panel per outlet A/B/C: mode (off, filter, share, rest), weight of a
    /// share, the program materials of a filter, how many chains are linked. Two presets: 50/50 on A and B, everything to A.
    /// Every change goes through <see cref="EarthMining.ConfigureSorter(int, int[])"/> (a guest sends "sorter_config").
    /// Esc/B close it. Texts are rebuilt only when the rules, the links or the language changed.
    /// </summary>
    public sealed class SorterScreen : MonoBehaviour
    {
        public const string ObjectName = "Sortierregeln";
        public const int MaterialButtons = HarvestInventory.MaterialSlots - 1;
        private const float Width = 1080, Height = 700, PanelHeight = 168, PanelGap = 10, ListY = 70;

        private sealed class OutletRow
        {
            public RectTransform Root;
            public TextMeshProUGUI Title, State;
            public Button Mode, Down, Up;
            public TextMeshProUGUI ModeLabel, DownLabel, UpLabel;
            public readonly Button[] Materials = new Button[MaterialButtons];
            public readonly TextMeshProUGUI[] MaterialLabels = new TextMeshProUGUI[MaterialButtons];
            public readonly MaterialId[] MaterialIds = new MaterialId[MaterialButtons];
        }

        private EarthMining mining;
        private RectTransform veil, card;
        private readonly OutletRow[] rows = new OutletRow[SorterRules.Outlets];
        private TextMeshProUGUI title, summary, footer, fiftyLabel, restLabel;
        private bool open, pending, subscribed;
        private int shownSignature = int.MinValue;

        /// <summary>Building id of the sorter the screen was opened at (0 = none).</summary>
        public int Sorter { get; private set; }

        public void Initialize(EarthMining owner, RectTransform screen)
        {
            mining = owner;
            veil = ScreenKit.Veil(screen, ObjectName, out card, new Vector2(Width, Height));
            var background = card.gameObject.AddComponent<Image>();
            background.color = UiKit.Deep;
            background.raycastTarget = true;
            UiKit.Round(background, 30);
            ScreenKit.Rim(background, new Color32(58, 224, 255, 110), 3);
            title = UiKit.Label(card, UiKit.Font, 28, 14, 520, 36, 30, UiKit.Paper, TextRole.Title, true);
            title.name = "Titel";
            summary = UiKit.Label(card, UiKit.Font, 28, 46, Width - 56, 22, 13, UiKit.Mint, TextRole.Value, false);
            summary.name = "Zusammenfassung";
            Button fifty, rest;
            (fifty, fiftyLabel) = ScreenKit.Pill(card, Width - 420, 16, 190, 32, 13, () => Apply(Preset(true)));
            fifty.name = "Sortierer:5050";
            (rest, restLabel) = ScreenKit.Pill(card, Width - 220, 16, 190, 32, 13, () => Apply(Preset(false)));
            rest.name = "Sortierer:AllesA";
            for (int o = 0; o < SorterRules.Outlets; o++) rows[o] = MakeRow(o, ListY + o * (PanelHeight + PanelGap));
            footer = ScreenKit.KeyHint(card, 28, Height - 36, Width - 56, TextAlignmentOptions.Midline);
            footer.name = "Fußzeile";
            veil.gameObject.SetActive(false);
            Subscribe();
        }

        private OutletRow MakeRow(int outlet, float y)
        {
            var row = new OutletRow();
            var panel = ScreenKit.Panel(card, "Ausgang", 20, y, Width - 40, PanelHeight, 16);
            row.Root = panel.rectTransform;
            var stripe = UiKit.Box(row.Root, 0, 0, 8, PanelHeight, BuildingModels.OutletColor(outlet));
            stripe.name = "Farbe";
            row.Title = UiKit.Label(row.Root, UiKit.Font, 20, 8, 200, 28, 18, UiKit.Paper, TextRole.Heading, true);
            row.State = UiKit.Label(row.Root, UiKit.Font, 220, 10, 460, 24, 13, UiKit.Muted, TextRole.Body, false);
            (row.Mode, row.ModeLabel) = ScreenKit.Pill(row.Root, Width - 440, 8, 140, 30, 13, () => NextMode(outlet));
            row.Mode.name = "SorterMode:" + outlet;
            (row.Down, row.DownLabel) = ScreenKit.Pill(row.Root, Width - 292, 8, 120, 30, 13, () => Weight(outlet, -1));
            row.Down.name = "SorterWeightDown:" + outlet;
            (row.Up, row.UpLabel) = ScreenKit.Pill(row.Root, Width - 166, 8, 120, 30, 13, () => Weight(outlet, 1));
            row.Up.name = "SorterWeightUp:" + outlet;
            const float buttonW = 140, buttonH = 30, gap = 6;
            int perLine = 6;
            for (int i = 0; i < MaterialButtons; i++)
            {
                int index = i;
                float bx = 20 + (i % perLine) * (buttonW + gap), by = 48 + (i / perLine) * (buttonH + gap);
                (row.Materials[i], row.MaterialLabels[i]) = ScreenKit.Pill(row.Root, bx, by, buttonW, buttonH, 12, () => Toggle(outlet, index));
                row.Materials[i].name = "SorterMaterial:" + outlet + ":" + i;
                row.Materials[i].gameObject.SetActive(false);
            }
            return row;
        }

        private void Subscribe()
        {
            if (subscribed || !mining || !mining.Buildings) return;
            mining.Buildings.SorterOpened += OnSorterOpened;
            subscribed = true;
        }

        private void OnDestroy()
        {
            if (subscribed && mining && mining.Buildings) mining.Buildings.SorterOpened -= OnSorterOpened;
        }

        private void OnSorterOpened(int id)
        {
            Sorter = id;
            pending = true;
        }

        // ------------------------------------------------------------------ changes

        private Building Current => mining && mining.Buildings ? mining.Buildings.Ledger.Find(Sorter) : null;

        private int[] Config => SorterRules.OrDefault(Current?.Config);

        private void NextMode(int outlet)
        {
            var config = Config;
            var mode = (SorterMode)(((int)SorterRules.Mode(config, outlet) + 1) % 4);
            Apply(SorterRules.With(config, outlet, mode, SorterRules.Mask(config, outlet), SorterRules.Weight(config, outlet)));
        }

        private void Weight(int outlet, int step)
        {
            var config = Config;
            int weight = Mathf.Clamp(SorterRules.Weight(config, outlet) + step, 1, SorterRules.MaxWeight);
            Apply(SorterRules.With(config, outlet, SorterRules.Mode(config, outlet), SorterRules.Mask(config, outlet), weight));
        }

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
            return new[] { (int)SorterMode.Share, 0, 1, (int)SorterMode.Share, 0, 1, (int)SorterMode.Off, 0, 1 };
        }

        private void Apply(int[] config)
        {
            if (config == null || Current == null) return;
            mining.ConfigureSorter(Sorter, config);
            shownSignature = int.MinValue;
        }

        // ------------------------------------------------------------------ frame

        private void Update()
        {
            if (!mining) return;
            Subscribe();
            if (pending)
            {
                pending = false;
                if (mining.Menu == FieldMenu.Closed) mining.OpenMenu(FieldMenu.Sorter);
            }
            bool wanted = mining.Menu == FieldMenu.Sorter;
            // The sorter was removed while the screen is open.
            if (wanted && Current == null) { mining.CloseMenu(); wanted = false; }
            if (wanted != open)
            {
                open = wanted;
                veil.gameObject.SetActive(open);
                shownSignature = int.MinValue;
                if (open)
                {
                    veil.SetAsLastSibling();
                    Refresh();
                    if (EventSystem.current) EventSystem.current.SetSelectedGameObject(rows[0].Mode.gameObject);
                }
            }
            if (!open) return;
            if (Signature() != shownSignature) Refresh();
        }

        private int Signature()
        {
            unchecked
            {
                int hash = Localization.Revision * 31 + Sorter;
                hash = hash * 31 + (mining.Buildings ? mining.Buildings.Ledger.Revision : 0);
                hash = hash * 31 + (mining.Beams ? mining.Beams.LayoutRevision : 0);
                var building = Current;
                if (building?.Content != null) hash = hash * 31 + (int)(building.Content.Amount / HarvestInventory.CubicMetre);
                return hash;
            }
        }

        private void Refresh()
        {
            shownSignature = Signature();
            var building = Current;
            if (building == null) return;
            var config = SorterRules.OrDefault(building.Config);
            var program = mining.Elevator.Freight.Program;
            title.text = Localization.Text("sorter.title");
            summary.text = SorterText.Summary(config, program) + "  ·  " +
                Localization.Format("sorter.waiting", building.Content.Amount / HarvestInventory.CubicMetre);
            footer.text = UiText.Keys(Localization.Text("sorter.footer"));
            fiftyLabel.text = Localization.Text("sorter.preset5050");
            restLabel.text = Localization.Text("sorter.presetRest");
            for (int o = 0; o < SorterRules.Outlets; o++) FillRow(rows[o], o, config, program, building.Id);
        }

        private void FillRow(OutletRow row, int outlet, int[] config, FreightProgram program, int id)
        {
            var mode = SorterRules.Mode(config, outlet);
            int chains = mining.Beams ? mining.Beams.LinkCount(new BeamLinkRef(BeamDevice.Building, id, outlet)) : 0;
            row.Title.text = Localization.Format("sorter.outlet", (char)('A' + outlet));
            row.State.text = SorterText.Outlet(config, outlet, program) + "  ·  " +
                (chains > 0 ? Localization.Format("sorter.chains", chains) : Localization.Text("sorter.noChain"));
            row.ModeLabel.text = Localization.Text("sorter.mode." + (int)mode);
            ScreenKit.SetActive(row.Mode, row.ModeLabel, mode != SorterMode.Off);
            bool share = mode == SorterMode.Share;
            row.Down.gameObject.SetActive(share);
            row.Up.gameObject.SetActive(share);
            row.DownLabel.text = Localization.Text("sorter.weightDown");
            row.UpLabel.text = Localization.Text("sorter.weightUp");
            int mask = SorterRules.Mask(config, outlet);
            int used = 0;
            var materials = program.Materials;
            for (int i = 0; i < materials.Count && used < MaterialButtons; i++)
            {
                var material = materials[i].Id;
                if (!HarvestInventory.IsResource(material) || SorterRules.Bit(material) == 0) continue;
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
