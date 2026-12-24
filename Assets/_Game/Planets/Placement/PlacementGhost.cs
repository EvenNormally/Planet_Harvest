using PlanetHarvest.Art;
using PlanetHarvest.Machines;
using UnityEngine;

namespace PlanetHarvest.Planets.Placement
{
    /// <summary>
    /// Build preview: a see-through copy of the model (green = valid, red = invalid; the model stays visible for a
    /// rejected site too), the foundation it would get, and optional guide lines (beam range or robot unload circle,
    /// link to the previous node, outline of a robot zone). Lines use preallocated buffers, so following the cursor
    /// allocates nothing per frame.
    /// </summary>
    public sealed class PlacementGhost : MonoBehaviour
    {
        public static readonly Color ValidColor = new Color(.3f, 1f, .55f, .38f), InvalidColor = new Color(1f, .32f, .3f, .42f);
        private const int CircleSegments = 48;
        private Material material;
        private Transform model, foundation;
        private LineRenderer circle, link, footprint, raster;
        private ZoneOutline outline;
        /// <summary>Most modules per side of the raster of <see cref="Frame"/>.</summary>
        private const int RasterCells = 4;
        private readonly Vector3[] rasterPoints = new Vector3[4 * (RasterCells + 1)];
        private readonly Vector3[] circlePoints = new Vector3[CircleSegments];
        private GameModel? shown;
        private int shownTemplate = int.MinValue;
        private Color lastColor;

        public static PlacementGhost Create(Transform parent)
        {
            var ghost = new GameObject("Bauvorschau").AddComponent<PlacementGhost>();
            ghost.transform.SetParent(parent, false);
            var shader = Resources.Load<Shader>("PlacementGhost");
            ghost.material = new Material(shader ? shader : Shader.Find("Sprites/Default")) { name = "Bauvorschau (Laufzeit)" };
            ghost.circle = ghost.Line("Reichweite", true);
            ghost.link = ghost.Line("Strahlverbindung", false);
            ghost.gameObject.SetActive(false);
            return ghost;
        }

        private LineRenderer Line(string label, bool loop)
        {
            var line = new GameObject(label).AddComponent<LineRenderer>();
            line.transform.SetParent(transform, false);
            line.sharedMaterial = material;
            line.loop = loop;
            line.useWorldSpace = true;
            line.widthMultiplier = .08f;
            line.numCapVertices = 2;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.enabled = false;
            return line;
        }

        /// <summary>Shows a model (once per kind); every renderer gets the ghost material.</summary>
        public void Show(GameModel kind, ModelLibrary models)
        {
            gameObject.SetActive(true);
            if (shown == kind && model) return;
            Clear();
            shown = kind;
            model = models ? models.Spawn(kind, transform, material) : null;
            foundation = models ? models.Spawn(GameModel.FoundationBlock, transform, material) : null;
            Prepare(model);
            Prepare(foundation);
        }

        /// <summary>
        /// Shows a model built by <paramref name="build"/> (parent, ghost material → root), once per
        /// <paramref name="key"/>: grid buildings use the registry's ghost template (origin at the footprint centre).
        /// Colliders of the template are removed so the build ray never hits the ghost.
        /// </summary>
        public void ShowTemplate(int key, System.Func<Transform, Material, Transform> build, ModelLibrary models)
        {
            gameObject.SetActive(true);
            if (shown == null && shownTemplate == key && model) return;
            Clear();
            shownTemplate = key;
            model = build != null ? build(transform, material) : null;
            foundation = models ? models.Spawn(GameModel.FoundationBlock, transform, material) : null;
            if (model)
                foreach (var collider in model.GetComponentsInChildren<Collider>(true)) Destroy(collider);
            Prepare(model);
            Prepare(foundation);
        }

        private void Clear()
        {
            if (model) Destroy(model.gameObject);
            if (foundation) Destroy(foundation.gameObject);
            model = foundation = null;
            shown = null;
            shownTemplate = int.MinValue;
        }

