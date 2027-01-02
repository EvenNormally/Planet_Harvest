using System;
using System.Collections.Generic;
using PlanetHarvest.Audio;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>Where a window stands on the screen.</summary>
    public enum WindowPlace
    {
        /// <summary>In the middle over a dimmed game.</summary>
        Centre,
        /// <summary>At the right edge, the world stays in view (device windows).</summary>
        DockRight,
        DockLeft
    }

    /// <summary>
    /// One window of the "Gehäuse" look (ENTSCHEIDUNGEN.md #594, #596). From top to bottom: the head on the paint (title,
    /// below it a lamp with one sentence, on the right "more" and the cross), a seam, then the body, which belongs to the
    /// screen that owns the window. The window has the size its content needs: <see cref="Resize"/> changes it at any
    /// time and every part of the frame follows. Pages (<see cref="AddPage"/>) take the place of the body for a setting
    /// that needs room (#598); Esc and B go back to the body before they close the window.
    /// </summary>
    public sealed class CasingWindow
    {
        /// <summary>Switches the window on and off (for a centred one this is the dimming veil).</summary>
        public RectTransform Root;
        public RectTransform Card, Head, Body, Seam;
        /// <summary>What the body shows when no page is open. Build the content of the window in here.</summary>
        public RectTransform Main;
        public Image Paint, Lamp;
        public TextMeshProUGUI Title, Status;
        public CasingKey Close, More;
        /// <summary>Called after a page opened or closed (to choose what keyboard and gamepad stand on).</summary>
        public Action PageChanged;
        private readonly List<RectTransform> pages = new List<RectTransform>();
        private RectTransform shown;
        private GameObject opener;
        internal float HeadHeight;

        public Vector2 Size => Card.sizeDelta;
        /// <summary>Room for the content: what is left inside the edge and below the head.</summary>
        public Vector2 BodySize => new Vector2(Card.sizeDelta.x - CasingKit.Pad * 2, Card.sizeDelta.y - HeadHeight - CasingKit.Gap - CasingKit.Pad);
        /// <summary>The page that covers the body now; null = none.</summary>
        public RectTransform Page => shown;

        public void Resize(Vector2 size)
        {
            if (Card.sizeDelta != size) Card.sizeDelta = size;
        }

        /// <summary>Gives the head another height (a window whose head loses or gains a row); the body follows.</summary>
        public void SetHead(float head)
        {
            if (Mathf.Approximately(HeadHeight, head)) return;
            HeadHeight = head;
            Head.sizeDelta = new Vector2(0, head);
            if (Seam) CasingFrame.Span(Seam, CasingKit.Pad + 2, head - 6, CasingKit.Pad + 2, 1.5f);
            CasingKit.Stretch(Body, CasingKit.Pad, head + CasingKit.Gap, CasingKit.Pad, CasingKit.Pad);
        }

        public void SetTitle(string text)
        {
            if (Title.text != text) Title.text = text;
        }

        /// <summary>The sentence under the title with its lamp; an empty text hides both.</summary>
        public void SetStatus(string text, Color32 lamp, bool alarm)
        {
            bool there = !string.IsNullOrEmpty(text);
            if (Status.gameObject.activeSelf != there) Status.gameObject.SetActive(there);
            var socket = Lamp.transform.parent.gameObject;
            if (socket.activeSelf != there) socket.SetActive(there);
            if (!there) return;
            if (Status.text != text) Status.text = text;
            CasingKit.SetLamp(Lamp, lamp, alarm);
        }

        /// <summary>A page that can take the place of the body. It is as large as the body and starts hidden.</summary>
        public RectTransform AddPage(string name)
        {
            var page = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            page.SetParent(Body, false);
            CasingKit.Stretch(page, 0, 0, 0, 0);
            page.gameObject.SetActive(false);
            pages.Add(page);
            return page;
        }

        /// <summary>Shows <paramref name="page"/> instead of the body; null shows the body again.</summary>
        public void Show(RectTransform page)
        {
            if (shown == page) return;
            var events = EventSystem.current;
            // The control that opened the first page gets the focus back when the body returns.
            if (page && !shown) opener = events ? events.currentSelectedGameObject : null;
            shown = page;
            Main.gameObject.SetActive(!page);
            foreach (var other in pages) if (other.gameObject.activeSelf != (other == page)) other.gameObject.SetActive(other == page);
            if (page) CasingBack.Enter(this, () => Show(null), () => Card && Card.gameObject.activeInHierarchy);
            else CasingBack.Leave(this);
            if (!page)
            {
                if (events && opener && opener.activeInHierarchy) events.SetSelectedGameObject(opener);
                opener = null;
            }
            PageChanged?.Invoke();
        }

        /// <summary>The window closes or shows something else: back to the body, lists shut.</summary>
        public void Reset()
        {
            if (shown) Show(null);
        }
    }

    /// <summary>
    /// Builds the windows of the "Gehäuse" look: every menu and every device window stands in one of these
    /// (ENTSCHEIDUNGEN.md #594), so title, cross, seam and edge are the same everywhere.
    /// </summary>
    public static class CasingFrame
    {
        public const string CloseName = "Fenster:Schließen", MoreName = "Fenster:Mehr";
        /// <summary>Head with a title only (menus), and with title and status line (devices).</summary>
        public const float PlainHead = 58, FullHead = CasingKit.Head;
        private const float GlyphKey = 34, Margin = 16;

        /// <summary>
        /// New window under <paramref name="screen"/>, hidden. <paramref name="close"/> is what the cross does (null = no
        /// cross). <paramref name="status"/> adds the line with the lamp under the title.
        /// </summary>
        public static CasingWindow Window(RectTransform screen, string name, Vector2 size, WindowPlace place, UnityAction close, bool status = false,
            float head = 0)
        {
            var root = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            root.SetParent(screen, false);
            CasingKit.Stretch(root, 0, 0, 0, 0);
            if (place == WindowPlace.Centre)
            {
                var dim = root.gameObject.AddComponent<Image>();
                dim.color = new Color32(8, 9, 16, 140);
            }
            var card = (RectTransform)new GameObject(name + " · Karte", typeof(RectTransform)).transform;
            card.SetParent(root, false);
            switch (place)
            {
                case WindowPlace.DockRight:
                    card.anchorMin = card.anchorMax = card.pivot = new Vector2(1, .5f);
                    card.anchoredPosition = new Vector2(-Margin, 0);
                    break;
                case WindowPlace.DockLeft:
                    card.anchorMin = card.anchorMax = card.pivot = new Vector2(0, .5f);
                    card.anchoredPosition = new Vector2(Margin, 0);
                    break;
                default:
                    card.anchorMin = card.anchorMax = card.pivot = new Vector2(.5f, .5f);
                    break;
            }
            card.sizeDelta = size;
            card.gameObject.AddComponent<UiFader>();
            card.gameObject.AddComponent<FitToScreen>();
            var window = Dress(card, name, close, status, head);
            window.Root = root;
            card.GetComponent<CasingNavigator>().KeepFocus = true;
            root.gameObject.SetActive(false);
            return window;
        }

        /// <summary>
        /// Turns a card that stands somewhere already into a window (pages of the title, cards of the lobby).
        /// <paramref name="head"/> above 0 gives the head another height (a window that adds rows of its own to it).
        /// </summary>
        public static CasingWindow Dress(RectTransform card, string name, UnityAction close, bool status = false, float head = 0)
        {
            if (head <= 0) head = status ? FullHead : PlainHead;
            var window = new CasingWindow { Root = card, Card = card, HeadHeight = head };
            window.Paint = CasingKit.Plate(card, name);
            card.gameObject.AddComponent<CasingCard>().Window = window;
            card.gameObject.AddComponent<CasingNavigator>();

            var top = (RectTransform)new GameObject("Kopf", typeof(RectTransform)).transform;
            top.SetParent(card, false);
            top.anchorMin = new Vector2(0, 1);
            top.anchorMax = new Vector2(1, 1);
            top.pivot = new Vector2(.5f, 1);
            top.anchoredPosition = Vector2.zero;
            top.sizeDelta = new Vector2(0, head);
            window.Head = top;

            float keys = close != null ? GlyphKey + CasingKit.Pad + 8 : CasingKit.Pad;
            window.Title = CasingKit.Text(top, "Titel", 0, 0, 10, 36, 26, CasingKit.Cream, TextRole.Title, true);
            Span(window.Title.rectTransform, CasingKit.Pad + 6, status ? 9 : 11, keys, 36);
            var lamp = CasingKit.Lamp(top, "Lampe", CasingKit.Pad + 8, 49, 14);
            window.Lamp = lamp;
            window.Status = CasingKit.Text(top, "Zustand", 0, 0, 10, 22, 14, CasingKit.Cream, TextRole.Caption, true);
            Span(window.Status.rectTransform, CasingKit.Pad + 30, 45, keys, 22);
            window.Status.gameObject.SetActive(false);
            lamp.transform.parent.gameObject.SetActive(false);

            if (close != null)
            {
                window.Close = CasingControls.Glyph(top, CloseName, 0, 0, GlyphKey, CasingGlyph.Cross, close, ButtonVoice.Back);
                Corner(window.Close.Rect, CasingKit.Pad, 12);
            }
            window.More = CasingControls.Glyph(top, MoreName, 0, 0, GlyphKey, CasingGlyph.More, null, ButtonVoice.Tab);
            Corner(window.More.Rect, CasingKit.Pad + (close != null ? GlyphKey + 6 : 0), 12);
            window.More.Show(false);

            var seam = CasingKit.Seam(top, 0, head - 6, 10);
            Span(seam, CasingKit.Pad + 2, head - 6, CasingKit.Pad + 2, 1.5f);
            window.Seam = seam;

            var body = (RectTransform)new GameObject("Rumpf", typeof(RectTransform)).transform;
            body.SetParent(card, false);
            CasingKit.Stretch(body, CasingKit.Pad, head + CasingKit.Gap, CasingKit.Pad, CasingKit.Pad);
            window.Body = body;
            var main = (RectTransform)new GameObject("Inhalt", typeof(RectTransform)).transform;
            main.SetParent(body, false);
            CasingKit.Stretch(main, 0, 0, 0, 0);
            window.Main = main;
            return window;
        }

        /// <summary>Lets a part of the head span the width: <paramref name="left"/> and <paramref name="right"/> from the edges.</summary>
        public static void Span(RectTransform rect, float left, float top, float right, float height)
        {
            rect.anchorMin = new Vector2(0, 1);
            rect.anchorMax = new Vector2(1, 1);
            rect.pivot = new Vector2(0, 1);
            rect.offsetMin = new Vector2(left, -top - height);
            rect.offsetMax = new Vector2(-right, -top);
        }

        /// <summary>Hangs a part into the upper right corner.</summary>
        public static void Corner(RectTransform rect, float right, float top)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1, 1);
            rect.anchoredPosition = new Vector2(-right, -top);
        }
    }

    /// <summary>
    /// The page of a window that picks from a list (ENTSCHEIDUNGEN.md #598): any number of materials, receivers, areas,
    /// each with its picture and a check box, in a list that scrolls. Several can be chosen at once and are applied
    /// together with "Übernehmen" (a guest sends one request, not one per click); a list with one choice applies the
    /// row that is clicked. One page serves every list of its window.
    /// </summary>
    public sealed class CasingPick
    {
        public const string PageName = "Auswahlseite", RowName = "Zeile:", ApplyName = "Auswahl:Übernehmen", CancelName = "Auswahl:Abbrechen",
            ResetName = "Auswahl:Zurücksetzen", BackName = "Auswahl:Zurück";
        private const float RowHeight = 44, HeadHeight = 52, FootHeight = 40;

        private readonly CasingWindow window;
        private RectTransform page, content, viewport;
        private Image pane;
        private TextMeshProUGUI title, tally;
        private CasingKey back, reset, apply, cancel;
        private ScrollRect scroll;
        private readonly List<Row> rows = new List<Row>();
        private bool[] state = new bool[16];
        private int count;
        private bool single, wasSingle;
        private Action<bool[], int> done;
        private Vector2 builtFor;

        private sealed class Row
        {
            public Button Button;
            public Image Picture, Frame, Tick;
            public TextMeshProUGUI Label;
        }

        public CasingPick(CasingWindow window) => this.window = window;

        public bool IsOpen => page && window.Page == page;
        /// <summary>The first row (what keyboard and gamepad stand on when the page opens).</summary>
        public GameObject First => rows.Count > 0 ? rows[0].Button.gameObject : null;

        /// <summary>
        /// Opens the page. <paramref name="chosen"/> says which entries are on now; <paramref name="apply"/> gets the new
        /// states and how many entries there are. With <paramref name="one"/> exactly one entry is chosen and the click
        /// on it applies.
        /// </summary>
        public void Open(string heading, int entries, Func<int, string> text, Func<int, Sprite> icon, Func<int, bool> chosen, Action<bool[], int> apply,
            bool one = false)
        {
            Build();
            count = entries;
            single = one;
            done = apply;
            if (state.Length < entries) state = new bool[Mathf.NextPowerOfTwo(entries)];
            title.text = heading;
            while (rows.Count < entries) AddRow(rows.Count);
            for (int i = 0; i < rows.Count; i++)
            {
                bool used = i < entries;
                rows[i].Button.gameObject.SetActive(used);
                if (!used) continue;
                state[i] = chosen(i);
                rows[i].Label.text = text(i);
                var picture = icon?.Invoke(i);
                rows[i].Picture.sprite = picture;
                rows[i].Picture.enabled = picture;
                rows[i].Label.rectTransform.anchoredPosition = new Vector2(picture ? 54 : 16, 0);
                var navigation = new Navigation { mode = Navigation.Mode.Explicit };
                navigation.selectOnUp = i > 0 ? rows[i - 1].Button : back.Button;
                navigation.selectOnDown = i < entries - 1 ? rows[i + 1].Button : one ? rows[0].Button : this.apply.Button;
                // Outside the viewport rows still belong to the list. Let a player leave it sideways at any scroll position.
                navigation.selectOnLeft = one ? back.Button : cancel.Button;
                navigation.selectOnRight = scroll.verticalScrollbar;
                rows[i].Button.navigation = navigation;
            }
            content.sizeDelta = new Vector2(0, entries * RowHeight);
            this.apply.Show(!one);
            cancel.Show(!one);
            reset.Show(!one);
            tally.gameObject.SetActive(!one);
            // Texts measure themselves only while they are shown: lay the page out after it opened.
            window.Show(page);
            Arrange();
            Paint();
            scroll.StopMovement();
            scroll.verticalScrollbar.SetValueWithoutNotify(1);
            content.anchoredPosition = Vector2.zero;
            var events = EventSystem.current;
            if (events && entries > 0) events.SetSelectedGameObject(rows[0].Button.gameObject);
        }

        public void Close() { if (IsOpen) window.Show(null); }

        /// <summary>How many entries are on now.</summary>
        public int Chosen
        {
            get
            {
                int on = 0;
                for (int i = 0; i < count; i++) if (state[i]) on++;
                return on;
            }
        }

        /// <summary>A row was clicked: switches the entry, or applies it when the page picks exactly one.</summary>
        public void Press(int index)
        {
            if (index < 0 || index >= count) return;
            if (single)
            {
                for (int i = 0; i < count; i++) state[i] = i == index;
                Finish();
                return;
            }
            state[index] = !state[index];
            Paint();
        }

        /// <summary>Applies what is chosen and goes back to the window.</summary>
        public void Finish()
        {
            var report = done;
            window.Show(null);
            report?.Invoke(state, count);
        }

        private void Clear()
        {
            for (int i = 0; i < count; i++) state[i] = false;
            Paint();
        }

        private void Paint()
        {
            int on = 0;
            for (int i = 0; i < count; i++)
            {
                if (state[i]) on++;
                CasingControls.SetCheck(rows[i].Frame, rows[i].Tick, state[i]);
            }
            string text = on > 0 ? Localization.Format("pick.selected", on) : Localization.Text("pick.none");
            if (tally.text != text) tally.text = text;
            reset.Button.interactable = on > 0;
        }

        private void Build()
        {
            if (page) return;
            page = window.AddPage(PageName);
            pane = CasingKit.Pane(page, "Glas", 0, 0, 10, 10, false);
            back = CasingControls.Glyph(pane.rectTransform, BackName, 10, 10, 34, CasingGlyph.Back, () => window.Show(null), ButtonVoice.Back);
            CasingKit.Hair(pane.rectTransform, 54, 14, 1.5f, 26);
            title = CasingKit.Text(pane.rectTransform, "Titel", 66, 9, 100, 34, 20, CasingKit.Cream, TextRole.Heading, true);

            var area = CasingKit.Tile(pane.rectTransform, "Liste", 8, HeadHeight, 10, 10);
            area.raycastTarget = true;
            viewport = (RectTransform)new GameObject("Ausschnitt", typeof(RectTransform), typeof(RectMask2D)).transform;
            viewport.SetParent(area.rectTransform, false);
            CasingKit.Stretch(viewport, 4, 4, 16, 4);
            content = (RectTransform)new GameObject("Zeilen", typeof(RectTransform)).transform;
            content.SetParent(viewport, false);
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(.5f, 1);
            scroll = area.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 32;
            var rail = CasingKit.Box(area.rectTransform, 0, 0, 6, 10, new Color32(10, 13, 18, 255));
            rail.name = "Laufleiste";
            rail.raycastTarget = true;
            rail.rectTransform.anchorMin = new Vector2(1, 0);
            rail.rectTransform.anchorMax = new Vector2(1, 1);
            rail.rectTransform.pivot = new Vector2(1, .5f);
            rail.rectTransform.offsetMin = new Vector2(-11, 8);
            rail.rectTransform.offsetMax = new Vector2(-5, -8);
            var grip = CasingKit.Box(rail.rectTransform, 0, 0, 0, 0, CasingKit.GlassLine);
            grip.name = "Griff";
            grip.raycastTarget = true;
            var bar = rail.gameObject.AddComponent<Scrollbar>();
            bar.direction = Scrollbar.Direction.BottomToTop;
            bar.handleRect = grip.rectTransform;
            bar.targetGraphic = grip;
            grip.rectTransform.pivot = new Vector2(.5f, .5f);
            grip.rectTransform.offsetMin = grip.rectTransform.offsetMax = Vector2.zero;
            // The list starts at its top, whoever asks the bar first.
            bar.SetValueWithoutNotify(1);
            scroll.verticalScrollbar = bar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;

            tally = CasingKit.Text(pane.rectTransform, "Zähler", 18, 0, 200, 30, 15, CasingKit.Readout, TextRole.Value, true);
            reset = CasingControls.Key(pane.rectTransform, ResetName, 0, 0, 160, 30, Clear, KeyLook.Plain, ButtonVoice.Click, 13);
            reset.SetText(Localization.Text("pick.reset"));
            cancel = CasingControls.Key(page, CancelName, 0, 0, 10, CasingKit.KeyHeight, () => window.Show(null), KeyLook.Plain, ButtonVoice.Back);
            apply = CasingControls.Key(page, ApplyName, 0, 0, 10, CasingKit.KeyHeight, Finish, KeyLook.Primary);
        }

        /// <summary>Fits the page to the size the window has now.</summary>
        private void Arrange()
        {
            Vector2 size = window.BodySize;
            cancel.SetText(Localization.Text("pick.cancel"));
            apply.SetText(Localization.Text("pick.apply"));
            reset.SetText(Localization.Text("pick.reset"));
            cancel.Refit();
            apply.Refit();
            reset.Refit();
            if (size == builtFor && single == wasSingle) return;
            builtFor = size;
            wasSingle = single;
            float keys = single ? 0 : CasingKit.KeyHeight + CasingKit.Gap, paneHeight = size.y - keys, foot = single ? 8 : FootHeight;
            pane.rectTransform.sizeDelta = new Vector2(size.x, paneHeight);
            CasingKit.Slice(pane, CasingArt.Glass);
            title.rectTransform.sizeDelta = new Vector2(size.x - 80, 34);
            var list = (RectTransform)scroll.transform;
            list.sizeDelta = new Vector2(size.x - 16, paneHeight - HeadHeight - foot);
            CasingKit.Slice(scroll.GetComponent<Image>(), CasingArt.Tile);
            tally.rectTransform.anchoredPosition = new Vector2(18, -(paneHeight - FootHeight + 4));
            reset.Place(size.x - 172, paneHeight - FootHeight + 4, 160);
            float half = (size.x - CasingKit.Gap) * .5f;
            cancel.Place(0, size.y - CasingKit.KeyHeight, half);
            apply.Place(half + CasingKit.Gap, size.y - CasingKit.KeyHeight, half);
            float width = size.x - 16 - 20;
            for (int i = 0; i < rows.Count; i++) Fit(rows[i], width);
        }

        private void AddRow(int index)
        {
            float width = window.BodySize.x - 16 - 20;
            var back = CasingKit.Box(content, 0, index * RowHeight, width, RowHeight - 2, Color.white);
            back.name = RowName + index;
            back.sprite = UiKit.Chip;
            back.type = Image.Type.Sliced;
            back.pixelsPerUnitMultiplier = 3;
            back.raycastTarget = true;
            var button = back.gameObject.AddComponent<Button>();
            button.targetGraphic = back;
            var colors = button.colors;
            colors.normalColor = new Color(1, 1, 1, 0);
            colors.highlightedColor = colors.selectedColor = new Color32(52, 62, 78, 255);
            colors.pressedColor = new Color32(70, 82, 100, 255);
            colors.colorMultiplier = 1;
            colors.fadeDuration = .05f;
            button.colors = colors;
            ButtonSound.Give(button, ButtonVoice.Pick);
            button.onClick.AddListener(() => Press(index));
            back.gameObject.AddComponent<CasingInView>().Scroll = scroll;
            var row = new Row { Button = button };
            row.Picture = CasingKit.Picture(back.rectTransform, "Bild", null, 10, 5, 32, 32, Color.white);
            row.Label = CasingKit.Text(back.rectTransform, "Text", 54, 0, width - 100, RowHeight - 2, 17, CasingKit.Cream, TextRole.Value, true);
            (row.Frame, row.Tick) = CasingControls.Check(back.rectTransform, "Wahl", width - 34, 10);
            if (index > 0) CasingKit.Hair(back.rectTransform, 6, -1.5f, width - 12, 1).rectTransform.SetAsFirstSibling();
            rows.Add(row);
        }

        private static void Fit(Row row, float width)
        {
            var rect = (RectTransform)row.Button.transform;
            if (Mathf.Approximately(rect.sizeDelta.x, width)) return;
            rect.sizeDelta = new Vector2(width, RowHeight - 2);
            row.Label.rectTransform.sizeDelta = new Vector2(width - 100, RowHeight - 2);
            row.Frame.rectTransform.anchoredPosition = new Vector2(width - 34, -10);
            var hair = rect.Find("Strich") as RectTransform;
            if (hair) hair.sizeDelta = new Vector2(width - 12, 1);
        }
    }

    /// <summary>Scrolls a list so that the row keyboard or gamepad moved onto is in view.</summary>
    public sealed class CasingInView : MonoBehaviour, ISelectHandler
    {
        public ScrollRect Scroll;

        public void OnSelect(BaseEventData eventData)
        {
            if (!Scroll || eventData is PointerEventData) return;
            var row = (RectTransform)transform;
            var content = Scroll.content;
            float view = Scroll.viewport.rect.height, top = -row.anchoredPosition.y, bottom = top + row.rect.height;
            float at = content.anchoredPosition.y;
            if (top < at) at = top;
            else if (bottom > at + view) at = bottom - view;
            content.anchoredPosition = new Vector2(content.anchoredPosition.x, Mathf.Clamp(at, 0, Mathf.Max(0, content.rect.height - view)));
        }
    }
}
