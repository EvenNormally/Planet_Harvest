using PlanetHarvest.Audio;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// UI kit "Feldgerät" for the code-built screens (ENTSCHEIDUNGEN.md #328): the UI reads like the displays on the
    /// machines of the game. Dark cast-iron plates with chamfered corners and an ink line, one cyan light strip for
    /// "active", ochre warning paint for the main action and warnings, orange for progress, the rounded Fredoka typeface.
    /// No white rims, no drop shadows. Colours and spacing live here; <see cref="ScreenKit"/> and
    /// <see cref="UiGauges"/> only assemble them.
    /// </summary>
    public static class UiKit
    {
        // ---- plates (all ≥ 90 % opaque: text on them must read over a white sky)
        /// <summary>Darkest plate: tracks, key caps, the picture well of a card.</summary>
        public static readonly Color32 Ink = new Color32(20, 22, 32, 246);
        /// <summary>Raised plate: plain buttons.</summary>
        public static readonly Color32 Slate = new Color32(50, 57, 76, 250);
        /// <summary>HUD plate.</summary>
        public static readonly Color32 Navy = new Color32(28, 32, 45, 236);
        /// <summary>Lighter plate on a HUD plate: tracks, the active hotbar field.</summary>
        public static readonly Color32 NavyLight = new Color32(66, 76, 98, 246);
        /// <summary>
        /// Plate of the full-screen menus and device windows. Fully opaque: in linear colour space a few percent of
        /// bright sky show clearly through a dark plate and wash out the small text on it.
        /// </summary>
        public static readonly Color32 Deep = new Color32(25, 29, 41, 255);
        /// <summary>Tile on a menu plate: rows, cards, inactive tabs.</summary>
        public static readonly Color32 DeepTile = new Color32(42, 48, 65, 250);
        /// <summary>Tile under the pointer.</summary>
        public static readonly Color32 TileHover = new Color32(58, 68, 92, 255);
        /// <summary>Active tile: a dark teal that carries the cyan light strip.</summary>
        public static readonly Color32 TileActive = new Color32(24, 70, 86, 255);
        /// <summary>Tile that cannot be used now.</summary>
        public static readonly Color32 TileOff = new Color32(34, 37, 48, 210);

        // ---- text
        public static readonly Color32 Paper = new Color32(244, 240, 226, 255);
        /// <summary>Secondary text: light enough for WCAG AA (≥ 4.5 : 1) on every plate.</summary>
        public static readonly Color32 Muted = new Color32(196, 204, 222, 255);
        /// <summary>Dark text on ochre, cyan and orange plates.</summary>
        public static readonly Color32 OnBright = new Color32(22, 22, 34, 255);

        // ---- signals (one accent per kind of information)
        /// <summary>Running, ready, enough: the green operating lamp.</summary>
        public static readonly Color32 Mint = new Color32(120, 232, 176, 255);
        /// <summary>Warning paint: main action, selection frame, "attention".</summary>
        public static readonly Color32 Selection = new Color32(240, 186, 66, 255);
        /// <summary>Fault: stopped, blocked, cannot be done.</summary>
        public static readonly Color32 Pink = new Color32(255, 122, 104, 255);
        /// <summary>Light strip: active tab, chosen entry, the thing looked at.</summary>
        public static readonly Color32 Cyan = new Color32(70, 226, 244, 255);
        public static readonly Color32 CyanGlow = new Color32(70, 226, 244, 96);
        /// <summary>Progress and fill.</summary>
        public static readonly Color32 Orange = new Color32(255, 152, 44, 255);
        /// <summary>Bare steel: neutral marks, empty segments, disabled symbols.</summary>
        public static readonly Color32 Steel = new Color32(118, 126, 142, 255);
        /// <summary>Ink line of the game's technology (#1A1221).</summary>
        public static readonly Color32 InkLine = new Color32(26, 18, 33, 255);
        /// <summary>Hairline that separates rows on a plate.</summary>
        public static readonly Color32 Seam = new Color32(255, 255, 255, 26);

        /// <summary>Signal colours as rich-text tags ("&lt;color=#…&gt;"), for status words inside a sentence.</summary>
        public const string GoodTag = "<color=#78E8B0>", BadTag = "<color=#FF7A68>", WarnTag = "<color=#F0BA42>", MutedTag = "<color=#C4CCDE>",
            LightTag = "<color=#46E2F4>", EndTag = "</color>";

        /// <summary>Spacing of the menu screens (layout pixels at 720p reference).</summary>
        public const float Gutter = 12, TileSize = 86;
        /// <summary>Corner cut of a full plate and the smallest one a button gets (layout pixels).</summary>
        public const float Chamfer = 12, MinChamfer = 5;

        private const int PlateSize = 128, PlateCut = 44, PlateCorner = 10, PlateInk = 7, PlateBorder = 52;
        private const int ChipSize = 64, ChipCut = 16, ChipBorder = 20;

        private static Sprite ring, plate, chip, frame, dots;
        private static TMP_FontAsset font;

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

        /// <summary>
        /// Distance to the edge of a plate inside a square of <paramref name="size"/> px (positive inside): the top left
        /// and bottom right corners are cut by <paramref name="cut"/>, the other two by <paramref name="corner"/>.
        /// </summary>
        private static float PlateDistance(float x, float y, float size, float cut, float corner)
        {
            const float diagonal = .70710678f;
            float d = Mathf.Min(Mathf.Min(x, size - x), Mathf.Min(y, size - y));
            d = Mathf.Min(d, (x + (size - y) - cut) * diagonal);          // top left
            d = Mathf.Min(d, ((size - x) + y - cut) * diagonal);          // bottom right
            d = Mathf.Min(d, ((size - x) + (size - y) - corner) * diagonal);
            return Mathf.Min(d, (x + y - corner) * diagonal);
        }

        private static Sprite MakePlate(string name, int size, int cut, int corner, int ink, int border, bool hollow)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
            };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = PlateDistance(x + .5f, y + .5f, size, cut, corner);
                float alpha = Mathf.Clamp01(d + .5f);
                byte shade = 255;
                if (hollow)
                {
                    // Frame only: a line as wide as the ink of the plate, for the selection frame.
                    alpha *= Mathf.Clamp01(ink - d + .5f);
                }
                else if (ink > 0)
                {
                    // Ink line outside, a lighter bevel line inside it, then the plate with a faint top-to-bottom shade.
                    float body = Mathf.Clamp01(d - ink + .5f);
                    float bevel = Mathf.Clamp01(ink * 1.6f - d + .5f);
                    float fill = Mathf.Lerp(Mathf.Lerp(226, 244, y / (size - 1f)), 255, bevel);
                    shade = (byte)Mathf.Lerp(58, fill, body);
                }
                pixels[y * size + x] = new Color32(shade, shade, shade, (byte)(alpha * 255));
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            var sprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect,
                new Vector4(border, border, border, border));
            sprite.name = name;
            return sprite;
        }

        /// <summary>White 9-slice plate: two cut corners, ink line and bevel baked in. The tint colours plate and line.</summary>
        public static Sprite Plate => plate ? plate : plate = MakePlate("UI Platte", PlateSize, PlateCut, PlateCorner, PlateInk, PlateBorder, false);

        /// <summary>Small 9-slice piece without a line: bars, pips, lamps, key caps.</summary>
        public static Sprite Chip => chip ? chip : chip = MakePlate("UI Plättchen", ChipSize, ChipCut, ChipCut, 0, ChipBorder, false);

        /// <summary>Outline of the plate only (selection, light frame).</summary>
        public static Sprite Frame => frame ? frame : frame = MakePlate("UI Rahmen", PlateSize, PlateCut, PlateCorner, PlateInk, PlateBorder, true);

        /// <summary>The plate sprite (kept under its old name for existing callers).</summary>
        public static Sprite Rounded => Plate;

        /// <summary>Faint dot screen that tiles over big plates (the halftone of the game's shader look).</summary>
        public static Sprite Dots
        {
            get
            {
                if (dots) return dots;
                const int size = 16;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "UI Raster", wrapMode = TextureWrapMode.Repeat };
                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = new Vector2(x + .5f - size / 2f, y + .5f - size / 2f).magnitude;
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(2.6f - d) * 255));
                }
                texture.SetPixels32(pixels);
                texture.Apply(false, true);
                dots = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect);
                dots.name = "UI Raster";
                return dots;
            }
        }

        /// <summary>
        /// Gives an image the plate look. <paramref name="radius"/> is the size class callers always passed (half the
        /// height for buttons, 24 to 30 for panels): from 12 on the image becomes a plate with ink line and a corner cut
        /// of up to <see cref="Chamfer"/>; smaller ones become plain chips (bars, pips).
        /// </summary>
        public static void Round(Image image, float radius = 24)
        {
            image.type = Image.Type.Sliced;
            if (radius >= 12)
            {
                float cut = Mathf.Clamp(radius * .5f, MinChamfer + 2, Chamfer);
                image.sprite = Plate;
                image.pixelsPerUnitMultiplier = PlateCut / cut;
            }
            else
            {
                image.sprite = Chip;
                image.pixelsPerUnitMultiplier = ChipCut / Mathf.Max(1, radius * .55f);
            }
        }

        /// <summary>Turns an image into the outline of a plate (selection frame, focus ring): line only, no fill.</summary>
        public static void Outline(Image image, float radius = 24)
        {
            image.sprite = Frame;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = PlateCut / Mathf.Clamp(radius * .5f, MinChamfer + 2, Chamfer);
            image.raycastTarget = false;
        }

        /// <summary>Tiled dot screen over a plate, inset so it stays inside the cut corners.</summary>
        public static Image Raster(RectTransform plate, float inset = 14)
        {
            var rect = (RectTransform)new GameObject("Raster", typeof(RectTransform)).transform;
            rect.SetParent(plate, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(inset, inset);
            rect.offsetMax = new Vector2(-inset, -inset);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = Dots;
            image.type = Image.Type.Tiled;
            image.pixelsPerUnitMultiplier = 2;
            image.color = new Color(1, 1, 1, .035f);
            image.raycastTarget = false;
            return image;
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

        /// <summary>Picture without a plate (icon, symbol) at a place inside its parent.</summary>
        public static Image Picture(RectTransform parent, string name, Sprite sprite, float x, float y, float w, float h)
        {
            var image = Box(parent, x, y, w, h, Color.white);
            image.name = name;
            image.sprite = sprite;
            image.preserveAspect = true;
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
            float w, float h, UnityEngine.Events.UnityAction action, ButtonVoice voice = ButtonVoice.Click)
        {
            var image = Box(parent, x, y, w, h, Slate);
            Round(image, h / 2);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            Tint(button);
            ButtonSound.Give(button, voice);
            button.onClick.AddListener(action);
            image.gameObject.AddComponent<ButtonJuice>();
            var label = Label(image.rectTransform, font, 8, 1, w - 16, h - 2, 16, Paper, TextRole.Value, true, TextAlignmentOptions.Center);
            return (button, label);
        }

        /// <summary>Button colour states of the kit: lighter under the pointer, ochre while pressed, dimmed when disabled.</summary>
        public static void Tint(Button button)
        {
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.22f, 1.22f, 1.26f);
            colors.selectedColor = new Color(1.22f, 1.22f, 1.26f);
            colors.pressedColor = new Color(1.9f, 1.5f, .6f);
            colors.disabledColor = new Color(.6f, .6f, .66f, .8f);
            colors.colorMultiplier = 1;
            colors.fadeDuration = .07f;
            button.colors = colors;
        }
    }
}
