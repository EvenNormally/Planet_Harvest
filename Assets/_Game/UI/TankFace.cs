using PlanetHarvest.Mining;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Face of the ball tank (#594 ff.): on its glass the tank in section with moving water up to its level, beside it a
    /// ruler whose quarter marks stand where a ball holds that share, and an arrow on each side whose dashes run while water
    /// arrives or leaves; below them the amount as a digital value, the fill in percent and the room that is left. A full
    /// tank turns its wall and cap ochre. The arrows read the chains' rates of the logistics statistic, which guests get
    /// from the host, and the change of the content (storing and taking by hand).
    /// </summary>
    public sealed class TankFace : DevicePart
    {
        public const string PartName = "Tankansicht";
        private const float Width = 408, Height = 312, Ball = 190, Left = 66, Top = 24, Wall = 6, ArrowWidth = 44, RulerX = 318, NumberY = 236;
        /// <summary>Slower chains count as standing (m³ per minute), and how long a change of the content keeps an arrow running.</summary>
        private const float LeastRate = .5f, HoldSeconds = 1;
        private const int Quarters = 4;

        private Vessel vessel;
        private WaveFill water;
        private Image cap;
        private FlowDashes inflow, outflow;
        private CasingReadout amount;
        private CasingGlide ruler;
        private readonly TextMeshProUGUI[] quarters = new TextMeshProUGUI[Quarters + 1];
        private CasingStat filled, free;
        private RectTransform glass;
        private Written amountSeen, filledSeen, freeSeen, quartersSeen;
        private int shownId;
        private long stored;
        private float arriving, leaving, arrivedUntil, leftUntil, filledAt;

        /// <summary>Height the water stands at or glides to, 0..1 (tests).</summary>
        public float Level => water.Target;
        /// <summary>The dashes of the arrows run (tests).</summary>
        public bool Arrives => inflow.Rate > 0;
        public bool Leaves => outflow.Rate > 0;

        protected override string ObjectName => PartName;
        public override Vector2 Size => new Vector2(Width, Height);
        public override bool Glazed => false;

        protected override void Build(float w, float h)
        {
            glass = CasingKit.Pane(root, "Glas", 0, 0, w, h).rectTransform;
            const float centre = Left + Ball * .5f, middle = Top + Ball * .5f;
            // Stand and filler cap lie behind the ball.
            Plate("Fuß", centre - 68, middle + 66, 9, 40);
            Plate("Fuß", centre + 59, middle + 66, 9, 40);
            Plate("Sockel", centre - 86, middle + 104, 172, 5);
            cap = Plate("Stutzen", centre - 22, Top - 9, 44, 14);
            UiKit.Round(cap, 8);

            vessel = UiFaces.Container(glass, "Kugeltank", Left, Top, Ball, Ball, true);
            vessel.Wall = Wall;
            water = UiFaces.Water(vessel, IconKit.MaterialColor(MaterialId.Water));
            inflow = UiFaces.Arrow(glass, "Zufluss", Left - ArrowWidth - 6, middle - 17, ArrowWidth, 34, UiKit.Steel, 0, 3);
            outflow = UiFaces.Arrow(glass, "Abfluss", Left + Ball + 6, middle - 17, ArrowWidth, 34, UiKit.Steel, 0, 3);

            // The ruler spans exactly the height of the water; in a ball the quarters of the volume do not stand at even heights.
            const float low = Top + Ball - Wall - 1, span = Ball - (Wall + 1) * 2;
            ruler = CasingGauges.Scale(glass, "Pegel", RulerX, low - span - 3, 24, span + 6, 2);
            for (int i = 0; i <= Quarters; i++)
            {
                float y = low - UiFaces.BallLevel(i / (float)Quarters) * span;
                if (i > 0 && i < Quarters) CasingKit.Box(glass, RulerX + 8, y - 1, 11, 2, CasingKit.GlassLine).name = "Viertel";
                quarters[i] = CasingKit.Text(glass, "Anteil", RulerX + 30, y - 8, 48, 16, 12, CasingKit.Dim, TextRole.Caption);
            }

            amount = CasingGauges.Readout(glass, "Menge", 20, NumberY, 176, 38);
            filled = CasingGauges.Stat(glass, "Füllung", 204, NumberY, 92, 58, null);
            free = CasingGauges.Stat(glass, "Frei", 302, NumberY, 92, 58, null);
        }

        private Image Plate(string name, float x, float y, float w, float h)
        {
            var plate = CasingKit.Box(glass, x, y, w, h, UiKit.Steel);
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
                ruler.Snap(level);
            }
            else
            {
                // What changed while the window was closed is no flow.
                bool watched = now - filledAt < HoldSeconds;
                if (watched && held > stored) arrivedUntil = now + HoldSeconds;
                else if (watched && held < stored) leftUntil = now + HoldSeconds;
                water.Set(level);
                ruler.Set(level);
            }
            stored = held;
            filledAt = now;

            Color32 wall = capacity > 0 && held >= capacity ? CasingKit.LampWarn : UiKit.Steel;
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
            if (amountSeen.Changed(tenths, capacity))
                amount.Set((tenths / 10.0).ToString(fine ? "0.#" : "N0"), Localization.Text("face.water.volume"),
                    Localization.Format("face.water.capacity", capacity / unit));
            // "0 %" and "100 %" only for a tank that is really empty or full.
            int percent = held <= 0 || capacity <= 0 ? 0 : held >= capacity ? 100 : Mathf.Clamp(Mathf.RoundToInt((float)(held * 100.0 / capacity)), 1, 99);
            if (filledSeen.Changed(percent))
            {
                filled.SetCaption(Localization.Text("device.gauge.fill"));
                filled.Set(Localization.Format("unit.percent", percent));
            }
            long room = System.Math.Max(0, capacity - held) / unit;
            if (freeSeen.Changed(room))
            {
                free.SetCaption(Localization.Text("store.free"));
                free.Set(Localization.Format("field.volume", room));
            }
            if (!quartersSeen.Changed(Quarters)) return;
            for (int i = 0; i <= Quarters; i++) quarters[i].text = Localization.Format("unit.percent", i * 100 / Quarters);
        }
    }
}
