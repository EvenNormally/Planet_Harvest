using PlanetHarvest.Buildings;
using PlanetHarvest.Mining;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Face of the three pumps (#594 ff.): on one glass a section through the water they draw from. Below the basin with its
    /// real water line, a ruler beside it and the volume left in it; above the pump as a pointer instrument (needle = its
    /// effort, number = its rate) and its own tank. The suction pipe ends where the intake ends, on the same scale as the
    /// water line, so a pump that fell dry hangs above the water with the missing metres in the colour of a fault. Shore
    /// pump and suction tower stand on a jetty (the tower higher, with a wider pipe), the floating pump rides on the water
    /// and hangs on a hose. Everything it reads is known to guests.
    /// </summary>
    public sealed class PumpFace : DevicePart
    {
        public const string PartName = "Pumpenansicht";
        private const float Width = 432, Height = 372;
        private const float DialX = 18, DialY = 10, DialWidth = 156, DialHeight = 132, PipeX = DialX + DialWidth * .5f, PipeTop = DialY + DialHeight + 1;
        private const float DeckY = 148, DeckHeight = 7, BasinX = 34, BasinWidth = 334, BasinBottom = 358, BasinWall = 3, RulerX = 378, Edge = 8;
        private const float LowBank = 182, HighBank = 210, TankX = 298, TankWidth = 112, TankY = 16, TankHeight = 88;
        /// <summary>Less effort than this counts as standing.</summary>
        private const float LeastEffort = .03f;

        private RectTransform ground, jetty, leftLeg, rightLeg;
        private Vessel basin, tank;
        private WaveFill lake, tankWater;
        private SuctionLine suction;
        private FlowPipe pipe;
        private FlowDashes delivery;
        private CasingDial dial;
        private CasingGlide ruler;
        private CasingStat remaining;
        private TextMeshProUGUI content;
        private Written rateSeen, remainingSeen, contentSeen;
        private int shownId;

        /// <summary>Water line of the body, 0 = its deepest bed, 1 = untouched (tests).</summary>
        public float BodyLevel => lake.Target;
        /// <summary>Fill of the pump's own tank (tests).</summary>
        public float TankLevel => tankWater.Target;
        /// <summary>The intake is shown without water (tests).</summary>
        public bool Dry => suction.Dry;

        protected override string ObjectName => PartName;
        public override Vector2 Size => new Vector2(Width, Height);
        public override bool Glazed => false;

        protected override void Build(float w, float h)
        {
            Color32 blue = IconKit.MaterialColor(MaterialId.Water);
            var glass = CasingKit.Pane(root, "Glas", 0, 0, w, h).rectTransform;
            var earth = CasingKit.Box(glass, Edge, LowBank, w - Edge * 2, h - Edge - LowBank, CasingKit.GlassTile);
            earth.name = "Boden";
            UiKit.Round(earth, 22);
            ground = earth.rectTransform;
            basin = UiFaces.Container(glass, "Becken", BasinX, LowBank, BasinWidth, BasinBottom - LowBank, false, .08f);
            basin.color = UiKit.NavyLight;
            basin.Wall = BasinWall;
            lake = UiFaces.Water(basin, blue);
            ruler = CasingGauges.Scale(glass, "Pegel", RulerX, LowBank, 26, BasinBottom - LowBank);

            jetty = Group(glass, "Steg", w, h);
            leftLeg = Beam(jetty, "Bein", 16, DeckY, 8, 60);
            rightLeg = Beam(jetty, "Bein", w - 24, DeckY, 8, 60);
            Beam(jetty, "Tankfuß", TankX + 6, 128, 6, DeckY - 128);
            Beam(jetty, "Tankfuß", TankX + TankWidth - 12, 128, 6, DeckY - 128);
            Beam(jetty, "Pumpenfuß", PipeX - 26, PipeTop, 52, DeckY - PipeTop);
            Beam(jetty, "Deck", 10, DeckY, w - 20, DeckHeight);

            pipe = new FlowPipe(glass, "Saugrohr", 12);
            suction = root.gameObject.AddComponent<SuctionLine>();
            suction.Build(glass, lake, pipe, PipeX, PipeTop);

            remaining = CasingGauges.Stat(glass, "Restwasser", 166, BasinBottom - 60, 168, 48, IconKit.Get(Icon.StateDrop, blue));

            dial = CasingGauges.Dial(glass, "Förderrate", DialX, DialY, DialWidth, DialHeight, 9, 240, 26);
            delivery = UiFaces.Arrow(glass, "In den Tank", DialX + DialWidth + 12, TankY + TankHeight * .5f - 17, TankX - DialX - DialWidth - 24, 34, UiKit.Steel);
            tank = UiFaces.Container(glass, "Eigener Tank", TankX, TankY, TankWidth, TankHeight);
            tankWater = UiFaces.Water(tank, blue);
            content = CasingKit.Text(glass, "Tankinhalt", TankX - 14, TankY + TankHeight + 4, TankWidth + 28, 20, 13, CasingKit.Cream, TextRole.Caption, true,
                TextAlignmentOptions.Center);
        }

        private static RectTransform Beam(RectTransform parent, string name, float x, float y, float w, float h)
        {
            var beam = CasingKit.Box(parent, x, y, w, h, UiKit.Steel);
            beam.name = name;
            return beam.rectTransform;
        }

        private static RectTransform Group(RectTransform parent, string name, float w, float h)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(w, h);
            return rect;
        }

        protected override void Fill()
        {
            var hint = mining.Buildings.Hint(target.Id);
            if (!hint.IsPump) return;
            bool fresh = shownId != target.Id;
            if (fresh)
            {
                shownId = target.Id;
                Arrange(hint.Kind);
            }

            var spot = mining.Buildings.IntakeOf(target.Id);
            Scale(spot, hint.BodyRemaining, out float line, out float floor);
            float effort = mining.Buildings.PumpEffort(target.Id);
            float fill = hint.Capacity > 0 ? (float)((double)hint.Stored / hint.Capacity) : 0;
            if (fresh)
            {
                lake.Snap(line);
                ruler.Snap(line);
                tankWater.Snap(fill);
                dial.Glide.Snap(effort);
            }
            else
            {
                lake.Set(line);
                ruler.Set(line);
                tankWater.Set(fill);
                dial.Glide.Set(effort);
            }

            StoragePart.Show(basin.rectTransform, spot.Found);
            StoragePart.Show(ruler.Shape.rectTransform, spot.Found);
            StoragePart.Show(remaining.Tile.rectTransform, spot.Found);
            float bank = Bank(hint.Kind), inset = BasinWall + 1;
            suction.Set(PumpRules.Floats(hint.Kind), bank + inset, BasinBottom - bank - inset * 2, floor,
                hint.Pump == PumpStatus.OutOfReach || hint.Pump == PumpStatus.NoWater || hint.Pump == PumpStatus.Empty, spot.Found);

            bool runs = effort > LeastEffort;
            Color32 blue = IconKit.MaterialColor(MaterialId.Water);
            float speed = runs ? Mathf.Lerp(.6f, 2.5f, effort) : 0;
            pipe.Run(speed, blue);
            delivery.Rate = speed;
            delivery.Shape.color = runs ? blue : UiKit.Steel;
            tank.color = hint.Capacity > 0 && hint.Stored >= hint.Capacity || hint.Pump == PumpStatus.Full ? CasingKit.LampWarn : UiKit.Steel;
            dial.Readout.Colour = runs ? CasingKit.Readout : CasingKit.Dim;
            Write(hint);
        }

        private static float Bank(BuildingKind kind) => kind == BuildingKind.SuctionTower ? HighBank : LowBank;

        /// <summary>The picture of a kind: height above the water, jetty or raft, width of the pipe.</summary>
        private void Arrange(BuildingKind kind)
        {
            float bank = Bank(kind);
            bool floats = PumpRules.Floats(kind);
            ground.anchoredPosition = new Vector2(Edge, -bank);
            ground.sizeDelta = new Vector2(ground.sizeDelta.x, root.sizeDelta.y - Edge - bank);
            basin.rectTransform.anchoredPosition = new Vector2(BasinX, -bank);
            basin.rectTransform.sizeDelta = new Vector2(BasinWidth, BasinBottom - bank);
            // The ruler draws 3 px inside its rectangle: its ends stand on the bed and at the untouched water line.
            const float inset = BasinWall + 1 - 3;
            var scale = ruler.Shape.rectTransform;
            scale.anchoredPosition = new Vector2(RulerX, -(bank + inset));
            scale.sizeDelta = new Vector2(scale.sizeDelta.x, BasinBottom - bank - inset * 2);
            if (jetty.gameObject.activeSelf == floats) jetty.gameObject.SetActive(!floats);
            leftLeg.sizeDelta = rightLeg.sizeDelta = new Vector2(8, bank - DeckY + 4);
            pipe.Width = kind == BuildingKind.SuctionTower ? 18 : 12;
        }

        /// <summary>
        /// Water line and end of the intake as shares of the body's full depth. Without the landscape's levels the shares
        /// of the volume stand in for them.
        /// </summary>
        private void Scale(in WaterIntakeSpot spot, long left, out float line, out float floor)
        {
            line = 0;
            floor = 1; // No body: the pipe ends on the dry ground.
            if (!spot.Found) return;
            var levels = mining.Landscape ? mining.Landscape.Water : null;
            float bed = 0, depth = 0;
            if (levels != null && spot.Body < levels.Count)
            {
                bed = levels.Bed(spot.Body);
                depth = levels.Top(spot.Body) - bed;
            }
            if (depth > 0)
            {
                line = (levels.Level(spot.Body) - bed) / depth;
                floor = float.IsNegativeInfinity(spot.FloorLevel) ? 0 : (spot.FloorLevel - bed) / depth;
            }
            else
            {
                line = mining.Water != null ? (float)mining.Water.Fill(spot.Body) : 0;
                floor = spot.FloorFill;
            }
            // A rest stays visible, and only an empty body looks empty.
            line = left > 0 ? Mathf.Clamp(line, .02f, 1) : 0;
            floor = Mathf.Clamp(floor, .05f, 1);
        }

        private void Write(in BuildingHint hint)
        {
            const long unit = HarvestInventory.CubicMetre;
            int perMinute = Mathf.RoundToInt(hint.PumpRate);
            if (rateSeen.Changed(perMinute)) dial.Readout.Set(Localization.Format("rules.number", perMinute), null, Localization.Text("face.water.perMinute"));
            long left = hint.BodyRemaining / unit, stored = hint.Stored / unit, capacity = hint.Capacity / unit;
            if (remainingSeen.Changed(left))
            {
                remaining.SetCaption(Localization.Text("device.waterLeft"));
                remaining.Set(Localization.Format("field.volume", left));
            }
            if (contentSeen.Changed(stored, capacity)) content.text = Localization.Format("device.fill", stored, capacity);
        }
    }

    /// <summary>
    /// Suction side of a pump in the picture: pipe, intake, the raft of a floating pump and the missing metres below an
    /// intake without water. It follows the gliding water line and moves nothing while that stands still.
    /// </summary>
    internal sealed class SuctionLine : MonoBehaviour
    {
        private const float FootWidth = 30, FootHeight = 9, RaftWidth = 76, RaftHeight = 26, SymbolSize = 22;
        private WaveFill water;
        private FlowPipe pipe;
        private RectTransform foot, raft, gap, symbol;
        private Image footImage;
        private float x, start, top, depth, floor, placed = -1;
        private bool floats, body;

        public bool Dry { get; private set; }

        /// <param name="lake">Water whose shown level the line follows.</param>
        /// <param name="at">Horizontal middle of the pipe.</param>
        /// <param name="from">Height at which the pipe leaves the pump.</param>
        public void Build(RectTransform parent, WaveFill lake, FlowPipe suctionPipe, float at, float from)
        {
            water = lake;
            pipe = suctionPipe;
            x = at;
            start = from;
            footImage = UiKit.Box(parent, 0, 0, FootWidth, FootHeight, UiKit.Steel);
            footImage.name = "Saugkorb";
            foot = footImage.rectTransform;
            var missing = UiKit.Box(parent, 0, 0, 4, 0, UiKit.Pink);
            missing.name = "Fehlende Tiefe";
            gap = missing.rectTransform;
            raft = UiKit.Box(parent, 0, 0, RaftWidth, RaftHeight, Color.clear).rectTransform;
            raft.name = "Floß";
            UiKit.Box(raft, RaftWidth * .5f - 4, RaftHeight - 2, 8, 14, UiKit.Steel).name = "Stutzen";
            UiKit.Round(UiKit.Box(raft, RaftWidth * .5f - 17, 0, 34, 16, UiKit.Steel), 7);
            UiKit.Round(UiKit.Box(raft, 0, 12, RaftWidth, 14, UiKit.Orange), 9);
            symbol = UiKit.Picture(parent, "Kein Wasser", IconKit.Get(Icon.StateCross, UiKit.Pink), 0, 0, SymbolSize, SymbolSize).rectTransform;
        }

        /// <summary>
        /// The water area (upper edge and height), the lowest line the pump draws from as a share of it, whether the
        /// intake is without water, and whether there is a body at all.
        /// </summary>
        public void Set(bool onRaft, float upperEdge, float height, float lowest, bool dry, bool hasBody)
        {
            if (floats == onRaft && top == upperEdge && depth == height && floor == lowest && Dry == dry && body == hasBody && placed >= 0) return;
            floats = onRaft;
            top = upperEdge;
            depth = height;
            floor = lowest;
            Dry = dry;
            body = hasBody;
            Place();
        }

        private void LateUpdate()
        {
            if (placed >= 0 && Mathf.Abs(water.Shown - placed) > .0005f) Place();
        }

        private void Place()
        {
            placed = water.Shown;
            float line = body ? placed : 0, surface = top + (1 - line) * depth;
            // A raft lies on the water until it touches the ground; a fixed pipe ends where its reach ends.
            float end = top + (1 - (floats ? Mathf.Max(line, floor) : floor)) * depth;
            float bottom = Mathf.Min(floats ? end + 16 : end, top + depth - FootHeight);
            pipe.Place(new Vector2(x, floats ? end - RaftHeight + 8 : bottom + 2), new Vector2(x, start));
            foot.anchoredPosition = new Vector2(x - FootWidth * .5f, -bottom);
            footImage.color = Dry ? UiKit.Pink : UiKit.Steel;
            Switch(raft, floats);
            raft.anchoredPosition = new Vector2(x - RaftWidth * .5f, -(end - RaftHeight + 6));
            float from = bottom + FootHeight + 2;
            bool misses = Dry && body && surface - from > 3;
            Switch(gap, misses);
            if (misses)
            {
                gap.anchoredPosition = new Vector2(x - 2, -from);
                gap.sizeDelta = new Vector2(4, surface - from);
            }
            Switch(symbol, Dry);
            symbol.anchoredPosition = floats ? new Vector2(x + 10, -(end - RaftHeight - SymbolSize + 4)) : new Vector2(x + 12, -(end - SymbolSize - 4));
        }

        private static void Switch(RectTransform part, bool on)
        {
            if (part.gameObject.activeSelf != on) part.gameObject.SetActive(on);
        }
    }

    /// <summary>
    /// Straight pipe between two places of a face (layout pixels from the top left) with dashes that run from the first
    /// to the second. Like every graphic of the faces it changes only when a value changes.
    /// </summary>
    internal sealed class FlowPipe
    {
        private const float DashStep = 16;
        private readonly RectTransform body;
        private readonly FlowDashes dashes;
        private Vector2 from, to;

        public FlowPipe(RectTransform parent, string name, float width)
        {
            var wall = CasingKit.Box(parent, 0, 0, 0, width, CasingKit.Track);
            wall.name = name;
            body = wall.rectTransform;
            body.pivot = new Vector2(0, .5f);
            dashes = UiGauges.Flow(body, name + ":Striche", 0, 0, 0, width, UiKit.Steel);
            var rect = dashes.Shape.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            Width = width;
        }

        public GameObject Object => body.gameObject;

        public float Width
        {
            set
            {
                body.sizeDelta = new Vector2(body.sizeDelta.x, value);
                dashes.Shape.Thickness = value * .45f;
            }
        }

        public void Place(Vector2 start, Vector2 end)
        {
            if (from == start && to == end) return;
            from = start;
            to = end;
            // Layout counts downwards, the canvas upwards.
            var way = new Vector2(end.x - start.x, start.y - end.y);
            float length = way.magnitude;
            body.anchoredPosition = new Vector2(start.x, -start.y);
            body.sizeDelta = new Vector2(length, body.sizeDelta.y);
            body.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(way.y, way.x) * Mathf.Rad2Deg);
            dashes.Shape.Count = Mathf.RoundToInt(length / DashStep);
        }

        /// <summary>Dash steps per second (0 = standing, steel) and the colour while it runs.</summary>
        public void Run(float rate, Color32 colour)
        {
            dashes.Rate = rate;
            dashes.Shape.color = rate > 0 ? colour : UiKit.Steel;
        }
    }
}
