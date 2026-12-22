using PlanetHarvest.Mining;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// A special part in the middle of the building window (<see cref="BuildingScreen"/>): vehicle orders, robot list,
    /// sorting rules, drone routes, teleport targets, connections. It is built once, shown for the device the window
    /// holds and refilled by the window; it never opens a screen of its own.
    /// </summary>
    public abstract class DevicePart
    {
        protected EarthMining mining { get; private set; }
        protected RectTransform root { get; private set; }
        /// <summary>The window it lives in (to open another device or to redraw after a change).</summary>
        protected BuildingScreen window { get; private set; }
        protected DeviceTarget target { get; private set; }

        protected abstract string ObjectName { get; }

        public void Initialize(EarthMining owner, BuildingScreen screen, RectTransform parent, float x, float y, float w, float h)
        {
            mining = owner;
            window = screen;
            root = (RectTransform)new GameObject(ObjectName, typeof(RectTransform)).transform;
            root.SetParent(parent, false);
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(0, 1);
            root.anchoredPosition = new Vector2(x, -y);
            root.sizeDelta = new Vector2(w, h);
            Build(w, h);
            root.gameObject.SetActive(false);
        }

        protected abstract void Build(float w, float h);
        protected abstract void Fill();

        /// <summary>First control for keyboard and gamepad (null = none).</summary>
        public virtual GameObject First => null;

        public void Show(bool visible)
        {
            if (root.gameObject.activeSelf != visible) root.gameObject.SetActive(visible);
        }

        /// <summary>The window puts the part into the column that is free (narrow: the only one, wide: the right one).</summary>
        public void MoveTo(float x)
        {
            if (root.anchoredPosition.x != x) root.anchoredPosition = new Vector2(x, root.anchoredPosition.y);
        }

        public void Refresh(in DeviceTarget shown)
        {
            target = shown;
            Fill();
        }

        protected static TextMeshProUGUI Text(RectTransform parent, string name, float x, float y, float w, float h, int size, Color color,
            TextRole role, bool bold = false, TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft)
        {
            var label = UiKit.Label(parent, UiKit.Font, x, y, w, h, size, color, role, bold, alignment);
            label.name = name;
            return label;
        }

        protected static (Button button, TextMeshProUGUI label) Pill(RectTransform parent, string name, float x, float y, float w, float h,
            float size, UnityEngine.Events.UnityAction action)
        {
            var pill = ScreenKit.Pill(parent, x, y, w, h, size, action);
            pill.button.name = name;
            return pill;
        }
    }
}
