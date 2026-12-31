using PlanetHarvest.Buildings;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Face of the pump hub (#594 ff.): on its glass the hub in the middle with its extra rate in percent, and a spoke to
    /// every pump of the planet (the hub drives them all, <see cref="PumpHubRules"/>). The dashes of a spoke run outwards
    /// while its pump works, the lamp at the pump's socket tells its state. A hub that is switched off stands grey.
    /// </summary>
    public sealed class HubFace : DevicePart
    {
        public const string PartName = "Pumpenzentrale";
        /// <summary>More spokes than pumps may stand (four shore pumps, three floating pumps, two towers).</summary>
        public const int MaxSpokes = 12;
        private const float Width = 440, Height = 356, HubSize = 124, NodeSize = 62, RadiusX = 174, RadiusY = 134, LeastEffort = .03f;

        private sealed class Spoke
        {
            public int Id;
            public BuildingKind Kind;
            public FlowPipe Pipe;
            public RectTransform Node;
            public Image Picture, Lamp;
        }

        private readonly Spoke[] spokes = new Spoke[MaxSpokes];
        private Vector2 centre;
        private Vessel hub;
        private CasingReadout bonus;
        private Written bonusSeen;

        /// <summary>Number of pumps shown (tests).</summary>
        public int Spokes { get; private set; }

        protected override string ObjectName => PartName;
        public override Vector2 Size => new Vector2(Width, Height);
        public override bool Glazed => false;

        protected override void Build(float w, float h)
        {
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

        protected override void Fill()
        {
            var buildings = mining.Buildings;
            int percent = Mathf.RoundToInt((PumpHubRules.Factor(buildings.HubLevel) - 1) * 100);
            var self = buildings.Ledger.Find(target.Id);
            bool works = self != null && !self.Paused && percent > 0;
            hub.color = works ? CasingKit.Readout : UiKit.Steel;
            bonus.Colour = works ? CasingKit.Readout : CasingKit.Dim;
            if (bonusSeen.Changed(percent))
                bonus.Set(Localization.Format("unit.percent", percent > 0 ? "+" + percent : "0"), null, Localization.Text("fact.rate"));

            Collect(buildings.Ledger);
            for (int i = 0; i < Spokes; i++)
            {
                var spoke = spokes[i];
                var status = buildings.PumpStatusOf(spoke.Id);
                float effort = works ? buildings.PumpEffort(spoke.Id) : 0;
                spoke.Pipe.Run(effort > LeastEffort ? Mathf.Lerp(.6f, 2.2f, effort) : 0, CasingKit.Readout);
                CasingKit.SetLamp(spoke.Lamp, Tone(status), false);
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
                // Clockwise from the top.
                float angle = Mathf.PI * 2 * i / used;
                var direction = new Vector2(Mathf.Sin(angle), -Mathf.Cos(angle));
                var at = centre + new Vector2(direction.x * RadiusX, direction.y * RadiusY);
                spoke.Node.anchoredPosition = new Vector2(at.x - NodeSize * .5f, -(at.y - NodeSize * .5f));
                var way = (at - centre).normalized;
                spoke.Pipe.Place(centre + way * (HubSize * .5f - 4), at - way * (NodeSize * .5f - 4));
            }
        }

        private static Color32 Tone(PumpStatus status) => status switch
        {
            PumpStatus.Pumping => CasingKit.LampOk, PumpStatus.Full => CasingKit.LampWarn, PumpStatus.Paused => CasingKit.Track, _ => CasingKit.LampFault
        };
    }
}
