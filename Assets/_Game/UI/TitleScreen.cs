using System;
using System.Globalization;
using PlanetHarvest.Audio;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// The start screen (ENTSCHEIDUNGEN.md #260): one housing (<see cref="CasingFrame"/>) on the left over the live planet,
    /// as large as the page it shows, while a small crew works a dig site (<see cref="TitleShow"/>). Pages: main menu
    /// (continue, new expedition, expeditions, multiplayer, settings, controls and info, quit), the four save slots
    /// (<see cref="SaveSlots"/>; play, start new, delete with confirmation; in multiplayer mode the chosen slot opens a
    /// Steam lobby) and the info page.
    /// A slot is either empty (a new expedition starts there) or used (it continues); starting over means deleting it.
    /// Keyboard, mouse and gamepad: arrows/stick move, Enter/A confirms, Esc/B steps back.
    /// </summary>
    public sealed class TitleScreen : MonoBehaviour
    {
        public enum Page { Main, Slots, Info }

        private const string MainName = "Hauptmenü", SlotsName = "Expeditionen", InfoName = "Info";
        private const float FadeSeconds = .7f, Left = 48, StatusHeight = 46;
        /// <summary>Main page: width of the plate and of its content, height of the head with the brand, step of the keys.</summary>
        private const float MainWidth = 460, MainInner = MainWidth - CasingKit.Pad * 2, MainHead = 104, LastHeight = 44, KeyStep = CasingKit.KeyHeight + 6;
        /// <summary>Slot page and info page: width, cards on the glass, the "back" key at the bottom.</summary>
        private const float PageWidth = 600, PageInner = PageWidth - CasingKit.Pad * 2, CardHeight = 82, CardStep = CardHeight + 6, BackWidth = 160,
            SlotsGlass = SaveSlots.Count * CardStep - 6 + CasingKit.Gap * 2, InfoGlass = 250;

        private EarthMining mining;
        private RectTransform root;
        private CasingWindow mainWindow, slotsWindow, infoWindow;
        private ConfirmCard confirm;
        private Image fade, statusSlot, lastPane;
        private TextMeshProUGUI tagline, status, version, infoBody, lastName, lastTime;
        /// <summary>Every key of the title; the ones with a localization key are written by <see cref="Translate"/>.</summary>
        private readonly System.Collections.Generic.List<(CasingKey key, string text)> keys =
            new System.Collections.Generic.List<(CasingKey, string)>();
        private CasingKey continueKey, newKey, slotsBack, infoBack;
        private readonly CasingKey[] mainKeys = new CasingKey[7];
        private readonly SlotRow[] rows = new SlotRow[SaveSlots.Count];
        private readonly SlotInfo[] slots = new SlotInfo[SaveSlots.Count];
        private TitleShow show;
        private int language = -1, pendingDelete = -1, hints = -1;
        private bool open, uiShown, statusIsHint;
        private float openedAt, fadeFrom = -1;

        private sealed class SlotRow
        {
            public Button Play;
            /// <summary>The yellow key of the page: only the newest save carries it, without one the first empty slot.</summary>
            public CasingKey Start;
            public CasingKey Delete;
            public TextMeshProUGUI Number, Name, Stats, Saved;
        }

        /// <summary>
        /// Small housing that asks before something is done for good: the question as its title, what follows from it on the
        /// glass, "no" on the left and the yellow "yes" on the right. Keyboard and gamepad start on "no".
        /// </summary>
        private sealed class ConfirmCard
        {
            private const float Width = 460, Glass = 64;
            private readonly CasingWindow window;
            private readonly TextMeshProUGUI consequence;
            private readonly CasingKey yes, no;

            public GameObject First => no.Object;

            public ConfirmCard(RectTransform screen, string name, UnityAction confirm, UnityAction cancel, ButtonVoice voice)
            {
                const float inner = Width - CasingKit.Pad * 2, half = (inner - CasingKit.Gap) * .5f, keyTop = Glass + CasingKit.Gap;
                window = CasingFrame.Window(screen, name, new Vector2(Width, 200), WindowPlace.Centre, cancel);
                Fit(window, Width, keyTop + CasingKit.KeyHeight);
                var pane = CasingKit.Pane(window.Main, "Glas", 0, 0, inner, Glass, false);
                consequence = CasingKit.Text(pane.rectTransform, "Folge", 14, 6, inner - 28, Glass - 12, 15, CasingKit.Cream, TextRole.Body);
                no = CasingControls.Key(window.Main, name + ":Nein", 0, keyTop, half, CasingKit.KeyHeight, cancel, KeyLook.Plain, ButtonVoice.Back);
                yes = CasingControls.Key(window.Main, name + ":Ja", half + CasingKit.Gap, keyTop, half, CasingKit.KeyHeight, confirm, KeyLook.Primary, voice);
                // The selection stays inside the question: nothing behind the veil can be reached.
                Link(no.Button, null, null, null, yes.Button);
                Link(yes.Button, null, null, no.Button, null);
                Link(window.Close.Button, null, no.Button, null, null);
            }

            public void Open(string question, string follows, string confirm, string cancel)
            {
                window.SetTitle(question);
                consequence.text = follows;
                yes.SetText(confirm);
                no.SetText(cancel);
                window.Root.gameObject.SetActive(true);
                // Texts measure themselves only while they are shown.
                yes.Refit();
                no.Refit();
            }

            public void Close() => window.Root.gameObject.SetActive(false);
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

            BuildMain();
            BuildSlots();
            BuildInfo();
            confirm = new ConfirmCard(root, "Löschen bestätigen", ConfirmDelete, CancelDelete, ButtonVoice.None);

            fade = Stretch(root, "Blende").gameObject.AddComponent<Image>();
            fade.color = Color.black;
            fade.raycastTarget = false;
        }

        /// <summary>The housing of a page at the left edge; it stays hidden until the page is shown.</summary>
        private CasingWindow PageWindow(string name, float width, UnityAction close, float head)
        {
            var window = CasingFrame.Window(root, name, new Vector2(width, 480), WindowPlace.DockLeft, close, false, head);
            window.Card.anchoredPosition = new Vector2(Left, 0);
            return window;
        }

        /// <summary>Gives a window the height its content needs.</summary>
        private static void Fit(CasingWindow window, float width, float content) =>
            window.Resize(new Vector2(width, content + window.Size.y - window.BodySize.y));

        /// <summary>Where the arrows and the d-pad go from a control.</summary>
        private static void Link(Button button, Selectable up, Selectable down, Selectable left, Selectable right) =>
            button.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit, selectOnUp = up, selectOnDown = down, selectOnLeft = left, selectOnRight = right
            };

        private void BuildMain()
        {
            mainWindow = PageWindow(MainName, MainWidth, null, MainHead);
            // The head is the nameplate of the machine: the brand, large, with the motto below it.
            CasingFrame.Span(mainWindow.Title.rectTransform, 26, 12, 26, 54);
            UiText.Apply(mainWindow.Title, TextRole.Title, 46);
            tagline = CasingKit.Text(mainWindow.Head, "Motto", 28, 68, MainWidth - 54, 24, 15, CasingKit.Cream, TextRole.Heading);

            lastPane = CasingKit.Pane(mainWindow.Main, "Letzte Expedition", 0, 0, MainInner, LastHeight, false);
            lastName = CasingKit.Text(lastPane.rectTransform, "Name", 16, 0, 220, LastHeight, 16, CasingKit.Cream, TextRole.Value, true);
            lastTime = CasingKit.Text(lastPane.rectTransform, "Spielzeit", 244, 0, MainInner - 260, LastHeight, 16, CasingKit.Readout, TextRole.Value, true,
                TextAlignmentOptions.MidlineRight);

            continueKey = MenuKey(0, "Fortsetzen", Icon.ActWalk, "title.continue", ContinueLatest, ButtonVoice.None);
            newKey = MenuKey(1, "Neue Expedition", Icon.ActMine, "title.new", StartNew, ButtonVoice.None);
            MenuKey(2, "Spielstände", Icon.ActLoad, "title.expeditions", () => OpenSlots(false));
            MenuKey(3, "Mehrspieler", Icon.ActLink, "title.multiplayer", () => OpenSlots(true));
            MenuKey(4, "Einstellungen", Icon.ActList, "title.settings", () => mining.OpenMenu(FieldMenu.Settings));
            MenuKey(5, "Steuerung", Icon.StateQuestion, "title.info", () => ShowPage(Page.Info));
            MenuKey(6, "Beenden", Icon.ActPower, "title.quit", Application.Quit);

            // One status line for all pages: it moves to the page that is shown (PlaceStatus), so a message survives a page change.
            statusSlot = CasingKit.Sunk(mainWindow.Main, "Meldung", 0, 0, MainInner, StatusHeight);
            status = CasingKit.Text(statusSlot.rectTransform, "Text", 12, 3, MainInner - 24, StatusHeight - 6, 13, CasingKit.Cream, TextRole.Hint);

            var plaque = CasingKit.Sunk(mainWindow.Root, "Version", 0, 0, 236, 26);
            var corner = plaque.rectTransform;
            corner.anchorMin = corner.anchorMax = corner.pivot = new Vector2(1, 0);
            corner.anchoredPosition = new Vector2(-16, 14);
            version = CasingKit.Text(corner, "Text", 10, 0, 216, 26, 12, CasingKit.Dim, TextRole.Caption, false, TextAlignmentOptions.Center);
        }

        private CasingKey MenuKey(int index, string name, Icon icon, string text, UnityAction action, ButtonVoice voice = ButtonVoice.Click)
        {
            var key = CasingControls.Key(mainWindow.Main, name, 0, index * KeyStep, MainInner, CasingKit.KeyHeight, action, KeyLook.Plain, voice, 17);
            key.SetSymbol(IconKit.Get(icon, CasingKit.Cream));
            keys.Add((key, text));
            mainKeys[index] = key;
            return key;
        }

        private CasingKey BackKey(CasingWindow window, float x, float y, KeyLook look)
        {
            var key = CasingControls.Key(window.Main, "Zurück", x, y, BackWidth, CasingKit.KeyHeight, Back, look, ButtonVoice.Back);
            key.SetGlyph(CasingGlyph.Back);
            keys.Add((key, "title.back"));
            return key;
        }

        private void BuildSlots()
        {
            slotsWindow = PageWindow(SlotsName, PageWidth, Back, 0);
            Fit(slotsWindow, PageWidth, SlotsGlass + CasingKit.Gap + CasingKit.KeyHeight);
            var glass = CasingKit.Pane(slotsWindow.Main, "Glas", 0, 0, PageInner, SlotsGlass, false);
            for (int i = 0; i < SaveSlots.Count; i++) rows[i] = BuildRow(glass.rectTransform, i, CasingKit.Gap + i * CardStep);
            slotsBack = BackKey(slotsWindow, 0, SlotsGlass + CasingKit.Gap, KeyLook.Plain);
        }

        /// <summary>One slot: a card on the glass. A click on it plays the slot; its own keys start or delete it.</summary>
        private SlotRow BuildRow(RectTransform glass, int slot, float y)
        {
            const float cardWidth = PageInner - CasingKit.Gap * 2, width = cardWidth - 6, height = CardHeight - 6, textLeft = 72;
            var row = new SlotRow();
            var card = CasingKit.Tile(glass, "Karte " + (slot + 1), CasingKit.Gap, y, cardWidth, CardHeight);
            row.Play = CasingControls.ListRow(card.rectTransform, "Platz " + (slot + 1), 3, 3, width, height, () => Play(slot), ButtonVoice.None);
            CasingControls.Focus((Image)row.Play.targetGraphic, null);
            var rect = (RectTransform)row.Play.transform;
            var badge = CasingKit.Sunk(rect, "Nummer", 11, 13, 50, 50);
            row.Number = CasingKit.Text(badge.rectTransform, "Text", 0, 0, 50, 50, 24, CasingKit.Readout, TextRole.Title, true, TextAlignmentOptions.Center);
            row.Number.text = (slot + 1).ToString();
            row.Name = CasingKit.Text(rect, "Name", textLeft, 4, width - textLeft - 254, 28, 18, CasingKit.Cream, TextRole.Heading, true);
            row.Stats = CasingKit.Text(rect, "Werte", textLeft, 35, width - textLeft - 8, 21, 14, CasingKit.Cream, TextRole.Value);
            row.Saved = CasingKit.Text(rect, "Gespeichert", textLeft, 56, width - textLeft - 8, 18, 12, CasingKit.Dim, TextRole.Caption);
            row.Start = CasingControls.Key(rect, "Starten", width - DeleteWidth - StartWidth - 16, 4, StartWidth, 30, () => Play(slot), KeyLook.Primary,
                ButtonVoice.None, 14);
            keys.Add((row.Start, null));
            row.Delete = CasingControls.Key(rect, "Löschen", width - DeleteWidth - 8, 4, DeleteWidth, 30, () => AskDelete(slot), KeyLook.Plain,
                ButtonVoice.Click, 13);
            keys.Add((row.Delete, "title.delete"));
            return row;
        }

        private const float StartWidth = 136, DeleteWidth = 96;

        private void BuildInfo()
        {
            infoWindow = PageWindow(InfoName, PageWidth, Back, 0);
            Fit(infoWindow, PageWidth, InfoGlass + CasingKit.Gap + CasingKit.KeyHeight);
            var glass = CasingKit.Pane(infoWindow.Main, "Infotext", 0, 0, PageInner, InfoGlass, false);
            infoBody = CasingKit.Text(glass.rectTransform, "Text", 18, 14, PageInner - 36, InfoGlass - 28, 15, CasingKit.Cream, TextRole.Body, false,
                TextAlignmentOptions.TopLeft);
            infoBody.lineSpacing = 12;
            infoBack = BackKey(infoWindow, PageInner - BackWidth, InfoGlass + CasingKit.Gap, KeyLook.Primary);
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
                if (ui)
                {
                    Refit();
                    Focus();
                }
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
            confirm.Close();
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
            fade.color = new Color(0, 0, 0, alpha * alpha);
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
            mainWindow.Root.gameObject.SetActive(page == Page.Main);
            slotsWindow.Root.gameObject.SetActive(page == Page.Slots);
            infoWindow.Root.gameObject.SetActive(page == Page.Info);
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
            GameObject first = pendingDelete >= 0 ? confirm.First
                : Current == Page.Info ? infoBack.Object
                : Current == Page.Slots ? rows[Mathf.Max(0, PreferredSlot())].Play.gameObject
                : (continueKey.Object.activeSelf ? continueKey : newKey).Object;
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
            confirm.Open(Localization.Format("title.deleteAsk", SlotName(slot)), Localization.Text("title.deleteWarn"),
                Localization.Text("title.deleteYes"), Localization.Text("title.cancel"));
            Focus();
        }

        public void CancelDelete()
        {
            pendingDelete = -1;
            confirm.Close();
            Focus();
        }

        public void ConfirmDelete()
        {
            int slot = pendingDelete;
            if (slot < 0) return;
            pendingDelete = -1;
            confirm.Close();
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
            foreach (var (key, text) in keys)
                if (text != null) key.SetText(Localization.Text(text));
            mainWindow.SetTitle(Localization.Text("hud.brand"));
            tagline.text = Localization.Text("title.tagline");
            version.text = Localization.Format("title.version", Application.version, ExpeditionSnapshot.CurrentVersion);
            slotsWindow.SetTitle(Localization.Text(Multiplayer ? "title.multiHeading" : "title.slotsHeading"));
            infoWindow.SetTitle(Localization.Text("title.info"));
            infoBody.text = UiText.Keys(Controls("frame.controlsDesk", DeskWalk, InputScheme.KeyboardMouse) + "\n" +
                Controls("frame.controlsPad", PadWalk, InputScheme.Gamepad) + "\n\n" + Localization.Text("title.infoSaves")) + "\n\n" +
                Localization.Text("title.infoCredits");
            if (statusIsHint) ShowHint();

            float bottom = ArrangeMain(SaveSlots.MostRecent(slots));
            int preferred = PreferredSlot();
            for (int i = 0; i < rows.Length; i++) Describe(rows[i], slots[i], i, i == preferred);
            LinkSlots();
            switch (Current)
            {
                case Page.Slots:
                    PlaceStatus(slotsWindow, BackWidth + CasingKit.Gap, SlotsGlass + CasingKit.Gap, PageInner - BackWidth - CasingKit.Gap);
                    break;
                case Page.Info:
                    PlaceStatus(infoWindow, 0, InfoGlass + CasingKit.Gap, PageInner - BackWidth - CasingKit.Gap);
                    break;
                default:
                    PlaceStatus(mainWindow, 0, bottom, MainInner);
                    break;
            }
            Refit();
        }

        /// <summary>
        /// Stacks the main page: with a save the last expedition and the yellow "continue" on top, else "new expedition" is
        /// the yellow key. The plate gets the height that is left. Returns where the status line goes.
        /// </summary>
        private float ArrangeMain(int recent)
        {
            bool saved = recent >= 0;
            continueKey.Show(saved);
            lastPane.gameObject.SetActive(saved);
            if (saved)
            {
                lastName.text = SlotName(recent);
                lastTime.text = SaveSlots.PlayTime(slots[recent].PlaySeconds);
            }
            Colour(continueKey, Icon.ActWalk, true);
            Colour(newKey, Icon.ActMine, !saved);
            float y = saved ? LastHeight + CasingKit.Gap : 0;
            foreach (var key in mainKeys)
            {
                if (!key.Object.activeSelf) continue;
                key.Place(0, y, MainInner);
                y += KeyStep;
            }
            Fit(mainWindow, MainWidth, y + StatusHeight);
            return y;
        }

        private static void Colour(CasingKey key, Icon icon, bool main)
        {
            key.SetLook(main ? KeyLook.Primary : KeyLook.Plain);
            key.SetSymbol(IconKit.Get(icon, main ? CasingKit.OnPrimary : CasingKit.Cream));
        }

        /// <summary>Puts the status line into the window that is shown.</summary>
        private void PlaceStatus(CasingWindow window, float x, float y, float width)
        {
            var rect = statusSlot.rectTransform;
            rect.SetParent(window.Main, false);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, StatusHeight);
            CasingKit.Slice(statusSlot, CasingArt.Slot);
            status.rectTransform.sizeDelta = new Vector2(width - 24, StatusHeight - 6);
        }

        /// <summary>Texts measure themselves only while they are shown: lays the visible keys out again.</summary>
        private void Refit()
        {
            foreach (var (key, _) in keys)
                if (key.Object.activeInHierarchy) key.Refit();
        }

        /// <summary>Up and down move from card to card, right and left between a card and its keys.</summary>
        private void LinkSlots()
        {
            for (int i = 0; i < rows.Length; i++)
            {
                var row = rows[i];
                Selectable up = i > 0 ? rows[i - 1].Play : slotsWindow.Close.Button;
                Selectable down = i < rows.Length - 1 ? rows[i + 1].Play : slotsBack.Button;
                Selectable start = row.Start.Object.activeSelf ? row.Start.Button : null, delete = row.Delete.Object.activeSelf ? row.Delete.Button : null;
                Link(row.Play, up, down, null, start ? start : delete);
                Link(row.Start.Button, up, down, row.Play, delete);
                Link(row.Delete.Button, up, down, start ? start : row.Play, null);
            }
            Link(slotsBack.Button, rows[rows.Length - 1].Play, null, null, null);
            Link(slotsWindow.Close.Button, null, rows[0].Play, null, null);
        }

        private void Describe(SlotRow row, SlotInfo info, int slot, bool preferred)
        {
            row.Name.text = SlotName(slot);
            bool used = info != null && info.Exists;
            row.Delete.Show(used);
            row.Start.Show(preferred);
            row.Start.SetText(Localization.Text(Multiplayer ? "title.openLobby" : used ? "title.continue" : "title.start"));
            float right = ((RectTransform)row.Play.transform).sizeDelta.x - 8;
            row.Start.Place(right - StartWidth - (used ? DeleteWidth + CasingKit.Gap : 0), 4, StartWidth);
            row.Number.color = used ? CasingKit.Readout : CasingKit.Dim;
            if (!used)
            {
                row.Stats.text = Localization.Text("title.slotEmpty");
                row.Stats.color = CasingKit.LampOk;
                row.Saved.text = Localization.Text(Multiplayer ? "title.slotEmptyCrew" : "title.slotEmptyHint");
                return;
            }
            if (!info.Playable)
            {
                row.Stats.text = Localization.Text(info.Newer ? "title.slotNewer" : "title.slotDamaged");
                row.Stats.color = CasingKit.LampFault;
                row.Saved.text = Localization.Format("title.slotSaved", Date(info.SavedUtc));
                return;
            }
            row.Stats.color = CasingKit.Cream;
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
