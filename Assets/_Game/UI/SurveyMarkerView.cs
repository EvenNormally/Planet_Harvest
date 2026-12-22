using PlanetHarvest.Buildings;
using PlanetHarvest.Mining;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// The marked find of a survey station (plan §5), shown three ways from ONE <see cref="SurveyTarget"/>
    /// (<see cref="EarthMining.SurveyMarks"/>), so they can never disagree:
    /// a light column in the material's colour above the find in the world, a screen label at the find itself
    /// ("Gold · 84 m · 12 m tief"; drawn by the HUD, so an underground find shows through the terrain), and a marker in
    /// the compass strip at the same bearing (<see cref="CompassMath"/>, the HUD's own strip mapping), clamped to the
    /// edge with an arrow when the find lies beside or behind the view. When the marked cell is mined, the target
    /// follows its deposit or clears (<see cref="SurveyTargets.OnCellMined"/>); without a target everything is hidden.
    /// Texts are rebuilt only when their whole-metre numbers change; no allocation per frame otherwise.
    /// </summary>
    public sealed class SurveyMarkerView : MonoBehaviour
    {
        /// <summary>Scene object names (test contract): the world column, the screen label and the compass marker.</summary>
        public const string WorldName = "Vermessungsmarke", LabelName = "Vermessungsziel", CompassName = "Kompassziel";
        /// <summary>Height and width of the light column (metres) and the margin of the compass marker to the strip end (pixels).</summary>
        public const float ColumnHeight = 60, ColumnWidth = .7f, CompassMargin = 12;
        /// <summary>Top of the marker below the strip's top: the diamond (12 px) is centred on the strip's line at 24.</summary>
        private const float MarkerY = 18;

        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private EarthMining mining;
        private RectTransform root, compass, label, marker;
        private TextMeshProUGUI labelText, markerText;
        private EarthHud hud;
        private Image markerDot;
        private Transform column;
        private Renderer columnRenderer;
        private MaterialPropertyBlock block;
        private float halfWidth;
        private int shownId, shownDistance = int.MinValue, shownDepth = int.MinValue, shownLanguage = -1, shownSide = int.MinValue;

        /// <summary>Id and material of the target shown now (0 / None without one): the same for column, label and compass.</summary>
        public int ShownId => Visible ? shownId : 0;
        public MaterialId ShownMaterial { get; private set; }
        /// <summary>A target is shown.</summary>
        public bool Visible { get; private set; }
        /// <summary>Bearing of the compass marker and the view's heading in degrees (0 = north, 90 = east).</summary>
        public float CompassBearing { get; private set; }
        public float CompassHeading { get; private set; }
        /// <summary>The compass marker sits at the strip's edge because the find lies outside the shown ±90°.</summary>
        public bool CompassClamped { get; private set; }
        /// <summary>World position the column stands on (above the find) and of the find itself.</summary>
        public Vector3 ColumnFoot { get; private set; }
        public Vector3 TargetWorld { get; private set; }

        public void Initialize(EarthMining owner, RectTransform hudRoot, RectTransform compassStrip, float compassHalfWidth)
        {
            mining = owner;
            hud = GetComponent<EarthHud>();
            root = hudRoot;
            compass = compassStrip;
            halfWidth = compassHalfWidth;
            block = new MaterialPropertyBlock();

            labelText = UiKit.Label(root, UiKit.Font, 0, 0, 320, 26, 15, UiKit.Paper, TextRole.Value, true, TextAlignmentOptions.Center);
            labelText.name = LabelName;
            // Straight over the world: dark outline instead of a plate.
            UiText.Readable(labelText);
            label = labelText.rectTransform;
            label.anchorMin = label.anchorMax = label.pivot = new Vector2(.5f, .5f);
            label.gameObject.SetActive(false);

            marker = (RectTransform)new GameObject(CompassName, typeof(RectTransform)).transform;
            marker.SetParent(compass, false);
            marker.anchorMin = marker.anchorMax = new Vector2(0, 1);
            marker.pivot = new Vector2(.5f, 1);
            marker.sizeDelta = new Vector2(12, 12);
            // Diamond on the compass line, with an ink edge so every material colour reads on the sky.
            Diamond("Fassung", 14).color = UiKit.InkLine;
            markerDot = Diamond("Marke", 9);
            markerText = UiKit.Label(marker, UiKit.Font, 0, 0, 220, 20, 13, UiKit.Paper, TextRole.Value, true, TextAlignmentOptions.Center);
            markerText.name = "Text";
            UiText.Readable(markerText);
            var textRect = markerText.rectTransform;
            textRect.anchorMin = textRect.anchorMax = new Vector2(.5f, 0);
            textRect.pivot = new Vector2(.5f, 1);
            textRect.anchoredPosition = new Vector2(0, -2);
            marker.gameObject.SetActive(false);
        }

        private Image Diamond(string name, float size)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(marker, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.sizeDelta = new Vector2(size, size);
            rect.localRotation = Quaternion.Euler(0, 0, 45);
            var image = rect.gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            return image;
        }

        private void EnsureColumn()
        {
            if (column) return;
            var body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            body.name = WorldName;
            var collider = body.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            column = body.transform;
            column.localScale = new Vector3(ColumnWidth, ColumnHeight * .5f, ColumnWidth);
            columnRenderer = body.GetComponent<Renderer>();
            var shader = Resources.Load<Shader>("PlacementGhost");
            if (shader) columnRenderer.sharedMaterial = new Material(shader) { name = "Vermessungslicht" };
            columnRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            columnRenderer.receiveShadows = false;
        }

        private void Hide()
        {
            if (!Visible) return;
            Visible = false;
            ShownMaterial = MaterialId.None;
            if (column) column.gameObject.SetActive(false);
            label.gameObject.SetActive(false);
            marker.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (column) Destroy(column.gameObject);
        }

        private void LateUpdate()
        {
            if (!mining || mining.Planet == null || mining.SurveyMarks == null) { if (label) Hide(); return; }
            var target = mining.SurveyMarks.Current;
            var view = Camera.main;
            if (!target.Valid || !view || mining.Location != PlanetHarvest.Station.CrewLocation.Planet) { Hide(); return; }

            var planet = mining.Planet.transform;
            Vector3 centre = planet.position;
            Vector3 world = planet.TransformPoint(target.Centre);
            Vector3 targetUp = (world - centre).normalized;
            // The column stands on the natural surface above the find, or on the find itself if that lies higher.
            float surface = mining.Planet.Earth != null ? mining.Planet.Earth.SurfaceRadius(planet.InverseTransformDirection(targetUp)) : 0;
            float foot = Mathf.Max(surface * planet.lossyScale.x, Vector3.Distance(world, centre));
            Vector3 footWorld = centre + targetUp * foot;
            TargetWorld = world;
            ColumnFoot = footWorld;

            bool changed = !Visible || target.Id != shownId || target.Material != ShownMaterial;
            Visible = true;
            shownId = target.Id;
            ShownMaterial = target.Material;
            Color colour = IconKit.MaterialColor(target.Material);
            EnsureColumn();
            if (changed)
            {
                column.gameObject.SetActive(true);
                var glow = colour;
                glow.a = .55f;
                block.SetColor(ColorId, glow);
                columnRenderer.SetPropertyBlock(block);
                labelText.color = colour;
                markerDot.color = colour;
                markerText.color = colour;
                shownDistance = shownDepth = shownSide = int.MinValue;
            }
            column.SetPositionAndRotation(footWorld + targetUp * (ColumnHeight * .5f), Quaternion.FromToRotation(Vector3.up, targetUp));

            Vector3 eye = view.transform.position;
            int distance = Mathf.RoundToInt(Vector3.Distance(mining.CrewPosition, world));
            int depth = Mathf.RoundToInt(CompassMath.Depth(centre, footWorld, world));
            int language = Localization.Revision;
            bool texts = distance != shownDistance || depth != shownDepth || language != shownLanguage;

            // Screen label at the find (hidden while it is behind the camera or outside the screen).
            Vector3 screen = view.WorldToScreenPoint(world);
            bool onScreen = screen.z > 0 && screen.x >= 0 && screen.x <= Screen.width && screen.y >= 0 && screen.y <= Screen.height &&
                RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screen, null, out Vector2 local);
            if (label.gameObject.activeSelf != onScreen) label.gameObject.SetActive(onScreen);
            if (onScreen)
            {
                RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screen, null, out Vector2 at);
                label.anchoredPosition = at + new Vector2(0, 22);
            }

            // Compass marker: the HUD's own strip mapping (heading of the view, bearing to the find).
            Vector3 up = (eye - centre).normalized;
            Vector3 north = CompassMath.North(up, planet.up, planet.forward);
            bool compassShown = CompassMath.TryHeading(up, north, view.transform.forward, out float heading);
            int side = 0;
            if (compassShown)
            {
                // Straight above or below the find there is no bearing: the marker sits in the middle.
                if (!CompassMath.TryBearing(up, north, eye, world, out float bearing)) bearing = heading;
                float offset = CompassMath.Offset(heading, bearing, halfWidth, CompassMargin, out bool clamped);
                CompassHeading = heading;
                CompassBearing = bearing;
                CompassClamped = clamped;
                side = clamped ? (offset < 0 ? -1 : 1) : 0;
                marker.anchoredPosition = new Vector2(halfWidth + offset, -MarkerY);
            }
            if (marker.gameObject.activeSelf != compassShown) marker.gameObject.SetActive(compassShown);
            // The message area starts right below the strip: the distance steps back while a message is up.
            bool free = !hud || !hud.Toasts || hud.Toasts.Current == null;
            if (markerText.enabled != free) markerText.enabled = free;

            if (texts || side != shownSide)
            {
                shownDistance = distance;
                shownDepth = depth;
                shownLanguage = language;
                shownSide = side;
                string name = target.Material.Name();
                labelText.text = depth > 0 ? Localization.Format("survey.mark", name, distance, depth) : Localization.Format("survey.markSurface", name, distance);
                string strip = Localization.Format("survey.markSurface", name, distance);
                markerText.text = side < 0 ? "< " + strip : side > 0 ? strip + " >" : strip;
            }
        }
    }
}
