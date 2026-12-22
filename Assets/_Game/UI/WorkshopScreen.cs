using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using PlanetHarvest.Vehicles;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Vehicle orders of a workshop (part of the building window): one card per vehicle type with its symbol in a ring (the
    /// progress of an open order, closed and green once owned), level pips, what it does, what the next stage brings and
    /// one tile that orders it or buys the next stage. Orders and stages go through <see cref="EarthMining"/> (a guest asks
    /// the host); the buyer stands at the workshop.
    /// </summary>
    public sealed class WorkshopScreen : DevicePart
    {
        public const string PartName = "Werkstatt";
        public const float DoubleClickSeconds = .3f;
        private const float TextX = 56, LineY = 36, ActionWidth = 112, LevelWidth = 60, PipWidth = 8, PipStep = PipWidth + 4;

        private sealed class Card
        {
            public VehicleKind Kind;
            public TextMeshProUGUI Name, Owned, Effect, Stage, Order, ActionLabel, CancelLabel;
            public Image Picture, StageSymbol, ActionSymbol;
            public Image[] Pips;
            public Glide Ring;
            public Button Action, Cancel;
            public float LastClick = -1;
        }

        private Card[] cards;

        protected override string ObjectName => PartName;
        public override GameObject First => cards[0].Action.gameObject;

        /// <summary>Symbol of a vehicle type (workshop card, vehicle on a dock).</summary>
        internal static Icon IconOf(VehicleKind kind) => kind switch
        {
            VehicleKind.HoverBike => Icon.Bike,
            VehicleKind.DriftCollector => Icon.Collector,
            VehicleKind.CrystalCrawler => Icon.Crawler,
            VehicleKind.Leviathan => Icon.Leviathan,
            _ => VehicleBay.Spec(kind).Heavy ? Icon.Machine : Icon.Hauler
        };

        protected override void Build(float w, float h)
        {
            cards = new Card[VehicleBay.Count];
            float step = (h + 4) / cards.Length;
            for (int i = 0; i < cards.Length; i++) cards[i] = MakeCard((VehicleKind)i, i * step, w, step - 4);
        }

        private Card MakeCard(VehicleKind kind, float y, float w, float h)
        {
            var result = new Card { Kind = kind };
            var box = ScreenKit.Panel(root, "Fahrzeugkarte:" + kind, 0, y, w, h, 14).rectTransform;
            result.Ring = UiGauges.Ring(box, "Auftragsring", 7, 6, 42, UiKit.Orange, 4);
            // The baked view of the model; the flat symbol only where none was baked.
            result.Picture = UiKit.Picture(box, "Bild", GameIcons.Vehicle(kind) ?? IconKit.Get(IconOf(kind)), 11, 10, 34, 34);

            // First line: name and level pips; second: what it does; third: the next stage or the open order.
            float action = w - ActionWidth - 8, middle = action - 8 - TextX;
            int levels = VehicleBay.Spec(kind).MaxLevel;
            float pips = levels * PipStep;
            result.Name = Text(box, "Name", TextX, 3, middle - pips - 2, 18, 13, UiKit.Paper, TextRole.Caption, true);
            result.Pips = ScreenKit.Pips(box, action - 8 - pips + 4, 7, levels, PipWidth);
            result.Effect = Text(box, "Werte", TextX, 20, middle, 16, 12, UiKit.Muted, TextRole.Caption);
            result.StageSymbol = UiKit.Picture(box, "Stufensymbol", IconKit.Get(Icon.ActUpgrade), TextX, LineY + 2, 11, 11);
            result.Stage = Text(box, "Stufe", TextX + 15, LineY, action - 2 - TextX - 15, 16, 12, UiKit.Paper, TextRole.Caption);
            result.Order = Text(box, "Auftrag", TextX, LineY, action - 6 - TextX, 16, 12, UiKit.Selection, TextRole.Caption, true);
            result.Owned = Text(box, "Besitz", action, LineY, ActionWidth, 16, 12, UiKit.Mint, TextRole.Caption, false, TextAlignmentOptions.MidlineRight);

            (result.Action, result.ActionLabel) = Pill(box, "Vehicle:" + kind, action, 4, ActionWidth, 28, 12, () => Act(result));
            result.ActionSymbol = UiKit.Picture((RectTransform)result.Action.transform, "Symbol", null, 8, 7, 14, 14);
            UiText.Apply(result.ActionLabel, TextRole.Caption, 12);
            result.ActionLabel.rectTransform.anchoredPosition = new Vector2(25, -1);
            result.ActionLabel.rectTransform.sizeDelta = new Vector2(ActionWidth - 30, 26);
            (result.Cancel, result.CancelLabel) = Pill(box, "VehicleCancel:" + kind, action, 33, ActionWidth, h - 35, 12, () => CancelOrder(result));
            UiText.Apply(result.CancelLabel, TextRole.Caption, 12);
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
            card.Effect.text = spec.Description;
            card.Picture.color = owned || ordered || unlocked ? Color.white : (Color)UiKit.Steel;

            // The ring: progress of the order, ochre when the finished vehicle waits for room, green once it is owned.
            bool waits = ordered && bay.OrderWaiting(kind);
            card.Ring.Set(owned ? 1 : ordered ? bay.OrderProgress(kind) : 0);
            card.Ring.Shape.color = owned ? UiKit.Mint : waits ? UiKit.Selection : UiKit.Orange;
            foreach (var pip in card.Pips) if (pip.gameObject.activeSelf != owned) pip.gameObject.SetActive(owned);
            ScreenKit.SetPips(card.Pips, level);

            card.Owned.text = ordered ? string.Empty : !owned ? Localization.Text("garage.notOwned")
                : spec.Upgradable ? Localization.Format("fleet.level", level, max) : Localization.Text("garage.ownedPlain");
            card.Owned.color = owned ? UiKit.Mint : UiKit.Muted;
            // The level is short: the next stage gets the room beside it.
            float right = root.sizeDelta.x - 8, ownedWidth = owned && spec.Upgradable ? LevelWidth : ActionWidth;
            card.Owned.rectTransform.anchoredPosition = new Vector2(right - ownedWidth, -LineY);
            card.Owned.rectTransform.sizeDelta = new Vector2(ownedWidth, 16);
            card.Stage.rectTransform.sizeDelta = new Vector2(right - ownedWidth - 2 - TextX - 15, 16);
            card.Order.text = ordered ? OrderText(bay, kind) : string.Empty;
            if (card.Cancel.gameObject.activeSelf != ordered) card.Cancel.gameObject.SetActive(ordered);
            card.CancelLabel.text = Localization.Text("bank.cancelOrder");

            bool maxed = owned && level >= max;
            string stage = ordered || !spec.Upgradable ? string.Empty : StageText(kind, maxed ? level : owned ? level + 1 : 1);
            card.Stage.text = stage;
            card.Stage.color = maxed ? UiKit.Muted : UiKit.Paper;
            bool staged = stage.Length > 0;
            if (card.StageSymbol.gameObject.activeSelf != staged) card.StageSymbol.gameObject.SetActive(staged);
            card.StageSymbol.sprite = IconKit.Get(maxed ? Icon.StateTick : Icon.ActUpgrade);

            if (ordered)
            {
                SetAction(card, waits ? Icon.StateTriangle : Icon.StateHourglass, Localization.Text(waits ? "fleet.orderWaits" : "fleet.orderRuns"), false);
                return;
            }
            if (owned)
            {
                if (!spec.Upgradable)
                {
                    SetAction(card, Icon.StateTick, Localization.Text("garage.ownedPlain"), false);
                    return;
                }
                var block = bay.UpgradeState(kind, freight, true);
                if (maxed || block == UpgradeBlock.MaxLevel) SetAction(card, Icon.StateTick, Localization.Text("fleet.maxed"), false);
                else if (block == UpgradeBlock.Contracts)
                    SetAction(card, Icon.Lock, Localization.Format("fleet.contract", spec.UpgradeContracts(level)), false);
                else SetPrice(card, Icon.ActUpgrade, spec.UpgradePrice(level), block == UpgradeBlock.Ok, freight);
                return;
            }
            if (unlocked) SetPrice(card, Icon.ActBuild, spec.Price, freight.Credits >= spec.Price, freight);
            else if (freight.CompletedContracts < spec.RequiredContracts)
                SetAction(card, Icon.Lock, Localization.Format("fleet.contract", spec.RequiredContracts), false);
            else
            {
                // Locked by a delivery: the amount fits the tile, the line below says of what.
                SetAction(card, Icon.Lock, Localization.Format("unit.m3", spec.DeliveredCubicMetres), false);
                card.Stage.text = Localization.Format("alien.delivered", spec.DeliveredCubicMetres, spec.DeliveredMaterial.Name());
                card.Stage.color = UiKit.Selection;
                card.StageSymbol.sprite = IconKit.Get(Icon.StateTriangle);
                if (!card.StageSymbol.gameObject.activeSelf) card.StageSymbol.gameObject.SetActive(true);
            }
        }

        /// <summary>Price tile; a price above the balance is red.</summary>
        private static void SetPrice(Card card, Icon icon, int price, bool usable, EarthFreight freight)
        {
            SetAction(card, icon, Localization.Format("fleet.price", price), usable);
            if (freight.Credits < price) card.ActionLabel.color = UiKit.Pink;
        }

        private static void SetAction(Card card, Icon icon, string text, bool usable)
        {
            card.ActionSymbol.sprite = IconKit.Get(icon);
            card.ActionLabel.text = text;
            card.ActionLabel.color = usable ? UiKit.Paper : UiKit.Muted;
            card.Action.interactable = usable;
        }

        /// <summary>Text of a vehicle stage ("vehicle.stage.&lt;Kind&gt;.&lt;n&gt;"); empty for unknown stages.</summary>
        private static string StageText(VehicleKind kind, int level)
        {
            string key = VehicleUpgrades.StageKey(kind, level);
            return key != null ? Localization.Text(key) : string.Empty;
        }
    }
}
