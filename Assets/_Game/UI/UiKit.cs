using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Cartoon UI kit for the code-built screens: big rounded corners (pill buttons), thick light outline, soft drop
    /// shadow, a gentle top-to-bottom gradient, the rounded Fredoka typeface and springy buttons. Palette from
    /// Docs/Art/ART_BIBLE.md (navy, mint, warm yellow), slightly brightened.
    /// </summary>
    public static class UiKit
    {
        public static readonly Color32 Ink = new Color32(34, 40, 84, 246);
        public static readonly Color32 Slate = new Color32(64, 76, 136, 250);
        public static readonly Color32 Paper = new Color32(255, 250, 236, 255);
        /// <summary>Secondary text: light enough for WCAG AA (≥ 4.5 : 1) on navy and ink panels.</summary>
        public static readonly Color32 Muted = new Color32(218, 224, 248, 255);
        public static readonly Color32 Mint = new Color32(128, 236, 196, 255);
        /// <summary>Art bible UI colours: navy panel, warm yellow selection.</summary>
        public static readonly Color32 Navy = new Color32(38, 44, 92, 236);
        public static readonly Color32 NavyLight = new Color32(66, 78, 138, 246);
        public static readonly Color32 Selection = new Color32(255, 210, 63, 255);
        public static readonly Color32 Pink = new Color32(255, 120, 196, 255);
        /// <summary>Inventory reference (Docs/Art/Referenzen/Referenz_Inventar.png): cyan selection with glow, orange progress/active tile.</summary>
        public static readonly Color32 Cyan = new Color32(58, 224, 255, 255);
        public static readonly Color32 CyanGlow = new Color32(58, 224, 255, 90);
        public static readonly Color32 Orange = new Color32(255, 150, 40, 255);
        /// <summary>Deep navy panel of the inventory screens (alpha ≥ 0.9 per UI rules).</summary>
        public static readonly Color32 Deep = new Color32(22, 30, 58, 236);
        public static readonly Color32 DeepTile = new Color32(32, 44, 80, 245);
        /// <summary>Spacing of the inventory screens (layout pixels at 720p reference).</summary>
        public const float Gutter = 12, TileSize = 86;

        private static Sprite ring;

        /// <summary>White ring (for radial fill progress such as holding E at the intake).</summary>
        public static Sprite Ring
        {
            get
            {
                if (ring) return ring;
                const int size = 96;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "UI Ring", wrapMode = TextureWrapMode.Clamp };
                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = new Vector2(x + .5f - size / 2f, y + .5f - size / 2f).magnitude;
                    float alpha = Mathf.Clamp01(Mathf.Min(d - 34, 46 - d) + .5f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255));
                }
                texture.SetPixels32(pixels);
                texture.Apply(false, true);
                ring = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 100);
                ring.name = "UI Ring";
                return ring;
            }
        }
        /// <summary>Light outline drawn around rounded cards and buttons.</summary>
        public static readonly Color32 Rim = new Color32(255, 255, 255, 120);
        public const int SpriteRadius = 32;

        private static Sprite rounded;
        private static TMP_FontAsset font;

        /// <summary>Fredoka (SIL OFL, Art/Fonts) with LiberationSans as fallback.</summary>
        public static TMP_FontAsset Font
        {
            get
            {
                if (font) return font;
                font = Resources.Load<TMP_FontAsset>("Fonts/Fredoka SDF");
                if (!font) font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
                return font;
            }
        }

        /// <summary>White rounded rectangle (radius 32 px) with a soft vertical gradient for 9-sliced panels.</summary>
        public static Sprite Rounded
        {
            get
            {
                if (rounded) return rounded;
                const int size = 96, radius = SpriteRadius;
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
                    // Top brighter than bottom; the 9-slice stretches the middle band smoothly.
                    byte shade = (byte)Mathf.Lerp(214, 255, y / (size - 1f));
                    pixels[y * size + x] = new Color32(shade, shade, shade, (byte)(alpha * 255));
                }
                texture.SetPixels32(pixels);
                texture.Apply(false, true);
                rounded = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 100, 0,
                    SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
                rounded.name = "UI Rundung";
                return rounded;
            }
        }

        /// <summary>
        /// Gives an image the rounded 9-sliced cartoon look. From 12 px radius on it also gets the light outline and
        /// the soft shadow; small bars stay plain.
        /// </summary>
        public static void Round(Image image, float radius = 24)
        {
            image.sprite = Rounded;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = SpriteRadius / Mathf.Max(1, radius);
            if (radius >= 12) Cartoon(image);
        }

        /// <summary>Thick light outline plus soft drop shadow (UGUI mesh effects, no extra objects).</summary>
        public static void Cartoon(Graphic graphic, bool outline = true)
        {
            if (outline && !graphic.GetComponent<Outline>())
            {
                var rim = graphic.gameObject.AddComponent<Outline>();
                rim.effectColor = Rim;
                rim.effectDistance = new Vector2(2.5f, -2.5f);
                rim.useGraphicAlpha = true;
            }
            if (!graphic.GetComponent<Shadow>() || graphic.GetComponents<Shadow>().Length < (outline ? 2 : 1))
            {
                var shadow = graphic.gameObject.AddComponent<Shadow>();
                shadow.effectColor = new Color(.05f, .04f, .16f, .38f);
                shadow.effectDistance = new Vector2(0, -5);
            }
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
            Round(image, 28);
            rect.gameObject.AddComponent<UiFader>();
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

        /// <summary>Role a label gets when the caller does not name one: big = title, bold = heading, else body text.</summary>
        public static TextRole RoleFor(float size, bool bold) =>
            size >= 24 ? TextRole.Title : bold && size >= 15 ? TextRole.Heading : bold ? TextRole.Value : TextRole.Body;

        public static TextMeshProUGUI Label(RectTransform parent, TMP_FontAsset font, float x, float y, float w, float h, int size,
            Color color, bool bold = false, TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft) =>
            Label(parent, font, x, y, w, h, size, color, RoleFor(size, bold), bold, alignment);

        public static TextMeshProUGUI Label(RectTransform parent, TMP_FontAsset font, float x, float y, float w, float h, float size,
            Color color, TextRole role, bool bold = false, TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft)
        {
            var rect = (RectTransform)new GameObject("Text", typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(w, h);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.font = Font ? Font : font;
            label.fontSize = size;
            label.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            label.color = color;
            label.alignment = alignment;
            UiText.Apply(label, role, size);
            label.raycastTarget = false;
            return label;
        }

        public static (Button button, TextMeshProUGUI label) Button(RectTransform parent, TMP_FontAsset font, float x, float y,
            float w, float h, UnityEngine.Events.UnityAction action)
        {
            var image = Box(parent, x, y, w, h, Slate);
            Round(image, h / 2);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            Tint(button);
            button.onClick.AddListener(action);
            image.gameObject.AddComponent<ButtonJuice>();
            var label = Label(image.rectTransform, font, 8, 1, w - 16, h - 2, 16, Paper, TextRole.Value, true, TextAlignmentOptions.Center);
            return (button, label);
        }

        /// <summary>Button colour states of the kit: bright hover, yellow press/selection, dimmed when disabled.</summary>
        public static void Tint(Button button)
        {
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.12f, 1.12f, 1.2f);
            colors.selectedColor = new Color(1f, .93f, .62f);
            colors.pressedColor = new Color(1f, .85f, .35f);
            colors.disabledColor = new Color(.62f, .62f, .7f, .85f);
            colors.colorMultiplier = 1.1f;
            colors.fadeDuration = .08f;
            button.colors = colors;
        }
    }
}
