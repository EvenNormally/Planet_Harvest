using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Rule of a junction mast (part of the building window, ENTSCHEIDUNGEN.md #292, #594 ff.). On its glass the holding loop
    /// with the material in it and the used connections, and a pipe to every chain that leaves the mast, in its order, each
    /// with lamp, target, rate and a bar for its share of what leaves. A numbered port raises its way out in the order.
    /// The coupling unlinks it. Below, the rule and what it does. Every change goes through
    /// <see cref="EarthMining.SetJunction(BeamLine, int, int)"/> (a guest asks the host).
    /// </summary>
    public sealed class JunctionPart : DevicePart
    {
        public const string PartName = "Weichenregel";
        public const string RulePrefix = "Weiche:", RaisePrefix = "WeicheHoch:", CutPrefix = "WeicheLoesen:";
        private const int Rules = 3;
        private const float Width = 600, GlassWidth = 408, GlassHeight = 188, RuleY = 196, ExplainY = 246, ExplainHeight = 36;
        private const float RaiseX = GlassWidth + CasingKit.Gap, RaiseWidth = 104, CutX = RaiseX + RaiseWidth + 6, CutWidth = Width - CutX, KeyHeight = 38;
        // On the glass: the loop, the bus of the pipes, a station with two lines and a bar per way out.
        private const float VesselX = 10, VesselY = 10, VesselWidth = 96, VesselHeight = 84, LoopY = VesselY + VesselHeight * .5f;
        private const float BusX = 130, LaneY = 32, LaneStep = 51, StationX = 152, StationSize = 34, NameX = 214, NameWidth = GlassWidth - NameX - 8;

        private const float Extra = 64, FirstY = 34, Pitch = 72, CentreY = FirstY + Pitch, Spine = 178;
        private const float HeadX = 10, HeadY = 46, HeadWidth = 148, HeadHeight = 142, PortX = 227, PortSize = 46;
        private const float KeyWidth = 82, CapTop = 25, CapHeight = 66, TextX = 294, TextWidth = 201, CouplingX = 506;
        private readonly Sprite head = DeviceArtLibrary.Get("Knoten/LoopHead"), coupling = DeviceArtLibrary.Get("Knoten/Coupling");
        private readonly Sprite port = DeviceArtLibrary.Get("Sortierer/Outlet"), tube = DeviceArtLibrary.Get("Zusammenfuehrer/FeedTube");
        private float Extension => head && coupling && port && tube ? Extra : 0;

        private sealed class Lane
        {
            public RectTransform Box, Keys;
            public Image Lamp;
            public TextMeshProUGUI Name, State;
            public string NameSeen;
            public CasingFlow Pipe, Flow;
            public CasingGlide Share;
            public CasingKey Raise, Cut;
            public Button Promote;
            public RectTransform Release;
            public TextMeshProUGUI PromoteText, ReleaseText;
        }

        private readonly Lane[] lanes = new Lane[BeamJunction.MaxOutlets];
        private CasingSwitch rules;
        private TextMeshProUGUI explain, arrivals;
        private CasingShape links;
        private Vessel loop;
        private CasingReadout held;
        private Written heldSeen, linksSeen;

        protected override string ObjectName => PartName;
        public override Vector2 Size => new Vector2(Width, ExplainY + ExplainHeight + Extension);
        public override bool Glazed => false;
        public override GameObject First => rules.Buttons[0].gameObject;

        private JunctionMast Junction => mining.Beams ? mining.Beams.JunctionOf(target.Line, target.Node) : null;

        protected override void Build(float w, float h)
        {
            float extra = Extension;
            if (extra > 0) BuildDiagram();
            else BuildOriginal();
            links.color = CasingKit.Readout;
            links.Track = CasingKit.Track;
            rules = CasingControls.Switch(root, "Weichenart", 0, RuleY + extra, w, CasingKit.Row, Rules, Order);
            for (int i = 0; i < Rules; i++) rules.Buttons[i].name = RulePrefix + (JunctionRule)i;
            explain = CasingKit.Text(root, "Erklärung", 4, ExplainY + extra, w - 8, ExplainHeight, 14, CasingKit.Cream, TextRole.Body);
        }

        private void BuildDiagram()
        {
            var glass = CasingKit.Pane(root, "Glas", 0, 0, Width, GlassHeight + Extra, glare: false).rectTransform;
            // Each visible branch owns the metal behind its dashes, including the vertical reach to the spine.
            for (int i = 0; i < lanes.Length; i++)
            {
                var lane = lanes[i] = new Lane();
                float y = FirstY + i * Pitch;
                lane.Keys = CasingKit.Box(glass, 0, 0, 0, 0, Color.clear).rectTransform;
                lane.Keys.name = "Leitung";
                FlowFace.Tube(lane.Keys, tube, (Spine + PortX) * .5f, y, PortX - Spine + 9);
                if (i == 0) FlowFace.Tube(lane.Keys, tube, (HeadX + HeadWidth + Spine) * .5f, CentreY, Spine - HeadX - HeadWidth + 14);
                if (i != 1) FlowFace.Tube(lane.Keys, tube, Spine, (y + CentreY) * .5f, Pitch + 6, true);
            }
            for (int i = 0; i < lanes.Length; i++)
            {
                float y = FirstY + i * Pitch;
                lanes[i].Flow = FlowFace.Route(glass, "Fluss", CasingKit.Readout, true, 4,
                    new Vector2(HeadX + HeadWidth - 5, CentreY), new Vector2(Spine, CentreY),
                    new Vector2(Spine, y), new Vector2(PortX, y));
            }
            CasingKit.Picture(glass, "Mastkopf", head, HeadX, HeadY, HeadWidth, HeadHeight, Color.white);
            loop = UiFaces.Container(glass, "Warteschleife", HeadX + 36, HeadY + 19, 76, 76, round: true);
            loop.Wall = 0;
            held = CasingGauges.Readout(glass, "Schleifeninhalt", HeadX, 185, HeadWidth, 19, TextAlignmentOptions.Center);
            links = CasingGauges.Pips(glass, "Anschlüsse", 14, 232, 140, 8, BeamJunction.MaxLinks);
            arrivals = CasingKit.Text(glass, "Zuläufe", 172, 226, Width - 184, 20, 13, CasingKit.Dim, TextRole.Caption);
            for (int i = 0; i < lanes.Length; i++) BuildPort(glass, lanes[i], i);
        }

        private void BuildPort(RectTransform glass, Lane lane, int index)
        {
            float y = FirstY + index * Pitch;
            var box = lane.Box = CasingKit.Box(glass, 0, 0, 0, 0, Color.clear).rectTransform;
            box.name = "Abgang";
            var raise = CasingKit.Box(box, PortX - KeyWidth * .5f, y - CapTop, KeyWidth, CapHeight, Color.clear);
            raise.name = RaisePrefix + index;
            var socket = CasingKit.Picture(raise.rectTransform, "Ausgang", port, (KeyWidth - PortSize) * .5f, CapTop - PortSize * .5f, PortSize, PortSize, Color.white);
            var number = CasingKit.Text(socket.rectTransform, "Nummer", 0, 3, PortSize, PortSize, 18, CasingKit.Cream, TextRole.Value, true, TextAlignmentOptions.Center);
            number.text = (index + 1).ToString();

            // The number stays visible when the outlet is already first or the rule gives no priority.
            var ring = CasingKit.Picture(raise.rectTransform, "Fokus", UiKit.Ring, 23, 10, 36, 36, CasingKit.Readout);
            lane.PromoteText = Caption(raise.rectTransform);
            lane.Promote = CasingControls.DiagramKey(socket, () => Order(EarthMining.RaiseOutlet + index), ring, hit: raise);
            lane.Lamp = CasingKit.Lamp(box, "Lampe", 270, y - 8, 16);
            lane.Name = CasingKit.Text(box, "Name", TextX, y - 22, TextWidth, 20, 15, CasingKit.Cream, TextRole.Caption, true);
            lane.State = CasingKit.Text(box, "Zustand", TextX, y - 2, TextWidth, 18, 13, CasingKit.Dim, TextRole.Caption);
            lane.Share = CasingGauges.Bar(box, "Anteil", TextX, y + 20, TextWidth, 6, 1, CasingKit.Readout);

            var cut = CasingKit.Box(box, CouplingX, y - CapTop, KeyWidth, CapHeight, Color.clear);
            cut.name = CutPrefix + index;
            lane.Release = cut.rectTransform;
            var plug = CasingKit.Picture(lane.Release, "Kupplung", coupling, 10, 12, 62, 26, Color.white);
            lane.ReleaseText = Caption(lane.Release);
            CasingControls.DiagramKey(plug, () => Order(EarthMining.CutOutlet + index), hit: cut);
        }

        private static TextMeshProUGUI Caption(RectTransform parent) =>
            CasingKit.Text(parent, "Aktion", 0, 48, KeyWidth, 17, 13, CasingKit.Readout, TextRole.Value, true, TextAlignmentOptions.Center);

        private void BuildOriginal()
        {
            var glass = CasingKit.Pane(root, "Glas", 0, 0, GlassWidth, GlassHeight).rectTransform;
            for (int i = 0; i < lanes.Length; i++) lanes[i] = new Lane { Pipe = Pipe(glass, "Rohr", CasingKit.Track, false, 10, i) };
            // All dashes lie over all pipes.
            for (int i = 0; i < lanes.Length; i++) lanes[i].Flow = Pipe(glass, "Fluss", CasingKit.Readout, true, 4, i);

            loop = UiFaces.Container(glass, "Warteschleife", VesselX, VesselY, VesselWidth, VesselHeight);
            held = CasingGauges.Readout(glass, "Schleifeninhalt", VesselX, VesselY + VesselHeight + 4, 110, 20);
            links = CasingGauges.Pips(glass, "Anschlüsse", VesselX, 148, VesselWidth, 8, BeamJunction.MaxLinks);
            arrivals = CasingKit.Text(glass, "Zuläufe", VesselX + 2, 163, GlassWidth - 24, 18, 12, CasingKit.Dim, TextRole.Caption);
            for (int i = 0; i < lanes.Length; i++) BuildLane(glass, lanes[i], i);
        }

        private static CasingFlow Pipe(RectTransform glass, string name, Color32 colour, bool dashed, float thickness, int lane)
        {
            float y = LaneY + lane * LaneStep;
            return FlowFace.Route(glass, name, colour, dashed, thickness, new Vector2(VesselX + VesselWidth - 3, LoopY), new Vector2(BusX, LoopY), new Vector2(BusX, y),
                new Vector2(StationX + 5, y));
        }

        private void BuildLane(RectTransform glass, Lane lane, int index)
        {
            float y = LaneY + index * LaneStep;
            // No size of its own: it only switches the parts of one way out on and off.
            lane.Box = CasingKit.Box(glass, 0, 0, 0, 0, Color.clear).rectTransform;
            lane.Box.name = "Abgang";
            FlowFace.Station(lane.Box, "Ausgang", StationX, y - StationSize * .5f, StationSize, (index + 1).ToString(), CasingKit.Cream);
            lane.Lamp = CasingKit.Lamp(lane.Box, "Lampe", 192, y - 7, 14);
            lane.Name = CasingKit.Text(lane.Box, "Name", NameX, y - 22, NameWidth, 19, 14, CasingKit.Cream, TextRole.Caption, true);
            lane.State = CasingKit.Text(lane.Box, "Zustand", NameX, y - 3, NameWidth, 16, 12, CasingKit.Dim, TextRole.Caption);
            lane.Share = CasingGauges.Bar(lane.Box, "Anteil", NameX, y + 15, NameWidth, 5, 1, CasingKit.Readout);

            // Beside its way out, but on the paint.
            lane.Keys = CasingKit.Box(root, 0, y - KeyHeight * .5f, Width, KeyHeight, Color.clear).rectTransform;
            lane.Keys.name = "Tasten";
            lane.Raise = CasingControls.Key(lane.Keys, RaisePrefix + index, RaiseX, 0, RaiseWidth, KeyHeight, () => Order(EarthMining.RaiseOutlet + index), size: 14);
            lane.Cut = CasingControls.Key(lane.Keys, CutPrefix + index, CutX, 0, CutWidth, KeyHeight, () => Order(EarthMining.CutOutlet + index), size: 14);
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
            for (int i = 0; i < Rules; i++) rules.SetText(i, Localization.Text("junction.rule." + i));
            rules.Set((int)rule);
            FlowFace.Write(explain, Localization.Text("junction.explain." + (int)rule));
            var leaving = junction.LeavingLines;
            bool replica = mining.Beams.Replica;
            float total = 0;
            for (int i = 0; i < leaving.Count; i++) total += leaving[i].Chain.CubicMetresPerMinute;
            for (int i = 0; i < lanes.Length; i++)
            {
                var lane = lanes[i];
                bool used = i < leaving.Count;
                StoragePart.Show(lane.Box, used);
                StoragePart.Show(lane.Keys, used);
                if (lane.Pipe) StoragePart.Show((RectTransform)lane.Pipe.transform, used);
                if (used) FillLane(lane, i, leaving.Count, leaving[i], rule, replica, total);
                else StoragePart.Show((RectTransform)lane.Flow.transform, false);
            }
            int arrive = junction.ArrivingLines.Count;
            if (linksSeen.Changed(arrive, leaving.Count))
                arrivals.text = Localization.Format("junction.arrivals",
                    Localization.Format(arrive == 1 ? "junction.inlet" : "junction.inlets", arrive),
                    Localization.Format(leaving.Count == 1 ? "junction.outlet" : "junction.outlets", leaving.Count), BeamJunction.MaxLinks);
            CasingGauges.SetPips(links, arrive + leaving.Count, BeamJunction.MaxLinks);
            var content = junction.Logic.Loop;
            UiFaces.Layers(loop, content);
            // Written in tenths: the loop is small, and a trace in it shall not read as zero.
            const long tenth = HarvestInventory.CubicMetre / 10;
            long now = content.Amount / tenth, room = content.Capacity / HarvestInventory.CubicMetre;
            if (heldSeen.Changed(now, room))
                held.Set((now / 10.0).ToString("0.#"), Localization.Format("window.ofVolume", room), Localization.Text("mast.loop"));
        }

        private void FillLane(Lane lane, int index, int count, BeamLine line, JunctionRule rule, bool replica, float total)
        {
            bool overflow = rule == JunctionRule.Overflow && index == count - 1 && index > 0, wayOut = line.MastCount > 0 && line.HasTarget;
            float rate = line.Chain.CubicMetresPerMinute, share = !replica && total > 0 ? rate / total : 0;
            bool moving = wayOut && (replica ? line.Chain.LumpCount > 0 : rate > 0);
            string name = line.MastCount == 0 ? Localization.Text("junction.openBranch") : LinkHud.TargetName(mining, line);
            if (overflow) name = Localization.Format("rules.overflowTo", name);
            // The station carries its number: the order needs no second one.
            if (lane.NameSeen != name)
            {
                lane.NameSeen = name;
                StoragePart.WriteName(lane.Name, name);
            }
            FlowFace.Signal(lane.Lamp, true, !wayOut, moving);
            FlowFace.Run(lane.Pipe, lane.Flow, wayOut, moving);
            // The dashes grow with the share, so the main way out is seen without reading.
            lane.Flow.Shape.Thickness = replica || total <= 0 ? 3 : Mathf.Lerp(2, 6, share);
            lane.Share.Set(share);
            FlowFace.Write(lane.State, !wayOut ? Localization.Text("junction.noWay")
                : replica ? Localization.Format("rules.tierHost", BeamTiers.Numeral(line.Tier(0)))
                : Localization.Format("rules.rateShare", Mathf.RoundToInt(rate), Mathf.RoundToInt(share * 100)));
            lane.State.color = wayOut ? CasingKit.Dim : CasingKit.LampWarn;
            bool canRaise = index > 0 && rule != JunctionRule.Even;
            if (lane.Promote)
            {
                lane.Promote.interactable = canRaise;
                StoragePart.Show(lane.PromoteText.rectTransform, canRaise);
                FlowFace.Write(lane.PromoteText, Localization.Text("junction.raise"));
                StoragePart.Show(lane.Release, line.Into != null);
                FlowFace.Write(lane.ReleaseText, Localization.Text("junction.cut"));
                return;
            }
            lane.Raise.Show(canRaise);
            lane.Raise.SetText(Localization.Text("junction.raise"));
            lane.Cut.Show(line.Into != null);
            lane.Cut.SetText(Localization.Text("junction.cut"));
        }
    }
}
