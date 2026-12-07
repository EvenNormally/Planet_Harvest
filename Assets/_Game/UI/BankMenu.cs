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
    /// Upgrade bank aboard the station (FieldMenu.Workshop): one card per offer with icon, level, price and the effect
    /// before → after. Three tabs: tools, upgrades, vehicles and machines. Purchases go through EarthMining, which asks
    /// the host when the player is a guest.
    /// </summary>
    public sealed class BankMenu : MonoBehaviour
    {
        private const float Width = 900, Height = 616, CardW = 272, CardH = 184, CardsTop = 142, CardGap = 14;
        /// <summary>Width of the buy button while the cancel button sits beside it (open build order).</summary>
        private const float HalfButton = (CardW - 32 - 8) / 2;
        private sealed class Card
        {
            public RectTransform Root;
            public Image Icon, Frame;
            public TextMeshProUGUI Name, Level, Effect, Action, CancelLabel;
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
            veil = (RectTransform)new GameObject("Upgrade-Bank", typeof(RectTransform)).transform;
            veil.SetParent(screen, false);
            veil.anchorMin = Vector2.zero;
            veil.anchorMax = Vector2.one;
            veil.offsetMin = veil.offsetMax = Vector2.zero;
            var dim = veil.gameObject.AddComponent<Image>();
            dim.color = new Color32(16, 12, 44, 140);
            // Same look as the inventory and the shipping terminal: deep navy, cyan rim, cyan active tab.
            panel = UiKit.Panel(veil, "Bankkarte", new Vector2(Width, Height), new Color32(18, 26, 52, 240));
            ScreenKit.Rim(panel.GetComponent<Image>(), new Color32(58, 224, 255, 110), 3);
            panel.gameObject.AddComponent<FitToScreen>();
            var coin = UiKit.Box(panel, Width - 270, 24, 40, 40, Color.white);
            coin.sprite = IconKit.Get(Icon.Credits);
            var credits = UiKit.Label(panel, UiKit.Font, Width - 222, 20, 196, 48, 30, UiKit.Selection, TextRole.Value, true, TextAlignmentOptions.MidlineLeft);
            wallet = credits.gameObject.AddComponent<CountUp>();
            title = UiKit.Label(panel, UiKit.Font, 32, 18, 420, 52, 38, UiKit.Paper, true);
            for (int i = 0; i < tabs.Length; i++)
            {
                var kind = (Tab)i;
                var (button, label) = UiKit.Button(panel, UiKit.Font, 32 + i * 200, 82, 188, 44, () => Show(kind));
                tabs[i] = button;
                tabLabels[i] = label;
            }
            for (int i = 0; i < cards.Length; i++) cards[i] = BuildCard(i);
            // Footer row below the card grid with a fixed gap: key hints left, "Back" right. Status messages go to the
            // HUD toast area above the panel, never over cards or buttons.
            float footerY = CardsTop + 2 * (CardH + CardGap) + 4;
            footer = UiKit.Label(panel, UiKit.Font, 32, footerY, Width - 500, 44, 14, UiKit.Muted, TextRole.Hint);
            (pageButton, pageLabel) = UiKit.Button(panel, UiKit.Font, Width - 422, footerY, 190, 44, NextPage);
            var (_, close) = UiKit.Button(panel, UiKit.Font, Width - 222, footerY, 190, 44, () => mining.CloseMenu());
            closeLabel = close;
            veil.gameObject.SetActive(false);
        }

        private Card BuildCard(int index)
        {
            float x = 32 + (index % 3) * (CardW + CardGap), y = CardsTop + (index / 3) * (CardH + CardGap);
            var frame = UiKit.Box(panel, x, y, CardW, CardH, UiKit.DeepTile);
            UiKit.Round(frame, 26);
            ScreenKit.Rim(frame, new Color32(58, 224, 255, 60));
            var card = new Card { Root = frame.rectTransform, Frame = frame };
            var badge = UiKit.Box(card.Root, 14, 14, 64, 64, UiKit.NavyLight);
            UiKit.Round(badge, 32);
            card.Icon = UiKit.Box(badge.rectTransform, 6, 6, 52, 52, Color.white);
            card.Name = UiKit.Label(card.Root, UiKit.Font, 88, 14, CardW - 100, 30, 20, UiKit.Paper, TextRole.Heading, true);
            card.Level = UiKit.Label(card.Root, UiKit.Font, 88, 44, CardW - 100, 34, 13, UiKit.Mint, TextRole.Body);
            // Effect text ends 6 px above the buy button (button top = CardH - 56).
            card.Effect = UiKit.Label(card.Root, UiKit.Font, 16, 80, CardW - 32, CardH - 56 - 6 - 80, 13, UiKit.Paper, TextRole.Body, false, TextAlignmentOptions.TopLeft);
            var (buy, action) = UiKit.Button(card.Root, UiKit.Font, 16, CardH - 56, CardW - 32, 42, () => Choose(index));
            card.Buy = buy;
            card.Action = action;
            // Cancel button of an open vehicle order, right of the (then narrower) buy button; hidden otherwise.
            var (cancel, cancelLabel) = UiKit.Button(card.Root, UiKit.Font, 16 + HalfButton + 8, CardH - 56, HalfButton, 42, () => CancelAt(index));
            card.Cancel = cancel;
            card.CancelLabel = cancelLabel;
            cancel.gameObject.SetActive(false);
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
            float width = shown ? HalfButton : CardW - 32;
            var rect = (RectTransform)card.Buy.transform;
            if (Mathf.Approximately(rect.rect.width, width)) return;
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            card.Action.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width - 16);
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
                mining.Equipment.Tools.ScannerLevel * 50021 ^ OrderSignature() * 92821;
            wallet.Set(freight.Credits, "{0}");
            if (signature == lastSignature) return;
            lastSignature = signature;
            title.text = Localization.Text("bank.title");
            string[] names = { Localization.Text("bank.tools"), Localization.Text("bank.upgrades"), Localization.Text("bank.garage") };
            for (int i = 0; i < tabs.Length; i++)
            {
                tabLabels[i].text = names[i];
                ((Image)tabs[i].targetGraphic).color = i == (int)tab ? (Color)UiKit.Cyan : (Color)UiKit.DeepTile;
                tabLabels[i].color = i == (int)tab ? new Color32(14, 24, 52, 255) : UiKit.Paper;
                ScreenKit.Rim(tabs[i].targetGraphic, i == (int)tab ? UiKit.CyanGlow : new Color32(255, 255, 255, 40), i == (int)tab ? 4 : 2);
            }
            Fill(freight);
            if (page > 0 && pageStart >= offers) { page = 0; Fill(freight); }
            int used = Mathf.Clamp(offers - pageStart, 0, cards.Length);
            for (int i = 0; i < cards.Length; i++) cards[i].Root.gameObject.SetActive(i < used);
            pageButton.gameObject.SetActive(Pages > 1);
            pageLabel.text = Localization.Format("bank.page", page + 1, Pages) + "  ▶";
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
                card.Icon.sprite = unlocked || owned ? GameIcons.Tool(tool) : IconKit.Get(Icon.Lock);
                card.Name.text = spec.Name;
                int level = tools.Level(tool);
                card.Level.text = owned ? Localization.Format("bank.level", level, MiningTools.MaxStage) + "  " + Stars(level, MiningTools.MaxStage)
                    : unlocked ? Localization.Format("bank.price", spec.Price)
                    : freight.CompletedContracts < spec.RequiredContracts ? Localization.Format("bank.lockedAfter", spec.RequiredContracts)
                    : Localization.Format("alien.delivered", spec.DeliveredCubicMetres, spec.DeliveredMaterial.Name());
                // Absolute values of the stage the crew member owns (stage 0 before buying).
                card.Effect.text = $"{spec.Description}\n<color=#DAE0F8>{BankToolCards.Summary(tool, level)}</color>";
                // Shortcut keys: 1–3 and 7–9 for the first six tools; stages are bought on the upgrade tab (4).
                string key = i < 3 ? $"{i + 1}  " : i < 6 ? $"{i + 4}  " : string.Empty;
                card.Action.text = tool == tools.Active ? Localization.Text("bank.equipped")
                    : owned ? $"{key}{Localization.Text("bank.equip")}" : !unlocked ? Localization.Text("bank.locked")
                    : $"{key}{Localization.Text("bank.buy")} · {spec.Price}";
                card.Buy.interactable = tool != tools.Active && (owned || (unlocked && freight.Credits >= spec.Price));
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
            card.Icon.sprite = GameIcons.Tool(tool);
            card.Name.text = spec.Name;
            card.Level.text = Localization.Format("bank.level", level, MiningTools.MaxStage) + "  " + Stars(level, MiningTools.MaxStage);
            card.Effect.text = BankToolCards.Effect(tool, level);
            card.Action.text = BankToolCards.Action(tools, tool, freight, tool == tools.Active);
            card.Buy.interactable = tools.NextUnlocked(tool, freight) && freight.Credits >= tools.UpgradePrice(tool);
            actions.Add(() => mining.ChooseToolLevel(tool));
        }

        private void FillCapacity(Progression.EarthFreight freight)
        {
            var card = NextCard();
            if (card == null) return;
            var upgrades = mining.Equipment.Upgrades;
            var axis = UpgradeAxis.Capacity;
            int level = upgrades.Level(axis), max = upgrades.Catalog.MaxLevel(axis);
            card.Icon.sprite = IconKit.Get(Icon.Backpack);
            card.Name.text = upgrades.Catalog.Name(axis);
            card.Level.text = Localization.Format("bank.level", level, max);
            string now = Describe(axis, upgrades.Catalog.Step(axis, level).Value);
            card.Effect.text = upgrades.IsMaxed(axis) ? $"{now}\n<color=#80ECC4>{Localization.Text("bank.maxed")}</color>"
                : $"{now} → <b>{Describe(axis, upgrades.Catalog.Step(axis, level + 1).Value)}</b>";
            bool open = !upgrades.IsMaxed(axis) && upgrades.NextUnlocked(axis, freight);
            card.Action.text = upgrades.IsMaxed(axis) ? Localization.Text("bank.maxed")
                : !open ? Localization.Format("bank.lockedAfter", upgrades.NextRequiredContracts(axis))
                : $"6  {Localization.Text("bank.buy")} · {upgrades.NextPrice(axis)}";
            card.Buy.interactable = open && freight.Credits >= upgrades.NextPrice(axis);
            actions.Add(() => mining.ChooseUpgrade(axis));
        }

        private void FillScanner(Progression.EarthFreight freight, MiningTools tools)
        {
            var card = NextCard();
            if (card == null) return;
            bool open = MiningTools.ScannerUnlocked(freight);
            int level = tools.ScannerLevel, price = tools.ScannerUpgradePrice;
            card.Icon.sprite = IconKit.Get(open ? Icon.Radius : Icon.Lock);
            card.Name.text = Localization.Text("bank.scanner");
            card.Level.text = open ? Localization.Format("bank.level", level, HandToolCatalog.ScannerMaxLevel) + "  " +
                    Stars(level, HandToolCatalog.ScannerMaxLevel)
                : Localization.Format("bank.lockedAfter", HandToolCatalog.ScannerUnlockContracts);
            card.Effect.text = BankToolCards.ScannerEffect(level);
            card.Action.text = !open ? Localization.Text("bank.locked") : price <= 0 ? Localization.Text("bank.maxed")
                : $"{Localization.Text("bank.buy")} · {price}";
            card.Buy.interactable = open && price > 0 && freight.Credits >= price;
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
            card.Icon.sprite = IconKit.Get(open ? Icon.Dynamite : Icon.Lock);
            card.Name.text = Localization.Text("bank.dynamite");
            card.Level.text = open ? Localization.Format("bank.dynamiteStock", stock.Count(kind), Consumables.MaxStack)
                : Localization.Format("bank.lockedAfter", Consumables.RequiredContracts(kind));
            card.Effect.text = UiText.Keys(Localization.Format("bank.dynamiteHint", stock.BlastRadius.ToString("0.#")));
            card.Action.text = !open ? Localization.Text("bank.locked") : bundle == 0 ? Localization.Text("bank.dynamiteFull")
                : $"5  {Localization.Format("bank.dynamiteBuy", bundle)} · {price}";
            card.Buy.interactable = open && bundle > 0 && freight.Credits >= price;
            actions.Add(() => mining.ChooseConsumable(kind));
        }

        private void FillBlast(Card blast, Progression.EarthFreight freight, Consumables stock)
        {
            int level = stock.BlastLevel, max = Consumables.MaxBlastLevel;
            blast.Icon.sprite = IconKit.Get(Icon.Radius, new Color32(235, 64, 52, 255));
            blast.Name.text = Localization.Text("bank.blast");
            blast.Level.text = Localization.Format("bank.level", level, max) + "  " + Stars(level, max);
            string now = $"{stock.BlastRadius:0.#} m";
            blast.Effect.text = stock.BlastMaxed ? $"{now}\n<color=#80ECC4>{Localization.Text("bank.maxed")}</color>"
                : $"{now} → <b>{Consumables.BlastRadiusAt(level + 1):0.#} m</b>";
            bool open = Consumables.Unlocked(ConsumableKind.Dynamite, freight);
            blast.Action.text = stock.BlastMaxed ? Localization.Text("bank.maxed") : !open ? Localization.Text("bank.locked")
                : $"{Localization.Text("bank.buy")} · {stock.NextBlastPrice}";
            blast.Buy.interactable = open && !stock.BlastMaxed && freight.Credits >= stock.NextBlastPrice;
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
                card.Icon.sprite = IconKit.Get(!unlocked && !owned ? Icon.Lock : kind == VehicleKind.HoverBike ? Icon.Bike
                    : kind == VehicleKind.DriftCollector ? Icon.Collector : kind == VehicleKind.CrystalCrawler ? Icon.Crawler
                    : spec.Heavy ? Icon.Machine : Icon.Hauler);
                if (owned && spec.Upgradable)
                {
                    // Plan 3.4: the card sells the next stage of this one vehicle type (price, contract gate, effect).
                    int level = mining.Vehicles.Level(kind), max = spec.MaxLevel, price = spec.UpgradePrice(level);
                    var block = mining.Vehicles.UpgradeState(kind, freight, true);
                    card.Name.text = spec.Name;
                    card.Level.text = Localization.Format("bank.vehicleStage", level, max, spec.Name) + "  " + Stars(level, max);
                    bool maxed = block == UpgradeBlock.MaxLevel || level >= max;
                    string stage = StageText(kind, maxed ? level : level + 1);
                    card.Effect.text = maxed ? $"{stage}\n<color=#80ECC4>{Localization.Text("vehicle.upgradeMax")}</color>"
                        : $"<b>{stage}</b>";
                    card.Action.text = maxed ? Localization.Text("vehicle.upgradeMax")
                        : block == UpgradeBlock.Contracts ? Localization.Format("vehicle.upgradeLocked", level + 1, spec.UpgradeContracts(level))
                        : $"{Localization.Text("bank.buy")} · {price}";
                    card.Buy.interactable = block == UpgradeBlock.Ok;
                    actions.Add(() => mining.UpgradeVehicle(kind));
                    continue;
                }
                card.Name.text = spec.Name;
                if (!owned && mining.Vehicles.OrderOpen(kind))
                {
                    // Plan 4.1: an open build order (workshop or this garage) locks the buy button; cancelling refunds 100 %.
                    FillOrder(card, kind, spec);
                    continue;
                }
                card.Level.text = owned ? Localization.Text("bank.parked") : unlocked ? Localization.Format("bank.price", spec.Price)
                    : freight.CompletedContracts < spec.RequiredContracts ? Localization.Format("bank.lockedAfter", spec.RequiredContracts)
                    : Localization.Format("alien.delivered", spec.DeliveredCubicMetres, spec.DeliveredMaterial.Name());
                card.Effect.text = spec.Description + $"\n<color=#DAE0F8>{UiText.Keys(Localization.Text("bank.rideHint"))}</color>";
                card.Action.text = owned ? Localization.Text("bank.owned") : !unlocked ? Localization.Text("bank.locked")
                    : $"{Localization.Text("bank.buy")} · {spec.Price}";
                card.Buy.interactable = !owned && unlocked && freight.Credits >= spec.Price;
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
                card.Icon.sprite = IconKit.Get(Icon.Lock);
                card.Name.text = Localization.Text(name);
                card.Level.text = Localization.Format("bank.act", act);
                card.Effect.text = Localization.Text("bank.prepared");
                card.Action.text = Localization.Text("bank.soon");
                card.Buy.interactable = false;
                actions.Add(null);
            }
        }

        /// <summary>
        /// Card of a vehicle with an open build order: "In Fertigung · n s" or "Ausfahrt blockiert · … wartet", the buy
        /// button locked ("Auftrag läuft"), the cancel button beside it.
        /// </summary>
        private void FillOrder(Card card, VehicleKind kind, VehicleSpec spec)
        {
            var bay = mining.Vehicles;
            card.Level.text = bay.OrderWaiting(kind) ? Localization.Format("vehicle.exitBlocked", spec.Name)
                : Localization.Format("vehicle.building", bay.OrderRemaining(kind).ToString("0.0"));
            card.Effect.text = spec.Description;
            card.Action.text = Localization.Text("vehicle.orderPending");
            card.Buy.interactable = false;
            actions.Add(null);
            card.OnCancel = () => CancelOrder(kind);
            card.CancelLabel.text = Localization.Text("bank.cancelOrder");
            card.Cancel.interactable = true;
            ShowCancel(card, true);
        }

        /// <summary>Bank text of a vehicle stage ("vehicle.stage.&lt;Kind&gt;.&lt;n&gt;"); empty for unknown stages.</summary>
        private static string StageText(VehicleKind kind, int level)
        {
            string key = VehicleUpgrades.StageKey(kind, level);
            return key != null ? Localization.Text(key) : string.Empty;
        }

        private void FillRobot(Card robot)
        {
            robot.Icon.sprite = IconKit.Get(Icon.Machine);
            robot.Name.text = Localization.Text("bank.robot");
            robot.Level.text = Localization.Format("bank.robotPrice", mining.Elevator.RobotSettings.Price);
            robot.Effect.text = Localization.Text("bank.robotHint");
            robot.Action.text = Localization.Text("bank.onPlanet");
            robot.Buy.interactable = false;
            actions.Add(null);
        }

        private void FillGiant(Card giant)
        {
            {
                bool giantOpen = mining.Fleet != null && mining.Fleet.Unlocked;
                giant.Icon.sprite = IconKit.Get(giantOpen ? Icon.Machine : Icon.Lock);
                giant.Name.text = Localization.Text("bank.giantRobot");
                giant.Level.text = giantOpen ? UiText.Keys(Localization.Format("bank.giantRobotPrice", Machines.RobotCatalog.Giant.Price))
                    : Localization.Format("bank.lockedAfter", Machines.RobotCatalog.Giant.UnlockAfterContracts);
                giant.Effect.text = Localization.Text("bank.giantRobotHint");
                giant.Action.text = Localization.Text("bank.onPlanet");
                giant.Buy.interactable = false;
                actions.Add(null);
            }
        }

        private static string Stars(int level, int max)
        {
            var text = new System.Text.StringBuilder("<color=#FFD23F>");
            for (int i = 0; i < max; i++) text.Append(i < level ? '●' : '○');
            return text.Append("</color>").ToString();
        }

        private static string Describe(UpgradeAxis axis, float value) =>
            axis == UpgradeAxis.Capacity ? $"{value:0} m³" : $"×{value:0.##}";
    }
}
