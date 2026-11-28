using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>Small helpers to build the code-driven overlay panels in the HUD's flat style.</summary>
    internal static class UiKit
    {
        public static readonly Color32 Ink = new Color32(24, 43, 49, 245);
        public static readonly Color32 Slate = new Color32(52, 76, 79, 248);
        public static readonly Color32 Paper = new Color32(246, 244, 222, 255);
        public static readonly Color32 Muted = new Color32(186, 204, 200, 255);
        public static readonly Color32 Mint = new Color32(128, 229, 190, 255);
        /// <summary>Art bible UI colours: navy panel, warm yellow selection.</summary>
        public static readonly Color32 Navy = new Color32(28, 33, 64, 228);
        public static readonly Color32 NavyLight = new Color32(48, 56, 98, 240);
        public static readonly Color32 Selection = new Color32(255, 210, 63, 255);

        private static Sprite rounded;

        /// <summary>White rounded rectangle (radius 12 px) for 9-sliced panels, generated once at runtime.</summary>
        public static Sprite Rounded
        {
            get
            {
                if (rounded) return rounded;
                const int size = 48, radius = 12;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
                {
                    name = "UI Rundung", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
                };
                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(0, Mathf.Max(radius - x - .5f, x + .5f - (size - radius)));
                    float dy = Mathf.Max(0, Mathf.Max(radius - y - .5f, y + .5f - (size - radius)));
                    float alpha = Mathf.Clamp01(radius - Mathf.Sqrt(dx * dx + dy * dy) + .5f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255));
                }
                texture.SetPixels32(pixels);
                texture.Apply(false, true);
                rounded = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 100, 0,
                    SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
                rounded.name = "UI Rundung";
                return rounded;
            }
        }

        /// <summary>Gives an image the rounded 9-sliced look; small bars keep a proportionally smaller radius.</summary>
        public static void Round(Image image, float radius = 12)
        {
            image.sprite = Rounded;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 12f / Mathf.Max(1, radius);
        }

        public static RectTransform Panel(RectTransform parent, string name, Vector2 size, Color color)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.sizeDelta = size;
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return rect;
        }

        public static Image Box(RectTransform parent, float x, float y, float w, float h, Color color)
        {
            var rect = (RectTransform)new GameObject("Fläche", typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(w, h);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        public static TextMeshProUGUI Label(RectTransform parent, TMP_FontAsset font, float x, float y, float w, float h, int size,
            Color color, bool bold = false, TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft)
        {
            var rect = (RectTransform)new GameObject("Text", typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(w, h);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font;
            label.fontSize = size;
            label.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            label.color = color;
            label.alignment = alignment;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.raycastTarget = false;
            return label;
        }

        public static (Button button, TextMeshProUGUI label) Button(RectTransform parent, TMP_FontAsset font, float x, float y,
            float w, float h, UnityEngine.Events.UnityAction action)
        {
            var image = Box(parent, x, y, w, h, Slate);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(action);
            var label = Label(image.rectTransform, font, 4, 1, w - 8, h - 2, 15, Paper, true, TextAlignmentOptions.Center);
            return (button, label);
        }
    }
}
