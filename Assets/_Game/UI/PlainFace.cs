using PlanetHarvest.Mining;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Face of every device without one of its own: on its glass the picture, large; if it stores something, a vessel with
    /// its content as layers in the material colours, the amount as one digital value and a line per material; below up to
    /// four of its key figures as tiles.
    /// </summary>
    public sealed class PlainFace : DevicePart
    {
        public const string PartName = "Geräteansicht";
        private const int FigureRows = 4, PerLine = 2, LegendRows = 12;
        private const float Width = 440, Height = 380, Edge = 12, FigureHeight = 52, FigureStep = FigureHeight + CasingKit.Gap;
        private const float LegendStep = 20, StoreWidth = 188, StoreHeight = 172, TopHeight = LegendRows * LegendStep;

        private RectTransform frame;
        private Image picture;
        private GameObject store;
        private Vessel vessel;
        private CasingReadout amount;
        private readonly Image[] materials = new Image[LegendRows];
        private readonly TextMeshProUGUI[] volumes = new TextMeshProUGUI[LegendRows];
        private readonly CasingStat[] figures = new CasingStat[FigureRows];
        private readonly string[] keys = new string[FigureRows], numbers = new string[FigureRows];

        protected override string ObjectName => PartName;
        public override Vector2 Size => new Vector2(Width, Height);
        public override bool Glazed => false;

        protected override void Build(float w, float h)
        {
            const float vesselX = Edge + StoreWidth + 12, vesselWidth = 112, legendX = vesselX + vesselWidth + 12;
            var glass = CasingKit.Pane(root, "Glas", 0, 0, w, h).rectTransform;
            // Field and picture get their size with the first device (Frame).
            frame = FaceParts.Area(glass, "Bildfeld", Edge, Edge, 0, 0);
            picture = CasingKit.Picture(frame, "Bild", null, 0, 0, 0, 0, Color.white);

            var group = FaceParts.Area(glass, "Inhalt", 0, Edge, w, TopHeight);
            store = group.gameObject;
            amount = CasingGauges.Readout(group, "Menge", Edge, StoreHeight + 8, StoreWidth, 34);
            vessel = UiFaces.Container(group, "Behälter", vesselX, 0, vesselWidth, TopHeight);
            for (int i = 0; i < LegendRows; i++)
            {
                materials[i] = CasingKit.Picture(group, "Material", null, legendX, i * LegendStep + 1, 18, 18, Color.white);
                volumes[i] = CasingKit.Text(group, "Menge", legendX + 24, i * LegendStep, w - legendX - 24 - Edge, 20, 13, CasingKit.Cream, TextRole.Caption, true);
            }

            float cell = (w - Edge * 2 - CasingKit.Gap * (PerLine - 1)) / PerLine;
            for (int i = 0; i < FigureRows; i++)
                figures[i] = CasingGauges.Stat(glass, "Kennzahl", Edge + i % PerLine * (cell + CasingKit.Gap), 0, cell, FigureHeight, null);
        }

        protected override void Fill()
        {
            picture.sprite = GameIcons.Build(DeviceText.EntryId(mining, target));
            var content = Content;
            bool stores = content != null && content.Capacity > 0;
            int used = KeyFigures(keys, numbers, stores), lines = (used + PerLine - 1) / PerLine;
            float figuresY = Height - Edge - lines * FigureStep + CasingKit.Gap;
            for (int i = 0; i < FigureRows; i++)
            {
                FaceParts.Show(figures[i].Tile, i < used);
                if (i >= used) continue;
                var rect = figures[i].Tile.rectTransform;
                var at = new Vector2(rect.anchoredPosition.x, -(figuresY + i / PerLine * FigureStep));
                if (rect.anchoredPosition != at) rect.anchoredPosition = at;
                figures[i].SetCaption(Localization.Text(keys[i]));
                figures[i].Set(numbers[i]);
            }
            // Without figures and store the picture has the whole glass.
            if (stores) Frame(StoreWidth, StoreHeight);
            else Frame(Width - Edge * 2, (lines > 0 ? figuresY - Edge : Height - Edge) - Edge);
            if (store.activeSelf != stores) store.SetActive(stores);
            if (stores) FillStore(content);
        }

        /// <summary>The picture field and, in its middle, the picture as large as fits.</summary>
        private void Frame(float w, float h)
        {
            var field = new Vector2(w, h);
            if (frame.sizeDelta == field) return;
            frame.sizeDelta = field;
            float size = Mathf.Min(w, h) - 8;
            picture.rectTransform.sizeDelta = new Vector2(size, size);
            picture.rectTransform.anchoredPosition = new Vector2((w - size) * .5f, -(h - size) * .5f);
        }

        private void FillStore(HarvestInventory content)
        {
            const long unit = HarvestInventory.CubicMetre;
            UiFaces.Layers(vessel, content);
            amount.Set(Volume(content.Amount), Localization.Format("window.ofVolume", content.Capacity / unit), Localization.Text("device.content"));
            int row = 0;
            for (int m = 1; m < HarvestInventory.MaterialSlots && row < LegendRows; m++)
            {
                long held = content.AmountOf((MaterialId)m);
                if (held <= 0) continue;
                Legend(row, true);
                materials[row].sprite = GameIcons.Material((MaterialId)m);
                volumes[row].text = Localization.Format("unit.m3", Volume(held));
                row++;
            }
            for (; row < LegendRows; row++) Legend(row, false);
        }

        /// <summary>Cubic metres, with a decimal below ten.</summary>
        private static string Volume(long held) => (held / (double)HarvestInventory.CubicMetre).ToString(held < 10 * HarvestInventory.CubicMetre ? "0.#" : "0");

        private void Legend(int row, bool on)
        {
            FaceParts.Show(materials[row], on);
            FaceParts.Show(volumes[row], on);
        }
    }
}
