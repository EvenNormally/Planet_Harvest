using System.Collections.Generic;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using PlanetHarvest.Vehicles;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Upgrade bank aboard the station (FieldMenu.Workshop): one card per offer with picture, stage pips, the effect
    /// before → after and one button with its key cap and a price tile. A locked offer is grey and says why. Three tabs: tools, upgrades, vehicles and machines. Purchases go through EarthMining, which asks
    /// the host when the player is a guest.
    /// </summary>
    public sealed class BankMenu : MonoBehaviour
    {
        private const float Width = 828, Height = 500, Pad = 16, CardW = 258, CardH = 166, CardsTop = 98, CardGap = 11;
        /// <summary>Width of the buy button while the cancel button sits beside it (open build order).</summary>
        private const float FullButton = CardW - 24, HalfButton = (FullButton - 8) / 2, ButtonH = 34, ButtonY = CardH - ButtonH - 10;
        private const float TextX = 72, TextW = CardW - TextX - 10, PipsW = 84, KeyW = 20, PriceW = 84;

        private sealed class Card
        {
            public RectTransform Root;
            public Image Icon, Frame, Badge, Light, PriceTile;
            public TextMeshProUGUI Name, Level, Effect, Action, CancelLabel, Price;
            /// <summary>Stage pips (one slanted segment per stage), hidden on offers without stages.</summary>
            public Glide Pips;
            public RectTransform Key;
            public Button Buy, Cancel;
            /// <summary>What the cancel button does (open vehicle order), null while it is hidden.</summary>
            public System.Action OnCancel;
        }

        private enum Tab { Tools, Upgrades, Garage }
        private EarthMining mining;
        private RectTransform veil, panel;
        private TextMeshProUGUI title, footer, closeLabel, pageLabel;
        private Button pageButton;
        /// <summary>Card pages (B-07): six cards per page, offers beyond them on the next pages.</summary>
        private int page, offers, pageStart;
        private CountUp wallet;
        private readonly Card[] cards = new Card[6];
        private readonly Button[] tabs = new Button[3];
        private readonly TextMeshProUGUI[] tabLabels = new TextMeshProUGUI[3];
        private Tab tab;
        private bool open;
        private float nextRefresh;
        private int lastSignature = int.MinValue;
        private readonly List<System.Action> actions = new List<System.Action>(6);

        public void Initialize(EarthMining owner, RectTransform screen)
        {
            mining = owner;
            veil = ScreenKit.Veil(screen, "Upgrade-Bank", out panel, new Vector2(Width, Height));
            panel.name = "Bankkarte";
            var background = panel.gameObject.AddComponent<Image>();
            background.color = UiKit.Deep;
            background.raycastTarget = true;
            UiKit.Round(background, 24);
            title = UiKit.Label(panel, UiKit.Font, Pad + 2, 10, 420, 32, 24, UiKit.Paper, TextRole.Title, true);
            UiKit.Picture(panel, "Credits-Symbol", IconKit.Get(Icon.Credits), Width - 156, 13, 26, 26);
            var credits = UiKit.Label(panel, UiKit.Font, Width - 124, 10, 124 - Pad, 32, 22, UiKit.Selection, TextRole.Value, true);
            wallet = credits.gameObject.AddComponent<CountUp>();
            for (int i = 0; i < tabs.Length; i++)
            {
                var kind = (Tab)i;
                (tabs[i], tabLabels[i]) = ScreenKit.Pill(panel, Pad + i * 206, 52, 198, 34, 14, () => Show(kind));
            }
            for (int i = 0; i < cards.Length; i++) cards[i] = BuildCard(i);
            // Footer row below the card grid with a fixed gap: key hints left, "Back" right. Status messages go to the
            // HUD toast area above the panel, never over cards or buttons.
            float footerY = CardsTop + 2 * (CardH + CardGap) + 2;
            footer = UiKit.Label(panel, UiKit.Font, Pad + 2, footerY, Width - Pad * 2 - 306, 34, 12, UiKit.Muted, TextRole.Hint);
            (pageButton, pageLabel) = ScreenKit.Pill(panel, Width - Pad - 292, footerY, 140, 34, 14, NextPage);
            pageLabel.rectTransform.sizeDelta = new Vector2(104, 32);
            // The arrow is a picture: the UI font has no arrow head.
            var arrow = UiKit.Picture((RectTransform)pageButton.transform, "Weiter", IconKit.Get(Icon.ActUpgrade), 116, 10, 14, 14).rectTransform;
            arrow.pivot = new Vector2(.5f, .5f);
            arrow.anchoredPosition = new Vector2(121, -17);
            arrow.localRotation = Quaternion.Euler(0, 0, -90);
            (_, closeLabel) = ScreenKit.Pill(panel, Width - Pad - 144, footerY, 144, 34, 14, () => mining.CloseMenu());
            veil.gameObject.SetActive(false);
        }

        private Card BuildCard(int index)
        {
            float x = Pad + (index % 3) * (CardW + CardGap), y = CardsTop + (index / 3) * (CardH + CardGap);
            var frame = UiKit.Box(panel, x, y, CardW, CardH, UiKit.DeepTile);
            frame.name = "Angebot";
            UiKit.Round(frame, 22);
            var card = new Card { Root = frame.rectTransform, Frame = frame };
            card.Light = ScreenKit.Light(card.Root, CardH);
            card.Badge = UiKit.Box(card.Root, 10, 10, 54, 54, ScreenKit.Well);
            card.Badge.name = "Bildfeld";
            UiKit.Round(card.Badge, 16);
            card.Icon = UiKit.Picture(card.Badge.rectTransform, "Symbol", null, 5, 5, 44, 44);
            card.Name = UiKit.Label(card.Root, UiKit.Font, TextX, 8, TextW, 24, 17, UiKit.Paper, TextRole.Heading, true);
            card.Pips = UiGauges.Segments(card.Root, "Stufen", TextX, 42, PipsW, 9, MiningTools.MaxStage, UiKit.Orange);
            card.Level = UiKit.Label(card.Root, UiKit.Font, TextX, 33, TextW, 32, 12, UiKit.Mint, TextRole.Body);
            // Effect text ends 4 px above the buy button.
            card.Effect = UiKit.Label(card.Root, UiKit.Font, 12, 69, FullButton, ButtonY - 4 - 69, 12, UiKit.Paper, TextRole.Body, false, TextAlignmentOptions.TopLeft);
            (card.Buy, card.Action) = ScreenKit.Pill(card.Root, 12, ButtonY, FullButton, ButtonH, 14, () => Choose(index));
            var buy = (RectTransform)card.Buy.transform;
            card.Key = UiGauges.KeyCap(buy, "Taste", 8, 7, KeyW);
            card.PriceTile = UiKit.Box(buy, FullButton - PriceW - 8, 5, PriceW, ButtonH - 10, UiKit.Ink);
            card.PriceTile.name = "Preis";
            UiKit.Round(card.PriceTile, 8);
            UiKit.Picture(card.PriceTile.rectTransform, "Credits-Symbol", IconKit.Get(Icon.Credits), 5, 4, 16, 16);
            card.Price = UiKit.Label(card.PriceTile.rectTransform, UiKit.Font, 24, 2, PriceW - 28, ButtonH - 14, 13, UiKit.Selection, TextRole.Value, true);
            // Cancel button of an open vehicle order, right of the (then narrower) buy button; hidden otherwise.
            (card.Cancel, card.CancelLabel) = ScreenKit.Pill(card.Root, 12 + HalfButton + 8, ButtonY, HalfButton, ButtonH, 13, () => CancelAt(index));
            card.Cancel.gameObject.SetActive(false);
            card.Root.gameObject.AddComponent<Punch>();
            return card;
        }

        private void CancelAt(int index)
        {
            cards[index].OnCancel?.Invoke();
            lastSignature = int.MinValue;
        }

        /// <summary>Shows or hides the cancel button of a card; the buy button takes the full width without it.</summary>
        private static void ShowCancel(Card card, bool shown)
        {
            if (card.Cancel.gameObject.activeSelf != shown) card.Cancel.gameObject.SetActive(shown);
            ((RectTransform)card.Buy.transform).SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, shown ? HalfButton : FullButton);
        }

        /// <summary>
        /// Head of a card: picture, name and what it is. An offer that is not open yet goes grey (plate, lock, name); its
        /// status line then carries the reason.
        /// </summary>
        private static void Head(Card card, Sprite icon, string name, bool open, bool chosen = false)
        {
            card.Icon.sprite = open ? icon : IconKit.Get(Icon.Lock, UiKit.Steel);
            card.Name.text = name;
            card.Name.color = open ? UiKit.Paper : UiKit.Muted;
            card.Effect.color = open ? UiKit.Paper : UiKit.Muted;
            card.Frame.color = chosen ? UiKit.TileActive : open ? UiKit.DeepTile : UiKit.Navy;
            card.Light.gameObject.SetActive(chosen);
        }

        /// <summary>Stage line: one pip per stage and "Stufe 2/4" beside them.</summary>
        private static void Stages(Card card, int level, int max)
        {
            card.Pips.gameObject.SetActive(true);
            card.Pips.Shape.Count = max;
            card.Pips.Snap((float)level / max);
            Place(card.Level.rectTransform, TextX + PipsW + 8, TextW - PipsW - 8);
            card.Level.text = Localization.Format("bank.level", level, max);
            card.Level.color = level >= max ? UiKit.Mint : UiKit.Paper;
        }

        /// <summary>Status line without stages: availability, stock or the reason of a lock.</summary>
        private static void Status(Card card, string text, Color32 colour)
        {
            card.Pips.gameObject.SetActive(false);
            Place(card.Level.rectTransform, TextX, TextW);
            card.Level.text = text;
            card.Level.color = colour;
        }

        /// <summary>
        /// Buy button: key cap left (keyboard only, null = none), the word, price tile right (below 0 = none; red while
        /// the credits do not reach).
        /// </summary>
        private static void Offer(Card card, string text, bool enabled, string key = null, long price = -1, long credits = 0)
        {
            bool cap = key != null, priced = price >= 0;
            card.Key.gameObject.SetActive(cap);
            float left = 5, right = 5;
            if (cap) left = 8 + UiGauges.SetKeyCap(card.Key, key) + 6;
            card.PriceTile.gameObject.SetActive(priced);
            if (priced)
            {
                right = PriceW + 14;
                card.Price.text = price.ToString();
                card.Price.color = credits >= price ? UiKit.Selection : UiKit.Pink;
            }
            Place(card.Action.rectTransform, left, ((RectTransform)card.Buy.transform).rect.width - left - right);
            card.Action.text = text;
            card.Action.color = enabled ? UiKit.Paper : UiKit.Muted;
            card.Buy.interactable = enabled;
        }

        private static void Place(RectTransform rect, float x, float width)
        {
            rect.anchoredPosition = new Vector2(x, rect.anchoredPosition.y);
            rect.sizeDelta = new Vector2(width, rect.sizeDelta.y);
        }

        /// <summary>Number key of an offer; none while a gamepad is in hand.</summary>
        private static string Digit(int key) => InputHints.Scheme == InputScheme.Gamepad ? null : key.ToString();

        /// <summary>Status of an offer that can be bought: open, or how many credits are missing.</summary>
        private static void Buyable(Card card, long price, long credits)
        {
            if (credits >= price) Status(card, Localization.Text("bank.available"), UiKit.Mint);
            else Status(card, Localization.Format("bank.missing", price - credits), UiKit.Pink);
        }

        /// <summary>
        /// Cancels the open build order of a vehicle type with a full refund (host and solo: <see cref="VehicleBay.Cancel"/>).
        /// </summary>
        private void CancelOrder(VehicleKind kind)
        {
            if (mining.Menu != FieldMenu.Workshop) return;
            // Host and solo cancel at once; a guest sends the intent "workshop_cancel" (the host checks the bank reach).
            mining.CancelVehicleOrder(kind);
        }

        private void Choose(int index)
        {
            if (index < actions.Count) actions[index]?.Invoke();
            cards[index].Root.GetComponent<Punch>().Play();
            lastSignature = int.MinValue;
        }

        /// <summary>Opens a tab by index (0 tools, 1 upgrades, 2 vehicles &amp; machines); used by tests and screenshots.</summary>
        public void ShowTab(int index) => Show((Tab)Mathf.Clamp(index, 0, 2));

        /// <summary>Next card page of the current tab (wraps around); used by the page button, tests and screenshots.</summary>
        public void NextPage()
        {
            page++;
            lastSignature = int.MinValue;
            Refresh(false);
        }

        public int Page => page;
        public int Pages => Mathf.Max(1, (offers + cards.Length - 1) / cards.Length);

        /// <summary>The card for the next offer on the current page, or null for offers on other pages.</summary>
        private Card NextCard()
        {
            int index = offers++ - pageStart;
            return index >= 0 && index < cards.Length ? cards[index] : null;
        }

        private void Show(Tab next)
        {
            if (next != tab) page = 0;
            tab = next;
            lastSignature = int.MinValue;
            Refresh(true);
        }

        private void LateUpdate()
        {
            bool shouldOpen = mining && mining.Menu == FieldMenu.Workshop;
            if (shouldOpen != open)
            {
                open = shouldOpen;
                veil.gameObject.SetActive(open);
                if (open) { lastSignature = int.MinValue; Refresh(true); }
            }
            if (!open || Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + .12f;
            Refresh(false);
        }

        private void Refresh(bool select)
        {
            var freight = mining.Elevator.Freight;
            int signature = (int)tab * 7919 ^ freight.Revision * 31 ^ mining.Equipment.Upgrades.Revision * 131 ^
                mining.Equipment.Tools.Ownership * 17 ^ (int)mining.Equipment.Tools.Active * 3 ^ mining.Vehicles.Revision * 701 ^
                mining.Equipment.Consumables.Revision * 1009 ^ (int)Localization.Language ^ page * 104729 ^
                LevelSignature(mining.Equipment.Tools) * 7 ^ mining.Equipment.Tools.Revision * 389 ^
                mining.Equipment.Tools.ScannerLevel * 50021 ^ OrderSignature() * 92821 ^ InputHints.Revision * 15485863;
            wallet.Set(freight.Credits, "{0}");
            if (signature == lastSignature) return;
            lastSignature = signature;
            title.text = Localization.Text("bank.title");
            string[] names = { Localization.Text("bank.tools"), Localization.Text("bank.upgrades"), Localization.Text("bank.garage") };
            for (int i = 0; i < tabs.Length; i++)
            {
                tabLabels[i].text = names[i];
                ScreenKit.SetActive(tabs[i], tabLabels[i], i == (int)tab);
            }
            Fill(freight);
            if (page > 0 && pageStart >= offers) { page = 0; Fill(freight); }
            int used = Mathf.Clamp(offers - pageStart, 0, cards.Length);
            for (int i = 0; i < cards.Length; i++) cards[i].Root.gameObject.SetActive(i < used);
            pageButton.gameObject.SetActive(Pages > 1);
            pageLabel.text = Localization.Format("bank.page", page + 1, Pages);
            footer.text = UiText.Keys(Localization.Text("bank.footerStages"));
            closeLabel.text = Localization.Text("bank.close");
            if (select && EventSystem.current) EventSystem.current.SetSelectedGameObject(cards[0].Buy.gameObject);
        }

        /// <summary>Open vehicle orders (state and build time in tenths of a second), so the garage cards count down.</summary>
        private int OrderSignature()
        {
            if (tab != Tab.Garage) return 0;
            int hash = 0;
            unchecked
            {
                for (int i = 0; i < VehicleBay.Count; i++)
                {
                    var kind = (VehicleKind)i;
                    hash = hash * 31 + (int)mining.Vehicles.OrderState(kind) * 1000 + Mathf.CeilToInt(mining.Vehicles.OrderRemaining(kind) * 10);
                }
            }
            return hash;
        }

        private void Fill(Progression.EarthFreight freight)
        {
            actions.Clear();
            foreach (var card in cards)
            {
                card.OnCancel = null;
                ShowCancel(card, false);
            }
            offers = 0;
            pageStart = page * cards.Length;
            if (tab == Tab.Tools) FillTools(freight);
            else if (tab == Tab.Upgrades) FillUpgrades(freight);
            else FillGarage(freight);
        }

        private static int LevelSignature(MiningTools tools)
        {
            int hash = 0;
            for (int i = 0; i < MiningTools.Count; i++) hash = hash * 5 + tools.Level((MiningTool)i);
            return hash;
        }

        private void FillTools(Progression.EarthFreight freight)
        {
            var tools = mining.Equipment.Tools;
            for (int i = 0; i < MiningTools.Count; i++)
            {
                var card = NextCard();
                if (card == null) continue;
                var tool = (MiningTool)i;
                var spec = MiningTools.Spec(tool);
                bool owned = tools.Owns(tool), unlocked = MiningTools.Unlocked(tool, freight);
                bool active = tool == tools.Active;
                Head(card, GameIcons.Tool(tool), spec.Name, owned || unlocked, active);
                int level = tools.Level(tool);
                if (owned) Stages(card, level, MiningTools.MaxStage);
                else if (unlocked) Buyable(card, spec.Price, freight.Credits);
                else Status(card, freight.CompletedContracts < spec.RequiredContracts ? Localization.Format("bank.lockedAfter", spec.RequiredContracts)
                    : Localization.Format("alien.delivered", spec.DeliveredCubicMetres, spec.DeliveredMaterial.Name()), UiKit.Muted);
                // Absolute values of the stage the crew member owns (stage 0 before buying).
                card.Effect.text = $"{spec.Description}\n{UiKit.MutedTag}{BankToolCards.Summary(tool, level)}{UiKit.EndTag}";
                // Shortcut keys: 1–3 and 7–9 for the first six tools; stages are bought on the upgrade tab (4).
                string key = i < 3 ? Digit(i + 1) : i < 6 ? Digit(i + 4) : null;
                if (active) Offer(card, Localization.Text("bank.equipped"), false);
                else if (owned) Offer(card, Localization.Text("bank.equip"), true, key);
                else if (!unlocked) Offer(card, Localization.Text("bank.locked"), false);
                else Offer(card, Localization.Text("bank.buy"), freight.Credits >= spec.Price, key, spec.Price, freight.Credits);
                actions.Add(() => mining.ChooseTool(tool));
            }
        }

        /// <summary>
        /// Upgrade tab (Plan 3.3): one stage card per owned tool (the tool in hand first), the backpack with its twelve
        /// contract-gated sizes, the residue scanner, dynamite and the blast charge. The old radius and tempo cards are gone.
        /// </summary>
        private void FillUpgrades(Progression.EarthFreight freight)
        {
            var tools = mining.Equipment.Tools;
            FillToolStage(freight, tools, tools.Active);
            for (int i = 0; i < MiningTools.Count; i++)
                if ((MiningTool)i != tools.Active && tools.Owns((MiningTool)i)) FillToolStage(freight, tools, (MiningTool)i);
            FillCapacity(freight);
            FillScanner(freight, tools);
            FillConsumables(freight);
        }

        private void FillToolStage(Progression.EarthFreight freight, MiningTools tools, MiningTool tool)
        {
            var card = NextCard();
            if (card == null) return;
            var spec = MiningTools.Spec(tool);
            int level = tools.Level(tool);
            Head(card, GameIcons.Tool(tool), spec.Name, true, tool == tools.Active);
            Stages(card, level, MiningTools.MaxStage);
            card.Effect.text = BankToolCards.Effect(tool, level);
            bool open = tools.CanUpgrade(tool) && tools.NextUnlocked(tool, freight);
            if (!open) Offer(card, BankToolCards.Action(tools, tool, freight), false);
            else Offer(card, BankToolCards.Action(tools, tool, freight), freight.Credits >= tools.UpgradePrice(tool),
                tool == tools.Active ? Digit(4) : null, tools.UpgradePrice(tool), freight.Credits);
            actions.Add(() => mining.ChooseToolLevel(tool));
        }

        private void FillCapacity(Progression.EarthFreight freight)
        {
            var card = NextCard();
            if (card == null) return;
            var upgrades = mining.Equipment.Upgrades;
            var axis = UpgradeAxis.Capacity;
            int level = upgrades.Level(axis), max = upgrades.Catalog.MaxLevel(axis);
            Head(card, IconKit.Get(Icon.Backpack), upgrades.Catalog.Name(axis), true);
            Stages(card, level, max);
            string now = Describe(axis, upgrades.Catalog.Step(axis, level).Value);
            card.Effect.text = upgrades.IsMaxed(axis) ? $"{now}\n{UiKit.GoodTag}{Localization.Text("bank.maxed")}{UiKit.EndTag}"
                : $"{now} → <b>{Describe(axis, upgrades.Catalog.Step(axis, level + 1).Value)}</b>";
            bool open = !upgrades.IsMaxed(axis) && upgrades.NextUnlocked(axis, freight);
            if (upgrades.IsMaxed(axis)) Offer(card, Localization.Text("bank.maxed"), false);
            else if (!open) Offer(card, Localization.Format("bank.lockedAfter", upgrades.NextRequiredContracts(axis)), false);
            else Offer(card, Localization.Text("bank.buy"), freight.Credits >= upgrades.NextPrice(axis), Digit(6), upgrades.NextPrice(axis), freight.Credits);
            actions.Add(() => mining.ChooseUpgrade(axis));
        }

        private void FillScanner(Progression.EarthFreight freight, MiningTools tools)
        {
            var card = NextCard();
            if (card == null) return;
            bool open = MiningTools.ScannerUnlocked(freight);
            int level = tools.ScannerLevel, price = tools.ScannerUpgradePrice;
            Head(card, IconKit.Get(Icon.Radius), Localization.Text("bank.scanner"), open);
            if (open) Stages(card, level, HandToolCatalog.ScannerMaxLevel);
            else Status(card, Localization.Format("bank.lockedAfter", HandToolCatalog.ScannerUnlockContracts), UiKit.Muted);
            card.Effect.text = BankToolCards.ScannerEffect(level);
            if (!open || price <= 0) Offer(card, Localization.Text(open ? "bank.maxed" : "bank.locked"), false);
            else Offer(card, Localization.Text("bank.buy"), freight.Credits >= price, null, price, freight.Credits);
            actions.Add(() => mining.ChooseScannerLevel());
        }

        /// <summary>Dynamite bundle and the Sprengladung (blast charge) upgrade, after the tool upgrades.</summary>
        private void FillConsumables(Progression.EarthFreight freight)
        {
            var stock = mining.Equipment.Consumables;
            var kind = ConsumableKind.Dynamite;
            var card = NextCard();
            if (card != null) FillDynamite(card, freight, stock, kind);
            var blast = NextCard();
            if (blast != null) FillBlast(blast, freight, stock);
        }

        private void FillDynamite(Card card, Progression.EarthFreight freight, Consumables stock, ConsumableKind kind)
        {
            int bundle = stock.NextBundle(kind), price = stock.NextBundlePrice(kind);
            bool open = Consumables.Unlocked(kind, freight);
            Head(card, IconKit.Get(Icon.Dynamite), Localization.Text("bank.dynamite"), open);
            if (open) Status(card, Localization.Format("bank.dynamiteStock", stock.Count(kind), Consumables.MaxStack), UiKit.Mint);
            else Status(card, Localization.Format("bank.lockedAfter", Consumables.RequiredContracts(kind)), UiKit.Muted);
            string throwKey = InputHints.Chip(ActionGuide.Fire);
            card.Effect.text = UiText.Keys(Localization.Format("bank.dynamiteInfo", stock.BlastRadius.ToString("0.#"), throwKey));
            if (!open || bundle == 0) Offer(card, Localization.Text(open ? "bank.dynamiteFull" : "bank.locked"), false);
            else Offer(card, Localization.Format("bank.dynamiteBuy", bundle), freight.Credits >= price, Digit(5), price, freight.Credits);
            actions.Add(() => mining.ChooseConsumable(kind));
        }

        private void FillBlast(Card blast, Progression.EarthFreight freight, Consumables stock)
        {
            int level = stock.BlastLevel, max = Consumables.MaxBlastLevel;
            bool open = Consumables.Unlocked(ConsumableKind.Dynamite, freight);
            Head(blast, IconKit.Get(Icon.Radius, UiKit.Pink), Localization.Text("bank.blast"), open);
            if (open) Stages(blast, level, max);
            else Status(blast, Localization.Format("bank.lockedAfter", Consumables.RequiredContracts(ConsumableKind.Dynamite)), UiKit.Muted);
            string now = $"{stock.BlastRadius:0.#} m";
            blast.Effect.text = stock.BlastMaxed ? $"{now}\n{UiKit.GoodTag}{Localization.Text("bank.maxed")}{UiKit.EndTag}"
                : $"{now} → <b>{Consumables.BlastRadiusAt(level + 1):0.#} m</b>";
            if (stock.BlastMaxed || !open) Offer(blast, Localization.Text(open ? "bank.maxed" : "bank.locked"), false);
            else Offer(blast, Localization.Text("bank.buy"), freight.Credits >= stock.NextBlastPrice, null, stock.NextBlastPrice, freight.Credits);
            actions.Add(() => mining.ChooseBlastUpgrade());
        }

        private void FillGarage(Progression.EarthFreight freight)
        {
            for (int i = 0; i < VehicleBay.Count; i++)
            {
                var card = NextCard();
                if (card == null) continue;
                var kind = (VehicleKind)i;
                var spec = VehicleBay.Spec(kind);
                bool owned = mining.Vehicles.Owned(kind), unlocked = VehicleBay.Unlocked(kind, freight);
                Head(card, IconKit.Get(kind == VehicleKind.HoverBike ? Icon.Bike
                    : kind == VehicleKind.DriftCollector ? Icon.Collector : kind == VehicleKind.CrystalCrawler ? Icon.Crawler
                    : spec.Heavy ? Icon.Machine : Icon.Hauler), spec.Name, owned || unlocked);
                if (owned && spec.Upgradable)
                {
                    // Plan 3.4: the card sells the next stage of this one vehicle type (price, contract gate, effect).
                    int level = mining.Vehicles.Level(kind), max = spec.MaxLevel, price = spec.UpgradePrice(level);
                    var block = mining.Vehicles.UpgradeState(kind, freight, true);
                    Stages(card, level, max);
                    bool maxed = block == UpgradeBlock.MaxLevel || level >= max;
                    string stage = StageText(kind, maxed ? level : level + 1);
                    card.Effect.text = maxed ? $"{stage}\n{UiKit.GoodTag}{Localization.Text("vehicle.upgradeMax")}{UiKit.EndTag}"
                        : $"<b>{stage}</b>\n{UiKit.MutedTag}{Localization.Format("bank.onlyYours", spec.Name)}{UiKit.EndTag}";
                    if (maxed) Offer(card, Localization.Text("vehicle.upgradeMax"), false);
                    else if (block == UpgradeBlock.Contracts)
                        Offer(card, Localization.Format("vehicle.upgradeLocked", level + 1, spec.UpgradeContracts(level)), false);
                    else Offer(card, Localization.Text("bank.buy"), block == UpgradeBlock.Ok, null, price, freight.Credits);
                    actions.Add(() => mining.UpgradeVehicle(kind));
                    continue;
                }
                if (!owned && mining.Vehicles.OrderOpen(kind))
                {
                    // Plan 4.1: an open build order (workshop or this garage) locks the buy button; cancelling refunds 100 %.
                    FillOrder(card, kind, spec);
                    continue;
                }
                if (owned) Status(card, Localization.Text("bank.parked"), UiKit.Mint);
                else if (unlocked) Buyable(card, spec.Price, freight.Credits);
                else Status(card, freight.CompletedContracts < spec.RequiredContracts ? Localization.Format("bank.lockedAfter", spec.RequiredContracts)
                    : Localization.Format("alien.delivered", spec.DeliveredCubicMetres, spec.DeliveredMaterial.Name()), UiKit.Muted);
                string ride = UiText.Keys(Localization.Format("bank.rideInfo", InputHints.Chip(ActionGuide.Interact)));
                card.Effect.text = $"{spec.Description}\n{UiKit.MutedTag}{ride}{UiKit.EndTag}";
                if (owned || !unlocked) Offer(card, Localization.Text(owned ? "bank.owned" : "bank.locked"), false);
                else Offer(card, Localization.Text("bank.buy"), freight.Credits >= spec.Price, null, spec.Price, freight.Credits);
                actions.Add(() => mining.ChooseVehicle(kind));
            }
            // The drill robot is placed on the planet with J; the big rigs are prepared for acts 5 and 6.
            var robot = NextCard();
            if (robot != null) FillRobot(robot);
            // Großmaschinen: the giant robot is placed on the planet with H (build mode), like the drill robot.
            var giant = NextCard();
            if (giant != null) FillGiant(giant);
            // Prepared rigs fill the rest of the first page only.
            foreach (var (name, act) in new[] { ("bank.machineLaser", 5), ("bank.machineSeismic", 5), ("bank.machineCore", 6) })
            {
                if (offers >= cards.Length) break;
                var card = NextCard();
                if (card == null) continue;
                Head(card, null, Localization.Text(name), false);
                Status(card, Localization.Format("bank.act", act), UiKit.Muted);
                card.Effect.text = Localization.Text("bank.prepared");
                Offer(card, Localization.Text("bank.soon"), false);
                actions.Add(null);
            }
        }

        /// <summary>
        /// Card of a vehicle with an open build order: "In Fertigung · n s" or "Ausfahrt blockiert · … wartet", the buy
        /// button locked ("Bestellt"), the cancel button beside it.
        /// </summary>
        private void FillOrder(Card card, VehicleKind kind, VehicleSpec spec)
        {
            var bay = mining.Vehicles;
            if (bay.OrderWaiting(kind)) Status(card, Localization.Format("vehicle.exitBlocked", spec.Name), UiKit.Selection);
            else Status(card, Localization.Format("vehicle.building", bay.OrderRemaining(kind).ToString("0.0")), UiKit.Cyan);
            card.Effect.text = spec.Description;
            actions.Add(null);
            card.OnCancel = () => CancelOrder(kind);
            card.CancelLabel.text = Localization.Text("bank.cancelOrder");
            card.Cancel.interactable = true;
            ShowCancel(card, true);
            Offer(card, Localization.Text("bank.ordered"), false);
        }

        /// <summary>Bank text of a vehicle stage ("vehicle.stage.&lt;Kind&gt;.&lt;n&gt;"); empty for unknown stages.</summary>
        private static string StageText(VehicleKind kind, int level)
        {
            string key = VehicleUpgrades.StageKey(kind, level);
            return key != null ? Localization.Text(key) : string.Empty;
        }

        private void FillRobot(Card robot)
        {
            Head(robot, IconKit.Get(Icon.Machine), Localization.Text("bank.robot"), true);
            Status(robot, Localization.Format("bank.price", mining.Elevator.RobotSettings.Price), UiKit.Selection);
            robot.Effect.text = Localization.Text("bank.robotInfo");
            Offer(robot, Localization.Text("bank.placeThere"), false, PlaceKey(GuideKey.Robot));
            actions.Add(null);
        }

        private void FillGiant(Card giant)
        {
            bool open = mining.Fleet != null && mining.Fleet.Unlocked;
            Head(giant, IconKit.Get(Icon.Machine), Localization.Text("bank.giantRobot"), open);
            if (open) Status(giant, Localization.Format("bank.price", Machines.RobotCatalog.Giant.Price), UiKit.Selection);
            else Status(giant, Localization.Format("bank.lockedAfter", Machines.RobotCatalog.Giant.UnlockAfterContracts), UiKit.Muted);
            giant.Effect.text = Localization.Text("bank.giantRobotHint");
            Offer(giant, Localization.Text(open ? "bank.placeThere" : "bank.locked"), false, open ? PlaceKey(GuideKey.GiantRobot) : null);
            actions.Add(null);
        }

        /// <summary>Key that places a robot on the planet; none if the device in hand has no such key.</summary>
        private static string PlaceKey(GuideKey key)
        {
            string name = InputHints.Raw(key);
            return name == InputHints.Unbound ? null : name;
        }

        private static string Describe(UpgradeAxis axis, float value) =>
            axis == UpgradeAxis.Capacity ? $"{value:0} m³" : $"×{value:0.##}";
    }
}
