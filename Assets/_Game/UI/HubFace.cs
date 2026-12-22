using PlanetHarvest.Buildings;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Face of the pump hub: the hub in the middle with its extra rate in percent, and a spoke to every pump of the planet
    /// (the hub drives them all, <see cref="PumpHubRules"/>). The dashes of a spoke run outwards while its pump works, the
    /// lamp on the pump's picture tells its state. A hub that is switched off stands grey.
    /// </summary>
    public sealed class HubFace : DevicePart
    {
        public const string PartName = "Pumpenzentrale";
        /// <summary>More spokes than pumps may stand (four shore pumps, three floating pumps, two towers).</summary>
        public const int MaxSpokes = 12;
        private const float HubSize = 132, NodeSize = 58, RadiusX = 172, RadiusY = 166, LeastEffort = .03f;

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
        private BigNumber bonus;
        private int shownPercent = -1, shownLanguage = -1;

        /// <summary>Number of pumps shown (tests).</summary>
        public int Spokes { get; private set; }

        protected override string ObjectName => PartName;

        protected override void Build(float w, float h)
        {
            centre = new Vector2(w * .5f, h * .5f);
            // The pipes end under the hub and under the pumps' plates.
            for (int i = 0; i < MaxSpokes; i++) spokes[i] = new Spoke { Pipe = new FlowPipe(root, "Speiche", 12) };
            foreach (var spoke in spokes)
            {
                spoke.Node = ScreenKit.Panel(root, "Pumpe", 0, 0, NodeSize, NodeSize, 16).rectTransform;
                spoke.Picture = UiKit.Picture(spoke.Node, "Bild", null, 5, 5, NodeSize - 10, NodeSize - 10);
                spoke.Lamp = UiGauges.Lamp(spoke.Node, "Lampe", NodeSize - 16, 2, 14);
                spoke.Node.gameObject.SetActive(false);
                spoke.Pipe.Object.SetActive(false);
            }
            hub = UiFaces.Container(root, "Nabe", centre.x - HubSize * .5f, centre.y - HubSize * .5f, HubSize, HubSize, true);
            hub.Wall = 9;
            hub.Full = 1;
            bonus = UiFaces.Number(root, "Mehrleistung", centre.x - 52, centre.y - 34, 104, 34, TextAlignmentOptions.Center);
        }

        protected override void Fill()
        {
            var buildings = mining.Buildings;
            int percent = Mathf.RoundToInt((PumpHubRules.Factor(buildings.HubLevel) - 1) * 100);
            var self = buildings.Ledger.Find(target.Id);
            bool works = self != null && !self.Paused && percent > 0;
            hub.color = works ? UiKit.Cyan : UiKit.Steel;
            bonus.Colour = works ? UiKit.Paper : UiKit.Steel;
            if (percent != shownPercent || shownLanguage != Localization.Revision)
            {
                shownPercent = percent;
                shownLanguage = Localization.Revision;
                bonus.Set(Localization.Format("unit.percent", percent > 0 ? "+" + percent : "0"), null, Localization.Text("fact.rate"));
            }

            Collect(buildings.Ledger);
            for (int i = 0; i < Spokes; i++)
            {
                var spoke = spokes[i];
                var status = buildings.PumpStatusOf(spoke.Id);
                float effort = works ? buildings.PumpEffort(spoke.Id) : 0;
                spoke.Pipe.Run(effort > LeastEffort ? Mathf.Lerp(.6f, 2.2f, effort) : 0, UiKit.Cyan);
                UiGauges.SetLamp(spoke.Lamp, Tone(status), false);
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
            PumpStatus.Pumping => UiKit.Mint, PumpStatus.Full => UiKit.Selection, PumpStatus.Paused => UiKit.Steel, _ => UiKit.Pink
        };
    }
}
