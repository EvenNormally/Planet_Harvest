using PlanetHarvest.Buildings;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Drone routes of a sender (part of the building window, ENTSCHEIDUNGEN.md #240): every sender as a tab with a state
    /// strip (choosing one turns the window to it), the route as a picture (sender, line with its drones under way,
    /// receiver, waiting materials, countdown of an interval start), the receivers with distance and fill, when a drone
    /// starts, and the materials it takes. Every change goes through <see cref="EarthMining.ConfigureCourier(int, int[])"/>
    /// (a guest asks the host). On/off is the window's own switch.
    /// </summary>
    public sealed class CourierScreen : DevicePart
    {
        public const string PartName = "Drohnenrouten";
        public const int MaxSenders = CourierRules.SenderLimit, MaxReceivers = CourierRules.ReceiverLimit;
        public const int MaterialButtons = HarvestInventory.MaterialSlots - 1;
        private const int MostDrones = 3, PerLine = 3;
        private const float LineX = 70, LineY = 27, DotSize = 9;

        private TextMeshProUGUI receiverHeading, startHeading, materialHeading, fromName, toName, distance, waiting, countdown, hostOnly;
        private readonly Button[] senderButtons = new Button[MaxSenders];
        private readonly TextMeshProUGUI[] senderLabels = new TextMeshProUGUI[MaxSenders];
        private readonly Image[] senderStates = new Image[MaxSenders];
        private readonly int[] senderIds = new int[MaxSenders];
        private readonly Button[] receiverButtons = new Button[MaxReceivers];
        private readonly TextMeshProUGUI[] receiverLabels = new TextMeshProUGUI[MaxReceivers];
        private readonly Glide[] receiverFills = new Glide[MaxReceivers];
        private readonly int[] receiverIds = new int[MaxReceivers];
        private readonly Button[] materialButtons = new Button[MaterialButtons];
        private readonly TextMeshProUGUI[] materialLabels = new TextMeshProUGUI[MaterialButtons];
        private readonly Image[] materialIcons = new Image[MaterialButtons];
        private readonly MaterialId[] materialIds = new MaterialId[MaterialButtons];
        private readonly CourierDot[] dots = new CourierDot[MostDrones];
        private Button lessButton, moreButton, startButton;
        private TextMeshProUGUI startLabel, lessLabel, moreLabel;
        private Image fromIcon, toIcon;
        private FlowDashes line;
        private UiShape waitingBar;
        private Glide ring;

        protected override string ObjectName => PartName;
        public override GameObject First => receiverButtons[0].gameObject.activeSelf ? receiverButtons[0].gameObject : startButton.gameObject;

        protected override void Build(float w, float h)
        {
            const float gap = 4;
            float tab = (w - (MaxSenders - 1) * gap) / MaxSenders, third = (w - (PerLine - 1) * gap) / PerLine;
            for (int i = 0; i < MaxSenders; i++)
            {
                int index = i;
                (senderButtons[i], senderLabels[i]) = Pill(root, "CourierSender:" + i, i * (tab + gap), 0, tab, 24, 12, () => Choose(index));
                Narrow(senderLabels[i], 8, tab - 11, 22);
                senderStates[i] = UiKit.Box((RectTransform)senderButtons[i].transform, 3, 7, 3, 11, UiKit.Mint);
                senderStates[i].name = "Zustand";
            }
            BuildRoute(w);

            receiverHeading = Heading("Empfänger", 146, w);
            for (int i = 0; i < MaxReceivers; i++)
            {
                int index = i;
                (receiverButtons[i], receiverLabels[i]) = Pill(root, "CourierReceiver:" + i, i % PerLine * (third + gap), 164 + i / PerLine * 36, third, 32, 12,
                    () => Target(index));
                Narrow(receiverLabels[i], 8, third - 16, 17);
                receiverFills[i] = UiGauges.Segments((RectTransform)receiverButtons[i].transform, "Füllung", 8, 19, third - 22, 5, 10, UiKit.Orange);
            }

            startHeading = Text(root, "Start", 2, 238, 44, 26, 12, UiKit.Cyan, TextRole.Caption, true);
            (startButton, startLabel) = Pill(root, "CourierStart", 48, 238, w - 48 - 2 * 52, 26, 12, NextStart);
            (lessButton, lessLabel) = Pill(root, "CourierLess", w - 100, 238, 48, 26, 14, () => Threshold(-1));
            (moreButton, moreLabel) = Pill(root, "CourierMore", w - 48, 238, 48, 26, 14, () => Threshold(1));

            materialHeading = Heading("Materialien", 270, w);
            const float materialsY = 288;
            // Water never flies, so four lines hold every material there is.
            float step = Mathf.Min(29, (h - materialsY + gap) / 4);
            for (int i = 0; i < MaterialButtons; i++)
            {
                int index = i;
                (materialButtons[i], materialLabels[i]) = Pill(root, "CourierMaterial:" + i, i % PerLine * (third + gap), materialsY + i / PerLine * step, third,
                    step - gap, 12, () => Toggle(index));
                Narrow(materialLabels[i], 26, third - 32, step - gap - 2);
                materialLabels[i].alignment = TextAlignmentOptions.MidlineLeft;
                materialIcons[i] = UiKit.Picture((RectTransform)materialButtons[i].transform, "Material", null, 7, (step - gap - 16) * .5f, 16, 16);
                materialButtons[i].gameObject.SetActive(false);
            }
        }

        /// <summary>The route as a picture: sender, line with drones, receiver; below what waits and when the next one starts.</summary>
        private void BuildRoute(float w)
        {
            var panel = ScreenKit.Panel(root, "Strecke", 0, 30, w, 110, 14).rectTransform;
            const float cell = 96, picture = 42;
            fromIcon = UiKit.Picture(panel, "Senderbild", null, 16, 6, picture, picture);
            toIcon = UiKit.Picture(panel, "Empfängerbild", null, w - 16 - picture, 6, picture, picture);
            fromName = Text(panel, "Sendername", 10, 49, cell, 16, 12, UiKit.Paper, TextRole.Caption, true);
            toName = Text(panel, "Empfängername", w - 10 - cell, 49, cell, 16, 12, UiKit.Paper, TextRole.Caption, true, TextAlignmentOptions.MidlineRight);
            float length = w - 2 * LineX;
            line = UiGauges.Flow(panel, "Flugstrecke", LineX, LineY - 2, length, 4, UiKit.Cyan, 14);
            for (int i = 0; i < MostDrones; i++)
            {
                var dot = UiKit.Box(panel, LineX, LineY, DotSize, DotSize, UiKit.Orange);
                dot.name = "Kurierpunkt";
                UiKit.Round(dot, 8);
                dots[i] = dot.gameObject.AddComponent<CourierDot>();
                dots[i].Length = length;
                dot.gameObject.SetActive(false);
            }
            distance = Text(panel, "Entfernung", 10 + cell + 4, 49, w - 2 * (14 + cell), 16, 12, UiKit.Muted, TextRole.Caption, false, TextAlignmentOptions.Center);
            waiting = Text(panel, "Wartet", 12, 72, 270, 16, 12, UiKit.Paper, TextRole.Caption);
            waitingBar = UiGauges.Stack(panel, "Wartebalken", 12, 90, 270, 14);
            ring = UiGauges.Ring(panel, "Startzeit", w - 48, 68, 36, UiKit.Orange, 4);
            countdown = Text(panel, "Startsekunden", w - 48, 77, 36, 18, 12, UiKit.Paper, TextRole.Caption, true, TextAlignmentOptions.Center);
            hostOnly = Text(panel, "Startzeithinweis", 292, 72, w - 302, 32, 12, UiKit.Muted, TextRole.Body, false, TextAlignmentOptions.MidlineRight);
        }

        private TextMeshProUGUI Heading(string name, float y, float w)
        {
            var label = Text(root, name, 2, y, w - 4, 16, 12, UiKit.Cyan, TextRole.Caption, true);
            label.characterSpacing = 2;
            return label;
        }

        /// <summary>Tile label that uses the tile almost to its edges and may shrink to caption size.</summary>
        private static void Narrow(TextMeshProUGUI label, float x, float w, float h)
        {
            UiText.Apply(label, TextRole.Caption, 12);
            label.rectTransform.anchoredPosition = new Vector2(x, -1);
            label.rectTransform.sizeDelta = new Vector2(w, h);
        }

        // ------------------------------------------------------------------ changes

        /// <summary>What this guest asked the host for a moment ago: the next click builds on it (<see cref="AskedRules"/>).</summary>
        private readonly AskedRules asked = new AskedRules();
        private int[] Config => asked.Over(target.Id, CourierRules.OrDefault(mining.Buildings.Ledger.Find(target.Id)?.Config), Time.unscaledTime);

        private void Choose(int index)
        {
            if (senderIds[index] != 0) mining.OpenDevice(DeviceTarget.Building(senderIds[index]));
        }

        private void Target(int index)
        {
            if (receiverIds[index] == 0) return;
            int id = receiverIds[index];
            Apply(CourierRules.With(Config, CourierRules.TargetField, CourierRules.Target(Config) == id ? 0 : id));
        }

        private void NextStart()
        {
            var config = Config;
            Apply(CourierRules.With(config, CourierRules.StartField, ((int)CourierRules.Start(config) + 1) % 3));
        }

        private void Threshold(int step)
        {
            var config = Config;
            // m³ in steps of 5, seconds in steps of 10.
            int unit = CourierRules.Start(config) == CourierStart.Interval ? 10 : 5;
            int value = Mathf.Clamp(CourierRules.Threshold(config) + step * unit, unit, CourierRules.MaxThreshold);
            Apply(CourierRules.With(config, CourierRules.ThresholdField, value));
        }

        private void Toggle(int index)
        {
            var config = Config;
            int mask = CourierRules.Mask(config) ^ SorterRules.Bit(materialIds[index]);
            Apply(CourierRules.With(config, CourierRules.MaskField, mask));
        }

        private void Apply(int[] config)
        {
            if (mining.Crew && mining.Crew.IsGuest) asked.Ask(target.Id, config, Time.unscaledTime);
            mining.ConfigureCourier(target.Id, config);
            window.Redraw();
        }

        // ------------------------------------------------------------------ texts

        protected override void Fill()
        {
            var ledger = mining.Buildings.Ledger;
            var building = ledger.Find(target.Id);
            if (building == null || building.Kind != BuildingKind.DroneSender) return;
            var program = mining.Elevator.Freight.Program;
            int senders = 0, number = 1;
            for (int i = 0; i < ledger.Count && senders < MaxSenders; i++)
                if (ledger[i].Kind == BuildingKind.DroneSender) senderIds[senders++] = ledger[i].Id;
            for (int i = 0; i < MaxSenders; i++)
            {
                bool shown = i < senders;
                if (!shown) senderIds[i] = 0;
                Switch(senderButtons[i], shown);
                if (!shown) continue;
                bool chosen = senderIds[i] == target.Id;
                if (chosen) number = i + 1;
                senderLabels[i].text = Localization.Format("courier.sender", i + 1);
                ScreenKit.SetActive(senderButtons[i], senderLabels[i], chosen);
                var sender = ledger.Find(senderIds[i]);
                senderStates[i].color = !CourierRules.Enabled(sender.Config) || sender.Paused ? UiKit.Steel
                    : CourierRules.Problem(ledger, sender) != null ? UiKit.Pink : UiKit.Mint;
            }
            var config = CourierRules.OrDefault(building.Config);

            int receivers = 0, goal = 0, goalMetres = 0;
            for (int i = 0; i < ledger.Count && receivers < MaxReceivers; i++)
                if (ledger[i].Kind == BuildingKind.DroneReceiver) receiverIds[receivers++] = ledger[i].Id;
            receiverHeading.text = Localization.Text(receivers > 0 ? "courier.receivers" : "device.noReceiver");
            receiverHeading.color = receivers > 0 ? UiKit.Cyan : UiKit.Selection;
            var from = mining.Buildings.PadOf(building.Id);
            for (int i = 0; i < MaxReceivers; i++)
            {
                bool shown = i < receivers;
                if (!shown) receiverIds[i] = 0;
                Switch(receiverButtons[i], shown);
                if (!shown) continue;
                var receiver = ledger.Find(receiverIds[i]);
                var to = mining.Buildings.PadOf(receiver.Id);
                int metres = from.HasValue && to.HasValue ? Mathf.RoundToInt(CourierRules.FlightLength(from.Value, to.Value)) : 0;
                bool chosen = CourierRules.Target(config) == receiver.Id;
                if (chosen) { goal = i + 1; goalMetres = metres; }
                receiverLabels[i].text = Localization.Format("fleet.receiver", i + 1, metres);
                ScreenKit.SetActive(receiverButtons[i], receiverLabels[i], chosen);
                var store = receiver.Content;
                float fill = store != null && store.Capacity > 0 ? (float)((double)store.Amount / store.Capacity) : 0;
                receiverFills[i].Set(fill);
                receiverFills[i].Shape.color = fill >= .98f ? UiKit.Selection : UiKit.Orange;
            }
            FillRoute(ledger, building, program, number, goal, goalMetres);

            startHeading.text = Localization.Text("courier.start");
            var start = CourierRules.Start(config);
            startLabel.text = Localization.Format("courier.start." + (int)start, CourierRules.Threshold(config));
            bool threshold = start != CourierStart.Full;
            Switch(lessButton, threshold);
            Switch(moreButton, threshold);
            lessLabel.text = Localization.Text("courier.less");
            moreLabel.text = Localization.Text("courier.more");

            int mask = CourierRules.Mask(config);
            materialHeading.text = Localization.Text(mask == 0 ? "courier.materialsAll" : "courier.materials");
            int used = 0;
            var materials = program.Materials;
            for (int i = 0; i < materials.Count && used < MaterialButtons; i++)
            {
                var material = materials[i].Id;
                if (!HarvestInventory.IsResource(material) || material == MaterialId.Water || SorterRules.Bit(material) == 0) continue;
                materialIds[used] = material;
                Switch(materialButtons[used], true);
                materialLabels[used].text = material.Name();
                materialIcons[used].sprite = GameIcons.Material(material);
                ScreenKit.SetActive(materialButtons[used], materialLabels[used], (mask & SorterRules.Bit(material)) != 0);
                used++;
            }
            for (int i = used; i < MaterialButtons; i++) Switch(materialButtons[i], false);
        }

        private void FillRoute(BuildingLedger ledger, Building sender, FreightProgram program, int number, int goal, int metres)
        {
            const long unit = HarvestInventory.CubicMetre;
            var config = CourierRules.OrDefault(sender.Config);
            bool routed = goal > 0;
            fromIcon.sprite = GameIcons.Build(sender.Entry.Id);
            fromName.text = Localization.Format("courier.sender", number);
            var receiver = routed ? ledger.Find(receiverIds[goal - 1]) : null;
            toIcon.sprite = receiver != null ? GameIcons.Build(receiver.Entry.Id) : IconKit.Get(Icon.StateQuestion);
            toName.text = routed ? Localization.Format("fleet.receiverName", goal) : Localization.Text("courier.noRoute");
            toName.color = routed ? UiKit.Paper : UiKit.Selection;
            distance.text = routed ? Localization.Format("unit.m", metres) : string.Empty;

            // Drones of this sender on the line: loaded ones fly out above it, empty ones home below it.
            var couriers = ledger.Couriers;
            int away = 0;
            for (int i = 0; i < couriers.Count && away < MostDrones; i++)
                if (couriers[i].Sender == sender.Id) dots[away++].Show(couriers[i]);
            for (int i = away; i < MostDrones; i++) dots[i].Show(null);
            line.Rate = away > 0 && !sender.Paused ? 1.2f : 0;
            line.Shape.color = !routed ? UiKit.Selection : away > 0 ? UiKit.Cyan : UiKit.Steel;

            long ready = CourierRules.Waiting(sender, program), load = CourierRules.Capacity(sender.Level);
            var start = CourierRules.Start(config);
            long needed = start == CourierStart.MinLoad ? System.Math.Min(load, System.Math.Max(1, CourierRules.Threshold(config)) * unit) : load;
            waiting.text = Localization.Format("fleet.waiting", ready / unit, needed / unit);
            waiting.color = ready >= needed ? UiKit.Mint : UiKit.Paper;
            // The load of the next drone, one part per material in its colour.
            int part = 0;
            double free = 1;
            for (int m = 1; sender.Content != null && m < HarvestInventory.MaterialSlots && part < UiShape.MaxParts && free > 0; m++)
            {
                var material = (MaterialId)m;
                long amount = CourierRules.Carries(program, sender.Config, material) ? sender.Content.AmountOf(material) : 0;
                if (amount <= 0) continue;
                double share = System.Math.Min(free, (double)amount / needed);
                free -= share;
                waitingBar.SetPart(part++, (float)share, IconKit.MaterialColor(material));
            }
            waitingBar.TrimParts(part);

            // The clock of an interval start runs on the host only and is not part of the network state.
            bool interval = start == CourierStart.Interval, guest = mining.Crew != null && mining.Crew.IsGuest;
            bool clock = interval && !guest && routed && !sender.Paused;
            Switch(ring, clock);
            Switch(countdown, clock);
            hostOnly.text = interval && guest ? Localization.Text("fleet.hostOnly") : string.Empty;
            if (!clock) return;
            float left = Mathf.Max(0, sender.CourierTimer - Time.time), whole = Mathf.Max(1, CourierRules.Threshold(config));
            ring.Set(left / whole);
            countdown.text = Localization.Format("unit.count", Mathf.CeilToInt(left));
        }

        private static void Switch(Component part, bool on)
        {
            if (part.gameObject.activeSelf != on) part.gameObject.SetActive(on);
        }

        /// <summary>A courier drone on the route line; follows its progress every frame without allocating.</summary>
        private sealed class CourierDot : MonoBehaviour
        {
            public float Length;
            private Courier courier;
            private RectTransform rect;
            private Image image;
            private float at;

            /// <summary>Follows <paramref name="shown"/>; null hides the dot.</summary>
            public void Show(Courier shown)
            {
                if (!rect)
                {
                    rect = (RectTransform)transform;
                    image = GetComponent<Image>();
                }
                bool other = shown != courier;
                courier = shown;
                if (gameObject.activeSelf != (shown != null)) gameObject.SetActive(shown != null);
                if (shown == null) return;
                if (other) at = Along;
                Place();
            }

            /// <summary>Place on the line, 0 = sender, 1 = receiver.</summary>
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
                bool home = courier.Phase == CourierPhase.Back;
                rect.anchoredPosition = new Vector2(LineX + at * (Length - DotSize), -(home ? LineY + 5 : LineY - 5 - DotSize));
                Color32 tone = courier.Cargo.Amount > 0 ? UiKit.Orange : UiKit.Paper;
                if (!tone.Equals((Color32)image.color)) image.color = tone;
            }
        }
    }
}
