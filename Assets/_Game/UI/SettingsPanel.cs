using System.IO;
using PlanetHarvest.Audio;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// F10 settings: volume, graphics quality, UI scale, language, reduced motion, shot camera and rebinding of the interact action.
    /// Changes apply at once and are stored in settings.json beside the save games.
    /// Stepped values show a segment bar under their text, switches are one tile whose light strip is on or off, the
    /// language is a pair of tiles with the chosen one lit.
    /// </summary>
    public sealed class SettingsPanel : MonoBehaviour
    {
        private static readonly Vector2 ReferenceResolution = new Vector2(1280, 720);
        private EarthMining mining;
        private RadialPlayer player;
        private TMP_FontAsset font;
        private RectTransform panel;
        private const float Width = 520, Side = 22, Inner = Width - 2 * Side, ControlX = 232, ControlW = Width - Side - ControlX,
            FirstRow = 58, RowStep = 38, RowHeight = 34, StepW = 40, RebindW = 262;
        /// <summary>How much lower everything below the rows sits than under eight rows of 40; twelve rows of 38 just fit 720 lines unscaled.</summary>
        private const float Lower = 12 * RowStep - 8 * 40;
        private const int VolumeSteps = 10;
        private const float ScaleStep = .125f;

        private sealed class Step
        {
            public TextMeshProUGUI Name, Value;
            public Glide Gauge;
        }

        private sealed class Switch
        {
            public TextMeshProUGUI Name, Label;
            public Button Button;
        }

        private TextMeshProUGUI title, languageName, rebind, reset, close, hint, shader;
        private Step volume, quality, scale, autosave, frame, floraReach, floraPreload, buildings;
        private Switch bloom, motion, shotCamera, german, english;
        private RectTransform rebindKey;
        private int hints = -1;
        private InputActionRebindingExtensions.RebindingOperation rebinding;
        public GameSettings Settings { get; private set; }
        public string SettingsPath => Path.Combine(Application.isBatchMode ? Application.temporaryCachePath : Application.persistentDataPath, "settings.json");

        public void Initialize(EarthMining owner, RectTransform screen, TMP_FontAsset typeface)
        {
            mining = owner;
            player = owner.GetComponent<RadialPlayer>();
            font = typeface;
            Settings = GameSettings.Load(SettingsPath, QualitySettings.names.Length);
            Build(screen);
            Apply(false);
        }

        private void Build(RectTransform screen)
        {
            panel = UiKit.Panel(screen, "Einstellungen", new Vector2(Width, 552 + Lower), UiKit.Deep);
            panel.gameObject.AddComponent<FitToScreen>();
            UiKit.Raster(panel);
            title = UiKit.Label(panel, font, Side, 14, Inner, 36, 26, UiKit.Paper, TextRole.Title, true);
            volume = Stepper(0, VolumeSteps, () => Change(ref Settings.masterVolume, -.1f, 0, 1), () => Change(ref Settings.masterVolume, .1f, 0, 1));
            quality = Stepper(1, QualitySettings.names.Length, () => StepQuality(-1), () => StepQuality(1));
            scale = Stepper(2, Mathf.RoundToInt((GameSettings.MaxUiScale - GameSettings.MinUiScale) / ScaleStep) + 1,
                () => Change(ref Settings.uiScale, -ScaleStep, GameSettings.MinUiScale, GameSettings.MaxUiScale),
                () => Change(ref Settings.uiScale, ScaleStep, GameSettings.MinUiScale, GameSettings.MaxUiScale));
            languageName = RowName(3);
            const float half = (ControlW - 8) / 2;
            german = Toggle(3, ControlX, half, () => { if (Settings.language != GameLanguage.German) ToggleLanguage(); }, ButtonVoice.Tab);
            english = Toggle(3, ControlX + half + 8, half, () => { if (Settings.language != GameLanguage.English) ToggleLanguage(); }, ButtonVoice.Tab);
            bloom = Toggle(4, ControlX, ControlW, ToggleBloom);
            bloom.Name = RowName(4);
            autosave = Stepper(5, AutosavePolicy.Choices.Length - 1, () => StepAutosave(-1), () => StepAutosave(1));
            frame = Stepper(6, FramePacing.Choices.Length, () => StepFrameLimit(-1), () => StepFrameLimit(1));
            // Calm UI: values jump instead of gliding, nothing pulses (UiMotion.Reduced).
            motion = Toggle(7, ControlX, ControlW, ToggleMotion);
            motion.Name = RowName(7);
            // Vegetation: drawing range and how much of it stays in memory (Planets/Flora/FloraRange.cs).
            floraReach = Stepper(8, Planets.Flora.FloraRange.Count, () => StepFloraReach(-1), () => StepFloraReach(1));
            floraPreload = Stepper(9, 3, () => StepFloraPreload(-1), () => StepFloraPreload(1));
            // Camera cut to the cannon for large stages (UI/ShotShow).
            shotCamera = Toggle(10, ControlX, ControlW, ToggleShotCamera);
            shotCamera.Name = RowName(10);
            // Colour palette of the buildings, only on this screen (Art/BuildingPalette.cs).
            buildings = Stepper(11, Art.BuildingPalette.Count, () => StepBuildingColours(-1), () => StepBuildingColours(1));
            UiGauges.Seam(panel, Side, 383 + Lower, Inner).name = "Trenner";
            // Grafik > Shader: the live panel for the stylised look (UI/ShaderPanel.cs).
            shader = FrameKit.Tile(panel, Side, 392 + Lower, Inner, 36, 15, Icon.ActScan, () => mining.OpenMenu(FieldMenu.Shader)).label;
            rebind = FrameKit.Tile(panel, Side, 434 + Lower, RebindW, 36, 14, Icon.ActLink, StartRebind).label;
            // Wraps: a long key name takes room from the caption.
            UiText.Apply(rebind, TextRole.Hint, 14);
            rebindKey = UiGauges.KeyCap((RectTransform)rebind.transform.parent, "Tastenkappe", RebindW - 32, 8);
            reset = FrameKit.Tile(panel, Side + RebindW + 8, 434 + Lower, Inner - RebindW - 8, 36, 14, Icon.ActRotate, ResetBindings).label;
            close = FrameKit.Tile(panel, Side, 476 + Lower, Inner, 36, 15, Icon.StateCross, () => mining.CloseMenu(), ButtonVoice.Back).label;
            hint = UiKit.Label(panel, font, Side, 518 + Lower, Inner, 24, 13, UiKit.Muted, TextRole.Hint);
            panel.gameObject.SetActive(false);
        }

        private TextMeshProUGUI RowName(int row) =>
            UiKit.Label(panel, font, Side, FirstRow + row * RowStep, ControlX - Side - 8, RowHeight, 16, UiKit.Paper, TextRole.Body);

        /// <summary>Row with − and + around the value and a segment bar that shows its place in the range.</summary>
        private Step Stepper(int row, int segments, UnityEngine.Events.UnityAction minus, UnityEngine.Events.UnityAction plus)
        {
            float y = FirstRow + row * RowStep;
            const float valueX = ControlX + StepW + 6, valueW = ControlW - 2 * (StepW + 6);
            var step = new Step { Name = RowName(row) };
            ScreenKit.Pill(panel, ControlX, y, StepW, RowHeight, 17, minus, ButtonVoice.Step).label.text = "−";
            step.Value = UiKit.Label(panel, font, valueX, y, valueW, 23, 15, UiKit.Paper, TextRole.Value, true, TextAlignmentOptions.Center);
            step.Gauge = UiGauges.Segments(panel, "Stufen", valueX + 8, y + 25, valueW - 16, 7, segments, UiKit.Orange);
            ScreenKit.Pill(panel, ControlX + ControlW - StepW, y, StepW, RowHeight, 17, plus, ButtonVoice.Step).label.text = "+";
            return step;
        }

        private Switch Toggle(int row, float x, float w, UnityEngine.Events.UnityAction action, ButtonVoice voice = ButtonVoice.None)
        {
            var (button, label) = ScreenKit.Pill(panel, x, FirstRow + row * RowStep, w, RowHeight, 15, action, voice);
            return new Switch { Button = button, Label = label };
        }

        private void Change(ref float value, float step, float min, float max)
        {
            value = Mathf.Clamp(Mathf.Round((value + step) * 1000) / 1000, min, max);
            Apply(true);
        }

        private void StepQuality(int step)
        {
            int count = QualitySettings.names.Length;
            int current = Settings.quality < 0 ? QualitySettings.GetQualityLevel() : Settings.quality;
            Settings.quality = Mathf.Clamp(current + step, 0, count - 1);
            Apply(true);
        }

        public void ToggleLanguage()
        {
            Settings.language = Settings.language == GameLanguage.German ? GameLanguage.English : GameLanguage.German;
            Apply(true);
        }

        public void ToggleBloom()
        {
            Settings.bloom = !Settings.bloom;
            UiSound.Toggle(Settings.bloom);
            Apply(true);
        }

        public void ToggleMotion()
        {
            Settings.reduceMotion = !Settings.reduceMotion;
            UiSound.Toggle(Settings.reduceMotion);
            Apply(true);
        }

        public void ToggleShotCamera()
        {
            Settings.shotCamera = !Settings.shotCamera;
            UiSound.Toggle(Settings.shotCamera);
            Apply(true);
        }

        /// <summary>Steps the autosave interval through off / 5 / 10 / 15 minutes (B-11).</summary>
        public void StepAutosave(int direction)
        {
            Settings.autosaveMinutes = AutosavePolicy.Step(Settings.autosaveMinutes, direction);
            Apply(true);
        }

        /// <summary>Steps the frame rate through VSync / 30 / 60 / 120 / 144 / unlimited (<see cref="FramePacing"/>).</summary>
        public void StepFrameLimit(int direction)
        {
            Settings.frameLimit = FramePacing.Step(Settings.frameLimit, direction);
            Apply(true);
        }

        /// <summary>Steps the drawing range of the vegetation (low / medium / high).</summary>
        public void StepFloraReach(int direction)
        {
            Settings.floraReach = Planets.Flora.FloraQuality.Sanitize(Settings.floraReach + direction);
            Apply(true);
        }

        /// <summary>Steps how much of the vegetation stays in memory (off / around / whole planet).</summary>
        public void StepFloraPreload(int direction)
        {
            Settings.floraPreload = Planets.Flora.FloraQuality.Sanitize(Settings.floraPreload + direction);
            Apply(true);
        }

        /// <summary>Steps the colour palette of the buildings (<see cref="Art.BuildingPalette"/>), wrapping around.</summary>
        public void StepBuildingColours(int direction)
        {
            Settings.buildingColours = Art.BuildingPalette.Step(Settings.buildingColours, direction);
            Apply(true);
        }

        private void StartRebind()
        {
            var action = player.Actions?.FindAction("Player/Interact");
            if (action == null || rebinding != null) return;
            action.Disable();
            rebind.text = Localization.Text("settings.rebindWait");
            rebinding = action.PerformInteractiveRebinding(0)
                .WithControlsExcluding("<Mouse>/position").WithControlsExcluding("<Mouse>/delta")
                .WithCancelingThrough("<Keyboard>/escape")
                .OnComplete(_ => FinishRebind(action)).OnCancel(_ => FinishRebind(action)).Start();
        }

        private void FinishRebind(InputAction action)
        {
            rebinding?.Dispose();
            rebinding = null;
            action.Enable();
            Settings.bindings = player.Actions.SaveBindingOverridesAsJson();
            // Key hints ("V · Bauplan öffnen") show the bound control: rebuild them after a rebind.
            InputHints.Invalidate();
            Apply(true);
        }

        private void ResetBindings()
        {
            player.Actions?.RemoveAllBindingOverrides();
            Settings.bindings = string.Empty;
            InputHints.Invalidate();
            Apply(true);
        }

        /// <summary>Applies all values to the running game and optionally stores them.</summary>
        public void Apply(bool save)
        {
            Settings.Sanitize(QualitySettings.names.Length);
            AudioListener.volume = Settings.masterVolume;
            if (Settings.quality >= 0 && Settings.quality != QualitySettings.GetQualityLevel())
                QualitySettings.SetQualityLevel(Settings.quality, true);
            // After the quality level, which brings its own VSync value.
            FramePacing.Apply(Settings.frameLimit);
            Localization.Language = Settings.language;
            Art.PostEffects.Apply(mining.View, Settings.bloom);
            UiMotion.Reduced = Settings.reduceMotion;
            ShotShow.CameraOn = Settings.shotCamera;
            Planets.Flora.FloraQuality.Reach = Settings.floraReach;
            Planets.Flora.FloraQuality.Preload = Settings.floraPreload;
            Art.BuildingPalette.Current = Settings.buildingColours;
            foreach (var scaler in mining.GetComponentsInChildren<CanvasScaler>(true))
                scaler.referenceResolution = ReferenceResolution / Settings.uiScale;
            if (player.Actions != null && !string.IsNullOrEmpty(Settings.bindings) && !save)
            {
                player.Actions.LoadBindingOverridesFromJson(Settings.bindings);
                InputHints.Invalidate();
            }
            Refresh();
            if (!save) return;
            try { Settings.Save(SettingsPath); }
            catch (IOException) { /* Settings stay active for this session. */ }
        }

        private void Refresh()
        {
            if (!panel) return;
            hints = InputHints.Revision;
            title.text = Localization.Text("settings.title");
            Show(volume, "settings.volume", $"{Settings.masterVolume * 100:F0} %", Settings.masterVolume);
            int level = Settings.quality < 0 ? QualitySettings.GetQualityLevel() : Settings.quality;
            Show(quality, "settings.quality", Settings.quality < 0 ? Localization.Text("settings.default") : QualitySettings.names[Settings.quality],
                (level + 1) / (float)Mathf.Max(1, QualitySettings.names.Length));
            float scales = (GameSettings.MaxUiScale - GameSettings.MinUiScale) / ScaleStep;
            Show(scale, "settings.uiScale", $"{Settings.uiScale * 100:F0} %",
                ((Settings.uiScale - GameSettings.MinUiScale) / ScaleStep + 1) / (scales + 1));
            languageName.text = Localization.Text("settings.language");
            Show(german, "frame.german", Settings.language == GameLanguage.German);
            Show(english, "frame.english", Settings.language == GameLanguage.English);
            bloom.Name.text = Localization.Text("settings.bloom");
            Show(bloom, Settings.bloom ? "settings.on" : "settings.off", Settings.bloom);
            Show(autosave, "settings.autosave", Settings.autosaveMinutes > 0
                ? Localization.Format("settings.autosaveMinutes", Settings.autosaveMinutes)
                : Localization.Text("settings.off"),
                System.Array.IndexOf(AutosavePolicy.Choices, Settings.autosaveMinutes) / (float)(AutosavePolicy.Choices.Length - 1));
            Show(frame, "settings.frameLimit", Settings.frameLimit == FramePacing.VSync ? Localization.Text("settings.frameVSync")
                : Settings.frameLimit == FramePacing.Unlimited ? Localization.Text("settings.frameUnlimited")
                : Localization.Format("settings.frameFps", Settings.frameLimit),
                (System.Array.IndexOf(FramePacing.Choices, Settings.frameLimit) + 1) / (float)FramePacing.Choices.Length);
            motion.Name.text = Localization.Text("settings.motion");
            Show(motion, Settings.reduceMotion ? "settings.on" : "settings.off", Settings.reduceMotion);
            shotCamera.Name.text = Localization.Text("settings.shotCamera");
            Show(shotCamera, Settings.shotCamera ? "settings.on" : "settings.off", Settings.shotCamera);
            Show(floraReach, "settings.floraReach", Localization.Text(ReachKeys[(int)Settings.floraReach]),
                ((int)Settings.floraReach + 1) / (float)Planets.Flora.FloraRange.Count);
            Show(floraPreload, "settings.floraPreload", Localization.Text(PreloadKeys[(int)Settings.floraPreload]), ((int)Settings.floraPreload + 1) / 3f);
            Show(buildings, "settings.buildingColours", Localization.Text(Art.BuildingPalette.NameKey(Settings.buildingColours)),
                ((int)Settings.buildingColours + 1) / (float)Art.BuildingPalette.Count);
            rebind.text = Localization.Text("settings.rebind");
            reset.text = Localization.Text("settings.reset");
            shader.text = Localization.Text("settings.shader");
            close.text = Localization.Text("settings.close");
            string back = "[" + InputHints.Raw(GuideKey.Pause) + "]", settings = InputHints.Raw(GuideKey.Settings);
            if (settings != InputHints.Unbound) back = "[" + settings + "]/" + back;
            hint.text = UiText.Keys(Localization.Format("frame.back", back));
            // Measured only while the label is awake; opening the panel refreshes again.
            if (!panel.gameObject.activeInHierarchy) return;
            float cap = UiGauges.SetKeyCap(rebindKey, InteractBinding());
            rebindKey.anchoredPosition = new Vector2(RebindW - cap - 12, -8);
            rebind.rectTransform.sizeDelta = new Vector2(RebindW - FrameKit.TextLeft - cap - 18, rebind.rectTransform.sizeDelta.y);
        }

        private static readonly string[] ReachKeys = { "settings.floraLow", "settings.floraMedium", "settings.floraHigh" };
        private static readonly string[] PreloadKeys = { "settings.preloadOff", "settings.preloadAround", "settings.preloadPlanet" };

        private static void Show(Step row, string key, string value, float share)
        {
            row.Name.text = Localization.Text(key);
            row.Value.text = value;
            row.Gauge.Set(share);
        }

        private static void Show(Switch tile, string key, bool on)
        {
            tile.Label.text = Localization.Text(key);
            ScreenKit.SetActive(tile.Button, tile.Label, on);
        }

        private string InteractBinding() => InputHints.Display(player.Actions?.FindAction("Player/Interact"), InputScheme.KeyboardMouse);

        private void LateUpdate()
        {
            bool open = mining && mining.Menu == FieldMenu.Settings;
            if (panel.gameObject.activeSelf != open)
            {
                panel.gameObject.SetActive(open);
                if (open) Refresh();
            }
            else if (open && rebinding == null && hints != InputHints.Revision) Refresh();
        }

        private void OnDestroy() => rebinding?.Dispose();
    }
}
