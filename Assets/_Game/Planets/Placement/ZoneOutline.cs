using PlanetHarvest.Machines;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetHarvest.Planets.Placement
{
    /// <summary>
    /// Geometry of a zone column as thin bars (pure, planet-local metres): the four vertical edges from the ground down to the
    /// floor with depth ticks, and the curved border of the floor. Where the column crosses a depth band, the wider zone
    /// below continues. Floors deeper than <see cref="FullDepth"/> are not drawn: the edges fade out on the way down. All
    /// buffers have a fixed size, so building allocates nothing.
    /// </summary>
    public sealed class ZoneOutlineShape
    {
        /// <summary>Deepest floor (m below the ground) that is drawn completely; deeper columns fade out.</summary>
        public const float FullDepth = 72;
        /// <summary>Depths (m) between which the edges of a deeper column fade to nothing.</summary>
        public const float FadeStart = 14, FadeEnd = 44;

        private const float FineTicks = 2, CoarseTicks = 4, FineDepth = 12, TickGap = .5f;
        private const int LongTick = 4;
        // Zone parts (bands) of a column, bars of its edges (two per edge and part for the fade), ticks per edge, arcs.
        private const int MaxParts = 3, MaxEdgeBars = MaxParts * 4 * 2, MaxTicks = (int)(FullDepth / CoarseTicks);
        private const int MaxBars = MaxEdgeBars + MaxTicks * 4 * 2, MaxArcs = (MaxParts - 1) * 8 + 4;
        private const int ArcSegments = 8;

        public const int MaxVertices = MaxBars * 8 + MaxArcs * (ArcSegments + 1) * 4;
        public const int MaxIndices = MaxBars * 36 + MaxArcs * (ArcSegments * 24 + 12);

        private ZoneGrid grid;
        private float top, half;
        private bool fades;

        public Vector3[] Vertices { get; } = new Vector3[MaxVertices];
        /// <summary>White; the alpha carries the fade.</summary>
        public Color32[] Colors { get; } = new Color32[MaxVertices];
        public ushort[] Indices { get; } = new ushort[MaxIndices];
        public int VertexCount { get; private set; }
        public int IndexCount { get; private set; }

        /// <summary>
        /// Builds the column of a zone from <paramref name="topRadius"/> down to <paramref name="floorRadius"/> (values below
        /// the core shell, e.g. 0, mean the core shell). Returns false with empty buffers without a zone.
        /// </summary>
        public bool Build(ZoneGrid zones, in RobotZone zone, float topRadius, float floorRadius)
        {
            VertexCount = IndexCount = 0;
            if (zones == null || !zones.IsValid(in zone) || !(topRadius > 0) || float.IsInfinity(topRadius)) return false;
            grid = zones;
            float floor = floorRadius > grid.CoreRadius ? floorRadius : grid.CoreRadius;
            top = Mathf.Max(topRadius, floor);
            float depth = top - floor;
            fades = depth > FullDepth;
            float end = fades ? top - FadeEnd : floor;
            float width = grid.Width(in zone, top);
            // Large zones are seen from farther away: thicker bars, longer ticks.
            half = Mathf.Clamp(.05f + width * .003f, .07f, .24f) * .5f;
            float tickLength = Mathf.Clamp(width * .06f, .4f, 2);
            float spacing = depth <= FineDepth ? FineTicks : CoarseTicks;

            var part = zone;
            float high = top;
            int tick = 1;
            for (int i = 0; i < MaxParts; i++)
            {
                float low = part.Band > 0 ? Mathf.Max(end, grid.Bottom(part.Band)) : end;
                if (low < high)
                {
                    int first = tick;
                    while (top - tick * spacing > low + TickGap) tick++;
                    for (int corner = 0; corner < 4; corner++) Edge(in part, corner & 1, corner >> 1, high, low, first, tick, spacing, tickLength);
                }
                if (low <= end)
                {
                    if (!fades) for (int side = 0; side < 4; side++) Border(in part, side, end);
                    break;
                }
                var below = grid.Below(in part);
                if (low < high)
                {
                    // The step to the wider zone: its whole border and the inner borders of the narrow one.
                    for (int side = 0; side < 4; side++)
                    {
                        Border(in below, side, low);
                        if (!OnBorder(in part, in below, side)) Border(in part, side, low);
                    }
                    high = low;
                }
                part = below;
            }
            return true;
        }

        private byte Alpha(float radius) =>
            (byte)Mathf.RoundToInt(255 * (fades ? Mathf.Clamp01((FadeEnd - (top - radius)) / (FadeEnd - FadeStart)) : 1));

        /// <summary>One vertical edge of a zone between two radii with the ticks <paramref name="tick"/> … <paramref name="endTick"/> − 1.</summary>
        private void Edge(in RobotZone zone, int u, int v, float high, float low, int tick, int endTick, float spacing, float tickLength)
        {
            Vector3 up = grid.Direction(in zone, u, v);
            // Along the two borders that meet here, towards the neighbouring corners.
            Vector3 alongU = Vector3.ProjectOnPlane(grid.Direction(in zone, 1 - u, v), up).normalized;
            Vector3 alongV = Vector3.ProjectOnPlane(grid.Direction(in zone, u, 1 - v), up).normalized;
            float bend = top - FadeStart;
            if (fades && bend < high && bend > low)
            {
                Bar(up * high, up * bend, alongU, Alpha(high), Alpha(bend));
                Bar(up * bend, up * low, alongU, Alpha(bend), Alpha(low));
            }
            else Bar(up * high, up * low, alongU, Alpha(high), Alpha(low));
            for (; tick < endTick; tick++)
            {
                float radius = top - tick * spacing;
                if (radius >= high) continue;
                byte alpha = Alpha(radius);
                float length = tick % LongTick == 0 ? tickLength * 2 : tickLength;
                Vector3 at = up * radius;
                Bar(at + alongU * half, at + alongU * length, up, alpha, alpha);
                Bar(at + alongV * half, at + alongV * length, up, alpha, alpha);
            }
        }

        /// <summary>One side of a zone's border at a radius as an arc: 0 v = 0, 1 u = 1, 2 v = 1, 3 u = 0.</summary>
        private void Border(in RobotZone zone, int side, float radius)
        {
            byte alpha = Alpha(radius);
            if (alpha == 0) return;
            // The side is part of a great circle: its plane's normal is the same for every section.
            Vector3 normal = Vector3.Cross(OnSide(in zone, side, 0), OnSide(in zone, side, 1)).normalized;
            int first = VertexCount;
            for (int i = 0; i <= ArcSegments; i++)
            {
                Vector3 up = OnSide(in zone, side, i / (float)ArcSegments);
                Section(up * radius, normal * half, up * half, alpha);
                if (i > 0) Connect(VertexCount - 8);
            }
            Caps(first, VertexCount - 4);
        }

        private Vector3 OnSide(in RobotZone zone, int side, float share) => side switch
        {
            0 => grid.Direction(in zone, share, 0),
            1 => grid.Direction(in zone, 1, share),
            2 => grid.Direction(in zone, 1 - share, 1),
            _ => grid.Direction(in zone, 0, 1 - share)
        };

        /// <summary>Whether a side of a zone lies on the same side of the zone below (whose fields are twice as wide).</summary>
        private static bool OnBorder(in RobotZone zone, in RobotZone below, int side) => side switch
        {
            0 => zone.V * zone.Side == below.V * below.Side * 2,
            1 => (zone.U + 1) * zone.Side == (below.U + 1) * below.Side * 2,
            2 => (zone.V + 1) * zone.Side == (below.V + 1) * below.Side * 2,
            _ => zone.U * zone.Side == below.U * below.Side * 2
        };

        // ------------------------------------------------------------------ bars

        /// <summary>Straight square bar; <paramref name="side"/> is a unit vector across it.</summary>
        private void Bar(Vector3 from, Vector3 to, Vector3 side, byte alphaFrom, byte alphaTo)
        {
            Vector3 y = Vector3.Cross((to - from).normalized, side) * half;
            int first = VertexCount;
            Section(from, side * half, y, alphaFrom);
            Section(to, side * half, y, alphaTo);
            Connect(first);
            Caps(first, first + 4);
        }

        /// <summary>Four corners of a cross-section; cross(x, y) points along the bar, so the faces look outwards.</summary>
        private void Section(Vector3 centre, Vector3 x, Vector3 y, byte alpha)
        {
            Vertex(centre - x - y, alpha);
            Vertex(centre + x - y, alpha);
            Vertex(centre + x + y, alpha);
            Vertex(centre - x + y, alpha);
        }

        private void Vertex(Vector3 position, byte alpha)
        {
            Vertices[VertexCount] = position;
            Colors[VertexCount++] = new Color32(255, 255, 255, alpha);
        }

        /// <summary>Side faces between the section that starts at a vertex and the one after it.</summary>
        private void Connect(int section)
        {
            for (int i = 0; i < 4; i++)
            {
                int next = (i + 1) & 3;
                Triangle(section + i, section + next, section + 4 + next);
                Triangle(section + i, section + 4 + next, section + 4 + i);
            }
        }

        private void Caps(int first, int last)
        {
            Triangle(first, first + 2, first + 1);
            Triangle(first, first + 3, first + 2);
            Triangle(last, last + 1, last + 2);
            Triangle(last, last + 2, last + 3);
        }

        private void Triangle(int a, int b, int c)
        {
            Indices[IndexCount++] = (ushort)a;
            Indices[IndexCount++] = (ushort)b;
            Indices[IndexCount++] = (ushort)c;
        }
    }

    /// <summary>
    /// Outline of a robot zone down to the chosen depth, part of the build preview (<see cref="PlacementGhost.Zone"/>): strong
    /// where it is in sight, weak where the ground hides it. One dynamic mesh in planet space, rebuilt only when the zone or
    /// one of its depths changes; the colour is a material value. Not a child of the ghost, which turns with the model.
    /// </summary>
    public sealed class ZoneOutline : MonoBehaviour
    {
        private const float VisibleAlpha = .9f, HiddenAlpha = .4f;
        /// <summary>Smaller changes of the ground's radius (m) while aiming do not rebuild the mesh.</summary>
        private const float TopTolerance = .05f;
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private readonly ZoneOutlineShape shape = new ZoneOutlineShape();
        private Mesh mesh;
        private MeshRenderer view;
        private Material visible, hidden;
        private ZoneGrid shownGrid;
        private RobotZone shownZone;
        private float shownTop, shownFloor;
        private bool built;
        private Color shownColor;

        public static ZoneOutline Create(Transform parent)
        {
            var outline = new GameObject("Arbeitsbereich", typeof(MeshFilter), typeof(MeshRenderer)).AddComponent<ZoneOutline>();
            outline.transform.SetParent(parent, false);
            outline.mesh = new Mesh { name = "Arbeitsbereich (Laufzeit)" };
            outline.mesh.MarkDynamic();
            outline.GetComponent<MeshFilter>().sharedMesh = outline.mesh;
            // Unity's built-in line shader (also in player builds): vertex colour × colour with a free depth test.
            var shader = Shader.Find("Hidden/Internal-Colored");
            if (!shader) shader = Shader.Find("Sprites/Default");
            outline.hidden = Finish(shader, "Arbeitsbereich verdeckt (Laufzeit)", CompareFunction.Greater, 3011);
            outline.visible = Finish(shader, "Arbeitsbereich (Laufzeit)", CompareFunction.LessEqual, 3012);
            outline.view = outline.GetComponent<MeshRenderer>();
            // Two materials on one submesh: Unity draws the mesh once with each.
            outline.view.sharedMaterials = new[] { outline.hidden, outline.visible };
            outline.view.shadowCastingMode = ShadowCastingMode.Off;
            outline.view.receiveShadows = false;
            outline.view.lightProbeUsage = LightProbeUsage.Off;
            outline.view.reflectionProbeUsage = ReflectionProbeUsage.Off;
            outline.view.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            outline.view.enabled = false;
            return outline;
        }

        private static Material Finish(Shader shader, string label, CompareFunction depthTest, int queue)
        {
            var finish = new Material(shader) { name = label, renderQueue = queue };
            finish.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            finish.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            finish.SetInt("_Cull", (int)CullMode.Back);
            finish.SetInt("_ZWrite", 0);
            finish.SetInt("_ZTest", (int)depthTest);
            return finish;
        }

        /// <summary>Shows the column of a zone between two planet-local radii (m); hides the outline without a valid zone.</summary>
        public void Show(ZoneGrid grid, in RobotZone zone, Transform planet, float topRadius, float floorRadius, Color color)
        {
            if (!built || !ReferenceEquals(grid, shownGrid) || zone != shownZone || floorRadius != shownFloor ||
                !(Mathf.Abs(topRadius - shownTop) <= TopTolerance)) Rebuild(grid, in zone, topRadius, floorRadius);
            view.enabled = shape.IndexCount > 0;
            if (!view.enabled) return;
            transform.SetPositionAndRotation(planet.position, planet.rotation);
            transform.localScale = planet.lossyScale;
            if (color == shownColor) return;
            shownColor = color;
            visible.SetColor(ColorId, new Color(color.r, color.g, color.b, VisibleAlpha));
            hidden.SetColor(ColorId, new Color(color.r, color.g, color.b, HiddenAlpha));
        }

        public void Hide() => view.enabled = false;

        private void Rebuild(ZoneGrid grid, in RobotZone zone, float topRadius, float floorRadius)
        {
            shape.Build(grid, in zone, topRadius, floorRadius);
            mesh.Clear();
            mesh.SetVertices(shape.Vertices, 0, shape.VertexCount);
            mesh.SetColors(shape.Colors, 0, shape.VertexCount);
            mesh.SetIndices(shape.Indices, 0, shape.IndexCount, MeshTopology.Triangles, 0);
            built = true;
            shownGrid = grid;
            shownZone = zone;
            shownTop = topRadius;
            shownFloor = floorRadius;
        }

        private void OnDestroy()
        {
            if (mesh) Destroy(mesh);
            if (visible) Destroy(visible);
            if (hidden) Destroy(hidden);
        }
    }
}
