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
    /// tank turns the rim of its window ochre. The painted valves store and take water. The arrows read the chains' rates of the logistics statistic, which guests get
    /// from the host, and the change of the content (storing and taking by hand).
    /// </summary>
    public sealed class TankFace : DevicePart
    {
        public const string PartName = "Tankansicht";
        private const float Width = 408, Height = 312, Ball = 190, Left = 66, Top = 24, Wall = 6, ArrowWidth = 44, RulerX = 318, NumberY = 236;
        // The middle of the flanges is also the centre of the round inspection window.
        private const float PaneWidth = 588, PaneHeight = 356, Housing = 252, Centre = 252, HousingY = 12, Axis = 140;
        private const float Diameter = 146, Rim = 2, GaugeX = 500, FiguresY = 274, TileWidth = 158;
        private const float ValveOffset = 188, ValveSize = 78, FocusSize = 86, SignSize = 25, TubeLength = 42;
        private const float HitWidth = 112, HitHeight = 166, ValveY = 28, LabelY = 114, KeyHeight = 20;
        /// <summary>Slower chains count as standing (m³ per minute), and how long a change of the content keeps an arrow running.</summary>
        private const float LeastRate = .5f, HoldSeconds = 1;
        private const int Quarters = 4;

        private Vessel vessel;
        private WaveFill water;
        private Image cap;
        private FlowDashes inflow, outflow;
        private CasingFlow supply, drain;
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
        public bool Arrives => supply ? supply.Rate > 0 : inflow.Rate > 0;
        public bool Leaves => drain ? drain.Rate > 0 : outflow.Rate > 0;

        protected override string ObjectName => PartName;
        public override Vector2 Size => HasMain ? new Vector2(PaneWidth, PaneHeight) : new Vector2(Width, Height);
        public override bool Glazed => false;

        protected override void Build(float w, float h)
        {
            var shell = DeviceArtLibrary.Get("Kugeltank/WaterSphere");
            var wheel = DeviceArtLibrary.Get("Kugeltank/WaterWheel");
            var pipe = DeviceArtLibrary.Get("Zusammenfuehrer/FeedTube");
            if (shell && wheel && pipe)
            {
                BuildTank(shell, wheel, pipe);
                return;
            }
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
            BuildRuler(RulerX, low, span);

            amount = CasingGauges.Readout(glass, "Menge", 20, NumberY, 176, 38);
            filled = CasingGauges.Stat(glass, "Füllung", 204, NumberY, 92, 58, null);
            free = CasingGauges.Stat(glass, "Frei", 302, NumberY, 92, 58, null);
        }

        private void BuildTank(Sprite shell, Sprite wheel, Sprite pipe)
        {
            glass = CasingKit.Pane(root, "Glas", 0, 0, PaneWidth, PaneHeight, false).rectTransform;
            supply = Channel(pipe, Centre - Housing * .5f - 12, "Zufluss");
            drain = Channel(pipe, Centre + Housing * .5f + 12, "Abfluss");
            CasingKit.Picture(glass, "Tankgehäuse", shell, Centre - Housing * .5f, HousingY, Housing, Housing, Color.white);
            vessel = UiFaces.Container(glass, "Kugeltank", Centre - Diameter * .5f, Axis - Diameter * .5f, Diameter, Diameter, true);
            vessel.Wall = Rim;
            water = UiFaces.Water(vessel, IconKit.MaterialColor(MaterialId.Water));
            const float span = Diameter - 2 * (Rim + 1);
            BuildRuler(GaugeX, Axis + span * .5f, span);
            Valve(wheel, Centre - ValveOffset, true);
            Valve(wheel, Centre + ValveOffset, false);
            amount = CasingGauges.Readout(glass, "Menge", 20, FiguresY, 212, 40);
            filled = CasingGauges.Stat(glass, "Füllung", 244, FiguresY, TileWidth, 62, null);
            free = CasingGauges.Stat(glass, "Frei", 412, FiguresY, TileWidth, 62, null);
        }

        private void BuildRuler(float x, float low, float span)
        {
            ruler = CasingGauges.Scale(glass, "Pegel", x, low - span - 3, 24, span + 6, 2);
            for (int i = 0; i <= Quarters; i++)
            {
                float y = low - UiFaces.BallLevel(i / (float)Quarters) * span;
                if (i > 0 && i < Quarters) CasingKit.Box(glass, x + 8, y - 1, 11, 2, CasingKit.GlassLine).name = "Viertel";
                quarters[i] = CasingKit.Text(glass, "Anteil", x + 30, y - 8, 48, 16, 12, CasingKit.Dim, TextRole.Caption);
            }
        }

        private CasingFlow Channel(Sprite pipe, float x, string name)
        {
            FlowFace.Tube(glass, pipe, x, Axis, TubeLength);
            const float half = TubeLength * .5f - 4;
            return FlowFace.Route(glass, name, CasingKit.Readout, true, 4, new Vector2(x - half, Axis), new Vector2(x + half, Axis));
        }

        private void Valve(Sprite wheel, float x, bool inlet)
        {
            const float middle = HitWidth * .5f, y = ValveY + ValveSize * .5f;
            var hit = CasingKit.Box(glass, x - middle, Axis - y, HitWidth, HitHeight, Color.clear);
            var area = hit.rectTransform;
            var handle = CasingKit.Picture(area, "Handrad", wheel, middle - ValveSize * .5f, ValveY, ValveSize, ValveSize, Color.white);
            var frame = CasingKit.Picture(area, "Fokus", UiKit.Ring, middle - FocusSize * .5f, y - FocusSize * .5f, FocusSize, FocusSize, CasingKit.Readout);
            CasingKit.Picture(area, "Richtung", IconKit.Get(inlet ? Icon.ActLoad : Icon.ActUnload),
                middle - SignSize * .5f, y - SignSize * .5f, SignSize, SignSize, CasingKit.Cream);
            var text = CasingKit.Text(area, "Aktion", 0, LabelY, HitWidth, HitHeight - LabelY, 15, CasingKit.Cream,
                TextRole.Value, true, TextAlignmentOptions.Top);
            var key = UiGauges.KeyCap(area, "Taste", middle - KeyHeight * .5f, 0, KeyHeight);
            if (inlet) MainOnGlass(hit, handle, text, key, frame);
            else SecondOnGlass(hit, handle, text, key, frame);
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
            Measure(held <= 0);
            if (HasMain)
            {
                amount.Colour = capacity > 0 && held >= capacity ? CasingKit.LampWarn : CasingKit.Readout;
                Run(supply, arriving, now < arrivedUntil);
                Run(drain, leaving, now < leftUntil);
            }
            else
            {
                cap.color = wall;
                Run(inflow, arriving, now < arrivedUntil);
                Run(outflow, leaving, now < leftUntil);
            }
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

        private static void Run(CasingFlow flow, float share, bool changed)
        {
            bool runs = share > 0 || changed;
            flow.Rate = runs ? Mathf.Lerp(.7f, 2.5f, share) : 0;
            StoragePart.Show((RectTransform)flow.transform, runs);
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
