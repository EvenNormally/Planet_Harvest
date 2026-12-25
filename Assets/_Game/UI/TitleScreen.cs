using System;
using System.Globalization;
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
    /// The start screen (ENTSCHEIDUNGEN.md #260): a menu column on the left over the live planet, where a small crew
    /// works a dig site (<see cref="TitleShow"/>). Pages: main menu (continue, new expedition, expeditions, multiplayer,
    /// settings, controls and info, quit), the four save slots (<see cref="SaveSlots"/>; play, start new, delete with
    /// confirmation; in multiplayer mode the chosen slot opens a Steam lobby) and the info page.
    /// A slot is either empty (a new expedition starts there) or used (it continues); starting over means deleting it.
    /// Keyboard, mouse and gamepad: arrows/stick move, Enter/A confirms, Esc/B steps back.
    /// </summary>
    public sealed class TitleScreen : MonoBehaviour
    {
        public enum Page { Main, Slots, Info }

        private const float ColumnWidth = 560, FadeSeconds = .7f, MenuWidth = 300, MenuHeight = 42, MenuStep = 49, RowHeight = 78, RowStep = 86;

        private EarthMining mining;
        private RectTransform root, column, mainPage, slotsPage, infoPage, confirm;
        private Image fade;
        private TextMeshProUGUI logo, tagline, status, version, slotsHeading, infoHeading, infoBody, continueInfo, confirmText, confirmWarn;
        private readonly System.Collections.Generic.List<(TextMeshProUGUI label, string key)> captions =
            new System.Collections.Generic.List<(TextMeshProUGUI, string)>();
        private Button continueButton, newButton, slotsBack, infoBack, confirmNo;
        private readonly Button[] mainButtons = new Button[8];
        private readonly SlotRow[] rows = new SlotRow[SaveSlots.Count];
        private readonly SlotInfo[] slots = new SlotInfo[SaveSlots.Count];
        private TitleShow show;
        private int language = -1, pendingDelete = -1, hints = -1;
        private bool open, uiShown, statusIsHint;
        private float openedAt, fadeFrom = -1;

        private sealed class SlotRow
        {
            public Button Play, Delete;
            public Image Badge;
            public TextMeshProUGUI Number, Name, Stats, Saved;
        }

        /// <summary>Page on screen (tests).</summary>
        public Page Current { get; private set; }
        /// <summary>The slot page chooses the expedition of a multiplayer lobby instead of starting solo.</summary>
        public bool Multiplayer { get; private set; }
        /// <summary>Slot summaries as last read (refreshed when the title opens and after a delete).</summary>
        public SlotInfo[] Slots => slots;
        /// <summary>The delete confirmation is open for this slot (-1 = closed).</summary>
        public int PendingDelete => pendingDelete;
        /// <summary>The background scene, null while the title is closed.</summary>
        public TitleShow Show => show;
        /// <summary>Last message under the menu (errors, notices).</summary>
        public string StatusText => status ? status.text : string.Empty;

        public void Initialize(EarthMining owner, RectTransform screen)
        {
            mining = owner;
            Build(screen);
            root.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ building

        private void Build(RectTransform screen)
        {
            root = Stretch(screen, "Titelbild");
            // Invisible, but takes every click: nothing behind the title reacts.
            var blocker = root.gameObject.AddComponent<Image>();
            blocker.color = Color.clear;
            blocker.raycastTarget = true;

            var shade = Stretch(root, "Verlauf").gameObject.AddComponent<Image>();
            shade.sprite = Gradient;
            shade.color = FrameKit.Fade(UiKit.Ink, 255);
            shade.raycastTarget = false;

            column = (RectTransform)new GameObject("Spalte", typeof(RectTransform)).transform;
            column.SetParent(root, false);
            column.anchorMin = column.anchorMax = column.pivot = new Vector2(0, .5f);
            column.anchoredPosition = new Vector2(56, 0);
            column.sizeDelta = new Vector2(ColumnWidth, 664);
            column.gameObject.AddComponent<FitToScreen>();

            logo = UiKit.Label(column, UiKit.Font, 0, 0, ColumnWidth, 72, 60, UiKit.Paper, TextRole.Title, true);
            UiText.Readable(logo, .18f);
            tagline = UiKit.Label(column, UiKit.Font, 4, 72, ColumnWidth - 8, 26, 17, UiKit.Cyan, TextRole.Heading, false);
            UiText.Readable(tagline, .16f);

            BuildMain();
            BuildSlots();
            BuildInfo();
            BuildConfirm();

            version = UiKit.Label(root, UiKit.Font, 0, 0, 240, 22, 12, UiKit.Muted, TextRole.Caption, false, TextAlignmentOptions.MidlineRight);
            var corner = version.rectTransform;
            corner.anchorMin = corner.anchorMax = corner.pivot = new Vector2(1, 0);
            corner.anchoredPosition = new Vector2(-24, 14);
            UiText.Readable(version, .16f);

            fade = Stretch(root, "Blende").gameObject.AddComponent<Image>();
            fade.color = Color.black;
            fade.raycastTarget = false;
        }

        private RectTransform PageRoot(string name)
        {
            var page = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            page.SetParent(column, false);
            page.anchorMin = page.anchorMax = page.pivot = Vector2.up;
            page.anchoredPosition = new Vector2(0, -118);
            // Ends above the status line of the column, also while the opening pop (UiFader) enlarges it.
            page.sizeDelta = new Vector2(ColumnWidth, 470);
            page.gameObject.AddComponent<UiFader>();
            return page;
        }

        private void BuildMain()
        {
            mainPage = PageRoot("Hauptmenü");
            continueButton = mainButtons[0] = MenuButton(mainPage, Icon.ActWalk, "title.continue", ContinueLatest, ButtonVoice.None);
            newButton = mainButtons[1] = MenuButton(mainPage, Icon.ActMine, "title.new", StartNew, ButtonVoice.None);
            mainButtons[2] = MenuButton(mainPage, Icon.ActLoad, "title.expeditions", () => OpenSlots(false));
            mainButtons[3] = MenuButton(mainPage, Icon.ActLink, "title.multiplayer", () => OpenSlots(true));
            mainButtons[4] = MenuButton(mainPage, Icon.Figure, "title.character", () => mining.OpenMenu(FieldMenu.Character));
            mainButtons[5] = MenuButton(mainPage, Icon.ActList, "title.settings", () => mining.OpenMenu(FieldMenu.Settings));
            mainButtons[6] = MenuButton(mainPage, Icon.StateQuestion, "title.info", () => ShowPage(Page.Info));
            mainButtons[7] = MenuButton(mainPage, Icon.ActPower, "title.quit", Application.Quit);
            continueInfo = UiKit.Label(mainPage, UiKit.Font, MenuWidth + 16, 0, ColumnWidth - MenuWidth - 16, MenuHeight, 14, UiKit.Paper, TextRole.Value, false);
            UiText.Readable(continueInfo, .16f);
            // One status line for all pages; it lives in the column so it survives page changes.
            status = UiKit.Label(column, UiKit.Font, 0, 610, ColumnWidth, 50, 14, UiKit.Paper, TextRole.Hint, false, TextAlignmentOptions.TopLeft);
            UiText.Readable(status, .16f);
        }

        private Button MenuButton(RectTransform page, Icon icon, string key, UnityEngine.Events.UnityAction action,
            ButtonVoice voice = ButtonVoice.Click)
        {
            var (button, label) = FrameKit.Tile(page, 0, 0, MenuWidth, MenuHeight, 17, icon, action, voice);
            captions.Add((label, key));
            return button;
        }

        private void BuildSlots()
        {
            slotsPage = PageRoot("Expeditionen");
            slotsHeading = UiKit.Label(slotsPage, UiKit.Font, 0, 0, ColumnWidth, 36, 23, UiKit.Paper, TextRole.Heading, true);
            UiText.Readable(slotsHeading, .16f);
            for (int i = 0; i < SaveSlots.Count; i++) rows[i] = BuildRow(i, 46 + i * RowStep);
            var (back, backLabel) = FrameKit.Tile(slotsPage, 0, 46 + SaveSlots.Count * RowStep, 200, 40, 16, Icon.ActOpen, Back, ButtonVoice.Back);
            captions.Add((backLabel, "title.back"));
            slotsBack = back;
        }

        private SlotRow BuildRow(int slot, float y)
        {
            var row = new SlotRow();
            var panel = ScreenKit.Panel(slotsPage, "Platz " + (slot + 1), 0, y, ColumnWidth - 8, RowHeight, 22);
            panel.color = Color.white;
            panel.raycastTarget = true;
            row.Play = panel.gameObject.AddComponent<Button>();
            row.Play.targetGraphic = panel;
            var colors = row.Play.colors;
            colors.pressedColor = UiKit.Selection;
            colors.colorMultiplier = 1;
            colors.fadeDuration = .08f;
            row.Play.colors = colors;
            ButtonSound.Give(row.Play, ButtonVoice.None);
            row.Play.onClick.AddListener(() => Play(slot));
            var rect = panel.rectTransform;
            row.Badge = UiKit.Box(rect, 14, 14, 50, 50, UiKit.Cyan);
            row.Badge.name = "Nummer";
            UiKit.Round(row.Badge, 25);
            row.Number = UiKit.Label(row.Badge.rectTransform, UiKit.Font, 0, 0, 50, 50, 24, UiKit.OnBright, TextRole.Title, true,
                TextAlignmentOptions.Center);
            row.Number.text = (slot + 1).ToString();
            row.Name = UiKit.Label(rect, UiKit.Font, 78, 6, 336, 26, 18, UiKit.Paper, TextRole.Heading, true);
            row.Stats = UiKit.Label(rect, UiKit.Font, 78, 32, ColumnWidth - 98, 21, 14, UiKit.Paper, TextRole.Value, false);
            row.Saved = UiKit.Label(rect, UiKit.Font, 78, 54, ColumnWidth - 98, 18, 12, UiKit.Muted, TextRole.Caption, false);
            // The row lights up like every tile while it is selected.
            ScreenKit.SetActive(row.Play, row.Name, false);
            panel.gameObject.AddComponent<FocusLight>().Label = row.Name;
            var (delete, deleteLabel) = ScreenKit.Pill(rect, ColumnWidth - 8 - 112, 7, 100, 26, 13, () => AskDelete(slot));
            ScreenKit.SetActive(delete, deleteLabel, false);
            captions.Add((deleteLabel, "title.delete"));
            row.Delete = delete;
            return row;
        }

        private void BuildInfo()
        {
            infoPage = PageRoot("Info");
            infoHeading = UiKit.Label(infoPage, UiKit.Font, 0, 0, ColumnWidth, 36, 23, UiKit.Paper, TextRole.Heading, true);
            UiText.Readable(infoHeading, .16f);
            var panel = ScreenKit.Panel(infoPage, "Infotext", 0, 46, ColumnWidth - 8, 250, 22);
            infoBody = UiKit.Label(panel.rectTransform, UiKit.Font, 20, 16, ColumnWidth - 48, 218, 15, UiKit.Paper, TextRole.Body, false,
                TextAlignmentOptions.TopLeft);
            infoBody.lineSpacing = 12;
            var (back, backLabel) = FrameKit.Tile(infoPage, 0, 308, 200, 40, 16, Icon.ActOpen, Back, ButtonVoice.Back);
            captions.Add((backLabel, "title.back"));
            infoBack = back;
        }

        private void BuildConfirm()
        {
            confirm = ScreenKit.Veil(root, "Löschen bestätigen", out var card, new Vector2(500, 236));
            confirm.GetComponent<Image>().raycastTarget = true;
            ScreenKit.Panel(card, "Karte", 0, 0, 500, 236, 26).color = UiKit.Deep;
            confirmText = UiKit.Label(card, UiKit.Font, 24, 22, 452, 40, 24, UiKit.Paper, TextRole.Title, true, TextAlignmentOptions.Center);
            confirmWarn = UiKit.Label(card, UiKit.Font, 32, 70, 436, 64, 15, UiKit.Muted, TextRole.Body, false, TextAlignmentOptions.Top);
            var (yes, yesLabel) = ScreenKit.Pill(card, 28, 160, 214, 46, 17, ConfirmDelete, ButtonVoice.None);
            // The one red tile: it cannot be undone.
            var danger = yes.colors;
            danger.normalColor = UiKit.Pink;
            danger.highlightedColor = danger.selectedColor = UiKit.Orange;
            yes.colors = danger;
            yesLabel.color = UiKit.OnBright;
            captions.Add((yesLabel, "title.deleteYes"));
            var (no, noLabel) = FrameKit.Tile(card, 258, 160, 214, 46, 17, Icon.StateCross, CancelDelete, ButtonVoice.Back);
            captions.Add((noLabel, "title.cancel"));
            confirmNo = no;
        }

        private static RectTransform Stretch(RectTransform parent, string name)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        private static Sprite gradient;

        /// <summary>Left-to-right shade (opaque left, clear from the middle on) that carries the menu column.</summary>
        private static Sprite Gradient
        {
            get
            {
                if (gradient) return gradient;
                const int width = 128;
                var texture = new Texture2D(width, 1, TextureFormat.RGBA32, false) { name = "Titel Verlauf", wrapMode = TextureWrapMode.Clamp };
                var pixels = new Color32[width];
                for (int x = 0; x < width; x++)
                {
                    float t = Mathf.Clamp01(x / (width * .62f));
                    float alpha = .9f * (1 - t * t * (3 - 2 * t));
                    pixels[x] = FrameKit.Fade(Color.white, (byte)(alpha * 255));
                }
                texture.SetPixels32(pixels);
                texture.Apply(false, true);
                gradient = Sprite.Create(texture, new Rect(0, 0, width, 1), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect);
                gradient.name = "Titel Verlauf";
                return gradient;
            }
        }

        // ------------------------------------------------------------------ opening, closing

        private void LateUpdate()
        {
            if (!mining) return;
            bool wanted = mining.TitleOpen;
            if (wanted != open)
            {
                open = wanted;
                if (open) Open();
                else Close();
            }
            if (!open) return;
            // Behind the settings panel and the character screen only the scene stays; the menu column returns with the title.
            bool ui = mining.Menu == FieldMenu.Title;
            if (ui != uiShown)
            {
                uiShown = ui;
                root.gameObject.SetActive(ui);
                if (ui) Focus();
            }
            if (!ui) return;
            if (hints != InputHints.Revision)
            {
                // Other device or binding: the key names in hint line and info page follow.
                hints = InputHints.Revision;
                language = -1;
            }
            Translate();
            string notice = Net.CrewSession.TakeNotice();
            if (notice != null) Say(notice);
            StepFade();
            ReadKeys();
        }

        private void Open()
        {
            openedAt = Time.unscaledTime;
            fadeFrom = -1;
            fade.color = Color.black;
            fade.gameObject.SetActive(true);
            pendingDelete = -1;
            confirm.gameObject.SetActive(false);
            ReadSlots();
            uiShown = false;
            ShowPage(Page.Main);
            ShowHint();
            if (!show) show = TitleShow.Begin(mining);
        }

        private void Close()
        {
            uiShown = false;
            root.gameObject.SetActive(false);
            if (show) show.End();
            show = null;
        }

        private void OnDestroy()
        {
            if (show) show.End();
        }

        /// <summary>The picture stays black until the scene behind it is built, then fades in.</summary>
        private void StepFade()
        {
            if (!fade.gameObject.activeSelf) return;
            float now = Time.unscaledTime;
            if (fadeFrom < 0)
            {
                if ((show && show.Ready) || now - openedAt > TitleShow.BuildPatience + .5f) fadeFrom = now;
                else return;
            }
            float alpha = 1 - Mathf.Clamp01((now - fadeFrom) / FadeSeconds);
            fade.color = FrameKit.Fade(Color.black, (byte)(alpha * alpha * 255));
            if (alpha <= 0) fade.gameObject.SetActive(false);
        }

        private void ReadKeys()
        {
            var keys = Keyboard.current;
            var pad = Gamepad.current;
            if (keys?.escapeKey.wasPressedThisFrame == true || pad?.buttonEast.wasPressedThisFrame == true)
            {
                if (pendingDelete >= 0 || Current != Page.Main) UiSound.Press(ButtonVoice.Back);
                Back();
            }
            // Mouse clicks on empty space drop the selection; keyboard and gamepad get it back on the next move.
            var events = EventSystem.current;
            if (events && !events.currentSelectedGameObject &&
                (keys?.upArrowKey.wasPressedThisFrame == true || keys?.downArrowKey.wasPressedThisFrame == true ||
                 keys?.tabKey.wasPressedThisFrame == true || pad?.dpad.up.wasPressedThisFrame == true ||
                 pad?.dpad.down.wasPressedThisFrame == true || (pad != null && Mathf.Abs(pad.leftStick.ReadValue().y) > .5f)))
                Focus();
        }

        // ------------------------------------------------------------------ pages

        /// <summary>Esc / B / "Back": closes the delete question, else returns to the main menu.</summary>
        public void Back()
        {
            if (pendingDelete >= 0) { CancelDelete(); return; }
            if (Current != Page.Main) ShowPage(Page.Main);
        }

        public void ShowPage(Page page)
        {
            Current = page;
            if (page != Page.Slots) Multiplayer = false;
            mainPage.gameObject.SetActive(page == Page.Main);
            slotsPage.gameObject.SetActive(page == Page.Slots);
            infoPage.gameObject.SetActive(page == Page.Info);
            language = -1;
            Translate();
            Focus();
        }

        /// <summary>The slot page; in multiplayer mode a slot opens the crew lobby with that expedition.</summary>
        public void OpenSlots(bool multiplayer)
        {
            Multiplayer = multiplayer;
            ShowPage(Page.Slots);
            ShowHint();
        }

        private void Focus()
        {
            var events = EventSystem.current;
            if (!events || !root.gameObject.activeInHierarchy) return;
            GameObject first = pendingDelete >= 0 ? confirmNo.gameObject
                : Current == Page.Info ? infoBack.gameObject
                : Current == Page.Slots ? rows[Mathf.Max(0, PreferredSlot())].Play.gameObject
                : (continueButton.gameObject.activeSelf ? continueButton : newButton).gameObject;
            events.SetSelectedGameObject(first);
        }

        private int PreferredSlot()
        {
            int recent = SaveSlots.MostRecent(slots);
            return recent >= 0 ? recent : SaveSlots.FirstEmpty(slots);
        }

        // ------------------------------------------------------------------ slots

        /// <summary>Reads the four slot summaries from the save folder.</summary>
        public void ReadSlots()
        {
            string folder = SaveSlots.Folder;
            for (int i = 0; i < SaveSlots.Count; i++) slots[i] = SaveSlots.Describe(folder, i);
            language = -1;
        }

        private void ContinueLatest()
        {
            int recent = SaveSlots.MostRecent(slots);
            if (recent >= 0) Play(recent);
        }

        private void StartNew()
        {
            int empty = SaveSlots.FirstEmpty(slots);
            if (empty >= 0) { Multiplayer = false; Play(empty); return; }
            UiSound.Denied();
            OpenSlots(false);
            Say(Localization.Text("title.full"));
        }

        /// <summary>
        /// Starts the slot: an empty one begins a new expedition on the untouched world, a used one loads its newest
        /// state. In multiplayer mode the slot becomes the lobby's expedition instead. A failed load stays on the title.
        /// </summary>
        public void Play(int slot)
        {
            if (!mining || mining.Menu != FieldMenu.Title || pendingDelete >= 0) return;
            var info = slots[slot] ?? (slots[slot] = SaveSlots.Describe(SaveSlots.Folder, slot));
            if (info.Exists && !info.Playable)
            {
                UiSound.Denied();
                Say(Localization.Text(info.Newer ? "title.slotNewer" : "title.slotDamaged"));
                return;
            }
            if (Multiplayer)
            {
                if (Net.CrewSession.Current != Net.CrewSession.Phase.None) return;
                SaveSlots.Select(slot);
                bool hosting = Net.CrewSession.HostSteam();
                if (hosting) SoundBoard.Play(SoundId.TitleSlot);
                else UiSound.Denied();
                Say(Localization.Text(hosting ? "lobby.creating" : "lobby.noSteam"));
                Net.CrewSession.TakeNotice();
                return;
            }
            SaveSlots.Select(slot);
            if (info.Exists)
            {
                mining.Crew.Load();
                if (mining.Crew.LastFailed) { UiSound.Denied(); Say(mining.Crew.Status); return; }
            }
            SoundBoard.Play(SoundId.TitleStart);
            mining.CloseMenu();
        }

        /// <summary>Opens the delete question for a used slot.</summary>
        public void AskDelete(int slot)
        {
            if (slots[slot] == null || !slots[slot].Exists) return;
            pendingDelete = slot;
            confirmText.text = Localization.Format("title.deleteAsk", SlotName(slot));
            confirmWarn.text = Localization.Text("title.deleteWarn");
            confirm.gameObject.SetActive(true);
            Focus();
        }

        public void CancelDelete()
        {
            pendingDelete = -1;
            confirm.gameObject.SetActive(false);
            Focus();
        }

        public void ConfirmDelete()
        {
            int slot = pendingDelete;
            if (slot < 0) return;
            pendingDelete = -1;
            confirm.gameObject.SetActive(false);
            try
            {
                SaveSlots.Delete(SaveSlots.Folder, slot);
                SoundBoard.Play(SoundId.TitleDelete);
                Say(Localization.Format("title.deleted", SlotName(slot)));
            }
            catch (Exception e) when (e is System.IO.IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("[Save] delete slot: " + e.Message);
                UiSound.Denied();
                Say(Localization.Text("title.deleteFailed"));
            }
            ReadSlots();
            Translate();
            Focus();
        }

        public static string SlotName(int slot) => Localization.Format("title.slotName", slot + 1);

        // ------------------------------------------------------------------ texts

        private void Say(string message)
        {
            statusIsHint = false;
            status.text = message;
        }

        private void ShowHint()
        {
            statusIsHint = true;
            bool pad = InputHints.Scheme == InputScheme.Gamepad;
            status.text = Multiplayer ? Localization.Text("title.multiHint")
                : UiText.Keys(Localization.Format("frame.titleKeys", pad ? PadSelect : DeskSelect, pad ? PadBack : InputHints.Raw(GuideKey.Pause)));
        }

        /// <summary>Submit and back keys of the menus (event system and <see cref="ReadKeys"/>, no input actions).</summary>
        private const string DeskSelect = "Enter", PadSelect = "A", PadBack = "B";

        private static string Controls(string key, string walk, InputScheme scheme) => Localization.Format(key, walk,
            InputHints.Key("Player/Attack", scheme), InputHints.Key("Player/Interact", scheme), InputHints.Raw(GuideKey.Pause, scheme));

        private const string DeskWalk = "WASD", PadWalk = "L-Stick";

        private static string Number(long value)
        {
            string text = value.ToString("#,0", CultureInfo.InvariantCulture);
            return Localization.Language == GameLanguage.German ? text.Replace(',', '.') : text;
        }

        private static string Date(DateTime utc) => utc.ToLocalTime().ToString(
            Localization.Language == GameLanguage.German ? "dd.MM.yyyy HH:mm" : "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

        private void Translate()
        {
            if (language == Localization.Revision) return;
            language = Localization.Revision;
            foreach (var (label, key) in captions) label.text = Localization.Text(key);
            string brand = Localization.Text("hud.brand");
            int space = brand.IndexOf(' ');
            logo.text = space < 0 ? brand : brand.Substring(0, space) + " " + UiKit.LightTag + brand.Substring(space + 1) + UiKit.EndTag;
            tagline.text = Localization.Text("title.tagline");
            version.text = Localization.Format("title.version", Application.version, ExpeditionSnapshot.CurrentVersion);
            slotsHeading.text = Localization.Text(Multiplayer ? "title.multiHeading" : "title.slotsHeading");
            infoHeading.text = Localization.Text("title.info");
            infoBody.text = UiText.Keys(Controls("frame.controlsDesk", DeskWalk, InputScheme.KeyboardMouse) + "\n" +
                Controls("frame.controlsPad", PadWalk, InputScheme.Gamepad) + "\n\n" + Localization.Text("title.infoSaves")) + "\n\n" +
                Localization.Text("title.infoCredits");
            if (statusIsHint) ShowHint();

            int recent = SaveSlots.MostRecent(slots);
            continueButton.gameObject.SetActive(recent >= 0);
            continueInfo.gameObject.SetActive(recent >= 0);
            if (recent >= 0)
                continueInfo.text = SlotName(recent) + "\n" + SaveSlots.PlayTime(slots[recent].PlaySeconds);
            // The first shown button carries the ochre symbol: continue when there is a save, else the new expedition.
            float y = 0;
            for (int i = 0; i < mainButtons.Length; i++)
            {
                var button = mainButtons[i];
                if (!button.gameObject.activeSelf) continue;
                ((RectTransform)button.transform).anchoredPosition = new Vector2(0, -y);
                if (i < 2)
                    button.transform.Find("Symbol").GetComponent<Image>().sprite =
                        IconKit.Get(i == 0 ? Icon.ActWalk : Icon.ActMine, y == 0 ? UiKit.Selection : UiKit.Paper);
                y += MenuStep;
            }
            for (int i = 0; i < rows.Length; i++) Describe(rows[i], slots[i], i);
        }

        private void Describe(SlotRow row, SlotInfo info, int slot)
        {
            row.Name.text = SlotName(slot);
            bool used = info != null && info.Exists;
            row.Delete.gameObject.SetActive(used);
            row.Badge.color = used ? UiKit.Cyan : UiKit.Ink;
            row.Number.color = used ? UiKit.OnBright : UiKit.Muted;
            if (!used)
            {
                row.Stats.text = Localization.Text("title.slotEmpty");
                row.Stats.color = UiKit.Mint;
                row.Saved.text = Localization.Text(Multiplayer ? "title.slotEmptyCrew" : "title.slotEmptyHint");
                return;
            }
            if (!info.Playable)
            {
                row.Stats.text = Localization.Text(info.Newer ? "title.slotNewer" : "title.slotDamaged");
                row.Stats.color = UiKit.Pink;
                row.Saved.text = Localization.Format("title.slotSaved", Date(info.SavedUtc));
                return;
            }
            row.Stats.color = UiKit.Paper;
            row.Stats.text = Localization.Format("title.slotStats", SaveSlots.PlayTime(info.PlaySeconds), Number(info.Credits), info.Contracts,
                Number(info.Delivered / HarvestInventory.CubicMetre));
            string saved = Localization.Format("title.slotSaved", Date(info.SavedUtc));
            if (info.Crew > 1) saved += " · " + Localization.Format("title.slotCrew", info.Crew);
            if (info.FinaleDone) saved += " · " + Localization.Text("title.slotDone");
            if (info.Developer) saved += " · " + Localization.Text("title.slotDev");
            row.Saved.text = saved;
        }
    }
}
