using System.Collections.Generic;
using System.Globalization;
using PlanetHarvest.Art;
using PlanetHarvest.Audio;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Einstellungen → Grafik → Shader: a compact panel at the left edge that tunes the stylised look
    /// (<see cref="ShaderLook"/>) while the scene stays in view. Sliders with numbers and units, numeric fine input, a
    /// colour picker and a short explanation per value; seven groups (contours, dots, shadows, light, colours, ink lines on
    /// the equipment, worn metal), each with
    /// its own reset. A/B switches between the applied and the edited values with the same camera; "Übernehmen" keeps
    /// and stores them, "Abbrechen" (also Esc) puts the applied values back and closes. "Variante B" is the fixed factory look;
    /// own presets can be named, saved, loaded and deleted. H hides the panel for a free view.
    /// The panel is a menu (<see cref="FieldMenu.Shader"/>): the cursor is free and the drill gets no input while it is
    /// open; closing gives look control back like every other menu.
    /// </summary>
    public sealed class ShaderPanel : MonoBehaviour
    {
        private const float Width = 430, RowHeight = 33, RowsTop = 90;
        /// <summary>Room below the rows: the pages are as tall as the largest group.</summary>
        private const float Below = RowHeight * (LookParams.MaxGroupSize - 10);
        private const float Height = 652 + Below;

        private sealed class Row
        {
            public LookParam Param;
            public Slider Slider;
            public TMP_InputField Field;
            public TextMeshProUGUI Name, Unit, Toggle;
            public Image Swatch;
        }

        private EarthMining mining;
        private TMP_FontAsset font;
        private RectTransform panel, picker, chip;
        private readonly List<Row> rows = new List<Row>();
        private readonly RectTransform[] pages = new RectTransform[LookParams.GroupCount];
        private readonly Image[] tabs = new Image[LookParams.GroupCount];
        private readonly TextMeshProUGUI[] tabLabels = new TextMeshProUGUI[LookParams.GroupCount];
        private TextMeshProUGUI title, help, status, compare, hide, resetGroup, resetAll, apply, cancel, presetName, load, save, delete,
            chipLabel, pickerTitle;
        private TMP_InputField nameField;
        private readonly Slider[] hsv = new Slider[3];
        private readonly TextMeshProUGUI[] hsvNames = new TextMeshProUGUI[3];
        private Row picking;
        private LookGroup group = LookGroup.Contours;
        private int preset = -1, language = -1, revision = -1;
        private bool open, hidden, syncing;
        private string helpKey = "look.status.start", statusKey = string.Empty;
        private object[] statusArguments = System.Array.Empty<object>();

        /// <summary>A text field of the panel has the keyboard: keys must not close the menu or toggle the panel.</summary>
        public bool Editing
        {
            get
            {
                if (!open) return false;
                if (nameField && nameField.isFocused) return true;
                foreach (var row in rows)
                    if (row.Field && row.Field.isFocused) return true;
                return false;
            }
        }

        /// <summary>The panel is hidden for a free view (the menu itself stays open).</summary>
        public bool Hidden => hidden;
        public LookGroup Group => group;
        public int Preset => preset;

        public void Initialize(EarthMining owner, RectTransform screen, TMP_FontAsset typeface)
        {
            mining = owner;
            font = typeface;
            Build(screen);
        }

        private void Build(RectTransform screen)
        {
            panel = UiKit.Panel(screen, "Shader-Panel", new Vector2(Width, Height), UiKit.Deep);
            Dock(panel, 16);
            panel.gameObject.AddComponent<FitToScreen>();
            panel.GetComponent<Image>().raycastTarget = true;
            title = UiKit.Label(panel, font, 16, 10, 120, 32, 22, UiKit.Paper, true);
            compare = Small(panel, 142, 12, 150, 28, ToggleCompare, ButtonVoice.None);
            Hover(compare.transform.parent.gameObject, "look.compare.help");
            hide = Small(panel, 298, 12, 118, 28, () => SetHidden(true), ButtonVoice.Back);
            for (int g = 0; g < LookParams.GroupCount; g++)
            {
                int index = g;
                const float tab = (Width - 24) / LookParams.GroupCount;
                var (button, label) = UiKit.Button(panel, font, 12 + g * tab, 50, tab - 3, 30, () => ShowGroup((LookGroup)index), ButtonVoice.Tab);
                UiText.Apply(label, TextRole.Value, 12);
                label.enableAutoSizing = true;
                label.fontSizeMin = 8;
                label.fontSizeMax = 12;
                // Eight narrow tabs: the caption uses nearly the whole tile instead of the kit's side margins.
                label.rectTransform.anchoredPosition = new Vector2(3, -1);
                label.rectTransform.sizeDelta = new Vector2(tab - 9, 28);
                tabs[g] = (Image)button.targetGraphic;
                tabLabels[g] = label;
                ScreenKit.Light(tabs[g].rectTransform, 30);
                pages[g] = (RectTransform)new GameObject("Gruppe " + (LookGroup)g, typeof(RectTransform)).transform;
                pages[g].SetParent(panel, false);
                pages[g].anchorMin = pages[g].anchorMax = pages[g].pivot = Vector2.up;
                pages[g].anchoredPosition = new Vector2(0, -RowsTop);
                pages[g].sizeDelta = new Vector2(Width, RowHeight * LookParams.MaxGroupSize);
                int line = 0;
                foreach (var param in LookParams.All)
                    if (param.Group == (LookGroup)g) rows.Add(BuildRow(pages[g], param, line++ * RowHeight));
            }
            help = UiKit.Label(panel, font, 16, 424 + Below, Width - 32, 50, 12, UiKit.Muted, TextRole.Hint, false, TextAlignmentOptions.TopLeft);
            help.textWrappingMode = TextWrappingModes.Normal;
            help.overflowMode = TextOverflowModes.Ellipsis;
            resetGroup = Small(panel, 12, 478 + Below, 200, 30, () => { ShaderLook.ResetGroup(group); Say("look.status.resetGroup", Localization.Text("look.group." + group)); });
            resetAll = Small(panel, 218, 478 + Below, 200, 30, () => { ShaderLook.ResetAll(); Say("look.status.resetAll"); });
            UiGauges.Seam(panel, 16, 514 + Below, Width - 32).name = "Trenner";
            Small(panel, 12, 522 + Below, 30, 30, () => StepPreset(-1), ButtonVoice.Step).text = "<";
            presetName = UiKit.Label(panel, font, 46, 522 + Below, 214, 30, 14, UiKit.Mint, TextRole.Value, true, TextAlignmentOptions.Center);
            Small(panel, 264, 522 + Below, 30, 30, () => StepPreset(1), ButtonVoice.Step).text = ">";
            load = Small(panel, 300, 522 + Below, 118, 30, LoadPreset);
            nameField = Field(panel, 12, 558 + Below, 186, 30, 14);
            nameField.characterLimit = ShaderLookStore.MaxPresetName;
            save = Small(panel, 204, 558 + Below, 104, 30, SavePreset);
            delete = Small(panel, 314, 558 + Below, 104, 30, DeletePreset);
            status = UiKit.Label(panel, font, 16, 590 + Below, Width - 32, 22, 12, UiKit.Mint, TextRole.Hint);
            status.overflowMode = TextOverflowModes.Ellipsis;
            apply = Small(panel, 12, 612 + Below, 200, 32, Apply);
            // Main action of the panel: warning paint with dark text.
            ((Image)apply.transform.parent.GetComponent<Button>().targetGraphic).color = UiKit.Selection;
            apply.color = UiKit.OnBright;
            cancel = Small(panel, 218, 612 + Below, 200, 32, Cancel, ButtonVoice.Back);
            BuildPicker(screen);
            BuildChip(screen);
            panel.gameObject.SetActive(false);
        }

        /// <summary>Docks at the left edge: the hand and the tool on the right stay in view.</summary>
        private static void Dock(RectTransform rect, float x)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, .5f);
            rect.anchoredPosition = new Vector2(x, 0);
        }

        private TextMeshProUGUI Small(RectTransform parent, float x, float y, float w, float h, UnityEngine.Events.UnityAction action,
            ButtonVoice voice = ButtonVoice.Click)
        {
            var (_, label) = UiKit.Button(parent, font, x, y, w, h, action, voice);
            UiText.Apply(label, TextRole.Value, 13);
            return label;
        }

        private Row BuildRow(RectTransform page, LookParam param, float y)
        {
            var row = new Row { Param = param };
            var back = UiKit.Box(page, 8, y, Width - 16, RowHeight - 2, Color.clear);
            back.raycastTarget = true;
            back.name = param.Id;
            Hover(back.gameObject, param.HelpKey);
            var area = back.rectTransform;
            row.Name = UiKit.Label(area, font, 8, 0, 158, RowHeight - 2, 13, UiKit.Paper, TextRole.Body);
            row.Name.overflowMode = TextOverflowModes.Ellipsis;
            if (param.Kind == LookKind.Toggle)
            {
                row.Toggle = Small(area, 166, 2, 96, RowHeight - 6, () => Throw(row), ButtonVoice.None);
                ScreenKit.Light((RectTransform)row.Toggle.transform.parent, RowHeight - 6);
                Hover(row.Toggle.transform.parent.gameObject, param.HelpKey);
            }
            else if (param.Kind == LookKind.Number)
            {
                row.Slider = MakeSlider(area, 166, 5, 138, RowHeight - 12);
                row.Slider.minValue = param.Min;
                row.Slider.maxValue = param.Max;
                row.Slider.onValueChanged.AddListener(value => { if (!syncing) Change(row, value); });
                Hover(row.Slider.gameObject, param.HelpKey);
                row.Field = Field(area, 312, 2, 62, RowHeight - 6, 13);
                row.Field.onEndEdit.AddListener(text => { if (!syncing && TryParse(text, out float value)) Change(row, value); else Sync(); });
                Hover(row.Field.gameObject, param.HelpKey);
                row.Unit = UiKit.Label(area, font, 378, 0, 36, RowHeight - 2, 12, UiKit.Muted, TextRole.Hint);
            }
            else
            {
                var swatch = UiKit.Box(area, 166, 3, 62, RowHeight - 8, Color.white);
                UiKit.Round(swatch, 8);
                swatch.raycastTarget = true;
                var button = swatch.gameObject.AddComponent<Button>();
                button.targetGraphic = swatch;
                button.transition = Selectable.Transition.None;
                ButtonSound.Give(button);
                button.onClick.AddListener(() => TogglePicker(row));
                Hover(swatch.gameObject, param.HelpKey);
                row.Swatch = swatch;
                row.Field = Field(area, 236, 2, 100, RowHeight - 6, 13);
                row.Field.characterLimit = 7;
                row.Field.onEndEdit.AddListener(text =>
                {
                    if (!syncing && ColorUtility.TryParseHtmlString(text.StartsWith("#") ? text : "#" + text, out var colour)) Change(row, colour);
                    else Sync();
                });
                Hover(row.Field.gameObject, param.HelpKey);
            }
            return row;
        }

        private void BuildPicker(RectTransform screen)
        {
            picker = UiKit.Panel(screen, "Farbwahl", new Vector2(270, 156), UiKit.Deep);
            Dock(picker, 16 + Width + 10);
            picker.GetComponent<Image>().raycastTarget = true;
            pickerTitle = UiKit.Label(picker, font, 14, 8, 242, 26, 15, UiKit.Paper, TextRole.Heading, true);
            for (int k = 0; k < 3; k++)
            {
                hsvNames[k] = UiKit.Label(picker, font, 14, 40 + k * 36, 92, 28, 13, UiKit.Paper, TextRole.Body);
                hsv[k] = MakeSlider(picker, 108, 44 + k * 36, 148, 20);
                hsv[k].minValue = 0;
                hsv[k].maxValue = 1;
                hsv[k].onValueChanged.AddListener(_ =>
                {
                    if (syncing || picking == null) return;
                    Change(picking, Color.HSVToRGB(hsv[0].value, hsv[1].value, hsv[2].value));
                });
            }
            picker.gameObject.SetActive(false);
        }

        private void BuildChip(RectTransform screen)
        {
            chip = (RectTransform)new GameObject("Shader-Panel zeigen", typeof(RectTransform)).transform;
            chip.SetParent(screen, false);
            chip.anchorMin = chip.anchorMax = chip.pivot = new Vector2(1, 1);
            chip.anchoredPosition = new Vector2(-16, -16);
            chip.sizeDelta = new Vector2(250, 34);
            chipLabel = Small(chip, 0, 0, 250, 34, () => SetHidden(false));
            chip.gameObject.SetActive(false);
        }

        private Slider MakeSlider(RectTransform parent, float x, float y, float w, float h)
        {
            var back = UiKit.Box(parent, x, y, w, h, UiKit.Ink);
            UiKit.Round(back, 6);
            back.raycastTarget = true;
            back.name = "Regler";
            var slider = back.gameObject.AddComponent<Slider>();
            var fillArea = Stretch(new GameObject("Füllbereich", typeof(RectTransform)), back.rectTransform, 3, 3);
            var fill = Stretch(new GameObject("Füllung", typeof(RectTransform)), fillArea, 0, 0).gameObject.AddComponent<Image>();
            fill.color = UiKit.Orange;
            fill.raycastTarget = false;
            UiKit.Round(fill, 6);
            var slideArea = Stretch(new GameObject("Griffbereich", typeof(RectTransform)), back.rectTransform, 7, 0);
            var handleRect = (RectTransform)new GameObject("Griff", typeof(RectTransform)).transform;
            handleRect.SetParent(slideArea, false);
            handleRect.sizeDelta = new Vector2(14, 0);
            var handle = handleRect.gameObject.AddComponent<Image>();
            handle.color = UiKit.Paper;
            UiKit.Round(handle, 7);
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handleRect;
            slider.targetGraphic = handle;
            slider.direction = Slider.Direction.LeftToRight;
            // No keyboard or pad navigation into the game while a slider is selected.
            slider.navigation = new Navigation { mode = Navigation.Mode.None };
            return slider;
        }

        private static RectTransform Stretch(GameObject go, RectTransform parent, float padX, float padY)
        {
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(padX, padY);
            rect.offsetMax = new Vector2(-padX, -padY);
            return rect;
        }

        private TMP_InputField Field(RectTransform parent, float x, float y, float w, float h, int size)
        {
            var box = UiKit.Box(parent, x, y, w, h, UiKit.Slate);
            box.name = "Eingabe";
            UiKit.Round(box, 8);
            box.raycastTarget = true;
            var field = box.gameObject.AddComponent<TMP_InputField>();
            var value = UiKit.Label(box.rectTransform, font, 6, 0, w - 12, h, size, UiKit.Paper, TextRole.Value);
            field.textViewport = box.rectTransform;
            field.textComponent = value;
            field.lineType = TMP_InputField.LineType.SingleLine;
            field.navigation = new Navigation { mode = Navigation.Mode.None };
            return field;
        }

        private void Hover(GameObject target, string key)
        {
            var trigger = target.GetComponent<EventTrigger>();
            if (!trigger) trigger = target.AddComponent<EventTrigger>();
            var entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            entry.callback.AddListener(_ => { helpKey = key; help.text = Localization.Text(key); });
            trigger.triggers.Add(entry);
        }

        private static bool TryParse(string text, out float value) =>
            float.TryParse((text ?? string.Empty).Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value);

        private static string Number(float value, int decimals)
        {
            string text = value.ToString("F" + decimals, CultureInfo.InvariantCulture);
            return Localization.Language == GameLanguage.German ? text.Replace('.', ',') : text;
        }

        /// <summary>Sets a number or switch of the edited look (panel widgets, tests) and shows it at once.</summary>
        public void Change(string id, float value)
        {
            var row = rows.Find(r => r.Param.Id == id);
            if (row != null) Change(row, value);
        }

        /// <summary>Sets a colour of the edited look and shows it at once.</summary>
        public void Change(string id, Color value)
        {
            var row = rows.Find(r => r.Param.Id == id);
            if (row != null) Change(row, value);
        }

        private void Throw(Row row)
        {
            bool on = !row.Param.On(ShaderLook.Current);
            UiSound.Toggle(on);
            Change(row, on ? 1 : 0);
        }

        private void Change(Row row, float value)
        {
            row.Param.Set(ShaderLook.Current, value);
            Changed(row);
        }

        private void Change(Row row, Color value)
        {
            row.Param.Set(ShaderLook.Current, value);
            Changed(row);
        }

        private void Changed(Row row)
        {
            ShaderLook.Current.Sanitize(ShaderLook.Factory);
            helpKey = row.Param.HelpKey;
            // Editing always shows the edited values.
            if (ShaderLook.Comparing) ShaderLook.Comparing = false;
            else ShaderLook.Push();
            Sync();
        }

        public void ShowGroup(LookGroup shown)
        {
            group = shown;
            ClosePicker();
            Sync();
        }

        public void ToggleCompare()
        {
            ShaderLook.Comparing = !ShaderLook.Comparing;
            UiSound.Toggle(ShaderLook.Comparing);
            helpKey = "look.compare.help";
            Sync();
        }

        public void SetHidden(bool hide)
        {
            hidden = hide;
            if (hide) ClosePicker();
            panel.gameObject.SetActive(open && !hidden);
            chip.gameObject.SetActive(open && hidden);
        }

        /// <summary>Keeps the edited values and stores them for the next start. The panel stays open for more tuning.</summary>
        public void Apply()
        {
            bool saved = ShaderLook.Apply();
            Say(saved ? "look.status.applied" : "look.status.applyFailed");
        }

        /// <summary>Puts back the values that were active before and closes the panel.</summary>
        public void Cancel()
        {
            ShaderLook.Cancel();
            mining.CloseMenu();
        }

        public void StepPreset(int direction)
        {
            int count = ShaderLook.Store.PresetCount + 1;
            preset = (preset + 1 + direction + count) % count - 1;
            nameField.SetTextWithoutNotify(preset >= 0 ? PresetLabel() : string.Empty);
            Sync();
        }

        public void LoadPreset()
        {
            var values = preset < 0 ? ShaderLook.Factory : ShaderLook.Store.PresetValues(preset);
            if (values == null) return;
            ShaderLook.Load(values);
            Say("look.status.loaded", PresetLabel());
        }

        /// <summary>Saves the edited values under the name in the field (same name: replaced).</summary>
        public void SavePreset() => SavePreset(nameField.text);

        public void SavePreset(string name)
        {
            name = ShaderLookStore.CleanName(name);
            if (name.Length == 0) { Say("look.status.noName"); return; }
            if (string.Equals(name, Localization.Text("look.factory"), System.StringComparison.OrdinalIgnoreCase)) { Say("look.status.factoryFixed"); return; }
            var store = ShaderLook.Store;
            int index = store.SavePreset(name, ShaderLook.Current);
            if (index < 0) { Say("look.status.full", ShaderLookStore.MaxPresets); return; }
            preset = index;
            Say(store.Save() ? "look.status.saved" : "look.status.saveFailed", name);
        }

        public void DeletePreset()
        {
            if (preset < 0) { Say("look.status.factoryFixed"); return; }
            var store = ShaderLook.Store;
            string name = store.PresetName(preset);
            if (!store.DeletePreset(preset)) return;
            preset = -1;
            Say(store.Save() ? "look.status.deleted" : "look.status.saveFailed", name);
        }

        private string PresetLabel() => preset < 0 ? Localization.Text("look.factory") : ShaderLook.Store.PresetName(preset);

        private void Say(string key, params object[] arguments)
        {
            statusKey = key;
            statusArguments = arguments;
            Sync();
        }

        private void TogglePicker(Row row)
        {
            if (picking == row) { ClosePicker(); return; }
            picking = row;
            picker.gameObject.SetActive(true);
            helpKey = row.Param.HelpKey;
            Sync();
        }

        private void ClosePicker()
        {
            picking = null;
            if (picker) picker.gameObject.SetActive(false);
        }

        /// <summary>Tab or switch: dark teal with the light strip while it is on.</summary>
        private static void Lit(Image tile, bool on)
        {
            tile.color = on ? UiKit.TileActive : UiKit.Slate;
            tile.transform.Find("Leuchte").gameObject.SetActive(on);
        }

        /// <summary>Writes the edited values and all captions into the widgets.</summary>
        private void Sync()
        {
            if (!panel) return;
            syncing = true;
            var look = ShaderLook.Current;
            language = Localization.Revision;
            revision = ShaderLook.Revision;
            title.text = Localization.Text("look.title");
            compare.text = Localization.Text(ShaderLook.Comparing ? "look.compareA" : "look.compareB");
            hide.text = Localization.Text("look.hide");
            chipLabel.text = Localization.Text("look.show");
            for (int g = 0; g < LookParams.GroupCount; g++)
            {
                tabLabels[g].text = Localization.Text("look.tab." + (LookGroup)g);
                Lit(tabs[g], g == (int)group);
                pages[g].gameObject.SetActive(g == (int)group);
            }
            foreach (var row in rows)
            {
                var p = row.Param;
                row.Name.text = Localization.Text(p.NameKey);
                if (p.Kind == LookKind.Toggle)
                {
                    row.Toggle.text = Localization.Text(p.On(look) ? "look.on" : "look.off");
                    Lit((Image)row.Toggle.transform.parent.GetComponent<Button>().targetGraphic, p.On(look));
                }
                else if (p.Kind == LookKind.Number)
                {
                    row.Slider.SetValueWithoutNotify(p.Number(look));
                    if (!row.Field.isFocused) row.Field.SetTextWithoutNotify(Number(p.Number(look), p.Decimals));
                    row.Unit.text = Localization.Text(p.Unit);
                }
                else
                {
                    Color colour = p.Colour(look);
                    row.Swatch.color = colour;
                    if (!row.Field.isFocused) row.Field.SetTextWithoutNotify("#" + ColorUtility.ToHtmlStringRGB(colour));
                }
            }
            if (picking != null)
            {
                Color.RGBToHSV(picking.Param.Colour(look), out float h, out float s, out float v);
                // Grey and black have no hue of their own: keep the slider where the player left it.
                if (s > .001f && v > .001f) hsv[0].SetValueWithoutNotify(h);
                if (v > .001f) hsv[1].SetValueWithoutNotify(s);
                hsv[2].SetValueWithoutNotify(v);
                pickerTitle.text = Localization.Text(picking.Param.NameKey);
                hsvNames[0].text = Localization.Text("look.hue");
                hsvNames[1].text = Localization.Text("look.sat");
                hsvNames[2].text = Localization.Text("look.val");
            }
            help.text = Localization.Text(helpKey);
            status.text = statusKey.Length == 0 ? string.Empty : string.Format(Localization.Text(statusKey), statusArguments);
            resetGroup.text = Localization.Text("look.resetGroup");
            resetAll.text = Localization.Text("look.resetAll");
            if (preset >= ShaderLook.Store.PresetCount) preset = -1;
            presetName.text = PresetLabel();
            load.text = Localization.Text("look.load");
            save.text = Localization.Text("look.save");
            delete.text = Localization.Text("look.delete");
            apply.text = Localization.Text("look.apply");
            cancel.text = Localization.Text("look.cancel");
            syncing = false;
        }

        private void LateUpdate()
        {
            bool shown = mining && mining.Menu == FieldMenu.Shader;
            if (shown != open)
            {
                open = shown;
                if (open)
                {
                    hidden = false;
                    helpKey = "look.status.start";
                    statusKey = string.Empty;
                    statusArguments = System.Array.Empty<object>();
                    Sync();
                }
                else
                {
                    // Left without "Übernehmen" (Esc, another menu): the applied values come back.
                    if (ShaderLook.Dirty || ShaderLook.Comparing) ShaderLook.Cancel();
                    ClosePicker();
                }
                panel.gameObject.SetActive(open);
                chip.gameObject.SetActive(false);
            }
            if (!open) return;
            if (language != Localization.Revision || revision != ShaderLook.Revision) Sync();
            var keys = Keyboard.current;
            if (keys != null && keys.hKey.wasPressedThisFrame && !Editing) SetHidden(!hidden);
        }
    }
}
