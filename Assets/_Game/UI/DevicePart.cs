using PlanetHarvest.Audio;
using PlanetHarvest.Buildings;
using PlanetHarvest.Mining;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// The face of a device in the building window (<see cref="BuildingScreen"/>): one large part of its own size that shows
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

        /// <summary>
        /// Size of the face. The window grows around it (ENTSCHEIDUNGEN.md #596): with the head, the message line and the
        /// action row it may be at most <see cref="BuildingScreen.MaxWidth"/> × <see cref="BuildingScreen.MaxHeight"/>.
        /// </summary>
        public virtual Vector2 Size => new Vector2(BuildingScreen.Column, BuildingScreen.PartHeight);

        /// <summary>
        /// True: the window lays one glass under the whole face (faces drawn for a dark plate). A face of the "Gehäuse"
        /// look returns false and brings its own glass, with its setting rows on the paint below it.
        /// </summary>
        public virtual bool Glazed => true;

        /// <summary>The face has a key of its own for this help, so the head does not offer it a second time.</summary>
        public virtual bool Offers(SheetFix fix) => false;

        /// <summary>The frame of the window: pages and lists of the face open in it.</summary>
        protected CasingWindow Casing => window.Frame;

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

        /// <summary>The face has the size it names now (a part with two sizes, like the depot with its list and one robot).</summary>
        public void Fit(Vector2 size)
        {
            if (root && root.sizeDelta != size) root.sizeDelta = size;
        }

        protected abstract void Build(float w, float h);
        protected abstract void Fill();

        // The window still owns the range check, hotkey, primary colour and command for a key on the diagram.
        internal sealed class ActionKey
        {
            public readonly Button Button;
            public readonly PointerWatch Watch;
            private readonly TextMeshProUGUI label;
            private readonly RectTransform cap;
            private string binding;

            public ActionKey(Button button, TextMeshProUGUI text, RectTransform keyCap, bool explain)
            {
                Button = button;
                label = text;
                cap = keyCap;
                if (explain) Watch = button.gameObject.AddComponent<PointerWatch>();
            }

            public void Write(string text, bool usable, bool primary, string key)
            {
                if (label.text != text) label.text = text;
                label.color = !usable ? CasingKit.Dim : primary ? CasingKit.Primary : CasingKit.Cream;
                if (!cap || key == binding) return;
                binding = key;
                bool keyed = !string.IsNullOrEmpty(key);
                cap.gameObject.SetActive(keyed);
                if (keyed) UiGauges.SetKeyCap(cap, key);
            }
        }

        internal ActionKey Main { get; private set; }
        internal ActionKey Second { get; private set; }
        internal ActionKey Power { get; private set; }
        internal bool HasMain => Main != null;

        protected void MainOnGlass(Image hit, Image part, TextMeshProUGUI text, RectTransform keyCap, Image focus = null)
        {
            hit.name = BuildingScreen.MainButton;
            Main = new ActionKey(CasingControls.DiagramKey(part, () => window.ActivateMain(), focus, hit: hit), text, keyCap, false);
        }

        protected void SecondOnGlass(Image hit, Image part, TextMeshProUGUI text, RectTransform keyCap, Image focus = null)
        {
            hit.name = BuildingScreen.SecondButton;
            Second = new ActionKey(CasingControls.DiagramKey(part, () => window.ActivateSecond(), focus, hit: hit), text, keyCap, true);
        }

        protected void SwitchOnGlass(Image hit, Image part, TextMeshProUGUI text, Image focus = null)
        {
            hit.name = BuildingScreen.SwitchButton;
            Power = new ActionKey(CasingControls.DiagramKey(part, () => window.Switch(), focus, ButtonVoice.None, hit), text, null, true);
        }

        /// <summary>First control for keyboard and gamepad (null = none).</summary>
        public virtual GameObject First => Main?.Button.gameObject;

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
    }
}
