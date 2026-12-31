using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// A digital value: the number large in the colour of the readouts, its unit smaller behind it, a caption above or
    /// below. Texts are only written when they change.
    /// </summary>
    public sealed class CasingReadout
    {
        public RectTransform Root;
        public TextMeshProUGUI Value, Caption;
        private string number, unit;
        private int unitSize;

        internal CasingReadout(int unitSize) => this.unitSize = unitSize;

        public Color32 Colour { set { if (!((Color32)Value.color).Equals(value)) Value.color = value; } }

        /// <summary>"12" with "/ 400 m³" behind it and "Inhalt" as caption; unit and caption may be null.</summary>
        public void Set(string shownNumber, string shownUnit = null, string shownCaption = null)
        {
            if (number != shownNumber || unit != shownUnit)
            {
                number = shownNumber;
                unit = shownUnit;
                Value.text = string.IsNullOrEmpty(shownUnit) ? shownNumber : $"{shownNumber} <size={unitSize}>{shownUnit}</size>";
            }
            if (Caption && shownCaption != null && Caption.text != shownCaption) Caption.text = shownCaption;
        }
    }

    /// <summary>Pointer instrument with its value in the middle: needle and arc glide, the number is exact.</summary>
    public sealed class CasingDial
    {
        public RectTransform Root;
        public CasingShape Shape;
        public CasingGlide Glide;
        public CasingReadout Readout;

        /// <summary>Colour of the filled arc (a readout colour, or a lamp colour for a state).</summary>
        public Color32 Fill { set { if (!((Color32)Shape.color).Equals(value)) Shape.color = value; } }

        /// <summary>Share 0..1 for the needle; number, unit and caption for the middle.</summary>
        public void Set(float share, string number, string unit = null, string caption = null)
        {
            Glide.Set(share);
            Readout.Set(number, unit, caption);
        }
    }

    /// <summary>A key figure on a glass tile: picture, what it is, its value and, where it has a limit, a bar.</summary>
    public sealed class CasingStat
    {
        public Image Tile, Picture;
        public TextMeshProUGUI Caption, Value;
        public CasingGlide Bar;

        public void Set(string value, float share = -1)
        {
            if (Value.text != value) Value.text = value;
            if (Bar && share >= 0) Bar.Set(share);
        }

        public void SetCaption(string caption)
        {
            if (Caption.text != caption) Caption.text = caption;
        }
    }

    /// <summary>
    /// The instruments of the "Gehäuse" look (ENTSCHEIDUNGEN.md #594): the function of a device as one large graphic on
    /// its glass. Everything here is a mesh or a text that changes only with its value (#335) and glides without
    /// overshoot (#336). Positions are layout pixels from the top left of the parent.
    /// </summary>
    public static class CasingGauges
    {
        private static CasingShape Shape(RectTransform parent, string name, CasingShapeKind kind, float x, float y, float w, float h, Color32 colour)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(w, h);
            var shape = rect.gameObject.AddComponent<CasingShape>();
            shape.Kind = kind;
            shape.color = colour;
            shape.Track = CasingKit.Track;
            shape.Accent = CasingKit.Needle;
            shape.Mark = CasingKit.Cream;
            shape.raycastTarget = false;
            return shape;
        }

        /// <summary>
        /// Pointer instrument in the given rectangle. <paramref name="sweep"/> is the angle of its arc (180 = half
        /// circle, 240 = the classic gauge); the value stands below the hub when the arc is a half circle, otherwise
        /// inside it.
        /// </summary>
        public static CasingDial Dial(RectTransform parent, string name, float x, float y, float w, float h, int ticks = 11, float sweep = 240,
            int numberSize = 30)
        {
            var root = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            root.SetParent(parent, false);
            root.anchorMin = root.anchorMax = root.pivot = Vector2.up;
            root.anchoredPosition = new Vector2(x, -y);
            root.sizeDelta = new Vector2(w, h);
            float text = Mathf.Ceil(numberSize * 1.25f) + 18;
            // An arc wider than a half circle is open at the bottom: the number stands in the gap.
            var shape = Shape(root, "Zeiger", CasingShapeKind.Dial, 0, 0, w, h - text * (sweep > 200 ? .55f : 1), CasingKit.Readout);
            shape.Sweep = sweep;
            shape.Count = ticks;
            shape.Thickness = Mathf.Clamp(Mathf.Min(w, h) * .085f, 6, 16);
            var dial = new CasingDial { Root = root, Shape = shape, Glide = shape.gameObject.AddComponent<CasingGlide>() };
            dial.Readout = Readout(root, "Wert", 0, h - text, w, numberSize, TextAlignmentOptions.Center);
            return dial;
        }

        /// <summary>
        /// Digital value. The block is about 1.25 × <paramref name="size"/> + 18 high: the number, the caption below.
        /// </summary>
        public static CasingReadout Readout(RectTransform parent, string name, float x, float y, float w, int size,
            TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft, bool caption = true)
        {
            float h = Mathf.Ceil(size * 1.25f);
            var root = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            root.SetParent(parent, false);
            root.anchorMin = root.anchorMax = root.pivot = Vector2.up;
            root.anchoredPosition = new Vector2(x, -y);
            root.sizeDelta = new Vector2(w, h + (caption ? 18 : 0));
            var readout = new CasingReadout(Mathf.Max(12, Mathf.RoundToInt(size * .55f))) { Root = root };
            readout.Value = CasingKit.Text(root, "Zahl", 0, 0, w, h, size, CasingKit.Readout, TextRole.Title, true, alignment);
            readout.Value.enableAutoSizing = true;
            readout.Value.fontSizeMax = size;
            readout.Value.fontSizeMin = Mathf.Max(12, size * .55f);
            if (caption) readout.Caption = CasingKit.Text(root, "Beschriftung", 0, h, w, 18, 13, CasingKit.Dim, TextRole.Caption, false, alignment);
            return readout;
        }

        /// <summary>
        /// Key figure on a tile: picture left, caption above the value. With <paramref name="bar"/> a thin bar runs
        /// along the lower edge (a share of a limit).
        /// </summary>
        public static CasingStat Stat(RectTransform parent, string name, float x, float y, float w, float h, Sprite picture, bool bar = false)
        {
            var stat = new CasingStat { Tile = CasingKit.Tile(parent, name, x, y, w, h) };
            var rect = stat.Tile.rectTransform;
            float icon = picture ? Mathf.Min(h - 16, 34) : 0, at = picture ? 10 + icon + 8 : 12, room = h - (bar ? 12 : 0);
            stat.Picture = CasingKit.Picture(rect, "Bild", picture, 10, (room - icon) * .5f, icon, icon, Color.white);
            stat.Picture.enabled = picture;
            stat.Caption = CasingKit.Text(rect, "Name", at, room * .5f - 21, w - at - 8, 18, 13, CasingKit.Dim, TextRole.Caption);
            stat.Value = CasingKit.Text(rect, "Wert", at, room * .5f - 4, w - at - 8, 24, 18, CasingKit.Cream, TextRole.Value, true);
            if (bar) stat.Bar = Bar(rect, "Balken", 10, h - 15, w - 20, 6, 1, CasingKit.Readout);
            return stat;
        }

        /// <summary>Fill bar: continuous with <paramref name="segments"/> = 1, otherwise in that many pieces.</summary>
        public static CasingGlide Bar(RectTransform parent, string name, float x, float y, float w, float h, int segments, Color32 colour)
        {
            var shape = Shape(parent, name, CasingShapeKind.Bar, x, y, w, h, colour);
            shape.Count = segments;
            shape.Thickness = segments > 1 ? Mathf.Clamp(w / segments * .14f, 2, 5) : 0;
            return shape.gameObject.AddComponent<CasingGlide>();
        }

        /// <summary>Upright ruler with a mark that glides (a level against its limits).</summary>
        public static CasingGlide Scale(RectTransform parent, string name, float x, float y, float w, float h, int ticks = 9)
        {
            var shape = Shape(parent, name, CasingShapeKind.Scale, x, y, w, h, CasingKit.Cream);
            shape.Count = ticks;
            shape.Mark = CasingKit.GlassLine;
            return shape.gameObject.AddComponent<CasingGlide>();
        }

        /// <summary>
        /// Pipe through the points given with <see cref="CasingShape.SetPoint"/> (shares of the rectangle). Use it twice:
        /// once as the pipe in <see cref="CasingKit.Track"/>, once dashed on top, whose <see cref="CasingFlow.Rate"/>
        /// shows that something flows.
        /// </summary>
        public static CasingFlow Path(RectTransform parent, string name, float x, float y, float w, float h, Color32 colour, bool dashed, float thickness = 6)
        {
            var shape = Shape(parent, name, CasingShapeKind.Path, x, y, w, h, colour);
            shape.Dashed = dashed;
            shape.Thickness = thickness;
            return shape.gameObject.AddComponent<CasingFlow>();
        }

        /// <summary>
        /// A station of a flow (sender, drone, receiver, an output): a round socket with its picture. Returns the picture;
        /// the socket is its parent.
        /// </summary>
        public static Image Node(RectTransform parent, string name, float x, float y, float size, Sprite picture)
        {
            var socket = CasingKit.Box(parent, x, y, size, size, Color.white);
            socket.name = name;
            socket.sprite = CasingArt.Socket;
            float inner = size * .64f;
            var image = CasingKit.Picture(socket.rectTransform, "Bild", picture, (size - inner) * .5f, (size - inner) * .5f, inner, inner, Color.white);
            image.enabled = picture;
            return image;
        }

        /// <summary>Level pips of a device ("Stufe 2 von 3"): a short bar in pieces.</summary>
        public static CasingShape Pips(RectTransform parent, string name, float x, float y, float w, float h, int levels)
        {
            var shape = Shape(parent, name, CasingShapeKind.Bar, x, y, w, h, CasingKit.Cream);
            shape.Count = Mathf.Max(1, levels);
            shape.Thickness = 3;
            // On paint: the empty pieces are the dark side of the paint, not the grey of the glass.
            shape.Track = CasingKit.LacquerShade;
            return shape;
        }

        public static void SetPips(CasingShape pips, int level, int levels)
        {
            pips.Count = Mathf.Max(1, levels);
            pips.Value = levels > 0 ? Mathf.Clamp01(level / (float)levels) : 0;
        }
    }
}
