using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Building blocks of the full-screen menus in the style of the inventory reference
    /// (Docs/Art/Referenzen/Referenz_Inventar.png): deep navy panels with a thin cyan rim, cyan pills with glow for the
    /// active tab or selection, orange for progress, big Fredoka text, soft shadows. Colours and spacing live in
    /// <see cref="UiKit"/>; this class only assembles them.
    /// </summary>
    public static class ScreenKit
    {
        /// <summary>Dimmed full-screen veil that holds a centred, screen-fitting card.</summary>
        public static RectTransform Veil(RectTransform screen, string name, out RectTransform card, Vector2 size)
        {
            var veil = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            veil.SetParent(screen, false);
            veil.anchorMin = Vector2.zero;
            veil.anchorMax = Vector2.one;
            veil.offsetMin = veil.offsetMax = Vector2.zero;
            var dim = veil.gameObject.AddComponent<Image>();
            dim.color = new Color32(10, 14, 36, 150);
            card = (RectTransform)new GameObject(name + " · Karte", typeof(RectTransform)).transform;
            card.SetParent(veil, false);
            card.anchorMin = card.anchorMax = card.pivot = new Vector2(.5f, .5f);
            card.sizeDelta = size;
            card.gameObject.AddComponent<UiFader>();
            card.gameObject.AddComponent<FitToScreen>();
            veil.gameObject.SetActive(false);
            return veil;
        }

        /// <summary>Deep navy panel with rounded corners and a thin cyan rim.</summary>
        public static Image Panel(RectTransform parent, string name, float x, float y, float w, float h, float radius = 20)
        {
            var image = UiKit.Box(parent, x, y, w, h, UiKit.Deep);
            image.name = name;
            UiKit.Round(image, radius);
            Rim(image, new Color32(58, 224, 255, 70));
            return image;
        }

        /// <summary>Replaces the light kit outline with a coloured rim (cyan glow for the selection).</summary>
        public static void Rim(Graphic graphic, Color32 color, float width = 2.5f)
        {
            var outline = graphic.GetComponent<Outline>();
            if (!outline) outline = graphic.gameObject.AddComponent<Outline>();
            outline.effectColor = color;
            outline.effectDistance = new Vector2(width, -width);
            outline.useGraphicAlpha = false;
        }

        /// <summary>Section heading with a small icon, e.g. "GESAMMELTE RESSOURCEN".</summary>
        public static TextMeshProUGUI Heading(RectTransform parent, Sprite icon, float x, float y, float w)
        {
            if (icon)
            {
                var image = UiKit.Box(parent, x, y + 2, 26, 26, Color.white);
                image.name = "Überschrift-Symbol";
                image.sprite = icon;
                image.preserveAspect = true;
            }
            return UiKit.Label(parent, UiKit.Font, x + (icon ? 34 : 0), y, w - (icon ? 34 : 0), 30, 19, UiKit.Paper, TextRole.Heading, true);
        }

        /// <summary>Pill button; <see cref="SetActive"/> switches it between cyan (active) and navy.</summary>
        public static (Button button, TextMeshProUGUI label) Pill(RectTransform parent, float x, float y, float w, float h, float size,
            UnityEngine.Events.UnityAction action)
        {
            var image = UiKit.Box(parent, x, y, w, h, Color.white);
            image.name = "Schaltfläche";
            UiKit.Round(image, h / 2);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.normalColor = UiKit.DeepTile;
            colors.highlightedColor = new Color32(52, 72, 128, 255);
            colors.selectedColor = new Color32(52, 72, 128, 255);
            colors.pressedColor = UiKit.Cyan;
            colors.disabledColor = new Color32(40, 46, 70, 200);
            colors.colorMultiplier = 1;
            colors.fadeDuration = .08f;
            button.colors = colors;
            button.onClick.AddListener(action);
            image.gameObject.AddComponent<ButtonJuice>();
            var label = UiKit.Label(image.rectTransform, UiKit.Font, 10, 1, w - 20, h - 2, size, UiKit.Paper, TextRole.Value, true,
                TextAlignmentOptions.Center);
            return (button, label);
        }

        /// <summary>Active pill: cyan with glow and dark text; inactive: navy with light text.</summary>
        public static void SetActive(Button button, TextMeshProUGUI label, bool active)
        {
            var colors = button.colors;
            colors.normalColor = active ? (Color)UiKit.Cyan : UiKit.DeepTile;
            colors.highlightedColor = active ? new Color32(120, 236, 255, 255) : new Color32(52, 72, 128, 255);
            colors.selectedColor = colors.highlightedColor;
            button.colors = colors;
            label.color = active ? new Color32(14, 24, 52, 255) : UiKit.Paper;
            Rim(button.targetGraphic, active ? UiKit.CyanGlow : new Color32(255, 255, 255, 40), active ? 4 : 2);
        }

        /// <summary>Key chip for the footer: "[E] Ausrüsten".</summary>
        public static TextMeshProUGUI KeyHint(RectTransform parent, float x, float y, float w, TextAlignmentOptions alignment)
        {
            // Inside a panel: no world-text outline needed (and the label may still be inactive here).
            return UiKit.Label(parent, UiKit.Font, x, y, w, 28, 15, UiKit.Paper, TextRole.Hint, true, alignment);
        }

        /// <summary>Orange striped progress bar (backpack, container fill). Returns the fill image.</summary>
        public static Image Bar(RectTransform parent, float x, float y, float w, float h)
        {
            var track = UiKit.Box(parent, x, y, w, h, new Color32(12, 18, 40, 255));
            track.name = "Balken";
            UiKit.Round(track, h / 2);
            var fill = UiKit.Box(track.rectTransform, 0, 0, w, h, UiKit.Orange);
            fill.name = "Füllung";
            fill.sprite = Stripes;
            fill.type = Image.Type.Tiled;
            fill.pixelsPerUnitMultiplier = 2;
            return fill;
        }

        public static void SetBar(Image fill, float share, float width)
        {
            fill.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Mathf.Max(0, width * Mathf.Clamp01(share)));
        }

        /// <summary>Level pips: orange = reached, grey = open.</summary>
        public static Image[] Pips(RectTransform parent, float x, float y, int count, float width = 22)
        {
            var pips = new Image[count];
            for (int i = 0; i < count; i++)
            {
                pips[i] = UiKit.Box(parent, x + i * (width + 4), y, width, 10, new Color32(90, 100, 130, 255));
                pips[i].name = "Stufe";
                UiKit.Round(pips[i], 5);
            }
            return pips;
        }

        public static void SetPips(Image[] pips, int reached)
        {
            for (int i = 0; i < pips.Length; i++) pips[i].color = i < reached ? (Color)UiKit.Orange : new Color32(90, 100, 130, 255);
        }

        /// <summary>Roman level numbers for upgrade names ("Bohrleistung II").</summary>
        public static string Roman(int value) => value switch
        {
            0 => "0", 1 => "I", 2 => "II", 3 => "III", 4 => "IV", 5 => "V", 6 => "VI", 7 => "VII", 8 => "VIII", 9 => "IX", 10 => "X",
            _ => value.ToString()
        };

        private static Sprite stripes;

        /// <summary>Diagonal orange stripes (tiles across the fill).</summary>
        private static Sprite Stripes
        {
            get
            {
                if (stripes) return stripes;
                const int size = 32;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "UI Streifen", wrapMode = TextureWrapMode.Repeat };
                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    pixels[y * size + x] = (x + y) % 16 < 8 ? new Color32(255, 255, 255, 255) : new Color32(255, 214, 160, 255);
                texture.SetPixels32(pixels);
                texture.Apply(false, true);
                stripes = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect);
                stripes.name = "UI Streifen";
                return stripes;
            }
        }
    }
}
