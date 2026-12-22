using PlanetHarvest.Art;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using PlanetHarvest.Progression;
using PlanetHarvest.Voxel;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Finale cutscene (ENTSCHEIDUNGEN.md #104): the orbital harvester descends radially to the planet heart, locks its
    /// tractor beam, lifts the heart into its hull and leaves; the picture fades and the ending screen follows.
    /// The timeline is the pure <see cref="FinaleSequence"/>; this component only poses the camera, ship, heart, beam and
    /// light from it. While it plays the field menu is <see cref="FieldMenu.Cutscene"/> (input and HUD rest), Esc skips.
    /// The player camera is borrowed (Camera.main stays valid for streaming and the far shell) and restored afterwards.
    /// The elevator, which ends on the heart, is hidden meanwhile. The voxel heart is never edited: a slightly larger glowing sphere covers it during the scene, afterwards a dark
    /// sphere of the same size stays as the empty heart chamber (<see cref="SetAftermath"/>, also after loading).
    /// </summary>
    [DefaultExecutionOrder(200)]
    public sealed class FinaleCutscene : MonoBehaviour
    {
        /// <summary>Hover distance of the ship from the planet centre, in heart radii (the saucer is 3.4 radii wide).</summary>
        public const float HoverRadii = 2.6f;
        /// <summary>Visual heart radius relative to the voxel heart: covers the voxel surface completely.</summary>
        public const float CoverScale = 1.08f;

        private static readonly Color HeartColour = new Color(1f, .5f, .22f);
        private static readonly Color BeamColour = new Color(.35f, .9f, 1f);
        private static readonly int TintId = Shader.PropertyToID("_Tint");
        private static readonly int GlowId = Shader.PropertyToID("_Glow");

        private EarthMining mining;
        private readonly FinaleSequence sequence = new FinaleSequence();
        private bool rehearsal;
        public bool Playing { get; private set; }
        /// <summary>Timeline of the running (or last) cutscene.</summary>
        public FinaleSequence Sequence => sequence;

        // Scene objects of one run (built in Play, destroyed in Finish).
        private Transform stage, ship, shipRing, heart, beam, focus;
        private Light glow;
        private Material shipFinish;
        // Shared for the component's lifetime.
        private Material heartMaterial, beamMaterial, voidMaterial;
        private Mesh sphereMesh, cylinderMesh;
        private Transform aftermath;

        // Overlay.
        private GameObject overlay;
        private RectTransform topBar, bottomBar;
        private Image fade, flash;
        private TextMeshProUGUI caption, skipHint;
        private float overlayFade;
        private FinalePhase captionPhase = (FinalePhase)(-1);
        private int captionLanguage = -1;

        // Borrowed camera.
        private Camera view;
        private Vector3 viewLocalPosition;
        private Quaternion viewLocalRotation;
        private float viewFar;

        // Geometry of the run (world space).
        private Vector3 centre, up, side, hover, high;
        private float heartRadius, orbitDistance, departDistance, flashUntil, flashStart;
        private FinalePhase lastPhase;

        public void Initialize(EarthMining owner)
        {
            mining = owner;
            BuildOverlay();
        }

        /// <summary>
        /// Starts the cutscene. <paramref name="rehearsalRun"/> (developer test) leaves no empty heart chamber behind.
        /// </summary>
        public void Play(bool rehearsalRun)
        {
            if (Playing || mining == null || mining.Planet == null) return;
            rehearsal = rehearsalRun;
            sequence.Restart();
            Playing = true;
            lastPhase = FinalePhase.Approach;
            flashUntil = 0;
            var planet = mining.Planet;
            heartRadius = HeartRadiusOf(planet);
            centre = planet.transform.position;
            Vector3 offset = mining.transform.position - centre;
            up = offset.sqrMagnitude > 1 ? offset.normalized
                : mining.Elevator ? mining.Elevator.transform.up : planet.transform.up;
            side = Vector3.Cross(up, planet.transform.forward);
            if (side.sqrMagnitude < .01f) side = Vector3.Cross(up, planet.transform.right);
            side.Normalize();
            float extent = planet.Data.Radius;
            hover = centre + up * (heartRadius * HoverRadii);
            high = centre + up * (extent + 260);
            orbitDistance = extent * 2.4f + 80;
            departDistance = extent + 700;
            BuildStage();
            ShowElevator(false);
            BorrowCamera(extent);
            SetAftermath(false);
            overlay.SetActive(true);
            overlayFade = 0;
            captionPhase = (FinalePhase)(-1);
            mining.OpenMenu(FieldMenu.Cutscene);
            Pose();
        }

        /// <summary>Esc: jumps to the fade (a second skip ends at once).</summary>
        public void Skip()
        {
            if (Playing) sequence.Skip();
        }

        private void LateUpdate()
        {
            if (!Playing)
            {
                if (overlay && overlay.activeSelf) FadeOverlayOut();
                return;
            }
            var keys = Keyboard.current;
            var pad = Gamepad.current;
            if (keys?.escapeKey.wasPressedThisFrame == true || pad?.startButton.wasPressedThisFrame == true ||
                pad?.buttonEast.wasPressedThisFrame == true)
                sequence.Skip();
            sequence.Advance(Mathf.Min(Time.unscaledDeltaTime, .1f));
            if (sequence.Done) { Finish(); return; }
            if (Cursor.visible) Cursor.visible = false;
            Pose();
        }

        // ------------------------------------------------------------------ posing

        private static float Smooth(float t) => t * t * (3 - 2 * t);

        private Vector3 OrbitPoint(float degreesFromUp, float distance)
        {
            float a = degreesFromUp * Mathf.Deg2Rad;
            return centre + (up * Mathf.Cos(a) + side * Mathf.Sin(a)) * distance;
        }

        /// <summary>Camera spot inside the mined shaft: above and beside the heart, looking down at it.</summary>
        private Vector3 ShaftPoint => centre + (up * 3.4f + side * 2.8f) * heartRadius;

        private void Pose()
        {
            var phase = sequence.Phase;
            float t = sequence.PhaseProgress;
            if (phase != lastPhase)
            {
                // Light flashes when the beam locks and when the heart vanishes into the hull.
                if (phase == FinalePhase.BeamLock || phase == FinalePhase.Depart) Flash();
                lastPhase = phase;
            }
            float now = Time.unscaledTime;
            float pulse = .5f + .5f * Mathf.Sin(now * 4.2f);

            // Ship.
            Vector3 shipAt = phase switch
            {
                FinalePhase.Approach => Vector3.LerpUnclamped(high, hover, Smooth(t)),
                FinalePhase.BeamLock or FinalePhase.Lift => hover + up * (Mathf.Sin(now * 1.3f) * .35f),
                FinalePhase.Depart => hover + up * (t * t * t * departDistance),
                _ => hover + up * departDistance,
            };
            if (ship)
            {
                ship.position = shipAt;
                float tilt = phase == FinalePhase.Depart ? t * 12 : 0;
                ship.rotation = Quaternion.LookRotation(side, up) * Quaternion.Euler(tilt, 0, 0);
                if (shipRing) shipRing.localRotation = Quaternion.Euler(0, now * (phase >= FinalePhase.Lift ? 160 : 45), 0);
            }

            // Heart: rests, then rises into the ship and shrinks into its hull.
            bool heartVisible = phase <= FinalePhase.Lift;
            if (heart)
            {
                if (heart.gameObject.activeSelf != heartVisible) heart.gameObject.SetActive(heartVisible);
                float lift = phase == FinalePhase.Lift ? Smooth(t) : 0;
                heart.position = Vector3.LerpUnclamped(centre, hover, lift);
                heart.localScale = Vector3.one * (2 * heartRadius * CoverScale * Mathf.Lerp(1, .22f, lift) * (1 + .02f * pulse));
                heart.rotation = Quaternion.AngleAxis(now * 12, up);
            }
            if (heartMaterial) heartMaterial.SetFloat(GlowId, 2.2f + 1.6f * pulse + (phase == FinalePhase.Lift ? 2 * t : 0));

            // Tractor beam from the ship's belly to the heart.
            bool beamOn = phase == FinalePhase.BeamLock || phase == FinalePhase.Lift;
            if (beam)
            {
                if (beam.gameObject.activeSelf != beamOn) beam.gameObject.SetActive(beamOn);
                if (beamOn)
                {
                    Vector3 from = shipAt, to = heart ? heart.position : centre;
                    float width = heartRadius * (phase == FinalePhase.BeamLock ? 1.1f * Smooth(t) : 1.1f) * (.92f + .08f * pulse);
                    float length = Mathf.Max(.1f, Vector3.Distance(from, to));
                    beam.position = (from + to) * .5f;
                    beam.rotation = Quaternion.FromToRotation(Vector3.up, (from - to).normalized);
                    beam.localScale = new Vector3(width, length * .5f, width);
                    beamMaterial.SetFloat(GlowId, 3 + 2 * pulse);
                }
            }

            // Light at the heart, carried along while it rises.
            if (glow)
            {
                glow.transform.position = heartVisible && heart ? heart.position : shipAt;
                float flashLight = FlashAmount(now);
                glow.intensity = (heartVisible ? 9 + 5 * pulse : 3) + flashLight * 40;
                glow.range = heartRadius * 8;
            }

            // Camera: orbit around the planet, dive into the shaft, follow the ship out.
            Vector3 eye, look;
            switch (phase)
            {
                case FinalePhase.Approach:
                    if (t < .55f)
                    {
                        eye = OrbitPoint(Mathf.Lerp(78, 38, t / .55f), orbitDistance);
                        look = Vector3.Lerp(centre, shipAt, .6f);
                    }
                    else
                    {
                        float s = Smooth((t - .55f) / .45f);
                        eye = Vector3.Lerp(OrbitPoint(38, orbitDistance), ShaftPoint, s);
                        look = Vector3.Lerp(Vector3.Lerp(centre, shipAt, .6f), Vector3.Lerp(centre, hover, .35f), s);
                    }
                    break;
                case FinalePhase.BeamLock:
                case FinalePhase.Lift:
                    float drift = (phase == FinalePhase.Lift ? 1 + t : t) * 2.5f;
                    eye = ShaftPoint + up * drift;
                    look = Vector3.Lerp(centre, hover, phase == FinalePhase.Lift ? .35f + .45f * Smooth(t) : .35f);
                    break;
                case FinalePhase.Depart:
                    eye = Vector3.Lerp(ShaftPoint + up * 5, OrbitPoint(52, orbitDistance * .85f), Smooth(t));
                    look = shipAt;
                    break;
                default:
                    eye = OrbitPoint(52, orbitDistance * .85f);
                    look = shipAt;
                    break;
            }
            float shake = phase == FinalePhase.BeamLock ? .12f + .25f * t
                : phase == FinalePhase.Lift ? .45f * (1 - t) + .15f
                : phase == FinalePhase.Depart ? .3f * (1 - t) : 0;
            if (shake > 0)
                eye += (side * (Mathf.PerlinNoise(now * 9, 0) - .5f) + up * (Mathf.PerlinNoise(0, now * 9) - .5f)) * (2 * shake);
            if (view)
            {
                Vector3 direction = look - eye;
                if (direction.sqrMagnitude < 1e-4f) direction = -up;
                Vector3 upHint = Mathf.Abs(Vector3.Dot(direction.normalized, up)) > .98f ? side : up;
                view.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(direction, upHint));
            }

            // Overlay: letterbox slides in, captions per phase, flash and fade.
            float bars = Smooth(Mathf.Clamp01(sequence.TotalElapsed / .8f)) * 86;
            topBar.sizeDelta = new Vector2(0, bars);
            bottomBar.sizeDelta = new Vector2(0, bars);
            fade.color = FrameKit.Fade(Color.black, (byte)(phase == FinalePhase.Fade ? Smooth(t) * 255 : 0));
            flash.color = FrameKit.Fade(UiKit.Paper, (byte)(.55f * 255 * Mathf.Clamp01(FlashAmount(now))));
            if (captionPhase != phase || captionLanguage != Localization.Revision)
            {
                captionPhase = phase;
                captionLanguage = Localization.Revision;
                caption.text = phase switch
                {
                    FinalePhase.Approach => Localization.Text("finale.approach"),
                    FinalePhase.BeamLock => Localization.Text("finale.lock"),
                    FinalePhase.Lift => Localization.Text("finale.lift"),
                    FinalePhase.Depart => Localization.Text("finale.depart"),
                    _ => string.Empty,
                };
                skipHint.text = UiText.Keys(Localization.Format("frame.skip", InputHints.Raw(GuideKey.Pause)));
            }
        }

        private void Flash()
        {
            flashStart = Time.unscaledTime;
            flashUntil = flashStart + .6f;
        }

        private float FlashAmount(float now) =>
            now >= flashUntil ? 0 : 1 - (now - flashStart) / (flashUntil - flashStart);

        // ------------------------------------------------------------------ start and end

        private void Finish()
        {
            Playing = false;
            RestoreCamera();
            ShowElevator(true);
            if (focus) VoxelPlanet.RemoveFocus(focus);
            if (stage) Destroy(stage.gameObject);
            if (shipFinish) Destroy(shipFinish);
            stage = ship = shipRing = heart = beam = focus = null;
            glow = null;
            if (!rehearsal) SetAftermath(true);
            // The black picture fades out over the ending screen.
            overlayFade = 1;
            fade.color = Color.black;
            flash.color = Color.clear;
            topBar.sizeDelta = bottomBar.sizeDelta = Vector2.zero;
            caption.text = skipHint.text = string.Empty;
            mining.ShowEnding();
        }

        /// <summary>
        /// The elevator stands on the heart by now (#200) and would be in the ship's way: it is not drawn during the scene.
        /// Colliders, containers and their state stay untouched.
        /// </summary>
        private void ShowElevator(bool shown)
        {
            if (!shown && mining.Elevator) mining.Elevator.GetComponentsInChildren(true, hidden);
            foreach (var part in hidden) if (part) part.forceRenderingOff = !shown;
            if (shown) hidden.Clear();
        }

        private readonly System.Collections.Generic.List<Renderer> hidden = new System.Collections.Generic.List<Renderer>();

        private void FadeOverlayOut()
        {
            overlayFade -= Time.unscaledDeltaTime / 1.2f;
            if (overlayFade <= 0) { overlay.SetActive(false); return; }
            fade.color = FrameKit.Fade(Color.black, (byte)(Mathf.Clamp01(overlayFade) * 255));
        }

        /// <summary>Cleans up if the scene ends mid-cutscene (scene unload, test teardown).</summary>
        private void OnDestroy()
        {
            if (Playing) RestoreCamera();
            if (focus) VoxelPlanet.RemoveFocus(focus);
            if (stage) Destroy(stage.gameObject);
            if (aftermath) Destroy(aftermath.gameObject);
            if (overlay) Destroy(overlay);
            if (shipFinish) Destroy(shipFinish);
            if (heartMaterial) Destroy(heartMaterial);
            if (beamMaterial) Destroy(beamMaterial);
            if (voidMaterial) Destroy(voidMaterial);
            if (sphereMesh) Destroy(sphereMesh);
            if (cylinderMesh) Destroy(cylinderMesh);
        }

        private void BorrowCamera(float extent)
        {
            view = mining.View;
            if (!view) return;
            viewLocalPosition = view.transform.localPosition;
            viewLocalRotation = view.transform.localRotation;
            viewFar = view.farClipPlane;
            view.farClipPlane = Mathf.Max(viewFar, orbitDistance + departDistance + extent * 2);
        }

        private void RestoreCamera()
        {
            if (!view) return;
            view.transform.localPosition = viewLocalPosition;
            view.transform.localRotation = viewLocalRotation;
            view.farClipPlane = viewFar;
            view = null;
        }

        /// <summary>
        /// The empty heart chamber after the pickup: a dark sphere just over the voxel heart (which stays in the terrain
        /// data and is indestructible). Shown after the finale and when a finished expedition is loaded.
        /// </summary>
        public void SetAftermath(bool present)
        {
            if (!present)
            {
                if (aftermath) Destroy(aftermath.gameObject);
                aftermath = null;
                return;
            }
            if (aftermath || mining == null || mining.Planet == null) return;
            EnsureAssets();
            var planet = mining.Planet;
            // Beside the planet (not under it: the planet owns its chunk children), centred on the heart.
            aftermath = Visual("Leere Herzkammer", planet.transform.parent, sphereMesh, voidMaterial, false);
            aftermath.SetPositionAndRotation(planet.transform.position, planet.transform.rotation);
            aftermath.localScale = Vector3.one * (2 * HeartRadiusOf(planet) * (1 + (CoverScale - 1) * .5f));
        }

        /// <summary>Heart radius of this planet (small test planets get a smaller heart, see EarthPlanetField).</summary>
        private static float HeartRadiusOf(VoxelPlanet planet) =>
            planet.Earth != null && planet.Earth.PlanetHeartRadius > 0 ? planet.Earth.PlanetHeartRadius : EarthPlanetField.HeartRadius;

        public bool AftermathShown => aftermath;

        private void BuildStage()
        {
            EnsureAssets();
            var parent = mining.Planet.transform.parent;
            stage = new GameObject("Finale").transform;
            stage.SetParent(parent, false);
            stage.position = centre;

            var models = mining.Elevator ? mining.Elevator.Models : null;
            shipFinish = FieldProps.Finish();
            ship = models ? models.Spawn(GameModel.OrbitalHarvester, stage, shipFinish) : null;
            if (ship)
            {
                ship.name = "Orbital-Ernter (Finale)";
                ship.localScale = Vector3.one;
                ship.rotation = Quaternion.identity;
                shipRing = ship.Find("Ring");
                float width = 0;
                var bounds = new Bounds(ship.position, Vector3.zero);
                bool any = false;
                foreach (var part in ship.GetComponentsInChildren<Renderer>())
                {
                    if (!any) { bounds = part.bounds; any = true; }
                    else bounds.Encapsulate(part.bounds);
                }
                if (any) width = Mathf.Max(bounds.size.x, bounds.size.z);
                // The saucer is about three heart radii wide, so the heart fits under its belly.
                ship.localScale = Vector3.one * (width > .01f ? heartRadius * 3.4f / width : 4);
            }
            else
            {
                // Without the model library (tests without assets): a flat glowing disc stands in for the saucer.
                ship = Visual("Orbital-Ernter (Ersatz)", stage, sphereMesh, beamMaterial, true);
                ship.localScale = new Vector3(heartRadius * 3.4f, heartRadius * .7f, heartRadius * 3.4f);
            }

            heart = Visual("Planetenherz", stage, sphereMesh, heartMaterial, false);
            beam = Visual("Traktorstrahl (Finale)", stage, cylinderMesh, beamMaterial, false);
            beam.gameObject.SetActive(false);

            glow = new GameObject("Herzlicht").AddComponent<Light>();
            glow.transform.SetParent(stage, false);
            glow.type = LightType.Point;
            glow.color = HeartColour;
            glow.shadows = LightShadows.None;

            // Streams the chunks round the heart while the camera looks into the shaft (centre itself counts as unplaced).
            focus = new GameObject("Finale-Fokus").transform;
            focus.SetParent(stage, false);
            focus.position = centre + up * (heartRadius + 6);
            VoxelPlanet.AddFocus(focus);
        }

        private static Transform Visual(string name, Transform parent, Mesh mesh, Material material, bool shadows)
        {
            var visual = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            visual.transform.SetParent(parent, false);
            visual.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = visual.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return visual.transform;
        }

        /// <summary>Meshes and materials, created once. The field shader reads vertex colours, so the copies get white ones.</summary>
        private void EnsureAssets()
        {
            if (!sphereMesh) sphereMesh = WhiteCopy(PrimitiveType.Sphere, "Finale-Kugel");
            if (!cylinderMesh) cylinderMesh = WhiteCopy(PrimitiveType.Cylinder, "Finale-Strahl");
            if (!heartMaterial) heartMaterial = Glowing("Planetenherz", HeartColour, 3);
            if (!beamMaterial) beamMaterial = Glowing("Traktorstrahl (Finale)", BeamColour, 3);
            if (!voidMaterial) voidMaterial = Glowing("Leere Herzkammer", new Color(.02f, .02f, .035f), 0);
        }

        private static Material Glowing(string name, Color tint, float strength)
        {
            var material = FieldProps.Finish();
            material.name = name;
            material.SetColor(TintId, tint);
            material.SetFloat(GlowId, strength);
            return material;
        }

        private static Mesh WhiteCopy(PrimitiveType type, string name)
        {
            var primitive = GameObject.CreatePrimitive(type);
            primitive.SetActive(false);
            var copy = Instantiate(primitive.GetComponent<MeshFilter>().sharedMesh);
            Destroy(primitive);
            copy.name = name;
            var white = new Color32[copy.vertexCount];
            for (int i = 0; i < white.Length; i++) white[i] = new Color32(255, 255, 255, 255);
            copy.colors32 = white;
            return copy;
        }

        // ------------------------------------------------------------------ overlay

        private void BuildOverlay()
        {
            overlay = new GameObject("Finale-Overlay", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            overlay.transform.SetParent(transform, false);
            var canvas = overlay.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 90;
            var scaler = overlay.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = 1f;
            var screen = (RectTransform)overlay.transform;
            topBar = Bar(screen, "Kinobalken oben", 1);
            bottomBar = Bar(screen, "Kinobalken unten", 0);
            flash = Stretch(screen, "Lichtblitz");
            fade = Stretch(screen, "Abblende");
            var font = UiKit.Font;
            caption = UiKit.Label(bottomBar, font, 0, 0, 900, 40, 20f, UiKit.Paper, TextRole.Body, false, TextAlignmentOptions.Center);
            Centre(caption.rectTransform, new Vector2(.5f, .5f), Vector2.zero);
            skipHint = UiKit.Label(topBar, font, 0, 0, 320, 30, 14f, UiKit.Muted, TextRole.Hint, false, TextAlignmentOptions.MidlineRight);
            Centre(skipHint.rectTransform, new Vector2(1, .5f), new Vector2(-24, 0));
            skipHint.rectTransform.pivot = new Vector2(1, .5f);
            overlay.SetActive(false);
        }

        private static void Centre(RectTransform rect, Vector2 anchor, Vector2 position)
        {
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = position;
        }

        private static RectTransform Bar(RectTransform screen, string name, float edge)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(screen, false);
            rect.anchorMin = new Vector2(0, edge);
            rect.anchorMax = new Vector2(1, edge);
            rect.pivot = new Vector2(.5f, edge);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = Vector2.zero;
            var image = rect.gameObject.AddComponent<Image>();
            image.color = Color.black;
            image.raycastTarget = false;
            return rect;
        }

        private static Image Stretch(RectTransform screen, string name)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(screen, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var image = rect.gameObject.AddComponent<Image>();
            image.color = Color.clear;
            image.raycastTarget = false;
            return image;
        }
    }
}
