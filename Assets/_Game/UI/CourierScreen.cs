using PlanetHarvest.Buildings;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Drone routes of a sender (part of the building window, ENTSCHEIDUNGEN.md #240): every sender as a tile (choosing one
    /// turns the window to it), the receiver with its distance and room, when a drone starts, and the materials it takes.
    /// Every change goes through <see cref="EarthMining.ConfigureCourier(int, int[])"/> (a guest asks the host). On/off is
    /// the window's own switch.
    /// </summary>
    public sealed class CourierScreen : DevicePart
    {
        public const string PartName = "Drohnenrouten";
        public const int MaxSenders = CourierRules.SenderLimit, MaxReceivers = CourierRules.ReceiverLimit;
        public const int MaterialButtons = HarvestInventory.MaterialSlots - 1;

        private TextMeshProUGUI senderHeading, receiverHeading, startHeading, materialHeading;
        private readonly Button[] senderButtons = new Button[MaxSenders];
        private readonly TextMeshProUGUI[] senderLabels = new TextMeshProUGUI[MaxSenders];
        private readonly int[] senderIds = new int[MaxSenders];
        private readonly Button[] receiverButtons = new Button[MaxReceivers];
        private readonly TextMeshProUGUI[] receiverLabels = new TextMeshProUGUI[MaxReceivers];
        private readonly int[] receiverIds = new int[MaxReceivers];
        private readonly Button[] materialButtons = new Button[MaterialButtons];
        private readonly TextMeshProUGUI[] materialLabels = new TextMeshProUGUI[MaterialButtons];
        private readonly MaterialId[] materialIds = new MaterialId[MaterialButtons];
        private Button lessButton, moreButton, startButton;
        private TextMeshProUGUI startLabel, lessLabel, moreLabel;

        protected override string ObjectName => PartName;
        public override GameObject First => receiverButtons[0].gameObject.activeSelf ? receiverButtons[0].gameObject : startButton.gameObject;

        protected override void Build(float w, float h)
        {
            const float gap = 6;
            float third = (w - 2 * gap) / 3;
            senderHeading = Text(root, "Sender", 4, 0, w, 20, 13, UiKit.Cyan, TextRole.Heading, true);
            for (int i = 0; i < MaxSenders; i++)
            {
                int index = i;
                (senderButtons[i], senderLabels[i]) = Pill(root, "CourierSender:" + i, i % 3 * (third + gap), 22 + i / 3 * 46, third, 40, 11, () => Choose(index));
                senderLabels[i].alignment = TextAlignmentOptions.MidlineLeft;
            }
            receiverHeading = Text(root, "Empfänger", 4, 118, w, 20, 13, UiKit.Cyan, TextRole.Heading, true);
            for (int i = 0; i < MaxReceivers; i++)
            {
                int index = i;
                (receiverButtons[i], receiverLabels[i]) = Pill(root, "CourierReceiver:" + i, i % 3 * (third + gap), 140 + i / 3 * 36, third, 30, 12, () => Target(index));
            }
            startHeading = Text(root, "Start", 4, 218, w, 20, 13, UiKit.Cyan, TextRole.Heading, true);
            (startButton, startLabel) = Pill(root, "CourierStart", 0, 240, 260, 30, 13, NextStart);
            (lessButton, lessLabel) = Pill(root, "CourierLess", 268, 240, 100, 30, 13, () => Threshold(-1));
            (moreButton, moreLabel) = Pill(root, "CourierMore", 374, 240, 100, 30, 13, () => Threshold(1));
            materialHeading = Text(root, "Materialien", 4, 282, w, 20, 13, UiKit.Cyan, TextRole.Heading, true);
            const int perLine = 5;
            float width = (w - (perLine - 1) * gap) / perLine;
            for (int i = 0; i < MaterialButtons; i++)
            {
                int index = i;
                (materialButtons[i], materialLabels[i]) = Pill(root, "CourierMaterial:" + i, i % perLine * (width + gap), 304 + i / perLine * 34, width, 28, 12,
                    () => Toggle(index));
                materialButtons[i].gameObject.SetActive(false);
            }
        }

        // ------------------------------------------------------------------ changes

        private int[] Config => CourierRules.OrDefault(mining.Buildings.Ledger.Find(target.Id)?.Config);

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
            senderHeading.text = Localization.Text("courier.title");
            int senders = 0;
            for (int i = 0; i < ledger.Count && senders < MaxSenders; i++)
                if (ledger[i].Kind == BuildingKind.DroneSender) senderIds[senders++] = ledger[i].Id;
            for (int i = 0; i < MaxSenders; i++)
            {
                bool shown = i < senders;
                if (!shown) senderIds[i] = 0;
                senderButtons[i].gameObject.SetActive(shown);
                if (!shown) continue;
                senderLabels[i].text = SenderLine(ledger, ledger.Find(senderIds[i]), program, i);
                ScreenKit.SetActive(senderButtons[i], senderLabels[i], senderIds[i] == target.Id);
            }
            var config = CourierRules.OrDefault(building.Config);

            receiverHeading.text = Localization.Text("courier.receivers");
            int receivers = 0;
            for (int i = 0; i < ledger.Count && receivers < MaxReceivers; i++)
                if (ledger[i].Kind == BuildingKind.DroneReceiver) receiverIds[receivers++] = ledger[i].Id;
            if (receivers == 0) receiverHeading.text += "  ·  " + Localization.Text("device.noReceiver");
            var from = mining.Buildings.PadOf(building.Id);
            for (int i = 0; i < MaxReceivers; i++)
            {
                bool shown = i < receivers;
                if (!shown) receiverIds[i] = 0;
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
    }
}
