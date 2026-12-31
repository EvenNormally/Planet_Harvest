using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>What a <see cref="CasingShape"/> draws inside its rectangle.</summary>
    public enum CasingShapeKind
    {
        /// <summary>
        /// Pointer instrument: an arc over the top that is filled up to <see cref="CasingShape.Value"/>, tick marks, a
        /// needle and its hub. The centre lies at the lower edge.
        /// </summary>
        Dial,
        /// <summary>Bar with cut ends, continuous or in <see cref="CasingShape.Count"/> segments.</summary>
        Bar,
        /// <summary>Upright ruler with ticks and a mark at <see cref="CasingShape.Value"/> (0 = bottom, 1 = top).</summary>
        Scale,
        /// <summary>
        /// Line through up to <see cref="CasingShape.MaxPoints"/> points: a pipe, or dashes that travel along it
        /// (<see cref="CasingShape.Value"/> is their phase).
        /// </summary>
        Path
    }

    /// <summary>
    /// Vector drawing for the instruments of the windows ("Gehäuse" look, ENTSCHEIDUNGEN.md #594), the counterpart of
    /// <see cref="UiShape"/> for the HUD and built by the same rules (#335): no textures, the mesh is rebuilt only when a
    /// value really changes, and building it allocates nothing. <see cref="Graphic.color"/> is the fill,
    /// <see cref="Track"/> the part that is not filled, <see cref="Accent"/> needle and marks.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class CasingShape : MaskableGraphic
    {
        public const int MaxPoints = 12;
        private const int ArcSteps = 64, DiscSteps = 24;

        [SerializeField] private CasingShapeKind kind;
        [SerializeField] private float value;
        [SerializeField] private float thickness = 6;
        [SerializeField] private int count = 5;
        [SerializeField] private float sweep = 180;
        [SerializeField] private bool dashed;
        [SerializeField] private Color32 track = new Color32(58, 66, 80, 255);
        [SerializeField] private Color32 accent = new Color32(255, 96, 16, 255);
        [SerializeField] private Color32 mark = new Color32(244, 240, 226, 255);

        private readonly Vector2[] points = new Vector2[MaxPoints];
        private int pointCount;

        /// <summary>Number of mesh rebuilds so far (tests: an unchanged value must not rebuild).</summary>
        public int Rebuilds { get; private set; }

        public CasingShapeKind Kind
        {
            get => kind;
            set { if (kind == value) return; kind = value; SetVerticesDirty(); }
        }

        /// <summary>Fill 0..1 (dial, bar, scale) or the phase of the dashes (path).</summary>
        public float Value
        {
            get => value;
            set
            {
                float next = kind == CasingShapeKind.Path ? value : Mathf.Clamp01(value);
                if (Mathf.Abs(next - this.value) < .0005f) return;
                this.value = next;
                SetVerticesDirty();
            }
        }

        /// <summary>Width of the dial's arc, gap of the bar's segments, width of a path (layout pixels).</summary>
        public float Thickness
        {
            get => thickness;
            set { if (Mathf.Approximately(thickness, value)) return; thickness = value; SetVerticesDirty(); }
        }

        /// <summary>Ticks of a dial or scale, segments of a bar (1 = continuous).</summary>
        public int Count
        {
            get => count;
            set { value = Mathf.Clamp(value, 0, 64); if (count == value) return; count = value; SetVerticesDirty(); }
        }

        /// <summary>Angle the dial's arc covers, in degrees, centred on the top (120..300).</summary>
        public float Sweep
        {
            get => sweep;
            set { value = Mathf.Clamp(value, 120, 300); if (Mathf.Approximately(sweep, value)) return; sweep = value; SetVerticesDirty(); }
        }

        /// <summary>A path of dashes instead of a pipe.</summary>
        public bool Dashed
        {
            get => dashed;
            set { if (dashed == value) return; dashed = value; SetVerticesDirty(); }
        }

        public Color32 Track
        {
            get => track;
            set { if (track.Equals(value)) return; track = value; SetVerticesDirty(); }
        }

        /// <summary>Needle of a dial, mark of a scale.</summary>
        public Color32 Accent
        {
            get => accent;
            set { if (accent.Equals(value)) return; accent = value; SetVerticesDirty(); }
        }

        /// <summary>Ticks.</summary>
        public Color32 Mark
        {
            get => mark;
            set { if (mark.Equals(value)) return; mark = value; SetVerticesDirty(); }
        }

        /// <summary>Point <paramref name="index"/> of a path, as shares of the rectangle (0,0 = top left).</summary>
        public void SetPoint(int index, float x, float y)
        {
            if (index < 0 || index >= MaxPoints) return;
            var point = new Vector2(x, y);
            bool changed = index >= pointCount || (points[index] - point).sqrMagnitude > 1e-8f;
            points[index] = point;
            if (index >= pointCount) pointCount = index + 1;
            if (changed) SetVerticesDirty();
        }

        /// <summary>Cuts the path to <paramref name="used"/> points.</summary>
        public void TrimPoints(int used)
        {
            used = Mathf.Clamp(used, 0, MaxPoints);
            if (used == pointCount) return;
            pointCount = used;
            SetVerticesDirty();
        }

        /// <summary>Where the centre of a dial lies and how long its radius is, in the space of this rectangle.</summary>
        public void DialGeometry(out Vector2 centre, out float radius)
        {
            Rect r = rectTransform.rect;
            DialGeometry(r, out centre, out radius, out _);
        }

        private void DialGeometry(Rect r, out Vector2 centre, out float radius, out float hub)
        {
            // An arc of more than a half turn reaches below its centre.
            float below = Mathf.Max(0, -Mathf.Cos(sweep * .5f * Mathf.Deg2Rad));
            radius = Mathf.Min(r.width * .5f, r.height / (1 + below + .13f));
            hub = Mathf.Max(6, radius * .1f);
            centre = new Vector2(r.center.x, r.yMin + radius * below + hub + 1);
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rebuilds++;
            Rect r = GetPixelAdjustedRect();
            if (r.width <= 0 || r.height <= 0) return;
            Color32 fill = color;
            switch (kind)
            {
                case CasingShapeKind.Dial: DrawDial(vh, r, fill); break;
                case CasingShapeKind.Bar: DrawBar(vh, r, fill); break;
                case CasingShapeKind.Scale: DrawScale(vh, r); break;
                case CasingShapeKind.Path: DrawPath(vh, r, fill); break;
            }
        }

        // ------------------------------------------------------------------ dial

        private static Vector2 Direction(float degrees)
        {
            float angle = degrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
        }

        private void DrawDial(VertexHelper vh, Rect r, Color32 fill)
        {
            DialGeometry(r, out Vector2 centre, out float radius, out float hub);
            float from = -sweep * .5f, to = sweep * .5f, at = Mathf.Lerp(from, to, value);
            float inner = Mathf.Max(hub + 4, radius - thickness);
            Arc(vh, centre, inner, radius, at, to, track);
            Arc(vh, centre, inner, radius, from, at, fill);
            // Ticks: from the outer edge into the band.
            for (int i = 0; i < count; i++)
            {
                float angle = count > 1 ? Mathf.Lerp(from, to, i / (float)(count - 1)) : 0;
                Vector2 out0 = Direction(angle), across = new Vector2(out0.y, -out0.x) * 1.1f;
                bool end = i == 0 || i == count - 1;
                Vector2 a = centre + out0 * (end ? inner - 2 : Mathf.Lerp(inner, radius, .42f)), b = centre + out0 * (radius + (end ? 0 : 1));
                UiShape.Quad(vh, a - across, a + across, b + across, b - across, mark);
            }
            // Needle with a dark edge under it, then the hub.
            Vector2 along = Direction(at), side = new Vector2(along.y, -along.x);
            float reach = Mathf.Lerp(inner, radius, .55f), root = hub * .62f;
            var shade = new Color32(8, 10, 14, 150);
            Needle(vh, centre, along, side, reach + 1.5f, root + 1.6f, 1.9f, shade);
            Needle(vh, centre, along, side, reach, root, .9f, accent);
            Disc(vh, centre, hub + 1.5f, new Color32(8, 10, 14, 255));
            Disc(vh, centre, hub, new Color32(126, 136, 152, 255));
            Disc(vh, centre, hub * .58f, new Color32(34, 38, 46, 255));
        }

        private static void Needle(VertexHelper vh, Vector2 centre, Vector2 along, Vector2 side, float reach, float root, float tip, Color32 tint)
        {
            Vector2 back = centre - along * root * .4f, end = centre + along * reach;
            UiShape.Quad(vh, back - side * root, back + side * root, end + side * tip, end - side * tip, tint);
        }

        /// <summary>Band of an arc between two angles (degrees, 0 = up, clockwise).</summary>
        private static void Arc(VertexHelper vh, Vector2 centre, float inner, float outer, float from, float to, Color32 tint)
        {
            if (to - from < .05f) return;
            int steps = Mathf.Max(1, Mathf.CeilToInt((to - from) / 360f * ArcSteps));
            Vector2 beforeIn = default, beforeOut = default;
            for (int i = 0; i <= steps; i++)
            {
                Vector2 direction = Direction(Mathf.Lerp(from, to, i / (float)steps));
                Vector2 pointIn = centre + direction * inner, pointOut = centre + direction * outer;
                if (i > 0) UiShape.Quad(vh, beforeIn, beforeOut, pointOut, pointIn, tint);
                beforeIn = pointIn;
                beforeOut = pointOut;
            }
        }

        private static void Disc(VertexHelper vh, Vector2 centre, float radius, Color32 tint)
        {
            int start = vh.currentVertCount;
            vh.AddVert(centre, tint, Vector2.zero);
            for (int i = 0; i < DiscSteps; i++) vh.AddVert(centre + Direction(i * 360f / DiscSteps) * radius, tint, Vector2.zero);
            for (int i = 0; i < DiscSteps; i++) vh.AddTriangle(start, start + 1 + i, start + 1 + (i + 1) % DiscSteps);
        }

        // ------------------------------------------------------------------ bar and scale

        private void DrawBar(VertexHelper vh, Rect r, Color32 fill)
        {
            int parts = Mathf.Max(1, count);
            float gap = parts > 1 ? thickness : 0, width = (r.width - gap * (parts - 1)) / parts;
            if (width <= 0) return;
            float cut = Mathf.Min(r.height * .3f, 4), filled = value * parts;
            for (int i = 0; i < parts; i++)
            {
                float x0 = r.xMin + i * (width + gap), x1 = x0 + width, part = Mathf.Clamp01(filled - i);
                float left = i == 0 ? cut : 0, right = i == parts - 1 ? cut : 0;
                Piece(vh, x0, x1, r.yMin, r.yMax, left, right, track);
                if (part > 0) Piece(vh, x0, Mathf.Lerp(x0, x1, part), r.yMin, r.yMax, left, part >= 1 ? right : 0, fill);
            }
        }

        /// <summary>Box whose outer ends are cut at the corners.</summary>
        private static void Piece(VertexHelper vh, float x0, float x1, float y0, float y1, float left, float right, Color32 tint)
        {
            if (x1 <= x0) return;
            left = Mathf.Min(left, (x1 - x0) * .5f);
            right = Mathf.Min(right, (x1 - x0) * .5f);
            UiShape.Box(vh, x0 + left, y0, x1 - right, y1, tint);
            if (left > 0) UiShape.Quad(vh, new Vector2(x0, y0 + left), new Vector2(x0, y1 - left), new Vector2(x0 + left, y1), new Vector2(x0 + left, y0), tint);
            if (right > 0) UiShape.Quad(vh, new Vector2(x1 - right, y0), new Vector2(x1 - right, y1), new Vector2(x1, y1 - right), new Vector2(x1, y0 + right), tint);
        }

        private void DrawScale(VertexHelper vh, Rect r)
        {
            float x = r.xMin + 8, top = r.yMax - 3, bottom = r.yMin + 3;
            UiShape.Box(vh, x, bottom - 1, x + 2, top + 1, mark);
            int ticks = Mathf.Max(2, count);
            for (int i = 0; i < ticks; i++)
            {
                float y = Mathf.Lerp(bottom, top, i / (float)(ticks - 1));
                UiShape.Box(vh, x, y - 1, x + (i % 2 == 0 ? Mathf.Min(14, r.width - 8) : Mathf.Min(8, r.width - 8)), y + 1, mark);
            }
            float at = Mathf.Lerp(bottom, top, value);
            UiShape.Box(vh, r.xMin - 1, at - 3.5f, x + Mathf.Min(16, r.width - 8) + 1, at + 3.5f, new Color32(8, 10, 14, 255));
            UiShape.Box(vh, r.xMin, at - 2.5f, x + Mathf.Min(16, r.width - 8), at + 2.5f, accent);
        }

        // ------------------------------------------------------------------ path

        private Vector2 Point(Rect r, int index) =>
            new Vector2(Mathf.Lerp(r.xMin, r.xMax, points[index].x), Mathf.Lerp(r.yMax, r.yMin, points[index].y));

        private void DrawPath(VertexHelper vh, Rect r, Color32 fill)
        {
            if (pointCount < 2) return;
            float half = thickness * .5f;
            if (!dashed)
            {
                for (int i = 0; i < pointCount - 1; i++) Stretch(vh, Point(r, i), Point(r, i + 1), half, fill);
                // Round the bends.
                for (int i = 1; i < pointCount - 1; i++) Disc(vh, Point(r, i), half, fill);
                return;
            }
            float period = Mathf.Max(6, thickness * 4.2f), dash = period * .58f;
            float phase = (value - Mathf.Floor(value)) * period, run = 0;
            for (int i = 0; i < pointCount - 1; i++)
            {
                Vector2 a = Point(r, i), b = Point(r, i + 1);
                float length = (b - a).magnitude;
                if (length < .01f) continue;
                Vector2 along = (b - a) / length;
                // Dashes are laid along the whole line; each piece is cut to the stretch it falls on.
                int first = Mathf.FloorToInt((run - phase) / period);
                for (int k = first; ; k++)
                {
                    float start = k * period + phase - run, end = start + dash;
                    if (start >= length) break;
                    float s = Mathf.Max(0, start), e = Mathf.Min(length, end);
                    if (e - s > .2f) Stretch(vh, a + along * s, a + along * e, half, fill);
                }
                run += length;
            }
        }

        private static void Stretch(VertexHelper vh, Vector2 a, Vector2 b, float half, Color32 tint)
        {
            Vector2 away = b - a;
            if (away.sqrMagnitude < 1e-6f) return;
            Vector2 across = new Vector2(-away.y, away.x).normalized * half;
            UiShape.Quad(vh, a - across, a + across, b + across, b - across, tint);
        }
    }

    /// <summary>Lets the value of a <see cref="CasingShape"/> glide to its target (<see cref="UiMotion.Approach"/>): no overshoot.</summary>
    [RequireComponent(typeof(CasingShape))]
    public sealed class CasingGlide : MonoBehaviour
    {
        private CasingShape shape;
        private float target;
        private bool seeded;

        public CasingShape Shape => shape ? shape : shape = GetComponent<CasingShape>();
        public float Target => target;

        /// <summary>New target 0..1; the first value is shown at once.</summary>
        public void Set(float value)
        {
            target = Mathf.Clamp01(value);
            if (seeded) return;
            seeded = true;
            Shape.Value = target;
        }

        /// <summary>Shows the value without gliding (a window that just opened).</summary>
        public void Snap(float value)
        {
            seeded = true;
            target = Mathf.Clamp01(value);
            Shape.Value = target;
        }

        private void Update()
        {
            if (!seeded || Mathf.Approximately(Shape.Value, target)) return;
            Shape.Value = UiMotion.Approach(Shape.Value, target, Time.unscaledDeltaTime);
        }
    }

    /// <summary>Moves the dashes of a path. A rate of 0 stops them; with reduced motion they stand still.</summary>
    [RequireComponent(typeof(CasingShape))]
    public sealed class CasingFlow : MonoBehaviour
    {
        /// <summary>Dash lengths per second (0 = standing).</summary>
        public float Rate;
        private CasingShape shape;
        private float phase;

        public CasingShape Shape => shape ? shape : shape = GetComponent<CasingShape>();

        private void Update()
        {
            if (Rate <= 0 || UiMotion.Reduced) return;
            phase = (phase + Rate * Time.unscaledDeltaTime) % 1f;
            Shape.Value = phase;
        }
    }
}
