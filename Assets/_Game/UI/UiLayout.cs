using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Text roles of the UI kit. Each role fixes wrapping, auto-size range and overflow, so no label decides that
    /// alone. Sizes are reference pixels at 720 px height (×1.5 at 1080p): body text never below 12 (18 px at 1080p),
    /// hints never below 11 (16.5 px at 1080p).
    /// </summary>
    public enum TextRole { Title, Heading, Value, Body, Hint, Caption }

    public static class UiText
    {
        /// <summary>Backpack capacity in m³ for labels; the endless developer pack shows "∞".</summary>
        public static object PackCapacity(PlanetHarvest.Mining.HarvestInventory pack) =>
            pack.Capacity >= PlanetHarvest.Core.DeveloperMode.EndlessCapacity ? "∞"
                : (object)(pack.Capacity / PlanetHarvest.Mining.HarvestInventory.CubicMetre);

        public static float Minimum(TextRole role) => role switch
        {
            TextRole.Title => 20,
            TextRole.Heading => 14,
            TextRole.Value => 12,
            TextRole.Body => 12,
            TextRole.Hint => 11,
            _ => 11
        };

        /// <summary>
        /// Applies a role: single-line roles (title, heading, value, caption) shrink to fit down to their minimum and
        /// end in an ellipsis only beyond that; body and hint wrap and shrink. The preferred size never falls below
        /// the role minimum.
        /// </summary>
        public static void Apply(TMP_Text label, TextRole role, float size)
        {
            float min = Minimum(role);
            label.fontSize = Mathf.Max(size, min);
            label.enableAutoSizing = true;
            label.fontSizeMax = label.fontSize;
            label.fontSizeMin = min;
            bool wrap = role == TextRole.Body || role == TextRole.Hint;
            label.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            // The Fredoka atlas has no ellipsis glyph; nothing may be cut anyway (UiLayoutPlayTests), so truncate as a last resort.
            label.overflowMode = TextOverflowModes.Truncate;
            label.extraPadding = true;
        }

        /// <summary>
        /// Turns [Key] tokens into key chips (rich text highlight). "[E] Load" → a light rounded-looking key marker.
        /// </summary>
        public static string Keys(string text)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf('[') < 0) return text;
            var result = new StringBuilder(text.Length + 64);
            int i = 0;
            while (i < text.Length)
            {
                int open = text.IndexOf('[', i);
                int close = open >= 0 ? text.IndexOf(']', open + 1) : -1;
                if (open < 0 || close < 0) { result.Append(text, i, text.Length - i); break; }
                result.Append(text, i, open - i);
                result.Append("<mark=#FFFFFF38 padding=\"6,6,1,1\"><b>").Append(text, open + 1, close - open - 1).Append("</b></mark>");
                i = close + 1;
            }
            return result.ToString();
        }

        /// <summary>Dark outline for text drawn straight over the world (compass, hints, toasts).</summary>
        public static void Readable(TMP_Text label, float width = .22f)
        {
            label.outlineWidth = width;
            label.outlineColor = new Color32(14, 12, 40, 230);
        }

        /// <summary>WCAG relative luminance of an sRGB colour.</summary>
        public static float Luminance(Color c)
        {
            static float Channel(float v) => v <= .03928f ? v / 12.92f : Mathf.Pow((v + .055f) / 1.055f, 2.4f);
            return .2126f * Channel(c.r) + .7152f * Channel(c.g) + .0722f * Channel(c.b);
        }

        /// <summary>WCAG contrast ratio of two opaque colours (1..21).</summary>
        public static float Contrast(Color a, Color b)
        {
            float la = Luminance(a), lb = Luminance(b);
            return (Mathf.Max(la, lb) + .05f) / (Mathf.Min(la, lb) + .05f);
        }

        /// <summary>A panel colour composed over a background (alpha blend), for contrast checks.</summary>
        public static Color Over(Color top, Color below) =>
            new Color(Mathf.Lerp(below.r, top.r, top.a), Mathf.Lerp(below.g, top.g, top.a), Mathf.Lerp(below.b, top.b, top.a), 1);
    }

    /// <summary>
    /// Keeps a fixed-size panel inside its parent: scales it down (never up) when the screen is smaller than the
    /// panel plus margin, e.g. at 150 % UI scale or on 16:10. Layout stays authored at 100 %.
    /// </summary>
    [ExecuteAlways, RequireComponent(typeof(RectTransform))]
    public sealed class FitToScreen : MonoBehaviour
    {
        [SerializeField] private float margin = 16;
        private RectTransform rect;
        private UiFader fader;

        /// <summary>Factor that makes the panel fit its parent (1 when it already fits).</summary>
        public float Scale { get; private set; } = 1;
        private float room = 1;

        /// <summary>
        /// Final scale with an opening pop: the pop may overshoot only as far as the free room allows, so a fitted
        /// panel never leaves the screen (also between Update and LateUpdate).
        /// </summary>
        public float Fitted(float pop) => Mathf.Min(Scale * pop, Mathf.Max(Scale, room));

        public void Refresh()
        {
            if (!rect) rect = (RectTransform)transform;
            if (!fader) fader = GetComponent<UiFader>();
            var parent = rect.parent as RectTransform;
            if (!parent) return;
            Vector2 available = parent.rect.size - Vector2.one * margin * 2;
            Vector2 size = rect.rect.size;
            room = Mathf.Min(available.x / Mathf.Max(1, size.x), available.y / Mathf.Max(1, size.y));
            Scale = Mathf.Max(.4f, Mathf.Min(1, room));
            rect.localScale = Vector3.one * Fitted(fader ? fader.Pop : 1);
        }

        private void OnEnable() => Refresh();
        private void OnRectTransformDimensionsChange() => Refresh();
        private void LateUpdate() => Refresh();
    }

    /// <summary>Insets a full-screen root to <see cref="Screen.safeArea"/> (notches, TV overscan).</summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class SafeArea : MonoBehaviour
    {
        private Rect applied;
        private Vector2Int screen;

        private void LateUpdate()
        {
            var area = Screen.safeArea;
            var size = new Vector2Int(Screen.width, Screen.height);
            if (area == applied && size == screen || size.x <= 0 || size.y <= 0) return;
            applied = area;
            screen = size;
            var rect = (RectTransform)transform;
            rect.anchorMin = new Vector2(area.xMin / size.x, area.yMin / size.y);
            rect.anchorMax = new Vector2(area.xMax / size.x, area.yMax / size.y);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }

    /// <summary>
    /// A panel that wraps one label: width follows the text between min and max, height follows the wrapped lines.
    /// Used for the action hint and the info box so text never leaves its box (DE and EN differ in length).
    /// </summary>
    public sealed class AutoBox : MonoBehaviour
    {
        public TMP_Text Label;
        public float MinWidth = 220, MaxWidth = 720, Padding = 14, MinHeight = 30;
        /// <summary>Grows upwards (bottom anchored) or downwards (top anchored); set by the pivot of the panel.</summary>
        private string shown;

        public void Fit()
        {
            if (!Label || Label.text == shown) return;
            shown = Label.text;
            var rect = (RectTransform)transform;
            float size = Label.fontSizeMax;
            Vector2 single = Label.GetPreferredValues(shown, 9999, 0);
            float width = Mathf.Clamp(single.x + Padding * 2 + 4, MinWidth, MaxWidth);
            float height = Mathf.Max(MinHeight, Label.GetPreferredValues(shown, width - Padding * 2, 0).y + Padding);
            rect.sizeDelta = new Vector2(width, height);
            var text = Label.rectTransform;
            text.anchorMin = Vector2.zero;
            text.anchorMax = Vector2.one;
            text.pivot = new Vector2(.5f, .5f);
            text.offsetMin = new Vector2(Padding, Padding * .35f);
            text.offsetMax = new Vector2(-Padding, -Padding * .35f);
            Label.fontSize = size;
        }

        private void LateUpdate() => Fit();
    }

    /// <summary>
    /// Keeps a minimum layout area for the HUD: when the canvas (after the player's UI scale) is smaller than
    /// <see cref="MinSize"/>, the HUD is drawn at a smaller scale over the full area instead of letting its corner
    /// panels overlap. Anchored layouts inside stay unchanged.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class HudScaler : MonoBehaviour
    {
        // 1080: compass (W/2 + 170) and contract card (W - 352) stay apart with a margin.
        public static readonly Vector2 MinSize = new Vector2(1080, 600);
        public float Scale { get; private set; } = 1;

        public void Refresh()
        {
            var rect = (RectTransform)transform;
            var parent = rect.parent as RectTransform;
            if (!parent) return;
            Vector2 available = parent.rect.size;
            if (available.x <= 0 || available.y <= 0) return;
            Scale = Mathf.Min(1, available.x / MinSize.x, available.y / MinSize.y);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = available / Scale;
            rect.localScale = Vector3.one * Scale;
        }

        private void OnEnable() => Refresh();
        private void OnRectTransformDimensionsChange() => Refresh();
        private void LateUpdate() => Refresh();
    }
}
