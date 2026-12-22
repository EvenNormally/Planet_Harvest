using System.Collections.Generic;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Find feed bottom left: a material shows for a few seconds when it reaches the backpack ("+2 m³ Stein") or when
    /// its container is unlocked, then fades. It replaces the permanent ore list; what the backpack holds reads from
    /// the stacked bar above the hotbar, the full list is in the inventory. The view still knows every unlocked
    /// material (<see cref="Count"/>), ordered by contract stage.
    /// </summary>
    public sealed class OreList : MonoBehaviour
    {
        public const float RowHeight = 24, Spacing = 4, Width = 190, Seconds = 3.2f, Fade = .5f;

        private sealed class Row
        {
            public MaterialId Material;
            public RectTransform Rect;
            public CanvasGroup Group;
            public Image Icon, Edge;
            public TextMeshProUGUI Text;
            public long Seen, Gain;
            public int ShownTenths = -1;
            public float Until = -10;
            public bool Fresh, Shown;
        }

        private readonly List<Row> rows = new List<Row>();
        private readonly List<Row> order = new List<Row>();
        private int shownMask = -1, language = -1, contract = -1, world = -1;
        private bool seeded;

        /// <summary>Unlocked materials (tests).</summary>
        public int Count => order.Count;

        /// <summary>Rows on screen right now.</summary>
        public int Visible { get; private set; }

        /// <summary>Extra distance from the bottom edge (the vehicle card sits below while driving).</summary>
        public float Lift { get; set; }

        /// <summary>A plate that stands on the topmost row (the look line); placed here, so it never lies on a find.</summary>
        public RectTransform Above { get; set; }

        public static OreList Create(RectTransform parent, TMP_FontAsset font, FreightProgram program)
        {
            var host = new GameObject("Fundzeile", typeof(RectTransform)).AddComponent<OreList>();
            var rect = (RectTransform)host.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2(HudKit.Margin, 14);
            rect.sizeDelta = new Vector2(Width, RowHeight);
            foreach (var spec in program.Materials)
            {
                var row = new Row { Material = spec.Id };
                row.Rect = HudKit.Plate(rect, "Rohstoff " + spec.Id, Vector2.zero, Vector2.zero, new Vector2(Width, RowHeight), UiKit.Navy, 8);
                row.Group = row.Rect.gameObject.AddComponent<CanvasGroup>();
                row.Group.blocksRaycasts = false;
                row.Group.interactable = false;
                row.Edge = HudKit.Edge(row.Rect, UiKit.Orange, 5);
                row.Icon = UiKit.Box(row.Rect, 8, 2, 20, 20, Color.white);
                row.Icon.sprite = GameIcons.Material(spec.Id);
                row.Icon.preserveAspect = true;
                row.Text = UiKit.Label(row.Rect, font, 32, 2, Width - 38, 20, 13, UiKit.Paper, TextRole.Caption, true);
                HudKit.Fit(row.Text, string.Empty, 20);
                row.Rect.gameObject.SetActive(false);
                host.rows.Add(row);
            }
            return host;
        }

        /// <summary>Follows the unlock state and the backpack: new material and every gain show for a moment.</summary>
        public void Refresh(EarthFreight freight, HarvestInventory pack, int worldLoads = 0)
        {
            if (freight == null || pack == null) return;
            float now = Time.unscaledTime;
            int mask = freight.Unlocks.Mask;
            int current = freight.CompletedContracts;
            // A loaded or joined world only reseeds: its backpack is not a find.
            if (world != worldLoads) { world = worldLoads; seeded = false; }
            if (mask != shownMask || language != Localization.Revision || contract != current)
            {
                bool appearing = shownMask >= 0 && seeded;
                order.Clear();
                foreach (var row in rows)
                {
                    if (!freight.Unlocks.IsUnlocked(row.Material))
                    {
                        if (row.Shown) { row.Shown = false; row.Rect.gameObject.SetActive(false); }
                        row.Until = -10;
                        continue;
                    }
                    if (appearing && (shownMask & (1 << (int)row.Material)) == 0)
                    {
                        row.Fresh = true;
                        row.Until = now + Seconds + 1.5f;
                        row.ShownTenths = -1;
                    }
                    order.Add(row);
                }
                order.Sort((a, b) => Rank(freight, a.Material).CompareTo(Rank(freight, b.Material)));
                bool translated = language != Localization.Revision;
                shownMask = mask;
                language = Localization.Revision;
                contract = current;
                if (translated) foreach (var row in rows) row.ShownTenths = -1;
            }
            foreach (var row in order)
            {
                long amount = pack.AmountOf(row.Material);
                if (seeded && amount > row.Seen)
                {
                    row.Gain += amount - row.Seen;
                    row.Until = now + Seconds;
                }
                row.Seen = amount;
                if (now >= row.Until) continue;
                int tenths = (int)(row.Gain * 10 / HarvestInventory.CubicMetre);
                if (tenths == row.ShownTenths) continue;
                row.ShownTenths = tenths;
                float needed = HudKit.Fit(row.Text, row.Gain > 0 ? Localization.Format("hud.gain", tenths / 10f, row.Material.Name())
                    : Localization.Format("hud.gainNew", row.Material.Name()), 20);
                row.Rect.sizeDelta = new Vector2(32 + needed + 10, RowHeight);
                row.Edge.color = row.Fresh ? (Color32)UiKit.Selection : IconKit.MaterialColor(row.Material);
            }
            seeded = true;
        }

        /// <summary>Contract stage first (discovery-only materials last), then the program order.</summary>
        private static int Rank(EarthFreight freight, MaterialId material)
        {
            int stage = freight.Unlocks.StageOf(material);
            return (stage < 0 ? 1000 : stage) * 100 + freight.Program.IndexOf(material);
        }

        /// <summary>Rows shown at once; older finds make room for newer ones.</summary>
        public const int MaxVisible = 4;

        private void LateUpdate()
        {
            float now = Time.unscaledTime;
            // With more finds than rows the latest ones win: everything that ends before the cut-off is dropped.
            float cut = now;
            int live = 0;
            foreach (var row in order) if (row.Until > now) live++;
            while (live > MaxVisible)
            {
                float earliest = float.MaxValue;
                foreach (var row in order) if (row.Until > cut && row.Until < earliest) earliest = row.Until;
                cut = earliest;
                live--;
            }
            int line = 0;
            foreach (var row in order)
            {
                float left = row.Until > cut ? row.Until - now : 0;
                bool show = left > 0;
                if (row.Shown != show)
                {
                    row.Shown = show;
                    row.Rect.gameObject.SetActive(show);
                    if (!show) { row.Gain = 0; row.Fresh = false; row.ShownTenths = -1; }
                }
                if (!show) continue;
                float alpha = UiMotion.Reduced ? 1 : Mathf.Clamp01(left / Fade);
                if (!Mathf.Approximately(row.Group.alpha, alpha)) row.Group.alpha = alpha;
                var target = new Vector2(0, line * (RowHeight + Spacing));
                if (row.Rect.anchoredPosition != target) row.Rect.anchoredPosition = target;
                line++;
            }
            Visible = line;
            var host = (RectTransform)transform;
            if (!Mathf.Approximately(host.anchoredPosition.y, 14 + Lift)) host.anchoredPosition = new Vector2(HudKit.Margin, 14 + Lift);
            if (!Above) return;
            var top = new Vector2(HudKit.Margin, 14 + Lift + line * (RowHeight + Spacing));
            if (Above.anchoredPosition != top) Above.anchoredPosition = top;
        }
    }
}
