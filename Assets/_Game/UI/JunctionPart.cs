using PlanetHarvest.Audio;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Rule of a junction mast (part of the building window, ENTSCHEIDUNGEN.md #292): even, priority or overflow, one lane per
    /// chain that leaves it in its order (lamp, target, flow dashes and a segment bar for its share of what leaves), then the
    /// holding loop as a vessel with the material in it, as large as the lanes leave room, and the used connections. Every change goes through
    /// <see cref="EarthMining.SetJunction(BeamLine, int, int)"/> (a guest asks the host).
    /// </summary>
    public sealed class JunctionPart : DevicePart
    {
        public const string PartName = "Weichenregel";
        public const string RulePrefix = "Weiche:", RaisePrefix = "WeicheHoch:", CutPrefix = "WeicheLoesen:";
        private const float LanesY = 66, LaneHeight = 62, LaneStep = 66, VesselWidth = 136, MostStatus = 204;

        private sealed class Lane
        {
            public RectTransform Box;
            public Image Lamp;
            public TextMeshProUGUI Name, State, RaiseLabel, CutLabel;
            public FlowDashes Flow;
            public Glide Share;
            public Button Raise, Cut;
        }

        private readonly Button[] rules = new Button[3];
        private readonly TextMeshProUGUI[] ruleLabels = new TextMeshProUGUI[3];
        private readonly Lane[] lanes = new Lane[BeamJunction.MaxOutlets];
        private TextMeshProUGUI explain, arrivals;
        private RectTransform status;
        private Image[] links;
        private Vessel loop;
        private BigNumber held;
        private int lanesLaid = -1, revision = -1;
        private long heldSeen = -1, roomSeen = -1;

        protected override string ObjectName => PartName;
        public override GameObject First => rules[0].gameObject;

        private JunctionMast Junction => mining.Beams ? mining.Beams.JunctionOf(target.Line, target.Node) : null;

        protected override void Build(float w, float h)
        {
            float width = (w - 12) / 3;
            for (int i = 0; i < rules.Length; i++)
            {
                int rule = i;
                (rules[i], ruleLabels[i]) = Pill(root, RulePrefix + (JunctionRule)i, i * (width + 6), 0, width, 28, 12, () => Order(rule), ButtonVoice.Tab);
                StoragePart.Tight(ruleLabels[i], 4, width - 8, 28);
            }
            explain = Text(root, "Erklärung", 2, 31, w - 4, 32, 12, UiKit.Muted, TextRole.Body);
            for (int i = 0; i < lanes.Length; i++)
            {
                int index = i;
                var box = ScreenKit.Panel(root, "Abgang", 0, LanesY + i * LaneStep, w, LaneHeight, 14).rectTransform;
                var lane = lanes[i] = new Lane { Box = box };
                lane.Lamp = UiGauges.Lamp(box, "Lampe", 12, 10);
                lane.Name = Text(box, "Name", 30, 5, 214, 22, 13, UiKit.Paper, TextRole.Caption, true);
                lane.Flow = UiGauges.Flow(box, "Fluss", 250, 12, 64, 8, UiKit.Cyan, 5);
                (lane.Cut, lane.CutLabel) = Pill(box, CutPrefix + i, w - 92, 5, 84, 24, 12, () => Order(EarthMining.CutOutlet + index));
                StoragePart.Face(lane.Cut, lane.CutLabel, IconKit.Get(Icon.StateCross, UiKit.Paper), 13);
                lane.Share = UiGauges.Segments(box, "Anteil", 12, 41, 92, 8, 10, UiKit.Orange);
                lane.State = Text(box, "Zustand", 114, 34, 174, 22, 12, UiKit.Paper, TextRole.Caption);
                (lane.Raise, lane.RaiseLabel) = Pill(box, RaisePrefix + i, w - 120, 33, 112, 24, 12, () => Order(EarthMining.RaiseOutlet + index));
                StoragePart.Face(lane.Raise, lane.RaiseLabel, IconKit.Get(Icon.ActUpgrade), 14);
            }
            const float statusY = LanesY + BeamJunction.MaxOutlets * LaneStep, textX = VesselWidth + 28;
            status = ScreenKit.Panel(root, "Anschlussfeld", 0, statusY, w, h - statusY, 14).rectTransform;
            loop = UiFaces.Container(status, "Warteschleife", 12, 10, VesselWidth, h - statusY - 20);
            held = UiFaces.Number(status, "Schleifeninhalt", textX, 8, w - textX - 10, 34);
            links = ScreenKit.Pips(status, textX, 80, BeamJunction.MaxLinks, 20);
            arrivals = Text(status, "Zuläufe", textX, 96, w - textX - 10, 34, 12, UiKit.Muted, TextRole.Body);
        }

        /// <summary>The holding loop takes the room the lanes leave.</summary>
        private void Lay(int count)
        {
            if (lanesLaid == count) return;
            lanesLaid = count;
            float below = LanesY + count * LaneStep, height = Mathf.Min(MostStatus, BuildingScreen.PartHeight - below);
            status.anchoredPosition = new Vector2(0, -below);
            status.sizeDelta = new Vector2(status.sizeDelta.x, height);
            loop.rectTransform.sizeDelta = new Vector2(VesselWidth, height - 20);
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
            bool replica = mining.Beams.Replica;
            float total = 0;
            for (int i = 0; i < leaving.Count; i++) total += leaving[i].Chain.CubicMetresPerMinute;
            for (int i = 0; i < lanes.Length; i++)
            {
                var lane = lanes[i];
                StoragePart.Show(lane.Box, i < leaving.Count);
                if (i >= leaving.Count) continue;
                var line = leaving[i];
                bool overflow = rule == JunctionRule.Overflow && i == leaving.Count - 1 && i > 0, wayOut = line.MastCount > 0 && line.HasTarget;
                float rate = line.Chain.CubicMetresPerMinute, share = !replica && total > 0 ? rate / total : 0;
                bool moving = wayOut && (replica ? line.Chain.LumpCount > 0 : rate > 0);
                string name = line.MastCount == 0 ? Localization.Text("junction.openBranch") : LinkHud.TargetName(mining, line);
                StoragePart.WriteName(lane.Name, overflow ? Localization.Format("rules.overflowTo", name)
                    : rule == JunctionRule.Priority ? Localization.Format("rules.place", i + 1, name) : name);
                StoragePart.Signal(lane.Lamp, true, !wayOut, moving);
                StoragePart.Dashes(lane.Flow, wayOut, moving);
                // The dashes grow with the share, so the main way out is seen without reading.
                lane.Flow.Shape.Thickness = replica || total <= 0 ? 3 : Mathf.Lerp(2, 8, share);
                lane.Share.Set(share);
                lane.State.text = !wayOut ? Localization.Text("junction.noWay")
                    : replica ? Localization.Format("rules.tierHost", BeamTiers.Numeral(line.Tier(0)))
                    : Localization.Format("rules.rateShare", Mathf.RoundToInt(rate), Mathf.RoundToInt(share * 100));
                lane.State.color = wayOut ? UiKit.Paper : UiKit.Selection;
                StoragePart.Show((RectTransform)lane.Raise.transform, i > 0 && rule != JunctionRule.Even);
                lane.RaiseLabel.text = Localization.Text("junction.raise");
                StoragePart.Show((RectTransform)lane.Cut.transform, line.Into != null);
                lane.CutLabel.text = Localization.Text("junction.cut");
            }
            Lay(Mathf.Min(leaving.Count, lanes.Length));
            int arrive = junction.ArrivingLines.Count;
            arrivals.text = Localization.Format("junction.arrivals", arrive, leaving.Count, BeamJunction.MaxLinks);
            ScreenKit.SetPips(links, arrive + leaving.Count);
            var content = junction.Logic.Loop;
            UiFaces.Layers(loop, content);
            // Written in tenths: the loop is small, and a trace in it shall not read as zero.
            const long tenth = HarvestInventory.CubicMetre / 10;
            long now = content.Amount / tenth, room = content.Capacity / HarvestInventory.CubicMetre;
            if (now == heldSeen && room == roomSeen && revision == Localization.Revision) return;
            heldSeen = now;
            roomSeen = room;
            revision = Localization.Revision;
            held.Set((now / 10.0).ToString("0.#"), Localization.Format("window.ofVolume", room), Localization.Text("mast.loop"));
        }
    }
}
