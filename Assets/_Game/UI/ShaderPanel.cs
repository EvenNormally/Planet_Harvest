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
    /// Einstellungen → Grafik → Shader: a window docked to the left edge that tunes the stylised look
    /// (<see cref="ShaderLook"/>) while the scene stays in view. One list chooses the group (contours, dots, shadows, light,
    /// colours, ink lines on the equipment, worn metal, ground); below it stand its values on the glass: sliders with
    /// numbers and units, numeric fine input, a colour picker and a short explanation per value. Each group has its own
    /// reset. A/B switches between the applied and the edited values with the same camera; "Übernehmen" keeps
    /// and stores them, "Abbrechen" (also Esc) puts the applied values back and closes. The presets have a page of their
    /// own: "Variante B" is the fixed factory look; own ones can be named, saved, loaded and deleted. H hides the panel for
    /// a free view.
    /// The panel is a menu (<see cref="FieldMenu.Shader"/>): the cursor is free and the drill gets no input while it is
    /// open; closing gives look control back like every other menu.
    /// </summary>
    public sealed class ShaderPanel : MonoBehaviour
    {
        /// <summary>Scene object names (test contract).</summary>
        public const string ObjectName = "Shader-Panel", GroupName = "Shader:Gruppe", PresetPrefix = "Shader:Preset:";
        private const float Width = 460, Height = 688;
        /// <summary>Inside the window, from bottom to top: keys, resets, A/B with the presets, the glass, the choice of the group.</summary>
        private const float BodyW = Width - CasingKit.Pad * 2, KeyY = Height - CasingFrame.PlainHead - CasingKit.Gap - CasingKit.Pad - CasingKit.KeyHeight,
            Half = (BodyW - CasingKit.Gap) * .5f, SmallKey = 36, ResetY = KeyY - CasingKit.Gap - SmallKey, CompareH = 40, CompareY = ResetY - CasingKit.Gap - CompareH,
            PaneY = CasingKit.Row + CasingKit.Gap, PaneH = CompareY - CasingKit.Gap - PaneY;
        private const float StatusH = 32, HelpH = 78, ListW = BodyW - 12, ListH = PaneH - 6 - HelpH - StatusH - 12;
        private const float RowW = ListW - CasingControls.ScrollInset, RowHeight = 40, ControlX = 150;
        private const float PresetRow = 34;

        private sealed class Row
        {
            public LookParam Param;
            public Slider Slider;
            public TMP_InputField Field;
            public TextMeshProUGUI Name, Unit, State;
            public CasingToggle Toggle;
            public Image Swatch;
        }

        /// <summary>One entry of the preset page; the first is the factory look.</summary>
        private sealed class PresetEntry
        {
            public Button Button;
            public TextMeshProUGUI Name;
            public Image Tick;
        }

        private EarthMining mining;
        private CasingWindow window, picker;
        private RectTransform chip, presetPage;
        private readonly List<Row> rows = new List<Row>();
        private readonly List<PresetEntry> presets = new List<PresetEntry>();
        private readonly RectTransform[] pages = new RectTransform[LookParams.GroupCount];
        private readonly int[] pageRows = new int[LookParams.GroupCount];
        private CasingDropdown groups;
        private CasingSwitch compare;
        private ScrollRect list, presetList;
        private TextMeshProUGUI groupCaption, help, status, presetTitle, presetStatus, nameHint;
        private CasingKey hide, showPresets, resetGroup, resetAll, apply, cancel, load, save, delete, showAgain;
        private TMP_InputField nameField;
        private readonly Slider[] hsv = new Slider[3];
        private readonly TextMeshProUGUI[] hsvNames = new TextMeshProUGUI[3];
        private Row picking;
        private LookGroup group = LookGroup.Contours, listed = (LookGroup)(-1);
        private int preset = -1, language = -1, revision = -1;
        private bool open, hidden, syncing;
        private string helpKey = "look.status.start", statusKey = string.Empty;
        private object[] statusArguments = System.Array.Empty<object>();

        /// <summary>Name of the key that hides the panel (read straight from the keyboard, not bound).</summary>
        private const string HideKey = "H";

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
            Build(screen);
        }

        private void Build(RectTransform screen)
        {
            // Docked left: the hand and the tool on the right stay in view.
            window = CasingFrame.Window(screen, ObjectName, new Vector2(Width, Height), WindowPlace.DockLeft, Cancel);
            BuildHead();
            groupCaption = CasingKit.Text(window.Main, "Gruppe", 6, 0, 74, CasingKit.Row, 15, CasingKit.Cream, TextRole.Value, true);
            groups = CasingControls.Dropdown(window.Main, GroupName, 84, 0, BodyW - 84, CasingKit.Row, string.Empty);
            groups.Bind(() => LookParams.GroupCount, i => Localization.Text("look.group." + (LookGroup)i), () => (int)group, i => ShowGroup((LookGroup)i));

            var pane = CasingKit.Pane(window.Main, "Glas", 0, PaneY, BodyW, PaneH, false).rectTransform;
            list = CasingControls.Scroll(pane, "Werte", 6, 6, ListW, ListH);
            for (int g = 0; g < LookParams.GroupCount; g++)
            {
                var page = pages[g] = (RectTransform)new GameObject("Gruppe " + (LookGroup)g, typeof(RectTransform)).transform;
                page.SetParent(list.content, false);
                page.anchorMin = page.anchorMax = page.pivot = Vector2.up;
                page.anchoredPosition = Vector2.zero;
                foreach (var param in LookParams.All)
                    if (param.Group == (LookGroup)g) rows.Add(BuildRow(page, param, pageRows[g]++ * RowHeight));
                page.sizeDelta = new Vector2(RowW, pageRows[g] * RowHeight);
            }
            help = CasingKit.Text(pane, "Erklärung", 16, 6 + ListH + 6, BodyW - 32, HelpH, 12, CasingKit.Dim, TextRole.Hint, false, TextAlignmentOptions.TopLeft);
            status = CasingKit.Text(pane, "Meldung", 16, PaneH - StatusH - 4, BodyW - 32, StatusH, 12, CasingKit.LampOk, TextRole.Hint);

            compare = CasingControls.Switch(window.Main, "Shader:Vergleich", 0, CompareY, 290, CompareH, 2, position => { if (ShaderLook.Comparing != (position == 0)) ToggleCompare(); });
            foreach (var button in compare.Buttons)
            {
                // The comparison has its own sound.
                ButtonSound.Give(button, ButtonVoice.None);
                Hover(button.gameObject, "look.compare.help");
            }
            showPresets = CasingControls.Key(window.Main, "Shader:Presets", 298, CompareY, BodyW - 298, CompareH, OpenPresets, KeyLook.Plain, ButtonVoice.Tab, 15);
            resetGroup = CasingControls.Key(window.Main, "Shader:Gruppe zurücksetzen", 0, ResetY, Half, SmallKey, () =>
            {
                ShaderLook.ResetGroup(group);
                Say("look.status.resetGroup", Localization.Text("look.group." + group));
            }, KeyLook.Plain, ButtonVoice.Click, 14);
            resetAll = CasingControls.Key(window.Main, "Shader:Alles zurücksetzen", Half + CasingKit.Gap, ResetY, Half, SmallKey, () =>
            {
                ShaderLook.ResetAll();
                Say("look.status.resetAll");
            }, KeyLook.Plain, ButtonVoice.Click, 14);
            cancel = CasingControls.Key(window.Main, "Shader:Abbrechen", 0, KeyY, Half, CasingKit.KeyHeight, Cancel, KeyLook.Plain, ButtonVoice.Back);
            apply = CasingControls.Key(window.Main, "Shader:Übernehmen", Half + CasingKit.Gap, KeyY, Half, CasingKit.KeyHeight, Apply, KeyLook.Primary);
            BuildPresets();
            BuildPicker(screen);
            BuildChip(screen);
        }

        /// <summary>The key that hides the panel stands in the head, beside the cross.</summary>
        private void BuildHead()
        {
            const float w = 154, right = CasingKit.Pad + 34 + 6;
            hide = CasingControls.Key(window.Head, "Shader:Ausblenden", 0, 0, w, 34, () => SetHidden(true), KeyLook.Plain, ButtonVoice.Back, 14);
            CasingFrame.Corner(hide.Rect, right, 12);
            CasingFrame.Span(window.Title.rectTransform, CasingKit.Pad + 6, 11, right + w + 8, 36);
        }

        /// <summary>The page with the presets: the list, the name for a new one, and what to do with the chosen one.</summary>
        private void BuildPresets()
        {
            const float paneH = KeyY - CasingKit.Gap, fieldY = paneH - 40 - 36 - 8, listH = fieldY - 52 - 8;
            presetPage = window.AddPage("Presets");
            var pane = CasingKit.Pane(presetPage, "Glas", 0, 0, BodyW, paneH, false).rectTransform;
            CasingControls.Glyph(pane, "Presets:Zurück", 10, 10, 34, CasingGlyph.Back, window.Reset, ButtonVoice.Back);
            CasingKit.Hair(pane, 54, 14, 1.5f, 26);
            presetTitle = CasingKit.Text(pane, "Titel", 66, 9, BodyW - 80, 34, 20, CasingKit.Cream, TextRole.Heading, true);
            presetList = CasingControls.Scroll(pane, "Liste", 8, 52, BodyW - 16, listH);
            nameField = CasingControls.Field(pane, "Eingabe", 12, fieldY, BodyW - 24 - 128, 36, ShaderLookStore.MaxPresetName, out nameHint);
            nameField.navigation = new Navigation { mode = Navigation.Mode.None };
            save = CasingControls.Key(pane, "Shader:Speichern", BodyW - 12 - 120, fieldY, 120, 36, SavePreset, KeyLook.Plain, ButtonVoice.Click, 14);
            presetStatus = CasingKit.Text(pane, "Meldung", 16, paneH - 42, BodyW - 32, 36, 12, CasingKit.LampOk, TextRole.Hint);
            delete = CasingControls.Key(presetPage, "Shader:Löschen", 0, KeyY, Half, CasingKit.KeyHeight, DeletePreset);
            load = CasingControls.Key(presetPage, "Shader:Laden", Half + CasingKit.Gap, KeyY, Half, CasingKit.KeyHeight, LoadPreset, KeyLook.Primary);
        }

        private void OpenPresets()
        {
            ClosePicker();
            window.Show(presetPage);
            Sync();
            // Words measure themselves only while they are shown.
            save.Refit();
            delete.Refit();
            load.Refit();
        }

        private Row BuildRow(RectTransform page, LookParam param, float y)
        {
            var row = new Row { Param = param };
            var back = CasingKit.Box(page, 0, y, RowW, RowHeight, Color.clear);
            back.raycastTarget = true;
            back.name = param.Id;
            Hover(back.gameObject, param.HelpKey);
            var area = back.rectTransform;
            if (y > 0) CasingKit.Hair(area, 8, 0, RowW - 16, 1);
            row.Name = CasingKit.Text(area, "Name", 8, 2, ControlX - 16, RowHeight - 4, 13, CasingKit.Cream, TextRole.Body);
            if (param.Kind == LookKind.Toggle)
            {
                row.Toggle = CasingControls.Toggle(area, "Schalter", ControlX, 8, () => Throw(row));
                // The switch sounds by its new position.
                ButtonSound.Give(row.Toggle.Button, ButtonVoice.None);
                row.State = CasingKit.Text(area, "Zustand", ControlX + 58, 2, 100, RowHeight - 4, 13, CasingKit.Dim, TextRole.Value, true);
            }
            else if (param.Kind == LookKind.Number)
            {
                row.Slider = CasingControls.Slider(area, "Regler", ControlX, 8, 136, 24, param.Min, param.Max, false, value => { if (!syncing) Change(row, value); });
                // No keyboard or pad navigation into the game while a slider is selected.
                row.Slider.navigation = new Navigation { mode = Navigation.Mode.None };
                row.Field = Field(area, ControlX + 144, 62);
                row.Field.onEndEdit.AddListener(text => { if (!syncing && TryParse(text, out float value)) Change(row, value); else Sync(); });
                row.Unit = CasingKit.Text(area, "Einheit", ControlX + 212, 2, RowW - ControlX - 212 - 4, RowHeight - 4, 12, CasingKit.Dim, TextRole.Caption);
            }
            else
            {
                var swatch = CasingKit.Box(area, ControlX, 7, 62, 26, Color.white);
                swatch.name = "Farbfeld";
                swatch.sprite = UiKit.Chip;
                swatch.type = Image.Type.Sliced;
                swatch.pixelsPerUnitMultiplier = 3;
                swatch.raycastTarget = true;
                var button = swatch.gameObject.AddComponent<Button>();
                button.targetGraphic = swatch;
                button.transition = Selectable.Transition.None;
                ButtonSound.Give(button);
                button.onClick.AddListener(() => TogglePicker(row));
                CasingControls.Focus(swatch, null);
                row.Swatch = swatch;
                row.Field = Field(area, ControlX + 70, 100);
                row.Field.characterLimit = 7;
                row.Field.onEndEdit.AddListener(text =>
                {
                    if (!syncing && ColorUtility.TryParseHtmlString(text.StartsWith("#") ? text : "#" + text, out var colour)) Change(row, colour);
                    else Sync();
                });
            }
            return row;
        }

        /// <summary>Small input for a number or a colour code of a row.</summary>
        private static TMP_InputField Field(RectTransform area, float x, float w)
        {
            var field = CasingControls.Field(area, "Eingabe", x, 6, w, 28, 0, out _);
            // Less edge than the field of the kit has: four digits stand in 62 px.
            var text = field.textComponent.rectTransform;
            text.anchoredPosition = new Vector2(8, 0);
            text.sizeDelta = new Vector2(w - 14, 28);
            UiText.Apply(field.textComponent, TextRole.Value, 13);
            field.navigation = new Navigation { mode = Navigation.Mode.None };
            return field;
        }

        private void BuildPicker(RectTransform screen)
        {
            const float w = 300, inner = w - CasingKit.Pad * 2, h = CasingFrame.PlainHead + CasingKit.Gap + 126 + CasingKit.Pad;
            var card = (RectTransform)new GameObject("Farbwahl", typeof(RectTransform)).transform;
            card.SetParent(screen, false);
            card.anchorMin = card.anchorMax = card.pivot = new Vector2(0, .5f);
            card.anchoredPosition = new Vector2(16 + Width + 16, 0);
            card.sizeDelta = new Vector2(w, h);
            picker = CasingFrame.Dress(card, "Farbwahl", ClosePicker);
            var pane = CasingKit.Pane(picker.Main, "Glas", 0, 0, inner, 126, false).rectTransform;
            for (int k = 0; k < 3; k++)
            {
                hsvNames[k] = CasingKit.Text(pane, "Name", 14, 8 + k * 38, 88, 34, 13, CasingKit.Cream, TextRole.Caption);
                hsv[k] = CasingControls.Slider(pane, "Regler", 106, 13 + k * 38, inner - 106 - 12, 24, 0, 1, false, _ =>
                {
                    if (syncing || picking == null) return;
                    Change(picking, Color.HSVToRGB(hsv[0].value, hsv[1].value, hsv[2].value));
                });
                hsv[k].navigation = new Navigation { mode = Navigation.Mode.None };
            }
            card.gameObject.SetActive(false);
        }

        /// <summary>The one key that is left on the screen while the panel is hidden.</summary>
        private void BuildChip(RectTransform screen)
        {
            chip = (RectTransform)new GameObject("Shader-Panel zeigen", typeof(RectTransform)).transform;
            chip.SetParent(screen, false);
            chip.anchorMin = chip.anchorMax = chip.pivot = new Vector2(1, 1);
            chip.anchoredPosition = new Vector2(-16, -16);
            chip.sizeDelta = new Vector2(280, 40);
            showAgain = CasingControls.Key(chip, "Shader:Zeigen", 0, 0, 280, 40, () => SetHidden(false), KeyLook.Plain, ButtonVoice.Click, 14);
            chip.gameObject.SetActive(false);
        }

        /// <summary>The explanation of a value stands on the glass while the pointer is over its row.</summary>
        private void Hover(GameObject target, string key) =>
            target.AddComponent<PointerNote>().Entered = () => { helpKey = key; help.text = Localization.Text(key); };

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
            window.Reset();
            window.Root.gameObject.SetActive(open && !hidden);
            chip.gameObject.SetActive(open && hidden);
            if (open && hidden) showAgain.SetText(UiText.Keys(Localization.Text("look.show")));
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
            picker.Card.gameObject.SetActive(true);
            CasingBack.Enter(picker, ClosePicker, () => picker.Card && picker.Card.gameObject.activeInHierarchy);
            helpKey = row.Param.HelpKey;
            Sync();
        }

        private void ClosePicker()
        {
            picking = null;
            if (picker == null) return;
            CasingBack.Leave(picker);
            picker.Card.gameObject.SetActive(false);
        }

        /// <summary>Chooses a preset of the page: -1 = the factory look.</summary>
        private void ChoosePreset(int index)
        {
            preset = index;
            nameField.SetTextWithoutNotify(preset >= 0 ? PresetLabel() : string.Empty);
            Sync();
        }

        /// <summary>One row per preset, the factory look first; the chosen one is ticked.</summary>
        private void SyncPresets()
        {
            int count = ShaderLook.Store.PresetCount + 1;
            const float w = BodyW - 16 - CasingControls.ScrollInset;
            while (presets.Count < count)
            {
                int index = presets.Count - 1;
                var entry = new PresetEntry();
                entry.Button = CasingControls.ListRow(presetList.content, PresetPrefix + presets.Count, 0, presets.Count * PresetRow, w, PresetRow - 2,
                    () => ChoosePreset(index), ButtonVoice.Pick, presetList);
                var area = (RectTransform)entry.Button.transform;
                entry.Name = CasingKit.Text(area, "Name", 12, 0, w - 12 - 40, PresetRow - 2, 15, CasingKit.Cream, TextRole.Value, true);
                entry.Tick = CasingKit.Picture(area, "Gewählt", CasingArt.Glyph(CasingGlyph.Check), w - 30, 8, 16, 16, CasingKit.Readout);
                presets.Add(entry);
            }
            for (int i = 0; i < presets.Count; i++)
            {
                var entry = presets[i];
                bool used = i < count, on = i - 1 == preset;
                if (entry.Button.gameObject.activeSelf != used) entry.Button.gameObject.SetActive(used);
                if (!used) continue;
                entry.Name.text = i == 0 ? Localization.Text("look.factory") : ShaderLook.Store.PresetName(i - 1);
                entry.Name.color = on ? CasingKit.Readout : CasingKit.Cream;
                entry.Tick.enabled = on;
            }
            CasingControls.SetScrollHeight(presetList, count * PresetRow);
        }

        /// <summary>Writes the edited values and all captions into the widgets.</summary>
        private void Sync()
        {
            if (window == null) return;
            syncing = true;
            var look = ShaderLook.Current;
            language = Localization.Revision;
            revision = ShaderLook.Revision;
            window.SetTitle(Localization.Text("look.title"));
            groupCaption.text = Localization.Text("look.groupCaption");
            groups.Refresh();
            compare.SetText(0, Localization.Text("look.compareA"));
            compare.SetText(1, Localization.Text("look.compareB"));
            compare.Set(ShaderLook.Comparing ? 0 : 1);
            hide.SetText(Localization.Text("look.hide"));
            hide.SetKeyCap(InputHints.Scheme == InputScheme.Gamepad ? string.Empty : HideKey);
            showPresets.SetText(Localization.Text("look.presets"));
            for (int g = 0; g < LookParams.GroupCount; g++)
                if (pages[g].gameObject.activeSelf != (g == (int)group)) pages[g].gameObject.SetActive(g == (int)group);
            CasingControls.SetScrollHeight(list, pageRows[(int)group] * RowHeight, listed != group);
            listed = group;
            foreach (var row in rows)
            {
                var p = row.Param;
                row.Name.text = Localization.Text(p.NameKey);
                if (p.Kind == LookKind.Toggle)
                {
                    row.Toggle.Set(p.On(look));
                    row.State.text = Localization.Text(p.On(look) ? "look.on" : "look.off");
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
                picker.SetTitle(Localization.Text(picking.Param.NameKey));
                hsvNames[0].text = Localization.Text("look.hue");
                hsvNames[1].text = Localization.Text("look.sat");
                hsvNames[2].text = Localization.Text("look.val");
            }
            help.text = Localization.Text(helpKey);
            status.text = statusKey.Length == 0 ? string.Empty : string.Format(Localization.Text(statusKey), statusArguments);
            presetStatus.text = status.text;
            resetGroup.SetText(Localization.Text("look.resetGroup"));
            resetAll.SetText(Localization.Text("look.resetAll"));
            apply.SetText(Localization.Text("look.apply"));
            cancel.SetText(Localization.Text("look.cancel"));
            if (preset >= ShaderLook.Store.PresetCount) preset = -1;
            presetTitle.text = Localization.Text("look.presets");
            nameHint.text = Localization.Text("look.presetName");
            load.SetText(Localization.Text("look.load"));
            save.SetText(Localization.Text("look.save"));
            delete.SetText(Localization.Text("look.delete"));
            SyncPresets();
            syncing = false;
        }

        private void LateUpdate()
        {
            bool shown = mining && mining.Menu == FieldMenu.Shader;
            if (shown != open)
            {
                open = shown;
                window.Reset();
                // Shown before it is written: words measure themselves only while they are shown.
                window.Root.gameObject.SetActive(open);
                chip.gameObject.SetActive(false);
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
            }
            if (!open) return;
            if (language != Localization.Revision || revision != ShaderLook.Revision) Sync();
            var keys = Keyboard.current;
            if (keys != null && keys.hKey.wasPressedThisFrame && !Editing) SetHidden(!hidden);
        }
    }

    /// <summary>
    /// Says when the pointer comes onto its object. Nothing else is taken from it (an EventTrigger would swallow the
    /// wheel of the list the object stands in).
    /// </summary>
    internal sealed class PointerNote : MonoBehaviour, IPointerEnterHandler
    {
        public System.Action Entered;

        public void OnPointerEnter(PointerEventData _) => Entered?.Invoke();
    }
}
