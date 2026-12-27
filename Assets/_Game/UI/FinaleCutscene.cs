using PlanetHarvest.Art;
using PlanetHarvest.Audio;
using PlanetHarvest.Logistics;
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
    /// Finale cutscene: the orbital cannon, which has come to rest on the heart of the planet, grips it, swallows it,
    /// overloads and shoots it into space, where it bursts; the blast wave reaches the planet as a picture only. The
    /// timeline is the pure <see cref="FinaleSequence"/>; the cannon plays its own firing sequence along it
    /// (<see cref="EarthElevator.DriveShot"/>), <see cref="FinaleStage"/> shows heart and explosion, this component moves
    /// the camera, the sky and the overlay. While it plays the field menu is <see cref="FieldMenu.Cutscene"/> (input and
    /// HUD rest), Esc skips. The player camera is borrowed (Camera.main stays valid for streaming and the far shell) and
    /// restored afterwards. The voxel heart is never edited: from the moment it comes loose a dark sphere covers it, which
    /// stays as the empty heart chamber (<see cref="SetAftermath"/>, also after loading). Started while the cannon does not
    /// rest on the heart (developer test, tests), a heart beside the platform stands in for the real one.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public sealed class FinaleCutscene : MonoBehaviour
    {
        private const float FarPlane = 6500, SpaceHaze = .04f;
        /// <summary>
        /// Clock of the shake (s). The game leaves it empty and shakes in real time; the film tools, whose pictures take
        /// longer than a sixtieth to draw, set the time of the film (#541).
        /// </summary>
        public static float? ShakeTime;

        /// <summary>Strongest shake of the scene with "reduce motion" (m).</summary>
        private const float GentleShake = .06f;

        private static readonly int TintId = Shader.PropertyToID("_Tint");
        private static readonly int GlowId = Shader.PropertyToID("_Glow");

        private EarthMining mining;
        private readonly FinaleSequence sequence = new FinaleSequence();
        private bool rehearsal, onHeart;
        public bool Playing { get; private set; }
        /// <summary>Timeline of the running (or last) cutscene.</summary>
        public FinaleSequence Sequence => sequence;

        // Scene objects of one run (built in Play, destroyed in Finish).
        private FinaleStage stage;
        private Transform focus;
        private FinaleSpot spot;
        private FinaleVoice voice;
        // Shared for the component's lifetime.
        private Material voidMaterial;
        private Mesh sphereMesh;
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

        public void Initialize(EarthMining owner)
        {
            mining = owner;
            voice = new FinaleVoice(transform);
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
            FindSpot();
            BuildStage();
            BorrowCamera();
            SetAftermath(false);
            voice.Begin();
            overlay.SetActive(true);
            overlayFade = 0;
            captionPhase = (FinalePhase)(-1);
            mining.OpenMenu(FieldMenu.Cutscene);
            Pose(0);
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
            {
                UiSound.Press(ButtonVoice.Back);
                sequence.Skip();
            }
            float seconds = Mathf.Min(Time.unscaledDeltaTime, .1f);
            sequence.Advance(seconds);
            if (sequence.Done) { Finish(); return; }
            if (Cursor.visible) Cursor.visible = false;
            Pose(seconds);
        }

        // ------------------------------------------------------------------ place

        /// <summary>Axis, measures and the side the camera looks from: open ground, and the sun behind it if possible.</summary>
        private void FindSpot()
        {
            var planet = mining.Planet;
            var cannon = mining.Elevator;
            var rig = cannon ? cannon.Rig : null;
            Vector3 centre = planet.transform.position;
            float radius = HeartRadiusOf(planet);
            Vector3 foundation = cannon ? cannon.transform.position : mining.transform.position;
            Vector3 up = cannon ? cannon.transform.up : (foundation - centre).normalized;
            float deckHeight = rig != null ? rig.DeckHeight : 1.65f, bore = rig != null ? rig.MuzzleRadius : 3;
            Vector3 deck = foundation + up * deckHeight, foot = foundation + up * (rig != null ? rig.BarrelFoot : deckHeight + 7);
            Vector3 muzzle = cannon ? cannon.MuzzlePoint : foundation + up * 40;
            float wide = cannon ? cannon.PlatformRadius : 17;
            onHeart = cannon && rig != null && cannon.OnHeart && Vector3.Distance(foundation, centre) < radius * 2;
            Vector3 first = ShotParts.Perpendicular(up), second = Vector3.Cross(up, first), side = first;
            var sun = RenderSettings.sun;
            Vector3 light = sun ? -sun.transform.forward : up;
            float best = float.NegativeInfinity;
            for (int i = 0; i < 12; i++)
            {
                Vector3 way = ShotParts.Around(first, second, i / 12f * Mathf.PI * 2);
                Vector3 other = Vector3.Cross(up, way).normalized;
                float open = Reach(deck + up * 20, deck + way * 110 + up * 10) + Reach(deck + up * 20, deck + way * 95 + other * 40 + up * 4) +
                             .5f * Reach(deck + up * 20, deck + way * 60 - up * 2);
                float score = open / 100 + .6f * Vector3.Dot(way, light);
                if (score <= best) continue;
                best = score;
                side = way;
            }
            // Standing in: the heart lies half sunk beside the platform, on the side the camera sees.
            Vector3 heart = onHeart ? centre
                : deck + (Vector3.Cross(up, side) * .85f + side * .5f).normalized * (wide + radius * 1.25f) + up * (radius * .35f);
            spot = new FinaleSpot(heart, centre, foot, muzzle, deck, up, side, radius, bore, wide);
        }

        private float Reach(Vector3 from, Vector3 to) => ShotParts.Reach(mining ? mining.Planet : null, from, to);
        private Vector3 Clear(Vector3 look, Vector3 eye, float skip) => ShotParts.Clear(mining ? mining.Planet : null, look, eye, skip);

        // ------------------------------------------------------------------ posing

        private static float Smooth(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3 - 2 * t);
        }

        private void Pose(float seconds)
        {
            var phase = sequence.Phase;
            // The heart has left its chamber: the dark sphere covers the voxels it was made of.
            if (onHeart && !aftermath && phase == FinalePhase.Swallow && sequence.PhaseProgress > FinaleStage.LooseAt) SetAftermath(true);
            var cannon = mining.Elevator;
            if (cannon) cannon.DriveShot(ShotProfile.Heart, phase == FinalePhase.Fade ? -1 : sequence.FiringAge);
            Vector3 eye = view ? view.transform.position : spot.Deck;
            stage.Show(sequence, spot, eye, seconds);
            PlaceCamera(phase, sequence.PhaseProgress);
            ShowSky(phase, sequence.PhaseProgress);
            ShowOverlay(phase, sequence.PhaseProgress);
            voice.Update(sequence);
        }

        /// <summary>
        /// The shots of the scene: close to the heart, round the platform while it is torn loose, on the deck while it
        /// climbs the barrel, down into the glowing muzzle, from the ground under the overloading cannon, wide for the shot,
        /// behind the heart into space, from the side with the planet below the burst, back under the cannon for the wave.
        /// </summary>
        private void PlaceCamera(FinalePhase phase, float t)
        {
            if (!view) return;
            Vector3 up = spot.Up, side = spot.Side, other = spot.Other, eye, look, hint = up;
            float radius = spot.Radius, shake = 0;
            switch (phase)
            {
                case FinalePhase.Clamp:
                {
                    Vector3 way = ShotParts.Around(side, other, Mathf.Lerp(-.25f, .3f, Smooth(t)));
                    look = spot.Heart + up * radius * .75f;
                    eye = Clear(look, spot.Heart + way * radius * Mathf.Lerp(2.3f, 3.1f, t) + up * radius * Mathf.Lerp(.55f, 1.15f, t), radius * 1.6f);
                    shake = .04f + .08f * t;
                    break;
                }
                case FinalePhase.Swallow when t < FinaleStage.InsideAt:
                {
                    float u = t / FinaleStage.InsideAt;
                    Vector3 way = ShotParts.Around(side, other, Mathf.Lerp(-.55f, .2f, u));
                    look = Vector3.Lerp(spot.Heart, spot.Foot, .35f + .4f * Smooth(u)) + up * 6;
                    eye = Clear(look, look + way * (radius * 1.2f + Mathf.Lerp(62, 48, u)) + up * Mathf.Lerp(6, 20, u), radius * 1.6f);
                    shake = .12f + .35f * u;
                    break;
                }
                case FinalePhase.Swallow:
                {
                    // On the deck: the light climbs the barrel.
                    float u = (t - FinaleStage.InsideAt) / (1 - FinaleStage.InsideAt);
                    eye = spot.Deck + ShotParts.Around(side, other, .6f) * spot.DeckRadius * 1.35f + up * 3;
                    look = Vector3.Lerp(spot.Foot, spot.Muzzle, .15f + .75f * Smooth(u));
                    shake = .22f;
                    break;
                }
                case FinalePhase.Overload when t < .42f:
                {
                    float u = t / .42f;
                    Vector3 way = ShotParts.Around(side, other, Mathf.Lerp(-.8f, .5f, u));
                    look = spot.Muzzle - up * spot.Bore * .3f;
                    eye = spot.Muzzle + way * spot.Bore * Mathf.Lerp(5.5f, 4, u) + up * spot.Bore * Mathf.Lerp(3.4f, 2.4f, u);
                    shake = .05f + .1f * u;
                    break;
                }
                case FinalePhase.Overload:
                {
                    float u = (t - .42f) / .58f;
                    look = Vector3.Lerp(spot.Foot, spot.Muzzle, .62f);
                    eye = Clear(look, spot.Deck + side * Mathf.Lerp(98, 78, Smooth(u)) + other * 34 + up * 3, 12);
                    shake = .1f + .45f * u * u;
                    break;
                }
                case FinalePhase.Shot:
                {
                    float since = sequence.SinceShot, back = 1 - Mathf.Exp(-since * 2.2f);
                    look = spot.Muzzle + up * Mathf.Lerp(-22, Mathf.Min(FinaleStage.HeightAt(since) * .7f, 130), Smooth(since / 2.4f));
                    eye = Clear(spot.Muzzle, spot.Deck + side * Mathf.Lerp(100, 165, back) + other * 34 + up * Mathf.Lerp(3, 22, back), 12);
                    shake = 1.5f * Mathf.Exp(-since * 1.1f);
                    break;
                }
                case FinalePhase.Flight:
                {
                    // From below it swings round and above: at the end the planet hangs behind the heart.
                    float swing = Mathf.Lerp(-.75f, 1.0f, Smooth(t / .85f)), away = Mathf.Lerp(62, 118, Smooth(t));
                    eye = stage.HeartAt + (side * Mathf.Cos(swing) + up * Mathf.Sin(swing)) * away;
                    look = stage.HeartAt - up * Mathf.Lerp(0, 24, Smooth((t - .4f) / .5f));
                    shake = .1f + .5f * Mathf.Clamp01(1 + sequence.SinceBurst / 1.2f);
                    break;
                }
                case FinalePhase.Explosion:
                {
                    Vector3 burst = spot.Burst, middle = Vector3.Lerp(spot.Centre, burst, .6f);
                    float span = Vector3.Distance(burst, spot.Centre);
                    Vector3 way = ShotParts.Around(side, other, .35f + .12f * t);
                    eye = middle + way * span * Mathf.Lerp(1.22f, 1.42f, Smooth(t)) + up * span * .1f;
                    look = middle;
                    shake = 9 * Mathf.Exp(-sequence.SinceBurst * 1.6f);
                    break;
                }
                default:
                {
                    float since = phase == FinalePhase.Shockwave ? t * FinaleSequence.ShockwaveSeconds : FinaleSequence.ShockwaveSeconds + t * FinaleSequence.FadeSeconds;
                    eye = Clear(spot.Muzzle, spot.Deck + side * 56 + up * (2 + since * .7f), 12);
                    float tilt = Mathf.Lerp(64, 48, Smooth((since - 1.5f) / 4)) * Mathf.Deg2Rad;
                    look = eye + (up * Mathf.Sin(tilt) - side * Mathf.Cos(tilt)) * 100;
                    float hit = since - FinaleStage.WaveArrives;
                    shake = hit < 0 ? .08f : 1.3f * Mathf.Exp(-hit * 1.3f);
                    break;
                }
            }
            if (UiMotion.Reduced) shake = Mathf.Min(shake, GentleShake * (phase == FinalePhase.Explosion ? 10 : 1));
            float now = (ShakeTime ?? Time.unscaledTime) * 11;
            eye += side * ((Mathf.PerlinNoise(now, .3f) - .5f) * 2 * shake) + up * ((Mathf.PerlinNoise(.7f, now) - .5f) * 2 * shake) +
                   other * ((Mathf.PerlinNoise(now, 5.1f) - .5f) * 2 * shake);
            Vector3 direction = look - eye;
            if (direction.sqrMagnitude < 1e-4f) direction = -side;
            if (Mathf.Abs(Vector3.Dot(direction.normalized, hint)) > .985f) hint = side;
            view.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(direction, hint));
        }

        /// <summary>The sky darkens with the overload, is space during the flight, and comes back torn open with a ring of light.</summary>
        private void ShowSky(FinalePhase phase, float t)
        {
            float space = phase switch
            {
                FinalePhase.Clamp => 0,
                FinalePhase.Swallow => .25f * t,
                FinalePhase.Overload => .25f + .5f * Smooth(t),
                FinalePhase.Shot => .75f,
                FinalePhase.Flight or FinalePhase.Explosion => 1,
                FinalePhase.Shockwave => Mathf.Lerp(.85f, .45f, t),
                _ => .45f
            };
            float ring = 0, glow = 0, light = 0, hole = 0, gentle = UiMotion.Reduced ? .25f : 1;
            Vector3 eye = view ? view.transform.position : spot.Deck;
            if (phase == FinalePhase.Shot) light = .8f * Mathf.Exp(-sequence.SinceShot * 2.5f) * gentle;
            else if (phase == FinalePhase.Explosion) light = .5f * Mathf.Exp(-sequence.SinceBurst * 3) * gentle;
            else if (phase == FinalePhase.Shockwave)
            {
                float since = t * FinaleSequence.ShockwaveSeconds;
                ring = since / FinaleStage.WaveArrives * .9f;
                glow = 2.2f * Mathf.Exp(-Mathf.Max(0, since - FinaleStage.WaveArrives * .8f) * 1.6f);
                light = .3f * Mathf.Exp(-Mathf.Abs(since - FinaleStage.WaveArrives) * 3) * gentle;
                hole = .5f;
            }
            else if (phase == FinalePhase.Fade) hole = .5f;
            ShotSky.Show(spot.Burst - eye, hole, ring, glow, light, space, new Color(1, .74f, .5f));
            PlanetAtmosphere.SetHazeThinning(Mathf.Lerp(1, SpaceHaze, phase == FinalePhase.Shot ? 1 : space));
        }

        /// <summary>Overlay: letterbox slides in, captions per phase, flash and fade.</summary>
        private void ShowOverlay(FinalePhase phase, float t)
        {
            float bars = Smooth(sequence.TotalElapsed / .8f) * 86;
            topBar.sizeDelta = new Vector2(0, bars);
            bottomBar.sizeDelta = new Vector2(0, bars);
            fade.color = FrameKit.Fade(Color.black, (byte)(phase == FinalePhase.Fade ? Smooth(t) * 255 : 0));
            float shot = phase == FinalePhase.Shot ? Mathf.Exp(-sequence.SinceShot * 5) : 0;
            float burst = phase == FinalePhase.Explosion ? Mathf.Exp(-sequence.SinceBurst * 3.2f) : 0;
            float white = Mathf.Max(.7f * shot, burst) * (UiMotion.Reduced ? .3f : 1);
            flash.color = FrameKit.Fade(UiKit.Paper, (byte)(255 * Mathf.Clamp01(white)));
            if (captionPhase == phase && captionLanguage == Localization.Revision) return;
            captionPhase = phase;
            captionLanguage = Localization.Revision;
            caption.text = phase switch
            {
                FinalePhase.Clamp => Localization.Text("finale.clamp"),
                FinalePhase.Swallow => Localization.Text("finale.swallow"),
                FinalePhase.Overload => Localization.Text("finale.overload"),
                FinalePhase.Shot => Localization.Text("finale.shot"),
                FinalePhase.Flight => Localization.Text("finale.flight"),
                FinalePhase.Explosion => Localization.Text("finale.explosion"),
                FinalePhase.Shockwave => Localization.Text("finale.shockwave"),
                _ => string.Empty,
            };
            skipHint.text = UiText.Keys(Localization.Format("frame.skip", InputHints.Raw(GuideKey.Pause)));
        }

        // ------------------------------------------------------------------ start and end

        private void Finish()
        {
            Playing = false;
            EndRun();
            // A finished expedition keeps its empty chamber, whoever tests the scene afterwards.
            SetAftermath(!rehearsal || mining.FinaleDone);
            // The black picture fades out over the ending screen.
            overlayFade = 1;
            fade.color = Color.black;
            flash.color = Color.clear;
            topBar.sizeDelta = bottomBar.sizeDelta = Vector2.zero;
            caption.text = skipHint.text = string.Empty;
            mining.ShowEnding();
        }

        /// <summary>Gives back camera, cannon, sky and haze, and takes the stage away.</summary>
        private void EndRun()
        {
            RestoreCamera();
            if (mining && mining.Elevator) mining.Elevator.DriveShot(ShotProfile.Heart, -1);
            ShotSky.Clear();
            PlanetAtmosphere.SetHazeThinning(mining && mining.Location == Station.CrewLocation.Station ? .2f : 1);
            voice?.End();
            if (focus) VoxelPlanet.RemoveFocus(focus);
            if (stage) Destroy(stage.gameObject);
            stage = null;
            focus = null;
        }

        private void FadeOverlayOut()
        {
            overlayFade -= Time.unscaledDeltaTime / 1.2f;
            if (overlayFade <= 0) { overlay.SetActive(false); return; }
            fade.color = FrameKit.Fade(Color.black, (byte)(Mathf.Clamp01(overlayFade) * 255));
        }

        /// <summary>Cleans up if the scene ends mid-cutscene (scene unload, test teardown).</summary>
        private void OnDestroy()
        {
            if (Playing) EndRun();
            voice?.Dispose();
            if (aftermath) Destroy(aftermath.gameObject);
            if (overlay) Destroy(overlay);
            if (voidMaterial) Destroy(voidMaterial);
            if (sphereMesh) Destroy(sphereMesh);
        }

        private void BorrowCamera()
        {
            view = mining.View;
            if (!view) return;
            // A running shake would leave its offset in the pose that is put back.
            ViewShake.Restore();
            viewLocalPosition = view.transform.localPosition;
            viewLocalRotation = view.transform.localRotation;
            viewFar = view.farClipPlane;
            view.farClipPlane = Mathf.Max(viewFar, FarPlane);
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
        /// The empty heart chamber after the shot: a dark sphere just over the voxel heart (which stays in the terrain
        /// data and is indestructible). Shown after the finale and when a finished expedition is loaded.
        /// </summary>
        public void SetAftermath(bool present)
        {
            // #532: the anchor of the cannon's shaft grips the heart and goes with it.
            var shaft = mining && mining.Elevator ? mining.Elevator.Shaft : null;
            if (shaft != null) shaft.FootShown = !present;
            if (!present)
            {
                if (aftermath) Destroy(aftermath.gameObject);
                aftermath = null;
                return;
            }
            if (aftermath || mining == null || mining.Planet == null) return;
            if (!sphereMesh) sphereMesh = ShotParts.Ball();
            if (!voidMaterial)
            {
                voidMaterial = FieldProps.Finish();
                voidMaterial.name = "Leere Herzkammer";
                voidMaterial.SetColor(TintId, new Color(.02f, .02f, .035f));
                voidMaterial.SetFloat(GlowId, 0);
            }
            var planet = mining.Planet;
            // Beside the planet (not under it: the planet owns its chunk children), centred on the heart.
            var chamber = new GameObject("Leere Herzkammer", typeof(MeshFilter), typeof(MeshRenderer));
            aftermath = chamber.transform;
            aftermath.SetParent(planet.transform.parent, false);
            chamber.GetComponent<MeshFilter>().sharedMesh = sphereMesh;
            var renderer = chamber.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = voidMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            aftermath.SetPositionAndRotation(planet.transform.position, planet.transform.rotation);
            aftermath.localScale = Vector3.one * (HeartRadiusOf(planet) * (1 + (FinaleStage.CoverScale - 1) * .5f));
        }

        /// <summary>Heart radius of this planet (small test planets get a smaller heart, see EarthPlanetField).</summary>
        private static float HeartRadiusOf(VoxelPlanet planet) =>
            planet.Earth != null && planet.Earth.PlanetHeartRadius > 0 ? planet.Earth.PlanetHeartRadius : EarthPlanetField.HeartRadius;

        public bool AftermathShown => aftermath;

        private void BuildStage()
        {
            stage = new GameObject("Finale").AddComponent<FinaleStage>();
            stage.transform.SetParent(mining.Planet.transform.parent, false);
            stage.transform.position = spot.Heart;
            stage.Prepare();
            // Streams the chunks round the cannon while the camera is far out in space (the centre itself counts as unplaced).
            focus = new GameObject("Finale-Fokus").transform;
            focus.SetParent(stage.transform, false);
            focus.position = spot.Deck + spot.Up * 6;
            VoxelPlanet.AddFocus(focus);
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