        private void Prepare(Transform t)
        {
            if (!t) return;
            foreach (var renderer in t.GetComponentsInChildren<Renderer>(true))
            {
                var slots = renderer.sharedMaterials;
                for (int i = 0; i < slots.Length; i++) slots[i] = material;
                renderer.sharedMaterials = slots;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            foreach (var animator in t.GetComponentsInChildren<Animator>(true)) animator.enabled = false;
            // The aim looks through every ghost.
            foreach (var collider in t.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
        }

        public void Hide()
        {
            gameObject.SetActive(false);
            circle.enabled = false;
            HideLink();
            HideArea();
            HideFrame();
        }

        /// <summary>
        /// Outline of a footprint and the lines of the raster around it, both at the height of the part (construction
        /// parts, #481): the four <paramref name="corners"/> of the footprint in order, and a raster of
        /// <paramref name="cells"/> × <paramref name="cells"/> fields starting at <paramref name="origin"/> with the two
        /// step vectors. World points; they also show over decks and in the air, where the grid on the terrain does not.
        /// </summary>
        public void Frame(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 origin, Vector3 stepX, Vector3 stepY, int cells)
        {
            if (!footprint)
            {
                footprint = Line("Grundfläche", true);
                raster = Line("Modulraster", false);
                raster.widthMultiplier = .03f;
                raster.numCapVertices = 0;
            }
            footprint.enabled = true;
            footprint.positionCount = 4;
            footprint.SetPosition(0, a);
            footprint.SetPosition(1, b);
            footprint.SetPosition(2, c);
            footprint.SetPosition(3, d);
            // One stroke: every line along y back and forth, then every line along x; the turns run on the border lines.
            cells = Mathf.Clamp(cells, 1, RasterCells);
            int count = 0;
            for (int i = 0; i <= cells; i++)
            {
                Vector3 foot = origin + stepX * i;
                bool up = (i & 1) == 0;
                rasterPoints[count++] = up ? foot : foot + stepY * cells;
                rasterPoints[count++] = up ? foot + stepY * cells : foot;
            }
            // The last point lies on a corner; the rows start from the corner on the same border.
            bool top = (cells & 1) == 0;
            for (int j = 0; j <= cells; j++)
            {
                int row = top ? cells - j : j;
                Vector3 left = origin + stepY * row;
                bool back = (j & 1) == 0;
                rasterPoints[count++] = back ? left + stepX * cells : left;
                rasterPoints[count++] = back ? left : left + stepX * cells;
            }
            raster.enabled = true;
            raster.positionCount = count;
            raster.SetPositions(rasterPoints);
        }

        /// <summary>Hides footprint outline and raster of <see cref="Frame"/>.</summary>
        public void HideFrame()
        {
            if (footprint) footprint.enabled = false;
            if (raster) raster.enabled = false;
        }

        /// <summary>
        /// True when a result carries a usable pose (finite position, unit rotation). Rejections before the ground probe
        /// (wall, ceiling, reach, no ground) have none; the caller then poses the ghost at the aimed point itself.
        /// </summary>
        public static bool HasPose(in PlacementResult result)
        {
            Quaternion r = result.Pose.rotation;
            float norm = r.x * r.x + r.y * r.y + r.z * r.z + r.w * r.w;
            Vector3 p = result.Pose.position;
            return norm > .5f && norm < 1.5f && !float.IsNaN(p.x) && !float.IsNaN(p.y) && !float.IsNaN(p.z) &&
                !float.IsInfinity(p.x) && !float.IsInfinity(p.y) && !float.IsInfinity(p.z);
        }

        /// <summary>
        /// Moves the ghost to the evaluated pose and tints it. The model stays visible for rejected sites too (red), so the
        /// player always sees what and where; the foundation only shows where the probe found ground.
        /// </summary>
        public void Pose(in PlacementResult result, PlacementFootprint footprint, bool inAir = false)
        {
            bool grounded = result.Contacts > 0;
            if (model && !model.gameObject.activeSelf) model.gameObject.SetActive(true);
            transform.SetPositionAndRotation(result.Pose.position, result.Pose.rotation);
            Color color = result.Valid ? ValidColor : InvalidColor;
            if (color != lastColor)
            {
                material.SetColor("_Color", color);
                lastColor = color;
            }
            if (!foundation) return;
            bool needed = grounded && result.FoundationDepth > 0 && footprint.Foundation;
            foundation.gameObject.SetActive(needed);
            if (!needed) return;
            Vector2 size = footprint.Shape == FootprintShape.Circle ? Vector2.one * footprint.Radius * 1.44f : footprint.Size;
            foundation.localPosition = new Vector3(0, -.02f, 0);
            foundation.localRotation = Quaternion.identity;
            foundation.localScale = new Vector3(size.x, result.FoundationDepth, size.y);
        }

        /// <summary>Circle of <paramref name="radius"/> around a world point, hugging a sphere around the planet centre.</summary>
        public void Circle(Vector3 centre, float radius, Vector3 planetCentre, float lift = .4f)
        {
            circle.enabled = true;
            Vector3 up = (centre - planetCentre).normalized;
            Vector3 tangent = Vector3.Cross(up, Mathf.Abs(up.y) < .9f ? Vector3.up : Vector3.right).normalized;
            Vector3 bitangent = Vector3.Cross(up, tangent);
            float sphere = (centre - planetCentre).magnitude;
            for (int i = 0; i < CircleSegments; i++)
            {
                float angle = i * Mathf.PI * 2 / CircleSegments;
                Vector3 offset = (tangent * Mathf.Cos(angle) + bitangent * Mathf.Sin(angle)) * radius;
                Vector3 direction = (centre + offset - planetCentre).normalized;
                circlePoints[i] = planetCentre + direction * (sphere + lift);
            }
            circle.positionCount = CircleSegments;
            circle.SetPositions(circlePoints);
        }

        public void HideCircle() => circle.enabled = false;

        public void Link(Vector3 from, Vector3 to, Vector3? intake = null)
        {
            link.enabled = true;
            link.positionCount = intake.HasValue ? 3 : 2;
            link.SetPosition(0, from);
            link.SetPosition(1, to);
            if (intake.HasValue) link.SetPosition(2, intake.Value);
        }

        public void HideLink()
        {
            link.enabled = false;
            BeginFeeds();
            EndFeeds();
        }

        // Lines of the sources (or hoppers) the previewed object would be linked to.
        private readonly System.Collections.Generic.List<LineRenderer> feeds = new System.Collections.Generic.List<LineRenderer>(8);
        private int feedCount;

        public void BeginFeeds() => feedCount = 0;

        private static readonly AnimationCurve even = AnimationCurve.Constant(0, 1, 1), pointed = AnimationCurve.Linear(0, 2.6f, 1, .5f);

        /// <summary>One line; <paramref name="directed"/> lets it taper towards where the material goes.</summary>
        public void Feed(Vector3 from, Vector3 to, bool directed = false)
        {
            if (feedCount == feeds.Count) feeds.Add(Line("Zuleitung", false));
            var line = feeds[feedCount++];
            line.enabled = true;
            line.widthCurve = directed ? pointed : even;
            line.positionCount = 2;
            line.SetPosition(0, from);
            line.SetPosition(1, to);
        }

        public void EndFeeds()
        {
            for (int i = feedCount; i < feeds.Count; i++) feeds[i].enabled = false;
        }

        /// <summary>
        /// Outline of a robot zone from the ground (<paramref name="topRadius"/>) down to the floor of the order (planet-local
        /// radii in metres, floor 0 = core shell), also visible through the terrain. The mesh is only rebuilt when the zone
        /// or a radius changes.
        /// </summary>
        public void Zone(ZoneGrid grid, in RobotZone zone, Transform planet, float topRadius, float floorRadius, bool valid)
        {
            if (!outline) outline = ZoneOutline.Create(transform.parent);
            outline.Show(grid, in zone, planet, topRadius, floorRadius, valid ? ValidColor : InvalidColor);
        }

        /// <summary>Hides the outline of the robot zone.</summary>
        public void HideArea()
        {
            if (outline) outline.Hide();
        }

        private void OnDestroy()
        {
            if (material) Destroy(material);
            if (outline) Destroy(outline.gameObject);
        }
    }
}
