using PlanetHarvest.Buildings;
using PlanetHarvest.Mining;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Face of the pump hub (#594 ff.): on its glass the hub in the middle with its extra rate in percent, and a spoke to
    /// every pump of the planet (the hub drives them all, <see cref="PumpHubRules"/>). The dashes of a spoke run outwards
    /// while its pump works, the lamp at the pump's socket tells its state. Each painted socket opens its pump.
    /// With no pumps, the hub itself opens the build plan.
    /// </summary>
    public sealed class HubFace : DevicePart
    {
        public const string PartName = "Pumpenzentrale";
        public const string PumpPrefix = "Pumpwerk:Pumpe:";
        /// <summary>More spokes than pumps may stand (four shore pumps, three floating pumps, two towers).</summary>
        public const int MaxSpokes = 12;
        private const float Width = 440, Height = 356, HubSize = 124, NodeSize = 62, RadiusX = 174, RadiusY = 134, LeastEffort = .03f;
        private const float PanelWidth = 588, PanelHeight = 444, CoreSize = 184, MeterWidth = 86;
        private const float Socket = 88, Key = 100, IconSize = 66, Mark = 23, Side = 220, Rise = 160, Pitch = 188;
        private const float BuildWidth = 218, BuildHeight = 230, CaptionY = 106, CaptionHeight = 28;

        private sealed class Spoke
        {
            public int Id;
            public BuildingKind Kind;
            public FlowPipe Pipe;
            public RectTransform Node;
            public Image Picture, Lamp, Sign;
        }

        private readonly Spoke[] spokes = new Spoke[MaxSpokes];
        private Vector2 centre;
        private Vessel hub;
        private Image body;
        private RectTransform build;
        private TextMeshProUGUI label;
        private CasingReadout bonus;
        private Written bonusSeen;

        /// <summary>Number of pumps shown (tests).</summary>
        public int Spokes { get; private set; }

        protected override string ObjectName => PartName;
        public override Vector2 Size => body ? new Vector2(PanelWidth, PanelHeight) : new Vector2(Width, Height);
        public override bool Glazed => false;
        public override bool Offers(SheetFix fix) => body && fix == SheetFix.Build;
        public override GameObject First => !body ? null : Spokes > 0 ? spokes[0].Node.gameObject : build.gameObject;

        protected override void Build(float w, float h)
        {
            var core = DeviceArtLibrary.Get("Pumpwerk/BoostCore");
            var port = DeviceArtLibrary.Get("Pumpwerk/PumpPort");
            var pipe = DeviceArtLibrary.Get("Zusammenfuehrer/FeedTube");
            if (core && port && pipe)
            {
                BuildHub(core, port, pipe);
                return;
            }
            var glass = CasingKit.Pane(root, "Glas", 0, 0, w, h).rectTransform;
            centre = new Vector2(w * .5f, h * .5f);
            // The pipes end under the hub and under the pumps' sockets.
            for (int i = 0; i < MaxSpokes; i++) spokes[i] = new Spoke { Pipe = new FlowPipe(glass, "Speiche", 12) };
            foreach (var spoke in spokes)
            {
                spoke.Picture = CasingGauges.Node(glass, "Pumpe", 0, 0, NodeSize, null);
                spoke.Node = (RectTransform)spoke.Picture.transform.parent;
                spoke.Lamp = CasingKit.Lamp(spoke.Node, "Lampe", NodeSize - 17, 1, 16);
                spoke.Node.gameObject.SetActive(false);
                spoke.Pipe.Object.SetActive(false);
            }
            hub = UiFaces.Container(glass, "Nabe", centre.x - HubSize * .5f, centre.y - HubSize * .5f, HubSize, HubSize, true);
            hub.Wall = 8;
            hub.Full = 1;
            bonus = CasingGauges.Readout(glass, "Mehrleistung", centre.x - 48, centre.y - 30, 96, 28, TextAlignmentOptions.Center);
        }

        private void BuildHub(Sprite core, Sprite port, Sprite tube)
        {
            var glass = CasingKit.Pane(root, "Glas", 0, 0, PanelWidth, PanelHeight, false).rectTransform;
            centre = new Vector2(PanelWidth * .5f, PanelHeight * .5f);
            for (int i = 0; i < MaxSpokes; i++) spokes[i] = new Spoke { Pipe = new FlowPipe(glass, "Speiche", 14, tube) };
            for (int i = 0; i < MaxSpokes; i++) BuildPort(glass, port, spokes[i], i);
            const float half = CoreSize * .5f;
            body = CasingKit.Picture(glass, "Druckverteiler", core, centre.x - half, centre.y - half, CoreSize, CoreSize, Color.white);
            bonus = CasingGauges.Readout(glass, "Mehrleistung", centre.x - MeterWidth * .5f, centre.y - 24,
                MeterWidth, 24, TextAlignmentOptions.Center);
            var hit = CasingKit.Box(body.rectTransform, (CoreSize - BuildWidth) * .5f, -4, BuildWidth, BuildHeight, Color.clear);
            hit.name = BuildingScreen.FixButton;
            build = hit.rectTransform;
            CasingControls.DiagramKey(body, () => window.ActivateFix(), hit: hit);
            label = CasingKit.Text(glass, "Bauplan", centre.x - BuildWidth * .5f, centre.y + CaptionY, BuildWidth,
                CaptionHeight, 17, CasingKit.Readout, TextRole.Value, true, TextAlignmentOptions.Center);
        }

        private void BuildPort(RectTransform glass, Sprite port, Spoke spoke, int index)
        {
            const float rim = (Key - Socket) * .5f, inset = (Key - IconSize) * .5f;
            var hit = CasingKit.Box(glass, 0, 0, Key, Key, Color.clear);
            hit.name = PumpPrefix + index;
            var node = spoke.Node = hit.rectTransform;
            var focus = CasingKit.Picture(node, "Fokus", UiKit.Ring, 0, 0, Key, Key, CasingKit.Readout);
            var ring = CasingKit.Picture(node, "Pumpe", port, rim, rim, Socket, Socket, Color.white);
            spoke.Picture = CasingKit.Picture(node, "Bild", null, inset, inset, IconSize, IconSize, Color.white);
            spoke.Lamp = CasingKit.Lamp(node, "Lampe", Key - Mark, 0, Mark);
            var disc = CasingKit.Picture(node, "Status", CasingArt.Socket, Key - Mark, Key - Mark, Mark, Mark, Color.white);
            spoke.Sign = CasingKit.Picture(disc.rectTransform, "Zeichen", null, 3, 3, Mark - 6, Mark - 6, Color.white);
            CasingControls.DiagramKey(ring, () =>
            {
                if (spoke.Id > 0) mining.OpenDevice(DeviceTarget.Building(spoke.Id));
            }, focus, hit: hit);
            node.gameObject.SetActive(false);
            spoke.Pipe.Object.SetActive(false);
        }

        protected override void Fill()
        {
            var buildings = mining.Buildings;
            int percent = Mathf.RoundToInt((PumpHubRules.Factor(buildings.HubLevel) - 1) * 100);
            var self = buildings.Ledger.Find(target.Id);
            bool works = self != null && !self.Paused && percent > 0;
            if (body)
            {
                body.color = works ? Color.white : (Color)CasingKit.Dim;
                bool empty = window.State.Fix == SheetFix.Build;
                StoragePart.Show(build, empty);
                StoragePart.Show(label.rectTransform, empty);
                if (empty) label.text = Localization.Text("fix.Build");
            }
            else hub.color = works ? CasingKit.Readout : UiKit.Steel;
            bonus.Colour = works ? CasingKit.Readout : CasingKit.Dim;
            if (bonusSeen.Changed(percent))
                bonus.Set(Localization.Format("unit.percent", percent > 0 ? "+" + percent : "0"), null, Localization.Text("fact.rate"));

            Collect(buildings.Ledger);
            for (int i = 0; i < Spokes; i++)
            {
                var spoke = spokes[i];
                var status = buildings.PumpStatusOf(spoke.Id);
                float effort = works && (!body || status == PumpStatus.Pumping) ? buildings.PumpEffort(spoke.Id) : 0;
                spoke.Pipe.Run(effort > LeastEffort ? Mathf.Lerp(.6f, 2.2f, effort) : 0, CasingKit.Readout);
                CasingKit.SetLamp(spoke.Lamp, Tone(status), false);
                if (spoke.Sign)
                {
                    spoke.Sign.sprite = IconKit.Get(Symbol(status), Color.white);
                    spoke.Sign.color = status == PumpStatus.Paused ? CasingKit.Dim : Tone(status);
                }
            }
        }

        /// <summary>Lays the spokes out again when a pump came, went or was rebuilt.</summary>
        private void Collect(BuildingLedger ledger)
        {
            int used = 0;
            bool changed = false;
            for (int i = 0; i < ledger.Count && used < MaxSpokes; i++)
            {
                var building = ledger[i];
                if (!PumpRules.IsPump(building.Kind)) continue;
                var spoke = spokes[used++];
                if (spoke.Id == building.Id && spoke.Kind == building.Kind) continue;
                spoke.Id = building.Id;
                spoke.Kind = building.Kind;
                spoke.Picture.sprite = GameIcons.Build(building.Entry.Id);
                spoke.Picture.enabled = spoke.Picture.sprite;
                changed = true;
            }
            if (!changed && used == Spokes) return;
            Spokes = used;
            for (int i = 0; i < MaxSpokes; i++)
            {
                var spoke = spokes[i];
                bool there = i < used;
                spoke.Node.gameObject.SetActive(there);
                spoke.Pipe.Object.SetActive(there);
                if (!there)
                {
                    spoke.Id = 0;
                    continue;
                }
                if (body)
                {
                    Vector2 to = PortPosition(i, used);
                    spoke.Node.anchoredPosition = new Vector2(to.x - Key * .5f, -(to.y - Key * .5f));
                    var vector = (to - centre).normalized;
                    spoke.Pipe.Place(centre + vector * (CoreSize * .36f), to - vector * (Socket * .5f - 6));
                    continue;
                }
                // Clockwise from the top.
                float angle = Mathf.PI * 2 * i / used;
                var direction = new Vector2(Mathf.Sin(angle), -Mathf.Cos(angle));
                var at = centre + new Vector2(direction.x * RadiusX, direction.y * RadiusY);
                spoke.Node.anchoredPosition = new Vector2(at.x - NodeSize * .5f, -(at.y - NodeSize * .5f));
                var way = (at - centre).normalized;
                spoke.Pipe.Place(centre + way * (HubSize * .5f - 4), at - way * (NodeSize * .5f - 4));
            }
        }

        // Keep the sockets in rows around the core for the window's normal d-pad navigation.
        private Vector2 PortPosition(int index, int count)
        {
            int sides = count == 2 || count >= 7 ? 2 : 0;
            int top = (count - sides + 1) / 2;
            if (index >= top && index < top + sides)
                return centre + new Vector2(index == top ? -Side : Side, 0);
            bool above = index < top;
            int column = above ? index : index - top - sides;
            int columns = above ? top : count - top - sides;
            float step = columns <= 1 ? 0 : Mathf.Min(Pitch, Side * 2 / (columns - 1));
            return centre + new Vector2((column - (columns - 1) * .5f) * step, above ? -Rise : Rise);
        }

        private static Icon Symbol(PumpStatus status) => status switch
        {
            PumpStatus.Pumping => Icon.StateTick, PumpStatus.Full => Icon.StateHourglass, PumpStatus.Paused => Icon.StateRing,
            PumpStatus.Reserved => Icon.StateTriangle, _ => Icon.StateCross
        };

        private static Color32 Tone(PumpStatus status) => status switch
        {
            PumpStatus.Pumping => CasingKit.LampOk, PumpStatus.Full => CasingKit.LampWarn, PumpStatus.Paused => CasingKit.Track, _ => CasingKit.LampFault
        };
    }
}
