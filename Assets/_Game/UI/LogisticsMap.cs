using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Map of one network in the logistics overview (#304, plan 7.2): every chain as a line in its state colour, thicker
    /// with its slowest tier, seen from above (tangent plane at the network's middle, planet north up). A material filter
    /// dims the chains that neither carry the material nor deliver it. Segments and dots are a fixed pool; a chain with many
    /// masts is drawn through every n-th of them. A chain with a problem carries its state symbol in the middle, so the map
    /// reads without the colour.
    /// </summary>
    public sealed class LogisticsMap
    {
        public const int MaxSegments = 240, MaxDots = 96, MaxMarks = 32, PointsPerChain = 12;
        private readonly RectTransform area;
        private readonly Image[] segments = new Image[MaxSegments];
        private readonly Image[] dots = new Image[MaxDots];
        private readonly Image[] marks = new Image[MaxMarks];
        private readonly Vector2[] points = new Vector2[PointsPerChain + 2];
        private readonly float width, height;
        private int usedSegments, usedDots, usedMarks;

        /// <summary>Lines and dots drawn now (tests).</summary>
        public int Segments => usedSegments;
        public int Dots => usedDots;

        public LogisticsMap(RectTransform parent, float x, float y, float w, float h)
        {
            width = w;
            height = h;
            area = (RectTransform)new GameObject("Netzkarte", typeof(RectTransform), typeof(RectMask2D)).transform;
            area.SetParent(parent, false);
            area.anchorMin = area.anchorMax = area.pivot = Vector2.up;
            area.anchoredPosition = new Vector2(x, -y);
            area.sizeDelta = new Vector2(w, h);
            var ground = area.gameObject.AddComponent<Image>();
            ground.color = UiKit.Ink;
            ground.raycastTarget = false;
            UiKit.Round(ground, 10);
            for (int i = 0; i < MaxSegments; i++)
            {
                var image = UiKit.Box(area, 0, 0, 1, 1, Color.white);
                image.name = "Strahl";
                image.raycastTarget = false;
                image.rectTransform.pivot = new Vector2(0, .5f);
                image.gameObject.SetActive(false);
                segments[i] = image;
            }
            for (int i = 0; i < MaxDots; i++)
            {
                var image = UiKit.Box(area, 0, 0, 10, 10, Color.white);
                image.name = "Knoten";
                image.raycastTarget = false;
                image.rectTransform.pivot = new Vector2(.5f, .5f);
                UiKit.Round(image, 5);
                image.gameObject.SetActive(false);
                dots[i] = image;
            }
            for (int i = 0; i < MaxMarks; i++)
            {
                var image = UiKit.Box(area, 0, 0, 22, 22, UiKit.Ink);
                image.name = "Zustand";
                image.rectTransform.pivot = new Vector2(.5f, .5f);
                UiKit.Round(image, 11);
                marks[i] = UiKit.Picture(image.rectTransform, "Zustandssymbol", IconKit.Get(Icon.StateCross, UiKit.Pink), 3, 3, 16, 16);
                image.gameObject.SetActive(false);
            }
            area.gameObject.SetActive(false);
        }

        public void Show(bool on) => area.gameObject.SetActive(on);

        /// <summary>Draws network <paramref name="network"/> (index into <see cref="LogisticsStats.Networks"/>).</summary>
        public void Draw(EarthMining mining, LogisticsStats stats, int network, MaterialId filter)
        {
            usedSegments = usedDots = usedMarks = 0;
            var beams = mining.Beams;
            if (beams && network >= 0 && mining.Planet)
            {
                var planet = mining.Planet.transform;
                // Middle and tangent basis: up from the planet centre, north towards the planet's pole.
                Vector3 middle = Vector3.zero;
                int count = 0;
                for (int i = 0; i < stats.Count; i++)
                {
                    if (stats.NetworkOf(i) != network) continue;
                    var line = beams.FindLine(stats.Facts(i).Id);
                    if (line == null || line.NodeCount == 0) continue;
                    middle += line.NodeLocal(0) + line.NodeLocal(line.NodeCount - 1);
                    count += 2;
                }
                if (count > 0)
                {
                    Vector3 up = (middle / count).normalized;
                    Vector3 pole = Mathf.Abs(Vector3.Dot(up, Vector3.up)) < .95f ? Vector3.up : Vector3.forward;
                    Vector3 north = Vector3.ProjectOnPlane(pole, up).normalized, east = Vector3.Cross(north, up);
                    Vector3 centre = middle / count;
                    // Bounds first, then draw.
                    Vector2 low = new Vector2(float.MaxValue, float.MaxValue), high = -low;
                    for (int i = 0; i < stats.Count; i++)
                    {
                        if (stats.NetworkOf(i) != network) continue;
                        var line = beams.FindLine(stats.Facts(i).Id);
                        if (line == null) continue;
                        int n = Points(beams, planet, line, centre, east, north);
                        for (int k = 0; k < n; k++) { low = Vector2.Min(low, points[k]); high = Vector2.Max(high, points[k]); }
                    }
                    Vector2 span = Vector2.Max(high - low, new Vector2(20, 20));
                    float scale = Mathf.Min((width - 40) / span.x, (height - 40) / span.y);
                    // Anchored from the top left: x right, y up (north up).
                    Vector2 offset = new Vector2(width, -height) * .5f - (low + high) * .5f * scale;
                    for (int i = 0; i < stats.Count; i++)
                    {
                        if (stats.NetworkOf(i) != network) continue;
                        var line = beams.FindLine(stats.Facts(i).Id);
                        if (line == null) continue;
                        var state = stats.State(i);
                        Color colour = LogisticsScreen.Tone(state);
                        bool dimmed = filter != MaterialId.None && !mining.ChainCarries(line, filter);
                        if (dimmed) colour = Color.Lerp(colour, UiKit.Slate, .75f);
                        float thick = 3 + 1.5f * SlowestTier(line);
                        int n = Points(beams, planet, line, centre, east, north);
                        for (int k = 0; k < n; k++) points[k] = offset + points[k] * scale;
                        for (int k = 0; k + 1 < n; k++) Segment(points[k], points[k + 1], thick, colour);
                        if (!line.Branch) Dot(points[0], 12, colour);
                        Dot(points[n - 1], line.Into != null ? 14 : 10, line.Into != null ? (Color)UiKit.Paper : colour);
                        if (LogisticsStats.IsProblem(state) && !dimmed) Mark((points[(n - 1) / 2] + points[n / 2]) * .5f, state);
                    }
                }
            }
            for (int i = usedSegments; i < MaxSegments; i++) if (segments[i].gameObject.activeSelf) segments[i].gameObject.SetActive(false);
            for (int i = usedDots; i < MaxDots; i++) if (dots[i].gameObject.activeSelf) dots[i].gameObject.SetActive(false);
            for (int i = usedMarks; i < MaxMarks; i++)
            {
                var plate = marks[i].transform.parent.gameObject;
                if (plate.activeSelf) plate.SetActive(false);
            }
        }

        /// <summary>Planet-local nodes of a chain (every n-th) and its target, projected onto the tangent plane in metres.</summary>
        private int Points(BeamNetwork beams, Transform planet, BeamLine line, Vector3 centre, Vector3 east, Vector3 north)
        {
            int nodes = line.NodeCount, used = 0;
            if (nodes == 0) return 0;
            int step = Mathf.Max(1, Mathf.CeilToInt(nodes / (float)PointsPerChain));
            for (int k = 0; k < nodes; k += step) points[used++] = Flat(line.NodeLocal(k), centre, east, north);
            if ((nodes - 1) % step != 0) points[used++] = Flat(line.NodeLocal(nodes - 1), centre, east, north);
            if (line.Port > 0 && line.Into == null)
                points[used++] = Flat(planet.InverseTransformPoint(beams.PortPoint(line.Port)), centre, east, north);
            return used;
        }

        private static Vector2 Flat(Vector3 local, Vector3 centre, Vector3 east, Vector3 north) =>
            new Vector2(Vector3.Dot(local - centre, east), Vector3.Dot(local - centre, north));

        private static int SlowestTier(BeamLine line)
        {
            int tier = BeamTiers.Highest;
            for (int i = 0; i < line.NodeCount; i++) tier = Mathf.Min(tier, line.Tier(i));
            return tier;
        }

        private void Segment(Vector2 a, Vector2 b, float thick, Color colour)
        {
            if (usedSegments >= MaxSegments) return;
            Vector2 d = b - a;
            if (d.sqrMagnitude < .25f) return;
            var image = segments[usedSegments++];
            if (!image.gameObject.activeSelf) image.gameObject.SetActive(true);
            var rect = image.rectTransform;
            rect.anchoredPosition = a;
            rect.sizeDelta = new Vector2(d.magnitude, thick);
            rect.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            image.color = colour;
        }

        private void Mark(Vector2 at, LineState state)
        {
            if (usedMarks >= MaxMarks) return;
            var symbol = marks[usedMarks++];
            var plate = (RectTransform)symbol.transform.parent;
            if (!plate.gameObject.activeSelf) plate.gameObject.SetActive(true);
            plate.anchoredPosition = at;
            symbol.sprite = LogisticsScreen.Symbol(state);
        }

        private void Dot(Vector2 at, float size, Color colour)
        {
            if (usedDots >= MaxDots) return;
            var image = dots[usedDots++];
            if (!image.gameObject.activeSelf) image.gameObject.SetActive(true);
            image.rectTransform.anchoredPosition = at;
            image.rectTransform.sizeDelta = new Vector2(size, size);
            image.color = colour;
        }
    }
}
