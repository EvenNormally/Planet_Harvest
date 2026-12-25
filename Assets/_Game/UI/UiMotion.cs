using PlanetHarvest.Audio;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Motion rules of the UI (ENTSCHEIDUNGEN.md #329): short, without overshoot, the same everywhere. With
    /// <see cref="Reduced"/> (setting "Bewegung reduzieren") only the fade-in stays; values jump to their target.
    /// </summary>
    public static class UiMotion
    {
        /// <summary>Fade-in time of panels and cards.</summary>
        public const float FadeSeconds = .14f;
        /// <summary>How fast bars, rings and numbers close in on their target (share of the rest per second).</summary>
        public const float GlideRate = 9;
        /// <summary>Set from the settings: no pulses, no gliding values, no moving dashes.</summary>
        public static bool Reduced { get; set; }

        /// <summary>Moves a shown value towards its target without overshoot; returns the target when motion is reduced.</summary>
        public static float Approach(float shown, float target, float deltaTime)
        {
            if (Reduced || Mathf.Abs(target - shown) < .0015f) return target;
            return Mathf.Lerp(shown, target, 1 - Mathf.Exp(-GlideRate * deltaTime));
        }
    }

    /// <summary>Buttons answer the pointer: a little larger on hover or selection, a little flatter while pressed.</summary>
    public sealed class ButtonJuice : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler,
        IPointerUpHandler, ISelectHandler, IDeselectHandler
    {
        private bool hover, pressed, selected;
        private Vector3 current = Vector3.one;

        public void OnPointerEnter(PointerEventData _) => hover = true;
        public void OnPointerExit(PointerEventData _) { hover = false; pressed = false; }
        public void OnPointerDown(PointerEventData _) => pressed = true;
        public void OnPointerUp(PointerEventData _) => pressed = false;
        public void OnSelect(BaseEventData _) => selected = true;
        public void OnDeselect(BaseEventData _) => selected = false;

        private void OnDisable()
        {
            hover = pressed = selected = false;
            current = Vector3.one;
            transform.localScale = Vector3.one;
        }

        private void Update()
        {
            Vector3 target = UiMotion.Reduced ? Vector3.one
                : pressed ? new Vector3(.98f, .95f, 1) : hover || selected ? new Vector3(1.025f, 1.025f, 1) : Vector3.one;
            if (current == target) return;
            // Eases in without a bounce and settles exactly, so a resting button costs nothing.
            current = Vector3.Lerp(current, target, 1 - Mathf.Exp(-26 * Mathf.Min(Time.unscaledDeltaTime, .05f)));
            if ((current - target).sqrMagnitude < 1e-6f) current = target;
            transform.localScale = current;
        }
    }

    /// <summary>
    /// The sound of a button, in one place for all of them: its voice when it is pressed (pointer, keyboard, gamepad or a
    /// key that stands for it), a soft tick when the pointer moves onto it. Every button has exactly one.
    /// </summary>
    public sealed class ButtonSound : MonoBehaviour, IPointerEnterHandler
    {
        private Button button;
        private ButtonVoice voice;

        /// <summary>Gives a button its voice (or another one). Call it before adding the action, so the press is heard first.</summary>
        public static void Give(Button button, ButtonVoice voice = ButtonVoice.Click)
        {
            var sound = button.GetComponent<ButtonSound>();
            if (!sound)
            {
                sound = button.gameObject.AddComponent<ButtonSound>();
                sound.button = button;
                button.onClick.AddListener(sound.Press);
            }
            sound.voice = voice;
        }

        private void Press() => UiSound.Press(voice);

        /// <summary>Only a pointer that moved: a window opening under a resting one stays silent.</summary>
        public void OnPointerEnter(PointerEventData data)
        {
            if (data.delta.sqrMagnitude > 0 && button && button.IsInteractable()) UiSound.Hover();
        }
    }

    /// <summary>Soft fade when a panel appears (uses a CanvasGroup on the same object); it grows the last 1.5 % in.</summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class UiFader : MonoBehaviour
    {
        public const float Seconds = UiMotion.FadeSeconds;
        private CanvasGroup group;
        private FitToScreen fit;
        private float shown;

        /// <summary>Current size factor; multiplied with the screen fit (see <see cref="FitToScreen"/>). Never above 1.</summary>
        public float Pop { get; private set; } = 1;

        private void OnEnable()
        {
            if (!group) group = GetComponent<CanvasGroup>();
            if (!group) group = gameObject.AddComponent<CanvasGroup>();
            if (!fit) fit = GetComponent<FitToScreen>();
            shown = 0;
            Apply();
        }

        private void Update()
        {
            if (shown >= 1) return;
            shown = Mathf.Min(1, shown + Time.unscaledDeltaTime / Seconds);
            Apply();
        }

        private void Apply()
        {
            float eased = 1 - (1 - shown) * (1 - shown);
            group.alpha = eased;
            Pop = UiMotion.Reduced ? 1 : 1 - .015f * (1 - eased);
            transform.localScale = Vector3.one * (fit ? fit.Fitted(Pop) : Pop);
        }
    }

    /// <summary>A number that counts up (or down) to its target and lifts briefly when it grows.</summary>
    public sealed class CountUp : MonoBehaviour
    {
        private TextMeshProUGUI label;
        private double shown, target;
        private string format = "{0}";
        private float punch;
        private bool started;

        public void Set(long value, string pattern)
        {
            if (!label) label = GetComponent<TextMeshProUGUI>();
            bool changed = pattern != format;
            format = pattern;
            if (!started || UiMotion.Reduced) { shown = value; started = true; changed = true; }
            else if (value > target) punch = 1;
            if (value != (long)target) changed = true;
            target = value;
            if (changed) Write();
        }

        private void Update()
        {
            if (!label) return;
            if (System.Math.Abs(shown - target) > .01)
            {
                double step = System.Math.Max(1, System.Math.Abs(target - shown)) * Mathf.Min(1, Time.unscaledDeltaTime * 7);
                shown = target > shown ? System.Math.Min(target, shown + step) : System.Math.Max(target, shown - step);
                Write();
            }
            if (punch <= 0) return;
            punch = Mathf.Max(0, punch - Time.unscaledDeltaTime * 3f);
            transform.localScale = Vector3.one * (1 + .07f * Mathf.Sin(punch * Mathf.PI));
        }

        private void Write() => label.text = string.Format(format, Localization.Number((long)System.Math.Round(shown)));
    }

    /// <summary>One-shot lift for a panel that has news (contract done, quota jump): grows 4 % and settles, no wobble.</summary>
    public sealed class Punch : MonoBehaviour
    {
        private float amount;
        public void Play(float strength = 1) => amount = strength;
        /// <summary>Remaining strength of the running punch, 0 when at rest.</summary>
        public float Amount => amount;

        private void Update()
        {
            if (amount <= 0) return;
            amount = Mathf.Max(0, amount - Time.unscaledDeltaTime * 2.8f);
            float lift = UiMotion.Reduced ? 0 : Mathf.Sin(amount * Mathf.PI) * .04f;
            transform.localScale = new Vector3(1 + lift, 1 + lift, 1);
        }
    }

    /// <summary>Slow breathing of a lamp or frame that asks for attention (fault, new step). Off when motion is reduced.</summary>
    public sealed class Pulse : MonoBehaviour
    {
        public Graphic Target;
        /// <summary>Lowest alpha of the breath; the highest is the graphic's own.</summary>
        public float Low = .35f;
        public float Seconds = 1.1f;
        private float full = 1;
        private bool running;

        public bool Running => running;

        /// <summary>Starts or stops the breath; stopping restores the full alpha.</summary>
        public void Run(bool on)
        {
            if (!Target) Target = GetComponent<Graphic>();
            if (on == running || !Target) return;
            running = on;
            if (on) full = Target.color.a > 0 ? Target.color.a : 1;
            else SetAlpha(full);
        }

        private void Update()
        {
            if (!running || !Target) return;
            if (UiMotion.Reduced) { SetAlpha(full); return; }
            float wave = .5f + .5f * Mathf.Cos(Time.unscaledTime * Mathf.PI * 2 / Seconds);
            SetAlpha(Mathf.Lerp(Low * full, full, wave));
        }

        private void SetAlpha(float alpha)
        {
            var color = Target.color;
            if (Mathf.Approximately(color.a, alpha)) return;
            color.a = alpha;
            Target.color = color;
        }
    }
}
