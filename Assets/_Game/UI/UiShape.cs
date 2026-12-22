using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>What a <see cref="UiShape"/> draws inside its rectangle.</summary>
    public enum ShapeKind
    {
        /// <summary>Ring gauge: track plus an arc from the top, clockwise, for <see cref="UiShape.Value"/> 0..1.</summary>
        Ring,
        /// <summary>Row of slanted segments; <see cref="UiShape.Value"/> 0..1 fills them from the left.</summary>
        Segments,
        /// <summary>Horizontal bar of coloured parts (shares of the whole) on a track.</summary>
        Stack,
        /// <summary>Upright column that fills from the bottom, with optional marks (minimum, maximum).</summary>
        Column,
        /// <summary>Dashes that travel from left to right (material flow); <see cref="UiShape.Value"/> is the phase.</summary>
        Flow,
        /// <summary>Line through up to <see cref="UiShape.MaxPoints"/> samples (history of a rate).</summary>
        Spark,
        /// <summary>Large arrow to the right with dashes travelling through its shaft; <see cref="UiShape.Value"/> is the phase.</summary>
        Arrow
    }

    /// <summary>
    /// Vector drawing for the gauges of the UI: no textures, sharp at every resolution and UI scale. The mesh is rebuilt
    /// only when a value really changes (every setter compares first), and building it allocates nothing (the vertex
    /// helper is pooled by the canvas). Colours: <see cref="Graphic.color"/> is the fill, <see cref="Track"/> the part
    /// that is not filled.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class UiShape : MaskableGraphic
    {
        public const int MaxParts = 12, MaxPoints = 32, MaxMarks = 2;
        private const int ArcSteps = 48;

        [SerializeField] private ShapeKind kind;
        [SerializeField] private float value;
        [SerializeField] private float thickness = 4;
        [SerializeField] private int count = 5;
        [SerializeField] private Color32 track = new Color32(62, 70, 92, 255);

        private readonly float[] shares = new float[MaxParts];
        private readonly Color32[] colours = new Color32[MaxParts];
        private readonly float[] points = new float[MaxPoints];
        private readonly float[] marks = { -1, -1 };
        private int partCount, pointCount;

        /// <summary>Number of mesh rebuilds so far (tests: an unchanged value must not rebuild).</summary>
        public int Rebuilds { get; private set; }

        public ShapeKind Kind
        {
            get => kind;
            set { if (kind == value) return; kind = value; SetVerticesDirty(); }
        }

        /// <summary>Fill 0..1 (ring, segments, column) or the dash phase (flow, arrow).</summary>
        public float Value
        {
            get => value;
            set
            {
                float next = kind == ShapeKind.Flow || kind == ShapeKind.Arrow ? value : Mathf.Clamp01(value);
                if (Mathf.Abs(next - this.value) < .0005f) return;
                this.value = next;
                SetVerticesDirty();
            }
        }

        /// <summary>Line width of ring and spark, gap of the segments, dash height of the flow (layout pixels).</summary>
        public float Thickness
        {
            get => thickness;
            set { if (Mathf.Approximately(thickness, value)) return; thickness = value; SetVerticesDirty(); }
        }

        /// <summary>Number of segments or dashes.</summary>
        public int Count
        {
            get => count;
            set { value = Mathf.Clamp(value, 1, 64); if (count == value) return; count = value; SetVerticesDirty(); }
        }

        public Color32 Track
        {
            get => track;
            set { if (track.Equals(value)) return; track = value; SetVerticesDirty(); }
        }

        /// <summary>Parts of a <see cref="ShapeKind.Stack"/> bar: call <see cref="ClearParts"/>, then add each share (0..1).</summary>
        public void ClearParts()
        {
            if (partCount == 0) return;
            partCount = 0;
            SetVerticesDirty();
        }

        /// <summary>Sets part <paramref name="index"/>; rebuilds only if share or colour changed.</summary>
        public void SetPart(int index, float share, Color32 colour)
        {
            if (index < 0 || index >= MaxParts) return;
            share = Mathf.Clamp01(share);
            bool changed = index >= partCount || Mathf.Abs(shares[index] - share) > .0005f || !colours[index].Equals(colour);
            shares[index] = share;
            colours[index] = colour;
            if (index >= partCount) partCount = index + 1;
            if (changed) SetVerticesDirty();
        }

        /// <summary>Cuts the stack to <paramref name="used"/> parts (after a <see cref="SetPart"/> pass).</summary>
        public void TrimParts(int used)
        {
            used = Mathf.Clamp(used, 0, MaxParts);
            if (used == partCount) return;
            partCount = used;
            SetVerticesDirty();
        }

        /// <summary>Mark on a column at 0..1 of its height (below 0 = none).</summary>
        public void SetMark(int index, float at)
        {
            if (index < 0 || index >= MaxMarks || Mathf.Abs(marks[index] - at) < .0005f) return;
            marks[index] = at;
            SetVerticesDirty();
        }

        /// <summary>Samples of a spark line, each 0..1 of the height.</summary>
        public void SetPoints(float[] samples, int used)
        {
            used = Mathf.Clamp(used, 0, MaxPoints);
            bool changed = used != pointCount;
            for (int i = 0; i < used; i++)
            {
                float sample = Mathf.Clamp01(samples[i]);
                if (Mathf.Abs(points[i] - sample) > .0005f) changed = true;
                points[i] = sample;
            }
            pointCount = used;
            if (changed) SetVerticesDirty();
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
                case ShapeKind.Ring: DrawRing(vh, r, fill); break;
                case ShapeKind.Segments: DrawSegments(vh, r, fill); break;
                case ShapeKind.Stack: DrawStack(vh, r); break;
                case ShapeKind.Column: DrawColumn(vh, r, fill); break;
                case ShapeKind.Flow: DrawFlow(vh, r, fill); break;
                case ShapeKind.Spark: DrawSpark(vh, r, fill); break;
                case ShapeKind.Arrow: DrawArrow(vh, r, fill); break;
            }
        }

        internal static void Quad(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 tint)
        {
            int start = vh.currentVertCount;
            vh.AddVert(a, tint, Vector2.zero);
            vh.AddVert(b, tint, Vector2.zero);
            vh.AddVert(c, tint, Vector2.zero);
            vh.AddVert(d, tint, Vector2.zero);
            vh.AddTriangle(start, start + 1, start + 2);
            vh.AddTriangle(start, start + 2, start + 3);
        }

        internal static void Box(VertexHelper vh, float x0, float y0, float x1, float y1, Color32 tint)
        {
            if (x1 <= x0 || y1 <= y0) return;
            Quad(vh, new Vector2(x0, y0), new Vector2(x0, y1), new Vector2(x1, y1), new Vector2(x1, y0), tint);
        }

        private void DrawRing(VertexHelper vh, Rect r, Color32 fill)
        {
            Vector2 centre = r.center;
            float outer = Mathf.Min(r.width, r.height) * .5f, inner = Mathf.Max(0, outer - thickness);
            Arc(vh, centre, inner, outer, value, 1, track);
            Arc(vh, centre, inner, outer, 0, value, fill);
        }

        /// <summary>Arc from share <paramref name="from"/> to <paramref name="to"/> of the full turn (0 = top, clockwise).</summary>
        private static void Arc(VertexHelper vh, Vector2 centre, float inner, float outer, float from, float to, Color32 tint)
        {
            if (to - from < .001f) return;
            int steps = Mathf.Max(1, Mathf.CeilToInt((to - from) * ArcSteps));
            Vector2 beforeIn = default, beforeOut = default;
            for (int i = 0; i <= steps; i++)
            {
                float angle = Mathf.Lerp(from, to, i / (float)steps) * Mathf.PI * 2;
                var direction = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
                Vector2 pointIn = centre + direction * inner, pointOut = centre + direction * outer;
                if (i > 0) Quad(vh, beforeIn, beforeOut, pointOut, pointIn, tint);
                beforeIn = pointIn;
                beforeOut = pointOut;
            }
        }

        private void DrawSegments(VertexHelper vh, Rect r, Color32 fill)
        {
            // Slanted like the cut corners of the plates.
            float slant = Mathf.Min(r.height * .45f, 6), gap = thickness;
            float width = (r.width - slant - gap * (count - 1)) / count;
            if (width <= 0) return;
            float filled = value * count;
            for (int i = 0; i < count; i++)
            {
                float x0 = r.xMin + i * (width + gap), x1 = x0 + width;
                float part = Mathf.Clamp01(filled - i);
                if (part < 1) Slanted(vh, x0, x1, r.yMin, r.yMax, slant, track);
                if (part > 0) Slanted(vh, x0, Mathf.Lerp(x0, x1, part), r.yMin, r.yMax, slant, fill);
            }
        }

        private static void Slanted(VertexHelper vh, float x0, float x1, float y0, float y1, float slant, Color32 tint)
        {
            if (x1 <= x0) return;
            Quad(vh, new Vector2(x0, y0), new Vector2(x0 + slant, y1), new Vector2(x1 + slant, y1), new Vector2(x1, y0), tint);
        }

        private void DrawStack(VertexHelper vh, Rect r)
        {
            Box(vh, r.xMin, r.yMin, r.xMax, r.yMax, track);
            float x = r.xMin;
            for (int i = 0; i < partCount; i++)
            {
                float width = shares[i] * r.width;
                if (width <= 0) continue;
                float end = Mathf.Min(r.xMax, x + width);
                // A dark hairline between two parts keeps equal colours apart.
                Box(vh, x, r.yMin, end - (i < partCount - 1 && width > 3 ? 1 : 0), r.yMax, colours[i]);
                x = end;
                if (x >= r.xMax) break;
            }
        }

        private void DrawColumn(VertexHelper vh, Rect r, Color32 fill)
        {
            Box(vh, r.xMin, r.yMin, r.xMax, r.yMax, track);
            float top = Mathf.Lerp(r.yMin, r.yMax, value);
            Box(vh, r.xMin, r.yMin, r.xMax, top, fill);
            // Surface line: a lighter edge on top of the fill, like the sight glass of a tank.
            if (value > .02f && value < .995f)
                Box(vh, r.xMin, top - 1.5f, r.xMax, top, Color32.Lerp(fill, new Color32(255, 255, 255, 255), .45f));
            for (int i = 0; i < MaxMarks; i++)
            {
                if (marks[i] < 0) continue;
                float y = Mathf.Lerp(r.yMin, r.yMax, Mathf.Clamp01(marks[i]));
                Box(vh, r.xMin - 3, y - 1, r.xMax + 3, y + 1, i == 0 ? UiKit.Selection : UiKit.Paper);
            }
        }

        private void DrawFlow(VertexHelper vh, Rect r, Color32 fill) =>
            Dashes(vh, r.xMin, r.xMax, r.center.y, Mathf.Min(thickness, r.height), fill);

        private void Dashes(VertexHelper vh, float from, float to, float y, float height, Color32 fill)
        {
            float step = (to - from) / count, dash = step * .55f;
            float y0 = y - height * .5f, y1 = y0 + height, slant = height * .6f;
            float phase = value - Mathf.Floor(value);
            for (int i = -1; i < count; i++)
            {
                float x0 = from + (i + phase) * step, x1 = x0 + dash;
                float left = Mathf.Max(x0, from), right = Mathf.Min(x1, to - slant);
                if (right <= left) continue;
                Slanted(vh, left, right, y0, y1, slant, fill);
            }
        }

        /// <summary>Shaft in the track colour with the dashes inside it, head in the fill colour.</summary>
        private void DrawArrow(VertexHelper vh, Rect r, Color32 fill)
        {
            float neck = r.xMax - Mathf.Min(r.height * .8f, r.width * .5f), half = r.height * .24f, y = r.center.y;
            Box(vh, r.xMin, y - half, neck, y + half, track);
            Dashes(vh, r.xMin, neck, y, half * 1.3f, fill);
            var tip = new Vector2(r.xMax, y);
            Quad(vh, new Vector2(neck, r.yMin), new Vector2(neck, r.yMax), tip, tip, fill);
        }

        private void DrawSpark(VertexHelper vh, Rect r, Color32 fill)
        {
            Box(vh, r.xMin, r.yMin, r.xMax, r.yMin + 1, track);
            if (pointCount < 2) return;
            float half = thickness * .5f;
            Vector2 before = default;
            for (int i = 0; i < pointCount; i++)
            {
                var point = new Vector2(Mathf.Lerp(r.xMin, r.xMax, i / (float)(pointCount - 1)),
                    Mathf.Lerp(r.yMin + half, r.yMax - half, points[i]));
                if (i > 0)
                {
                    Vector2 along = (point - before).normalized, across = new Vector2(-along.y, along.x) * half;
                    Quad(vh, before - across, before + across, point + across, point - across, fill);
                }
                before = point;
            }
        }
    }
}
