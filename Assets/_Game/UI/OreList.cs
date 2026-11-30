using System.Collections.Generic;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Ore list top left: only unlocked materials, ordered by contract stage, each row with the model icon, the full
    /// name and the backpack amount. Materials the current contract asks for carry a mint marker; a newly unlocked
    /// material flies in and glows. More than <see cref="CompactFrom"/> rows switch to two narrower columns so up to
    /// 12+ materials stay readable without reaching the gauges below (the HUD moves them under the list).
    /// </summary>
    public sealed class OreList : MonoBehaviour
    {
        public const int CompactFrom = 7;
        private const float RowHeight = 30, CompactHeight = 28, Width = 196, CompactWidth = 186, Spacing = 4;

        private sealed class Row
        {
            public MaterialId Material;
            public RectTransform Rect;
            public Image Panel, Icon, Marker;
            public TextMeshProUGUI Name, Amount;
            public float ShownAt = -10;
        }

        private readonly List<Row> rows = new List<Row>();
        private readonly List<Row> order = new List<Row>();
        private int shownMask = -1, language = -1, contract = -1;
        private bool compact;

        /// <summary>Height of the list in layout pixels (gauges go below).</summary>
        public float Height { get; private set; }
        /// <summary>Visible rows (tests).</summary>
        public int Count => order.Count;

        public static OreList Create(RectTransform parent, TMP_FontAsset font, FreightProgram program)
        {
            var host = new GameObject("Rohstoffliste", typeof(RectTransform)).AddComponent<OreList>();
            var rect = (RectTransform)host.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(22, -46);
            rect.sizeDelta = new Vector2(Width, 10);
            foreach (var spec in program.Materials)
            {
                var row = new Row { Material = spec.Id };
                row.Rect = (RectTransform)new GameObject("Rohstoff " + spec.Id, typeof(RectTransform)).transform;
                row.Rect.SetParent(rect, false);
                row.Rect.anchorMin = row.Rect.anchorMax = row.Rect.pivot = new Vector2(0, 1);
                row.Panel = row.Rect.gameObject.AddComponent<Image>();
                row.Panel.color = UiKit.Navy;
                row.Panel.raycastTarget = false;
                UiKit.Round(row.Panel, 15);
                row.Icon = UiKit.Box(row.Rect, 5, 2, 26, 26, Color.white);
                row.Icon.sprite = GameIcons.Material(spec.Id);
                row.Icon.preserveAspect = true;
                // Contract marker: a mint stripe on the left edge (the current contract asks for this material).
                row.Marker = UiKit.Box(row.Rect, 2, 6, 4, 18, UiKit.Mint);
                row.Marker.name = "Auftragsmarke";
                UiKit.Round(row.Marker, 2);
                row.Name = UiKit.Label(row.Rect, font, 36, 2, 100, 26, 14, UiKit.Paper, TextRole.Value, true);
                row.Amount = UiKit.Label(row.Rect, font, 140, 2, 44, 26, 15, UiKit.Paper, TextRole.Value, true, TextAlignmentOptions.MidlineRight);
                row.Rect.gameObject.SetActive(false);
                host.rows.Add(row);
            }
            host.Refresh(null, null, true);
            return host;
        }

        private void Layout()
        {
            compact = order.Count >= CompactFrom;
            float width = compact ? CompactWidth : Width, height = compact ? CompactHeight : RowHeight;
            int perColumn = compact ? (order.Count + 1) / 2 : order.Count;
            for (int i = 0; i < order.Count; i++)
            {
                var row = order[i];
                int column = compact ? i / perColumn : 0, line = compact ? i % perColumn : i;
                row.Rect.sizeDelta = new Vector2(width, height);
                row.Rect.anchoredPosition = new Vector2(column * (width + Spacing), -line * (height + Spacing));
                float icon = height - 2;
                row.Icon.rectTransform.anchoredPosition = new Vector2(8, -1);
                row.Icon.rectTransform.sizeDelta = new Vector2(icon, icon);
                row.Name.rectTransform.anchoredPosition = new Vector2(icon + 12, -2);
                float amount = compact ? 30 : 38;
                row.Name.rectTransform.sizeDelta = new Vector2(width - icon - 12 - amount - 8, height - 4);
                row.Name.fontSizeMax = compact ? 13 : 14;
                row.Amount.rectTransform.anchoredPosition = new Vector2(width - amount - 8, -2);
                row.Amount.rectTransform.sizeDelta = new Vector2(amount, height - 4);
                row.Marker.rectTransform.anchoredPosition = new Vector2(3, -5);
                row.Marker.rectTransform.sizeDelta = new Vector2(4, height - 10);
            }
            Height = perColumn == 0 ? 0 : perColumn * (height + Spacing) - Spacing;
            ((RectTransform)transform).sizeDelta = new Vector2(compact ? 2 * width + Spacing : width, Mathf.Max(10, Height));
        }

        /// <summary>Updates rows from the unlock state, the backpack and the current contract.</summary>
        public void Refresh(EarthFreight freight, HarvestInventory pack, bool force = false)
        {
            if (freight == null) { Layout(); return; }
            int mask = freight.Unlocks.Mask;
            int current = freight.CompletedContracts;
            if (force || mask != shownMask || language != Localization.Revision || contract != current)
            {
                bool appearing = shownMask >= 0;
                order.Clear();
                foreach (var row in rows)
                {
                    bool unlocked = freight.Unlocks.IsUnlocked(row.Material);
                    if (unlocked && appearing && (shownMask & (1 << (int)row.Material)) == 0) row.ShownAt = Time.unscaledTime;
                    row.Rect.gameObject.SetActive(unlocked);
                    if (!unlocked) continue;
                    order.Add(row);
                    row.Name.text = row.Material.Name();
                    row.Marker.gameObject.SetActive(Required(freight, row.Material) > 0);
                }
                order.Sort((a, b) => Rank(freight, a.Material).CompareTo(Rank(freight, b.Material)));
                shownMask = mask;
                language = Localization.Revision;
                contract = current;
                Layout();
            }
            foreach (var row in order) row.Amount.text = (pack.AmountOf(row.Material) / HarvestInventory.CubicMetre).ToString();
        }

        private static long Required(EarthFreight freight, MaterialId material)
        {
            var contract = freight.Contracts.Current;
            if (contract == null) return 0;
            foreach (var requirement in contract.Requirements) if (requirement.Material == material) return requirement.Volume;
            return 0;
        }

        /// <summary>Contract stage first (discovery-only materials last), then the program order.</summary>
        private static int Rank(EarthFreight freight, MaterialId material)
        {
            int stage = freight.Unlocks.StageOf(material);
            return (stage < 0 ? 1000 : stage) * 100 + freight.Program.IndexOf(material);
        }

        private void LateUpdate()
        {
            // New material: slides in from the left and glows for a moment.
            float now = Time.unscaledTime;
            foreach (var row in order)
            {
                float age = now - row.ShownAt;
                if (age > 2.2f)
                {
                    if (row.Panel.color != (Color)UiKit.Navy) { row.Panel.color = UiKit.Navy; row.Rect.localScale = Vector3.one; }
                    continue;
                }
                float slide = Mathf.Clamp01(age / .35f);
                row.Rect.localScale = Vector3.one * Mathf.Lerp(.6f, 1, 1 - (1 - slide) * (1 - slide));
                row.Panel.color = Color.Lerp(UiKit.Selection, UiKit.Navy, Mathf.Clamp01((age - .3f) / 1.9f));
            }
        }
    }
}
