using System;
using PlanetHarvest.Audio;
using PlanetHarvest.Buildings;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Rules of the ratio slider (pure): two boundaries on a bar of 0 … 100 % divide it into the shares of outlet A (left of
    /// the first), B (between them) and C (right of the second). The first never passes the second.
    /// </summary>
    public static class RatioSlider
    {
        public const int Whole = SorterRules.Whole, Step = SorterRules.PartStep;

        /// <summary>Nearest step to a place on the bar (0 = left end, 1 = right end; beyond the ends counts as the end).</summary>
        public static int Snap(float place) => Mathf.RoundToInt(Mathf.Clamp01(place) * (Whole / Step)) * Step;

        /// <summary>
        /// Boundary (0, 1) a grip at <paramref name="at"/> percent means: the nearer one. Where both stand together the side
        /// decides, exactly on them -1: the first movement tells.
        /// </summary>
        public static int Nearest(int first, int second, float at)
        {
            float a = Mathf.Abs(at - first), b = Mathf.Abs(at - second);
            if (first != second) return a <= b ? 0 : 1;
            // At an end only one of them can move at all.
            if (first >= Whole) return 0;
            if (second <= 0) return 1;
            return a < Step * .5f ? -1 : at < first ? 0 : 1;
        }

        /// <summary>Moves one boundary to a value; the other one stops it.</summary>
        public static void Move(ref int first, ref int second, int which, int value)
        {
            if (which == 0) first = Mathf.Clamp(value, 0, second);
            else second = Mathf.Clamp(value, first, Whole);
        }

        /// <summary>Next step from a value that may lie between two steps (33 → 35 or 30).</summary>
        public static int Next(int value, int direction) =>
            Mathf.Clamp(direction > 0 ? (value / Step + 1) * Step : (value - 1 + Step) / Step * Step - Step, 0, Whole);

        /// <summary>Percent of an outlet (0 … 2).</summary>
        public static int Share(int first, int second, int outlet) => outlet == 0 ? first : outlet == 1 ? second - first : Whole - second;
    }

    /// <summary>
    /// Slider for the ratio of three outlets (<see cref="RatioSlider"/>): one bar in the colours of the outlets with two
    /// handles between them. A handle is dragged with the pointer, or selected with keys or stick and moved left and right.
    /// It snaps to steps of 5 %. <see cref="Changed"/> comes once per drag (on release) and once per key step, so a guest
    /// does not flood the host; <see cref="Moved"/> comes while it moves.
    /// </summary>
    public sealed class RatioBar : MonoBehaviour, IPointerDownHandler, IInitializePotentialDragHandler, IDragHandler, IPointerUpHandler
    {
        public const string HandlePrefix = "Verhältnisgriff:";
        private const float BarInset = 6, HandleWidth = 16, LabelSize = 13;
        /// <summary>Share from which a part carries its letter, and its letter with the number (%).</summary>
        private const int LetterFrom = 10, NumberFrom = 20;
        /// <summary>How long a guest's own setting stays on show until the host's answer has arrived (s).</summary>
        private const float AnswerSeconds = 2;

        private readonly RatioHandle[] handles = new RatioHandle[2];
        private readonly TextMeshProUGUI[] labels = new TextMeshProUGUI[SorterRules.Outlets];
        private RectTransform rect;
        private UiShape bar;
        private float width;
        private int first = RatioSlider.Whole / 2, second = RatioSlider.Whole, held = -1, language = -1;
        private bool pressed, drawn;
        private int pressedFirst, pressedSecond;
        private float awaitUntil;

        /// <summary>The ratio shown now moved (still held), and it was set.</summary>
        public event Action Moved, Changed;

        /// <summary>Percent of an outlet as shown.</summary>
        public int Share(int outlet) => RatioSlider.Share(first, second, outlet);

        public GameObject Handle(int which) => handles[which].gameObject;

        /// <summary>The bar is <paramref name="w"/> wide; the handles stand over it by half their width at both ends.</summary>
        public static RatioBar Make(RectTransform parent, string name, float x, float y, float w, float h)
        {
            // The whole field takes the pointer, also beside the ends of the bar.
            var field = UiKit.Box(parent, x - HandleWidth, y, w + 2 * HandleWidth, h, Color.clear);
            field.name = name;
            field.raycastTarget = true;
            var ratio = field.gameObject.AddComponent<RatioBar>();
            ratio.Build(field.rectTransform, w, h);
            return ratio;
        }

        private void Build(RectTransform field, float w, float h)
        {
            width = w;
            var area = UiKit.Box(field, HandleWidth, 0, w, h, Color.clear);
            area.name = "Leiste";
            rect = area.rectTransform;
            bar = UiGauges.Stack(rect, "Anteile", 0, BarInset, w, h - 2 * BarInset);
            for (int o = 0; o < labels.Length; o++)
            {
                labels[o] = UiKit.Label(rect, UiKit.Font, 0, BarInset, w, h - 2 * BarInset, LabelSize, UiKit.OnBright, TextRole.Caption, true,
                    TextAlignmentOptions.Center);
                labels[o].name = "Anteil";
            }
            for (int i = 0; i < handles.Length; i++)
            {
                var plate = UiKit.Box(rect, 0, 0, HandleWidth, h, Color.white);
                plate.name = HandlePrefix + i;
                UiKit.Round(plate, HandleWidth * .5f);
                var handle = handles[i] = plate.gameObject.AddComponent<RatioHandle>();
                handle.Bar = this;
                handle.Index = i;
                handle.targetGraphic = plate;
                var colors = handle.colors;
                colors.normalColor = UiKit.Paper;
                colors.highlightedColor = colors.selectedColor = UiKit.Cyan;
                colors.pressedColor = UiKit.Selection;
                colors.disabledColor = UiKit.Steel;
                colors.colorMultiplier = 1;
                colors.fadeDuration = .07f;
                handle.colors = colors;
                var groove = UiKit.Box(plate.rectTransform, HandleWidth * .5f - 1, h * .3f, 2, h * .4f, UiKit.Ink);
                groove.name = "Rille";
            }
            Draw();
        }

        /// <summary>Shows the saved ratio, unless the player is moving it or the host has not answered yet.</summary>
        public void Set(int shareA, int shareB)
        {
            int a = Mathf.Clamp(shareA, 0, RatioSlider.Whole), b = Mathf.Clamp(shareA + shareB, a, RatioSlider.Whole);
            if (pressed) return;
            if (a == first && b == second) awaitUntil = 0;
            else if (Time.unscaledTime < awaitUntil) return;
            else
            {
                first = a;
                second = b;
                drawn = false;
            }
            if (!drawn || language != Localization.Revision) Draw();
        }

        /// <summary>Another device: nothing the player set on the last one counts here.</summary>
        public void Forget()
        {
            pressed = false;
            held = -1;
            awaitUntil = 0;
        }

        private void OnDisable()
        {
            // Closed while a handle was held: the ratio stays as it was saved.
            if (!pressed) return;
            first = pressedFirst;
            second = pressedSecond;
            drawn = false;
            Forget();
        }

        /// <summary>A handle was moved with keys or stick.</summary>
        internal void Step(int which, int direction)
        {
            if (pressed) return;
            int a = first, b = second;
            RatioSlider.Move(ref first, ref second, which, RatioSlider.Next(which == 0 ? first : second, direction));
            if (first == a && second == b) return;
            UiSound.Press(ButtonVoice.Step);
            Draw();
            Commit();
        }

        private void Commit()
        {
            awaitUntil = Time.unscaledTime + AnswerSeconds;
            Moved?.Invoke();
            Changed?.Invoke();
        }

        // ------------------------------------------------------------------ pointer

        public void OnInitializePotentialDrag(PointerEventData data) => data.useDragThreshold = false;

        public void OnPointerDown(PointerEventData data)
        {
            if (data.button != PointerEventData.InputButton.Left || pressed || !Place(data, out float place)) return;
            pressed = true;
            pressedFirst = first;
            pressedSecond = second;
            held = RatioSlider.Nearest(first, second, place * RatioSlider.Whole);
            Follow(place);
            var events = EventSystem.current;
            if (events) events.SetSelectedGameObject(handles[Mathf.Max(0, held)].gameObject, data);
        }

        public void OnDrag(PointerEventData data)
        {
            if (pressed && data.button == PointerEventData.InputButton.Left && Place(data, out float place)) Follow(place);
        }

        public void OnPointerUp(PointerEventData data)
        {
            if (!pressed || data.button != PointerEventData.InputButton.Left) return;
            pressed = false;
            held = -1;
            if (first != pressedFirst || second != pressedSecond) Commit();
        }

        /// <summary>Place of the pointer along the bar (0 = left end, 1 = right end).</summary>
        private bool Place(PointerEventData data, out float place)
        {
            place = 0;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, data.position, data.pressEventCamera, out var point)) return false;
            place = (point.x - rect.rect.xMin) / width;
            return true;
        }

        private void Follow(float place)
        {
            int value = RatioSlider.Snap(place), a = first, b = second;
            if (held < 0)
            {
                // Both handles stand together: the one that can go where the pointer goes.
                if (value == first) return;
                held = value < first ? 0 : 1;
            }
            else if (Mathf.Abs(place * RatioSlider.Whole - (held == 0 ? first : second)) < RatioSlider.Step * .5f) return;
            RatioSlider.Move(ref first, ref second, held, value);
            if (first == a && second == b) return;
            UiSound.Press(ButtonVoice.Step);
            Draw();
            Moved?.Invoke();
        }

        // ------------------------------------------------------------------ drawing

        private void Draw()
        {
            drawn = true;
            language = Localization.Revision;
            float from = 0;
            for (int o = 0; o < labels.Length; o++)
            {
                int share = Share(o);
                float length = width * share / RatioSlider.Whole;
                bar.SetPart(o, share / (float)RatioSlider.Whole, BuildingModels.OutletColor(o));
                var label = labels[o];
                bool shown = share >= LetterFrom;
                if (label.gameObject.activeSelf != shown) label.gameObject.SetActive(shown);
                if (shown)
                {
                    // Clear of the handles, which stand over the ends of the part.
                    float inset = Mathf.Min(HandleWidth * .5f, length * .25f);
                    label.rectTransform.anchoredPosition = new Vector2(from + inset, -BarInset);
                    label.rectTransform.sizeDelta = new Vector2(length - 2 * inset, label.rectTransform.sizeDelta.y);
                    char letter = (char)('A' + o);
                    label.text = share >= NumberFrom ? Localization.Format("sorter.part", letter, share) : letter.ToString();
                }
                from += length;
            }
            // Handles that would cover each other stand side by side.
            float left = width * first / RatioSlider.Whole, right = width * second / RatioSlider.Whole;
            float apart = Mathf.Max(0, HandleWidth - (right - left)) * .5f;
            handles[0].Stand(left - apart - HandleWidth * .5f);
            handles[1].Stand(right + apart - HandleWidth * .5f);
        }
    }

    /// <summary>Handle of a <see cref="RatioBar"/>: left and right move it, up and down leave it (first ↔ second, then on).</summary>
    public sealed class RatioHandle : Selectable
    {
        [NonSerialized] public RatioBar Bar;
        [NonSerialized] public int Index;

        internal void Stand(float x) => ((RectTransform)transform).anchoredPosition = new Vector2(x, 0);

        public override void OnMove(AxisEventData data)
        {
            switch (data.moveDir)
            {
                case MoveDirection.Left: Bar.Step(Index, -1); break;
                case MoveDirection.Right: Bar.Step(Index, 1); break;
                case MoveDirection.Down when Index == 0: data.selectedObject = Bar.Handle(1); break;
                case MoveDirection.Up when Index == 1: data.selectedObject = Bar.Handle(0); break;
                default: base.OnMove(data); break;
            }
        }
    }
}
