using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace PlanetHarvest.UI
{
    /// <summary>Squash and stretch for buttons: grows on hover/selection, squashes while pressed, springs back.</summary>
    public sealed class ButtonJuice : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler,
        IPointerUpHandler, ISelectHandler, IDeselectHandler
    {
        private bool hover, pressed, selected;
        private Vector3 velocity, current = Vector3.one;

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
            velocity = Vector3.zero;
            transform.localScale = Vector3.one;
        }

        private void Update()
        {
            Vector3 target = pressed ? new Vector3(1.05f, .9f, 1) : hover || selected ? new Vector3(1.05f, 1.05f, 1) : Vector3.one;
            // Critically under-damped spring: a little overshoot reads as "bouncy".
            float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
            velocity += (target - current) * (420 * dt);
            velocity *= Mathf.Exp(-22 * dt);
            current += velocity * dt;
            transform.localScale = current;
        }
    }

    /// <summary>Soft fade and pop when a panel appears (uses a CanvasGroup on the same object).</summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class UiFader : MonoBehaviour
    {
        public const float Seconds = .18f;
        private CanvasGroup group;
        private FitToScreen fit;
        private float shown;

        /// <summary>Current pop factor; multiplied with the screen fit (see <see cref="FitToScreen"/>).</summary>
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
            Pop = 1 + .06f * Mathf.Sin(eased * Mathf.PI) - .04f * (1 - eased);
            transform.localScale = Vector3.one * (fit ? fit.Fitted(Pop) : Pop);
        }
    }

    /// <summary>A number that counts up (or down) to its target and pops when it grows.</summary>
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
            format = pattern;
            if (!started) { shown = value; started = true; }
            if (value > target && started) punch = 1;
            target = value;
            Write();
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
            punch = Mathf.Max(0, punch - Time.unscaledDeltaTime * 2.5f);
            transform.localScale = Vector3.one * (1 + .18f * Mathf.Sin(punch * Mathf.PI));
        }

        private void Write() => label.text = string.Format(format, (long)System.Math.Round(shown));
    }

    /// <summary>One-shot pop (scale punch) for panels such as the contract card on completion.</summary>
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
            float wave = Mathf.Sin((1 - amount) * Mathf.PI * 3) * amount;
            transform.localScale = new Vector3(1 + .08f * wave, 1 - .05f * wave, 1);
        }
    }
}
