using PlanetHarvest.Buildings;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Drone routes (FieldMenu.Courier, ENTSCHEIDUNGEN.md #240). E at a drone sender opens it at that sender; the button
    /// "Drohnenrouten" in the elevator's shipping terminal opens it with every sender. Left: the senders (state, waiting
    /// load, drones away). Right: the chosen sender's settings: on/off, receiver, start rule with its threshold, the
    /// materials it sends (none chosen = all). Every change goes through
    /// <see cref="EarthMining.ConfigureCourier(int, int[])"/> (a guest sends "building_courier"). Esc/B close it. Texts are
    /// rebuilt only when the buildings, their content, the drones or the language changed.
    /// </summary>
    public sealed class CourierScreen : MonoBehaviour
    {
        public const string ObjectName = "Drohnenrouten";
        public const int MaxSenders = CourierRules.SenderLimit, MaxReceivers = CourierRules.ReceiverLimit;
        public const int MaterialButtons = HarvestInventory.MaterialSlots - 1;
        private const float Width = 1120, Height = 680, ListWidth = 330;

        private EarthMining mining;
        private RectTransform veil, card;
        private TextMeshProUGUI title, footer, detailTitle, detailState, receiverHeading, startHeading, materialHeading, emptyHint;
        private readonly Button[] senderButtons = new Button[MaxSenders];
        private readonly TextMeshProUGUI[] senderLabels = new TextMeshProUGUI[MaxSenders];
        private readonly int[] senderIds = new int[MaxSenders];
        private readonly Button[] receiverButtons = new Button[MaxReceivers];
        private readonly TextMeshProUGUI[] receiverLabels = new TextMeshProUGUI[MaxReceivers];
        private readonly int[] receiverIds = new int[MaxReceivers];
        private readonly Button[] materialButtons = new Button[MaterialButtons];
        private readonly TextMeshProUGUI[] materialLabels = new TextMeshProUGUI[MaterialButtons];
        private readonly MaterialId[] materialIds = new MaterialId[MaterialButtons];
        private Button enabledButton, startButton, lessButton, moreButton;
        private TextMeshProUGUI enabledLabel, startLabel, lessLabel, moreLabel;
        private RectTransform detail;
        private bool open, pending, subscribed;
        private int shownSignature = int.MinValue;

        /// <summary>Building id of the sender shown (0 = none).</summary>
        public int Sender { get; private set; }

        /// <summary>Whether the screen was opened from the elevator (every sender) rather than at one sender.</summary>
        public bool FromElevator { get; private set; }

        public void Initialize(EarthMining owner, RectTransform screen)
        {
            mining = owner;
            veil = ScreenKit.Veil(screen, ObjectName, out card, new Vector2(Width, Height));
            var background = card.gameObject.AddComponent<Image>();
            background.color = UiKit.Deep;
            background.raycastTarget = true;
            UiKit.Round(background, 30);
            ScreenKit.Rim(background, new Color32(255, 160, 70, 110), 3);
            title = UiKit.Label(card, UiKit.Font, 28, 14, 700, 36, 30, UiKit.Paper, TextRole.Title, true);
            title.name = "Titel";

            var list = ScreenKit.Panel(card, "Sender", 20, 70, ListWidth, Height - 130, 16);
            for (int i = 0; i < MaxSenders; i++)
            {
                int index = i;
                (senderButtons[i], senderLabels[i]) = ScreenKit.Pill(list.rectTransform, 12, 12 + i * 78, ListWidth - 24, 70, 13, () => Choose(index));
                senderButtons[i].name = "CourierSender:" + i;
                senderLabels[i].alignment = TextAlignmentOptions.MidlineLeft;
            }
            emptyHint = UiKit.Label(list.rectTransform, UiKit.Font, 16, 16, ListWidth - 32, 120, 14, UiKit.Muted, TextRole.Body, false,
                TextAlignmentOptions.TopLeft);

            float right = 20 + ListWidth + 16, side = Width - right - 20;
            var panel = ScreenKit.Panel(card, "Einstellungen", right, 70, side, Height - 130, 16);
            detail = panel.rectTransform;
            detailTitle = UiKit.Label(detail, UiKit.Font, 18, 10, side - 220, 28, 20, UiKit.Paper, TextRole.Heading, true);
            detailState = UiKit.Label(detail, UiKit.Font, 18, 40, side - 36, 44, 13, UiKit.Mint, TextRole.Value, false, TextAlignmentOptions.TopLeft);
            (enabledButton, enabledLabel) = ScreenKit.Pill(detail, side - 190, 10, 170, 30, 13, ToggleEnabled);
            enabledButton.name = "CourierEnabled";

            receiverHeading = UiKit.Label(detail, UiKit.Font, 18, 92, side - 36, 22, 14, UiKit.Cyan, TextRole.Heading, true);
            const float receiverW = 230, receiverH = 30, gap = 6;
            for (int i = 0; i < MaxReceivers; i++)
            {
                int index = i;
                (receiverButtons[i], receiverLabels[i]) = ScreenKit.Pill(detail, 18 + (i % 3) * (receiverW + gap), 118 + (i / 3) * (receiverH + gap),
                    receiverW, receiverH, 12, () => Target(index));
                receiverButtons[i].name = "CourierReceiver:" + i;
            }

            startHeading = UiKit.Label(detail, UiKit.Font, 18, 196, side - 36, 22, 14, UiKit.Cyan, TextRole.Heading, true);
            (startButton, startLabel) = ScreenKit.Pill(detail, 18, 222, 260, 30, 13, NextStart);
            startButton.name = "CourierStart";
            (lessButton, lessLabel) = ScreenKit.Pill(detail, 290, 222, 110, 30, 13, () => Threshold(-1));
            lessButton.name = "CourierLess";
            (moreButton, moreLabel) = ScreenKit.Pill(detail, 406, 222, 110, 30, 13, () => Threshold(1));
            moreButton.name = "CourierMore";

            materialHeading = UiKit.Label(detail, UiKit.Font, 18, 272, side - 36, 22, 14, UiKit.Cyan, TextRole.Heading, true);
            const float materialW = 140, materialH = 30;
            int perLine = 5;
            for (int i = 0; i < MaterialButtons; i++)
            {
                int index = i;
                (materialButtons[i], materialLabels[i]) = ScreenKit.Pill(detail, 18 + (i % perLine) * (materialW + gap),
                    298 + (i / perLine) * (materialH + gap), materialW, materialH, 12, () => Toggle(index));
                materialButtons[i].name = "CourierMaterial:" + i;
                materialButtons[i].gameObject.SetActive(false);
            }
            footer = ScreenKit.KeyHint(card, 28, Height - 44, Width - 56, TextAlignmentOptions.Midline);
            footer.name = "Fußzeile";
            veil.gameObject.SetActive(false);
            Subscribe();
        }

        private void Subscribe()
        {
            if (subscribed || !mining || !mining.Buildings) return;
            mining.Buildings.CourierOpened += OnOpened;
            subscribed = true;
        }

        private void OnDestroy()
        {
            if (subscribed && mining && mining.Buildings) mining.Buildings.CourierOpened -= OnOpened;
        }

        /// <summary>At a sender (its id) or from the elevator (0: every sender, the first one chosen).</summary>
        private void OnOpened(int id)
        {
            FromElevator = id == 0;
            Sender = id;
            pending = true;
        }

        // ------------------------------------------------------------------ changes

        private BuildingLedger Ledger => mining && mining.Buildings ? mining.Buildings.Ledger : null;

        private Building Current
        {
            get
            {
                var building = Ledger?.Find(Sender);
                return building != null && building.Kind == BuildingKind.DroneSender ? building : null;
            }
        }

        private int[] Config => CourierRules.OrDefault(Current?.Config);

        private void Choose(int index)
        {
            if (index < 0 || index >= MaxSenders || senderIds[index] == 0) return;
            Sender = senderIds[index];
            shownSignature = int.MinValue;
        }

        private void ToggleEnabled() => Apply(CourierRules.With(Config, CourierRules.EnabledField, CourierRules.Enabled(Config) ? 0 : 1));

        private void Target(int index)
        {
            if (index < 0 || index >= MaxReceivers || receiverIds[index] == 0) return;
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
            if (config == null || Current == null) return;
            mining.ConfigureCourier(Sender, config);
            shownSignature = int.MinValue;
        }

        // ------------------------------------------------------------------ frame

        private void Update()
        {
            if (!mining) return;
            Subscribe();
            if (pending)
            {
                pending = false;
                if (mining.Menu == FieldMenu.Closed || mining.Menu == FieldMenu.Shipping) mining.OpenMenu(FieldMenu.Courier);
            }
            bool wanted = mining.Menu == FieldMenu.Courier;
            // Opened at a sender that was then taken down.
            if (wanted && !FromElevator && Current == null) { mining.CloseMenu(); wanted = false; }
            if (wanted != open)
            {
                open = wanted;
                veil.gameObject.SetActive(open);
                shownSignature = int.MinValue;
                if (open)
                {
                    veil.SetAsLastSibling();
                    Refresh();
                    if (EventSystem.current) EventSystem.current.SetSelectedGameObject(enabledButton.gameObject);
                }
            }
            if (!open) return;
            if (Signature() != shownSignature) Refresh();
        }

        private int Signature()
        {
            unchecked
            {
                var ledger = Ledger;
                int hash = Localization.Revision * 31 + Sender;
                hash = hash * 31 + (ledger != null ? ledger.Revision : 0);
                hash = hash * 31 + (ledger != null ? ledger.ContentRevision : 0);
                return hash;
            }
        }

        private void Refresh()
        {
            shownSignature = Signature();
            var ledger = Ledger;
            if (ledger == null) return;
            var program = mining.Elevator.Freight.Program;
            title.text = Localization.Text("courier.title");
            footer.text = UiText.Keys(Localization.Text("courier.footer"));
            // Senders (the one opened at first; from the elevator the first one when none is chosen).
            int senders = 0;
            for (int i = 0; i < ledger.Count && senders < MaxSenders; i++)
                if (ledger[i].Kind == BuildingKind.DroneSender) senderIds[senders++] = ledger[i].Id;
            for (int i = senders; i < MaxSenders; i++) senderIds[i] = 0;
            if (Current == null && senders > 0) Sender = senderIds[0];
            for (int i = 0; i < MaxSenders; i++)
            {
                bool shown = senderIds[i] != 0;
                senderButtons[i].gameObject.SetActive(shown);
                if (!shown) continue;
                var sender = ledger.Find(senderIds[i]);
                senderLabels[i].text = SenderLine(ledger, sender, program, i);
                ScreenKit.SetActive(senderButtons[i], senderLabels[i], sender.Id == Sender);
            }
            emptyHint.gameObject.SetActive(senders == 0);
            emptyHint.text = Localization.Text("courier.none");
            var building = Current;
            detail.gameObject.SetActive(building != null);
            if (building == null) return;
            var config = CourierRules.OrDefault(building.Config);
            detailTitle.text = Localization.Format("courier.sender", IndexOf(building.Id) + 1);
            string problem = CourierRules.Problem(ledger, building);
            detailState.text = Localization.Format("courier.state", CourierRules.Waiting(building, program) / HarvestInventory.CubicMetre,
                    CourierRules.Away(ledger.Couriers, building.Id), CourierRules.DronesOf(building.Level),
                    CourierRules.LoadOf(building.Level)) +
                (problem != null ? "\n" + Localization.Text(problem) : string.Empty);
            enabledLabel.text = Localization.Text(CourierRules.Enabled(config) ? "courier.on" : "courier.off");
            ScreenKit.SetActive(enabledButton, enabledLabel, CourierRules.Enabled(config));

            receiverHeading.text = Localization.Text("courier.receivers");
            int receivers = 0;
            for (int i = 0; i < ledger.Count && receivers < MaxReceivers; i++)
                if (ledger[i].Kind == BuildingKind.DroneReceiver) receiverIds[receivers++] = ledger[i].Id;
            for (int i = receivers; i < MaxReceivers; i++) receiverIds[i] = 0;
            var from = mining.Buildings.PadOf(building.Id);
            for (int i = 0; i < MaxReceivers; i++)
            {
                bool shown = receiverIds[i] != 0;
                receiverButtons[i].gameObject.SetActive(shown);
                if (!shown) continue;
                var receiver = ledger.Find(receiverIds[i]);
                var to = mining.Buildings.PadOf(receiver.Id);
                int metres = from.HasValue && to.HasValue ? Mathf.RoundToInt(CourierRules.FlightLength(from.Value, to.Value)) : 0;
                receiverLabels[i].text = Localization.Format("courier.receiver", i + 1, metres,
                    receiver.Content != null ? receiver.Content.Free / HarvestInventory.CubicMetre : 0);
                ScreenKit.SetActive(receiverButtons[i], receiverLabels[i], CourierRules.Target(config) == receiver.Id);
            }

            startHeading.text = Localization.Text("courier.start");
            var start = CourierRules.Start(config);
            startLabel.text = Localization.Format("courier.start." + (int)start, CourierRules.Threshold(config));
            bool threshold = start != CourierStart.Full;
            lessButton.gameObject.SetActive(threshold);
            moreButton.gameObject.SetActive(threshold);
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
                materialButtons[used].gameObject.SetActive(true);
                materialLabels[used].text = material.Name();
                ScreenKit.SetActive(materialButtons[used], materialLabels[used], (mask & SorterRules.Bit(material)) != 0);
                used++;
            }
            for (int i = used; i < MaterialButtons; i++) materialButtons[i].gameObject.SetActive(false);
        }

        private string SenderLine(BuildingLedger ledger, Building sender, FreightProgram program, int index)
        {
            int target = CourierRules.Target(sender.Config);
            int receiver = 0;
            for (int i = 0, n = 0; i < ledger.Count; i++)
                if (ledger[i].Kind == BuildingKind.DroneReceiver && (++n > 0) && ledger[i].Id == target) receiver = n;
            string route = receiver > 0 ? Localization.Format("courier.route", receiver) : Localization.Text("courier.noRoute");
            if (!CourierRules.Enabled(sender.Config)) route = Localization.Text("courier.off");
            return Localization.Format("courier.senderLine", index + 1, route, CourierRules.Waiting(sender, program) / HarvestInventory.CubicMetre,
                CourierRules.Away(ledger.Couriers, sender.Id));
        }

        private int IndexOf(int id)
        {
            for (int i = 0; i < MaxSenders; i++) if (senderIds[i] == id) return i;
            return 0;
        }
    }
}
