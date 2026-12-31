using PlanetHarvest.Buildings;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Face of a drone sender (part of the building window, ENTSCHEIDUNGEN.md #240, #594). On the glass the route as a
    /// flow: the sender, the way with its drones under way, the receiver with its fill, and below it the load of the next
    /// drone against what it waits for. On the paint the settings, each seen with all its options at once: the receiver,
    /// the materials (a page that picks several), when a drone starts and from how much. With several senders the name
    /// under the picture opens a list that turns the window to another one. Every change goes through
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
        public override Vector2 Size => new Vector2(Width, GlassHeight + 2 * (CasingKit.Gap + CasingKit.Row));
        public override bool Glazed => false;
        public override GameObject First => receivers > 0 ? receiverRow.gameObject : build.Object;

        protected override void Build(float w, float h)
        {
            var glass = CasingKit.Pane(root, "Strecke", 0, 0, w, GlassHeight).rectTransform;
            BuildFlow(glass, w);
            BuildLoad(glass, w);

            const float right = Half + CasingKit.Gap, first = GlassHeight + CasingKit.Gap, second = first + CasingKit.Row + CasingKit.Gap;
            receiverRow = CasingControls.Dropdown(root, "CourierReceiver", 0, first, Half, CasingKit.Row, Unnamed);
            receiverRow.Bind(() => receivers + 1, ReceiverText, () => goal, ChooseReceiver, ReceiverPicture);
            build = CasingControls.Key(root, BuildButton, 0, first, Half, CasingKit.Row, BuildReceiver, KeyLook.Primary);
            build.SetSymbol(IconKit.Get(Icon.ActBuild, CasingKit.OnPrimary));
            build.Show(false);
            // Any number of materials: the row opens the page that picks several and sends them once.
            materialRow = CasingControls.Dropdown(root, "CourierMaterial", right, first, Half, CasingKit.Row, Unnamed);
            materialRow.Button.onClick.AddListener(PickMaterials);
            startRow = CasingControls.Dropdown(root, "CourierStart", 0, second, Half, CasingKit.Row, Unnamed);
            startRow.Bind(() => 3, StartText, () => startAt, ChooseStart);
            threshold = CasingControls.Stepper(root, "CourierThreshold", right, second, Half, CasingKit.Row, () => Threshold(-1), () => Threshold(1));
        }

        /// <summary>The route as a picture: sender, pipe with dashes and drones, receiver; the names below.</summary>
        private void BuildFlow(RectTransform glass, float w)
        {
            var pipe = CasingGauges.Path(glass, "Weg", LineX, PathY - 8, LineLength, 16, CasingKit.Track, false, 8);
            pipe.Shape.SetPoint(0, 0, .5f);
            pipe.Shape.SetPoint(1, 1, .5f);
            flow = CasingGauges.Path(glass, "Flugstrecke", LineX, PathY - 8, LineLength, 16, CasingKit.GlassLine, true, 4);
            flow.Shape.SetPoint(0, 0, .5f);
            flow.Shape.SetPoint(1, 1, .5f);
            fromPicture = CasingGauges.Node(glass, "Senderbild", NodeX - NodeSize * .5f, PathY - NodeSize * .5f, NodeSize, null);
            toPicture = CasingGauges.Node(glass, "Empfängerbild", w - NodeX - NodeSize * .5f, PathY - NodeSize * .5f, NodeSize, null);
            for (int i = 0; i < MostDrones; i++)
            {
                var picture = CasingKit.Picture(glass, "Kurierdrohne", IconKit.Get(Icon.Drone, CasingKit.Cream), LineX, PathY, CourierDrone.Size, CourierDrone.Size,
                    Color.white);
                drones[i] = picture.gameObject.AddComponent<CourierDrone>();
                picture.gameObject.SetActive(false);
            }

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

        private void FillRoute(BuildingLedger ledger, Building sender, int[] config)
        {
            bool routed = goal > 0, several = senders > 1;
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

            // Loaded drones fly out above the pipe, empty ones home below it; one that is not needed stands at the sender.
            var couriers = ledger.Couriers;
            int away = 0;
            for (int i = 0; i < couriers.Count && away < MostDrones; i++)
                if (couriers[i].Sender == sender.Id) drones[away++].Follow(couriers[i], false);
            for (int i = away; i < MostDrones; i++) drones[i].Follow(null, i == 0);
            flow.Rate = away > 0 && !sender.Paused ? 1.5f : 0;
            Tint(flow.Shape, !routed ? CasingKit.LampWarn : away > 0 ? CasingKit.Readout : CasingKit.GlassLine);

            // The clock of an interval start runs on the host only and is not part of the network state.
            bool interval = CourierRules.Start(config) == CourierStart.Interval, guest = mining.Crew != null && mining.Crew.IsGuest;
            int seconds = !interval ? -2 : guest ? -3 : !routed || sender.Paused ? -2 : Mathf.CeilToInt(Mathf.Max(0, sender.CourierTimer - Time.time));
            if (clockSeen == seconds) return;
            clockSeen = seconds;
            Put(clock, seconds >= 0 ? Localization.Format("courier.nextStart", seconds) : seconds == -3 ? Localization.Text("fleet.hostOnly") : string.Empty);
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
            build.Show(none);
            if (none) build.SetText(Localization.Text("courier.build"));
            else receiverRow.Refresh();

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
            public const float Size = 28;
            private const float Aside = 13;
            private Courier courier;
            private RectTransform rect;
            private Image image;
            private float at;

            /// <summary>Follows <paramref name="next"/>; without one the drone waits at the sender (<paramref name="waits"/>) or is hidden.</summary>
            public void Follow(Courier next, bool waits)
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

            private void Place()
            {
                float aside = courier == null ? 0 : courier.Phase == CourierPhase.Back ? Aside : -Aside;
                rect.anchoredPosition = new Vector2(LineX + at * (LineLength - Size), -(PathY + aside - Size * .5f));
                // Loaded drones are orange like every load on its way, empty ones pale, a waiting one grey.
                Tint(image, courier == null ? UiKit.Steel : courier.Cargo.Amount > 0 ? UiKit.Orange : CasingKit.Cream);
            }
        }
    }
}
