using PlanetHarvest.Audio;
using PlanetHarvest.Buildings;
using PlanetHarvest.Mining;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// The face of a device in the building window (<see cref="BuildingScreen"/>): one large part of 416 × 404 that shows
    /// what the device does (tank level, vehicle orders, robot list, sorting rules, drone routes). It is built once, shown
    /// for the device the window holds and refilled by the window four times a second and after every click; it never opens
    /// a screen of its own. Large graphics for it are in <see cref="UiFaces"/>.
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

        public void Refresh(in DeviceTarget shown)
        {
            target = shown;
            Fill();
        }

        // ------------------------------------------------------------------ what most faces show

        // Scratch lists of KeyFigures; the window fills one part at a time.
        private static readonly CardFact[] facts = new CardFact[8];
        private static readonly UpgradeFact[] steps = new UpgradeFact[6];

        /// <summary>What the device holds: a store, the box of a robot, a funnel, the ring of a junction; null = it holds nothing.</summary>
        protected HarvestInventory Content
        {
            get
            {
                switch (target.Kind)
                {
                    case DeviceKind.Building: return mining.Buildings.Ledger.Find(target.Id).Content;
                    case DeviceKind.Robot: return mining.FleetOf(target.Fleet).Robot(mining.RobotIndex(target)).Hopper;
                    case DeviceKind.Node:
                        var junction = mining.Beams ? mining.Beams.JunctionOf(target.Line, target.Node) : null;
                        return junction != null ? junction.Logic.Loop : target.Line.IsFunnel(target.Node) ? target.Line.Chain.Hopper : null;
                    default: return null;
                }
            }
        }

        /// <summary>
        /// Key figures of the device at the level it has, most important first: localization keys of the names and the
        /// written values, as many as fit into <paramref name="keys"/>. <paramref name="withoutCapacity"/> leaves out what
        /// a vessel already shows. Returns how many there are.
        /// </summary>
        protected int KeyFigures(string[] keys, string[] values, bool withoutCapacity = false)
        {
            string id = DeviceText.EntryId(mining, target);
            var context = window.Context;
            int used = 0, at = window.LevelIndex, tiers = window.Tiers;
            // Values of the level it has: the upgrade step's "now", at the highest level the last step's "next".
            int count = tiers > 1 ? BuildCardFacts.Upgrade(id, Mathf.Min(at, tiers - 2), context, steps) : 0;
            for (int i = 0; i < count && used < keys.Length; i++)
            {
                if (withoutCapacity && IsCapacity(steps[i].LabelKey)) continue;
                keys[used] = steps[i].LabelKey;
                values[used++] = FactText.Value(steps[i].Kind, at > tiers - 2 ? steps[i].Next : steps[i].Now, 0, steps[i].UnitKey);
            }
            if (count == 0)
            {
                count = BuildCardFacts.Fill(id, context, facts);
                for (int i = 0; i < count && used < keys.Length; i++)
                {
                    if (facts[i].Kind == FactKind.Size || facts[i].LabelKey == BuildCardFacts.LabelLimit || facts[i].Value <= 0) continue;
                    if (withoutCapacity && IsCapacity(facts[i].LabelKey)) continue;
                    keys[used] = facts[i].LabelKey;
                    values[used++] = FactText.Value(facts[i].Kind, facts[i].Value, facts[i].Value2, facts[i].UnitKey);
                }
            }
            if (target.Kind == DeviceKind.Building && used < keys.Length)
            {
                var hint = mining.Buildings.Hint(target.Id);
                if (hint.IsPump)
                {
                    keys[used] = "device.waterLeft";
                    values[used++] = Localization.Format("unit.m3", hint.BodyRemaining / HarvestInventory.CubicMetre);
                }
            }
            return used;
        }

        private static bool IsCapacity(string label) => label == BuildCardFacts.LabelCapacity || label == BuildCardFacts.LabelTank;

        protected static TextMeshProUGUI Text(RectTransform parent, string name, float x, float y, float w, float h, int size, Color color,
            TextRole role, bool bold = false, TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft)
        {
            var label = UiKit.Label(parent, UiKit.Font, x, y, w, h, size, color, role, bold, alignment);
            label.name = name;
            return label;
        }

        protected static (Button button, TextMeshProUGUI label) Pill(RectTransform parent, string name, float x, float y, float w, float h,
            float size, UnityEngine.Events.UnityAction action, ButtonVoice voice = ButtonVoice.Click)
        {
            var pill = ScreenKit.Pill(parent, x, y, w, h, size, action, voice);
            pill.button.name = name;
            return pill;
        }
    }
}
