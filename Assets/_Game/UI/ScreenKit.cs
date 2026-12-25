using PlanetHarvest.Audio;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Building blocks of the menus and device windows in the "Feldgerät" look (ENTSCHEIDUNGEN.md #328): a cast-iron
    /// plate with cut corners, sunken wells for groups, tiles for rows and tabs, a cyan light strip on what is active,
    /// orange for progress. Colours and spacing live in <see cref="UiKit"/>; this class only assembles them.
    /// </summary>
    public static class ScreenKit
    {
        /// <summary>Sunken group on a menu plate.</summary>
        public static readonly Color32 Well = new Color32(17, 20, 30, 255);
        private const string LightName = "Leuchte";

        /// <summary>Dimmed full-screen veil that holds a centred, screen-fitting card.</summary>
        public static RectTransform Veil(RectTransform screen, string name, out RectTransform card, Vector2 size)
        {
            var veil = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            veil.SetParent(screen, false);
            veil.anchorMin = Vector2.zero;
            veil.anchorMax = Vector2.one;
            veil.offsetMin = veil.offsetMax = Vector2.zero;
            var dim = veil.gameObject.AddComponent<Image>();
            dim.color = new Color32(8, 9, 16, 140);
            card = (RectTransform)new GameObject(name + " · Karte", typeof(RectTransform)).transform;
            card.SetParent(veil, false);
            card.anchorMin = card.anchorMax = card.pivot = new Vector2(.5f, .5f);
            card.sizeDelta = size;
            card.gameObject.AddComponent<UiFader>();
            card.gameObject.AddComponent<FitToScreen>();
            UiKit.Raster(card);
            veil.gameObject.SetActive(false);
            return veil;
        }

        /// <summary>
        /// Window docked to the right edge of the screen (device window): no dimming, the world stays in view. The
        /// returned root fills the screen and only switches the window on and off; it does not block clicks.
        /// </summary>
        public static RectTransform Dock(RectTransform screen, string name, out RectTransform card, Vector2 size, float margin = 16)
        {
            var root = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            root.SetParent(screen, false);
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = root.offsetMax = Vector2.zero;
            card = (RectTransform)new GameObject(name + " · Karte", typeof(RectTransform)).transform;
            card.SetParent(root, false);
            card.anchorMin = card.anchorMax = card.pivot = new Vector2(1, .5f);
            card.anchoredPosition = new Vector2(-margin, 0);
            card.sizeDelta = size;
            card.gameObject.AddComponent<UiFader>();
            card.gameObject.AddComponent<FitToScreen>();
            UiKit.Raster(card);
            root.gameObject.SetActive(false);
            return root;
        }

        /// <summary>Sunken well with cut corners that groups content on a menu plate.</summary>
        public static Image Panel(RectTransform parent, string name, float x, float y, float w, float h, float radius = 20)
        {
            var image = UiKit.Box(parent, x, y, w, h, Well);
            image.name = name;
            UiKit.Round(image, radius);
            return image;
        }

        /// <summary>Coloured line around a graphic (selection, glow). An alpha of 0 removes it.</summary>
        public static void Rim(Graphic graphic, Color32 color, float width = 2f)
        {
            var outline = graphic.GetComponent<Outline>();
            if (color.a == 0)
            {
                if (outline) outline.enabled = false;
                return;
            }
            if (!outline) outline = graphic.gameObject.AddComponent<Outline>();
            outline.enabled = true;
            outline.effectColor = color;
            outline.effectDistance = new Vector2(width, -width);
            outline.useGraphicAlpha = false;
        }

        /// <summary>Section heading in capitals with a small icon, e.g. "GESAMMELTE RESSOURCEN".</summary>
        public static TextMeshProUGUI Heading(RectTransform parent, Sprite icon, float x, float y, float w)
        {
            if (icon)
            {
                var image = UiKit.Box(parent, x, y + 3, 24, 24, Color.white);
                image.name = "Überschrift-Symbol";
                image.sprite = icon;
                image.preserveAspect = true;
            }
            var label = UiKit.Label(parent, UiKit.Font, x + (icon ? 32 : 0), y, w - (icon ? 32 : 0), 30, 18, UiKit.Paper, TextRole.Heading, true);
            label.characterSpacing = 3;
            return label;
        }

        /// <summary>Tile button; <see cref="SetActive"/> switches its light strip on (active tab, chosen entry).</summary>
        public static (Button button, TextMeshProUGUI label) Pill(RectTransform parent, float x, float y, float w, float h, float size,
            UnityEngine.Events.UnityAction action, ButtonVoice voice = ButtonVoice.Click)
        {
            var image = UiKit.Box(parent, x, y, w, h, Color.white);
            image.name = "Schaltfläche";
            UiKit.Round(image, h / 2);
            image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.normalColor = UiKit.DeepTile;
            colors.highlightedColor = UiKit.TileHover;
            colors.selectedColor = UiKit.TileHover;
            colors.pressedColor = UiKit.Selection;
            colors.disabledColor = UiKit.TileOff;
            colors.colorMultiplier = 1;
            colors.fadeDuration = .07f;
            button.colors = colors;
            ButtonSound.Give(button, voice);
            button.onClick.AddListener(action);
            image.gameObject.AddComponent<ButtonJuice>();
            var label = UiKit.Label(image.rectTransform, UiKit.Font, 10, 1, w - 20, h - 2, size, UiKit.Paper, TextRole.Value, true,
                TextAlignmentOptions.Center);
            Light(image.rectTransform, h).gameObject.SetActive(false);
            return (button, label);
        }

        /// <summary>The cyan light strip along the lower edge of a tile (ends before the cut corner).</summary>
        public static Image Light(RectTransform tile, float height)
        {
            var rect = (RectTransform)new GameObject(LightName, typeof(RectTransform)).transform;
            rect.SetParent(tile, false);
            rect.anchorMin = new Vector2(0, 0);
            rect.anchorMax = new Vector2(1, 0);
            rect.pivot = new Vector2(.5f, 0);
            float cut = Mathf.Clamp(height * .25f, UiKit.MinChamfer + 2, UiKit.Chamfer);
            rect.offsetMin = new Vector2(7, 3);
            rect.offsetMax = new Vector2(-(cut + 5), 5.5f);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = UiKit.Cyan;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>Active tile: dark teal with the light strip on; inactive: plain tile.</summary>
        public static void SetActive(Button button, TextMeshProUGUI label, bool active)
        {
            var colors = button.colors;
            Color32 normal = active ? UiKit.TileActive : UiKit.DeepTile;
            Color32 seen = colors.normalColor;
            if (seen.r == normal.r && seen.g == normal.g && seen.b == normal.b)
            {
                // Unchanged: nothing to rebuild (this runs with every refresh of a screen).
                var known = button.transform.Find(LightName);
                if (known ? known.gameObject.activeSelf == active : !active)
                {
                    label.color = UiKit.Paper;
                    return;
                }
            }
            colors.normalColor = normal;
            colors.highlightedColor = active ? new Color32(32, 92, 110, 255) : UiKit.TileHover;
            colors.selectedColor = colors.highlightedColor;
            button.colors = colors;
            label.color = UiKit.Paper;
            var light = button.transform.Find(LightName);
            if (!light && active) light = Light((RectTransform)button.transform, ((RectTransform)button.transform).rect.height).transform;
            if (light) light.gameObject.SetActive(active);
        }

        /// <summary>Key hint line for a footer: "[E] Ausrüsten".</summary>
        public static TextMeshProUGUI KeyHint(RectTransform parent, float x, float y, float w, TextAlignmentOptions alignment)
        {
            // Inside a panel: no world-text outline needed (and the label may still be inactive here).
            return UiKit.Label(parent, UiKit.Font, x, y, w, 28, 15, UiKit.Paper, TextRole.Hint, true, alignment);
        }

        /// <summary>Orange striped progress bar (backpack, container fill). Returns the fill image.</summary>
        public static Image Bar(RectTransform parent, float x, float y, float w, float h)
        {
            var track = UiKit.Box(parent, x, y, w, h, UiKit.Ink);
            track.name = "Balken";
            UiKit.Round(track, Mathf.Min(h / 2, 6));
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

        /// <summary>Level pips: orange = reached, steel = open.</summary>
        public static Image[] Pips(RectTransform parent, float x, float y, int count, float width = 22)
        {
            var pips = new Image[count];
            for (int i = 0; i < count; i++)
            {
                pips[i] = UiKit.Box(parent, x + i * (width + 4), y, width, 10, PipOpen);
                pips[i].name = "Stufe";
                UiKit.Round(pips[i], 5);
            }
            return pips;
        }

        private static readonly Color32 PipOpen = new Color32(74, 82, 104, 255);

        public static void SetPips(Image[] pips, int reached)
        {
            for (int i = 0; i < pips.Length; i++) pips[i].color = i < reached ? (Color)UiKit.Orange : PipOpen;
        }

        /// <summary>Roman level numbers for upgrade names ("Bohrleistung II").</summary>
        public static string Roman(int value) => value switch
        {
            0 => "0", 1 => "I", 2 => "II", 3 => "III", 4 => "IV", 5 => "V", 6 => "VI", 7 => "VII", 8 => "VIII", 9 => "IX", 10 => "X",
            _ => value.ToString()
        };

        private static Sprite stripes;

        /// <summary>Diagonal stripes (tile across a fill).</summary>
        public static Sprite Stripes
        {
            get
            {
                if (stripes) return stripes;
                const int size = 32;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "UI Streifen", wrapMode = TextureWrapMode.Repeat };
                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    pixels[y * size + x] = (x + y) % 16 < 8 ? new Color32(255, 255, 255, 255) : new Color32(255, 222, 176, 255);
                texture.SetPixels32(pixels);
                texture.Apply(false, true);
                stripes = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect);
                stripes.name = "UI Streifen";
                return stripes;
            }
        }
    }
}
