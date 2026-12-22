using System.Collections.Generic;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Every beam line on the world map as one mesh: a ribbon per span in the colour of the line's state, wider with the
    /// share of its possible rate, dashes that run with the flow, a dot per mast. The ribbons keep their width in pixels in
    /// the shader (Resources/GlobeLines), so zooming rebuilds nothing; the mesh is made anew only when the statistic, the
    /// network's layout or the material filter changed.
    /// </summary>
    public sealed class WorldMapLines : MonoBehaviour
    {
        /// <summary>Half width of a ribbon (layout pixels) without flow and at full rate.</summary>
        private const float Thin = 1.1f, Thick = 2.3f, MastDot = 2.6f, JunctionDot = 3.6f;
        /// <summary>Layout pixels per dash, and dashes per second at the full rate.</summary>
        private const float DashPixels = 13, FullFlow = 2.4f;
        private const float ShortestSpan = .3f;

        private struct Span
        {
            public Vector3 A, B;
            public int Line;
        }

        private static readonly int ClockId = Shader.PropertyToID("_Clock"), PeriodId = Shader.PropertyToID("_Period"),
            PixelScaleId = Shader.PropertyToID("_PixelScale"), MarkedId = Shader.PropertyToID("_Marked");

        private readonly List<Span> spans = new List<Span>(256);
        private readonly List<int> lineIds = new List<int>(64);
        private readonly List<Vector3> vertices = new List<Vector3>(1024), directions = new List<Vector3>(1024);
        private readonly List<Color32> colours = new List<Color32>(1024);
        private readonly List<Vector4> shapes = new List<Vector4>(1024);
        private readonly List<Vector2> numbers = new List<Vector2>(1024);
        private readonly List<int> indices = new List<int>(1536);
        private Mesh mesh;
        private Material material;
        private EarthMining mining;
        private int shownStatus = int.MinValue, shownLayout = int.MinValue, shownFilter = int.MinValue, marked = -1;
        private float clock;

        /// <summary>Spans drawn now, lines among them, and how often the mesh was built (tests).</summary>
        public int Segments => spans.Count;
        public int Lines => lineIds.Count;
        public int Builds { get; private set; }

        public static WorldMapLines Create(EarthMining owner, Transform stage)
        {
            var lines = new GameObject("Strahlnetz", typeof(MeshFilter), typeof(MeshRenderer)).AddComponent<WorldMapLines>();
            lines.transform.SetParent(stage, false);
            lines.mining = owner;
            lines.mesh = new Mesh { name = "Strahlnetz der Weltkarte", indexFormat = IndexFormat.UInt32 };
            lines.mesh.MarkDynamic();
            lines.material = new Material(Resources.Load<Shader>("GlobeLines")) { name = "Strahlnetz (Laufzeit)" };
            lines.GetComponent<MeshFilter>().sharedMesh = lines.mesh;
            var renderer = lines.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = lines.material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return lines;
        }

        /// <summary>One frame: rebuilds the mesh when its inputs changed and moves the dashes.</summary>
        public void Step(WorldMapView view, MaterialId filter, float deltaTime)
        {
            var stats = mining.LogisticsStatus;
            int layout = mining.Beams ? mining.Beams.LayoutRevision : -1;
            if (stats.Revision != shownStatus || layout != shownLayout || (int)filter != shownFilter)
            {
                shownStatus = stats.Revision;
                shownLayout = layout;
                shownFilter = (int)filter;
                Rebuild(stats, filter);
            }
            if (!UiMotion.Reduced) clock = (clock + deltaTime) % 3600;
            material.SetFloat(ClockId, clock);
            material.SetFloat(PeriodId, Mathf.Clamp(view.MetresPerPixel * DashPixels, 1.5f, 14));
            material.SetFloat(PixelScaleId, view.PixelScale);
        }

        /// <summary>The line under the pointer is drawn wider and lighter; 0 = none.</summary>
        public void Mark(int lineId)
        {
            int number = lineId > 0 ? lineIds.IndexOf(lineId) : -1;
            if (number == marked) return;
            marked = number;
            material.SetFloat(MarkedId, marked);
        }

        /// <summary>Middle of a line (planet-local), for a camera that turns to it.</summary>
        public bool TryMiddle(int lineId, out Vector3 local)
        {
            local = default;
            int number = lineIds.IndexOf(lineId), first = -1, count = 0;
            if (number < 0) return false;
            for (int i = 0; i < spans.Count; i++)
            {
                if (spans[i].Line != number) continue;
                if (first < 0) first = i;
                count++;
            }
            if (count == 0) return false;
            var span = spans[first + count / 2];
            local = (span.A + span.B) * .5f;
            return true;
        }

        /// <summary>Id of the line within <paramref name="reach"/> layout pixels of a place on the map, 0 = none.</summary>
        public int Pick(WorldMapView view, Vector2 at, float reach)
        {
            float best = reach * reach;
            int found = 0;
            for (int i = 0; i < spans.Count; i++)
            {
                var span = spans[i];
                if (!view.Project(span.A, out var a) || !view.Project(span.B, out var b)) continue;
                Vector2 way = b - a;
                float t = way.sqrMagnitude > 1e-4f ? Mathf.Clamp01(Vector2.Dot(at - a, way) / way.sqrMagnitude) : 0;
                float away = (a + way * t - at).sqrMagnitude;
                if (away >= best) continue;
                best = away;
                found = lineIds[span.Line];
            }
            return found;
        }

        // ------------------------------------------------------------------ mesh

        private void Rebuild(LogisticsStats stats, MaterialId filter)
        {
            Builds++;
            int markedId = marked >= 0 && marked < lineIds.Count ? lineIds[marked] : 0;
            spans.Clear();
            lineIds.Clear();
            vertices.Clear();
            directions.Clear();
            colours.Clear();
            shapes.Clear();
            numbers.Clear();
            indices.Clear();
            var beams = mining.Beams;
            if (beams && mining.Planet)
            {
                var planet = mining.Planet.transform;
                var lines = beams.Lines;
                for (int l = 0; l < lines.Count; l++) AddLine(beams, planet, stats, lines[l], filter);
            }
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetNormals(directions);
            mesh.SetColors(colours);
            mesh.SetUVs(0, shapes);
            mesh.SetUVs(1, numbers);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateBounds();
            marked = -2;
            Mark(markedId);
        }

        private void AddLine(BeamNetwork beams, Transform planet, LogisticsStats stats, BeamLine line, MaterialId filter)
        {
            if (line.NodeCount == 0) return;
            int number = lineIds.Count, index = stats.IndexOf(line.Id);
            lineIds.Add(line.Id);
            var state = index >= 0 ? stats.State(index) : LineState.Off;
            float rate = 0, share = 0;
            if (index >= 0)
            {
                ref readonly var facts = ref stats.Facts(index);
                rate = facts.Rate;
                share = facts.Capacity > 0 ? Mathf.Clamp01(facts.Rate / facts.Capacity) : 0;
            }
            Color32 colour = LogisticsScreen.Tone(state);
            // The material path: everything that does not carry the chosen material steps back.
            if (filter != MaterialId.None && !mining.ChainCarries(line, filter)) colour.a = 60;
            float half = Mathf.Lerp(Thin, Thick, share), flow = rate > .05f ? Mathf.Lerp(.5f, FullFlow, share) : 0, along = 0;
            Vector3 first = planet.InverseTransformPoint(beams.Orb(line, 0));

            // From every source to the first node.
            var feeders = line.FeederList;
            for (int f = 0; f < feeders.Count; f++)
            {
                var source = beams.FindSource(feeders[f]);
                if (source == null || source.OutletPosition == Vector3.zero) continue;
                AddSpan(planet.InverseTransformPoint(source.OutletPosition), first, 0, colour, half, flow, number);
            }
            Vector3 last = first;
            for (int n = 0; n < line.NodeCount; n++)
            {
                Vector3 here = n == 0 ? first : planet.InverseTransformPoint(beams.Orb(line, n));
                if (n > 0) along = AddSpan(last, here, along, colour, half, flow, number);
                AddDot(here, line.JunctionAt(n) != null ? JunctionDot : MastDot, colour, number);
                last = here;
            }
            if (line.HasTarget && line.Into == null)
                AddSpan(last, planet.InverseTransformPoint(beams.TargetPoint(line)), along, colour, half, flow, number);
        }

        private float AddSpan(Vector3 a, Vector3 b, float along, Color32 colour, float half, float flow, int number)
        {
            Vector3 way = b - a;
            float length = way.magnitude;
            if (length < ShortestSpan) return along;
            spans.Add(new Span { A = a, B = b, Line = number });
            way /= length;
            int v = vertices.Count;
            AddVertex(a, way, colour, new Vector4(along, -1, half, flow), new Vector2(number, 0));
            AddVertex(a, way, colour, new Vector4(along, 1, half, flow), new Vector2(number, 0));
            AddVertex(b, way, colour, new Vector4(along + length, -1, half, flow), new Vector2(number, 0));
            AddVertex(b, way, colour, new Vector4(along + length, 1, half, flow), new Vector2(number, 0));
            AddQuad(v);
            return along + length;
        }

        private void AddDot(Vector3 at, float half, Color32 colour, int number)
        {
            int v = vertices.Count;
            for (int k = 0; k < 4; k++)
                AddVertex(at, Vector3.zero, colour, new Vector4((k & 1) * 2 - 1, (k >> 1) * 2 - 1, half, 0), new Vector2(number, 0));
            AddQuad(v);
        }

        private void AddVertex(Vector3 at, Vector3 direction, Color32 colour, Vector4 shape, Vector2 number)
        {
            vertices.Add(at);
            directions.Add(direction);
            colours.Add(colour);
            shapes.Add(shape);
            numbers.Add(number);
        }

        private void AddQuad(int v)
        {
            indices.Add(v);
            indices.Add(v + 1);
            indices.Add(v + 3);
            indices.Add(v);
            indices.Add(v + 3);
            indices.Add(v + 2);
        }

        private void OnDestroy()
        {
            if (mesh) Destroy(mesh);
            if (material) Destroy(material);
        }
    }
}
