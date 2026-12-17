using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using PlanetHarvest.Vehicles;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Vehicle orders of a workshop (part of the building window): one row per vehicle type with ownership, what it does,
    /// what the next stage brings, its open order and one button that orders it or buys the next stage. Orders and stages
    /// go through <see cref="EarthMining"/> (a guest asks the host); the buyer stands at the workshop.
    /// </summary>
    public sealed class WorkshopScreen : DevicePart
    {
        public const string PartName = "Werkstatt";
        public const float DoubleClickSeconds = .3f;

        private sealed class Card
        {
            public VehicleKind Kind;
            public TextMeshProUGUI Name, Owned, Effect, Stage, Order, ActionLabel, CancelLabel;
            public Button Action, Cancel;
            public float LastClick = -1;
        }

        private Card[] cards;

        protected override string ObjectName => PartName;
        public override GameObject First => cards[0].Action.gameObject;

        protected override void Build(float w, float h)
        {
            cards = new Card[VehicleBay.Count];
            float step = h / cards.Length;
            for (int i = 0; i < cards.Length; i++) cards[i] = MakeCard((VehicleKind)i, i * step, w, step - 4);
        }

        private Card MakeCard(VehicleKind kind, float y, float w, float h)
        {
            var result = new Card { Kind = kind };
            var box = ScreenKit.Panel(root, "Fahrzeugkarte:" + kind, 0, y, w, h, 14).rectTransform;
            const float action = 172, cancel = 78;
            float middle = w - 200 - action - 24;
            result.Name = Text(box, "Name", 14, 5, 180, 22, 16, UiKit.Paper, TextRole.Heading, true);
            result.Owned = Text(box, "Besitz", 14, 27, 180, 18, 12, UiKit.Mint, TextRole.Value);
            result.Effect = Text(box, "Werte", 200, 4, middle, 20, 12, UiKit.Muted, TextRole.Body);
            result.Stage = Text(box, "Stufe", 200, 25, middle, 22, 12, UiKit.Paper, TextRole.Body);
            result.Order = Text(box, "Auftrag", 200, 25, middle - cancel - 8, 22, 12, UiKit.Selection, TextRole.Value);
            foreach (var label in new[] { result.Effect, result.Stage, result.Order }) label.overflowMode = TextOverflowModes.Truncate;
            (result.Action, result.ActionLabel) = Pill(box, "Vehicle:" + kind, w - action - 10, (h - 36) / 2, action, 36, 13, () => Act(result));
            (result.Cancel, result.CancelLabel) = Pill(box, "VehicleCancel:" + kind, w - action - cancel - 18, (h - 30) / 2, cancel, 30, 11, () => CancelOrder(result));
            return result;
        }

        /// <summary>Order a vehicle that is not owned, or buy the next stage of an owned one; a double click acts once.</summary>
        private void Act(Card card)
        {
            if (Time.unscaledTime - card.LastClick < DoubleClickSeconds) return;
            card.LastClick = Time.unscaledTime;
            var bay = mining.Vehicles;
            if (bay.OrderOpen(card.Kind)) return;
            if (!bay.Owned(card.Kind)) mining.OrderVehicle(card.Kind);
            else if (VehicleBay.Spec(card.Kind).Upgradable) mining.UpgradeVehicleAtWorkshop(card.Kind);
            window.Redraw();
        }

        private void CancelOrder(Card card)
        {
            if (!mining.Vehicles.OrderOpen(card.Kind)) return;
            mining.CancelVehicleOrder(card.Kind);
            window.Redraw();
        }

        protected override void Fill()
        {
            var freight = mining.Elevator.Freight;
            foreach (var card in cards) Fill(card, freight);
        }

        /// <summary>
        /// Visible state of an open order (<see cref="VehicleBay.OrderStatusKey"/>): waiting for its place, being built in
        /// the bay or by the drones with the remaining seconds, or finished and waiting until the place is clear.
        /// </summary>
        private static string OrderText(VehicleBay bay, VehicleKind kind)
        {
            string key = bay.OrderStatusKey(kind);
            if (key == null) return string.Empty;
            bool running = key == "order.buildingBay" || key == "order.assembling" || key == "order.buildingBase";
            return running ? Localization.Format("order.running", Localization.Text(key), Mathf.CeilToInt(bay.OrderRemaining(kind)))
                : Localization.Text(key);
        }

        private void Fill(Card card, EarthFreight freight)
        {
            var bay = mining.Vehicles;
            var kind = card.Kind;
            var spec = VehicleBay.Spec(kind);
            bool owned = bay.Owned(kind), unlocked = VehicleBay.Unlocked(kind, freight), ordered = bay.OrderOpen(kind);
            int level = bay.Level(kind), max = spec.MaxLevel;
            card.Name.text = spec.Name;
            card.Owned.text = !owned ? Localization.Text("garage.notOwned")
                : spec.Upgradable ? Localization.Format("garage.owned", level, max) : Localization.Text("garage.ownedPlain");
            card.Effect.text = spec.Description;
            card.Order.text = ordered ? OrderText(bay, kind) : string.Empty;
            card.Cancel.gameObject.SetActive(ordered);
            card.CancelLabel.text = Localization.Text("bank.cancelOrder");
            if (owned)
            {
                if (!spec.Upgradable)
                {
                    card.Stage.text = string.Empty;
                    card.ActionLabel.text = Localization.Text("bank.owned");
                    card.Action.interactable = false;
                    return;
                }
                var block = bay.UpgradeState(kind, freight, true);
                bool maxed = block == UpgradeBlock.MaxLevel || level >= max;
                string next = maxed ? StageText(kind, level) : StageText(kind, level + 1);
                card.Stage.text = maxed ? next
                    : Localization.Format("garage.next", Localization.Format("panel.upgradeLevel", level, level + 1), next);
                card.ActionLabel.text = maxed ? Localization.Text("garage.maxed")
                    : block == UpgradeBlock.Contracts ? Localization.Format("vehicle.upgradeLocked", level + 1, spec.UpgradeContracts(level))
                    : Localization.Format("garage.upgrade", spec.UpgradePrice(level));
                card.Action.interactable = block == UpgradeBlock.Ok;
                return;
            }
            card.Stage.text = !ordered && spec.Upgradable ? StageText(kind, 1) : string.Empty;
            if (ordered)
            {
                card.ActionLabel.text = Localization.Text("vehicle.orderPending");
                card.Action.interactable = false;
                return;
            }
            card.ActionLabel.text = unlocked ? Localization.Format("garage.order", spec.Price)
                : freight.CompletedContracts < spec.RequiredContracts ? Localization.Format("garage.locked", spec.RequiredContracts)
                : Localization.Format("alien.delivered", spec.DeliveredCubicMetres, spec.DeliveredMaterial.Name());
            card.Action.interactable = unlocked && freight.Credits >= spec.Price;
        }

        /// <summary>Text of a vehicle stage ("vehicle.stage.&lt;Kind&gt;.&lt;n&gt;"); empty for unknown stages.</summary>
        private static string StageText(VehicleKind kind, int level)
        {
            string key = VehicleUpgrades.StageKey(kind, level);
            return key != null ? Localization.Text(key) : string.Empty;
        }
    }
}
