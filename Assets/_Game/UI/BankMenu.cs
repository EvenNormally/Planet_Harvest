using System.Collections.Generic;
using PlanetHarvest.Buildings;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using PlanetHarvest.Progression;
using PlanetHarvest.Station;
using PlanetHarvest.Vehicles;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Shop of the space station (FieldMenu.Workshop): one card per offer with picture, stage pips, the effect
    /// before → after and one button with its key cap and a price tile. A locked offer is grey and says why. One tab per
    /// desk (<see cref="StationDesk"/>): the tool wall sells tools, scanner and explosives, the upgrade room the stages of
    /// tools, backpack and owned vehicles and the licences of machines and beams. Only the desks within reach have a tab
    /// (<see cref="EarthMining.OpenDesk"/>). No vehicle and no machine is sold here. Purchases go through EarthMining,
    /// which checks the place and asks the host when the player is a guest.
    /// </summary>
    public sealed class BankMenu : MonoBehaviour
    {
        private const float Width = 828, Height = 500, Pad = 16, CardW = 258, CardH = 166, CardsTop = 98, CardGap = 11;
        private const float FullButton = CardW - 24, ButtonH = 34, ButtonY = CardH - ButtonH - 10, TabGap = 6;
        private const float TextX = 72, TextW = CardW - TextX - 10, PipsW = 84, KeyW = 20, PriceW = 84;

        private sealed class Card
        {
            public RectTransform Root;
            public Image Icon, Frame, Badge, Light, PriceTile;
            public TextMeshProUGUI Name, Level, Effect, Action, Price;
            /// <summary>Stage pips (one slanted segment per stage), hidden on offers without stages.</summary>
            public Glide Pips;
            public RectTransform Key;
            public Button Buy;
        }

        private static readonly string[] TabKeys =
            { "bank.tools", "bank.toolStages", "bank.pack", "bank.vehicles", "bank.machines", "bank.beam" };
        /// <summary>Tab widths in the order of <see cref="StationDesk"/>; with the gaps they fill one row.</summary>
        private static readonly float[] TabWidths = { 118, 152, 114, 118, 122, 142 };
        private EarthMining mining;
        private RectTransform veil, panel;
        private TextMeshProUGUI title, footer, closeLabel, pageLabel;
        private Button pageButton;
        /// <summary>Card pages (B-07): six cards per page, offers beyond them on the next pages.</summary>
        private int page, offers, pageStart;
        private CountUp wallet;
        private readonly Card[] cards = new Card[6];
        private readonly Button[] tabs = new Button[StationDesks.Count];
        private readonly TextMeshProUGUI[] tabLabels = new TextMeshProUGUI[StationDesks.Count];
        private StationDesk tab;
        /// <summary>Bit per desk that has a tab now.</summary>
        private int desks;
        private bool open;
        private float nextRefresh;
        private int lastSignature = int.MinValue;
        private CardContext context;
        private readonly UpgradeFact[] facts = new UpgradeFact[BuildCardFacts.MaxUpgradeFacts];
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
                var desk = (StationDesk)i;
                (tabs[i], tabLabels[i]) = ScreenKit.Pill(panel, Pad, 52, TabWidths[i], 34, 14, () => Show(desk));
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
            card.Root.gameObject.AddComponent<Punch>();
            return card;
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
                card.Price.text = Localization.Number(price);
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
            else Status(card, Localization.Format("bank.missing", Localization.Number(price - credits)), UiKit.Pink);
        }

        private void Choose(int index)
        {
            if (index < actions.Count) actions[index]?.Invoke();
            cards[index].Root.GetComponent<Punch>().Play();
            lastSignature = int.MinValue;
        }

        /// <summary>Opens the tab of a desk; used by tests and screenshots.</summary>
        public void ShowDesk(StationDesk desk) => Show(desk);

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

        private void Show(StationDesk next)
        {
            if (next != tab) page = 0;
            tab = next;
            lastSignature = int.MinValue;
            Refresh(true);
        }

        /// <summary>The menu opens at the desk the player used, on the page of the offer it was opened for.</summary>
        private void Open()
        {
            int offer = Mathf.Max(0, mining.DeskOffer);
            if (mining.Desk.HasValue && (mining.Desk.Value != tab || mining.DeskOffer >= 0))
            {
                tab = mining.Desk.Value;
                page = offer / cards.Length;
            }
            lastSignature = int.MinValue;
            Refresh(true);
            if (mining.DeskOffer >= 0 && EventSystem.current)
                EventSystem.current.SetSelectedGameObject(cards[offer % cards.Length].Buy.gameObject);
        }

        /// <summary>
        /// Desks with a tab: the open one and every other within reach. A menu opened without a desk shows all of them
        /// (the purchase itself still asks for the place).
        /// </summary>
        private int DesksShown()
        {
            if (!mining.Desk.HasValue) return (1 << StationDesks.Count) - 1;
            int mask = 1 << (int)mining.Desk.Value;
            for (int i = 0; i < StationDesks.Count; i++)
                if (mining.NearDesk((StationDesk)i)) mask |= 1 << i;
            return mask;
        }

        /// <summary>
        /// The keys that work from where the player stands: every purchase needs its own desk in reach, so the footer names
        /// only the keys of the desks whose tabs are shown (<paramref name="desks"/> = one bit per <see cref="StationDesk"/>).
        /// </summary>
        public static string Footer(int desks)
        {
            string back = Localization.Format("bank.keyBack", MenuKeys.Of(GuideKey.Pause));
            // A gamepad has no number keys: it buys the focused card.
            if (InputHints.Scheme == InputScheme.Gamepad) return MenuKeys.Click + " " + Localization.Text("bank.buy") + "   " + back;
            var text = new System.Text.StringBuilder();
            void Add(StationDesk desk, string key)
            {
                if ((desks & 1 << (int)desk) != 0) text.Append(Localization.Text(key)).Append("   ");
            }
            Add(StationDesk.Tools, "bank.keyTools");
            Add(StationDesk.ToolStages, "bank.keyStage");
            Add(StationDesk.Pack, "bank.keyPack");
            return text.Append(back).ToString();
        }

        private void LayTabs()
        {
            float x = Pad;
            for (int i = 0; i < tabs.Length; i++)
            {
                bool shown = (desks & 1 << i) != 0;
                if (tabs[i].gameObject.activeSelf != shown) tabs[i].gameObject.SetActive(shown);
                if (!shown) continue;
                ((RectTransform)tabs[i].transform).anchoredPosition = new Vector2(x, -52);
                x += TabWidths[i] + TabGap;
                tabLabels[i].text = Localization.Text(TabKeys[i]);
                ScreenKit.SetActive(tabs[i], tabLabels[i], i == (int)tab);
            }
        }

        private void LateUpdate()
        {
            bool shouldOpen = mining && mining.Menu == FieldMenu.Workshop;
            if (shouldOpen != open)
            {
                open = shouldOpen;
                veil.gameObject.SetActive(open);
                if (open) Open();
            }
            if (!open || Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + .12f;
            Refresh(false);
        }

        private void Refresh(bool select)
        {
            var freight = mining.Elevator.Freight;
            desks = DesksShown();
            if ((desks & 1 << (int)tab) == 0) { tab = mining.Desk ?? StationDesk.Tools; page = 0; }
            int signature = (int)tab * 7919 ^ freight.Revision * 31 ^ mining.Equipment.Upgrades.Revision * 131 ^
                mining.Equipment.Tools.Ownership * 17 ^ (int)mining.Equipment.Tools.Active * 3 ^ mining.Vehicles.Revision * 701 ^
                mining.Equipment.Consumables.Revision * 1009 ^ (int)Localization.Language ^ page * 104729 ^
                LevelSignature(mining.Equipment.Tools) * 7 ^ mining.Equipment.Tools.Revision * 389 ^
                mining.Equipment.Tools.ScannerLevel * 50021 ^ desks * 92821 ^ InputHints.Revision * 15485863 ^
                (mining.Licenses.Revision * 31 + mining.Licenses.Level(UpgradeLicenses.BeamLine)) * 6151;
            wallet.Set(freight.Credits, "{0}");
            if (signature == lastSignature) return;
            lastSignature = signature;
            title.text = Localization.Text(tab == StationDesk.Tools ? "bank.toolRoom" : "bank.upgradeRoom");
            LayTabs();
            Fill(freight);
            if (page > 0 && pageStart >= offers) { page = 0; Fill(freight); }
            int used = Mathf.Clamp(offers - pageStart, 0, cards.Length);
            for (int i = 0; i < cards.Length; i++) cards[i].Root.gameObject.SetActive(i < used);
            pageButton.gameObject.SetActive(Pages > 1);
            pageLabel.text = Localization.Format("bank.page", page + 1, Pages);
            footer.text = UiText.Keys(Footer(desks));
            closeLabel.text = Localization.Text("bank.close");
            if (select && EventSystem.current) EventSystem.current.SetSelectedGameObject(cards[0].Buy.gameObject);
        }

        private void Fill(EarthFreight freight)
        {
            actions.Clear();
            offers = 0;
            pageStart = page * cards.Length;
            switch (tab)
            {
                case StationDesk.Tools:
                    FillTools(freight);
                    FillScanner(freight, mining.Equipment.Tools);
                    FillConsumables(freight);
                    break;
                case StationDesk.ToolStages: FillToolStages(freight); break;
                case StationDesk.Pack: FillCapacity(freight); break;
                case StationDesk.Vehicles: FillVehicles(freight); break;
                case StationDesk.Machines: FillMachines(freight); break;
                default: FillBeam(freight); break;
            }
        }

        private static int LevelSignature(MiningTools tools)
        {
            int hash = 0;
            for (int i = 0; i < MiningTools.Count; i++) hash = hash * 5 + tools.Level((MiningTool)i);
            return hash;
        }

        private void FillTools(EarthFreight freight)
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
                // Shortcut keys: 1–3 and 7–9 for the first six tools; stages are bought at their own desk (4).
                string key = i < 3 ? Digit(i + 1) : i < 6 ? Digit(i + 4) : null;
                if (active) Offer(card, Localization.Text("bank.equipped"), false);
                else if (owned) Offer(card, Localization.Text("bank.equip"), true, key);
                else if (!unlocked) Offer(card, Localization.Text("bank.locked"), false);
                else Offer(card, Localization.Text("bank.buy"), freight.Credits >= spec.Price, key, spec.Price, freight.Credits);
                actions.Add(() => mining.ChooseTool(tool));
            }
        }

        /// <summary>One stage card per owned tool (Plan 3.3), the tool in hand first.</summary>
        private void FillToolStages(EarthFreight freight)
        {
            var tools = mining.Equipment.Tools;
            FillToolStage(freight, tools, tools.Active);
            for (int i = 0; i < MiningTools.Count; i++)
                if ((MiningTool)i != tools.Active && tools.Owns((MiningTool)i)) FillToolStage(freight, tools, (MiningTool)i);
        }

        private void FillToolStage(EarthFreight freight, MiningTools tools, MiningTool tool)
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

        private void FillCapacity(EarthFreight freight)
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

        private void FillScanner(EarthFreight freight, MiningTools tools)
        {
            var card = NextCard();
            if (card == null) return;
            bool open = MiningTools.ScannerUnlocked(freight);
            int level = tools.ScannerLevel, price = tools.ScannerUpgradePrice;
            Head(card, GameIcons.Scanner, Localization.Text("bank.scanner"), open);
            if (open) Stages(card, level, HandToolCatalog.ScannerMaxLevel);
            else Status(card, Localization.Format("bank.lockedAfter", HandToolCatalog.ScannerUnlockContracts), UiKit.Muted);
            card.Effect.text = BankToolCards.ScannerEffect(level);
            if (!open || price <= 0) Offer(card, Localization.Text(open ? "bank.maxed" : "bank.locked"), false);
            else Offer(card, Localization.Text("bank.buy"), freight.Credits >= price, null, price, freight.Credits);
            actions.Add(() => mining.ChooseScannerLevel());
        }

        /// <summary>Dynamite bundle and the Sprengladung (blast charge) upgrade, after the tools.</summary>
        private void FillConsumables(EarthFreight freight)
        {
            var stock = mining.Equipment.Consumables;
            var kind = ConsumableKind.Dynamite;
            var card = NextCard();
            if (card != null) FillDynamite(card, freight, stock, kind);
            var blast = NextCard();
            if (blast != null) FillBlast(blast, freight, stock);
        }

        private void FillDynamite(Card card, EarthFreight freight, Consumables stock, ConsumableKind kind)
        {
            int bundle = stock.NextBundle(kind), price = stock.NextBundlePrice(kind);
            bool open = Consumables.Unlocked(kind, freight);
            Head(card, GameIcons.Dynamite, Localization.Text("bank.dynamite"), open);
            if (open) Status(card, Localization.Format("bank.dynamiteStock", stock.Count(kind), Consumables.MaxStack), UiKit.Mint);
            else Status(card, Localization.Format("bank.lockedAfter", Consumables.RequiredContracts(kind)), UiKit.Muted);
            string throwKey = InputHints.Chip(ActionGuide.Fire);
            card.Effect.text = UiText.Keys(Localization.Format("bank.dynamiteInfo", stock.BlastRadius.ToString("0.#"), throwKey));
            if (!open || bundle == 0) Offer(card, Localization.Text(open ? "bank.dynamiteFull" : "bank.locked"), false);
            else Offer(card, Localization.Format("bank.dynamiteBuy", bundle), freight.Credits >= price, Digit(5), price, freight.Credits);
            actions.Add(() => mining.ChooseConsumable(kind));
        }

        private void FillBlast(Card blast, EarthFreight freight, Consumables stock)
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

        /// <summary>
        /// Stages of the owned vehicles (Plan 3.4: price, contract gate, effect; only this one type changes). A vehicle that
        /// is not owned is shown locked with the cannon stage that unlocks it: the workshop on the planet builds it.
        /// </summary>
        private void FillVehicles(EarthFreight freight)
        {
            for (int i = 0; i < VehicleBay.Count; i++)
            {
                var card = NextCard();
                if (card == null) continue;
                var kind = (VehicleKind)i;
                var spec = VehicleBay.Spec(kind);
                bool owned = mining.Vehicles.Owned(kind);
                Head(card, GameIcons.VehiclePicture(kind), spec.Name, owned);
                if (!owned)
                {
                    if (mining.Vehicles.OrderOpen(kind)) Status(card, Localization.Text("bank.ordered"), UiKit.Cyan);
                    else if (VehicleBay.Unlocked(kind, freight)) Status(card, Localization.Text("bank.available"), UiKit.Mint);
                    else Status(card, freight.CompletedContracts < spec.RequiredContracts ? Localization.Format("bank.lockedAfter", spec.RequiredContracts)
                        : Localization.Format("alien.delivered", spec.DeliveredCubicMetres, spec.DeliveredMaterial.Name()), UiKit.Muted);
                    card.Effect.text = $"{spec.Description}\n{UiKit.WarnTag}{Localization.Text("vehicle.buyAtWorkshop")}{UiKit.EndTag}";
                    Offer(card, Localization.Text("bank.notOwned"), false);
                    actions.Add(null);
                    continue;
                }
                if (!spec.Upgradable)
                {
                    Status(card, Localization.Text("bank.owned"), UiKit.Mint);
                    card.Effect.text = spec.Description;
                    Offer(card, Localization.Text("bank.owned"), false);
                    actions.Add(null);
                    continue;
                }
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
            }
        }

        // ------------------------------------------------------------------ licences

        private void ReadContext(EarthFreight freight)
        {
            context.BeamTier = mining.Beams.License;
            context.CompletedContracts = freight.CompletedContracts;
            context.Beam = mining.Beams.Settings;
            context.Water = mining.Elevator.WaterSettings;
            context.Precision = mining.Precision ? mining.Precision.Spec : null;
        }

        /// <summary>
        /// One card per upgrade line of buildings and machines: the next stage's licence, what the stage changes and what it
        /// costs at each device on the planet afterwards.
        /// </summary>
        private void FillMachines(EarthFreight freight)
        {
            ReadContext(freight);
            var lines = BuildingCatalog.UpgradeLines;
            for (int i = 0; i < lines.Count; i++)
            {
                string line = lines[i];
                if (line == UpgradeLicenses.BeamLine || !BuildingCatalog.TryGet(line, out var entry)) continue;
                var card = NextCard();
                if (card == null) continue;
                int level = mining.Licenses.Level(line), highest = UpgradeLicenses.Highest(line), next = level + 1;
                bool maxed = next > highest;
                Head(card, GameIcons.Build(line), Localization.Text(entry.NameKey), true);
                // Stage 1 is the device itself.
                Stages(card, level + 1, highest + 1);
                if (maxed)
                {
                    card.Effect.text = $"{UiKit.GoodTag}{Localization.Text("license.all")}{UiKit.EndTag}";
                    Offer(card, Localization.Text("bank.maxed"), false);
                    actions.Add(null);
                    continue;
                }
                int count = Mathf.Min(2, BuildCardFacts.Upgrade(line, level, context, facts));
                string price = $"{UiKit.MutedTag}{Localization.Format("license.perDevice", Localization.Number(entry.Price(next)))}{UiKit.EndTag}";
                card.Effect.text = count > 0 ? FactText.Upgrades(facts, count, "\n") + "\n" + price : price;
                OfferLicense(card, line, next, Localization.Format("license.buy", next + 1), freight);
                actions.Add(() => mining.ChooseLicense(line));
            }
        }

        /// <summary>One card per beam tier beyond Mk I; they are bought in order.</summary>
        private void FillBeam(EarthFreight freight)
        {
            ReadContext(freight);
            const string line = UpgradeLicenses.BeamLine;
            int owned = mining.Licenses.Level(line);
            for (int tier = 1; tier <= UpgradeLicenses.Highest(line); tier++)
            {
                var card = NextCard();
                if (card == null) continue;
                int contracts = UpgradeLicenses.LicenseContracts(line, tier), price = UpgradeLicenses.LicensePrice(line, tier);
                bool open = tier <= owned || freight.CompletedContracts >= contracts;
                Head(card, GameIcons.Build(line), Localization.Format("unlock.beam", BeamTiers.Numeral(tier)), open);
                card.Effect.text = FactText.Upgrades(facts, Mathf.Min(3, BuildCardFacts.Upgrade(line, tier - 1, context, facts)), "\n");
                if (tier <= owned) Status(card, Localization.Text("bank.owned"), UiKit.Mint);
                else if (!open) Status(card, Localization.Format("bank.lockedAfter", contracts), UiKit.Muted);
                else if (tier == owned + 1) Buyable(card, price, freight.Credits);
                else Status(card, Localization.Format("license.first", BeamTiers.Numeral(tier - 1)), UiKit.Muted);
                if (tier <= owned) Offer(card, Localization.Text("bank.owned"), false);
                else if (tier > owned + 1) Offer(card, Localization.Text("bank.locked"), false);
                else OfferLicense(card, line, tier, Localization.Text("bank.buy"), freight);
                if (tier == owned + 1) actions.Add(() => mining.ChooseLicense(line));
                else actions.Add(null);
            }
        }

        /// <summary>Buy button of the next licence of a line: its price, or the cannon stage it waits for.</summary>
        private static void OfferLicense(Card card, string line, int level, string text, EarthFreight freight)
        {
            int contracts = UpgradeLicenses.LicenseContracts(line, level), price = UpgradeLicenses.LicensePrice(line, level);
            if (freight.CompletedContracts < contracts) Offer(card, Localization.Format("bank.lockedAfter", contracts), false);
            else Offer(card, text, freight.Credits >= price, null, price, freight.Credits);
        }

        /// <summary>Bank text of a vehicle stage ("vehicle.stage.&lt;Kind&gt;.&lt;n&gt;"); empty for unknown stages.</summary>
        private static string StageText(VehicleKind kind, int level)
        {
            string key = VehicleUpgrades.StageKey(kind, level);
            return key != null ? Localization.Text(key) : string.Empty;
        }

        private static string Describe(UpgradeAxis axis, float value) =>
            axis == UpgradeAxis.Capacity ? Localization.Number(Mathf.RoundToInt(value)) + " m³" : $"×{value:0.##}";
    }
}
