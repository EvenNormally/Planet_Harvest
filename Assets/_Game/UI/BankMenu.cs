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
        private sealed class Card
        {
            public RectTransform Root;
            public Image Icon, Frame;
            public TextMeshProUGUI Name, Level, Effect, Action;
            public Button Buy;
        }

        private enum Tab { Tools, Upgrades, Garage }
        private EarthMining mining;
        private RectTransform veil, panel;
        private TextMeshProUGUI title, footer, closeLabel;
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
            footer = UiKit.Label(panel, UiKit.Font, 32, footerY, Width - 300, 44, 14, UiKit.Muted, TextRole.Hint);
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
            card.Root.gameObject.AddComponent<Punch>();
            return card;
        }

        private void Choose(int index)
        {
            if (index < actions.Count) actions[index]?.Invoke();
            cards[index].Root.GetComponent<Punch>().Play();
            lastSignature = int.MinValue;
        }

        /// <summary>Opens a tab by index (0 tools, 1 upgrades, 2 vehicles &amp; machines); used by tests and screenshots.</summary>
        public void ShowTab(int index) => Show((Tab)Mathf.Clamp(index, 0, 2));

        private void Show(Tab next)
        {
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
                mining.Equipment.Consumables.Revision * 1009 ^ (int)Localization.Language;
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
            actions.Clear();
            int used = tab switch { Tab.Tools => FillTools(freight), Tab.Upgrades => FillUpgrades(freight), _ => FillGarage(freight) };
            for (int i = 0; i < cards.Length; i++) cards[i].Root.gameObject.SetActive(i < used);
            footer.text = UiText.Keys(Localization.Text("bank.footer"));
            closeLabel.text = Localization.Text("bank.close");
            if (select && EventSystem.current) EventSystem.current.SetSelectedGameObject(cards[0].Buy.gameObject);
        }

        private int FillTools(Progression.EarthFreight freight)
        {
            var tools = mining.Equipment.Tools;
            Icon[] icons = { Icon.Drill, Icon.Laser, Icon.Glove, Icon.Trunk, Icon.Plasma, Icon.Rotor };
            for (int i = 0; i < MiningTools.Count; i++)
            {
                var tool = (MiningTool)i;
                var spec = MiningTools.Spec(tool);
                bool owned = tools.Owns(tool), unlocked = MiningTools.Unlocked(tool, freight);
                var card = cards[i];
                card.Icon.sprite = IconKit.Get(unlocked || owned ? icons[i] : Icon.Lock);
                card.Name.text = spec.Name;
                card.Level.text = owned ? Localization.Text("bank.owned") : unlocked ? Localization.Format("bank.price", spec.Price)
                    : Localization.Format("bank.lockedAfter", spec.RequiredContracts);
                var current = MiningTools.Spec(tools.Active);
                card.Effect.text = $"{spec.Description}\n<color=#DAE0F8>{current.Reach:0} m → <b>{spec.Reach:0} m</b>  ·  " +
                    $"{1 / current.RepeatSeconds:0.#}/s → <b>{1 / spec.RepeatSeconds:0.#}/s</b></color>";
                string key = i < 3 ? (i + 1).ToString() : (i + 4).ToString();
                card.Action.text = tool == tools.Active ? Localization.Text("bank.equipped")
                    : owned ? $"{key}  {Localization.Text("bank.equip")}" : !unlocked ? Localization.Text("bank.locked")
                    : $"{key}  {Localization.Text("bank.buy")} · {spec.Price}";
                card.Buy.interactable = tool != tools.Active && (owned || (unlocked && freight.Credits >= spec.Price));
                actions.Add(() => mining.ChooseTool(tool));
            }
            return MiningTools.Count;
        }

        private int FillUpgrades(Progression.EarthFreight freight)
        {
            var upgrades = mining.Equipment.Upgrades;
            Icon[] icons = { Icon.Radius, Icon.Speed, Icon.Backpack };
            for (int i = 0; i < UpgradeCatalog.AxisCount; i++)
            {
                var axis = (UpgradeAxis)i;
                int level = upgrades.Level(axis), max = upgrades.Catalog.MaxLevel(axis);
                var card = cards[i];
                card.Icon.sprite = IconKit.Get(icons[i]);
                card.Name.text = upgrades.Catalog.Name(axis);
                card.Level.text = Localization.Format("bank.level", level, max) + "  " + Stars(level, max);
                string now = Describe(axis, upgrades.Catalog.Step(axis, level).Value);
                card.Effect.text = upgrades.IsMaxed(axis) ? $"{now}\n<color=#80ECC4>{Localization.Text("bank.maxed")}</color>"
                    : $"{now} → <b>{Describe(axis, upgrades.Catalog.Step(axis, level + 1).Value)}</b>";
                card.Action.text = upgrades.IsMaxed(axis) ? Localization.Text("bank.maxed")
                    : $"{i + 4}  {Localization.Text("bank.buy")} · {upgrades.NextPrice(axis)}";
                card.Buy.interactable = !upgrades.IsMaxed(axis) && freight.Credits >= upgrades.NextPrice(axis);
                actions.Add(() => mining.ChooseUpgrade(axis));
            }
            return UpgradeCatalog.AxisCount + FillConsumables(freight, UpgradeCatalog.AxisCount);
        }

        /// <summary>Dynamite bundle and the Sprengladung (blast charge) upgrade, after the tool upgrades.</summary>
        private int FillConsumables(Progression.EarthFreight freight, int first)
        {
            var stock = mining.Equipment.Consumables;
            var kind = ConsumableKind.Dynamite;
            var card = cards[first];
            int bundle = stock.NextBundle(kind), price = stock.NextBundlePrice(kind);
            card.Icon.sprite = IconKit.Get(Icon.Dynamite);
            card.Name.text = Localization.Text("bank.dynamite");
            card.Level.text = Localization.Format("bank.dynamiteStock", stock.Count(kind), Consumables.MaxStack);
            card.Effect.text = UiText.Keys(Localization.Format("bank.dynamiteHint", stock.BlastRadius.ToString("0.#")));
            card.Action.text = bundle == 0 ? Localization.Text("bank.dynamiteFull")
                : $"{Localization.Format("bank.dynamiteBuy", bundle)} · {price}";
            card.Buy.interactable = bundle > 0 && freight.Credits >= price;
            actions.Add(() => mining.ChooseConsumable(kind));
            var blast = cards[first + 1];
            int level = stock.BlastLevel, max = Consumables.MaxBlastLevel;
            blast.Icon.sprite = IconKit.Get(Icon.Radius, new Color32(235, 64, 52, 255));
            blast.Name.text = Localization.Text("bank.blast");
            blast.Level.text = Localization.Format("bank.level", level, max) + "  " + Stars(level, max);
            string now = $"{stock.BlastRadius:0.#} m";
            blast.Effect.text = stock.BlastMaxed ? $"{now}\n<color=#80ECC4>{Localization.Text("bank.maxed")}</color>"
                : $"{now} → <b>{Consumables.BlastRadiusAt(level + 1):0.#} m</b>";
            blast.Action.text = stock.BlastMaxed ? Localization.Text("bank.maxed")
                : $"{Localization.Text("bank.buy")} · {stock.NextBlastPrice}";
            blast.Buy.interactable = !stock.BlastMaxed && freight.Credits >= stock.NextBlastPrice;
            actions.Add(() => mining.ChooseBlastUpgrade());
            return 2;
        }

        private int FillGarage(Progression.EarthFreight freight)
        {
            int used = 0;
            for (int i = 0; i < VehicleBay.Count; i++)
            {
                var kind = (VehicleKind)i;
                var spec = VehicleBay.Spec(kind);
                bool owned = mining.Vehicles.Owned(kind), unlocked = VehicleBay.Unlocked(kind, freight);
                var card = cards[used++];
                card.Icon.sprite = IconKit.Get(!unlocked && !owned ? Icon.Lock : kind == VehicleKind.HoverBike ? Icon.Bike
                    : spec.Heavy ? Icon.Machine : Icon.Hauler);
                card.Name.text = spec.Name;
                card.Level.text = owned ? Localization.Text("bank.parked") : unlocked ? Localization.Format("bank.price", spec.Price)
                    : Localization.Format("bank.lockedAfter", spec.RequiredContracts);
                card.Effect.text = spec.Description + $"\n<color=#DAE0F8>{UiText.Keys(Localization.Text("bank.rideHint"))}</color>";
                card.Action.text = owned ? Localization.Text("bank.owned") : !unlocked ? Localization.Text("bank.locked")
                    : $"{Localization.Text("bank.buy")} · {spec.Price}";
                card.Buy.interactable = !owned && unlocked && freight.Credits >= spec.Price;
                actions.Add(() => mining.ChooseVehicle(kind));
            }
            // The drill robot is placed on the planet with J; the big rigs are prepared for acts 5 and 6.
            var robot = cards[used++];
            robot.Icon.sprite = IconKit.Get(Icon.Machine);
            robot.Name.text = Localization.Text("bank.robot");
            robot.Level.text = Localization.Format("bank.robotPrice", mining.Elevator.RobotSettings.Price);
            robot.Effect.text = Localization.Text("bank.robotHint");
            robot.Action.text = Localization.Text("bank.onPlanet");
            robot.Buy.interactable = false;
            actions.Add(null);
            // Großmaschinen: the giant robot is placed on the planet with H (build mode), like the drill robot.
            if (used < cards.Length)
            {
                var giant = cards[used++];
                bool giantOpen = mining.Fleet != null && mining.Fleet.Unlocked;
                giant.Icon.sprite = IconKit.Get(giantOpen ? Icon.Machine : Icon.Lock);
                giant.Name.text = Localization.Text("bank.giantRobot");
                giant.Level.text = giantOpen ? UiText.Keys(Localization.Format("bank.giantRobotPrice", Machines.GiantRobotSpec.Price))
                    : Localization.Format("bank.lockedAfter", Machines.GiantRobotSpec.UnlockAfterContracts);
                giant.Effect.text = Localization.Text("bank.giantRobotHint");
                giant.Action.text = Localization.Text("bank.onPlanet");
                giant.Buy.interactable = false;
                actions.Add(null);
            }
            // The garage shows as many prepared rigs as cards remain.
            foreach (var (name, act) in new[] { ("bank.machineLaser", 5), ("bank.machineSeismic", 5), ("bank.machineCore", 6) })
            {
                if (used >= cards.Length) break;
                var card = cards[used++];
                card.Icon.sprite = IconKit.Get(Icon.Lock);
                card.Name.text = Localization.Text(name);
                card.Level.text = Localization.Format("bank.act", act);
                card.Effect.text = Localization.Text("bank.prepared");
                card.Action.text = Localization.Text("bank.soon");
                card.Buy.interactable = false;
                actions.Add(null);
            }
            return used;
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
