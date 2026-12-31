using System.Collections.Generic;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>Small builders shared by the HUD parts: a rect or a plate at an anchor of the HUD root.</summary>
    public static class HudKit
    {
        /// <summary>Distance of every HUD block from the screen edge (layout pixels).</summary>
        public const float Margin = 16;

        public static RectTransform Rect(RectTransform parent, string name, Vector2 anchor, Vector2 offset, Vector2 size)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
            rect.anchoredPosition = offset;
            rect.sizeDelta = size;
            return rect;
        }

        public static RectTransform Plate(RectTransform parent, string name, Vector2 anchor, Vector2 offset, Vector2 size, Color32 colour, float radius = 12)
        {
            var rect = Rect(parent, name, anchor, offset, size);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = colour;
            image.raycastTarget = false;
            UiKit.Round(image, radius);
            return rect;
        }

        /// <summary>
        /// A single-line label whose rect the caller fits to the text (chips, key rows): no shrinking, no wrapping.
        /// Returns the width the text needs.
        /// </summary>
        public static float Fit(TextMeshProUGUI label, string text, float height)
        {
            label.enableAutoSizing = false;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;
            if (label.text != text) label.text = text;
            float width = Mathf.Ceil(label.GetPreferredValues(text, 9999, 0).x) + 2;
            label.rectTransform.sizeDelta = new Vector2(width, height);
            return width;
        }

        /// <summary>A light strip on the left edge of a plate (cyan = active, ochre = attention).</summary>
        public static Image Edge(RectTransform plate, Color32 colour, float inset = 7)
        {
            var edge = UiKit.Box(plate, 0, inset, 3, 10, colour);
            edge.name = "Leuchtkante";
            edge.rectTransform.anchorMin = new Vector2(0, 0);
            edge.rectTransform.anchorMax = new Vector2(0, 1);
            edge.rectTransform.pivot = new Vector2(0, .5f);
            edge.rectTransform.offsetMin = new Vector2(0, inset);
            edge.rectTransform.offsetMax = new Vector2(3, -inset);
            return edge;
        }
    }

    /// <summary>
    /// Contract strip top left: the contract, a ring for the whole and one cell per required material (icon, delivered
    /// of required, segment bar). Replaces the big contract card; texts change only when the freight state does.
    /// </summary>
    public sealed class ContractStrip : MonoBehaviour
    {
        // 70 high: three rows and the unlock line; the HUD at rest may cover 9 % of the picture at most.
        public const float Width = 300, Height = 70;
        private const int Cells = 3;

        private sealed class Cell
        {
            public RectTransform Rect;
            public Image Icon;
            public TextMeshProUGUI Value;
            public Glide Bar;
        }

        private readonly Cell[] cells = new Cell[Cells];
        private Glide ring;
        private TextMeshProUGUI level, title, note, unlocks, sea;
        private Punch punch;
        private int seenRevision = int.MinValue, seenLanguage = -1, seenSea = int.MinValue, seenPlan = int.MinValue;

        public static ContractStrip Create(RectTransform root, TMP_FontAsset font)
        {
            var plate = HudKit.Plate(root, "Lieferauftrag", new Vector2(0, 1), new Vector2(HudKit.Margin, -14), new Vector2(Width, Height), UiKit.Navy);
            var strip = plate.gameObject.AddComponent<ContractStrip>();
            strip.punch = plate.gameObject.AddComponent<Punch>();
            strip.ring = UiGauges.Ring(plate, "Auftragsring", 10, 9, 38, UiKit.Orange, 5);
            strip.level = UiKit.Label(plate, font, 58, 2, Width - 68, 14, 11, UiKit.Mint, TextRole.Caption, true);
            strip.level.characterSpacing = 2;
            strip.title = UiKit.Label(plate, font, 58, 15, Width - 68, 20, 15, UiKit.Paper, TextRole.Value, true);
            strip.note = UiKit.Label(plate, font, 58, 36, Width - 68, 18, 12, UiKit.Muted, TextRole.Caption);
            // What the stage puts on sale (StageUnlocks): the reason to fill it.
            strip.unlocks = UiKit.Label(plate, font, 10, 55, Width - 20, 14, 11, UiKit.Mint, TextRole.Caption);
            strip.unlocks.textWrappingMode = TextWrappingModes.NoWrap;
            strip.unlocks.overflowMode = TextOverflowModes.Ellipsis;
            // How full the sea still is, while a stage empties it (SeaPlan).
            strip.sea = UiKit.Label(plate, font, Width - 96, 18, 86, 16, 11, UiKit.Mint, TextRole.Caption, true, TextAlignmentOptions.MidlineRight);
            strip.sea.name = "Meerespegel";
            for (int i = 0; i < Cells; i++)
            {
                var cell = new Cell { Rect = HudKit.Rect(plate, "Bedarf " + i, new Vector2(0, 1), new Vector2(58 + i * 80, -36), new Vector2(78, 20)) };
                cell.Icon = UiKit.Box(cell.Rect, 0, 1, 18, 18, Color.white);
                cell.Icon.name = "Symbol";
                cell.Icon.preserveAspect = true;
                cell.Value = UiKit.Label(cell.Rect, font, 21, -2, 56, 16, 11, UiKit.Paper, TextRole.Caption, true);
                cell.Bar = UiGauges.Segments(cell.Rect, "Fortschritt", 21, 15, 52, 4, 6, UiKit.Orange);
                strip.cells[i] = cell;
            }
            return strip;
        }

        /// <summary>A finished contract lifts the strip once.</summary>
        public void Celebrate() => punch.Play();

        /// <param name="seaFill">Share of the sea that is left (0 … 1), below 0 on a world without a sea.</param>
        /// <param name="plan">Running stage of the dismantling; shown once every contract is done, until the finale.</param>
        public void Refresh(EarthFreight cargo, double seaFill = -1, DismantlePlan plan = default)
        {
            // Whole per cent: the reading changes a hundred times while the sea empties, not every frame.
            int seaShown = seaFill < 0 ? -1 : Mathf.CeilToInt((float)(seaFill * 100 - 1e-4));
            int planShown = plan.Signature;
            if (cargo.Revision == seenRevision && Localization.Revision == seenLanguage && seaShown == seenSea && planShown == seenPlan) return;
            seenPlan = planShown;
            seenRevision = cargo.Revision;
            seenLanguage = Localization.Revision;
            seenSea = seaShown;
            const long unit = HarvestInventory.CubicMetre;
            var contracts = cargo.Contracts;
            var contract = contracts.Current;
            bool dismantling = contract == null && plan.Runs;
            level.text = dismantling ? Localization.Format("dismantle.level", plan.Stage, DismantlePlan.StageCount)
                : contract == null ? Localization.Text("hud.contractsDone")
                : Localization.Format("hud.contract", contracts.Completed + 1, contracts.Count, contract.Act.ToUpperInvariant());
            title.text = dismantling ? plan.IsLast ? Localization.Text("dismantle.titleLast") : Localization.Format("dismantle.title", plan.TargetPercent)
                : contract == null ? Localization.Text("hud.freeMining") : contract.Title;
            bool seaStage = seaShown >= 0 && SeaPlan.IsSeaStage(contract);
            sea.gameObject.SetActive(seaStage);
            if (seaStage) sea.text = Localization.Format("hud.sea", seaShown);
            // The sea level stands beside the title, not on it.
            title.rectTransform.sizeDelta = new Vector2(Width - 68 - (seaStage ? 90 : 0), 20);
            ring.Set(dismantling ? plan.Share : contract == null ? 1 : (float)cargo.StageProgressTotal / contract.RequiredVolume);
            note.gameObject.SetActive(contract == null);
            if (dismantling) note.text = Localization.Format("dismantle.rest", (plan.Tenths / 10f).ToString("0.0", System.Globalization.CultureInfo.CurrentCulture));
            else if (contract == null) note.text = Localization.Text("hud.freeMiningHint");
            string opens = contract == null ? string.Empty : StageUnlocks.Headline(contracts.Completed + 1);
            unlocks.gameObject.SetActive(opens.Length > 0 || dismantling);
            // While the planet is taken apart the line names what comes next instead of what a stage opens.
            if (dismantling)
                unlocks.text = plan.NextPercent > 0 ? Localization.Format("dismantle.next", plan.NextPercent, Localization.Number(plan.NextCredits))
                    : Localization.Text("dismantle.finale");
            if (opens.Length > 0)
            {
                // Long names ("Präzisionsroboter, Vermessungsstation, P…"): name fewer and count the rest instead of cutting one.
                string line = Localization.Format("hud.unlocks", opens);
                for (int most = 2; most >= 1 && unlocks.GetPreferredValues(line).x > Width - 20; most--)
                    line = Localization.Format("hud.unlocks", StageUnlocks.Headline(contracts.Completed + 1, most));
                unlocks.text = line;
            }
            int used = 0;
            if (contract != null)
            {
                // Open requirements first; a contract with more materials than cells shows what is still missing.
                for (int pass = 0; pass < 2 && used < Cells; pass++)
                    foreach (var requirement in contract.Requirements)
                    {
                        // What stands in the stage's container, hangs on the arm or lies in the barrel.
                        long delivered = cargo.StageProgress(requirement.Material);
                        bool done = delivered >= requirement.Volume;
                        if (done != (pass == 1) || used >= Cells) continue;
                        var cell = cells[used++];
                        cell.Icon.sprite = GameIcons.Material(requirement.Material);
                        // Big contracts would not fit "1200/3000": they show the share instead.
                        cell.Value.text = requirement.CubicMetres >= 1000
                            ? Localization.Format("hud.needShare", requirement.Volume > 0 ? delivered * 100 / requirement.Volume : 100)
                            : Localization.Format("hud.need", delivered / unit, requirement.CubicMetres);
                        cell.Value.color = done ? UiKit.Mint : UiKit.Paper;
                        cell.Bar.Shape.color = done ? UiKit.Mint : UiKit.Orange;
                        cell.Bar.Set(requirement.Volume > 0 ? (float)delivered / requirement.Volume : 1);
                    }
            }
            for (int i = 0; i < Cells; i++) cells[i].Rect.gameObject.SetActive(i < used);
        }
    }

    /// <summary>The status chips top right. The first three always show; the others only while they have something to say.</summary>
    public enum HudChip { Planet, Credits, Cabin, Robots, Crew, Frames }

    /// <summary>
    /// Status chips top right: planet share (ring), credits (counting up), cannon, and on demand the robots, the crew
    /// and the frame rate. Each chip is as wide as its text; the row is laid out again only when a chip changed.
    /// </summary>
    public sealed class StatusChips : MonoBehaviour
    {
        public const float ChipHeight = 28, Gap = 6, RowWidth = 330;
        private const int ChipCount = (int)HudChip.Frames + 1, Permanent = 3;

        private sealed class Chip
        {
            public RectTransform Rect;
            public Image Plate, Icon;
            public Glide Ring;
            public TextMeshProUGUI Label;
            public CountUp Counter;
            public Punch Punch;
            public string Text;
            public float Width;
            public bool Shown;
            public Color32 Tone;
        }

        private readonly Chip[] chips = new Chip[ChipCount];
        private bool dirty = true;

        public static StatusChips Create(RectTransform root, TMP_FontAsset font)
        {
            var host = HudKit.Rect(root, "Statusleiste", Vector2.one, new Vector2(-HudKit.Margin, -14), new Vector2(4, ChipHeight));
            var view = host.gameObject.AddComponent<StatusChips>();
            for (int i = 0; i < ChipCount; i++)
            {
                var id = (HudChip)i;
                var chip = new Chip { Rect = HudKit.Plate(host, "Chip " + id, Vector2.one, Vector2.zero, new Vector2(80, ChipHeight), UiKit.Navy, 9), Tone = UiKit.Paper };
                chip.Plate = chip.Rect.GetComponent<Image>();
                chip.Punch = chip.Rect.gameObject.AddComponent<Punch>();
                if (id == HudChip.Planet || id == HudChip.Cabin)
                    chip.Ring = UiGauges.Ring(chip.Rect, "Ring", 7, 5, 18, id == HudChip.Planet ? UiKit.Cyan : UiKit.Orange, 3.5f);
                else
                {
                    chip.Icon = UiKit.Box(chip.Rect, 7, 5, 18, 18, Color.white);
                    chip.Icon.name = "Symbol";
                    chip.Icon.sprite = IconKit.Get(IconOf(id));
                }
                chip.Label = UiKit.Label(chip.Rect, font, 30, 4, 200, 20, 13, UiKit.Paper, TextRole.Value, true);
                HudKit.Fit(chip.Label, string.Empty, 20);
                if (id == HudChip.Credits) chip.Counter = chip.Label.gameObject.AddComponent<CountUp>();
                chip.Rect.gameObject.SetActive(false);
                view.chips[i] = chip;
            }
            return view;
        }

        private static Icon IconOf(HudChip id) => id switch
        {
            HudChip.Credits => Icon.Credits, HudChip.Robots => Icon.Robot, HudChip.Crew => Icon.Star, _ => Icon.Speed
        };

        /// <summary>Ring of the planet or cannon chip.</summary>
        public Glide Ring(HudChip id) => chips[(int)id].Ring;

        /// <summary>Lifts a chip once (quota jump, credits).</summary>
        public void Lift(HudChip id) => chips[(int)id].Punch.Play();

        public float LiftOf(HudChip id) => chips[(int)id].Punch.Amount;

        /// <summary>Shows a chip with a text; nothing happens while text and tone are unchanged.</summary>
        public void Set(HudChip id, string text, Color32 tone)
        {
            var chip = chips[(int)id];
            if (chip.Shown && chip.Text == text && chip.Tone.Equals(tone)) return;
            if (chip.Text != text)
            {
                chip.Text = text;
                // The credit counter writes the label itself while it counts; the chip is sized for the final text.
                float needed = Mathf.Ceil(chip.Label.GetPreferredValues(text, 9999, 0).x) + 2;
                if (chip.Counter == null) chip.Label.text = text;
                chip.Label.rectTransform.sizeDelta = new Vector2(needed, 20);
                chip.Width = 30 + needed + 8;
                chip.Rect.sizeDelta = new Vector2(chip.Width, ChipHeight);
            }
            chip.Tone = tone;
            chip.Label.color = tone;
            if (!chip.Shown)
            {
                chip.Shown = true;
                chip.Rect.gameObject.SetActive(true);
            }
            dirty = true;
        }

        /// <summary>Credits: the number counts up to <paramref name="value"/>.</summary>
        public void SetCredits(long value, string pattern)
        {
            Set(HudChip.Credits, string.Format(pattern, Localization.Number(value)), UiKit.Paper);
            chips[(int)HudChip.Credits].Counter.Set(value, pattern);
        }

        public void Hide(HudChip id)
        {
            var chip = chips[(int)id];
            if (!chip.Shown) return;
            chip.Shown = false;
            chip.Rect.gameObject.SetActive(false);
            dirty = true;
        }

        private void LateUpdate()
        {
            if (!dirty) return;
            dirty = false;
            // First row from the right: the permanent chips. Further rows: what is on demand, wrapped at the row width.
            float x = 0, y = 0;
            bool onDemand = false;
            for (int i = 0; i < ChipCount; i++)
            {
                var chip = chips[i];
                if (!chip.Shown) continue;
                // Whichever chip on demand comes first opens the second row.
                bool opens = i >= Permanent && !onDemand;
                if (opens) onDemand = true;
                if (opens || x + chip.Width > RowWidth)
                {
                    if (x > 0) { x = 0; y += ChipHeight + Gap; }
                }
                chip.Rect.anchoredPosition = new Vector2(-x, -y);
                x += chip.Width + Gap;
            }
        }
    }

    /// <summary>
    /// Backpack bar above the hotbar: one stacked bar in the colours of the carried materials, the tool in hand on the
    /// left and the load on the right. While driving a heavy vehicle it shows the cargo hold.
    /// </summary>
    public sealed class PackBar : MonoBehaviour
    {
        public const float Height = 24;
        private UiShape bar;
        private TextMeshProUGUI left, right;
        private Image plate;
        private float width;
        private string leftShown, rightShown;

        public static PackBar Create(RectTransform root, TMP_FontAsset font, float width, float bottom)
        {
            var rect = HudKit.Plate(root, "Rucksack", new Vector2(.5f, 0), new Vector2(0, bottom), new Vector2(width, Height), UiKit.Navy, 9);
            var view = rect.gameObject.AddComponent<PackBar>();
            view.plate = rect.GetComponent<Image>();
            view.width = width;
            view.left = UiKit.Label(rect, font, 10, 1, width - 130, 15, 12, UiKit.Muted, TextRole.Caption);
            view.right = UiKit.Label(rect, font, width - 118, 1, 108, 15, 12, UiKit.Paper, TextRole.Caption, true, TextAlignmentOptions.MidlineRight);
            view.bar = UiGauges.Stack(rect, "Füllung", 10, 17, width - 20, 5);
            return view;
        }

        /// <summary>Tool in hand (left) and load (right); written only when they changed.</summary>
        public void Texts(string tool, string load, Color32 tone)
        {
            if (tool != leftShown) left.text = leftShown = tool;
            if (load != rightShown)
            {
                // The load takes the room it needs on the right, the tool the rest.
                float needed = Mathf.Min(width * .6f, Mathf.Ceil(right.GetPreferredValues(load, 9999, 0).x) + 4);
                right.text = rightShown = load;
                right.rectTransform.anchoredPosition = new Vector2(width - 10 - needed, -1);
                right.rectTransform.sizeDelta = new Vector2(needed, 15);
                left.rectTransform.sizeDelta = new Vector2(width - 30 - needed, 15);
            }
            right.color = tone;
        }

        /// <summary>The backpack by material, in program order.</summary>
        public void Show(HarvestInventory pack, FreightProgram program)
        {
            long capacity = System.Math.Max(1, pack.Capacity + pack.OreReserve);
            int used = 0;
            foreach (var spec in program.Materials)
            {
                long amount = pack.AmountOf(spec.Id);
                if (amount <= 0) continue;
                if (used < UiShape.MaxParts) bar.SetPart(used++, (float)amount / capacity, IconKit.MaterialColor(spec.Id));
            }
            bar.TrimParts(used);
        }

        /// <summary>One share in one colour (cargo hold of a heavy vehicle).</summary>
        public void Show(float share, Color32 colour)
        {
            bar.SetPart(0, share, colour);
            bar.TrimParts(1);
        }
    }

    /// <summary>
    /// The card beside the crosshair: what the player aims at (device, robot, chain, container, capsule, vehicle), its
    /// state with a lamp, a fill bar where it stores something, and the main key. Rock gets it only the first time
    /// (<see cref="FirstLook"/>), later the <see cref="LookLine"/>. It fades in and never covers the crosshair.
    /// </summary>
    public sealed class AimCard : MonoBehaviour
    {
        public const float MinWidth = 200, MaxWidth = 440, Pad = 11;
        private RectTransform rect, cap;
        private Image lamp, edge;
        private TextMeshProUGUI title, level, status, verb;
        private Glide bar;
        private string shownTitle, shownLevel, shownStatus, shownKey, shownVerb;
        private float titleWidth, levelWidth, statusHeight, verbWidth, capWidth;
        private bool shown, shownBar, laidOut;

        public bool Shown => shown;

        public static AimCard Create(RectTransform root, TMP_FontAsset font)
        {
            var rect = HudKit.Plate(root, "Blickkarte", new Vector2(.5f, .5f), new Vector2(40, 8), new Vector2(MinWidth, 44), UiKit.Navy);
            rect.pivot = new Vector2(0, 1);
            var card = rect.gameObject.AddComponent<AimCard>();
            card.rect = rect;
            card.edge = HudKit.Edge(rect, UiKit.Cyan);
            card.lamp = UiGauges.Lamp(rect, "Lampe", Pad, 8, 12);
            card.title = UiKit.Label(rect, font, 28, 4, 100, 18, 13, UiKit.Paper, TextRole.Value, true);
            card.level = UiKit.Label(rect, font, 130, 4, 60, 18, 11, UiKit.Muted, TextRole.Caption);
            card.status = UiKit.Label(rect, font, Pad, 23, MinWidth - Pad * 2, 16, 12, UiKit.Muted, TextRole.Hint);
            card.status.enableAutoSizing = false;
            card.status.alignment = TextAlignmentOptions.TopLeft;
            card.bar = UiGauges.Segments(rect, "Füllstand", Pad, 46, 78, 5, 8, UiKit.Orange);
            card.cap = UiGauges.KeyCap(rect, "Taste", 100, 40, 18);
            card.verb = UiKit.Label(rect, font, 128, 40, 100, 18, 12, UiKit.Paper, TextRole.Caption, true);
            rect.gameObject.AddComponent<UiFader>();
            rect.gameObject.SetActive(false);
            return card;
        }

        /// <summary>
        /// Shows the card. <paramref name="fill"/> below 0 hides the bar; without a <paramref name="key"/> the card names
        /// no action (rock that is only looked at) and is one row lower. The card is as wide as its longest row.
        /// </summary>
        public void Show(string name, string levelText, string statusText, Color32 tone, bool alarm, float fill, string key, string verbText, bool possible)
        {
            bool changed = !laidOut;
            if (name != shownTitle) { shownTitle = name; titleWidth = HudKit.Fit(title, name, 18); changed = true; }
            levelText = levelText ?? string.Empty;
            if (levelText != shownLevel) { shownLevel = levelText; levelWidth = levelText.Length > 0 ? HudKit.Fit(level, levelText, 18) : 0; level.text = levelText; changed = true; }
            statusText = statusText ?? string.Empty;
            bool hasBar = fill >= 0;
            bool hasKey = !string.IsNullOrEmpty(key);
            verbText = hasKey ? verbText ?? string.Empty : string.Empty;
            if (verbText != shownVerb) { shownVerb = verbText; verbWidth = verbText.Length > 0 ? HudKit.Fit(verb, verbText, 18) : 0; verb.text = verbText; changed = true; }
            if (hasKey && key != shownKey) { capWidth = UiGauges.SetKeyCap(cap, key); changed = true; }
            if (!hasKey && shownKey != null) changed = true;
            shownKey = hasKey ? key : null;
            if (hasBar != shownBar) { shownBar = hasBar; changed = true; }
            if (statusText != shownStatus || changed)
            {
                shownStatus = statusText;
                float head = 28 + titleWidth + (levelWidth > 0 ? 10 + levelWidth : 0) + Pad;
                float foot = Pad + (hasBar ? 78 + 12 : 0) + (hasKey ? capWidth + 6 + verbWidth : 0) + Pad;
                float single = statusText.Length > 0 ? Mathf.Ceil(status.GetPreferredValues(statusText, 9999, 0).x) + Pad * 2 + 2 : 0;
                float width = Mathf.Clamp(Mathf.Max(head, Mathf.Max(foot, single)), MinWidth, MaxWidth);
                status.text = statusText;
                statusHeight = statusText.Length > 0 ? Mathf.Ceil(status.GetPreferredValues(statusText, width - Pad * 2, 0).y) : 0;
                status.rectTransform.sizeDelta = new Vector2(width - Pad * 2, Mathf.Max(16, statusHeight));
                level.rectTransform.anchoredPosition = new Vector2(28 + titleWidth + 10, -4);
                float y = 24 + (statusHeight > 0 ? statusHeight + 3 : 0);
                bool footer = hasBar || hasKey;
                float x = Pad;
                if (hasBar)
                {
                    bar.GetComponent<RectTransform>().anchoredPosition = new Vector2(x, -(y + 7));
                    x += 78 + 12;
                }
                if (hasKey)
                {
                    cap.anchoredPosition = new Vector2(x, -y);
                    verb.rectTransform.anchoredPosition = new Vector2(x + capWidth + 6, -y);
                }
                rect.sizeDelta = new Vector2(width, y + (footer ? 18 + 7 : 4));
                laidOut = true;
            }
            status.color = tone;
            UiGauges.SetLamp(lamp, tone, alarm);
            edge.color = alarm ? (Color32)UiKit.Pink : possible ? (Color32)UiKit.Cyan : (Color32)UiKit.Steel;
            if (bar.gameObject.activeSelf != hasBar) bar.gameObject.SetActive(hasBar);
            if (hasBar)
            {
                bar.Shape.color = fill >= .98f ? (Color32)UiKit.Selection : (Color32)UiKit.Orange;
                bar.Set(fill);
            }
            if (cap.gameObject.activeSelf != hasKey) cap.gameObject.SetActive(hasKey);
            verb.color = possible ? UiKit.Paper : UiKit.Muted;
            if (shown) return;
            shown = true;
            rect.gameObject.SetActive(true);
        }

        public void Hide()
        {
            if (!shown) return;
            shown = false;
            rect.gameObject.SetActive(false);
        }
    }

    /// <summary>
    /// Decides whether an aimed material introduces itself on the aim card: only the first time, for a few seconds.
    /// What the player carries or has delivered before counts as known, so nothing has to be saved. No Unity objects.
    /// </summary>
    public sealed class FirstLook
    {
        /// <summary>How long a new material keeps the card at the crosshair, also while the player looks on.</summary>
        public const float Seconds = 4;
        private int seen;
        private MaterialId current;
        private float until = float.NegativeInfinity;

        /// <summary>True while a material introduces itself; the HUD watches this to take the card down in time.</summary>
        public bool Running(float now) => now < until;

        /// <summary>
        /// Whether <paramref name="material"/> gets the card at <paramref name="now"/>. The first call for a material that
        /// is not <paramref name="owned"/> starts its few seconds; looking away and back within them brings the card back.
        /// </summary>
        public bool Card(MaterialId material, bool owned, float now)
        {
            if (material == MaterialId.None) return false;
            if (material == current && Running(now)) return true;
            int bit = 1 << (int)material;
            if ((seen & bit) != 0) return false;
            seen |= bit;
            if (owned) return false;
            current = material;
            until = now + Seconds;
            return true;
        }
    }

    /// <summary>
    /// The look line bottom left, on top of the find feed: the material the player looks at with its hardness, once it
    /// is known. Its plate is see-through because it stands there most of the time; rock the tool in hand cannot cut
    /// turns it pink on a solid plate and adds a second row with the tool it needs. <see cref="OreList"/> places it.
    /// </summary>
    public sealed class LookLine : MonoBehaviour
    {
        /// <summary>At the smallest layout (1080 wide) this is the room left of the hotbar.</summary>
        public const float MaxWidth = 232;
        private const float TextX = 32, Pad = 10;
        private static readonly Color32 Quiet = new Color32(UiKit.Navy.r, UiKit.Navy.g, UiKit.Navy.b, 84);

        private RectTransform rect;
        private CanvasGroup group;
        private Image plate, icon, edge;
        private TextMeshProUGUI title, level, needs;
        private string shownTitle, shownLevel, shownNeeds;
        private bool shown;

        public bool Shown => shown;
        public MaterialId Material { get; private set; }
        /// <summary>The tool in hand cannot cut the material.</summary>
        public bool Locked => shownNeeds != null;
        public RectTransform Rect => rect;

        public static LookLine Create(RectTransform root, TMP_FontAsset font)
        {
            var rect = HudKit.Plate(root, "Blickzeile", Vector2.zero, new Vector2(HudKit.Margin, 14), new Vector2(MaxWidth, OreList.RowHeight), Quiet, 8);
            var line = rect.gameObject.AddComponent<LookLine>();
            line.rect = rect;
            line.plate = rect.GetComponent<Image>();
            line.group = rect.gameObject.AddComponent<CanvasGroup>();
            line.group.alpha = 0;
            line.group.blocksRaycasts = false;
            line.group.interactable = false;
            line.edge = HudKit.Edge(rect, UiKit.Pink, 5);
            line.edge.enabled = false;
            line.icon = UiKit.Box(rect, 8, 2, 20, 20, Color.white);
            line.icon.name = "Symbol";
            line.icon.preserveAspect = true;
            line.title = UiKit.Label(rect, font, TextX, 2, 100, 20, 13, UiKit.Paper, TextRole.Caption, true);
            line.level = UiKit.Label(rect, font, 140, 2, 60, 20, 12, UiKit.Paper, TextRole.Caption);
            line.needs = UiKit.Label(rect, font, TextX, 22, MaxWidth - TextX - Pad, 14, 11, UiKit.Pink, TextRole.Hint);
            line.needs.enableAutoSizing = false;
            line.needs.alignment = TextAlignmentOptions.TopLeft;
            line.needs.gameObject.SetActive(false);
            UiText.Readable(line.title);
            UiText.Readable(line.level);
            rect.gameObject.SetActive(false);
            return line;
        }

        /// <summary>
        /// Shows a material with its hardness. <paramref name="needsText"/> names what cuts it while the tool in hand does
        /// not, else null. The line is laid out again only when something changed.
        /// </summary>
        public void Show(MaterialId material, string name, string hardness, string needsText)
        {
            if (material != Material || !icon.sprite)
            {
                Material = material;
                icon.sprite = GameIcons.Material(material);
            }
            if (name != shownTitle || hardness != shownLevel || needsText != shownNeeds)
            {
                shownTitle = name;
                shownLevel = hardness;
                shownNeeds = needsText;
                bool locked = needsText != null;
                float titleWidth = HudKit.Fit(title, name, 20), levelWidth = HudKit.Fit(level, hardness, 20);
                level.rectTransform.anchoredPosition = new Vector2(TextX + titleWidth + 8, -2);
                float width = TextX + titleWidth + 8 + levelWidth + Pad, height = OreList.RowHeight;
                needs.gameObject.SetActive(locked);
                if (locked)
                {
                    const float room = MaxWidth - TextX - Pad;
                    float needed = Mathf.Min(room, Mathf.Ceil(needs.GetPreferredValues(needsText, 9999, 0).x) + 2);
                    float rows = Mathf.Ceil(needs.GetPreferredValues(needsText, needed, 0).y) + 1;
                    needs.text = needsText;
                    needs.rectTransform.sizeDelta = new Vector2(needed, rows);
                    width = Mathf.Max(width, TextX + needed + Pad);
                    height = 22 + rows + 4;
                }
                rect.sizeDelta = new Vector2(width, height);
                title.color = level.color = locked ? UiKit.Pink : UiKit.Paper;
                plate.color = locked ? UiKit.Navy : Quiet;
                edge.enabled = locked;
            }
            if (shown) return;
            shown = true;
            rect.gameObject.SetActive(true);
        }

        public void Hide()
        {
            if (!shown) return;
            shown = false;
            if (!UiMotion.Reduced && isActiveAndEnabled) return;
            group.alpha = 0;
            rect.gameObject.SetActive(false);
        }

        // UiFader only fades in; this line also fades out, so the view sweeping over gaps does not make it flicker.
        private void Update()
        {
            if (shown && group.alpha >= 1) return;
            float step = Time.unscaledDeltaTime / UiMotion.FadeSeconds;
            group.alpha = Mathf.Clamp01(group.alpha + (shown ? step : -step));
            if (!shown && group.alpha <= 0) rect.gameObject.SetActive(false);
        }
    }

    /// <summary>
    /// The key list bottom right: what works right now, one line per action with the bound key, a symbol and one or two
    /// words. Blocked actions stay in the list, greyed, with the reason. The compact list shows the nearest actions;
    /// the help key expands it to everything that is possible in two columns.
    /// </summary>
    public sealed class ActionList : MonoBehaviour
    {
        public const int MaxRows = 28;
        public const float RowHeight = 23, ColumnGap = 18;

        private sealed class Row
        {
            public RectTransform Rect, Cap;
            public Image Icon;
            public TextMeshProUGUI Label;
            public float CapWidth, LabelWidth;
        }

        private readonly List<Row> rows = new List<Row>(MaxRows);
        private RectTransform rect;
        private Image plate;
        private TextMeshProUGUI heading;
        private TMP_FontAsset font;
        private int shownCount;
        private bool shownExpanded;

        /// <summary>Lines on screen (tests).</summary>
        public int Count => shownCount;

        /// <summary>Text of a line as shown (tests); null past the end.</summary>
        public string LabelAt(int index) => index >= 0 && index < shownCount ? rows[index].Label.text : null;

        public string KeyAt(int index) => index >= 0 && index < shownCount ? rows[index].Cap.GetComponentInChildren<TextMeshProUGUI>(true).text : null;

        public static ActionList Create(RectTransform root, TMP_FontAsset font)
        {
            var rect = HudKit.Rect(root, "Tastenliste", new Vector2(1, 0), new Vector2(-HudKit.Margin, 14), new Vector2(200, RowHeight));
            var view = rect.gameObject.AddComponent<ActionList>();
            view.rect = rect;
            view.font = font;
            view.plate = rect.gameObject.AddComponent<Image>();
            view.plate.color = UiKit.Navy;
            view.plate.raycastTarget = false;
            UiKit.Round(view.plate, 14);
            view.plate.enabled = false;
            view.heading = UiKit.Label(rect, font, 14, 8, 300, 16, 12, UiKit.Mint, TextRole.Caption, true);
            view.heading.characterSpacing = 2;
            view.heading.gameObject.SetActive(false);
            return view;
        }

        private Row Make()
        {
            var row = new Row { Rect = HudKit.Rect(rect, "Zeile " + rows.Count, new Vector2(0, 1), Vector2.zero, new Vector2(200, RowHeight)) };
            row.Cap = UiGauges.KeyCap(row.Rect, "Taste", 0, 2, 19);
            row.Icon = UiKit.Box(row.Rect, 0, 3, 16, 16, UiKit.Paper);
            row.Icon.name = "Symbol";
            row.Label = UiKit.Label(row.Rect, font, 0, 1, 220, 21, 13, UiKit.Paper, TextRole.Caption, true);
            HudKit.Fit(row.Label, string.Empty, 21);
            UiText.Readable(row.Label, .2f);
            rows.Add(row);
            return row;
        }

        /// <summary>
        /// Shows <paramref name="lines"/>. Compact: lines up to <paramref name="tier"/>, at most <paramref name="limit"/>,
        /// right-aligned block without a plate. Expanded: every line in two columns on a plate with a heading.
        /// Call it when the lines changed, not every frame.
        /// </summary>
        public void Show(List<GuideRow> lines, bool expanded, GuideTier tier, int limit, string title)
        {
            int used = 0;
            float capWidth = 0, labelWidth = 0;
            for (int i = 0; i < lines.Count && used < (expanded ? MaxRows : limit); i++)
            {
                GuideRow line = lines[i];
                if (!expanded && line.Tier > tier) continue;
                Row row = used < rows.Count ? rows[used] : Make();
                used++;
                bool hasKey = !string.IsNullOrEmpty(line.Keys);
                if (row.Cap.gameObject.activeSelf != hasKey) row.Cap.gameObject.SetActive(hasKey);
                row.CapWidth = hasKey ? UiGauges.SetKeyCap(row.Cap, line.Keys) : 0;
                if (row.Icon.gameObject.activeSelf != line.HasIcon) row.Icon.gameObject.SetActive(line.HasIcon);
                if (line.HasIcon) row.Icon.sprite = IconKit.Get(line.Icon);
                string text = line.Enabled || line.Reason == null ? line.Label : line.Label + "  " + UiKit.WarnTag + line.Reason + UiKit.EndTag;
                if (row.Label.text != text || row.LabelWidth <= 0) row.LabelWidth = HudKit.Fit(row.Label, text, 21) + 2;
                row.Label.color = line.Enabled ? UiKit.Paper : UiKit.Muted;
                row.Icon.color = line.Enabled ? Color.white : new Color(1, 1, 1, .55f);
                capWidth = Mathf.Max(capWidth, row.CapWidth);
                labelWidth = Mathf.Max(labelWidth, row.LabelWidth);
                if (!row.Rect.gameObject.activeSelf) row.Rect.gameObject.SetActive(true);
            }
            for (int i = used; i < rows.Count; i++)
                if (rows[i].Rect.gameObject.activeSelf) rows[i].Rect.gameObject.SetActive(false);
            shownCount = used;
            shownExpanded = expanded;
            float column = capWidth + 6 + 16 + 5 + labelWidth;
            int columns = expanded && used > 8 ? 2 : 1;
            int perColumn = (used + columns - 1) / columns;
            float padX = expanded ? 14 : 0, padTop = expanded ? 30 : 0, padBottom = expanded ? 12 : 0;
            for (int i = 0; i < used; i++)
            {
                Row row = rows[i];
                float x = padX + (i / perColumn) * (column + ColumnGap);
                row.Rect.anchoredPosition = new Vector2(x, -(padTop + (i % perColumn) * RowHeight));
                row.Rect.sizeDelta = new Vector2(column, RowHeight);
                // Caps end at a common edge, so the words start in one line.
                row.Cap.anchoredPosition = new Vector2(capWidth - row.CapWidth, -2);
                row.Icon.rectTransform.anchoredPosition = new Vector2(capWidth + 6, -3);
                row.Label.rectTransform.anchoredPosition = new Vector2(capWidth + 6 + 16 + 5, -1);
            }
            plate.enabled = expanded;
            heading.gameObject.SetActive(expanded);
            if (expanded && heading.text != title) heading.text = title;
            rect.sizeDelta = new Vector2(padX * 2 + columns * column + (columns - 1) * ColumnGap, padTop + Mathf.Max(1, perColumn) * RowHeight + padBottom);
            if (rect.gameObject.activeSelf != used > 0) rect.gameObject.SetActive(used > 0);
            Place();
        }

        /// <summary>Width of the hotbar row in the bottom centre and the height it reaches (hotbar plus backpack bar).</summary>
        public float CentreWidth, CentreTop;
        /// <summary>The context line above the backpack bar; the list never lies on it.</summary>
        public RectTransform Above;
        private const float Bottom = 14, Gap = 8;

        /// <summary>
        /// The list sits in the bottom right corner. Where it would reach into the hotbar row or the context line (small
        /// screens, a large UI scale, long key lines of a mode, the expanded list) it moves above them instead.
        /// </summary>
        private void Place()
        {
            var parent = rect.parent as RectTransform;
            if (!parent) return;
            Vector2 size = rect.sizeDelta;
            float left = parent.rect.width - HudKit.Margin - size.x, middle = parent.rect.width * .5f;
            float bottom = Bottom;
            if (left < middle + CentreWidth * .5f + Gap) bottom = Mathf.Max(bottom, CentreTop + Gap);
            if (Above && Above.gameObject.activeSelf)
            {
                Vector2 box = Above.sizeDelta;
                float boxBottom = Above.anchoredPosition.y;
                if (left < middle + box.x * .5f + Gap && bottom < boxBottom + box.y + Gap && bottom + size.y > boxBottom - Gap)
                    bottom = boxBottom + box.y + Gap;
            }
            var wanted = new Vector2(-HudKit.Margin, bottom);
            if (rect.anchoredPosition != wanted) rect.anchoredPosition = wanted;
        }

        // The context line sizes itself in its own LateUpdate and the screen can change: follow both.
        private void LateUpdate()
        {
            if (shownCount > 0) Place();
        }

        public bool Expanded => shownExpanded;
    }
}
