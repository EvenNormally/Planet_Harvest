using PlanetHarvest.Art;
using PlanetHarvest.Mining;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Stage and camera of the world map: the globe (<see cref="PlanetGlobe"/>) and the beam lines stand far away from the
    /// game world in planet metres, one camera films them into the texture of the map. The camera hangs above a longitude
    /// and latitude with the map's north at the top, so the globe never rolls. Everything on the stage is off while the
    /// map is closed. Positions on the map are layout pixels from the top left of its picture.
    /// </summary>
    public sealed class WorldMapView : MonoBehaviour
    {
        /// <summary>Above the other preview stages (inventory 6000, character 6500), out of every main camera's far plane.</summary>
        public static readonly Vector3 Stage = new Vector3(0, 12000, 0);
        public const float FieldOfView = 30;
        /// <summary>Metres from the lower to the upper edge of the picture at the closest zoom.</summary>
        public const float ClosestSpan = 60;
        /// <summary>Zoom (0 = whole planet, 1 = closest) when the map turns to one device.</summary>
        public const float DeviceZoom = .85f;
        /// <summary>Longest edge of the texture (pixels) and milliseconds a frame the snapshot may take.</summary>
        private const int MaxPixels = 1440;
        private const double SnapshotMilliseconds = 4;
        private const float Smoothing = 11;

        private EarthMining mining;
        private RawImage picture;
        private RectTransform area;
        private Camera lens;
        private RenderTexture texture;
        private float longitude, latitude, zoom, shownLongitude, shownLatitude, shownZoom;
        private float width = 1, height = 1;

        public PlanetGlobe Globe { get; private set; }
        /// <summary>Camera position in planet metres.</summary>
        public Vector3 Eye { get; private set; }
        /// <summary>Metres one layout pixel covers on the ground in the middle of the picture.</summary>
        public float MetresPerPixel { get; private set; } = 1;
        /// <summary>Texture pixels per layout pixel.</summary>
        public float PixelScale => texture ? texture.height / height : 1;
        /// <summary>Zoom the view glides to, and the one it shows now (0 = whole planet, 1 = closest).</summary>
        public float TargetZoom => zoom;
        public float ShownZoom => shownZoom;
        /// <summary>The view stands still at its target.</summary>
        public bool Settled { get; private set; }
        /// <summary>Planet direction in the middle of the picture.</summary>
        public Vector3 Facing => GlobeMath.Direction(shownLongitude, shownLatitude);
        /// <summary>Direction the view is turning to.</summary>
        public Vector3 Heading => GlobeMath.Direction(longitude, latitude);
        public bool Shown => gameObject.activeSelf;

        public static WorldMapView Create(EarthMining owner, RawImage into)
        {
            var view = new GameObject("PF_Weltkarte").AddComponent<WorldMapView>();
            view.Build(owner, into);
            return view;
        }

        private void Build(EarthMining owner, RawImage into)
        {
            mining = owner;
            picture = into;
            area = into.rectTransform;
            width = Mathf.Max(1, area.sizeDelta.x);
            height = Mathf.Max(1, area.sizeDelta.y);
            transform.position = Stage;
            Globe = PlanetGlobe.Create(transform);
            lens = new GameObject("Kartenkamera").AddComponent<Camera>();
            lens.transform.SetParent(transform, false);
            lens.clearFlags = CameraClearFlags.SolidColor;
            lens.backgroundColor = ScreenKit.Well;
            lens.fieldOfView = FieldOfView;
            lens.allowHDR = false;
            var data = lens.GetUniversalAdditionalCameraData();
            data.renderShadows = false;
            data.renderPostProcessing = false;
            lens.enabled = false;
            gameObject.SetActive(false);
        }

        /// <summary>Switches the stage on (with a new snapshot of the planet) or off.</summary>
        public void Show(bool shown)
        {
            if (gameObject.activeSelf == shown) return;
            gameObject.SetActive(shown);
            lens.enabled = shown;
            if (!shown) return;
            Rebuild();
            FitTexture();
            Place(true);
        }

        /// <summary>Takes a new snapshot of the planet; the old one stays until its faces are replaced.</summary>
        public void Rebuild()
        {
            var planet = mining.Planet;
            if (!planet) return;
            Globe.Begin(planet.Earth, planet, mining.Landscape ? mining.Landscape.Water : null);
        }

        // ------------------------------------------------------------------ turning and zooming

        /// <summary>Turns the globe so that the ground follows a drag (layout pixels, y up).</summary>
        public void Drag(Vector2 pixels)
        {
            float degrees = MetresPerPixel / Globe.Radius * Mathf.Rad2Deg;
            longitude = shownLongitude -= pixels.x * degrees / Mathf.Max(.2f, Mathf.Cos(shownLatitude * Mathf.Deg2Rad));
            latitude = shownLatitude = Mathf.Clamp(shownLatitude - pixels.y * degrees, -GlobeMath.MaxLatitude, GlobeMath.MaxLatitude);
            Settled = false;
        }

        /// <summary>Moves closer (positive) or away; the whole range is 1.</summary>
        public void Zoom(float amount) => SetZoom(zoom + amount);

        public void SetZoom(float value)
        {
            zoom = Mathf.Clamp01(value);
            Settled = false;
        }

        /// <summary>Turns a planet-local point into the middle of the picture, the short way round.</summary>
        public void Centre(Vector3 local, bool snap = false)
        {
            if (local.sqrMagnitude < 1) return;
            GlobeMath.Angles(local, out float lon, out latitude);
            longitude = shownLongitude + Mathf.DeltaAngle(shownLongitude, lon);
            Settled = false;
            if (snap) Place(true);
        }

        /// <summary>One frame: goes on with the snapshot, glides to the target and places the camera.</summary>
        public void Step(float deltaTime)
        {
            Globe.Step(SnapshotMilliseconds);
            FitTexture();
            Place(UiMotion.Reduced, deltaTime);
        }

        private void Place(bool snap, float deltaTime = 0)
        {
            float t = snap ? 1 : 1 - Mathf.Exp(-Smoothing * deltaTime);
            shownLongitude = Mathf.Lerp(shownLongitude, longitude, t);
            shownLatitude = Mathf.Lerp(shownLatitude, latitude, t);
            shownZoom = Mathf.Lerp(shownZoom, zoom, t);
            if (Mathf.Abs(shownLongitude - longitude) + Mathf.Abs(shownLatitude - latitude) < .002f && Mathf.Abs(shownZoom - zoom) < .0005f)
            {
                shownLongitude = longitude = Mathf.Repeat(longitude + 180, 360) - 180;
                shownLatitude = latitude;
                shownZoom = zoom;
                Settled = true;
            }
            float radius = Globe.Radius, half = Mathf.Tan(FieldOfView * .5f * Mathf.Deg2Rad);
            float lowest = ClosestSpan * .5f / half;
            // The whole ball fills 92 % of the picture's height.
            float highest = Mathf.Max(lowest + 1, radius / Mathf.Sin(FieldOfView * .46f * Mathf.Deg2Rad) - radius);
            float away = Mathf.Exp(Mathf.Lerp(Mathf.Log(highest), Mathf.Log(lowest), shownZoom));
            MetresPerPixel = 2 * away * half / height;
            Eye = Facing * (radius + away);
            var eyepiece = lens.transform;
            eyepiece.localPosition = Eye;
            eyepiece.localRotation = Quaternion.LookRotation(-Facing, GlobeMath.North(shownLongitude, shownLatitude));
            lens.nearClipPlane = away * .25f;
            lens.farClipPlane = away + radius * 1.2f;
            lens.aspect = width / height;
        }

        /// <summary>Texture as large as the picture on the screen; made anew only when that size really changed.</summary>
        private void FitTexture()
        {
            width = Mathf.Max(1, area.rect.width);
            height = Mathf.Max(1, area.rect.height);
            float scale = Mathf.Max(.25f, area.lossyScale.x), longest = Mathf.Max(width, height) * scale;
            if (longest > MaxPixels) scale *= MaxPixels / longest;
            int w = Mathf.Max(64, Mathf.RoundToInt(width * scale)), h = Mathf.Max(64, Mathf.RoundToInt(height * scale));
            // The opening card grows by 1.5 %: not worth a new texture.
            if (texture && Mathf.Abs(texture.width - w) <= texture.width * .04f && Mathf.Abs(texture.height - h) <= texture.height * .04f) return;
            DropTexture();
            texture = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { name = "Weltkarte", antiAliasing = 4 };
            lens.targetTexture = texture;
            picture.texture = texture;
        }

        private void DropTexture()
        {
            if (!texture) return;
            lens.targetTexture = null;
            texture.Release();
            Destroy(texture);
            texture = null;
        }

        // ------------------------------------------------------------------ positions

        /// <summary>Place of a planet-local point on the picture; false when the planet hides it.</summary>
        public bool Project(Vector3 local, out Vector2 at)
        {
            Vector3 seen = lens.WorldToViewportPoint(transform.TransformPoint(local));
            at = new Vector2(seen.x * width, (1 - seen.y) * height);
            // Slightly smaller than the planet: valley floors and lake beds are not taken for the back side.
            return seen.z > 0 && GlobeMath.Visible(Eye, local, Globe.Radius * .97f);
        }

        /// <summary>The point lies inside the picture with <paramref name="margin"/> pixels to spare.</summary>
        public bool Inside(Vector2 at, float margin = 0) =>
            at.x >= margin && at.y >= margin && at.x <= width - margin && at.y <= height - margin;

        private void OnDestroy()
        {
            if (texture) { texture.Release(); Destroy(texture); }
        }
    }
}
