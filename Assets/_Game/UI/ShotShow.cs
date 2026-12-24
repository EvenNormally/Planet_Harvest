using System.Collections.Generic;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// The reward for a large stage beyond the effects at the cannon: from <see cref="ShotProfile.CameraCut"/> on a short
    /// camera cut to the muzzle, further rounds of cheering on the station, and for the largest shots a banner with the
    /// numbers of the stage. Everything runs on this machine only, from the replicated shot.
    ///
    /// The cut replaces the picture, not the player: the view is moved in LateUpdate (before vegetation and shake follow
    /// it) and put back as soon as it is rendered, so movement, tools and network see the true pose all the time. It never
    /// starts while the player is moving, riding, building or in a menu, any key ends it, and it is off with "reduce
    /// motion" or the setting <see cref="Core.GameSettings.shotCamera"/>.
    /// </summary>
    [DefaultExecutionOrder(150)]
    public sealed class ShotShow : MonoBehaviour
    {
        /// <summary>The setting (UI/SettingsPanel).</summary>
        public static bool CameraOn { get; set; } = true;

        /// <summary>The cut begins this long before the shot (s) and only within this distance of the cannon (m).</summary>
        public const float Lead = 1, CutReach = 260;
        /// <summary>The largest shots end their cut with a wide picture of this length (s).</summary>
        public const float WideSeconds = 2.7f;
        private const float CheerPause = 2.6f, BannerSeconds = 6, Slow = 2.5f;

        private EarthMining mining;
        private EarthElevator cannon;
        private Camera view;
        private bool cutting, spent, moved;
        private Vector3 truePosition, lastPosition;
        private Quaternion trueRotation;
        private float speed, seenAge = -1;
        private Vector3 side, other;
        private readonly List<Renderer> hidden = new List<Renderer>();

        private int cheers;
        private float nextCheer;

        private GameObject overlay;
        private CanvasGroup banner;
        private TextMeshProUGUI title, volume, credits;
        private CountUp volumeCount, creditCount;
        private float bannerAge = -1;

        /// <summary>The picture is taken from the cannon right now.</summary>
        public bool Cutting => cutting;
        public bool BannerShown => bannerAge >= 0;

        public void Initialize(EarthMining owner)
        {
            mining = owner;
            cannon = owner.Elevator;
            cannon.ShotArrived += Arrived;
            RenderPipelineManager.endCameraRendering += Rendered;
            BuildBanner();
        }

        private void OnDestroy()
        {
            RenderPipelineManager.endCameraRendering -= Rendered;
            if (cannon) cannon.ShotArrived -= Arrived;
            EndCut();
            if (overlay) Destroy(overlay);
        }

        // ------------------------------------------------------------------ camera cut

        /// <summary>
        /// Whether a cut may start or go on: a shot large enough at the right moment, and a player who has nothing to lose
        /// by looking away. Pure, for tests.
        /// </summary>
        public static bool Wanted(in ShotProfile shot, float since, bool cameraOn, bool reduced, bool free, float distance) =>
            cameraOn && !reduced && free && distance <= CutReach && shot.CutSeconds > 0 && since >= -Lead && since < shot.CutSeconds;

        private void Update()
        {
            // Nothing was rendered since the last cut picture (window hidden): the true pose comes back here.
            PutBack();
            if (cheers > 0 && Time.unscaledTime >= nextCheer)
            {
                cheers--;
                nextCheer = Time.unscaledTime + CheerPause;
                if (mining.Hub) mining.Hub.Cheer();
            }
            ShowBanner();
        }

        private void LateUpdate()
        {
            view = mining ? mining.View : null;
            if (!view || !cannon) return;
            Vector3 at = view.transform.position;
            if (Time.deltaTime > 0) speed = Mathf.Lerp(speed, (at - lastPosition).magnitude / Time.deltaTime, .3f);
            lastPosition = at;
            var frame = cannon.Firing;
            if (!frame.Active || frame.Age < seenAge) spent = false;
            seenAge = frame.Active ? frame.Age : -1;
            bool free = mining.Menu == FieldMenu.Closed && mining.Location == Station.CrewLocation.Planet && mining.Riding == null &&
                        !(mining.Finale && mining.Finale.Playing) && (!mining.Planner || mining.Planner.Active == BuildChoice.None) && !Touched();
            bool wanted = frame.Active && !spent && Wanted(cannon.Shot, frame.Since, CameraOn, UiMotion.Reduced, free,
                Vector3.Distance(at, cannon.MuzzlePoint));
            if (cutting && !wanted)
            {
                // Whoever took over keeps the picture for the rest of this shot.
                spent = true;
                EndCut();
            }
            // It only starts at the beginning, and never under a player who walks or falls.
            else if (!cutting && wanted && frame.Since < 0 && speed < Slow) BeginCut();
            if (cutting) Pose(frame.Since);
        }

        /// <summary>Any key, button or stick: the player wants the view back.</summary>
        private static bool Touched()
        {
            var keys = Keyboard.current;
            if (keys != null && keys.anyKey.isPressed) return true;
            var mouse = Mouse.current;
            if (mouse != null && (mouse.leftButton.isPressed || mouse.rightButton.isPressed || mouse.middleButton.isPressed)) return true;
            var pad = Gamepad.current;
            return pad != null && (pad.leftStick.ReadValue().sqrMagnitude > .1f || pad.rightStick.ReadValue().sqrMagnitude > .1f ||
                                   pad.buttonSouth.isPressed || pad.buttonEast.isPressed || pad.buttonWest.isPressed || pad.buttonNorth.isPressed ||
                                   pad.rightTrigger.isPressed || pad.leftTrigger.isPressed || pad.startButton.isPressed);
        }

        private void BeginCut()
        {
            cutting = true;
            // From the player's side of the cannon, so the picture stays easy to read.
            Vector3 up = cannon.transform.up;
            side = Vector3.ProjectOnPlane(view.transform.position - cannon.transform.position, up);
            side = side.sqrMagnitude > 1 ? side.normalized : Vector3.Cross(up, cannon.transform.right).normalized;
            other = Vector3.Cross(up, side);
            hidden.Clear();
            if (mining.Equipment) mining.Equipment.GetComponentsInChildren(true, hidden);
            foreach (var part in hidden) if (part) part.forceRenderingOff = true;
        }

        private void EndCut()
        {
            PutBack();
            if (!cutting) return;
            cutting = false;
            if (cannon && cannon.Blast) cannon.Blast.Viewer = null;
            foreach (var part in hidden) if (part) part.forceRenderingOff = false;
            hidden.Clear();
        }

        /// <summary>First close to the muzzle, far enough for the fire of this size; the largest shots end wide.</summary>
        private void Pose(float since)
        {
            var shot = cannon.Shot;
            Vector3 up = cannon.transform.up, muzzle = cannon.MuzzlePoint, eye, look;
            float bore = cannon.Rig != null ? cannon.Rig.MuzzleRadius : 3, end = shot.CutSeconds;
            if (shot.Grade >= ShotProfile.Spectacle && since > end - WideSeconds)
            {
                float u = 1 - (end - since) / WideSeconds;
                eye = cannon.transform.position + (side * .8f + other * .6f) * Mathf.Lerp(190, 215, u) + up * 26;
                look = muzzle + up * Mathf.Lerp(40, 80, u);
            }
            else
            {
                float u = Mathf.Clamp01((since + Lead) / (end + Lead)), away = bore * (4 + 6.5f * shot.Size);
                // Below the ring of smoke that rolls off the muzzle (it grows with the shot), looking up at the fire.
                eye = muzzle + (side * .82f - other * .57f) * away * Mathf.Lerp(.92f, 1.08f, u) - up * (bore * 1.5f + 7 * shot.Size);
                look = muzzle + up * bore * (since < 0 ? 0 : 3.2f * shot.Size * Mathf.Clamp01(since * 2));
            }
            eye = ShotParts.Clear(mining.Planet, muzzle, eye, bore * 3);
            var t = view.transform;
            truePosition = ViewShake.RestOf(t);
            trueRotation = t.localRotation;
            moved = true;
            t.SetPositionAndRotation(eye, Quaternion.LookRotation(look - eye, up));
            cannon.Blast.Viewer = eye;
        }

        private void Rendered(ScriptableRenderContext context, Camera camera)
        {
            if (moved && camera == view) PutBack();
        }

        private void PutBack()
        {
            if (!moved) return;
            moved = false;
            if (!view) return;
            view.transform.localPosition = truePosition;
            view.transform.localRotation = trueRotation;
        }

        // ------------------------------------------------------------------ arrival

        private void Arrived()
        {
            var shot = cannon.Shot;
            cheers = shot.ExtraCheers;
            // The hub cheers once by itself for every finished stage.
            nextCheer = Time.unscaledTime + (cannon.Staged ? 0 : CheerPause);
            if (shot.Grade < ShotProfile.Spectacle) return;
            var freight = cannon.Freight;
            bool real = !cannon.Staged;
            long metres = real ? shot.Volume / HarvestInventory.CubicMetre : 0;
            title.text = real ? Localization.Format("shot.bannerTitle", freight.CompletedContracts) : Localization.Text("shot.bannerTest");
            volume.gameObject.SetActive(metres > 0);
            credits.gameObject.SetActive(real && freight.LastArrival.credits > 0);
            overlay.SetActive(true);
            bannerAge = 0;
            banner.alpha = 0;
            if (metres > 0)
            {
                volumeCount.Set(0, Localization.Text("shot.bannerVolume"));
                volumeCount.Set(metres, Localization.Text("shot.bannerVolume"));
            }
            if (!credits.gameObject.activeSelf) return;
            creditCount.Set(0, Localization.Text("shot.bannerCredits"));
            creditCount.Set(freight.LastArrival.credits, Localization.Text("shot.bannerCredits"));
        }

        private void ShowBanner()
        {
            if (bannerAge < 0) return;
            bannerAge += Time.unscaledDeltaTime;
            bool open = mining.Menu == FieldMenu.Closed;
            if (bannerAge >= BannerSeconds)
            {
                bannerAge = -1;
                overlay.SetActive(false);
                return;
            }
            float show = Mathf.Clamp01(bannerAge / .35f) * Mathf.Clamp01((BannerSeconds - bannerAge) / .8f);
            banner.alpha = open ? show : 0;
            float land = UiMotion.Reduced ? 1 : 1 + .25f * Mathf.Pow(1 - Mathf.Clamp01(bannerAge / .4f), 3);
            banner.transform.localScale = new Vector3(land, land, 1);
        }

        private void BuildBanner()
        {
            overlay = new GameObject("Schuss-Banner", typeof(RectTransform), typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler));
            overlay.transform.SetParent(transform, false);
            var canvas = overlay.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 40;
            var scaler = overlay.GetComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = 1;
            const float width = 620, height = 150;
            var plate = UiKit.Panel((RectTransform)overlay.transform, "Banner", new Vector2(width, height), UiKit.Deep);
            plate.anchorMin = plate.anchorMax = new Vector2(.5f, .5f);
            plate.pivot = new Vector2(.5f, .5f);
            plate.anchoredPosition = new Vector2(0, 150);
            // UiKit.Panel brings its own group.
            if (!plate.TryGetComponent(out banner)) banner = plate.gameObject.AddComponent<CanvasGroup>();
            banner.blocksRaycasts = banner.interactable = false;
            var font = UiKit.Font;
            title = UiKit.Label(plate, font, 16, 16, width - 32, 50, 38, UiKit.Orange, TextRole.Title, true, TextAlignmentOptions.Center);
            volume = UiKit.Label(plate, font, 16, 70, width - 32, 32, 22, UiKit.Paper, TextRole.Value, true, TextAlignmentOptions.Center);
            credits = UiKit.Label(plate, font, 16, 104, width - 32, 30, 20, UiKit.Mint, TextRole.Value, true, TextAlignmentOptions.Center);
            volumeCount = volume.gameObject.AddComponent<CountUp>();
            creditCount = credits.gameObject.AddComponent<CountUp>();
            overlay.SetActive(false);
        }
    }
}
