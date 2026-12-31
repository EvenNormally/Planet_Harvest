using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// The look "Gehäuse" of the menus and device windows (ENTSCHEIDUNGEN.md #594): a window is the housing of a machine.
    /// A red painted plate with rubber buffers in its corners carries the title; a dark glass set into it shows what the
    /// device does as one large graphic; below it rubber keys, exactly one of them yellow. The gameplay HUD keeps the
    /// "Feldgerät" look of <see cref="UiKit"/>, which this class never changes: the signal colours are the same there and
    /// here, so a lamp, an icon and a number mean the same in the HUD and in a window.
    /// <para>On the paint stands only cream text (#599); signal colours belong on glass and rubber.</para>
    /// Surfaces come from <see cref="CasingArt"/>, windows from <see cref="CasingFrame"/>, controls from
    /// <see cref="CasingControls"/>, instruments from <see cref="CasingGauges"/>.
    /// </summary>
    public static class CasingKit
    {
        // ---- painted metal
        public static readonly Color32 Lacquer = new Color32(132, 38, 35, 255);
        /// <summary>The side of an edge that faces away from the light; seams in the paint.</summary>
        public static readonly Color32 LacquerShade = new Color32(88, 22, 23, 255);
        /// <summary>The side of an edge that catches the light.</summary>
        public static readonly Color32 LacquerEdge = new Color32(178, 68, 58, 255);
        public static readonly Color32 Outline = new Color32(32, 11, 12, 255);
        /// <summary>Where the paint came off. Never a text colour.</summary>
        public static readonly Color32 BareMetal = new Color32(150, 152, 150, 255);
        public static readonly Color32 Rust = new Color32(150, 84, 40, 255);

        // ---- rubber and glass (all fully opaque: text on them reads over a bright sky)
        public static readonly Color32 Rubber = new Color32(34, 38, 45, 255);
        public static readonly Color32 Glass = new Color32(17, 23, 30, 255);
        public static readonly Color32 GlassTile = new Color32(26, 33, 43, 255);
        public static readonly Color32 GlassLine = new Color32(78, 90, 106, 255);
        public static readonly Color32 Slot = new Color32(19, 22, 28, 255);
        /// <summary>The part of a bar, a scale or a dial that is not filled.</summary>
        public static readonly Color32 Track = new Color32(58, 66, 80, 255);

        // ---- text
        public static readonly Color32 Cream = UiKit.Paper;
        /// <summary>Secondary text.</summary>
        public static readonly Color32 Dim = UiKit.Muted;
        /// <summary>Text on the yellow key.</summary>
        public static readonly Color32 OnPrimary = UiKit.OnBright;

        // ---- signals: the values of the HUD kit
        /// <summary>Digital readouts and what is chosen.</summary>
        public static readonly Color32 Readout = UiKit.Cyan;
        /// <summary>The main action and what is reached.</summary>
        public static readonly Color32 Primary = new Color32(245, 181, 27, 255);
        /// <summary>The needle of a dial.</summary>
        public static readonly Color32 Needle = new Color32(255, 96, 16, 255);
        public static readonly Color32 LampOk = UiKit.Mint, LampWarn = UiKit.Selection, LampFault = UiKit.Pink;

        // ---- key states (multiplied onto the painted key)
        public static readonly Color KeyHover = new Color(1.3f, 1.3f, 1.34f), KeyDown = new Color(.78f, .78f, .8f),
            KeyOff = new Color(.56f, .56f, .58f), PrimaryHover = new Color(1.1f, 1.1f, 1.08f);

        /// <summary>Spacing in layout pixels (720p reference): edge of a window, gap between parts, a setting row, a key, the head.</summary>
        public const float Pad = 16, Gap = 8, Row = 44, KeyHeight = 46, Head = 78;
        /// <summary>Edge of a corner buffer and how far it stands out over the plate.</summary>
        // The inner edge of a buffer runs diagonally at 1.4 × its size: with these two it ends where the content begins (Pad).
        public const float Bumper = 34, BumperOut = 8;

        // ------------------------------------------------------------------ surfaces

        /// <summary>
        /// Dresses <paramref name="card"/> as the plate of a window: shadow, paint, wear, a few chips at the edges and the
        /// four buffers. All parts follow the card when it changes its size. <paramref name="seed"/> decides where the wear
        /// sits, so every window has its own and keeps it.
        /// </summary>
        public static Image Plate(RectTransform card, string seed, float bumper = Bumper)
        {
            int at = 0, hash = Seed(seed ?? card.name);
            var shadow = Layer(card, "Schatten", at++);
            shadow.rectTransform.offsetMin = new Vector2(-CasingArt.ShadowReach, -CasingArt.ShadowReach - 6);
            shadow.rectTransform.offsetMax = new Vector2(CasingArt.ShadowReach, CasingArt.ShadowReach - 6);
            Slice(shadow, CasingArt.Shadow);

            var paint = Layer(card, "Lack", at++);
            Slice(paint, CasingArt.Lacquer);
            paint.raycastTarget = true;

            var wear = (RectTransform)new GameObject("Abnutzung", typeof(RectTransform)).transform;
            wear.SetParent(card, false);
            wear.SetSiblingIndex(at++);
            Stretch(wear, 4, 4, 4, 4);
            var scratches = wear.gameObject.AddComponent<CasingWear>();
            scratches.texture = CasingArt.Wear;
            scratches.raycastTarget = false;
            scratches.Offset = new Vector2(Roll(hash, 1), Roll(hash, 2));

            var chips = (RectTransform)new GameObject("Abplatzer", typeof(RectTransform)).transform;
            chips.SetParent(card, false);
            chips.SetSiblingIndex(at++);
            Stretch(chips, 0, 0, 0, 0);
            Vector2 size = card.rect.size;
            if (size.x < 1) size = card.sizeDelta;
            int count = Mathf.Clamp(Mathf.RoundToInt((size.x + size.y) / 190f), 3, 8);
            for (int i = 0; i < count; i++) AddChip(chips, hash, i, size, bumper);

            for (int corner = 0; corner < 4; corner++)
            {
                bool right = (corner & 1) != 0, bottom = (corner & 2) != 0;
                var buffer = Box(card, 0, 0, bumper, bumper, Color.white);
                buffer.name = "Puffer " + corner;
                buffer.sprite = CasingArt.Bumper(corner);
                var rect = buffer.rectTransform;
                rect.SetSiblingIndex(at++);
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(right ? 1 : 0, bottom ? 0 : 1);
                rect.anchoredPosition = new Vector2(right ? BumperOut : -BumperOut, bottom ? -BumperOut : BumperOut);
            }
            return paint;
        }

        private static void AddChip(RectTransform holder, int hash, int index, Vector2 size, float bumper)
        {
            // Most wear sits next to the buffers, where hands and tools reach; the rest anywhere along an edge.
            float perimeter = 2 * (size.x + size.y), along = Roll(hash, 10 + index * 5) * perimeter;
            int edge = along < size.x ? 0 : along < size.x + size.y ? 1 : along < 2 * size.x + size.y ? 2 : 3;
            float length = edge % 2 == 0 ? size.x : size.y, free = (bumper + 10) / Mathf.Max(1, length);
            float t = index < 3 ? (Roll(hash, 11 + index * 5) < .5f ? free + .02f : 1 - free - .02f) : Mathf.Lerp(free, 1 - free, Roll(hash, 12 + index * 5));
            float scale = Mathf.Lerp(.55f, 1.05f, Roll(hash, 13 + index * 5));
            var chip = Box(holder, 0, 0, 32 * scale, 16 * scale, Color.white);
            chip.name = "Abplatzer";
            chip.sprite = CasingArt.Chip(Mathf.FloorToInt(Roll(hash, 14 + index * 5) * CasingArt.ChipKinds));
            var rect = chip.rectTransform;
            rect.pivot = new Vector2(.5f, 1);
            // The sprite's upper side is the edge of the plate; 1.5 px in, so the dark outline of the plate stays.
            switch (edge)
            {
                case 0: rect.anchorMin = rect.anchorMax = new Vector2(t, 1); rect.anchoredPosition = new Vector2(0, -1.5f); break;
                case 1: rect.anchorMin = rect.anchorMax = new Vector2(1, t); rect.anchoredPosition = new Vector2(-1.5f, 0); rect.localEulerAngles = new Vector3(0, 0, -90); break;
                case 2: rect.anchorMin = rect.anchorMax = new Vector2(t, 0); rect.anchoredPosition = new Vector2(0, 1.5f); rect.localEulerAngles = new Vector3(0, 0, 180); break;
                default: rect.anchorMin = rect.anchorMax = new Vector2(0, t); rect.anchoredPosition = new Vector2(1.5f, 0); rect.localEulerAngles = new Vector3(0, 0, 90); break;
            }
            if (Roll(hash, 15 + index * 5) < .5f) rect.localScale = new Vector3(-1, 1, 1);
        }

        /// <summary>The glass of a window: holds the large graphic.</summary>
        public static Image Pane(RectTransform parent, string name, float x, float y, float w, float h, bool glare = true)
        {
            var image = Box(parent, x, y, w, h, Color.white);
            image.name = name;
            Slice(image, CasingArt.Glass);
            if (glare && w >= 120 && h >= 90)
            {
                var shine = Box(image.rectTransform, 5, 5, 48, 48, Color.white);
                shine.name = "Glanz";
                shine.sprite = CasingArt.Glare;
            }
            return image;
        }

        /// <summary>Tile on a glass: a key figure, a row of a list.</summary>
        public static Image Tile(RectTransform parent, string name, float x, float y, float w, float h)
        {
            var image = Box(parent, x, y, w, h, Color.white);
            image.name = name;
            Slice(image, CasingArt.Tile);
            return image;
        }

        /// <summary>Sunken slot: a text field, a value, the track of a slider.</summary>
        public static Image Sunk(RectTransform parent, string name, float x, float y, float w, float h)
        {
            var image = Box(parent, x, y, w, h, Color.white);
            image.name = name;
            Slice(image, CasingArt.Slot);
            return image;
        }

        /// <summary>Seam in the paint (under the head of a window): a dark line with a light one below it.</summary>
        public static RectTransform Seam(RectTransform parent, float x, float y, float w)
        {
            var dark = Box(parent, x, y, w, 1.5f, LacquerShade);
            dark.name = "Naht";
            Color light = (Color)LacquerEdge;
            light.a = .4f;
            var lit = Box(dark.rectTransform, 0, 1.5f, w, 1, light);
            lit.name = "Lichtkante";
            lit.rectTransform.anchorMin = new Vector2(0, 1);
            lit.rectTransform.anchorMax = new Vector2(1, 1);
            lit.rectTransform.sizeDelta = new Vector2(0, 1);
            return dark.rectTransform;
        }

        /// <summary>Hairline on glass or rubber (between two rows, beside a label).</summary>
        public static Image Hair(RectTransform parent, float x, float y, float w, float h)
        {
            Color colour = (Color)GlassLine;
            colour.a = .7f;
            var line = Box(parent, x, y, w, h, colour);
            line.name = "Strich";
            return line;
        }

        /// <summary>Lamp in a socket; <see cref="SetLamp"/> gives it its colour.</summary>
        public static Image Lamp(RectTransform parent, string name, float x, float y, float size = 16)
        {
            var socket = Box(parent, x, y, size, size, Color.white);
            socket.name = name + "-Fassung";
            socket.sprite = CasingArt.Socket;
            var glow = Box(socket.rectTransform, -size * .45f, -size * .45f, size * 1.9f, size * 1.9f, Color.clear);
            glow.name = "Schein";
            glow.sprite = CasingArt.Glow;
            var lamp = Box(socket.rectTransform, 0, 0, size, size, LampOk);
            lamp.name = name;
            lamp.sprite = CasingArt.Light;
            lamp.gameObject.AddComponent<Pulse>().Target = lamp;
            return lamp;
        }

        /// <summary>Sets the lamp colour and lets it breathe while <paramref name="alarm"/> is set; grey = off.</summary>
        public static void SetLamp(Image lamp, Color32 colour, bool alarm)
        {
            UiGauges.SetLamp(lamp, colour, alarm);
            var glow = lamp.transform.parent.Find("Schein");
            if (!glow || !glow.TryGetComponent(out Image halo)) return;
            Color32 now = halo.color;
            bool off = colour.r == Track.r && colour.g == Track.g && colour.b == Track.b;
            byte alpha = (byte)(off ? 0 : 150);
            if (now.r == colour.r && now.g == colour.g && now.b == colour.b && now.a == alpha) return;
            halo.color = new Color32(colour.r, colour.g, colour.b, alpha);
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>Text in the kit's typeface; positions are layout pixels from the top left of the parent.</summary>
        public static TextMeshProUGUI Text(RectTransform parent, string name, float x, float y, float w, float h, float size, Color color,
            TextRole role, bool bold = false, TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft)
        {
            var label = UiKit.Label(parent, UiKit.Font, x, y, w, h, size, color, role, bold, alignment);
            label.name = name;
            var cut = bold ? Strong : Plain;
            if (cut)
            {
                // A real cut of the typeface: no artificial thickening, which also spreads the letters.
                label.font = cut;
                label.fontStyle = FontStyles.Normal;
            }
            return label;
        }

        private static TMP_FontAsset strong, plain;
        private static bool cutsLoaded;

        /// <summary>Fredoka SemiBold: titles, values, keys. Null without the asset (then the HUD typeface in bold).</summary>
        public static TMP_FontAsset Strong { get { LoadCuts(); return strong; } }
        /// <summary>Fredoka Medium: running text.</summary>
        public static TMP_FontAsset Plain { get { LoadCuts(); return plain; } }

        private static void LoadCuts()
        {
            if (cutsLoaded && (strong || !Application.isPlaying)) return;
            cutsLoaded = true;
            strong = Resources.Load<TMP_FontAsset>("Fonts/Fredoka SemiBold SDF");
            plain = Resources.Load<TMP_FontAsset>("Fonts/Fredoka Medium SDF");
        }

        public static Image Box(RectTransform parent, float x, float y, float w, float h, Color color) => UiKit.Box(parent, x, y, w, h, color);

        /// <summary>Picture (icon, symbol) at a place inside its parent.</summary>
        public static Image Picture(RectTransform parent, string name, Sprite sprite, float x, float y, float w, float h, Color color)
        {
            var image = UiKit.Picture(parent, name, sprite, x, y, w, h);
            image.color = color;
            return image;
        }

        /// <summary>Shows a sliced sprite of the kit; a part lower than its corners gets finer corners.</summary>
        public static void Slice(Image image, Sprite sprite)
        {
            image.sprite = sprite;
            image.type = Image.Type.Sliced;
            float low = Mathf.Min(image.rectTransform.rect.height, image.rectTransform.rect.width);
            if (low <= 0) low = Mathf.Min(image.rectTransform.sizeDelta.x, image.rectTransform.sizeDelta.y);
            float corners = sprite.border.x * 2 / CasingArt.Scale;
            image.pixelsPerUnitMultiplier = low > 0 && low < corners ? CasingArt.Scale * corners / low : CasingArt.Scale;
        }

        /// <summary>Lets a part fill its parent with the given distances to the edges.</summary>
        public static void Stretch(RectTransform rect, float left, float top, float right, float bottom)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(.5f, .5f);
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
        }

        private static Image Layer(RectTransform card, string name, int index)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(card, false);
            rect.SetSiblingIndex(index);
            Stretch(rect, 0, 0, 0, 0);
            var image = rect.gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            return image;
        }

        private static int Seed(string text)
        {
            unchecked
            {
                int hash = 23;
                foreach (char c in text) hash = hash * 31 + c;
                return hash;
            }
        }

        /// <summary>0..1 from a seed and a running number.</summary>
        private static float Roll(int hash, int index)
        {
            unchecked
            {
                uint h = (uint)hash * 2246822519u + (uint)index * 3266489917u;
                h = (h ^ (h >> 15)) * 2654435761u;
                h ^= h >> 13;
                return (h & 0xFFFFFF) / (float)0x1000000;
            }
        }
    }

    /// <summary>
    /// The wear over a painted plate. It tiles at a fixed size however large the plate is, and starts at its own place in
    /// the pattern, so two windows do not show the same scratches.
    /// </summary>
    public sealed class CasingWear : RawImage
    {
        private Vector2 offset;

        public Vector2 Offset
        {
            get => offset;
            set { offset = value; Fit(); }
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            Fit();
        }

        protected override void OnRectTransformDimensionsChange()
        {
            base.OnRectTransformDimensionsChange();
            Fit();
        }

        private void Fit()
        {
            Rect area = rectTransform.rect;
            uvRect = new Rect(offset.x, offset.y, area.width / CasingArt.WearTile, area.height / CasingArt.WearTile);
        }
    }
}
