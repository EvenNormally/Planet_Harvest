using PlanetHarvest.Mining;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Face of the ball tank: the tank in section with moving water up to its level, the amount as one big number, and an
    /// arrow on each side whose dashes run while water arrives or leaves. A full tank turns its wall and cap ochre. The
    /// arrows read the chains' rates of the logistics statistic, which guests get from the host, and the change of the
    /// content (storing and taking by hand).
    /// </summary>
    public sealed class TankFace : DevicePart
    {
        public const string PartName = "Tankansicht";
        private const float Size = 264, Top = 12, Wall = 6, NumberY = 298;
        /// <summary>Slower chains count as standing (m³ per minute), and how long a change of the content keeps an arrow running.</summary>
        private const float LeastRate = .5f, HoldSeconds = 1;

        private Vessel vessel;
        private WaveFill water;
        private Image cap;
        private FlowDashes inflow, outflow;
        private BigNumber amount;
        private int shownId, shownLanguage = -1;
        private long shownAmount = -1, shownCapacity = -1, stored;
        private float arriving, leaving, arrivedUntil, leftUntil, filledAt;

        /// <summary>Height the water stands at or glides to, 0..1 (tests).</summary>
        public float Level => water.Target;
        /// <summary>The dashes of the arrows run (tests).</summary>
        public bool Arrives => inflow.Rate > 0;
        public bool Leaves => outflow.Rate > 0;

        protected override string ObjectName => PartName;

        protected override void Build(float w, float h)
        {
            float centre = w * .5f, middle = Top + Size * .5f, left = centre - Size * .5f;
            // Stand and filler cap lie behind the ball.
            Plate("Fuß", centre - 91, middle + 96, 10, 50);
            Plate("Fuß", centre + 81, middle + 96, 10, 50);
            Plate("Sockel", centre - 112, middle + 144, 224, 5);
            cap = Plate("Stutzen", centre - 27, Top - 9, 54, 14);
            UiKit.Round(cap, 8);

            vessel = UiFaces.Container(root, "Kugeltank", left, Top, Size, Size, true);
            vessel.Wall = Wall;
            water = UiFaces.Water(vessel, IconKit.MaterialColor(MaterialId.Water));
            // Quarter marks of the volume on the right wall: in a ball they do not stand at even heights.
            float radius = Size * .5f - Wall - 1;
            for (int i = 1; i < 4; i++)
            {
                float up = (UiFaces.BallLevel(i * .25f) * 2 - 1) * radius, edge = Mathf.Sqrt(radius * radius - up * up);
                UiKit.Box(root, centre + edge - 18, middle - up - 1, 16, 2, UiKit.Paper).name = "Viertel";
            }

            inflow = UiFaces.Arrow(root, "Zufluss", 0, middle - 19, left - 6, 38, UiKit.Steel, 0, 3);
            outflow = UiFaces.Arrow(root, "Abfluss", left + Size + 6, middle - 19, left - 6, 38, UiKit.Steel, 0, 3);
            amount = UiFaces.Number(root, "Menge", 40, NumberY, w - 80, 46, TMPro.TextAlignmentOptions.Center);
        }

        private Image Plate(string name, float x, float y, float w, float h)
        {
            var plate = UiKit.Box(root, x, y, w, h, UiKit.Steel);
            plate.name = name;
            return plate;
        }

        protected override void Fill()
        {
            var content = Content;
            if (content == null) return;
            long held = content.Amount, capacity = content.Capacity;
            float level = UiFaces.BallLevel(capacity > 0 ? (float)((double)held / capacity) : 0), now = Time.unscaledTime;
            if (shownId != target.Id)
            {
                shownId = target.Id;
                arrivedUntil = leftUntil = 0;
                water.Snap(level);
            }
            else
            {
                // What changed while the window was closed is no flow.
                bool watched = now - filledAt < HoldSeconds;
                if (watched && held > stored) arrivedUntil = now + HoldSeconds;
                else if (watched && held < stored) leftUntil = now + HoldSeconds;
                water.Set(level);
            }
            stored = held;
            filledAt = now;

            Color wall = capacity > 0 && held >= capacity ? UiKit.Selection : UiKit.Steel;
            vessel.color = wall;
            cap.color = wall;

            Measure(held <= 0);
            Run(inflow, arriving, now < arrivedUntil);
            Run(outflow, leaving, now < leftUntil);
            Write(held, capacity);
        }

        /// <summary>Busiest chain that ends at the tank and busiest one that draws from it, as shares of what they can carry.</summary>
        private void Measure(bool empty)
        {
            arriving = leaving = 0;
            if (!mining.Beams) return;
            var lines = mining.Beams.Lines;
            var stats = mining.LogisticsStatus;
            for (int l = 0; l < lines.Count; l++)
            {
                int index = stats.IndexOf(lines[l].Id);
                if (index < 0) continue;
                float rate = stats.Facts(index).Rate, most = stats.Facts(index).Capacity;
                if (rate < LeastRate) continue;
                float share = most > 0 ? Mathf.Clamp01(rate / most) : 1;
                if (lines[l].EndpointId == target.Id) arriving = Mathf.Max(arriving, share);
                var feeders = lines[l].FeederList;
                // An empty tank gives nothing to a chain that has other sources too.
                if (empty && feeders.Count > 1) continue;
                for (int f = 0; f < feeders.Count; f++)
                    if (feeders[f].IsBuilding && feeders[f].id == target.Id) leaving = Mathf.Max(leaving, share);
            }
        }

        private static void Run(FlowDashes arrow, float share, bool changed)
        {
            bool runs = share > 0 || changed;
            arrow.Rate = runs ? Mathf.Lerp(.7f, 2.5f, share) : 0;
            arrow.Shape.color = runs ? IconKit.MaterialColor(MaterialId.Water) : UiKit.Steel;
        }

        private void Write(long held, long capacity)
        {
            const long unit = HarvestInventory.CubicMetre;
            // Below ten cubic metres a decimal shows that something arrives.
            bool fine = held < 10 * unit;
            long tenths = fine ? held * 10 / unit : held / unit * 10;
            if (tenths == shownAmount && capacity == shownCapacity && shownLanguage == Localization.Revision) return;
            shownAmount = tenths;
            shownCapacity = capacity;
            shownLanguage = Localization.Revision;
            amount.Set((tenths / 10.0).ToString(fine ? "0.#" : "N0"), Localization.Text("face.water.volume"),
                Localization.Format("face.water.capacity", capacity / unit));
        }
    }
}
