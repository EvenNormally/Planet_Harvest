using System.Collections.Generic;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using PlanetHarvest.Vehicles;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Vehicle orders of a workshop (part of the building window): on the glass one card per vehicle type with its large
    /// picture, what it does and what its next stage brings; below that the price as a digital value beside the key that
    /// orders it. An open order shows its progress as a bar across the card and a key that cancels it, an owned vehicle its
    /// level. Orders go through <see cref="EarthMining"/> (a guest asks the host); the buyer stands at the workshop. Stages
    /// are sold in the upgrade room of the station: an owned vehicle names that place.
    /// </summary>
    public sealed class WorkshopScreen : DevicePart
    {
        public const string PartName = "Werkstatt", PinPrefix = "VehiclePin:";
        public const float DoubleClickSeconds = .3f;
        private const int Columns = 2;
        private const float Width = 608, Height = 452, CardHeight = 148, CardGap = 8, Edge = 10;
        private const float LineY = 68, BarY = 100, KeyY = 110, KeyHeight = 32, OrderWidth = 130, RunsWidth = 104, CancelWidth = 96,
            PinWidth = 36, PinGap = 6;

        private sealed class Card
        {
            public VehicleKind Kind;
            public TextMeshProUGUI Name, Owned, Effect, Stage, Order;
            public Image Picture, StageSymbol;
            public CasingShape Pips;
            public CasingGlide Progress;
            public CasingReadout Price;
            public CasingKey Action, Cancel;
            /// <summary>Star between price and order key: saves for this vehicle; there as long as the price is.</summary>
            public SavingsGoalPin Pin;
            /// <summary>The word "new" on the picture; and: the opening was played since the window shows the card.</summary>
            public CasingBadge New;
            public bool Opened;
            public float LastClick = -1;
            public int PriceSeen = -1;
        }

        private Card[] cards;
        private ScrollRect list;
        private readonly List<string> looked = new List<string>();
        private float cardWidth;

        protected override string ObjectName => PartName;
        public override Vector2 Size => new Vector2(Width, Height);
        public override bool Glazed => false;
        public override GameObject First => cards[0].Action.Object;

        /// <summary>Symbol of a vehicle type (workshop card, vehicle on a dock).</summary>
        internal static Icon IconOf(VehicleKind kind) => GameIcons.Symbol(kind);

        protected override void Build(float w, float h)
        {
            var glass = CasingKit.Pane(root, "Fahrzeuge", 0, 0, w, h, false).rectTransform;
            var scroll = list = CasingControls.Scroll(glass, "Liste", 8, 8, w - 16, h - 16);
            glass.gameObject.AddComponent<CasingPageLeft>().Left = MarkSeen;
            cardWidth = (w - 16 - CasingControls.ScrollInset - CardGap * (Columns - 1)) / Columns;
            cards = new Card[VehicleBay.Count];
            for (int i = 0; i < cards.Length; i++)
                cards[i] = MakeCard(scroll, (VehicleKind)i, i % Columns * (cardWidth + CardGap), i / Columns * (CardHeight + CardGap));
            int lines = (cards.Length + Columns - 1) / Columns;
            CasingControls.SetScrollHeight(scroll, lines * (CardHeight + CardGap) - CardGap, true);
        }

        private Card MakeCard(ScrollRect scroll, VehicleKind kind, float x, float y)
        {
            const float picture = 60, textX = Edge + picture + 10;
            float w = cardWidth, text = w - textX - Edge;
            var card = new Card { Kind = kind };
            var box = CasingKit.Tile(scroll.content, "Fahrzeugkarte:" + kind, x, y, w, CardHeight).rectTransform;
            // The baked view of the model; the flat symbol only where none was baked.
            card.Picture = CasingKit.Picture(box, "Bild", GameIcons.VehiclePicture(kind), Edge, 5, picture, picture, Color.white);
            card.New = CasingReveal.Badge(box, "Neu", Edge + (picture - CasingReveal.BadgeWidth) / 2, 5 + picture - CasingReveal.BadgeHeight);
            card.Name = CasingKit.Text(box, "Name", textX, 7, text, 22, 15, CasingKit.Cream, TextRole.Value, true);
            card.Effect = CasingKit.Text(box, "Werte", textX, 30, text, 34, 12, CasingKit.Dim, TextRole.Hint, false, TextAlignmentOptions.TopLeft);

            // One line for what the next stage brings, where stages are sold, or how far the open order is.
            card.StageSymbol = CasingKit.Picture(box, "Stufensymbol", IconKit.Get(Icon.ActUpgrade), Edge, LineY + 8, 14, 14, Color.white);
            card.Stage = CasingKit.Text(box, "Stufe", Edge + 20, LineY, w - Edge * 2 - 20, 30, 12, CasingKit.Cream, TextRole.Hint);
            card.Order = CasingKit.Text(box, "Auftrag", Edge, LineY, w - Edge * 2, 30, 12, CasingKit.LampWarn, TextRole.Hint, true);
            card.Progress = CasingGauges.Bar(box, "Montage", Edge, BarY, w - Edge * 2, 6, 1, CasingKit.Readout);
            int levels = VehicleBay.Spec(kind).MaxLevel;
            card.Pips = CasingGauges.Pips(box, "Stufen", Edge, BarY, w - Edge * 2, 6, levels);
            card.Pips.Track = CasingKit.Track;

            card.Price = CasingGauges.Readout(box, "Preis", Edge, KeyY + 3, w - Edge * 2 - OrderWidth - PinWidth - PinGap * 2, 20, TextAlignmentOptions.MidlineLeft, false);
            card.Owned = CasingKit.Text(box, "Besitz", Edge, KeyY, w - Edge * 2 - OrderWidth - 8, KeyHeight - 3, 14, CasingKit.LampOk, TextRole.Value, true);
            card.Action = CasingControls.Key(box, "Vehicle:" + kind, w - Edge - OrderWidth, KeyY, OrderWidth, KeyHeight, () => Act(card), size: 13);
            card.Cancel = CasingControls.Key(box, "VehicleCancel:" + kind, w - Edge - CancelWidth, KeyY, CancelWidth, KeyHeight, () => CancelOrder(card),
                size: 13);
            card.Pin = SavingsGoalPin.Star(box, mining, w - Edge - OrderWidth - PinGap - PinWidth, KeyY, PinWidth, KeyHeight);
            card.Pin.Key.Object.name = PinPrefix + kind;
            // Only one vehicle is the goal: the star that was lit before goes out.
            card.Pin.Changed = () => window.Redraw();
            Follow(card.Pin.Key, scroll, box);
            Follow(card.Action, scroll, box);
            Follow(card.Cancel, scroll, box);
            return card;
        }

        private static void Follow(CasingKey key, ScrollRect scroll, RectTransform card)
        {
            var follow = key.Object.AddComponent<CardInView>();
            follow.Scroll = scroll;
            follow.Card = card;
        }

        /// <summary>Orders a vehicle that is not owned yet; a double click acts once.</summary>
        private void Act(Card card)
        {
            if (Time.unscaledTime - card.LastClick < DoubleClickSeconds) return;
            card.LastClick = Time.unscaledTime;
            var bay = mining.Vehicles;
            if (bay.OrderOpen(card.Kind) || bay.Owned(card.Kind)) return;
            mining.OrderVehicle(card.Kind);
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
            ShowNews(freight);
        }

        /// <summary>Marks the vehicles the last stage opened; each lights up once as it comes into view.</summary>
        private void ShowNews(EarthFreight freight)
        {
            var memory = UnlockMemory.Current;
            int played = 0;
            float from = list.content.anchoredPosition.y, view = list.viewport.rect.height;
            for (int i = 0; i < cards.Length; i++)
            {
                var card = cards[i];
                bool fresh = memory.IsNew(UnlockFeed.VehicleKey(card.Kind));
                card.New.Show(fresh);
                if (!fresh) card.Opened = false;
                if (!fresh || card.Opened) continue;
                float middle = i / Columns * (CardHeight + CardGap) + CardHeight / 2 - from;
                if (middle < 0 || middle > view) continue;
                card.Opened = true;
                // A vehicle that still waits for delivered material keeps its padlock and only lights up.
                CasingReveal.Play((RectTransform)card.New.transform.parent, VehicleBay.Unlocked(card.Kind, freight) ? card.Action.Symbol : null,
                    .15f + played * .12f, played == 0);
                played++;
            }
        }

        /// <summary>The window was closed or shows another device: the vehicles that lit up have been seen.</summary>
        private void MarkSeen()
        {
            if (cards == null) return;
            looked.Clear();
            foreach (var card in cards)
            {
                if (card == null || !card.Opened) continue;
                card.Opened = false;
                looked.Add(UnlockFeed.VehicleKey(card.Kind));
            }
            if (looked.Count > 0) UnlockMemory.Current.MarkSeen(looked);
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

            // The bar across the card: progress of the order, ochre when the finished vehicle waits for room; once the
            // vehicle is owned its levels take that place.
            bool waits = ordered && bay.OrderWaiting(kind);
            FaceParts.Show(card.Progress, ordered);
            if (ordered)
            {
                card.Progress.Set(bay.OrderProgress(kind));
                card.Progress.Shape.color = waits ? CasingKit.LampWarn : CasingKit.Readout;
            }
            bool leveled = owned && !ordered && spec.Upgradable;
            FaceParts.Show(card.Pips, leveled);
            if (leveled) CasingGauges.SetPips(card.Pips, level, max);

            card.Owned.text = ordered || !owned ? string.Empty
                : spec.Upgradable ? Localization.Format("fleet.level", level, max) : Localization.Text("garage.ownedPlain");
            card.Order.text = ordered ? OrderText(bay, kind) : string.Empty;

            // An owned vehicle with a stage left says where it is sold; one not owned yet shows what its first stage brings.
            bool maxed = owned && level >= max, byDelivery = !owned && !ordered && !unlocked && freight.CompletedContracts >= spec.RequiredContracts;
            string stage = ordered ? string.Empty
                : byDelivery ? Localization.Format("alien.delivered", spec.DeliveredCubicMetres, spec.DeliveredMaterial.Name())
                : !spec.Upgradable ? string.Empty
                : owned && !maxed ? Localization.Text("vehicle.stagesAboard") : StageText(kind, maxed ? level : 1);
            card.Stage.text = stage;
            card.Stage.color = byDelivery ? CasingKit.LampWarn : maxed ? CasingKit.Dim : CasingKit.Cream;
            FaceParts.Show(card.StageSymbol, stage.Length > 0);
            card.StageSymbol.sprite = IconKit.Get(byDelivery ? Icon.StateTriangle : maxed ? Icon.StateTick : Icon.ActUpgrade);

            // The price in the colour of a fault while the credits do not reach.
            bool priced = !owned && !ordered, affordable = freight.Credits >= spec.Price;
            FaceParts.Show(card.Price.Root, priced);
            if (priced)
            {
                if (card.PriceSeen != spec.Price)
                {
                    card.PriceSeen = spec.Price;
                    card.Price.Set(Localization.Number(spec.Price), "Cr");
                }
                card.Price.Colour = !unlocked ? CasingKit.Dim : affordable ? CasingKit.Readout : CasingKit.LampFault;
            }

            if (priced) card.Pin.Bind(new StageUnlock(UnlockKind.Vehicle, (int)kind, 0));
            else card.Pin.Hide();

            card.Cancel.Show(ordered);
            float right = cardWidth - Edge;
            if (ordered)
            {
                card.Cancel.SetText(Localization.Text("bank.cancelOrder"));
                card.Action.Place(right - CancelWidth - 6 - RunsWidth, KeyY, RunsWidth);
                SetAction(card, null, Localization.Text(waits ? "fleet.orderWaits" : "fleet.orderRuns"), false);
                return;
            }
            card.Action.Place(right - OrderWidth, KeyY, OrderWidth);
            if (owned) SetAction(card, IconKit.Get(Icon.StateTick), Localization.Text(maxed && spec.Upgradable ? "fleet.maxed" : "garage.ownedPlain"), false);
            else if (unlocked) SetAction(card, IconKit.Get(Icon.ActBuild), Localization.Text("works.order"), affordable);
            else if (byDelivery) SetAction(card, IconKit.Get(Icon.Lock), Localization.Format("unit.m3", spec.DeliveredCubicMetres), false);
            else SetAction(card, IconKit.Get(Icon.Lock), Localization.Format("fleet.contract", spec.RequiredContracts), false);
        }

        private static void SetAction(Card card, Sprite symbol, string text, bool usable)
        {
            card.Action.SetSymbol(symbol);
            card.Action.SetText(text);
            card.Action.SetUsable(usable);
            if (card.Action.Button.interactable != usable) card.Action.Button.interactable = usable;
        }

        /// <summary>Text of a vehicle stage ("vehicle.stage.&lt;Kind&gt;.&lt;n&gt;"); empty for unknown stages.</summary>
        private static string StageText(VehicleKind kind, int level)
        {
            string key = VehicleUpgrades.StageKey(kind, level);
            return key != null ? Localization.Text(key) : string.Empty;
        }
    }

    /// <summary>Scrolls a list so that the whole card is in view whose key keyboard or gamepad moved onto.</summary>
    public sealed class CardInView : MonoBehaviour, ISelectHandler
    {
        public ScrollRect Scroll;
        public RectTransform Card;

        public void OnSelect(BaseEventData eventData)
        {
            if (!Scroll || !Card || eventData is PointerEventData) return;
            var content = Scroll.content;
            float view = Scroll.viewport.rect.height, top = -Card.anchoredPosition.y, bottom = top + Card.rect.height, at = content.anchoredPosition.y;
            if (top < at) at = top;
            else if (bottom > at + view) at = bottom - view;
            content.anchoredPosition = new Vector2(content.anchoredPosition.x, Mathf.Clamp(at, 0, Mathf.Max(0, content.rect.height - view)));
        }
    }
}
