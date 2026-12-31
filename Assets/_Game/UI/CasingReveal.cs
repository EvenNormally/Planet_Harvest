using System;
using PlanetHarvest.Audio;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// "New" in the windows of the "Gehäuse" look: a small plate with the word on a card (<see cref="Badge"/>), a number on
    /// a tab (<see cref="Counter"/>), and the moment a card is seen unlocked for the first time (<see cref="Play"/>): its
    /// padlock springs open and the card lights up once. What is new says <see cref="Progression.UnlockMemory"/>; this class
    /// only draws. All of it belongs on glass or rubber, never on lacquer, and nothing of it takes clicks.
    /// </summary>
    public static class CasingReveal
    {
        public const float BadgeWidth = 40, BadgeHeight = 18, CounterSize = 18;

        /// <summary>The word "new" on a small lit plate, hidden until <see cref="CasingBadge.Show"/>.</summary>
        public static CasingBadge Badge(RectTransform parent, string name, float x, float y)
        {
            var badge = Plate(parent, name, x, y, BadgeWidth, BadgeHeight, 11);
            badge.Word = true;
            return badge;
        }

        /// <summary>A number on a small lit plate, hidden while it is 0 (<see cref="CasingBadge.Count"/>).</summary>
        public static CasingBadge Counter(RectTransform parent, string name, float x, float y) =>
            Plate(parent, name, x, y, CounterSize, CounterSize, 11);

        private static CasingBadge Plate(RectTransform parent, string name, float x, float y, float w, float h, float size)
        {
            var plate = CasingKit.Box(parent, x, y, w, h, CasingKit.LampOk);
            plate.name = name;
            UiKit.Round(plate, 8);
            var badge = plate.gameObject.AddComponent<CasingBadge>();
            badge.Label = CasingKit.Text(plate.rectTransform, "Marke", 1, 0, w - 2, h, size, CasingKit.OnPrimary, TextRole.Caption, true,
                TextAlignmentOptions.Center);
            badge.Punch = plate.gameObject.AddComponent<Punch>();
            // It lifts on the spot, not out of its corner.
            plate.rectTransform.pivot = new Vector2(.5f, .5f);
            plate.rectTransform.anchoredPosition = new Vector2(x + w / 2, -(y + h / 2));
            plate.gameObject.SetActive(false);
            return badge;
        }

        /// <summary>
        /// Plays the opening on a card: it lights up, and with <paramref name="lockPicture"/> a padlock springs open at that
        /// place. With "reduce motion" only the light fades. One sound per call; of several cards at once only the first
        /// should be heard (<paramref name="heard"/>).
        /// </summary>
        /// <param name="card">The card; the effect stretches over it.</param>
        /// <param name="lockPicture">Where the padlock sat on this card; the picture may be off or show something else by now. Null for none.</param>
        /// <param name="delay">Seconds until it starts, to let several cards follow one another.</param>
        public static void Play(RectTransform card, Image lockPicture = null, float delay = 0, bool heard = true)
        {
            if (!card) return;
            var found = card.Find(CasingOpening.ObjectName);
            var opening = found ? found.GetComponent<CasingOpening>() : CasingOpening.Make(card);
            opening.Begin(lockPicture, delay, heard);
        }
    }

    /// <summary>A small lit plate that says "new" or a number.</summary>
    public sealed class CasingBadge : MonoBehaviour
    {
        internal TextMeshProUGUI Label;
        internal Punch Punch;
        internal bool Word;
        private int number = -1, language = -1;

        public bool Shown => gameObject.activeSelf;

        /// <summary>Shows or hides the word "new".</summary>
        public void Show(bool on)
        {
            if (on && Word && language != Localization.Revision)
            {
                language = Localization.Revision;
                Label.text = Localization.Text("unlock.new");
            }
            if (gameObject.activeSelf == on) return;
            gameObject.SetActive(on);
            if (on) Punch.Play();
        }

        /// <summary>Shows a number; 0 hides the plate.</summary>
        public void Count(int value)
        {
            if (value != number)
            {
                bool more = value > number;
                number = value;
                if (value > 0) Label.text = value > 9 ? "9+" : value.ToString();
                gameObject.SetActive(value > 0);
                if (value > 0 && more) Punch.Play();
            }
        }
    }

    /// <summary>Tells when a page is no longer shown (tab changed, window closed): what it showed has been seen then.</summary>
    public sealed class CasingPageLeft : MonoBehaviour
    {
        public Action Left;
        private void OnDisable() => Left?.Invoke();
    }

    /// <summary>The opening of one card (<see cref="CasingReveal.Play"/>): light over the card, padlock that jumps off.</summary>
    public sealed class CasingOpening : MonoBehaviour
    {
        internal const string ObjectName = "Enthüllung";
        /// <summary>The padlock shakes, then it springs up and is gone; the light rises with the jump and fades.</summary>
        private const float Shake = .22f, Jump = .4f, Light = .9f;

        private Image frame, glow, padlock;
        private RectTransform lockRect;
        private Vector2 lockHome;
        private float age, delay;
        private bool jumps, heard, running;

        internal static CasingOpening Make(RectTransform card)
        {
            var rect = (RectTransform)new GameObject(ObjectName, typeof(RectTransform)).transform;
            rect.SetParent(card, false);
            CasingKit.Stretch(rect, 0, 0, 0, 0);
            var opening = rect.gameObject.AddComponent<CasingOpening>();
            opening.glow = Stretched(rect, "Schein", CasingArt.Glow);
            opening.frame = Stretched(rect, "Rand", CasingArt.Ring);
            opening.frame.type = Image.Type.Sliced;
            opening.frame.pixelsPerUnitMultiplier = 1.6f;
            opening.padlock = CasingKit.Picture(rect, "Schloss offen", null, 0, 0, 24, 24, Color.white);
            opening.lockRect = opening.padlock.rectTransform;
            opening.lockRect.anchorMin = opening.lockRect.anchorMax = opening.lockRect.pivot = new Vector2(.5f, .5f);
            return opening;
        }

        private static Image Stretched(RectTransform parent, string name, Sprite sprite)
        {
            var image = CasingKit.Box(parent, 0, 0, 0, 0, Color.clear);
            image.name = name;
            image.sprite = sprite;
            CasingKit.Stretch(image.rectTransform, 0, 0, 0, 0);
            return image;
        }

        internal void Begin(Image lockPicture, float wait, bool sound)
        {
            age = 0;
            delay = wait;
            heard = sound;
            jumps = lockPicture;
            running = true;
            transform.SetAsLastSibling();
            if (lockPicture)
            {
                var from = lockPicture.rectTransform;
                padlock.sprite = IconKit.Get(Icon.Lock, CasingKit.LampWarn);
                float edge = Mathf.Max(20, Mathf.Min(from.rect.width, from.rect.height));
                lockRect.sizeDelta = new Vector2(edge, edge);
                // Middle of the old padlock in the coordinates of this layer, whose anchors sit in its own middle.
                Vector3 middle = ((RectTransform)transform).InverseTransformPoint(from.TransformPoint(from.rect.center));
                lockHome = (Vector2)middle - ((RectTransform)transform).rect.center;
                lockRect.anchoredPosition = lockHome;
            }
            gameObject.SetActive(true);
            Draw();
        }

        private void Update()
        {
            if (!running)
            {
                gameObject.SetActive(false);
                return;
            }
            if (delay > 0)
            {
                delay -= Time.unscaledDeltaTime;
                if (delay > 0) return;
            }
            float open = jumps ? Shake : 0;
            bool before = age < open || age <= 0;
            age += Time.unscaledDeltaTime;
            if (before && age >= open && heard) SoundBoard.Play(SoundId.LockOpen);
            Draw();
            if (age >= open + Light) running = false;
        }

        private void Draw()
        {
            float open = jumps ? Shake : 0, since = age - open;
            float light = since < 0 ? 0 : 1 - Mathf.Clamp01(since / Light);
            light *= light;
            Color colour = CasingKit.LampOk;
            glow.color = new Color(colour.r, colour.g, colour.b, light);
            frame.color = new Color(colour.r, colour.g, colour.b, light);
            padlock.enabled = jumps && since < Jump;
            if (!padlock.enabled) return;
            float up = Mathf.Clamp01(since / Jump);
            padlock.color = new Color(1, 1, 1, 1 - up);
            if (UiMotion.Reduced)
            {
                lockRect.anchoredPosition = lockHome;
                lockRect.localRotation = Quaternion.identity;
                lockRect.localScale = Vector3.one;
                return;
            }
            float shake = since < 0 && delay <= 0 ? Mathf.Sin(age * 70) * 9 : 0;
            lockRect.localRotation = Quaternion.Euler(0, 0, shake + up * 35);
            lockRect.anchoredPosition = lockHome + new Vector2(up * 10, 26 * Mathf.Sin(up * Mathf.PI * .6f));
            float size = 1 + .35f * Mathf.Sin(up * Mathf.PI * .5f);
            lockRect.localScale = new Vector3(size, size, 1);
        }

        /// <summary>The window closed in the middle of it: the card is simply open the next time.</summary>
        private void OnDisable()
        {
            running = false;
            glow.color = frame.color = Color.clear;
            padlock.enabled = false;
        }
    }
}
