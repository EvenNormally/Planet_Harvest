using PlanetHarvest.Mining;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Face of every device without one of its own: its picture, large; if it stores something, a vessel with its content
    /// as layers in the material colours, the amount as one big number and a line per material; below up to four of its
    /// key figures.
    /// </summary>
    public sealed class PlainFace : DevicePart
    {
        public const string PartName = "Geräteansicht";
        private const int FigureRows = 4, LegendRows = 12;
        private const float FiguresY = 284, FigureStep = 30, LegendStep = 22;
        private const float StoreWidth = 192, StoreHeight = 186, PlainHeight = 272;

        private RectTransform frame;
        private Image picture;
        private GameObject store;
        private Vessel vessel;
        private BigNumber amount;
        private readonly Image[] materials = new Image[LegendRows];
        private readonly TextMeshProUGUI[] volumes = new TextMeshProUGUI[LegendRows];
        private readonly GameObject[] figures = new GameObject[FigureRows];
        private readonly TextMeshProUGUI[] names = new TextMeshProUGUI[FigureRows], values = new TextMeshProUGUI[FigureRows];
        private readonly string[] keys = new string[FigureRows], numbers = new string[FigureRows];

        protected override string ObjectName => PartName;

        protected override void Build(float w, float h)
        {
            // Field and picture get their size with the first device (Frame).
            frame = ScreenKit.Panel(root, "Bildfeld", 0, 0, 0, 0, 22).rectTransform;
            picture = UiKit.Picture(frame, "Bild", null, 0, 0, 0, 0);

            var group = Group("Inhalt", 0, 0, w, FiguresY - 12);
            store = group.gameObject;
            amount = UiFaces.Number(group, "Menge", 4, StoreHeight + 10, StoreWidth - 8, 40);
            vessel = UiFaces.Container(group, "Behälter", 204, 0, 114, FiguresY - 16);
            for (int i = 0; i < LegendRows; i++)
            {
                materials[i] = UiKit.Picture(group, "Material", null, 326, i * LegendStep + 1, 18, 18);
                volumes[i] = Text(group, "Menge", 348, i * LegendStep, w - 348, 20, 12, UiKit.Paper, TextRole.Caption, true);
            }

            for (int i = 0; i < FigureRows; i++)
            {
                var row = Group("Kennzahl", 0, FiguresY + i * FigureStep, w, FigureStep);
                figures[i] = row.gameObject;
                UiGauges.Seam(row, 2, 0, w - 4);
                names[i] = Text(row, "Name", 4, 2, 236, FigureStep - 4, 13, UiKit.Muted, TextRole.Caption);
                values[i] = Text(row, "Wert", 244, 2, w - 248, FigureStep - 4, 15, UiKit.Paper, TextRole.Value, true, TextAlignmentOptions.MidlineRight);
            }
        }

        private RectTransform Group(string name, float x, float y, float w, float h)
        {
            var rect = UiKit.Box(root, x, y, w, h, Color.clear).rectTransform;
            rect.name = name;
            return rect;
        }

        protected override void Fill()
        {
            picture.sprite = GameIcons.Build(DeviceText.EntryId(mining, target));
            var content = Content;
            bool stores = content != null && content.Capacity > 0;
            Frame(stores ? StoreWidth : BuildingScreen.Column, stores ? StoreHeight : PlainHeight);
            if (store.activeSelf != stores) store.SetActive(stores);
            if (stores) FillStore(content);

            int used = KeyFigures(keys, numbers, stores);
            for (int i = 0; i < FigureRows; i++)
            {
                if (figures[i].activeSelf != i < used) figures[i].SetActive(i < used);
                if (i >= used) continue;
                names[i].text = Localization.Text(keys[i]);
                values[i].text = numbers[i];
            }
        }

        /// <summary>The picture field and, in its middle, the picture as large as fits.</summary>
        private void Frame(float w, float h)
        {
            if (frame.sizeDelta.x == w) return;
            frame.sizeDelta = new Vector2(w, h);
            float size = Mathf.Min(w, h) - 24;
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
            if (materials[row].gameObject.activeSelf == on) return;
            materials[row].gameObject.SetActive(on);
            volumes[row].gameObject.SetActive(on);
        }
    }
}
