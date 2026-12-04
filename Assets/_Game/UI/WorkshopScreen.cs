using PlanetHarvest.Mining;
using PlanetHarvest.Vehicles;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Screen of a vehicle workshop building (FieldMenu.Garage, plan §4.1): E at the workshop's operating side opens it
    /// (<see cref="Buildings.BuildingRegistry.WorkshopOpened"/>). One card per vehicle type: ownership and level, what it
    /// does, the next stage "before → after", price or the reason it is locked, an open build order with its remaining
    /// time or "exit blocked", cancel (100 % refund) and for heavy vehicles the delivery field. Buying goes through
    /// <see cref="EarthMining.OrderVehicle(VehicleKind)"/> (charged at once, delivered after the build time, a guest sends
    /// <c>workshop_order</c>), stages through <see cref="EarthMining.UpgradeVehicleAtWorkshop"/>. Esc/B close it.
    /// Names follow Docs/QA/Testvertrag.md: veil "Werkstatt", buttons "Vehicle:&lt;VehicleKind&gt;" (buy or upgrade),
    /// "VehicleCancel:&lt;VehicleKind&gt;" and "VehicleSite:&lt;VehicleKind&gt;". The station bank keeps its own garage tab.
    /// </summary>
    public sealed class WorkshopScreen : MonoBehaviour
    {
        public const string ObjectName = "Werkstatt";
        private const float Width = 1180, Height = 640, Columns = 4, CardWidth = 276, CardHeight = 236, Gap = 12, GridY = 72;
        /// <summary>A second click on the same card within this time is a double click and is ignored.</summary>
        public const float DoubleClickSeconds = .3f;

        private sealed class Card
        {
            public VehicleKind Kind;
            public Button Action, Cancel, Site;
            public TextMeshProUGUI Name, Owned, Effect, Stage, Order, ActionLabel, CancelLabel, SiteLabel;
            public float LastClick = -10;
        }

        private EarthMining mining;
        private RectTransform veil, card;
        private Card[] cards;
        private TextMeshProUGUI title, wallet, footer;
        private bool open, pending, subscribed;
        private int shownSignature = int.MinValue;

        /// <summary>Building id of the workshop the screen was opened at (0 = none).</summary>
        public int Workshop { get; private set; }

        public void Initialize(EarthMining owner, RectTransform screen)
        {
            mining = owner;
            veil = ScreenKit.Veil(screen, ObjectName, out card, new Vector2(Width, Height));
            var background = card.gameObject.AddComponent<Image>();
            background.color = UiKit.Deep;
            background.raycastTarget = true;
            UiKit.Round(background, 30);
            ScreenKit.Rim(background, new Color32(58, 224, 255, 110), 3);
            title = UiKit.Label(card, UiKit.Font, 28, 14, 560, 36, 30, UiKit.Paper, TextRole.Title, true);
            title.name = "Titel";
            wallet = UiKit.Label(card, UiKit.Font, Width - 400, 16, 370, 36, 22, UiKit.Selection, TextRole.Value, true,
                TextAlignmentOptions.MidlineRight);
            wallet.name = "Guthaben";
            cards = new Card[VehicleBay.Count];
            float left = (Width - Columns * CardWidth - (Columns - 1) * Gap) / 2;
            for (int i = 0; i < cards.Length; i++)
                cards[i] = MakeCard((VehicleKind)i, left + i % (int)Columns * (CardWidth + Gap), GridY + i / (int)Columns * (CardHeight + Gap));
            footer = ScreenKit.KeyHint(card, 28, Height - 36, Width - 56, TextAlignmentOptions.Midline);
            footer.name = "Fußzeile";
            Subscribe();
        }

        private Card MakeCard(VehicleKind kind, float x, float y)
        {
            var result = new Card { Kind = kind };
            var panel = ScreenKit.Panel(card, "Fahrzeugkarte:" + kind, x, y, CardWidth, CardHeight, 18);
            var box = panel.rectTransform;
            result.Name = Text(box, "Name", 14, 8, CardWidth - 28, 24, 18, UiKit.Paper, TextRole.Heading, true);
            result.Owned = Text(box, "Besitz", 14, 32, CardWidth - 28, 18, 13, UiKit.Mint, TextRole.Value, false);
            result.Effect = Text(box, "Werte", 14, 52, CardWidth - 28, 48, 12, UiKit.Muted, TextRole.Body, false);
            result.Effect.alignment = TextAlignmentOptions.TopLeft;
            result.Stage = Text(box, "Stufe", 14, 102, CardWidth - 28, 40, 12, UiKit.Paper, TextRole.Body, false);
            result.Stage.alignment = TextAlignmentOptions.TopLeft;
            result.Order = Text(box, "Auftrag", 14, 144, CardWidth - 28, 18, 12, UiKit.Selection, TextRole.Value, false);
            (result.Action, result.ActionLabel) = ScreenKit.Pill(box, 12, 172, 160, 44, 13, () => Act(result));
            result.Action.name = "Vehicle:" + kind;
            (result.Cancel, result.CancelLabel) = ScreenKit.Pill(box, 180, 172, 84, 44, 12, () => CancelOrder(result));
            result.Cancel.name = "VehicleCancel:" + kind;
            (result.Site, result.SiteLabel) = ScreenKit.Pill(box, 180, 172, 84, 44, 12, () => ChooseSite(result));
            result.Site.name = "VehicleSite:" + kind;
            return result;
        }

        private static TextMeshProUGUI Text(RectTransform parent, string name, float x, float y, float w, float h, int size,
            Color color, TextRole role, bool bold)
        {
            var label = UiKit.Label(parent, UiKit.Font, x, y, w, h, size, color, role, bold);
            label.name = name;
            return label;
        }

        private void Subscribe()
        {
            if (subscribed || !mining || !mining.Buildings) return;
            mining.Buildings.WorkshopOpened += OnWorkshopOpened;
            subscribed = true;
        }

        private void OnDestroy()
        {
            if (subscribed && mining && mining.Buildings) mining.Buildings.WorkshopOpened -= OnWorkshopOpened;
        }

        /// <summary>E at a workshop: the screen opens with this frame's UI pass (after the player's own update).</summary>
        private void OnWorkshopOpened(int id)
        {
            Workshop = id;
            pending = true;
        }

        // ------------------------------------------------------------------ actions

        /// <summary>Main button: order a vehicle that is not owned, or buy the next stage of an owned one.</summary>
        private void Act(Card card)
        {
            if (!mining || mining.Menu != FieldMenu.Garage) return;
            if (Time.unscaledTime - card.LastClick < DoubleClickSeconds) return;
            card.LastClick = Time.unscaledTime;
            var bay = mining.Vehicles;
            if (bay.OrderOpen(card.Kind)) return;
            if (bay.Owned(card.Kind))
            {
                if (VehicleBay.Spec(card.Kind).Upgradable) mining.UpgradeVehicleAtWorkshop(card.Kind);
            }
            else mining.OrderVehicle(card.Kind);
            shownSignature = int.MinValue;
        }

        private void CancelOrder(Card card)
        {
            if (!mining || mining.Menu != FieldMenu.Garage || !mining.Vehicles.OrderOpen(card.Kind)) return;
            mining.CancelVehicleOrder(card.Kind);
            shownSignature = int.MinValue;
        }

        /// <summary>Heavy vehicles: the screen closes and the build mode places the delivery field next to the workshop.</summary>
        private void ChooseSite(Card card)
        {
            if (!mining || mining.Menu != FieldMenu.Garage) return;
            mining.CloseMenu();
            mining.Planner.SelectDelivery(card.Kind);
        }

        // ------------------------------------------------------------------ frame

        private void Update()
        {
            if (!mining) return;
            Subscribe();
            if (pending)
            {
                pending = false;
                if (mining.Menu == FieldMenu.Closed) mining.OpenMenu(FieldMenu.Garage);
            }
            bool wanted = mining.Menu == FieldMenu.Garage;
            if (wanted != open)
            {
                open = wanted;
                veil.gameObject.SetActive(open);
                shownSignature = int.MinValue;
                if (open)
                {
                    veil.SetAsLastSibling();
                    Refresh();
                    var events = EventSystem.current;
                    if (events) events.SetSelectedGameObject(cards[0].Action.gameObject);
                }
            }
            if (!open) return;
            if (Signature() != shownSignature) Refresh();
            var current = EventSystem.current;
            if (current && !current.currentSelectedGameObject) current.SetSelectedGameObject(cards[0].Action.gameObject);
        }

        /// <summary>Balance, contracts, vehicle state, open orders (in tenths of a second) and language. No allocation.</summary>
        private int Signature()
        {
            unchecked
            {
                var freight = mining.Elevator.Freight;
                var bay = mining.Vehicles;
                int hash = (int)freight.Credits;
                hash = hash * 31 + (int)(freight.Credits >> 32);
                hash = hash * 31 + freight.CompletedContracts;
                hash = hash * 31 + bay.Revision;
                for (int i = 0; i < VehicleBay.Count; i++)
                {
                    var kind = (VehicleKind)i;
                    hash = hash * 31 + (int)bay.OrderState(kind) * 1000 + Mathf.CeilToInt(bay.OrderRemaining(kind) * 10);
                }
                hash = hash * 31 + Localization.Revision;
                return hash;
            }
        }

        private void Refresh()
        {
            shownSignature = Signature();
            var freight = mining.Elevator.Freight;
            title.text = Localization.Text("garage.title");
            wallet.text = Localization.Format("panel.wallet", freight.Credits);
            footer.text = UiText.Keys(Localization.Text("garage.footer"));
            foreach (var entry in cards) Fill(entry, freight);
        }

        private void Fill(Card card, Progression.EarthFreight freight)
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
            card.Order.text = !ordered ? string.Empty
                : bay.OrderWaiting(kind) ? Localization.Format("vehicle.exitBlocked", spec.Name)
                : Localization.Format("vehicle.building", bay.OrderRemaining(kind).ToString("0.0"));
            card.Cancel.gameObject.SetActive(ordered);
            card.CancelLabel.text = Localization.Text("bank.cancelOrder");
            card.Site.gameObject.SetActive(!ordered && spec.Heavy);
            card.SiteLabel.text = Localization.Text("garage.delivery");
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
            card.Stage.text = spec.Upgradable ? StageText(kind, 1) : string.Empty;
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
