using PlanetHarvest.Buildings;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// A drone's place on the line drawn by either station. The ledger keeps older flights first. Reserve one width
    /// per neighbour travelling the same way, so that a drone on the pad cannot cover the one just leaving it.
    /// </summary>
    internal readonly struct FlightSlot
    {
        private readonly int before, neighbours;
        public bool Shared => neighbours > 0;

        public FlightSlot(System.Collections.Generic.IReadOnlyList<Courier> flights, int index)
        {
            var current = flights[index];
            bool home = current.Phase == CourierPhase.Back;
            before = neighbours = 0;
            for (int i = 0; i < flights.Count; i++)
            {
                var other = flights[i];
                if (i == index || other.Sender != current.Sender || (other.Phase == CourierPhase.Back) != home) continue;
                neighbours++;
                if (home ? i < index : i > index) before++;
            }
        }

        public float Left(float progress, float span, float width)
        {
            const float gap = 4;
            float step = width + gap;
            return before * step + progress * (span - width - neighbours * step);
        }
    }

    /// <summary>
    /// Face of a drone sender (part of the building window, ENTSCHEIDUNGEN.md #240, #594). On the glass the route as a
    /// flow: the sender, the way with its drones under way, the receiver with its fill, and below it the load of the next
    /// drone against what it waits for. The two stops choose sender and receiver; the load tray opens the page for
    /// materials. The remaining row sets when a drone starts and from how much. Every change goes through
    /// <see cref="EarthMining.ConfigureCourier(int, int[])"/> (a guest asks the host). On/off is the window's own switch.
    /// </summary>
    public sealed class CourierScreen : DevicePart
    {
        public const string PartName = "Drohnenrouten", BuildButton = "Kurier:EmpfängerBauen";
        public const int MaxSenders = CourierRules.SenderLimit, MaxReceivers = CourierRules.ReceiverLimit;
        public const int MaterialButtons = HarvestInventory.MaterialSlots - 1;
        private const int MostDrones = 3, MaxLoads = 6;
        private const float Width = 568, GlassHeight = 226, Half = (Width - CasingKit.Gap) * .5f;
        /// <summary>Middle of the sender's picture from the left edge (the receiver mirrors it), and the width of the names below.</summary>
        private const float NodeX = 100, NodeSize = 64, NameWidth = 176, PathY = 60, NameY = 97;
        private const float LineX = NodeX + NodeSize * .5f + 6, LineLength = Width - LineX * 2;
        /// <summary>Caption of a setting row until its first text is known: the row then has a place for one.</summary>
        private const string Unnamed = " ";

        // The material cassette and the two stops leave one row of settings on the paint.
        private const float RouteHeight = 282, Margin = 10, StopWidth = 180, StopHeight = 168;
        private const float StopCentre = StopWidth * .5f, StopCaptionY = 116, StopValueY = 142, StopValueHeight = 24;
        private const float FlightY = 104, FlightX = 149, FlightLength = Width - FlightX * 2, ClockY = 14;
        private const float PodWidth = 76, PodHeight = 96, StoreWidth = 83, StoreHeight = 106, StoreTop = 6;
        private const float StoreLeft = StopCentre - StoreWidth * .5f, WindowLeft = 15, WindowTop = 35, WindowWidth = 53, WindowHeight = 50;
        private const float TrayWidth = 348, TrayHeight = 84, TrayY = RouteHeight - Margin - TrayHeight;
        private const float GaugeLeft = 34, GaugeWidth = TrayWidth - GaugeLeft * 2, GaugeY = 45, GaugeHeight = 16;
        private const float FigureX = Margin + TrayWidth + CasingKit.Gap, FigureWidth = Width - Margin - FigureX;
        private const float MarkSize = 14, QuestionSize = 78;
        private Sprite tray;
        private Button buildOnGlass;
        private Image senderArrow, openTarget, senderHit;
        private TextMeshProUGUI buildLabel;
        private Vessel stock;

        private Image fromPicture, toPicture;
        private TextMeshProUGUI fromName, toName, distance, clock, loadName;
        private CasingDropdown senderRow, receiverRow, materialRow, startRow;
        private CasingStepper threshold;
        private CasingKey build;
        private CasingFlow flow;
        private CasingGlide receiverFill, loadBar;
        private CasingReadout load;
        private readonly CourierDrone[] drones = new CourierDrone[MostDrones];
        private readonly Image[] loads = new Image[MaxLoads];

        // What the rows and lists show; read from the ledger with every filling.
        private readonly int[] senderIds = new int[MaxSenders], receiverIds = new int[MaxReceivers], receiverMetres = new int[MaxReceivers];
        private readonly float[] receiverFills = new float[MaxReceivers];
        private readonly MaterialId[] materialIds = new MaterialId[MaterialButtons], pickIds = new MaterialId[MaterialButtons];
        private int senders, receivers, materials, senderAt = -1, goal, startAt = -1, limit;

        // What the texts were written for: they are written again only when it changes.
        private int revisionSeen = -1, shownId, numberSeen, goalSeen, metresSeen, clockSeen, maskSeen, materialsSeen, startSeen, limitSeen, levelSeen;
        private long readySeen, neededSeen;

        protected override string ObjectName => PartName;
        public override Vector2 Size => new Vector2(Width, tray ? RouteHeight + CasingKit.Gap + CasingKit.Row
            : GlassHeight + 2 * (CasingKit.Gap + CasingKit.Row));
        public override bool Glazed => false;
        public override GameObject First => receivers > 0 ? receiverRow.gameObject : tray ? buildOnGlass.gameObject : build.Object;
        public override bool Offers(SheetFix fix) => tray && fix == SheetFix.Part;

        protected override void Build(float w, float h)
        {
            var pod = DeviceArtLibrary.Get("Empfaenger/SenderPod");
            var store = DeviceArtLibrary.Get("Empfaenger/LandingStore");
            var drone = DeviceArtLibrary.Get("Empfaenger/ParcelCopter");
            var crate = DeviceArtLibrary.Get("Empfaenger/FreightBox");
            if (pod && store && drone && crate) tray = DeviceArtLibrary.Get("Sender/LoadTray");
            const float right = Half + CasingKit.Gap;
            var glass = CasingKit.Pane(root, "Strecke", 0, 0, w, tray ? RouteHeight : GlassHeight).rectTransform;
            if (tray)
            {
                BuildStops(glass, pod, store);
                BuildTrack(glass, FlightX, FlightY, FlightLength, drone, crate);
                BuildTray(glass);
            }
            else
            {
                BuildFlow(glass, w);
                BuildLoad(glass, w);
                const float first = GlassHeight + CasingKit.Gap;
                receiverRow = CasingControls.Dropdown(root, "CourierReceiver", 0, first, Half, CasingKit.Row, Unnamed);
                build = CasingControls.Key(root, BuildButton, 0, first, Half, CasingKit.Row, BuildReceiver, KeyLook.Primary);
                build.SetSymbol(IconKit.Get(Icon.ActBuild, CasingKit.OnPrimary));
                build.Show(false);
                materialRow = CasingControls.Dropdown(root, "CourierMaterial", right, first, Half, CasingKit.Row, Unnamed);
            }
            receiverRow.Bind(() => receivers + 1, ReceiverText, () => goal, ChooseReceiver, ReceiverPicture);
            materialRow.Button.onClick.AddListener(PickMaterials);
            float second = Size.y - CasingKit.Row;
            startRow = CasingControls.Dropdown(root, "CourierStart", 0, second, Half, CasingKit.Row, Unnamed);
            startRow.Bind(() => 3, StartText, () => startAt, ChooseStart);
            threshold = CasingControls.Stepper(root, "CourierThreshold", right, second, Half, CasingKit.Row, () => Threshold(-1), () => Threshold(1));
        }

        private static Image Stop(RectTransform glass, string name, float x)
        {
            var hit = CasingKit.Box(glass, x, Margin, StopWidth, StopHeight, Color.clear);
            hit.name = name;
            return hit;
        }

        private static Image Arrow(RectTransform area, float x, float y) =>
            CasingKit.Picture(area, "Pfeil", CasingArt.Glyph(CasingGlyph.ChevronDown), x, y, MarkSize, MarkSize, CasingKit.Cream);

        private static Image Question(RectTransform area)
        {
            const float centre = StoreTop + StoreHeight * .5f, size = QuestionSize * .6f, edge = (size - QuestionSize) * .5f;
            var mark = CasingKit.Picture(area, "Frage", IconKit.Get(Icon.StateQuestion, CasingKit.LampWarn),
                StopCentre - size * .5f, centre - size * .5f, size, size, Color.white);
            // One short dash on each side of the loop, with a gap at the corners.
            const int sides = 10;
            const float radius = .43f;
            float stroke = 2 * QuestionSize * radius * Mathf.Sin(Mathf.PI / sides) / 4.2f;
            var loop = CasingGauges.Path(mark.rectTransform, "Ziel fehlt", edge, edge, QuestionSize, QuestionSize, CasingKit.LampWarn, true, stroke);
            for (int i = 0; i <= sides; i++)
            {
                float angle = (2 * i + 1) * Mathf.PI / sides;
                loop.Shape.SetPoint(i, .5f + radius * Mathf.Sin(angle), .5f - radius * Mathf.Cos(angle));
            }
            loop.Shape.Value = .21f;
            return mark;
        }

        // Frame the label. The line and the drones keep the full width between the two illustrations.
        private static Image StopFocus(RectTransform area, bool twoLines = false)
        {
            var frame = CasingKit.Box(area, 4, StopCaptionY - 4, StopWidth - 8, twoLines ? 56 : 32, CasingKit.Readout);
            frame.name = "Fokus";
            CasingKit.Slice(frame, CasingArt.Ring);
            return frame;
        }

        private void BuildStops(RectTransform glass, Sprite pod, Sprite store)
        {
            const float right = Width - Margin - StopWidth, arrowX = StopWidth - MarkSize - 8;
            senderHit = Stop(glass, "CourierSender", Margin);
            var left = senderHit.rectTransform;
            fromPicture = CasingKit.Picture(left, "Senderbild", pod, StopCentre - PodWidth * .5f, StoreTop + StoreHeight - PodHeight,
                PodWidth, PodHeight, Color.white);
            fromName = CasingKit.Text(left, "Sendername", 8, StopCaptionY, StopWidth - 16, StopValueHeight, 16, CasingKit.Cream, TextRole.Value, true,
                TextAlignmentOptions.Center);
            senderArrow = Arrow(left, arrowX, StopCaptionY + 5);
            senderRow = CasingControls.DiagramDropdown(senderHit, fromPicture, StopFocus(left), null, fromName);
            senderRow.Bind(() => senders, SenderText, () => senderAt, ChooseSender, SenderPicture);
            var colours = senderRow.Button.colors;
            colours.disabledColor = Color.white;
            senderRow.Button.colors = colours;

            var targetHit = Stop(glass, "CourierReceiver", right);
            var end = targetHit.rectTransform;
            toPicture = CasingKit.Picture(end, "Empfängerbild", store, StoreLeft, StoreTop, StoreWidth, StoreHeight, Color.white);
            stock = UiFaces.Container(toPicture.rectTransform, "Ziellager", WindowLeft, WindowTop, WindowWidth, WindowHeight);
            stock.Wall = 1;
            openTarget = Question(end);
            toName = CasingKit.Text(end, "Empfängername", 8, StopCaptionY, StopWidth - 16, StopValueHeight, 16, CasingKit.Cream,
                TextRole.Value, true, TextAlignmentOptions.Center);
            var value = CasingKit.Text(end, "Ziel", 8, StopValueY, StopWidth - 16, StopValueHeight, 14, CasingKit.Dim,
                TextRole.Value, true, TextAlignmentOptions.Center);
            Arrow(end, arrowX, StopCaptionY + 5);
            receiverRow = CasingControls.DiagramDropdown(targetHit, toPicture, StopFocus(end, true), toName, value);

            var empty = Stop(glass, BuildButton, right);
            var question = Question(empty.rectTransform);
            buildLabel = CasingKit.Text(empty.rectTransform, "Bauplan", 4, StopCaptionY, StopWidth - 8, StopValueHeight, 15, CasingKit.Primary,
                TextRole.Value, true, TextAlignmentOptions.Center);
            buildOnGlass = CasingControls.DiagramKey(question, BuildReceiver, StopFocus(empty.rectTransform), hit: empty);
            clock = CasingKit.Text(glass, "Startzeit", Margin + StopWidth, ClockY, Width - 2 * (Margin + StopWidth), 22, 13,
                CasingKit.Readout, TextRole.Caption, true, TextAlignmentOptions.Center);
        }

        private void BuildTray(RectTransform glass)
        {
            const float nameWidth = 78, labelY = 19, labelHeight = 23, arrowX = GaugeLeft + GaugeWidth - MarkSize;
            var hit = CasingKit.Box(glass, Margin, TrayY, TrayWidth, TrayHeight, Color.clear);
            hit.name = "CourierMaterial";
            var area = hit.rectTransform;
            var frame = CasingKit.Picture(area, "Ladekassette", tray, 0, 0, TrayWidth, TrayHeight, Color.white);
            var caption = CasingKit.Text(area, "Material", GaugeLeft, labelY, nameWidth, labelHeight, 14, CasingKit.Dim, TextRole.Caption);
            var value = CasingKit.Text(area, "Auswahl", GaugeLeft + nameWidth, labelY, GaugeWidth - nameWidth - MarkSize - 4,
                labelHeight, 15, CasingKit.Cream, TextRole.Value, true, TextAlignmentOptions.Center);
            Arrow(area, arrowX, labelY + 4);
            loadBar = CasingGauges.Bar(area, "Ladebalken", GaugeLeft, GaugeY, GaugeWidth, GaugeHeight, 10, CasingKit.Readout);
            materialRow = CasingControls.DiagramDropdown(hit, frame, null, caption, value);

            var tile = CasingKit.Tile(glass, "Ladung", FigureX, TrayY, FigureWidth, TrayHeight).rectTransform;
            loadName = CasingKit.Text(tile, "Name", 8, 3, FigureWidth - 16, 20, 13, CasingKit.Dim, TextRole.Caption, false, TextAlignmentOptions.Center);
            load = CasingGauges.Readout(tile, "Menge", 8, 22, FigureWidth - 16, 24, TextAlignmentOptions.Center, false);
            const float step = 28, left = (FigureWidth - MaxLoads * step) * .5f + 2;
            for (int i = 0; i < MaxLoads; i++)
            {
                loads[i] = CasingKit.Picture(tile, "Material", null, left + i * step, 54, 24, 24, Color.white);
                loads[i].gameObject.SetActive(false);
            }
        }

        private void BuildTrack(RectTransform glass, float x, float y, float length, Sprite drone = null, Sprite crate = null)
        {
            var pipe = CasingGauges.Path(glass, "Weg", x, y - 8, length, 16, CasingKit.Track, false, tray ? 5 : 8);
            pipe.Shape.SetPoint(0, 0, .5f);
            pipe.Shape.SetPoint(1, 1, .5f);
            flow = CasingGauges.Path(glass, "Flugstrecke", x, y - 8, length, 16, CasingKit.GlassLine, true, 4);
            flow.Shape.SetPoint(0, 0, .5f);
            flow.Shape.SetPoint(1, 1, .5f);
            for (int i = 0; i < MostDrones; i++)
            {
                var picture = drone
                    ? CasingKit.Picture(glass, "Kurierdrohne", drone, x, y, CourierDrone.Width, CourierDrone.Height, Color.white)
                    : CasingKit.Picture(glass, "Kurierdrohne", IconKit.Get(Icon.Drone, CasingKit.Cream), x, y, CourierDrone.Size, CourierDrone.Size,
                        Color.white);
                drones[i] = picture.gameObject.AddComponent<CourierDrone>();
                if (crate) drones[i].Mount(crate);
                picture.gameObject.SetActive(false);
            }
        }

        /// <summary>The original route if one of the painted parts is missing.</summary>
        private void BuildFlow(RectTransform glass, float w)
        {
            BuildTrack(glass, LineX, PathY, LineLength);
            fromPicture = CasingGauges.Node(glass, "Senderbild", NodeX - NodeSize * .5f, PathY - NodeSize * .5f, NodeSize, null);
            toPicture = CasingGauges.Node(glass, "Empfängerbild", w - NodeX - NodeSize * .5f, PathY - NodeSize * .5f, NodeSize, null);

            const float left = NodeX - NameWidth * .5f, middle = left + NameWidth + 8;
            float right = w - NodeX - NameWidth * .5f;
            fromName = CasingKit.Text(glass, "Sendername", left, NameY, NameWidth, 24, 15, CasingKit.Cream, TextRole.Value, true, TextAlignmentOptions.Center);
            senderRow = CasingControls.Dropdown(glass, "CourierSender", left, NameY, NameWidth, 32, null);
            senderRow.Bind(() => senders, SenderText, () => senderAt, ChooseSender, SenderPicture);
            senderRow.gameObject.SetActive(false);
            toName = CasingKit.Text(glass, "Empfängername", right, NameY, NameWidth, 24, 15, CasingKit.Cream, TextRole.Value, true, TextAlignmentOptions.Center);
            receiverFill = CasingGauges.Bar(glass, "Füllung", w - NodeX - 50, NameY + 25, 100, 8, 10, CasingKit.Readout);
            distance = CasingKit.Text(glass, "Entfernung", middle, NameY, w - middle * 2, 24, 14, CasingKit.Dim, TextRole.Caption, false, TextAlignmentOptions.Center);
            clock = CasingKit.Text(glass, "Startzeit", LineX, 8, LineLength, 20, 13, CasingKit.Readout, TextRole.Caption, false, TextAlignmentOptions.Center);
        }

        /// <summary>The load of the next drone: what waits, in pieces of what it needs to start.</summary>
        private void BuildLoad(RectTransform glass, float w)
        {
            const float margin = 12, height = 74, number = 168;
            var tile = CasingKit.Tile(glass, "Ladung", margin, GlassHeight - margin - height, w - margin * 2, height).rectTransform;
            float bar = w - margin * 2 - number - 14 * 2 - 12;
            loadName = CasingKit.Text(tile, "Name", 14, 8, 100, 22, 14, CasingKit.Dim, TextRole.Caption);
            for (int i = 0; i < MaxLoads; i++)
            {
                loads[i] = CasingKit.Picture(tile, "Material", null, 14 + bar - (i + 1) * 28, 6, 24, 24, Color.white);
                loads[i].gameObject.SetActive(false);
            }
            loadBar = CasingGauges.Bar(tile, "Ladebalken", 14, 38, bar, 22, 10, CasingKit.Readout);
            load = CasingGauges.Readout(tile, "Menge", w - margin * 2 - 14 - number, 18, number, 28, TextAlignmentOptions.MidlineRight, false);
        }

        // ------------------------------------------------------------------ changes

        private int[] Config => CourierRules.OrDefault(mining.ShownConfig(target.Id));

        private void ChooseSender(int index)
        {
            if (index < senders && senderIds[index] != target.Id) mining.OpenDevice(DeviceTarget.Building(senderIds[index]));
        }

        /// <summary>Entry 0 takes the route away, the others are the receivers.</summary>
        private void ChooseReceiver(int index)
        {
            if (index > receivers) return;
            var config = Config;
            int id = index > 0 ? receiverIds[index - 1] : 0;
            if (CourierRules.Target(config) != id) Apply(CourierRules.With(config, CourierRules.TargetField, id));
        }

        /// <summary>The way out while there is no receiver: the build plan.</summary>
        private void BuildReceiver()
        {
            mining.CloseMenu();
            mining.OpenBuildPanel();
        }

        private void ChooseStart(int index)
        {
            var config = Config;
            if ((int)CourierRules.Start(config) != index) Apply(CourierRules.With(config, CourierRules.StartField, index));
        }

        private void Threshold(int step)
        {
            var config = Config;
            var start = CourierRules.Start(config);
            if (start == CourierStart.Full) return;
            // m³ in steps of 5, seconds in steps of 10.
            int unit = Step(start), value = Mathf.Clamp(CourierRules.Threshold(config) + step * unit, unit, CourierRules.MaxThreshold);
            Apply(CourierRules.With(config, CourierRules.ThresholdField, value));
        }

        private static int Step(CourierStart start) => start == CourierStart.Interval ? 10 : 5;

        private void PickMaterials()
        {
            int count = materials, mask = CourierRules.Mask(Config);
            System.Array.Copy(materialIds, pickIds, count);
            window.Pick.Open(Localization.Text("courier.pick"), count, i => pickIds[i].Name(), i => GameIcons.Material(pickIds[i]),
                i => (mask & SorterRules.Bit(pickIds[i])) != 0, TakeMaterials);
        }

        /// <summary>One request for the whole choice; materials that were not in the list keep their state.</summary>
        private void TakeMaterials(bool[] states, int count)
        {
            var config = Config;
            int before = CourierRules.Mask(config), mask = before;
            for (int i = 0; i < count; i++)
            {
                int bit = SorterRules.Bit(pickIds[i]);
                mask = states[i] ? mask | bit : mask & ~bit;
            }
            if (mask != before) Apply(CourierRules.With(config, CourierRules.MaskField, mask));
        }

        private void Apply(int[] config)
        {
            mining.ConfigureCourier(target.Id, config);
            window.Redraw();
        }

        // ------------------------------------------------------------------ what the lists show

        private string SenderText(int index) => Localization.Format("courier.sender", index + 1);

        private Sprite SenderPicture(int index)
        {
            var ledger = mining.Buildings.Ledger;
            var sender = ledger.Find(senderIds[index]);
            if (sender == null || !CourierRules.Enabled(sender.Config) || sender.Paused) return IconKit.Get(Icon.StateCross, CasingKit.Dim);
            return CourierRules.Problem(ledger, sender) != null ? IconKit.Get(Icon.StateTriangle, CasingKit.LampFault) : IconKit.Get(Icon.StateTick, CasingKit.LampOk);
        }

        private string ReceiverText(int index) => index == 0 ? Localization.Text("courier.noRoute")
            : Localization.Format("fleet.receiver", index, receiverMetres[index - 1]);

        /// <summary>A receiver that is full warns before it is chosen.</summary>
        private Sprite ReceiverPicture(int index) => index == 0 ? IconKit.Get(Icon.StateCross, CasingKit.Dim)
            : Full(receiverFills[index - 1]) ? IconKit.Get(Icon.StateTriangle, CasingKit.LampWarn) : GameIcons.Build("dronereceiver");

        private static bool Full(float fill) => fill >= .98f;

        private string StartText(int index) => Localization.Format("courier.start." + index, limit);

        // ------------------------------------------------------------------ filling

        protected override void Fill()
        {
            var ledger = mining.Buildings.Ledger;
            var building = ledger.Find(target.Id);
            if (building == null || building.Kind != BuildingKind.DroneSender) return;
            var program = mining.Elevator.Freight.Program;
            bool other = shownId != target.Id;
            if (other || revisionSeen != Localization.Revision) Forget();
            shownId = target.Id;

            var config = Config;
            ReadSenders(ledger);
            ReadReceivers(ledger, building, CourierRules.Target(config));
            FillRoute(ledger, building, config);
            FillLoad(building, program, config, other);
            FillSettings(building, program, config);
        }

        /// <summary>Another sender or another language: everything is written again.</summary>
        private void Forget()
        {
            revisionSeen = Localization.Revision;
            numberSeen = goalSeen = metresSeen = clockSeen = maskSeen = materialsSeen = startSeen = limitSeen = levelSeen = -1;
            readySeen = neededSeen = -1;
            Caption(receiverRow, Localization.Text("courier.receivers"));
            if (tray) Put(buildLabel, Localization.Text("courier.build"));
            Caption(materialRow, Localization.Text("courier.material"));
            Caption(startRow, Localization.Text("courier.start"));
            Put(loadName, Localization.Text("courier.load"));
        }

        private void ReadSenders(BuildingLedger ledger)
        {
            senders = 0;
            senderAt = -1;
            for (int i = 0; i < ledger.Count && senders < MaxSenders; i++)
            {
                if (ledger[i].Kind != BuildingKind.DroneSender) continue;
                if (ledger[i].Id == target.Id) senderAt = senders;
                senderIds[senders++] = ledger[i].Id;
            }
        }

        /// <summary>The receivers with distance and fill; <see cref="goal"/> is the number of the chosen one, 0 = none.</summary>
        private void ReadReceivers(BuildingLedger ledger, Building sender, int chosen)
        {
            receivers = goal = 0;
            var from = mining.Buildings.PadOf(sender.Id);
            for (int i = 0; i < ledger.Count && receivers < MaxReceivers; i++)
            {
                var receiver = ledger[i];
                if (receiver.Kind != BuildingKind.DroneReceiver) continue;
                var to = mining.Buildings.PadOf(receiver.Id);
                var store = receiver.Content;
                receiverIds[receivers] = receiver.Id;
                receiverMetres[receivers] = from.HasValue && to.HasValue ? Mathf.RoundToInt(CourierRules.FlightLength(from.Value, to.Value)) : 0;
                receiverFills[receivers] = store != null && store.Capacity > 0 ? (float)((double)store.Amount / store.Capacity) : 0;
                receivers++;
                if (receiver.Id == chosen) goal = receivers;
            }
        }

        private void FillStops(BuildingLedger ledger, bool routed, bool several)
        {
            if (senderRow.Button.interactable != several)
            {
                senderRow.Button.interactable = several;
                senderHit.raycastTarget = several;
            }
            senderRow.Refresh();
            Show(senderArrow, several);
            if (goalSeen != goal)
            {
                goalSeen = goal;
                Show(toPicture, routed);
                Show(openTarget, !routed);
                Show(toName, routed);
                receiverRow.Button.targetGraphic = routed ? toPicture : openTarget;
                receiverRow.Value.rectTransform.anchoredPosition = new Vector2(8, routed ? -StopValueY : -StopCaptionY - 12);
            }
            if (routed)
            {
                UiFaces.Layers(stock, ledger.Find(receiverIds[goal - 1]).Content);
                receiverRow.Value.color = Full(receiverFills[goal - 1]) ? CasingKit.LampWarn : CasingKit.Dim;
            }
            else receiverRow.Value.color = CasingKit.LampWarn;
        }

        private void FillOriginalStops(Building sender, bool routed, bool several)
        {
            Put(fromPicture, GameIcons.Build(sender.Entry.Id));
            Put(toPicture, routed ? GameIcons.Build("dronereceiver") : IconKit.Get(Icon.StateQuestion, CasingKit.Dim));
            Show(fromName, !several);
            Show(senderRow, several);
            if (several) senderRow.Refresh();
            if (numberSeen != senderAt)
            {
                numberSeen = senderAt;
                Put(fromName, Localization.Format("courier.sender", senderAt + 1));
            }
            if (goalSeen != goal)
            {
                goalSeen = goal;
                Put(toName, routed ? Localization.Format("fleet.receiverName", goal) : Localization.Text("courier.noRoute"));
                toName.color = routed ? CasingKit.Cream : CasingKit.LampWarn;
            }
            int metres = routed ? receiverMetres[goal - 1] : 0;
            if (metresSeen != metres)
            {
                metresSeen = metres;
                Put(distance, routed ? Localization.Format("unit.m", metres) : string.Empty);
            }
            Show(receiverFill, routed);
            if (routed)
            {
                receiverFill.Set(receiverFills[goal - 1]);
                Tint(receiverFill.Shape, Full(receiverFills[goal - 1]) ? CasingKit.LampWarn : CasingKit.Readout);
            }
        }

        private void FillRoute(BuildingLedger ledger, Building sender, int[] config)
        {
            bool routed = goal > 0, several = senders > 1;
            if (tray) FillStops(ledger, routed, several);
            else FillOriginalStops(sender, routed, several);

            // Loaded drones fly out above the pipe, empty ones home below it; one that is not needed stands at the sender.
            var couriers = ledger.Couriers;
            int away = 0;
            for (int i = 0; i < couriers.Count && away < MostDrones; i++)
                if (couriers[i].Sender == sender.Id) drones[away++].Follow(couriers[i], false, tray ? new FlightSlot(couriers, i) : default);
            for (int i = away; i < MostDrones; i++) drones[i].Follow(null, i == 0);
            flow.Rate = away > 0 && !sender.Paused ? 1.5f : 0;
            Tint(flow.Shape, !routed ? CasingKit.LampWarn : away > 0 ? CasingKit.Readout : CasingKit.GlassLine);

            // The clock of an interval start runs on the host only and is not part of the network state.
            bool interval = CourierRules.Start(config) == CourierStart.Interval, guest = mining.Crew != null && mining.Crew.IsGuest;
            bool active = interval && routed && !sender.Paused && CourierRules.Enabled(config);
            int seconds = !active ? -2 : guest ? -3 : Mathf.CeilToInt(Mathf.Max(0, sender.CourierTimer - Time.time));
            if (clockSeen == seconds) return;
            clockSeen = seconds;
            Put(clock, seconds > 0 ? Localization.Format("courier.nextStart", seconds) : seconds == -3 ? Localization.Text("fleet.hostOnly") : string.Empty);
            clock.color = seconds >= 0 ? CasingKit.Readout : CasingKit.Dim;
        }

        private void FillLoad(Building sender, FreightProgram program, int[] config, bool snap)
        {
            const long unit = HarvestInventory.CubicMetre;
            long ready = CourierRules.Waiting(sender, program), full = CourierRules.Capacity(sender.Level);
            long needed = CourierRules.Start(config) == CourierStart.MinLoad ? System.Math.Min(full, System.Math.Max(1, CourierRules.Threshold(config)) * unit) : full;
            float share = Mathf.Clamp01((float)((double)ready / needed));
            if (snap) loadBar.Snap(share);
            else loadBar.Set(share);
            Color32 tone = ready >= needed ? CasingKit.LampOk : CasingKit.Readout;
            Tint(loadBar.Shape, tone);
            load.Colour = tone;
            if (readySeen != ready / unit || neededSeen != needed / unit)
            {
                readySeen = ready / unit;
                neededSeen = needed / unit;
                load.Set(Localization.Format("unit.count", readySeen), Localization.Format("window.ofVolume", neededSeen));
            }

            int used = 0;
            for (int m = 1; sender.Content != null && m < HarvestInventory.MaterialSlots && used < MaxLoads; m++)
            {
                var material = (MaterialId)m;
                if (sender.Content.AmountOf(material) <= 0 || !CourierRules.Carries(program, sender.Config, material)) continue;
                Show(loads[used], true);
                Put(loads[used++], GameIcons.Material(material));
            }
            for (; used < MaxLoads; used++) Show(loads[used], false);
        }

        private void FillSettings(Building sender, FreightProgram program, int[] config)
        {
            bool none = receivers == 0;
            Show(receiverRow, !none);
            if (tray) Show(buildOnGlass, none);
            else
            {
                build.Show(none);
                if (none) build.SetText(Localization.Text("courier.build"));
            }
            if (!none) receiverRow.Refresh();

            var start = CourierRules.Start(config);
            startAt = (int)start;
            limit = CourierRules.Threshold(config);
            if (startSeen != startAt || limitSeen != limit || levelSeen != sender.Level)
            {
                startSeen = startAt;
                limitSeen = limit;
                levelSeen = sender.Level;
                startRow.Refresh();
                // A full load is what the drone holds: shown, but not set here.
                bool free = start != CourierStart.Full;
                threshold.Write(start == CourierStart.Interval ? Localization.Format("fleet.seconds", limit)
                    : Localization.Format("unit.m3", free ? limit : CourierRules.LoadOf(sender.Level)));
                threshold.Allow(free && limit > Step(start), free && limit < CourierRules.MaxThreshold);
            }

            int mask = CourierRules.Mask(config), chosen = 0;
            var last = MaterialId.None;
            materials = 0;
            var all = program.Materials;
            for (int i = 0; i < all.Count && materials < MaterialButtons; i++)
            {
                var material = all[i].Id;
                // Water never flies.
                if (!HarvestInventory.IsResource(material) || material == MaterialId.Water || SorterRules.Bit(material) == 0) continue;
                materialIds[materials++] = material;
                if ((mask & SorterRules.Bit(material)) == 0) continue;
                chosen++;
                last = material;
            }
            if (maskSeen == mask && materialsSeen == materials) return;
            maskSeen = mask;
            materialsSeen = materials;
            materialRow.Write(mask == 0 ? Localization.Text("courier.everything") : chosen == 1 ? last.Name() : Localization.Format("courier.materialCount", chosen));
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>
        /// Names a setting row and places its line and value behind the name. The kit does this once when it builds the
        /// row, but a face is built while its window is hidden (a text measures itself only while it is shown) and the
        /// language can change later.
        /// </summary>
        private static void Caption(CasingDropdown row, string caption) => row.SetCaption(caption);

        private static void Show(Component part, bool on)
        {
            if (part.gameObject.activeSelf != on) part.gameObject.SetActive(on);
        }

        private static void Put(TextMeshProUGUI label, string text)
        {
            if (label.text != text) label.text = text;
        }

        private static void Put(Image picture, Sprite sprite)
        {
            if (picture.sprite != sprite) picture.sprite = sprite;
            if (picture.enabled != (bool)sprite) picture.enabled = sprite;
        }

        private static void Tint(Graphic graphic, Color32 colour)
        {
            if (!((Color32)graphic.color).Equals(colour)) graphic.color = colour;
        }

        /// <summary>A courier drone on the way between the two pictures; follows its progress every frame without allocating.</summary>
        private sealed class CourierDrone : MonoBehaviour
        {
            public const float Size = 28, Width = 84, Height = 47;
            private const float Aside = 13, OutY = FlightY - 38, BackY = FlightY + 27, HookY = 33;
            private Image cargo;
            private FlightSlot slot;
            private float scale = 1;
            private Courier courier;
            private RectTransform rect;
            private Image image;
            private float at;

            /// <summary>Follows <paramref name="next"/>; without one the drone waits at the sender (<paramref name="waits"/>) or is hidden.</summary>
            public void Follow(Courier next, bool waits, FlightSlot place = default)
            {
                if (!rect)
                {
                    rect = (RectTransform)transform;
                    image = GetComponent<Image>();
                }
                bool other = next != courier, there = next != null || waits;
                courier = next;
                if (gameObject.activeSelf != there) gameObject.SetActive(there);
                if (!there) return;
                if (cargo)
                {
                    slot = place;
                    scale = slot.Shared ? .72f : 1;
                    rect.localScale = Vector3.one * scale;
                }
                if (other || next == null) at = next != null ? Along : 0;
                Place();
            }

            /// <summary>Place on the way, 0 = sender, 1 = receiver.</summary>
            private float Along => courier.Phase switch
            {
                CourierPhase.Loading => 0,
                CourierPhase.Out => courier.Progress,
                CourierPhase.Unloading => 1,
                _ => 1 - courier.Progress
            };

            private void Update()
            {
                if (courier == null) return;
                at = UiMotion.Approach(at, Mathf.Clamp01(Along), Time.unscaledDeltaTime);
                Place();
            }

            public void Mount(Sprite crate)
            {
                const float w = 34, h = 26;
                cargo = CasingKit.Picture((RectTransform)transform, "Kiste", crate, (Width - w) * .5f, HookY, w, h, Color.white);
            }

            private void Place()
            {
                if (cargo)
                {
                    bool home = courier != null && courier.Phase == CourierPhase.Back;
                    float left = FlightX + slot.Left(at, FlightLength, Width * scale);
                    rect.anchoredPosition = new Vector2(left, -((home ? BackY : OutY) - Height * scale * .5f));
                    Show(cargo, courier != null && courier.Cargo.Amount > 0);
                    return;
                }
                float aside = courier == null ? 0 : courier.Phase == CourierPhase.Back ? Aside : -Aside;
                rect.anchoredPosition = new Vector2(LineX + at * (LineLength - Size), -(PathY + aside - Size * .5f));
                // Loaded drones are orange like every load on its way, empty ones pale, a waiting one grey.
                Tint(image, courier == null ? UiKit.Steel : courier.Cargo.Amount > 0 ? UiKit.Orange : CasingKit.Cream);
            }
        }
    }
}
