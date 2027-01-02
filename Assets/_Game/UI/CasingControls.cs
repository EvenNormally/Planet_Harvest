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
    public enum KeyLook
    {
        /// <summary>Dark rubber: every key but the main one.</summary>
        Plain,
        /// <summary>The yellow key: the main action of a window. Exactly one per window.</summary>
        Primary
    }

    /// <summary>
    /// A rubber key of the "Gehäuse" look: a symbol, a word and, where a key of the keyboard or gamepad stands for it, its
    /// cap. Symbol and word are centred together; <see cref="SetText"/> and the other setters rearrange only on a change.
    /// </summary>
    public sealed class CasingKey
    {
        public Button Button;
        public Image Plate, Symbol;
        public TextMeshProUGUI Label;
        public RectTransform Cap;
        private float width, height;
        private KeyLook look;
        private string cap = string.Empty;
        private bool tintSymbol, bare;
        private const float ContentPad = 12, SymbolSize = 20, SymbolGap = 8;

        public GameObject Object => Button.gameObject;
        public RectTransform Rect => Plate.rectTransform;
        public KeyLook Look => look;

        internal CasingKey(float w, float h) { width = w; height = h; }

        public void SetText(string text)
        {
            if (Label.text == text) return;
            Label.text = text;
            Arrange();
        }

        /// <summary>A picture of its own colours (an icon of <see cref="IconKit"/>); null takes it away.</summary>
        public void SetSymbol(Sprite sprite)
        {
            if (Symbol.sprite == sprite && !tintSymbol && Symbol.gameObject.activeSelf == (sprite && !bare)) return;
            tintSymbol = false;
            Symbol.sprite = sprite;
            Symbol.color = Color.white;
            Symbol.gameObject.SetActive(sprite && !bare);
            Arrange();
        }

        /// <summary>A white glyph of the kit, in the colour of the word.</summary>
        public void SetGlyph(CasingGlyph glyph)
        {
            var sprite = CasingArt.Glyph(glyph);
            if (Symbol.sprite == sprite && tintSymbol) return;
            tintSymbol = true;
            Symbol.sprite = sprite;
            Symbol.color = Label.color;
            Symbol.gameObject.SetActive(!bare);
            Arrange();
        }

        /// <summary>The key that stands for this one ("E"); empty takes the cap away.</summary>
        public void SetKeyCap(string key)
        {
            key ??= string.Empty;
            if (cap == key) return;
            cap = key;
            Cap.gameObject.SetActive(key.Length > 0);
            if (key.Length > 0) UiGauges.SetKeyCap(Cap, key);
            Arrange();
        }

        public void SetLook(KeyLook next)
        {
            if (look == next && Plate.sprite) return;
            look = next;
            CasingKit.Slice(Plate, next == KeyLook.Primary ? CasingArt.Primary : CasingArt.Key);
            Label.color = next == KeyLook.Primary ? CasingKit.OnPrimary : CasingKit.Cream;
            if (tintSymbol) Symbol.color = Label.color;
            var colors = Button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = colors.selectedColor = next == KeyLook.Primary ? CasingKit.PrimaryHover : CasingKit.KeyHover;
            colors.pressedColor = CasingKit.KeyDown;
            colors.disabledColor = CasingKit.KeyOff;
            colors.colorMultiplier = 1;
            colors.fadeDuration = .07f;
            Button.colors = colors;
        }

        /// <summary>Moves and resizes the key (a row that is laid out again).</summary>
        public void Place(float x, float y, float w)
        {
            var rect = Plate.rectTransform;
            var at = new Vector2(x, -y);
            if (rect.anchoredPosition != at) rect.anchoredPosition = at;
            if (Mathf.Approximately(width, w)) return;
            width = w;
            rect.sizeDelta = new Vector2(w, height);
            CasingKit.Slice(Plate, Plate.sprite);
            Arrange();
        }

        /// <summary>Lays the content out again (a key that was built while its page was hidden).</summary>
        public void Refit() => Arrange();

        /// <summary>
        /// A key in a tight row shows its word without its symbol. The symbol stays set and comes back with false.
        /// </summary>
        public void SetBare(bool value)
        {
            if (bare == value) return;
            bare = value;
            Symbol.gameObject.SetActive(Symbol.sprite && !bare);
            Arrange();
        }

        /// <summary>The width at which word, symbol and key cap stand uncut (the key has to be visible to measure).</summary>
        public float Wanted(bool withSymbol)
        {
            bool hasText = !string.IsNullOrEmpty(Label.text), hasSymbol = withSymbol && Symbol.sprite;
            float text = hasText ? Mathf.Ceil(Label.GetPreferredValues(Label.text, 9999, 0).x) + 2 : 0;
            return ContentPad * 2 + (hasSymbol ? SymbolSize + (hasText ? SymbolGap : 0) : 0) + text + (Cap.gameObject.activeSelf ? Cap.sizeDelta.x + 8 : 0);
        }

        public void Show(bool visible)
        {
            if (Object.activeSelf != visible) Object.SetActive(visible);
        }

        /// <summary>
        /// A key that does nothing now stays reachable, with its word and symbol dimmed: pressing it says why
        /// (the owner answers the click).
        /// </summary>
        public void SetUsable(bool usable)
        {
            float alpha = usable ? 1 : .45f;
            if (!Mathf.Approximately(Label.alpha, alpha)) Label.alpha = alpha;
            if (!Symbol.gameObject.activeSelf) return;
            Color tint = Symbol.color;
            if (Mathf.Approximately(tint.a, alpha)) return;
            tint.a = alpha;
            Symbol.color = tint;
        }

        private void Arrange()
        {
            const float pad = ContentPad, symbol = SymbolSize, gap = SymbolGap;
            bool hasSymbol = Symbol.gameObject.activeSelf, hasCap = Cap.gameObject.activeSelf, hasText = !string.IsNullOrEmpty(Label.text);
            float capWidth = hasCap ? Cap.sizeDelta.x + 8 : 0, room = width - pad * 2 - capWidth;
            float lead = hasSymbol ? symbol + (hasText ? gap : 0) : 0;
            float wanted = hasText ? Mathf.Ceil(Label.GetPreferredValues(Label.text, 9999, 0).x) + 2 : 0;
            float text = Mathf.Max(0, Mathf.Min(wanted, room - lead)), start = pad + Mathf.Max(0, (room - lead - text) * .5f);
            // The lower lip of the key takes 3 px: the content sits in what is left above it.
            float inner = height - 3;
            if (hasSymbol) Symbol.rectTransform.anchoredPosition = new Vector2(start, -(inner - symbol) * .5f);
            Label.rectTransform.anchoredPosition = new Vector2(start + lead, 0);
            Label.rectTransform.sizeDelta = new Vector2(text, inner);
            if (hasCap) Cap.anchoredPosition = new Vector2(width - pad - Cap.sizeDelta.x + 2, -(inner - Cap.sizeDelta.y) * .5f);
        }
    }

    /// <summary>
    /// Shows which control keyboard and gamepad are on (a cyan frame) and lets the content of a key sink a pixel while it
    /// is pressed.
    /// </summary>
    public sealed class CasingFocus : MonoBehaviour, ISelectHandler, IDeselectHandler, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public Image Frame;
        public RectTransform Content;
        private bool pressed;

        public void OnSelect(BaseEventData _) { if (Frame) Frame.enabled = true; }
        public void OnDeselect(BaseEventData _) { if (Frame) Frame.enabled = false; }
        public void OnPointerDown(PointerEventData _) => Press(true);
        public void OnPointerUp(PointerEventData _) => Press(false);
        public void OnPointerExit(PointerEventData _) => Press(false);

        private void OnDisable()
        {
            if (Frame) Frame.enabled = false;
            Press(false);
        }

        private void Press(bool down)
        {
            if (pressed == down || !Content) return;
            pressed = down;
            Content.anchoredPosition += new Vector2(0, down ? -1.5f : 1.5f);
        }
    }

    /// <summary>
    /// What Esc and B close first (ENTSCHEIDUNGEN.md #598): an open list, then a page inside a window, and only then the
    /// window itself. Whoever opens something that lies over a window enters it here; the code that closes menus asks
    /// <see cref="Handle"/> before it closes anything.
    /// </summary>
    public static class CasingBack
    {
        private static readonly List<(object owner, Action close, Func<bool> alive)> Open = new List<(object, Action, Func<bool>)>();

        /// <summary>How many things lie over the windows now.</summary>
        public static int Count
        {
            get
            {
                Prune();
                return Open.Count;
            }
        }

        /// <summary>
        /// <paramref name="close"/> is what Esc and B do while <paramref name="owner"/> is open;
        /// <paramref name="alive"/> says whether it still exists (a scene that was left with a list open).
        /// </summary>
        public static void Enter(object owner, Action close, Func<bool> alive = null)
        {
            Leave(owner);
            Open.Add((owner, close, alive));
        }

        public static void Leave(object owner)
        {
            for (int i = Open.Count - 1; i >= 0; i--) if (ReferenceEquals(Open[i].owner, owner)) Open.RemoveAt(i);
        }

        /// <summary>Closes what was opened last. False when nothing lies over the windows.</summary>
        public static bool Handle()
        {
            Prune();
            if (Open.Count == 0) return false;
            var top = Open[Open.Count - 1];
            Open.RemoveAt(Open.Count - 1);
            UiSound.Press(ButtonVoice.Back);
            top.close();
            return true;
        }

        /// <summary>Forgets everything.</summary>
        public static void Clear() => Open.Clear();

        private static void Prune()
        {
            for (int i = Open.Count - 1; i >= 0; i--) if (Open[i].alive != null && !Open[i].alive()) Open.RemoveAt(i);
        }
    }

    /// <summary>
    /// A setting row that opens a list (ENTSCHEIDUNGEN.md #598): what it sets on the left, the value it has now on the
    /// right, a chevron. A click lays the list over the window right below the row; a choice closes it. Every option is
    /// seen at once, nothing is found by clicking through. The row asks for its options when it opens
    /// (<see cref="Bind"/>), so it never holds a copy of the game's state.
    /// </summary>
    public sealed class CasingDropdown : MonoBehaviour
    {
        public const string ListName = "Auswahlliste", OptionName = "Auswahl:";
        private const float OptionHeight = 34, ListPad = 6;
        private const int MaxShown = 9;

        public Button Button;
        public TextMeshProUGUI Caption, Value;
        public Image Symbol;
        private Func<int> count, chosen;
        private bool showOption;
        private Func<int, string> text;
        private Func<int, Sprite> icon;
        private Action<int> pick;
        private RectTransform list, catcher;
        private readonly List<Option> options = new List<Option>();
        private float width;
        private RectTransform seam;
        private Image marker;
        private bool measured;

        private sealed class Option
        {
            public Button Button;
            public TextMeshProUGUI Label;
            public Image Icon, Tick;
        }

        public bool IsOpen => list && list.gameObject.activeSelf;
        /// <summary>What the row shows as its value now.</summary>
        public string Shown => Value.text;

        /// <summary>
        /// Says what the list holds: how many options, their text, which one is chosen now (-1 = none), what a choice
        /// does, and optionally a picture per option. Leave a live readout in place with showOption set to false.
        /// </summary>
        public void Bind(Func<int> count, Func<int, string> text, Func<int> chosen, Action<int> pick, Func<int, Sprite> icon = null,
            bool showOption = true)
        {
            this.showOption = showOption;
            this.count = count;
            this.text = text;
            this.chosen = chosen;
            this.pick = pick;
            this.icon = icon;
            Refresh();
        }

        /// <summary>Writes the chosen option into the row (call it when the window refreshes).</summary>
        public void Refresh()
        {
            if (!measured && Caption) SetCaption(Caption.text);
            if (!showOption || chosen == null) return;
            int at = chosen();
            string shown = at >= 0 && at < count() ? text(at) : string.Empty;
            if (Value.text != shown) Value.text = shown;
        }

        /// <summary>Writes a value that is not one of the options ("3 Materialien").</summary>
        public void Write(string shown)
        {
            if (Value.text != shown) Value.text = shown;
        }

        internal void Initialize(float w, Image indicator = null)
        {
            width = w;
            marker = indicator;
        }

        /// <summary>
        /// The name of the row, left of its value. The row measures it: a row that was built while its window was hidden,
        /// or whose language changed, lays itself out again here (and by itself with the next <see cref="Refresh"/>).
        /// </summary>
        public void SetCaption(string caption)
        {
            caption ??= string.Empty;
            if (measured && Caption.text == caption) return;
            if (Caption.text != caption) Caption.text = caption;
            // A diagram sets its own label positions instead of laying out a row around a seam.
            if (marker) { measured = true; return; }
            // A text that never was visible measures wrong: such a measure does not count.
            measured = Caption.gameObject.activeInHierarchy;
            bool named = caption.Length > 0;
            float at = Symbol.gameObject.activeSelf ? 44 : 14, inner = Value.rectTransform.sizeDelta.y;
            float used = named ? Mathf.Min(Mathf.Min(width * .42f, 150), Mathf.Ceil(Caption.GetPreferredValues(caption, 9999, 0).x) + 4) : 0;
            Caption.rectTransform.anchoredPosition = new Vector2(at, 0);
            Caption.rectTransform.sizeDelta = new Vector2(used, inner);
            if (seam.gameObject.activeSelf != named) seam.gameObject.SetActive(named);
            if (named)
            {
                at += used + 10;
                seam.anchoredPosition = new Vector2(at, seam.anchoredPosition.y);
                at += 12;
            }
            Value.rectTransform.anchoredPosition = new Vector2(at, 0);
            Value.rectTransform.sizeDelta = new Vector2(width - at - 36, inner);
        }

        internal void Dress(RectTransform line) => seam = line;

        public void Toggle()
        {
            if (IsOpen) Close(true);
            else Open();
        }

        public void Open()
        {
            if (count == null || IsOpen) return;
            int total = Mathf.Min(count(), MaxShown);
            if (total <= 0) return;
            Build(total);
            int now = chosen != null ? chosen() : -1;
            for (int i = 0; i < options.Count; i++)
            {
                bool used = i < total;
                options[i].Button.gameObject.SetActive(used);
                if (!used) continue;
                options[i].Label.text = text(i);
                var picture = icon?.Invoke(i);
                options[i].Icon.sprite = picture;
                options[i].Icon.gameObject.SetActive(picture);
                options[i].Label.rectTransform.anchoredPosition = new Vector2(picture ? 44 : 14, 0);
                options[i].Tick.enabled = i == now;
                options[i].Label.color = i == now ? CasingKit.Readout : CasingKit.Cream;
                var navigation = new Navigation { mode = Navigation.Mode.Explicit };
                navigation.selectOnUp = options[(i + total - 1) % total].Button;
                navigation.selectOnDown = options[(i + 1) % total].Button;
                options[i].Button.navigation = navigation;
            }
            // Below the row; above it when the screen ends first.
            float height = total * OptionHeight + ListPad * 2;
            var row = (RectTransform)transform;
            var host = (RectTransform)list.parent;
            var corners = new Vector3[4];
            row.GetWorldCorners(corners);
            Vector2 below = host.InverseTransformPoint(corners[0]), above = host.InverseTransformPoint(corners[1]);
            var canvas = GetComponentInParent<Canvas>();
            var screen = canvas ? (RectTransform)canvas.rootCanvas.transform : host;
            float floor = host.InverseTransformPoint(screen.TransformPoint(new Vector3(0, screen.rect.yMin, 0))).y;
            bool down = below.y - 4 - height >= floor + 8;
            list.sizeDelta = new Vector2(width, height);
            CasingKit.Slice(list.GetComponent<Image>(), CasingArt.Key);
            list.anchoredPosition = new Vector2(below.x, down ? below.y - 4 : above.y + 4 + height);
            catcher.gameObject.SetActive(true);
            list.gameObject.SetActive(true);
            catcher.SetAsLastSibling();
            list.SetAsLastSibling();
            CasingBack.Enter(this, () => Close(true), () => this && list && list.gameObject.activeInHierarchy);
            var events = EventSystem.current;
            if (events) events.SetSelectedGameObject(options[Mathf.Clamp(now, 0, total - 1)].Button.gameObject);
            if (marker) marker.enabled = true;
        }

        public void Close(bool reselect)
        {
            if (!IsOpen) return;
            list.gameObject.SetActive(false);
            catcher.gameObject.SetActive(false);
            CasingBack.Leave(this);
            if (marker) marker.enabled = false;
            if (reselect && EventSystem.current && Button && Button.gameObject.activeInHierarchy) EventSystem.current.SetSelectedGameObject(Button.gameObject);
        }

        private void OnDisable() => Close(false);

        private void OnDestroy()
        {
            CasingBack.Leave(this);
            if (list) Destroy(list.gameObject);
            if (catcher) Destroy(catcher.gameObject);
        }

        /// <summary>Takes option <paramref name="index"/> of the open list.</summary>
        public void Pick(int index)
        {
            Close(true);
            pick?.Invoke(index);
            Refresh();
        }

        /// <summary>The list lies on the card of the window (so it scales with it), over everything else on it.</summary>
        private void Build(int total)
        {
            if (!list)
            {
                var card = GetComponentInParent<CasingCard>();
                var host = card ? (RectTransform)card.transform : (RectTransform)GetComponentInParent<Canvas>().transform;
                var miss = CasingKit.Box(host, 0, 0, 0, 0, Color.clear);
                miss.name = ListName + " · Fänger";
                miss.raycastTarget = true;
                catcher = miss.rectTransform;
                catcher.anchorMin = catcher.anchorMax = catcher.pivot = new Vector2(.5f, .5f);
                catcher.anchoredPosition = Vector2.zero;
                catcher.sizeDelta = new Vector2(8000, 8000);
                var away = catcher.gameObject.AddComponent<Button>();
                away.transition = Selectable.Transition.None;
                away.navigation = new Navigation { mode = Navigation.Mode.None };
                away.onClick.AddListener(() => Close(true));

                var plate = CasingKit.Box(host, 0, 0, width, 10, Color.white);
                plate.name = ListName;
                plate.raycastTarget = true;
                list = plate.rectTransform;
                // Anchored to the pivot of its host: InverseTransformPoint gives positions from there.
                list.anchorMin = list.anchorMax = host.pivot;
                list.pivot = new Vector2(0, 1);
                CasingKit.Slice(plate, CasingArt.Key);
                var shade = CasingKit.Box(list, 0, 0, 0, 0, Color.white);
                shade.name = "Schatten";
                shade.sprite = CasingArt.Shadow;
                shade.type = Image.Type.Sliced;
                shade.pixelsPerUnitMultiplier = CasingArt.Scale * 1.6f;
                CasingKit.Stretch(shade.rectTransform, -10, -6, -10, -14);
                shade.transform.SetAsFirstSibling();
                catcher.gameObject.SetActive(false);
                list.gameObject.SetActive(false);
            }
            while (options.Count < total)
            {
                int index = options.Count;
                var back = CasingKit.Box(list, ListPad, ListPad + index * OptionHeight, width - ListPad * 2, OptionHeight - 2, Color.white);
                back.name = OptionName + index;
                back.sprite = UiKit.Chip;
                back.type = Image.Type.Sliced;
                back.pixelsPerUnitMultiplier = 3;
                back.raycastTarget = true;
                var button = back.gameObject.AddComponent<Button>();
                button.targetGraphic = back;
                var colors = button.colors;
                colors.normalColor = new Color(1, 1, 1, 0);
                colors.highlightedColor = colors.selectedColor = new Color32(58, 68, 84, 255);
                colors.pressedColor = new Color32(74, 86, 104, 255);
                colors.colorMultiplier = 1;
                colors.fadeDuration = .05f;
                button.colors = colors;
                ButtonSound.Give(button, ButtonVoice.Pick);
                button.onClick.AddListener(() => Pick(index));
                var option = new Option { Button = button };
                option.Icon = CasingKit.Picture(back.rectTransform, "Bild", null, 10, 4, 24, 24, Color.white);
                option.Label = CasingKit.Text(back.rectTransform, "Text", 14, 0, width - ListPad * 2 - 60, OptionHeight - 2, 15, CasingKit.Cream, TextRole.Value, true);
                option.Tick = CasingKit.Picture(back.rectTransform, "Gewählt", CasingArt.Glyph(CasingGlyph.Check), width - ListPad * 2 - 28, 8, 16, 16,
                    CasingKit.Readout);
                options.Add(option);
            }
        }
    }

    /// <summary>One entry of a <see cref="CasingMenu"/>.</summary>
    public sealed class CasingMenuRow
    {
        public Button Button;
        public Image Symbol;
        public TextMeshProUGUI Label;
        public PointerWatch Watch;
        /// <summary>The entry belongs to the menu now (set it before <see cref="CasingMenu.Open"/>).</summary>
        public bool There = true;

        public void SetText(string text)
        {
            if (Label.text != text) Label.text = text;
        }

        /// <summary>An entry that does nothing now stays reachable, dimmed: pressing it says why.</summary>
        public void SetUsable(bool usable)
        {
            float alpha = usable ? 1 : .45f;
            if (!Mathf.Approximately(Label.alpha, alpha)) Label.alpha = alpha;
            Symbol.color = new Color(1, 1, 1, usable ? 1 : .4f);
        }
    }

    /// <summary>
    /// The menu behind the three dots of a window (ENTSCHEIDUNGEN.md #597): what is rarely needed (move, dismantle, the
    /// guide, rename). It hangs under the "more" key of the head and closes with a choice, a click beside it, Esc or B.
    /// </summary>
    public sealed class CasingMenu
    {
        public const string ListName = "Mehr-Menü";
        private const float RowHeight = 40, ListPad = 6;

        private readonly CasingWindow window;
        private readonly RectTransform list, catcher;
        private readonly List<CasingMenuRow> rows = new List<CasingMenuRow>();
        private readonly float width;

        public bool IsOpen => list && list.gameObject.activeSelf;

        public CasingMenu(CasingWindow window, float width = 230)
        {
            this.window = window;
            this.width = width;
            var miss = CasingKit.Box(window.Card, 0, 0, 0, 0, Color.clear);
            miss.name = ListName + " · Fänger";
            miss.raycastTarget = true;
            catcher = miss.rectTransform;
            catcher.anchorMin = catcher.anchorMax = catcher.pivot = new Vector2(.5f, .5f);
            catcher.anchoredPosition = Vector2.zero;
            catcher.sizeDelta = new Vector2(8000, 8000);
            var away = catcher.gameObject.AddComponent<Button>();
            away.transition = Selectable.Transition.None;
            away.navigation = new Navigation { mode = Navigation.Mode.None };
            away.onClick.AddListener(() => Close(true));

            var plate = CasingKit.Box(window.Card, 0, 0, width, RowHeight + ListPad * 2, Color.white);
            plate.name = ListName;
            plate.raycastTarget = true;
            CasingKit.Slice(plate, CasingArt.Key);
            list = plate.rectTransform;
            list.anchorMin = list.anchorMax = list.pivot = new Vector2(1, 1);
            list.anchoredPosition = new Vector2(-CasingKit.Pad, -50);
            catcher.gameObject.SetActive(false);
            list.gameObject.SetActive(false);
            window.More.Show(true);
            window.More.Button.onClick.AddListener(Toggle);
        }

        /// <summary>
        /// New entry. <paramref name="closes"/>: the menu closes with the click (an entry that asks first stays open).
        /// </summary>
        public CasingMenuRow Add(string name, Sprite symbol, UnityAction action, bool closes = true, ButtonVoice voice = ButtonVoice.Click)
        {
            var back = CasingKit.Box(list, ListPad, ListPad + rows.Count * RowHeight, width - ListPad * 2, RowHeight - 2, Color.white);
            back.name = name;
            back.sprite = UiKit.Chip;
            back.type = Image.Type.Sliced;
            back.pixelsPerUnitMultiplier = 3;
            back.raycastTarget = true;
            var button = back.gameObject.AddComponent<Button>();
            button.targetGraphic = back;
            var colors = button.colors;
            colors.normalColor = new Color(1, 1, 1, 0);
            colors.highlightedColor = colors.selectedColor = new Color32(58, 68, 84, 255);
            colors.pressedColor = new Color32(74, 86, 104, 255);
            colors.colorMultiplier = 1;
            colors.fadeDuration = .05f;
            button.colors = colors;
            ButtonSound.Give(button, voice);
            if (closes) button.onClick.AddListener(() => Close(true));
            if (action != null) button.onClick.AddListener(action);
            var row = new CasingMenuRow { Button = button, Watch = back.gameObject.AddComponent<PointerWatch>() };
            row.Symbol = CasingKit.Picture(back.rectTransform, "Symbol", symbol, 12, (RowHeight - 2 - 18) * .5f, 18, 18, Color.white);
            row.Symbol.enabled = symbol;
            row.Label = CasingKit.Text(back.rectTransform, "Text", 42, 0, width - ListPad * 2 - 52, RowHeight - 2, 15, CasingKit.Cream, TextRole.Value, true);
            rows.Add(row);
            return row;
        }

        public void Toggle()
        {
            if (IsOpen) Close(true);
            else Open();
        }

        public void Open()
        {
            if (IsOpen) return;
            Button first = null, before = null;
            float y = ListPad;
            foreach (var row in rows)
            {
                if (row.Button.gameObject.activeSelf != row.There) row.Button.gameObject.SetActive(row.There);
                if (!row.There) continue;
                ((RectTransform)row.Button.transform).anchoredPosition = new Vector2(ListPad, -y);
                y += RowHeight;
                var navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = before };
                row.Button.navigation = navigation;
                if (before)
                {
                    var above = before.navigation;
                    above.selectOnDown = row.Button;
                    before.navigation = above;
                }
                first ??= row.Button;
                before = row.Button;
            }
            if (!first) return;
            list.sizeDelta = new Vector2(width, y + ListPad - 2);
            CasingKit.Slice(list.GetComponent<Image>(), CasingArt.Key);
            catcher.gameObject.SetActive(true);
            list.gameObject.SetActive(true);
            catcher.SetAsLastSibling();
            list.SetAsLastSibling();
            CasingBack.Enter(this, () => Close(true), () => list && list.gameObject.activeInHierarchy);
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(first.gameObject);
        }

        public void Close(bool reselect = false)
        {
            if (!IsOpen) return;
            list.gameObject.SetActive(false);
            catcher.gameObject.SetActive(false);
            CasingBack.Leave(this);
            if (reselect && EventSystem.current && window.More.Object.activeInHierarchy) EventSystem.current.SetSelectedGameObject(window.More.Object);
        }
    }

    /// <summary>Marks the card of a window: lists and pages that lie over the window hang on it.</summary>
    public sealed class CasingCard : MonoBehaviour
    {
        public CasingWindow Window;
    }

    /// <summary>Two to four positions in one plate (a mode of the device); the chosen one carries the light strip.</summary>
    public sealed class CasingSwitch
    {
        public RectTransform Rect;
        public Button[] Buttons;
        public TextMeshProUGUI[] Labels;
        public Image Strip;
        private int active = -1;
        private float part;

        internal CasingSwitch(float part) => this.part = part;

        public void Set(int index)
        {
            if (active == index) return;
            active = index;
            Strip.gameObject.SetActive(index >= 0);
            if (index >= 0) Strip.rectTransform.anchoredPosition = new Vector2(index * part + 8, Strip.rectTransform.anchoredPosition.y);
            for (int i = 0; i < Labels.Length; i++) Labels[i].color = i == index ? CasingKit.Cream : CasingKit.Dim;
        }

        public void SetText(int index, string text)
        {
            if (Labels[index].text != text) Labels[index].text = text;
        }
    }

    /// <summary>A value with a key to either side: less, more.</summary>
    public sealed class CasingStepper
    {
        public RectTransform Rect;
        public Button Less, More;
        public TextMeshProUGUI Value;

        public void Write(string text)
        {
            if (Value.text != text) Value.text = text;
        }

        public void Allow(bool less, bool more)
        {
            if (Less.interactable != less) Less.interactable = less;
            if (More.interactable != more) More.interactable = more;
        }
    }

    /// <summary>A switch with two positions: off (dark) and on (lit).</summary>
    public sealed class CasingToggle
    {
        public Button Button;
        public Image Track, Fill, Knob;
        private bool on, seeded;

        public bool On => on;

        public void Set(bool value)
        {
            if (seeded && on == value) return;
            seeded = true;
            on = value;
            Fill.enabled = value;
            var rect = Knob.rectTransform;
            rect.anchoredPosition = new Vector2(value ? Track.rectTransform.sizeDelta.x - rect.sizeDelta.x - 1 : 1, rect.anchoredPosition.y);
        }
    }

    /// <summary>
    /// The controls of the "Gehäuse" look (ENTSCHEIDUNGEN.md #594), one of each kind for every menu and device window:
    /// keys, rows that open a list, a mode switch, a stepper, a slider, a toggle, a check box, a text field. Positions are
    /// layout pixels from the top left of the parent, as everywhere in the kit; nothing here uses a layout group. Every
    /// control answers pointer, keyboard and gamepad and has exactly one sound (<see cref="ButtonSound"/>).
    /// </summary>
    public static class CasingControls
    {
        /// <summary>A key with a word. <see cref="CasingKey.SetGlyph"/>, <see cref="CasingKey.SetSymbol"/> and <see cref="CasingKey.SetKeyCap"/> add to it.</summary>
        public static CasingKey Key(RectTransform parent, string name, float x, float y, float w, float h, UnityAction action,
            KeyLook look = KeyLook.Plain, ButtonVoice voice = ButtonVoice.Click, float size = 16)
        {
            var plate = CasingKit.Box(parent, x, y, w, h, Color.white);
            plate.name = name;
            plate.raycastTarget = true;
            var key = new CasingKey(w, h) { Plate = plate, Button = plate.gameObject.AddComponent<Button>() };
            key.Button.targetGraphic = plate;
            ButtonSound.Give(key.Button, voice);
            if (action != null) key.Button.onClick.AddListener(action);
            // No growing on hover (ButtonJuice): a key that fills its row would reach past the edge of the window. A key
            // answers with its lighter rubber, the frame of the focus and the content that sinks while it is pressed.
            var content = (RectTransform)new GameObject("Inhalt", typeof(RectTransform)).transform;
            content.SetParent(plate.rectTransform, false);
            CasingKit.Stretch(content, 0, 0, 0, 0);
            key.Symbol = CasingKit.Picture(content, "Symbol", null, 0, 0, 20, 20, Color.white);
            key.Symbol.gameObject.SetActive(false);
            key.Label = CasingKit.Text(content, "Text", 0, 0, w, h - 3, size, CasingKit.Cream, TextRole.Value, true, TextAlignmentOptions.Center);
            key.Cap = UiGauges.KeyCap(content, "Taste", 0, 0, 20);
            key.Cap.gameObject.SetActive(false);
            key.SetLook(look);
            Focus(plate, content);
            return key;
        }

        /// <summary>A small square key with only a glyph (close, back, more, less).</summary>
        public static CasingKey Glyph(RectTransform parent, string name, float x, float y, float size, CasingGlyph glyph, UnityAction action,
            ButtonVoice voice = ButtonVoice.Click)
        {
            var key = Key(parent, name, x, y, size, size, action, KeyLook.Plain, voice, 12);
            key.SetGlyph(glyph);
            key.Symbol.rectTransform.sizeDelta = Vector2.one * Mathf.Min(18, size - 14);
            key.Symbol.rectTransform.anchoredPosition = new Vector2((size - key.Symbol.rectTransform.sizeDelta.x) * .5f,
                -(size - 3 - key.Symbol.rectTransform.sizeDelta.y) * .5f);
            return key;
        }

        /// <summary>The cyan frame of the control keyboard and gamepad are on.</summary>
        public static CasingFocus Focus(Image plate, RectTransform content)
        {
            var frame = CasingKit.Box(plate.rectTransform, 0, 0, 0, 0, CasingKit.Readout);
            frame.name = "Fokus";
            CasingKit.Stretch(frame.rectTransform, -1, -1, -1, -1);
            frame.sprite = CasingArt.Ring;
            frame.type = Image.Type.Sliced;
            frame.pixelsPerUnitMultiplier = 1.6f;
            frame.enabled = false;
            var focus = plate.gameObject.AddComponent<CasingFocus>();
            focus.Frame = frame;
            focus.Content = content;
            return focus;
        }

        /// <summary>
        /// A setting row that opens a list. <paramref name="caption"/> may be empty (then the value fills the row);
        /// <paramref name="symbol"/> is an optional picture at its left end.
        /// </summary>
        public static CasingDropdown Dropdown(RectTransform parent, string name, float x, float y, float w, float h, string caption, Sprite symbol = null)
        {
            var plate = CasingKit.Box(parent, x, y, w, h, Color.white);
            plate.name = name;
            plate.raycastTarget = true;
            CasingKit.Slice(plate, CasingArt.Key);
            var button = SurfaceButton(plate, plate, ButtonVoice.Tab);
            var content = (RectTransform)new GameObject("Inhalt", typeof(RectTransform)).transform;
            content.SetParent(plate.rectTransform, false);
            CasingKit.Stretch(content, 0, 0, 0, 0);
            var dropdown = plate.gameObject.AddComponent<CasingDropdown>();
            dropdown.Button = button;
            dropdown.Initialize(w);
            float inner = h - 3, at = 14;
            dropdown.Symbol = CasingKit.Picture(content, "Symbol", symbol, at, (inner - 20) * .5f, 20, 20, Color.white);
            dropdown.Symbol.gameObject.SetActive(symbol);
            if (symbol) at += 30;
            dropdown.Caption = CasingKit.Text(content, "Name", at, 0, 0, inner, 15, CasingKit.Cream, TextRole.Value, true);
            dropdown.Dress(CasingKit.Hair(content, at, 9, 1.5f, inner - 18).rectTransform);
            dropdown.Value = CasingKit.Text(content, "Wert", at, 0, w - at - 36, inner, 15, CasingKit.Cream, TextRole.Value, true);
            CasingKit.Picture(content, "Pfeil", CasingArt.Glyph(CasingGlyph.ChevronDown), w - 32, (inner - 16) * .5f, 16, 16, CasingKit.Cream);
            dropdown.SetCaption(caption);
            button.onClick.AddListener(dropdown.Toggle);
            Focus(plate, content);
            return dropdown;
        }

        private static Button SurfaceButton(Image plate, Image graphic, ButtonVoice voice)
        {
            var button = plate.gameObject.AddComponent<Button>();
            button.targetGraphic = graphic;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = colors.selectedColor = CasingKit.KeyHover;
            colors.pressedColor = CasingKit.KeyDown;
            colors.disabledColor = CasingKit.KeyOff;
            colors.colorMultiplier = 1;
            colors.fadeDuration = .07f;
            button.colors = colors;
            ButtonSound.Give(button, voice);
            return button;
        }

        /// <summary>One button for a picture and its optional caption, with a focus mask matching the part.</summary>
        public static Button DiagramKey(Image part, UnityAction action, Image marker = null, ButtonVoice voice = ButtonVoice.Click, Image hit = null)
        {
            if (!hit) hit = part;
            hit.raycastTarget = true;
            var button = SurfaceButton(hit, part, voice);
            button.onClick.AddListener(action);
            if (marker)
            {
                marker.enabled = false;
                hit.gameObject.AddComponent<CasingFocus>().Frame = marker;
            }
            else Focus(hit, null);
            return button;
        }

        /// <summary>
        /// The painted part and its label open the same list as a setting row. The face places the labels and can
        /// supply a white focus mask. Otherwise the hit area sets the frame as well as the width and origin of the pop-up.
        /// </summary>
        public static CasingDropdown DiagramDropdown(Image hit, Image part, Image marker, TextMeshProUGUI caption, TextMeshProUGUI value)
        {
            hit.raycastTarget = true;
            var button = SurfaceButton(hit, part, ButtonVoice.Tab);
            if (marker)
            {
                marker.enabled = false;
                hit.gameObject.AddComponent<CasingFocus>().Frame = marker;
            }
            else marker = Focus(hit, null).Frame;
            var dropdown = hit.gameObject.AddComponent<CasingDropdown>();
            dropdown.Button = button;
            dropdown.Initialize(hit.rectTransform.sizeDelta.x, marker);
            dropdown.Symbol = part;
            dropdown.Caption = caption;
            dropdown.Value = value;
            button.onClick.AddListener(dropdown.Toggle);
            return dropdown;
        }

        /// <summary>Mode switch with <paramref name="positions"/> positions in one plate.</summary>
        public static CasingSwitch Switch(RectTransform parent, string name, float x, float y, float w, float h, int positions, Action<int> pick)
        {
            var plate = CasingKit.Box(parent, x, y, w, h, Color.white);
            plate.name = name;
            CasingKit.Slice(plate, CasingArt.Key);
            float part = w / positions, inner = h - 3;
            var control = new CasingSwitch(part) { Rect = plate.rectTransform, Buttons = new Button[positions], Labels = new TextMeshProUGUI[positions] };
            for (int i = 0; i < positions; i++)
            {
                int index = i;
                var area = CasingKit.Box(plate.rectTransform, i * part + 3, 3, part - 6, inner - 5, Color.white);
                area.name = name + ":" + i;
                area.sprite = UiKit.Chip;
                area.type = Image.Type.Sliced;
                area.pixelsPerUnitMultiplier = 3;
                area.raycastTarget = true;
                var button = area.gameObject.AddComponent<Button>();
                button.targetGraphic = area;
                var colors = button.colors;
                colors.normalColor = new Color(1, 1, 1, 0);
                colors.highlightedColor = colors.selectedColor = new Color32(58, 68, 84, 255);
                colors.pressedColor = new Color32(74, 86, 104, 255);
                colors.disabledColor = new Color(1, 1, 1, 0);
                colors.colorMultiplier = 1;
                colors.fadeDuration = .05f;
                button.colors = colors;
                ButtonSound.Give(button, ButtonVoice.Tab);
                button.onClick.AddListener(() => pick(index));
                control.Buttons[i] = button;
                control.Labels[i] = CasingKit.Text(area.rectTransform, "Text", 4, 0, part - 14, inner - 5, 15, CasingKit.Dim, TextRole.Value, true,
                    TextAlignmentOptions.Center);
                if (i > 0) CasingKit.Hair(plate.rectTransform, i * part - .75f, 7, 1.5f, inner - 14);
            }
            control.Strip = CasingKit.Box(plate.rectTransform, 8, h - 8.5f, part - 16, 3, CasingKit.Readout);
            control.Strip.name = "Leuchte";
            control.Strip.gameObject.SetActive(false);
            return control;
        }

        /// <summary>Stepper: a value in a slot between "less" and "more".</summary>
        public static CasingStepper Stepper(RectTransform parent, string name, float x, float y, float w, float h, UnityAction less, UnityAction more)
        {
            var holder = CasingKit.Sunk(parent, name, x, y, w, h);
            var stepper = new CasingStepper { Rect = holder.rectTransform };
            stepper.Less = Glyph(holder.rectTransform, name + ":Weniger", 2, 2, h - 4, CasingGlyph.Minus, less, ButtonVoice.Step).Button;
            stepper.More = Glyph(holder.rectTransform, name + ":Mehr", w - h + 2, 2, h - 4, CasingGlyph.Plus, more, ButtonVoice.Step).Button;
            stepper.Value = CasingKit.Text(holder.rectTransform, "Wert", h, 0, w - h * 2, h, 15, CasingKit.Readout, TextRole.Value, true, TextAlignmentOptions.Center);
            return stepper;
        }

        /// <summary>Slider from <paramref name="min"/> to <paramref name="max"/>: a slot, its lit fill, a rubber knob.</summary>
        public static Slider Slider(RectTransform parent, string name, float x, float y, float w, float h, float min, float max, bool whole,
            UnityAction<float> changed)
        {
            var holder = CasingKit.Box(parent, x, y, w, h, Color.clear);
            holder.name = name;
            holder.raycastTarget = true;
            float knob = Mathf.Min(h, 24), track = 10;
            var slot = CasingKit.Sunk(holder.rectTransform, "Spur", knob * .5f - 4, (h - track) * .5f, w - knob + 8, track);
            var area = (RectTransform)new GameObject("Füllbereich", typeof(RectTransform)).transform;
            area.SetParent(holder.rectTransform, false);
            area.anchorMin = new Vector2(0, .5f);
            area.anchorMax = new Vector2(1, .5f);
            area.offsetMin = new Vector2(knob * .5f - 1, -2);
            area.offsetMax = new Vector2(-knob * .5f + 1, 2);
            var fill = CasingKit.Box(area, 0, 0, 0, 0, CasingKit.Readout);
            fill.name = "Füllung";
            fill.sprite = UiKit.Chip;
            fill.type = Image.Type.Sliced;
            fill.pixelsPerUnitMultiplier = 8;
            fill.rectTransform.anchorMin = Vector2.zero;
            fill.rectTransform.anchorMax = Vector2.one;
            fill.rectTransform.pivot = new Vector2(.5f, .5f);
            fill.rectTransform.offsetMin = fill.rectTransform.offsetMax = Vector2.zero;
            var slide = (RectTransform)new GameObject("Griffbereich", typeof(RectTransform)).transform;
            slide.SetParent(holder.rectTransform, false);
            slide.anchorMin = new Vector2(0, .5f);
            slide.anchorMax = new Vector2(1, .5f);
            slide.offsetMin = new Vector2(knob * .5f, -knob * .5f);
            slide.offsetMax = new Vector2(-knob * .5f, knob * .5f);
            var handle = CasingKit.Box(slide, 0, 0, knob, knob, Color.white);
            handle.name = "Griff";
            handle.sprite = CasingArt.Knob;
            handle.raycastTarget = true;
            handle.rectTransform.anchorMin = new Vector2(0, 0);
            handle.rectTransform.anchorMax = new Vector2(0, 1);
            handle.rectTransform.pivot = new Vector2(.5f, .5f);
            handle.rectTransform.anchoredPosition = Vector2.zero;
            handle.rectTransform.sizeDelta = new Vector2(knob, 0);
            var slider = holder.gameObject.AddComponent<Slider>();
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
            slider.minValue = min;
            slider.maxValue = max;
            slider.wholeNumbers = whole;
            var colors = slider.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = colors.selectedColor = CasingKit.KeyHover;
            colors.pressedColor = CasingKit.KeyDown;
            colors.colorMultiplier = 1;
            slider.colors = colors;
            if (changed != null) slider.onValueChanged.AddListener(changed);
            slot.transform.SetAsFirstSibling();
            Focus(holder, null);
            return slider;
        }

        /// <summary>Toggle (on/off) as a small switch.</summary>
        public static CasingToggle Toggle(RectTransform parent, string name, float x, float y, UnityAction action, float w = 46, float h = 24,
            ButtonVoice voice = ButtonVoice.Click)
        {
            var track = CasingKit.Sunk(parent, name, x, y, w, h);
            track.raycastTarget = true;
            var toggle = new CasingToggle { Track = track, Button = track.gameObject.AddComponent<Button>() };
            toggle.Button.targetGraphic = track;
            var colors = toggle.Button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = colors.selectedColor = CasingKit.KeyHover;
            colors.pressedColor = CasingKit.KeyDown;
            colors.disabledColor = CasingKit.KeyOff;
            colors.colorMultiplier = 1;
            toggle.Button.colors = colors;
            ButtonSound.Give(toggle.Button, voice);
            if (action != null) toggle.Button.onClick.AddListener(action);
            toggle.Fill = CasingKit.Box(track.rectTransform, 3, 3, w - 6, h - 6, CasingKit.Readout);
            toggle.Fill.name = "Licht";
            toggle.Fill.sprite = UiKit.Chip;
            toggle.Fill.type = Image.Type.Sliced;
            toggle.Fill.pixelsPerUnitMultiplier = 3.5f;
            toggle.Knob = CasingKit.Box(track.rectTransform, 1, 1, h - 2, h - 2, Color.white);
            toggle.Knob.name = "Griff";
            toggle.Knob.sprite = CasingArt.Knob;
            Focus(track, null);
            toggle.Set(false);
            return toggle;
        }

        /// <summary>Check box (a row of a list that is chosen or not); returns the frame and its tick.</summary>
        public static (Image frame, Image tick) Check(RectTransform parent, string name, float x, float y, float size = 22)
        {
            var frame = CasingKit.Box(parent, x, y, size, size, CasingKit.GlassLine);
            frame.name = name;
            frame.sprite = CasingArt.Ring;
            frame.type = Image.Type.Sliced;
            frame.pixelsPerUnitMultiplier = 2.2f;
            var tick = CasingKit.Picture(frame.rectTransform, "Haken", CasingArt.Glyph(CasingGlyph.Check), 3, 3, size - 6, size - 6, CasingKit.Readout);
            tick.enabled = false;
            return (frame, tick);
        }

        public static void SetCheck(Image frame, Image tick, bool on)
        {
            if (tick.enabled == on) return;
            tick.enabled = on;
            frame.color = on ? CasingKit.Readout : CasingKit.GlassLine;
        }

        /// <summary>
        /// List that scrolls, on a glass tile with a visible rail at its right edge. Put the rows into
        /// <see cref="ScrollRect.content"/> (it spans the width, rows are placed from its top) and set its height with
        /// <see cref="SetScrollHeight"/>. Rows that keyboard and gamepad reach get a <see cref="CasingInView"/> through
        /// <see cref="ListRow"/>, so the list follows the selection. The rows may use <c>width - ScrollInset</c>.
        /// </summary>
        public static ScrollRect Scroll(RectTransform parent, string name, float x, float y, float w, float h)
        {
            var area = CasingKit.Tile(parent, name, x, y, w, h);
            area.raycastTarget = true;
            var viewport = (RectTransform)new GameObject("Ausschnitt", typeof(RectTransform), typeof(RectMask2D)).transform;
            viewport.SetParent(area.rectTransform, false);
            CasingKit.Stretch(viewport, 4, 4, 16, 4);
            var content = (RectTransform)new GameObject("Zeilen", typeof(RectTransform)).transform;
            content.SetParent(viewport, false);
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(.5f, 1);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = Vector2.zero;
            var scroll = area.gameObject.AddComponent<ScrollRect>();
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
            return scroll;
        }

        /// <summary>What a list of <see cref="Scroll"/> loses of its width to its edge and its rail.</summary>
        public const float ScrollInset = 20;

        /// <summary>Sets the height of all rows of a list; <paramref name="toTop"/> shows its first row again.</summary>
        public static void SetScrollHeight(ScrollRect scroll, float height, bool toTop = false)
        {
            var content = scroll.content;
            if (!Mathf.Approximately(content.sizeDelta.y, height)) content.sizeDelta = new Vector2(0, height);
            if (!toTop) return;
            scroll.StopMovement();
            if (scroll.verticalScrollbar) scroll.verticalScrollbar.SetValueWithoutNotify(1);
            content.anchoredPosition = Vector2.zero;
        }

        /// <summary>
        /// Row of a list or a card that can be clicked: nothing at rest, a lighter plate under pointer and selection.
        /// Put picture and texts onto <c>button.transform</c>. Inside a <see cref="Scroll"/> pass the list as
        /// <paramref name="scroll"/>.
        /// </summary>
        public static Button ListRow(RectTransform parent, string name, float x, float y, float w, float h, UnityAction action,
            ButtonVoice voice = ButtonVoice.Pick, ScrollRect scroll = null)
        {
            var back = CasingKit.Box(parent, x, y, w, h, Color.white);
            back.name = name;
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
            colors.disabledColor = new Color(1, 1, 1, 0);
            colors.colorMultiplier = 1;
            colors.fadeDuration = .05f;
            button.colors = colors;
            ButtonSound.Give(button, voice);
            if (action != null) button.onClick.AddListener(action);
            if (scroll) back.gameObject.AddComponent<CasingInView>().Scroll = scroll;
            return button;
        }

        /// <summary>Text field in a sunken slot.</summary>
        public static TMP_InputField Field(RectTransform parent, string name, float x, float y, float w, float h, int limit, out TextMeshProUGUI placeholder)
        {
            var box = CasingKit.Sunk(parent, name, x, y, w, h);
            box.raycastTarget = true;
            var field = box.gameObject.AddComponent<TMP_InputField>();
            field.textViewport = box.rectTransform;
            field.textComponent = CasingKit.Text(box.rectTransform, "Text", 12, 0, w - 24, h, 15, CasingKit.Cream, TextRole.Value, true);
            placeholder = CasingKit.Text(box.rectTransform, "Platzhalter", 12, 0, w - 24, h, 15, CasingKit.Dim, TextRole.Value);
            field.placeholder = placeholder;
            field.lineType = TMP_InputField.LineType.SingleLine;
            field.characterLimit = limit;
            field.selectionColor = new Color32(70, 226, 244, 90);
            field.caretColor = CasingKit.Cream;
            Focus(box, null);
            return field;
        }
    }
}
