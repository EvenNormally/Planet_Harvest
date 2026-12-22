using PlanetHarvest.Buildings;
using PlanetHarvest.Mining;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Face of the three pumps: a section through the water they draw from. Below the basin with its real water line and
    /// the volume left in it; above the pump as a ring (its effort) around its rate, and its own tank. The suction pipe
    /// ends where the intake ends, on the same scale as the water line, so a pump that fell dry hangs above the water with
    /// the missing metres in the colour of a fault. Shore pump and suction tower stand on a jetty (the tower higher, with
    /// a wider pipe), the floating pump rides on the water and hangs on a hose. Everything it reads is known to guests.
    /// </summary>
    public sealed class PumpFace : DevicePart
    {
        public const string PartName = "Pumpenansicht";
        private const float RingX = 36, RingY = 6, RingSize = 132, PipeX = RingX + RingSize * .5f;
        private const float DeckY = 156, DeckHeight = 7, BasinX = 40, BasinWidth = 336, BasinBottom = 398, BasinWall = 3;
        private const float LowBank = 190, HighBank = 222, TankX = 284, TankWidth = 122;
        /// <summary>Less effort than this counts as standing.</summary>
        private const float LeastEffort = .03f;

        private RectTransform ground, jetty, leftLeg, rightLeg;
        private Vessel basin, tank;
        private WaveFill lake, tankWater;
        private SuctionLine suction;
        private FlowPipe pipe;
        private FlowDashes delivery;
        private Glide effortRing;
        private BigNumber rate;
        private GameObject remainingPlate;
        private TextMeshProUGUI remaining, content;
        private int shownId, shownRate = -1, shownLanguage = -1;
        private long shownRemaining = -1, shownStored = -1, shownCapacity = -1;

        /// <summary>Water line of the body, 0 = its deepest bed, 1 = untouched (tests).</summary>
        public float BodyLevel => lake.Target;
        /// <summary>Fill of the pump's own tank (tests).</summary>
        public float TankLevel => tankWater.Target;
        /// <summary>The intake is shown without water (tests).</summary>
        public bool Dry => suction.Dry;

        protected override string ObjectName => PartName;

        protected override void Build(float w, float h)
        {
            Color32 blue = IconKit.MaterialColor(MaterialId.Water);
            var earth = UiKit.Box(root, 0, LowBank, w, h - LowBank, UiKit.DeepTile);
            earth.name = "Boden";
            UiKit.Round(earth, 22);
            ground = earth.rectTransform;
            basin = UiFaces.Container(root, "Becken", BasinX, LowBank, BasinWidth, BasinBottom - LowBank, false, .08f);
            basin.color = UiKit.NavyLight;
            basin.Wall = BasinWall;
            lake = UiFaces.Water(basin, blue);

            jetty = Group("Steg", 0, 0, w, h);
            leftLeg = Beam(jetty, "Bein", 14, DeckY, 8, 60);
            rightLeg = Beam(jetty, "Bein", w - 22, DeckY, 8, 60);
            Beam(jetty, "Tankfuß", TankX + 6, 120, 6, DeckY - 120);
            Beam(jetty, "Tankfuß", TankX + TankWidth - 12, 120, 6, DeckY - 120);
            Beam(jetty, "Pumpenfuß", PipeX - 26, RingY + RingSize - 6, 52, DeckY - RingY - RingSize + 6);
            Beam(jetty, "Deck", 4, DeckY, w - 8, DeckHeight);

            pipe = new FlowPipe(root, "Saugrohr", 12);
            suction = root.gameObject.AddComponent<SuctionLine>();
            suction.Build(root, lake, pipe, PipeX, RingY + RingSize - 2);

            remainingPlate = UiKit.Box(root, BasinX + BasinWidth * .5f - 56, BasinBottom - 34, 144, 24, UiKit.Navy).gameObject;
            remainingPlate.name = "Restwasser";
            UiKit.Round(remainingPlate.GetComponent<Image>(), 11);
            remaining = Text((RectTransform)remainingPlate.transform, "Restmenge", 6, 1, 132, 22, 14, UiKit.Paper, TextRole.Caption, true,
                TextAlignmentOptions.Center);

            effortRing = UiGauges.Ring(root, "Leistung", RingX, RingY, RingSize, UiKit.Orange, 12);
            rate = UiFaces.Number(root, "Förderrate", RingX + 17, RingY + 35, RingSize - 34, 36, TextAlignmentOptions.Center);
            delivery = UiFaces.Arrow(root, "In den Tank", RingX + RingSize + 8, RingY + RingSize * .5f - 17, TankX - RingX - RingSize - 16, 34, UiKit.Steel);
            tank = UiFaces.Container(root, "Eigener Tank", TankX, RingY + 4, TankWidth, 104);
            tankWater = UiFaces.Water(tank, blue);
            content = Text(root, "Tankinhalt", TankX - 10, RingY + 110, TankWidth + 20, 20, 13, UiKit.Paper, TextRole.Caption, true,
                TextAlignmentOptions.Center);
        }

        private static RectTransform Beam(RectTransform parent, string name, float x, float y, float w, float h)
        {
            var beam = UiKit.Box(parent, x, y, w, h, UiKit.Steel);
            beam.name = name;
            return beam.rectTransform;
        }

        private RectTransform Group(string name, float x, float y, float w, float h)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(root, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
            rect.anchoredPosition = new Vector2(x, -y);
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
                tankWater.Snap(fill);
                effortRing.Snap(effort);
            }
            else
            {
                lake.Set(line);
                tankWater.Set(fill);
                effortRing.Set(effort);
            }

            if (basin.gameObject.activeSelf != spot.Found) basin.gameObject.SetActive(spot.Found);
            if (remainingPlate.activeSelf != spot.Found) remainingPlate.SetActive(spot.Found);
            float bank = Bank(hint.Kind), inset = BasinWall + 1;
            suction.Set(PumpRules.Floats(hint.Kind), bank + inset, BasinBottom - bank - inset * 2, floor,
                hint.Pump == PumpStatus.OutOfReach || hint.Pump == PumpStatus.NoWater || hint.Pump == PumpStatus.Empty, spot.Found);

            bool runs = effort > LeastEffort;
            Color32 blue = IconKit.MaterialColor(MaterialId.Water);
            float speed = runs ? Mathf.Lerp(.6f, 2.5f, effort) : 0;
            pipe.Run(speed, blue);
            delivery.Rate = speed;
            delivery.Shape.color = runs ? blue : UiKit.Steel;
            tank.color = hint.Capacity > 0 && hint.Stored >= hint.Capacity || hint.Pump == PumpStatus.Full ? UiKit.Selection : UiKit.Steel;
            rate.Colour = runs ? UiKit.Paper : UiKit.Steel;
            Write(hint);
        }

        private static float Bank(BuildingKind kind) => kind == BuildingKind.SuctionTower ? HighBank : LowBank;

        /// <summary>The picture of a kind: height above the water, jetty or raft, width of the pipe.</summary>
        private void Arrange(BuildingKind kind)
        {
            float bank = Bank(kind);
            bool floats = PumpRules.Floats(kind);
            ground.anchoredPosition = new Vector2(0, -bank);
            ground.sizeDelta = new Vector2(ground.sizeDelta.x, root.sizeDelta.y - bank);
            basin.rectTransform.anchoredPosition = new Vector2(BasinX, -bank);
            basin.rectTransform.sizeDelta = new Vector2(BasinWidth, BasinBottom - bank);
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
            bool language = shownLanguage != Localization.Revision;
            shownLanguage = Localization.Revision;
            int perMinute = Mathf.RoundToInt(hint.PumpRate);
            if (language || perMinute != shownRate)
            {
                shownRate = perMinute;
                rate.Set(perMinute.ToString(), null, Localization.Text("face.water.perMinute"));
            }
            long left = hint.BodyRemaining / unit, stored = hint.Stored / unit, capacity = hint.Capacity / unit;
            if (language || left != shownRemaining)
            {
                shownRemaining = left;
                remaining.text = Localization.Format("field.volume", left);
            }
            if (!language && stored == shownStored && capacity == shownCapacity) return;
            shownStored = stored;
            shownCapacity = capacity;
            content.text = Localization.Format("device.fill", stored, capacity);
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
            var wall = UiKit.Box(parent, 0, 0, 0, width, UiKit.NavyLight);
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
