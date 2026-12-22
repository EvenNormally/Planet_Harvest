using PlanetHarvest.Mining;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Large graphics for the faces of the device window (the 416 × 404 part of <see cref="BuildingScreen"/>): a vessel
    /// with material layers, moving water, a big number, a flow arrow. Positions are layout pixels from the top left of
    /// the parent, like in <see cref="UiGauges"/>. Build everything once in <see cref="DevicePart.Build"/>, then only set
    /// values in <see cref="DevicePart.Fill"/>: an unchanged value rebuilds nothing, and drawing allocates nothing.
    /// </summary>
    public static class UiFaces
    {
        private static T Make<T>(RectTransform parent, string name, float x, float y, float w, float h, Color32 colour) where T : Graphic
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(w, h);
            var graphic = rect.gameObject.AddComponent<T>();
            graphic.color = colour;
            graphic.raycastTarget = false;
            return graphic;
        }

        /// <summary>
        /// Empty vessel with a steel wall. <paramref name="round"/>: ball tank (an ellipse in the rectangle);
        /// <paramref name="taper"/> above 0: funnel, open on top, whose walls run in by this share of the width on each
        /// side (.35 = the bottom is 30 % as wide as the top); otherwise a box with cut corners. Fill it with
        /// <see cref="Layers"/>, <see cref="Vessel.SetLayer"/> or <see cref="Water"/>.
        /// </summary>
        public static Vessel Container(RectTransform parent, string name, float x, float y, float w, float h, bool round = false, float taper = 0)
        {
            var vessel = Make<Vessel>(parent, name, x, y, w, h, UiKit.Steel);
            vessel.Round = round;
            vessel.Taper = taper;
            vessel.Open = taper > 0;
            return vessel;
        }

        /// <summary>Stacks the content of a store in its vessel, one layer per material in its colour; returns the number of layers.</summary>
        public static int Layers(Vessel vessel, HarvestInventory content)
        {
            int used = 0;
            if (content != null && content.Capacity > 0)
                for (int m = 1; m < HarvestInventory.MaterialSlots && used < Vessel.MaxLayers; m++)
                {
                    long amount = content.AmountOf((MaterialId)m);
                    if (amount > 0) vessel.SetLayer(used++, (float)((double)amount / content.Capacity), IconKit.MaterialColor((MaterialId)m));
                }
            vessel.TrimLayers(used);
            return used;
        }

        /// <summary>
        /// Moving water inside a vessel, in its shape and clear of its wall. It fills the vessel up to the rim, so the
        /// vessel loses its headroom and its capacity mark (<see cref="Vessel.Full"/> = 1). Call after the vessel's
        /// wall and corners are set; set the level with <see cref="WaveFill.Set"/>.
        /// </summary>
        public static WaveFill Water(Vessel vessel, Color32 colour)
        {
            float inset = vessel.Wall + 1;
            vessel.Full = 1;
            var water = Make<WaveFill>(vessel.rectTransform, vessel.name + ":Wasser", 0, 0, 0, 0, colour);
            var rect = water.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(inset, inset);
            rect.offsetMax = new Vector2(-inset, -inset);
            water.Round = vessel.Round;
            water.Taper = vessel.Taper;
            water.Chamfer = Hull.Inner(vessel.Chamfer, inset);
            return water;
        }

        /// <summary>Moving water without a vessel: a plain rectangle that fills up to its level (a lake in section).</summary>
        public static WaveFill Wave(RectTransform parent, string name, float x, float y, float w, float h, Color32 colour) =>
            Make<WaveFill>(parent, name, x, y, w, h, colour);

        /// <summary>
        /// One big number with its unit at half size behind it and a caption below: <paramref name="size"/> is the font
        /// size of the number (34 to 48 reads as "big"), the whole block is about 1.3 × size + 18 high. A number too long
        /// for the width shrinks.
        /// </summary>
        public static BigNumber Number(RectTransform parent, string name, float x, float y, float w, int size,
            TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft) => new BigNumber(parent, name, x, y, w, size, alignment);

        /// <summary>
        /// Large arrow with dashes running through its shaft: <see cref="FlowDashes.Rate"/> sets the speed (0 = standing,
        /// about 1 = working, 2.5 = full rate), <c>Shape.color</c> its colour (steel while nothing flows). It points
        /// right; <paramref name="angle"/> turns it counter-clockwise around the centre of the given rectangle (90 = up,
        /// -90 = down, 180 = left), w stays its length.
        /// </summary>
        public static FlowDashes Arrow(RectTransform parent, string name, float x, float y, float w, float h, Color32 colour, float angle = 0, int dashes = 4)
        {
            var shape = UiGauges.Shape(parent, name, ShapeKind.Arrow, x, y, w, h, colour);
            shape.Count = dashes;
            var rect = shape.rectTransform;
            rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = new Vector2(x + w * .5f, -(y + h * .5f));
            rect.localRotation = Quaternion.Euler(0, 0, angle);
            return shape.gameObject.AddComponent<FlowDashes>();
        }

        /// <summary>
        /// Height (0..1) at which a ball tank shows a volume share: half full is half high, but the first tenth of the
        /// volume already stands about a fifth high.
        /// </summary>
        public static float BallLevel(float share)
        {
            share = Mathf.Clamp01(share);
            float low = 0, high = 1;
            for (int i = 0; i < 18; i++)
            {
                float middle = (low + high) * .5f;
                // Volume of a ball filled to height h (diameter 1), as a share of the whole.
                if (middle * middle * (3 - 2 * middle) < share) low = middle;
                else high = middle;
            }
            return share <= 0 ? 0 : share >= 1 ? 1 : (low + high) * .5f;
        }
    }

    /// <summary>Outline shared by vessel and water: how far its side stands in at a height, and level bands cut to it.</summary>
    internal readonly struct Hull
    {
        private const int RoundRows = 24;
        private readonly Rect area;
        private readonly bool round;
        /// <summary>The lower corner runs in by <see cref="run"/> over the height <see cref="rise"/>; upper corners are cut by <see cref="shoulder"/>.</summary>
        private readonly float run, rise, shoulder;

        public Hull(Rect area, bool round, float chamfer, float taper)
        {
            this.area = area;
            this.round = round;
            bool funnel = taper > 0;
            run = funnel ? area.width * Mathf.Min(taper, .48f) : Mathf.Clamp(chamfer, 0, Mathf.Min(area.width, area.height) * .5f);
            rise = funnel ? area.height : run;
            shoulder = funnel ? 0 : run;
        }

        /// <summary>Corner cut of a box that lies <paramref name="inset"/> inside another one with the given cut.</summary>
        public static float Inner(float chamfer, float inset) => Mathf.Max(0, chamfer - inset * .586f);

        /// <summary>Number of rows between which the sides are straight.</summary>
        public int Rows => round ? RoundRows : 3;

        /// <summary>Height of a row line, from the bottom (0) to the top (<see cref="Rows"/>).</summary>
        public float Row(int i)
        {
            if (round) return area.center.y - area.height * .5f * Mathf.Cos(Mathf.PI * i / RoundRows);
            return i <= 0 ? area.yMin : i == 1 ? area.yMin + rise : i == 2 ? area.yMax - shoulder : area.yMax;
        }

        private float Inset(float y)
        {
            if (round)
            {
                float v = (y - area.center.y) / (area.height * .5f);
                return area.width * .5f * (1 - Mathf.Sqrt(Mathf.Max(0, 1 - v * v)));
            }
            float up = y - area.yMin, down = area.yMax - y, inset = 0;
            if (rise > 0 && up < rise) inset = run * (1 - up / rise);
            return shoulder > 0 && down < shoulder ? Mathf.Max(inset, shoulder - down) : inset;
        }

        public float Left(float y) => area.xMin + Inset(y);
        public float Right(float y) => area.xMax - Inset(y);

        /// <summary>Highest point inside at a horizontal place (keeps wave crests out of the wall).</summary>
        public float Top(float x)
        {
            if (round)
            {
                float u = (x - area.center.x) / (area.width * .5f);
                return area.center.y + area.height * .5f * Mathf.Sqrt(Mathf.Max(0, 1 - u * u));
            }
            return area.yMax - Mathf.Max(0, shoulder - Mathf.Min(x - area.xMin, area.xMax - x));
        }

        /// <summary>Everything inside between two heights, shaded from <paramref name="low"/> to <paramref name="high"/>.</summary>
        public void Band(VertexHelper vh, float y0, float y1, Color32 low, Color32 high)
        {
            if (y1 <= y0) return;
            for (int i = 0; i < Rows; i++)
            {
                float a = Mathf.Max(y0, Row(i)), b = Mathf.Min(y1, Row(i + 1));
                if (b <= a) continue;
                Color32 below = Color32.Lerp(low, high, (a - y0) / (y1 - y0)), above = Color32.Lerp(low, high, (b - y0) / (y1 - y0));
                int start = vh.currentVertCount;
                vh.AddVert(new Vector2(Left(a), a), below, Vector2.zero);
                vh.AddVert(new Vector2(Left(b), b), above, Vector2.zero);
                vh.AddVert(new Vector2(Right(b), b), above, Vector2.zero);
                vh.AddVert(new Vector2(Right(a), a), below, Vector2.zero);
                vh.AddTriangle(start, start + 1, start + 2);
                vh.AddTriangle(start, start + 2, start + 3);
            }
        }
    }

    /// <summary>
    /// Container in section: wall, dark inside, material layers stacked from the bottom by their share of the capacity,
    /// and a dashed line where it is full. Make it with <see cref="UiFaces.Container"/>. <see cref="Graphic.color"/> is
    /// the wall. The mesh is rebuilt only when a value changes.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class Vessel : MaskableGraphic
    {
        public const int MaxLayers = 16, MaxMarks = 2;

        private readonly float[] shares = new float[MaxLayers];
        private readonly Color32[] colours = new Color32[MaxLayers];
        private readonly float[] marks = { -1, -1 };
        private int used;
        private bool round, open;
        private float wall = 4, chamfer = 14, taper, full = .92f;

        /// <summary>Number of mesh rebuilds so far (tests: an unchanged value must not rebuild).</summary>
        public int Rebuilds { get; private set; }

        /// <summary>Ball tank instead of a box.</summary>
        public bool Round { get => round; set { if (round == value) return; round = value; SetVerticesDirty(); } }
        /// <summary>No lid (hopper, funnel).</summary>
        public bool Open { get => open; set { if (open == value) return; open = value; SetVerticesDirty(); } }
        /// <summary>Thickness of the wall.</summary>
        public float Wall { get => wall; set => Change(ref wall, value); }
        /// <summary>Corner cut of the box.</summary>
        public float Chamfer { get => chamfer; set => Change(ref chamfer, value); }
        /// <summary>Above 0 a funnel: share of the width by which each wall runs in towards the bottom.</summary>
        public float Taper { get => taper; set => Change(ref taper, value); }
        /// <summary>Height share that stands for "full". Below 1 a dashed line marks it; at 1 there is no line.</summary>
        public float Full { get => full; set => Change(ref full, Mathf.Clamp(value, .1f, 1)); }

        private void Change(ref float field, float value)
        {
            if (Mathf.Approximately(field, value)) return;
            field = value;
            SetVerticesDirty();
        }

        /// <summary>Sets layer <paramref name="index"/> (0 = lowest) to a share of the capacity; finish a pass with <see cref="TrimLayers"/>.</summary>
        public void SetLayer(int index, float share, Color32 colour)
        {
            if (index < 0 || index >= MaxLayers) return;
            share = Mathf.Clamp01(share);
            bool changed = index >= used || Mathf.Abs(shares[index] - share) > .0005f || !colours[index].Equals(colour);
            shares[index] = share;
            colours[index] = colour;
            if (index >= used) used = index + 1;
            if (changed) SetVerticesDirty();
        }

        /// <summary>Cuts the stack to <paramref name="count"/> layers (0 = empty).</summary>
        public void TrimLayers(int count)
        {
            count = Mathf.Clamp(count, 0, MaxLayers);
            if (count == used) return;
            used = count;
            SetVerticesDirty();
        }

        /// <summary>Solid line at a share of the capacity: 0 = ochre (minimum), 1 = white (maximum); below 0 hides it.</summary>
        public void SetMark(int index, float share)
        {
            if (index < 0 || index >= MaxMarks || Mathf.Abs(marks[index] - share) < .0005f) return;
            marks[index] = share;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rebuilds++;
            Rect r = GetPixelAdjustedRect();
            if (r.width <= wall * 2 || r.height <= wall * 2) return;
            Color32 hollow = UiKit.Ink;
            new Hull(r, round, chamfer, taper).Band(vh, r.yMin, r.yMax, hollow, hollow);

            var inner = Shrink(r, wall);
            var inside = new Hull(inner, round, Hull.Inner(chamfer, wall), taper);
            float height = inner.height * full, y = inner.yMin;
            for (int i = 0; i < used; i++)
            {
                if (shares[i] <= 0) continue;
                // Even a trace of a material stays visible.
                float top = Mathf.Min(y + Mathf.Max(2, shares[i] * height), inner.yMax);
                if (top <= y) break;
                float gap = i < used - 1 && top - y > 4 ? 1 : 0;
                inside.Band(vh, y, top - gap, Color32.Lerp(colours[i], UiKit.Ink, .24f), colours[i]);
                y = top;
            }
            if (used > 0 && y > inner.yMin + 3)
                inside.Band(vh, y - 2, y, Color32.Lerp(colours[used - 1], UiKit.Paper, .5f), Color32.Lerp(colours[used - 1], UiKit.Paper, .5f));

            if (full < .999f) Line(vh, inside, inner.yMin + height, UiKit.Muted, true);
            for (int i = 0; i < MaxMarks; i++)
                if (marks[i] >= 0) Line(vh, inside, inner.yMin + Mathf.Clamp01(marks[i]) * height, i == 0 ? UiKit.Selection : UiKit.Paper, false);

            DrawWall(vh, r);
        }

        private static Rect Shrink(Rect r, float by) => new Rect(r.xMin + by, r.yMin + by, r.width - by * 2, r.height - by * 2);

        private static void Line(VertexHelper vh, in Hull inside, float y, Color32 tint, bool dashed)
        {
            float from = inside.Left(y), to = inside.Right(y);
            if (!dashed) { UiShape.Box(vh, from, y - 1, to, y + 1, tint); return; }
            for (float x = from + 3; x < to; x += 12) UiShape.Box(vh, x, y - .75f, Mathf.Min(x + 7, to), y + .75f, tint);
        }

        private void DrawWall(VertexHelper vh, Rect r)
        {
            Color32 tint = color;
            var middle = new Hull(Shrink(r, wall * .5f), round, Hull.Inner(chamfer, wall * .5f), taper);
            int rows = middle.Rows;
            for (int i = 0; i < rows; i++)
            {
                float a = middle.Row(i), b = middle.Row(i + 1);
                Stroke(vh, new Vector2(middle.Left(a), a), new Vector2(middle.Left(b), b), tint);
                Stroke(vh, new Vector2(middle.Right(a), a), new Vector2(middle.Right(b), b), tint);
            }
            float bottom = middle.Row(0), top = middle.Row(rows);
            Stroke(vh, new Vector2(middle.Left(bottom), bottom), new Vector2(middle.Right(bottom), bottom), tint);
            if (!open) Stroke(vh, new Vector2(middle.Left(top), top), new Vector2(middle.Right(top), top), tint);
        }

        /// <summary>Piece of the wall; a little longer than its ends, so the bends close.</summary>
        private void Stroke(VertexHelper vh, Vector2 a, Vector2 b, Color32 tint)
        {
            Vector2 along = b - a;
            if (along.sqrMagnitude < .01f) return;
            float half = wall * .5f;
            along = along.normalized * half;
            var across = new Vector2(-along.y, along.x);
            a -= along * .4f;
            b += along * .4f;
            UiShape.Quad(vh, a - across, a + across, b + across, b - across, tint);
        }
    }

    /// <summary>
    /// Water that fills its rectangle (or the shape of a vessel) up to a level, darker towards the ground, with a lighter
    /// crest on a gently moving surface. Make it with <see cref="UiFaces.Water"/> or <see cref="UiFaces.Wave"/>; give the
    /// level with <see cref="Set"/>, it glides there. Two summed sines move the surface; the mesh is rebuilt at most
    /// twenty times a second and only while the object is active. With reduced motion the surface stands still.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class WaveFill : MaskableGraphic
    {
        private const int Columns = 40;
        private const float RebuildSeconds = .05f, CrestHeight = 2.5f;

        private float shown, target, nextAt, swell = 3, chamfer, taper;
        private bool seeded, stale, round;
        private Color32 crest;
        private bool ownCrest;

        /// <summary>Number of mesh rebuilds so far (tests).</summary>
        public int Rebuilds { get; private set; }
        /// <summary>Level it glides to, 0..1 of its height.</summary>
        public float Target => target;
        /// <summary>Level shown right now (to let a float or a pipe follow the surface).</summary>
        public float Shown => shown;
        /// <summary>Height of the waves above and below the level, in layout pixels (default 3).</summary>
        public float Swell { get => swell; set { if (Mathf.Approximately(swell, value)) return; swell = value; SetVerticesDirty(); } }
        /// <summary>Colour of the crest line; without one it is a lighter shade of the water.</summary>
        public Color32 Crest { get => ownCrest ? crest : Color32.Lerp(color, UiKit.Paper, .55f); set { crest = value; ownCrest = true; SetVerticesDirty(); } }
        /// <summary>Shape of the vessel around it, see <see cref="Vessel"/>.</summary>
        public bool Round { get => round; set { if (round == value) return; round = value; SetVerticesDirty(); } }
        public float Chamfer { get => chamfer; set { if (Mathf.Approximately(chamfer, value)) return; chamfer = value; SetVerticesDirty(); } }
        public float Taper { get => taper; set { if (Mathf.Approximately(taper, value)) return; taper = value; SetVerticesDirty(); } }

        /// <summary>New level 0..1 of the height; the first one is shown at once, later ones are glided to.</summary>
        public void Set(float level)
        {
            target = Mathf.Clamp01(level);
            if (!seeded) Snap(target);
        }

        /// <summary>Shows a level without gliding (the window changed to another device).</summary>
        public void Snap(float level)
        {
            seeded = true;
            target = Mathf.Clamp01(level);
            if (Mathf.Approximately(shown, target)) return;
            shown = target;
            SetVerticesDirty();
        }

        private void Update()
        {
            if (!seeded) return;
            if (!Mathf.Approximately(shown, target))
            {
                shown = UiMotion.Approach(shown, target, Time.unscaledDeltaTime);
                stale = true;
            }
            bool moves = shown > 0 && !UiMotion.Reduced;
            if (!moves && !stale || Time.unscaledTime < nextAt) return;
            nextAt = Time.unscaledTime + RebuildSeconds;
            stale = false;
            SetVerticesDirty();
        }

        private static float Surface(float x, float time) => .6f * Mathf.Sin(x * .055f + time * 1.7f) + .4f * Mathf.Sin(x * .11f - time * 2.3f);

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rebuilds++;
            Rect r = GetPixelAdjustedRect();
            if (r.width <= 0 || r.height <= 0 || shown < .001f) return;
            var hull = new Hull(r, round, chamfer, taper);
            float level = r.yMin + shown * r.height;
            // Calm near the ground and under the lid: the waves never leave the vessel.
            float swing = Mathf.Min(swell, Mathf.Min(level - r.yMin, r.yMax - level) * .5f), trough = level - swing;
            Color32 fill = color, deep = Color32.Lerp(fill, UiKit.Ink, .45f), light = Crest;
            deep.a = fill.a;
            hull.Band(vh, r.yMin, trough, deep, fill);

            float time = UiMotion.Reduced ? 0 : Time.unscaledTime, left = hull.Left(trough), right = hull.Right(trough);
            float lastX = 0, lastY = 0;
            for (int i = 0; i <= Columns; i++)
            {
                float x = Mathf.Lerp(left, right, i / (float)Columns);
                float y = Mathf.Max(trough, Mathf.Min(level + swing * Surface(x - r.xMin, time), hull.Top(x)));
                if (i > 0)
                {
                    UiShape.Quad(vh, new Vector2(lastX, trough), new Vector2(lastX, lastY), new Vector2(x, y), new Vector2(x, trough), fill);
                    UiShape.Quad(vh, new Vector2(lastX, Mathf.Max(r.yMin, lastY - CrestHeight)), new Vector2(lastX, lastY), new Vector2(x, y),
                        new Vector2(x, Mathf.Max(r.yMin, y - CrestHeight)), light);
                }
                lastX = x;
                lastY = y;
            }
        }
    }

    /// <summary>
    /// Big number of a face: value, unit at half size, caption below (<see cref="UiFaces.Number"/>). Writes its labels
    /// only when a text changed.
    /// </summary>
    public sealed class BigNumber
    {
        private const float CaptionHeight = 18;
        private readonly TextMeshProUGUI value, caption;
        private string number, unit;

        /// <summary>The whole block (to move or hide it).</summary>
        public RectTransform Root { get; }
        /// <summary>Colour of the number (default paper; ochre or pink for a warning).</summary>
        public Color32 Colour { set => this.value.color = value; }

        internal BigNumber(RectTransform parent, string name, float x, float y, float w, int size, TextAlignmentOptions alignment)
        {
            float h = Mathf.Ceil(size * 1.3f);
            Root = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            Root.SetParent(parent, false);
            Root.anchorMin = Root.anchorMax = Root.pivot = Vector2.up;
            Root.anchoredPosition = new Vector2(x, -y);
            Root.sizeDelta = new Vector2(w, h + CaptionHeight);
            value = UiKit.Label(Root, UiKit.Font, 0, 0, w, h, size, UiKit.Paper, TextRole.Title, true, alignment);
            value.name = "Zahl";
            caption = UiKit.Label(Root, UiKit.Font, 0, h, w, CaptionHeight, 13, UiKit.Muted, TextRole.Caption, false, alignment);
            caption.name = "Beschriftung";
        }

        /// <summary>"12" with "/ 400 m³" behind it and "Inhalt" below; unit and caption may be null.</summary>
        public void Set(string shownNumber, string shownUnit, string shownCaption)
        {
            if (number != shownNumber || unit != shownUnit)
            {
                number = shownNumber;
                unit = shownUnit;
                value.text = string.IsNullOrEmpty(unit) ? number : number + " <size=50%>" + unit + "</size>";
            }
            if (caption.text != shownCaption) caption.text = shownCaption ?? string.Empty;
        }
    }
}
