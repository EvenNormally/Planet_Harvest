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
    /// Each vehicle is ordered at its lift on the glass. The bar in its base tracks the assembly and the filled part
    /// of the model grows with it. An owned vehicle shows its levels there instead. The workshop takes orders and
    /// cancellations through EarthMining (the host decides). Upgrades are sold aboard the station.
    /// </summary>
    public sealed class WorkshopScreen : DevicePart
    {
        public const string PartName = "Werkstatt", PinPrefix = "VehiclePin:";
        public const float DoubleClickSeconds = .3f;
        private const int Columns = 2;
        private const float Width = 608, Height = 452, CardHeight = 148, CardGap = 8, Edge = 10;
        private const float PanelHeight = 514, PanelCardHeight = 158, BayEdge = 6, BayY = 28, BayWidth = 122, BayHeight = 124, ModelTop = -11;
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
            public Button Select, Stop;
            public TextMeshProUGUI Command, StopWord;
            public Image Sign, Lamp, Built;
            /// <summary>Star between price and order key: saves for this vehicle; there as long as the price is.</summary>
            public SavingsGoalPin Pin;
            /// <summary>The word "new" on the picture; and: the opening was played since the window shows the card.</summary>
            public CasingBadge New;
            public bool Opened;
            public float LastClick = -1;
            public int PriceSeen = -1;

            public GameObject First => Select.interactable ? Select.gameObject
                : Stop.gameObject.activeSelf ? Stop.gameObject : Pin.Shown ? Pin.Key.Object : null;
        }

        private Card[] cards;
        private ScrollRect list;
        private readonly List<string> looked = new List<string>();
        private float cardWidth, rowHeight;
        private bool painted;

        protected override string ObjectName => PartName;
        public override Vector2 Size => new Vector2(Width, painted ? PanelHeight : Height);
        public override bool Glazed => false;
        public override GameObject First
        {
            get
            {
                if (!painted) return cards[0].Action.Object;
                foreach (var card in cards)
                    if (card.First) return card.First;
                return list.verticalScrollbar.gameObject;
            }
        }

        /// <summary>Symbol of a vehicle type (workshop card, vehicle on a dock).</summary>
        internal static Icon IconOf(VehicleKind kind) => GameIcons.Symbol(kind);

        protected override void Build(float w, float h)
        {
            var lift = DeviceArtLibrary.Get("Werkstatt/ServiceLift");
            var stop = DeviceArtLibrary.Get("Werkstatt/StopSwitch");
            painted = lift && stop;
            for (int i = 0; i < VehicleBay.Count && painted; i++)
                if (!GameIcons.Vehicle((VehicleKind)i)) painted = false;
            rowHeight = painted ? PanelCardHeight : CardHeight;
            h = Size.y;
            var glass = CasingKit.Pane(root, "Fahrzeuge", 0, 0, w, h, false).rectTransform;
            var scroll = list = CasingControls.Scroll(glass, "Liste", 8, 8, w - 16, h - 16);
            glass.gameObject.AddComponent<CasingPageLeft>().Left = MarkSeen;
            cardWidth = (w - 16 - CasingControls.ScrollInset - CardGap * (Columns - 1)) / Columns;
            cards = new Card[VehicleBay.Count];
            for (int i = 0; i < cards.Length; i++)
                cards[i] = MakeCard(scroll, (VehicleKind)i, i % Columns * (cardWidth + CardGap), i / Columns * (rowHeight + CardGap), lift, stop);
            int lines = (cards.Length + Columns - 1) / Columns;
            CasingControls.SetScrollHeight(scroll, lines * (rowHeight + CardGap) - CardGap, true);
        }

        private Card MakeCard(ScrollRect scroll, VehicleKind kind, float x, float y, Sprite lift, Sprite stop)
        {
            var card = new Card { Kind = kind };
            var box = CasingKit.Tile(scroll.content, "Fahrzeugkarte:" + kind, x, y, cardWidth, rowHeight).rectTransform;
            if (painted) BuildLift(card, box, lift, stop);
            else BuildKeys(card, box);
            card.Pin.Key.Object.name = PinPrefix + kind;
            card.Pin.Changed = () => window.Redraw();
            Follow(card.Pin.Key.Object, scroll, box);
            Follow(painted ? card.Select.gameObject : card.Action.Object, scroll, box);
            Follow(painted ? card.Stop.gameObject : card.Cancel.Object, scroll, box);
            return card;
        }

        /// <summary>The model, lift and command form one order key. Its slot carries a lamp, levels or build progress.</summary>
        private void BuildLift(Card card, RectTransform box, Sprite lift, Sprite stop)
        {
            const float headerY = 4, badgeY = 6, liftY = 76, liftW = 110, liftH = 24, picture = 100;
            const float numberY = 119, tight = 12, unitHeight = 36, stopSize = 34, lampSize = 9;
            const float numberX = 134, effectH = 38, stageY = 68, stageH = 46, signSize = 15, offset = 19;
            const float symbol = 17, commandY = 101, signX = 7, commandX = 26, meterW = 70, meterH = 6, meterY = 88;
            float w = cardWidth, detailW = w - Edge - numberX;
            var kind = card.Kind;
            card.Name = CasingKit.Text(box, "Name", Edge, headerY, w - Edge * 2 - CasingReveal.BadgeWidth, 22, 15, CasingKit.Cream, TextRole.Value, true);
            card.New = CasingReveal.Badge(box, "Neu", w - Edge - CasingReveal.BadgeWidth, badgeY);

            var order = CasingKit.Box(box, BayEdge, BayY, BayWidth, BayHeight, Color.clear);
            order.name = "Vehicle:" + kind;
            var area = order.rectTransform;
            var platform = CasingKit.Picture(area, "Hebebühne", lift, (BayWidth - liftW) * .5f, liftY, liftW, liftH, Color.white);
            var view = GameIcons.Vehicle(kind);
            float left = (BayWidth - picture) * .5f;
            card.Picture = CasingKit.Picture(area, "Bild", view, left, ModelTop, picture, picture, Color.white);
            card.Built = CasingKit.Picture(area, "Aufbau", view, left, ModelTop, picture, picture, Color.white);
            card.Built.type = Image.Type.Filled;
            card.Built.fillMethod = Image.FillMethod.Vertical;
            card.Built.fillOrigin = (int)Image.OriginVertical.Bottom;

            float meterX = (BayWidth - meterW) * .5f;
            card.Lamp = CasingKit.Lamp(area, "Freigabe", (BayWidth - lampSize) * .5f, meterY - 2, lampSize);
            card.Progress = CasingGauges.Bar(area, "Montage", meterX, meterY, meterW, meterH, 1, CasingKit.Readout);
            card.Pips = CasingGauges.Pips(area, "Stufen", meterX, meterY, meterW, meterH, VehicleBay.Spec(kind).MaxLevel);
            card.Pips.Track = CasingKit.Track;
            card.Sign = CasingKit.Picture(area, "Auftragssymbol", null, signX, commandY + 2, symbol, symbol, Color.white);
            card.Command = CasingKit.Text(area, "Befehl", commandX, commandY, BayWidth - commandX - 2, 21, 13, CasingKit.Cream, TextRole.Value, true, TextAlignmentOptions.Center);
            card.Select = CasingControls.DiagramKey(platform, () => Act(card), hit: order);
            // The bay remains visible when the bike is already owned or is being assembled.
            var colours = card.Select.colors;
            colours.disabledColor = Color.white;
            card.Select.colors = colours;

            card.Effect = CasingKit.Text(box, "Werte", numberX, BayY, detailW, effectH, tight, CasingKit.Dim, TextRole.Hint, false, TextAlignmentOptions.TopLeft);
            card.StageSymbol = CasingKit.Picture(box, "Stufensymbol", null, numberX, stageY + (stageH - signSize) * .5f, signSize, signSize, Color.white);
            card.Stage = CasingKit.Text(box, "Stufe", numberX + offset, stageY, detailW - offset, stageH, tight, CasingKit.Cream, TextRole.Hint);
            card.Order = CasingKit.Text(box, "Auftrag", numberX, stageY, detailW, stageH, tight, CasingKit.LampWarn, TextRole.Hint, true);
            card.Price = CasingGauges.Readout(box, "Preis", numberX, numberY + 4, detailW - PinWidth - PinGap, 19, TextAlignmentOptions.MidlineLeft, false);
            card.Pin = SavingsGoalPin.Star(box, mining, w - Edge - PinWidth, numberY - 2, PinWidth, unitHeight);
            card.Owned = CasingKit.Text(box, "Besitz", numberX, numberY, detailW, unitHeight - 3, 14, CasingKit.LampOk, TextRole.Value, true);

            var brake = CasingKit.Box(box, numberX, numberY - 2, detailW, unitHeight, Color.clear);
            brake.name = "VehicleCancel:" + kind;
            var mushroom = CasingKit.Picture(brake.rectTransform, "Stopptaste", stop, 1, 1, stopSize, stopSize, Color.white);
            card.StopWord = CasingKit.Text(brake.rectTransform, "Stornieren", stopSize + 4, 0, detailW - stopSize - 6, unitHeight, 13, CasingKit.Cream, TextRole.Value, true, TextAlignmentOptions.Center);
            card.Stop = CasingControls.DiagramKey(mushroom, () => CancelOrder(card), hit: brake);
        }

        private void BuildKeys(Card card, RectTransform box)
        {
            const float picture = 60, textX = Edge + picture + 10;
            float w = cardWidth, text = w - textX - Edge;
            var kind = card.Kind;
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
        }

        private static void Follow(GameObject key, ScrollRect scroll, RectTransform card)
        {
            var follow = key.AddComponent<CardInView>();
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
                float middle = i / Columns * (rowHeight + CardGap) + rowHeight / 2 - from;
                if (middle < 0 || middle > view) continue;
                card.Opened = true;
                // A vehicle that still waits for delivered material keeps its padlock and only lights up.
                CasingReveal.Play((RectTransform)card.New.transform.parent, VehicleBay.Unlocked(card.Kind, freight) ? painted ? card.Sign : card.Action.Symbol : null,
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
            var events = EventSystem.current;
            var selected = painted && events ? events.currentSelectedGameObject : null;
            bool focused = selected && (selected == card.Select.gameObject || selected == card.Stop.gameObject || selected == card.Pin.Key.Object);
            int level = bay.Level(kind), max = spec.MaxLevel;
            card.Name.text = spec.Name;
            card.Effect.text = spec.Description;
            card.Picture.color = owned || unlocked && (!ordered || !painted) ? Color.white : (Color)UiKit.Steel;

            // The bar across the card: progress of the order, ochre when the finished vehicle waits for room; once the
            // vehicle is owned its levels take that place.
            bool waits = ordered && (bay.OrderWaiting(kind) || painted && bay.OrderQueued(kind));
            FaceParts.Show(card.Progress, ordered);
            if (ordered)
            {
                float progress = bay.OrderProgress(kind);
                card.Progress.Set(progress);
                if (painted) card.Built.fillAmount = progress;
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

            if (painted)
            {
                FaceParts.Show(card.Stage, !ordered && stage.Length > 0);
                FaceParts.Show(card.Order, ordered);
                FaceParts.Show(card.Owned, owned && !ordered);
                FaceParts.Show(card.Stop, ordered);
                FaceParts.Show(card.Lamp, !ordered && !leveled);
                FaceParts.Show(card.Built, ordered);
                if (ordered) card.StopWord.text = Localization.Text("bank.cancelOrder");
                else if (!leveled) CasingKit.SetLamp(card.Lamp, !unlocked ? CasingKit.Track : affordable ? CasingKit.Readout : CasingKit.LampFault, false);
            }
            else
            {
                card.Cancel.Show(ordered);
                float right = cardWidth - Edge;
                if (ordered) card.Cancel.SetText(Localization.Text("bank.cancelOrder"));
                card.Action.Place(right - (ordered ? CancelWidth + 6 + RunsWidth : OrderWidth), KeyY, ordered ? RunsWidth : OrderWidth);
            }
            if (ordered)
            {
                var sign = painted ? IconKit.Get(waits ? Icon.StateHourglass : Icon.ActBuild, waits ? CasingKit.LampWarn : CasingKit.Readout) : null;
                SetAction(card, sign, Localization.Text(waits ? "fleet.orderWaits" : "fleet.orderRuns"), false);
            }
            else if (owned) SetAction(card, IconKit.Get(Icon.StateTick), Localization.Text(maxed && spec.Upgradable ? "fleet.maxed" : "garage.ownedPlain"), false);
            else if (unlocked) SetAction(card, IconKit.Get(Icon.ActBuild), Localization.Text("works.order"), affordable);
            else if (byDelivery) SetAction(card, IconKit.Get(Icon.Lock), Localization.Format("unit.m3", spec.DeliveredCubicMetres), false);
            else SetAction(card, IconKit.Get(Icon.Lock), Localization.Format("fleet.contract", spec.RequiredContracts), false);

            // The order and stop keys replace each other, also on a delayed reply from the host. Keep this lift in view.
            if (focused && (!selected.activeInHierarchy || !events.currentSelectedGameObject))
                events.SetSelectedGameObject(card.First ? card.First : list.verticalScrollbar.gameObject);
        }

        private static void SetAction(Card card, Sprite symbol, string text, bool usable)
        {
            if (card.Select)
            {
                card.Sign.sprite = symbol;
                card.Command.text = text;
                card.Command.color = usable ? CasingKit.Readout : CasingKit.Cream;
                if (card.Select.interactable != usable) card.Select.interactable = usable;
                return;
            }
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
