using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Graphic displays of the "Feldgerät" UI, assembled from <see cref="UiShape"/> and the plates of <see cref="UiKit"/>:
    /// ring, segment bar, stacked bar, tank column, flow dashes, state lamp, key cap. Positions are layout pixels from the
    /// top left of the parent, like everywhere in the kit. Every display glides to a new value (<see cref="Glide"/>).
    /// The large graphics of the device faces (vessel, moving water, big number, flow arrow) are in <see cref="UiFaces"/>.
    /// </summary>
    public static class UiGauges
    {
        internal static UiShape Shape(RectTransform parent, string name, ShapeKind kind, float x, float y, float w, float h, Color32 colour)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(w, h);
            var shape = rect.gameObject.AddComponent<UiShape>();
            shape.Kind = kind;
            shape.color = colour;
            shape.raycastTarget = false;
            return shape;
        }

        /// <summary>Ring gauge (share of a whole, a countdown).</summary>
        public static Glide Ring(RectTransform parent, string name, float x, float y, float size, Color32 colour, float thickness = 4)
        {
            var shape = Shape(parent, name, ShapeKind.Ring, x, y, size, size, colour);
            shape.Thickness = thickness;
            return shape.gameObject.AddComponent<Glide>();
        }

        /// <summary>Bar of slanted segments (progress in steps, fill of a store).</summary>
        public static Glide Segments(RectTransform parent, string name, float x, float y, float w, float h, int count, Color32 colour)
        {
            var shape = Shape(parent, name, ShapeKind.Segments, x, y, w, h, colour);
            shape.Count = count;
            shape.Thickness = 2;
            return shape.gameObject.AddComponent<Glide>();
        }

        /// <summary>Bar made of coloured parts (what a backpack or store holds).</summary>
        public static UiShape Stack(RectTransform parent, string name, float x, float y, float w, float h) =>
            Shape(parent, name, ShapeKind.Stack, x, y, w, h, Color.white);

        /// <summary>Upright tank column with a surface line.</summary>
        public static Glide Column(RectTransform parent, string name, float x, float y, float w, float h, Color32 colour) =>
            Shape(parent, name, ShapeKind.Column, x, y, w, h, colour).gameObject.AddComponent<Glide>();

        /// <summary>Travelling dashes for a material flow; <see cref="FlowDashes.Rate"/> sets their speed.</summary>
        public static FlowDashes Flow(RectTransform parent, string name, float x, float y, float w, float h, Color32 colour, int dashes = 6)
        {
            var shape = Shape(parent, name, ShapeKind.Flow, x, y, w, h, colour);
            shape.Count = dashes;
            shape.Thickness = Mathf.Min(h, 4);
            return shape.gameObject.AddComponent<FlowDashes>();
        }

        /// <summary>History line of a measured value.</summary>
        public static UiShape Spark(RectTransform parent, string name, float x, float y, float w, float h, Color32 colour)
        {
            var shape = Shape(parent, name, ShapeKind.Spark, x, y, w, h, colour);
            shape.Thickness = 2;
            return shape;
        }

        /// <summary>State lamp: a small light with a dark socket; <see cref="Pulse"/> makes it breathe on a fault.</summary>
        public static Image Lamp(RectTransform parent, string name, float x, float y, float size = 12)
        {
            var socket = UiKit.Box(parent, x, y, size, size, UiKit.Ink);
            socket.name = name + "-Fassung";
            UiKit.Round(socket, size * .5f);
            var lamp = UiKit.Box(socket.rectTransform, 2, 2, size - 4, size - 4, UiKit.Mint);
            lamp.name = name;
            UiKit.Round(lamp, (size - 4) * .5f);
            lamp.gameObject.AddComponent<Pulse>().Target = lamp;
            return lamp;
        }

        /// <summary>Sets the lamp colour and lets it breathe while <paramref name="alarm"/> is set.</summary>
        public static void SetLamp(Image lamp, Color32 colour, bool alarm)
        {
            var pulse = lamp.GetComponent<Pulse>();
            Color32 now = lamp.color;
            bool same = now.r == colour.r && now.g == colour.g && now.b == colour.b;
            if (same && (!pulse || pulse.Running == alarm)) return;
            if (pulse) pulse.Run(false);
            if (!same) lamp.color = colour;
            if (pulse) pulse.Run(alarm);
        }

        /// <summary>
        /// Key cap: a dark cap with a lighter top edge and the key name, as wide as the name needs ("E", "LMB", "D-Pad Up").
        /// Returns the cap; <see cref="SetKeyCap"/> changes its text and width.
        /// </summary>
        public static RectTransform KeyCap(RectTransform parent, string name, float x, float y, float height = 20)
        {
            var cap = UiKit.Box(parent, x, y, height, height, KeyBody);
            cap.name = name;
            UiKit.Round(cap, 8);
            var top = UiKit.Box(cap.rectTransform, 1.5f, 1.5f, height - 3, height - 5, KeyTop);
            top.name = "Kappe";
            UiKit.Round(top, 7);
            top.rectTransform.anchorMin = new Vector2(0, 0);
            top.rectTransform.anchorMax = new Vector2(1, 1);
            top.rectTransform.offsetMin = new Vector2(1.5f, 3.5f);
            top.rectTransform.offsetMax = new Vector2(-1.5f, -1.5f);
            var label = UiKit.Label(cap.rectTransform, UiKit.Font, 0, 0, height, height - 2, Mathf.Max(11, height * .6f), UiKit.Paper, TextRole.Caption,
                true, TextAlignmentOptions.Center);
            label.name = "Taste";
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = new Vector2(3, 2);
            label.rectTransform.offsetMax = new Vector2(-3, 0);
            return cap.rectTransform;
        }

        private static readonly Color32 KeyBody = new Color32(12, 13, 20, 255);
        private static readonly Color32 KeyTop = new Color32(74, 84, 108, 255);

        /// <summary>Writes the key name and fits the cap to it; returns the new width.</summary>
        public static float SetKeyCap(RectTransform cap, string key)
        {
            var label = cap.GetComponentInChildren<TextMeshProUGUI>(true);
            float height = cap.sizeDelta.y;
            if (label.text != key)
            {
                label.text = key;
                float width = Mathf.Max(height, Mathf.Ceil(label.GetPreferredValues(key, 999, 0).x) + 10);
                cap.sizeDelta = new Vector2(width, height);
            }
            return cap.sizeDelta.x;
        }

        /// <summary>Thin seam between two rows of a plate.</summary>
        public static Image Seam(RectTransform parent, float x, float y, float w)
        {
            var line = UiKit.Box(parent, x, y, w, 1, UiKit.Seam);
            line.name = "Naht";
            return line;
        }
    }

    /// <summary>Lets the value of a <see cref="UiShape"/> glide to its target (<see cref="UiMotion.Approach"/>).</summary>
    [RequireComponent(typeof(UiShape))]
    public sealed class Glide : MonoBehaviour
    {
        private UiShape shape;
        private float target;
        private bool seeded;

        public UiShape Shape => shape ? shape : shape = GetComponent<UiShape>();
        public float Target => target;

        /// <summary>New target 0..1; the first value is shown at once.</summary>
        public void Set(float value)
        {
            target = Mathf.Clamp01(value);
            if (seeded) return;
            seeded = true;
            Shape.Value = target;
        }

        /// <summary>Shows the value without gliding (a screen that just opened).</summary>
        public void Snap(float value)
        {
            seeded = true;
            target = Mathf.Clamp01(value);
            Shape.Value = target;
        }

        private void Update()
        {
            if (!seeded || Mathf.Approximately(Shape.Value, target)) return;
            Shape.Value = UiMotion.Approach(Shape.Value, target, Time.unscaledDeltaTime);
        }
    }

    /// <summary>Moves the dashes of a flow shape. A rate of 0 stops them; with reduced motion they stand still.</summary>
    [RequireComponent(typeof(UiShape))]
    public sealed class FlowDashes : MonoBehaviour
    {
        /// <summary>Dash steps per second (0 = standing, about 2.5 = full rate).</summary>
        public float Rate;
        private UiShape shape;
        private float phase;

        public UiShape Shape => shape ? shape : shape = GetComponent<UiShape>();

        private void Update()
        {
            if (Rate <= 0 || UiMotion.Reduced) return;
            phase = (phase + Rate * Time.unscaledDeltaTime) % 1f;
            Shape.Value = phase;
        }
    }
}
