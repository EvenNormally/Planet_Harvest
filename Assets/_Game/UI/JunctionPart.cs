using System.Text;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Rule of a junction mast (part of the building window, ENTSCHEIDUNGEN.md #292): even, priority or overflow, the chains
    /// that leave it in their order with what they carry per minute, and what waits in the holding loop. Every change goes
    /// through <see cref="EarthMining.SetJunction(BeamLine, int, int)"/> (a guest asks the host).
    /// </summary>
    public sealed class JunctionPart : DevicePart
    {
        public const string PartName = "Weichenregel";
        public const string RulePrefix = "Weiche:", RaisePrefix = "WeicheHoch:", CutPrefix = "WeicheLoesen:";
        private const float RowsY = 74, RowHeight = 52;

        private readonly Button[] rules = new Button[3];
        private readonly TextMeshProUGUI[] ruleLabels = new TextMeshProUGUI[3];
        private readonly TextMeshProUGUI[] names = new TextMeshProUGUI[BeamJunction.MaxOutlets], states = new TextMeshProUGUI[BeamJunction.MaxOutlets];
        private readonly RectTransform[] rows = new RectTransform[BeamJunction.MaxOutlets];
        private readonly Button[] raise = new Button[BeamJunction.MaxOutlets];
        private readonly TextMeshProUGUI[] raiseLabels = new TextMeshProUGUI[BeamJunction.MaxOutlets];
        private readonly Button[] cut = new Button[BeamJunction.MaxOutlets];
        private readonly TextMeshProUGUI[] cutLabels = new TextMeshProUGUI[BeamJunction.MaxOutlets];
        private TextMeshProUGUI explain, arrivals, loop;

        protected override string ObjectName => PartName;
        public override GameObject First => rules[0].gameObject;

        private JunctionMast Junction => mining.Beams ? mining.Beams.JunctionOf(target.Line, target.Node) : null;

        protected override void Build(float w, float h)
        {
            float width = (w - 16) / 3;
            for (int i = 0; i < rules.Length; i++)
            {
                int rule = i;
                (rules[i], ruleLabels[i]) = Pill(root, RulePrefix + (JunctionRule)i, i * (width + 8), 0, width, 32, 14, () => Order(rule));
            }
            explain = Text(root, "Erklärung", 4, 38, w - 8, 30, 12, UiKit.Muted, TextRole.Body);
            for (int i = 0; i < rows.Length; i++)
            {
                int index = i;
                var box = rows[i] = ScreenKit.Panel(root, "Abgang", 0, RowsY + i * (RowHeight + 6), w, RowHeight, 14).rectTransform;
                names[i] = Text(box, "Name", 16, 4, w - 236, 24, 15, UiKit.Paper, TextRole.Heading, true);
                names[i].overflowMode = TextOverflowModes.Truncate;
                states[i] = Text(box, "Zustand", 16, 27, w - 236, 20, 12, UiKit.Mint, TextRole.Value);
                (raise[i], raiseLabels[i]) = Pill(box, RaisePrefix + i, w - 122, 11, 110, 30, 12, () => Order(EarthMining.RaiseOutlet + index));
                (cut[i], cutLabels[i]) = Pill(box, CutPrefix + i, w - 208, 11, 78, 30, 12, () => Order(EarthMining.CutOutlet + index));
            }
            float below = RowsY + rows.Length * (RowHeight + 6) + 4;
            arrivals = Text(root, "Zuläufe", 4, below, w - 8, 24, 13, UiKit.Paper, TextRole.Body);
            loop = Text(root, "Warteschleife", 4, below + 26, w - 8, 44, 13, UiKit.Mint, TextRole.Value, false, TextAlignmentOptions.TopLeft);
        }

        private void Order(int order)
        {
            mining.SetJunction(target.Line, target.Node, order);
            window.Redraw();
        }

        protected override void Fill()
        {
            var junction = Junction;
            if (junction == null) return;
            var rule = junction.Logic.Rule;
            for (int i = 0; i < rules.Length; i++)
            {
                ruleLabels[i].text = Localization.Text("junction.rule." + i);
                ScreenKit.SetActive(rules[i], ruleLabels[i], (int)rule == i);
            }
            explain.text = Localization.Text("junction.explain." + (int)rule);
            var leaving = junction.LeavingLines;
            for (int i = 0; i < rows.Length; i++)
            {
                bool there = i < leaving.Count;
                rows[i].gameObject.SetActive(there);
                if (!there) continue;
                var line = leaving[i];
                bool overflow = rule == JunctionRule.Overflow && i == leaving.Count - 1 && i > 0;
                names[i].text = (rule == JunctionRule.Even ? "→ " : overflow ? Localization.Text("junction.overflow") + "  → " : i + 1 + ".  → ") +
                    (line.MastCount == 0 ? Localization.Text("junction.openBranch") : LinkHud.TargetName(mining, line));
                states[i].text = line.MastCount == 0 || !line.HasTarget ? Localization.Text("junction.noWay")
                    : mining.Beams.Replica ? "Mk " + BeamTiers.Numeral(line.Tier(0))
                    : Localization.Format("junction.rate", Mathf.RoundToInt(line.Chain.CubicMetresPerMinute));
                raise[i].gameObject.SetActive(i > 0 && rule != JunctionRule.Even);
                raiseLabels[i].text = Localization.Text("junction.raise");
                cut[i].gameObject.SetActive(line.Into != null);
                cutLabels[i].text = Localization.Text("junction.cut");
            }
            arrivals.text = Localization.Format("junction.arrivals", junction.ArrivingLines.Count, leaving.Count, BeamJunction.MaxLinks);
            loop.text = LoopText(junction.Logic.Loop);
        }

        private static string LoopText(HarvestInventory loop)
        {
            const double unit = HarvestInventory.CubicMetre;
            var text = new StringBuilder(96).Append(Localization.Format("junction.loop", (loop.Amount / unit).ToString("0.#"), (loop.Capacity / unit).ToString("0")));
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
                if (loop.AmountOf((MaterialId)m) > 0)
                    text.Append("  ·  ").Append(((MaterialId)m).Name()).Append(' ').Append((loop.AmountOf((MaterialId)m) / unit).ToString("0.#"));
            return text.ToString();
        }
    }
}
