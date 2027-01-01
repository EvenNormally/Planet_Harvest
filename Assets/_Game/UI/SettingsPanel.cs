using System;
using System.Collections.Generic;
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
    /// F10 settings. In the window itself: volume, language, UI scale, graphics quality, frame rate, reduced motion. On its
    /// page "Erweitert": autosave, shot camera, colours of the buildings, bloom, vegetation, rebinding of the interact
    /// action and the shader panel. A value with several choices is a row that opens its list, a switch is a toggle.
    /// Changes apply at once and are stored in settings.json beside the save games.
    /// </summary>
    public sealed class SettingsPanel : MonoBehaviour
    {
        private static readonly Vector2 ReferenceResolution = new Vector2(1280, 720);
        private const float Width = 560, Inner = Width - 2 * CasingKit.Pad, ControlX = 222, ControlW = Inner - ControlX - 14,
            RowStep = CasingKit.Row + 6, PanePad = 10, KeyStep = CasingKit.KeyHeight + CasingKit.Gap, RebindW = 290;
        private const int MainRows = 6, AdvancedRows = 6;
        /// <summary>Height of the glass: its rows without the gap below the last one, and its edge above and below them.</summary>
        private const float MainPane = MainRows * RowStep - 6 + 2 * PanePad,
            AdvancedPane = MenuParts.HeadHeight + AdvancedRows * RowStep - 6 + 2 * PanePad;
        /// <summary>What a window needs around its body: head, gap below it, edge.</summary>
        private const float Around = CasingFrame.PlainHead + CasingKit.Gap + CasingKit.Pad;
        private static readonly Vector2 MainSize = new Vector2(Width, Around + MainPane + KeyStep),
            AdvancedSize = new Vector2(Width, Around + AdvancedPane + 2 * KeyStep);
        /// <summary>Positions of the volume slider: keyboard and gamepad move it by 5 %.</summary>
        private const int VolumeSteps = 20;
        private const float ScaleStep = .125f;
        /// <summary>Seconds the volume rests before it is stored: a drag must not write the file at every step.</summary>
        private const float StoreDelay = .5f;

        /// <summary>A toggle with its state in words beside it.</summary>
        private sealed class Flip
        {
            public CasingToggle Toggle;
            public TextMeshProUGUI State;
        }

        private EarthMining mining;
        private RadialPlayer player;
        private CasingWindow window;
        private RectTransform advancedPage;
        /// <summary>Texts that only change with the language, with their localization keys.</summary>
        private readonly List<(TextMeshProUGUI label, string key)> captions = new List<(TextMeshProUGUI, string)>();
        private Slider volume;
        private TextMeshProUGUI volumeValue;
        private CasingDropdown languages, scale, quality, frame, autosave, buildings, floraReach, floraPreload;
        private Flip motion, shotCamera, bloom;
        private CasingKey advanced, close, rebind, reset, shader;
        private int hints = -1, language = -1;
        /// <summary>When a changed volume is stored (unscaled time); below 0 = nothing waits.</summary>
        private float storeAt = -1;
        private InputActionRebindingExtensions.RebindingOperation rebinding;
        public GameSettings Settings { get; private set; }
        public string SettingsPath => Path.Combine(Application.isBatchMode ? Application.temporaryCachePath : Application.persistentDataPath, "settings.json");

        public void Initialize(EarthMining owner, RectTransform screen, TMP_FontAsset typeface)
        {
            mining = owner;
            player = owner.GetComponent<RadialPlayer>();
            Settings = GameSettings.Load(SettingsPath, QualitySettings.names.Length);
            Build(screen);
            Apply(false);
        }

        private void Build(RectTransform screen)
        {
            window = CasingFrame.Window(screen, "Einstellungen", MainSize, WindowPlace.Centre, () => mining.CloseMenu());
            window.PageChanged = PageChanged;
            var main = window.Main;
            var glass = CasingKit.Pane(main, "Glas", 0, 0, Inner, MainPane, false).rectTransform;

            float y = Row(glass, 0, PanePad, "settings.volume");
            volume = CasingControls.Slider(glass, "Einstellung:Lautstärke", ControlX, y + (CasingKit.Row - 24) / 2, ControlW - 68, 24, 0, VolumeSteps, true, SetVolume);
            volumeValue = CasingKit.Text(glass, "Lautstärkewert", ControlX + ControlW - 60, y, 60, CasingKit.Row, 16, CasingKit.Readout, TextRole.Value, true,
                TextAlignmentOptions.MidlineRight);

            languages = Choice(glass, "Einstellung:Sprache", Row(glass, 1, PanePad, "settings.language"), () => 2,
                i => Localization.Text(i == 0 ? "frame.german" : "frame.english"),
                () => Settings.language == GameLanguage.German ? 0 : 1,
                i => { if (i != (Settings.language == GameLanguage.German ? 0 : 1)) ToggleLanguage(); });

            scale = Choice(glass, "Einstellung:UI-Größe", Row(glass, 2, PanePad, "settings.uiScale"),
                () => Mathf.RoundToInt((GameSettings.MaxUiScale - GameSettings.MinUiScale) / ScaleStep) + 1,
                i => Percent(GameSettings.MinUiScale + i * ScaleStep),
                () => Mathf.RoundToInt((Settings.uiScale - GameSettings.MinUiScale) / ScaleStep),
                i => { Settings.uiScale = GameSettings.MinUiScale + i * ScaleStep; Apply(true); });

            quality = Choice(glass, "Einstellung:Grafik", Row(glass, 3, PanePad, "settings.quality"),
                () => QualitySettings.names.Length, i => QualitySettings.names[i],
                () => Settings.quality < 0 ? QualitySettings.GetQualityLevel() : Settings.quality,
                i => { Settings.quality = i; Apply(true); });

            // VSync / 30 / 60 / 120 / 144 / unlimited (Core/FramePacing.cs).
            frame = Choice(glass, "Einstellung:Bildrate", Row(glass, 4, PanePad, "settings.frameLimit"),
                () => FramePacing.Choices.Length, i => FrameText(FramePacing.Choices[i]),
                () => Array.IndexOf(FramePacing.Choices, Settings.frameLimit),
                i => { Settings.frameLimit = FramePacing.Choices[i]; Apply(true); });

            // Calm UI: values jump instead of gliding, nothing pulses (UiMotion.Reduced).
            motion = OnOff(glass, "Einstellung:Bewegung", Row(glass, 5, PanePad, "settings.motion"), ToggleMotion);

            const float half = (Inner - CasingKit.Gap) / 2;
            advanced = CasingControls.Key(main, "Einstellungen:Erweitert", 0, MainPane + CasingKit.Gap, half, CasingKit.KeyHeight, OpenAdvanced,
                KeyLook.Plain, ButtonVoice.Tab);
            MenuParts.Chevron(advanced, half);
            close = CasingControls.Key(main, "Einstellungen:Schließen", half + CasingKit.Gap, MainPane + CasingKit.Gap, half, CasingKit.KeyHeight,
                () => mining.CloseMenu(), KeyLook.Primary, ButtonVoice.Back);
            BuildAdvanced();
        }

        /// <summary>Page "Erweitert": what is set once and rarely again.</summary>
        private void BuildAdvanced()
        {
            advancedPage = window.AddPage("Erweitert");
            var glass = CasingKit.Pane(advancedPage, "Glas", 0, 0, Inner, AdvancedPane, false).rectTransform;
            captions.Add((MenuParts.PageHead(glass, "Erweitert:Zurück", Inner, CloseAdvanced), "settings.advanced"));
            const float top = MenuParts.HeadHeight + PanePad;

            // Off / 5 / 10 / 15 minutes (B-11).
            autosave = Choice(glass, "Einstellung:Autospeichern", Row(glass, 0, top, "settings.autosave"),
                () => AutosavePolicy.Choices.Length, i => AutosaveText(AutosavePolicy.Choices[i]),
                () => Array.IndexOf(AutosavePolicy.Choices, Settings.autosaveMinutes),
                i => { Settings.autosaveMinutes = AutosavePolicy.Choices[i]; Apply(true); });

            // Camera cut to the cannon for large stages (UI/ShotShow).
            shotCamera = OnOff(glass, "Einstellung:Schusskamera", Row(glass, 1, top, "settings.shotCamera"), ToggleShotCamera);

            // Colour palette of the buildings, only on this screen (Art/BuildingPalette.cs).
            buildings = Choice(glass, "Einstellung:Gebäudefarben", Row(glass, 2, top, "settings.buildingColours"),
                () => Art.BuildingPalette.Count, i => ColoursText((Art.BuildingColours)i),
                () => (int)Settings.buildingColours,
                i =>
                {
                    // Earned palettes (Progression/Rewards) stay locked until their achievement is there.
                    if (!Progression.Rewards.Unlocked((Art.BuildingColours)i)) return;
                    Settings.buildingColours = (Art.BuildingColours)i;
                    Apply(true);
                });

            bloom = OnOff(glass, "Einstellung:Leuchteffekte", Row(glass, 3, top, "settings.bloom"), ToggleBloom);

            // Vegetation: drawing range and how much of it stays in memory (Planets/Flora/FloraRange.cs).
            floraReach = Choice(glass, "Einstellung:Pflanzen-Sichtweite", Row(glass, 4, top, "settings.floraReach"),
                () => ReachKeys.Length, i => Localization.Text(ReachKeys[i]), () => (int)Settings.floraReach,
                i => { Settings.floraReach = (Planets.Flora.FloraReach)i; Apply(true); });
            floraPreload = Choice(glass, "Einstellung:Pflanzen vorladen", Row(glass, 5, top, "settings.floraPreload"),
                () => PreloadKeys.Length, i => Localization.Text(PreloadKeys[i]), () => (int)Settings.floraPreload,
                i => { Settings.floraPreload = (Planets.Flora.FloraPreload)i; Apply(true); });

            float y = AdvancedPane + CasingKit.Gap;
            rebind = IconKey("Einstellungen:Belegen", 0, y, RebindW, Icon.ActLink, StartRebind);
            reset = IconKey("Einstellungen:Belegung zurücksetzen", RebindW + CasingKit.Gap, y, Inner - RebindW - CasingKit.Gap, Icon.ActRotate, ResetBindings);
            // Grafik > Shader: the live panel for the stylised look (UI/ShaderPanel.cs).
            shader = IconKey("Einstellungen:Shader", 0, y + KeyStep, Inner, Icon.ActScan, () => mining.OpenMenu(FieldMenu.Shader));
            MenuParts.Chevron(shader, Inner);
        }

        /// <summary>Name of a row on the glass and the line above it; returns the top edge of the row.</summary>
        private float Row(RectTransform glass, int row, float top, string key)
        {
            float y = top + row * RowStep;
            if (row > 0) CasingKit.Hair(glass, 14, y - 3.5f, Inner - 28, 1);
            captions.Add((CasingKit.Text(glass, "Name " + row, 16, y, ControlX - 24, CasingKit.Row, 16, CasingKit.Cream, TextRole.Value, true), key));
            return y;
        }

        /// <summary>Row that opens a list. Its name stands beside it, so it can change with the language.</summary>
        /// <summary>Name of a palette; a locked one says what brings it.</summary>
        private static string ColoursText(Art.BuildingColours colours)
        {
            string name = Localization.Text(Art.BuildingPalette.NameKey(colours));
            return Progression.Rewards.Unlocked(colours) ? name : Localization.Format("settings.lock." + colours, name);
        }

        private static CasingDropdown Choice(RectTransform glass, string name, float y, Func<int> count, Func<int, string> text, Func<int> chosen, Action<int> pick)
        {
            var dropdown = CasingControls.Dropdown(glass, name, ControlX, y, ControlW, CasingKit.Row, null);
            dropdown.Bind(count, text, chosen, pick);
            return dropdown;
        }

        private static Flip OnOff(RectTransform glass, string name, float y, UnityEngine.Events.UnityAction action)
        {
            var flip = new Flip { Toggle = CasingControls.Toggle(glass, name, ControlX, y + (CasingKit.Row - 24) / 2, action) };
            // The action plays the sound of the new state itself.
            ButtonSound.Give(flip.Toggle.Button, ButtonVoice.None);
            flip.State = CasingKit.Text(glass, name + " · Zustand", ControlX + 58, y, ControlW - 58, CasingKit.Row, 15, CasingKit.Cream, TextRole.Value, true);
            return flip;
        }

        private CasingKey IconKey(string name, float x, float y, float w, Icon icon, UnityEngine.Events.UnityAction action)
        {
            var key = CasingControls.Key(advancedPage, name, x, y, w, CasingKit.KeyHeight, action);
            key.SetSymbol(IconKit.Get(icon, CasingKit.Cream));
            return key;
        }

        private void OpenAdvanced() => window.Show(advancedPage);
        private void CloseAdvanced() => window.Show(null);

        private void PageChanged()
        {
            bool page = window.Page == advancedPage;
            window.Resize(page ? AdvancedSize : MainSize);
            // Also called when the window closes with its page open: nothing to select then.
            if (!mining || mining.Menu != FieldMenu.Settings) return;
            Refresh();
            MenuParts.Select(page ? autosave.Button.gameObject : advanced.Object);
        }

        /// <summary>The slider moved: heard at once, stored when it rests.</summary>
        private void SetVolume(float position)
        {
            Settings.masterVolume = position / VolumeSteps;
            AudioListener.volume = Settings.masterVolume;
            volumeValue.text = Percent(Settings.masterVolume);
            storeAt = Time.unscaledTime + StoreDelay;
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

        private void StartRebind()
        {
            var action = player.Actions?.FindAction("Player/Interact");
            if (action == null || rebinding != null) return;
            action.Disable();
            rebind.SetText(Localization.Text("settings.rebindWait"));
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
            if (save) Store();
        }

        private void Store()
        {
            storeAt = -1;
            try { Settings.Save(SettingsPath); }
            catch (IOException) { /* Settings stay active for this session. */ }
        }

        private void Refresh()
        {
            if (window == null) return;
            hints = InputHints.Revision;
            language = Localization.Revision;
            window.SetTitle(Localization.Text("settings.title"));
            foreach (var (label, key) in captions) label.text = Localization.Text(key);
            volume.SetValueWithoutNotify(Mathf.Round(Settings.masterVolume * VolumeSteps));
            volumeValue.text = Percent(Settings.masterVolume);
            languages.Refresh();
            scale.Refresh();
            quality.Refresh();
            // Never chosen: the level of the project runs, whatever its name.
            if (Settings.quality < 0) quality.Write(Localization.Text("settings.default"));
            frame.Refresh();
            autosave.Refresh();
            buildings.Refresh();
            floraReach.Refresh();
            floraPreload.Refresh();
            Write(motion, Settings.reduceMotion);
            Write(shotCamera, Settings.shotCamera);
            Write(bloom, Settings.bloom);
            // Keys measure their content, which needs a label that is awake: only those on the screen, the others when their page opens.
            if (window.Main.gameObject.activeInHierarchy)
            {
                advanced.SetText(Localization.Text("settings.advanced"));
                close.SetText(Localization.Text("settings.close"));
                close.SetKeyCap(InputHints.Raw(GuideKey.Pause));
            }
            if (advancedPage.gameObject.activeInHierarchy)
            {
                rebind.SetText(Localization.Text(rebinding != null ? "settings.rebindWait" : "settings.rebind"));
                rebind.SetKeyCap(InteractBinding());
                reset.SetText(Localization.Text("settings.reset"));
                shader.SetText(Localization.Text("settings.shader"));
            }
        }

        private static readonly string[] ReachKeys = { "settings.floraLow", "settings.floraMedium", "settings.floraHigh" };
        private static readonly string[] PreloadKeys = { "settings.preloadOff", "settings.preloadAround", "settings.preloadPlanet" };

        private static void Write(Flip row, bool on)
        {
            row.Toggle.Set(on);
            row.State.text = Localization.Text(on ? "settings.on" : "settings.off");
        }

        private static string Percent(float share) => $"{share * 100:F0} %";

        private static string AutosaveText(int minutes) =>
            minutes > 0 ? Localization.Format("settings.autosaveMinutes", minutes) : Localization.Text("settings.off");

        private static string FrameText(int limit) => limit == FramePacing.VSync ? Localization.Text("settings.frameVSync")
            : limit == FramePacing.Unlimited ? Localization.Text("settings.frameUnlimited")
            : Localization.Format("settings.frameFps", limit);

        private string InteractBinding() => InputHints.Display(player.Actions?.FindAction("Player/Interact"), InputScheme.KeyboardMouse);

        private void LateUpdate()
        {
            bool open = mining && mining.Menu == FieldMenu.Settings;
            if (storeAt >= 0 && (!open || Time.unscaledTime >= storeAt)) Store();
            if (window == null) return;
            if (window.Root.gameObject.activeSelf != open)
            {
                window.Root.gameObject.SetActive(open);
                window.Reset();
                if (!open) return;
                Refresh();
                MenuParts.Select(volume.gameObject);
            }
            else if (open && rebinding == null && (hints != InputHints.Revision || language != Localization.Revision)) Refresh();
        }

        private void OnDestroy()
        {
            rebinding?.Dispose();
            if (storeAt >= 0) Store();
        }
    }
}
