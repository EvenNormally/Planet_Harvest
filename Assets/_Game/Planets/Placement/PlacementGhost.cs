using PlanetHarvest.Art;
using UnityEngine;

namespace PlanetHarvest.Planets.Placement
{
    /// <summary>
    /// Build preview: a see-through copy of the model (green = valid, red = invalid), the foundation it would get,
    /// and optional guide lines (beam range circle, link to the previous node, robot work area). Lines use
    /// preallocated buffers, so following the cursor allocates nothing per frame.
    /// </summary>
    public sealed class PlacementGhost : MonoBehaviour
    {
        public static readonly Color ValidColor = new Color(.3f, 1f, .55f, .38f), InvalidColor = new Color(1f, .32f, .3f, .42f);
        private const int CircleSegments = 48;
        private static readonly int[] AreaOrder = { 0, 1, 2, 3, 0, 4, 5, 1, 5, 6, 2, 6, 7, 3, 7, 4 };
        private Material material;
        private Transform model, foundation;
        private LineRenderer circle, link, area;
        private readonly Vector3[] circlePoints = new Vector3[CircleSegments];
        private readonly Vector3[] areaPoints = new Vector3[16];
        private GameModel? shown;
        private Color lastColor;

        public static PlacementGhost Create(Transform parent)
        {
            var ghost = new GameObject("Bauvorschau").AddComponent<PlacementGhost>();
            ghost.transform.SetParent(parent, false);
            var shader = Resources.Load<Shader>("PlacementGhost");
            ghost.material = new Material(shader ? shader : Shader.Find("Sprites/Default")) { name = "Bauvorschau (Laufzeit)" };
            ghost.circle = ghost.Line("Reichweite", true);
            ghost.link = ghost.Line("Strahlverbindung", false);
            ghost.area = ghost.Line("Arbeitsbereich", false);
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
            if (model) Destroy(model.gameObject);
            if (foundation) Destroy(foundation.gameObject);
            shown = kind;
            model = models ? models.Spawn(kind, transform, material) : null;
            foundation = models ? models.Spawn(GameModel.FoundationBlock, transform, material) : null;
            foreach (var t in new[] { model, foundation })
            {
                if (!t) continue;
                foreach (var renderer in t.GetComponentsInChildren<Renderer>())
                {
                    var slots = renderer.sharedMaterials;
                    for (int i = 0; i < slots.Length; i++) slots[i] = material;
                    renderer.sharedMaterials = slots;
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                foreach (var animator in t.GetComponentsInChildren<Animator>()) animator.enabled = false;
            }
        }

        public void Hide()
        {
            gameObject.SetActive(false);
            circle.enabled = link.enabled = area.enabled = false;
        }

        /// <summary>Moves the ghost to the evaluated pose and tints it.</summary>
        public void Pose(in PlacementResult result, PlacementFootprint footprint, bool inAir = false)
        {
            bool grounded = result.Contacts > 0;
            if (model) model.gameObject.SetActive(grounded || inAir);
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

        public void HideLink() => link.enabled = false;

        /// <summary>Box outline from eight corners (four top, four bottom) as one continuous line.</summary>
        public void Area(Vector3[] corners)
        {
            area.enabled = true;
            for (int i = 0; i < AreaOrder.Length; i++) areaPoints[i] = corners[AreaOrder[i]];
            area.positionCount = AreaOrder.Length;
            area.SetPositions(areaPoints);
        }

        public void HideArea() => area.enabled = false;

        private void OnDestroy()
        {
            if (material) Destroy(material);
        }
    }
}
