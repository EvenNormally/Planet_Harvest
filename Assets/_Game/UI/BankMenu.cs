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
        private const float Width = 900, Height = 600, CardW = 272, CardH = 184;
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
        private TextMeshProUGUI title, footer, status, closeLabel;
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
            panel = UiKit.Panel(veil, "Bankkarte", new Vector2(Width, Height), UiKit.Ink);
            var coin = UiKit.Box(panel, Width - 270, 24, 40, 40, Color.white);
            coin.sprite = IconKit.Get(Icon.Credits);
            var credits = UiKit.Label(panel, UiKit.Font, Width - 222, 20, 196, 48, 30, UiKit.Selection, true, TextAlignmentOptions.MidlineLeft);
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
            footer = UiKit.Label(panel, UiKit.Font, 32, Height - 56, 560, 36, 15, UiKit.Muted);
            status = UiKit.Label(panel, UiKit.Font, Width - 300, 64, 270, 24, 14, UiKit.Mint, false, TextAlignmentOptions.MidlineRight);
            var (_, close) = UiKit.Button(panel, UiKit.Font, Width - 220, Height - 64, 190, 44, () => mining.CloseMenu());
            closeLabel = close;
            veil.gameObject.SetActive(false);
        }

        private Card BuildCard(int index)
        {
            float x = 32 + (index % 3) * (CardW + 14), y = 142 + (index / 3) * (CardH + 14);
            var frame = UiKit.Box(panel, x, y, CardW, CardH, UiKit.Navy);
            UiKit.Round(frame, 26);
            var card = new Card { Root = frame.rectTransform, Frame = frame };
            var badge = UiKit.Box(card.Root, 14, 14, 64, 64, UiKit.NavyLight);
            UiKit.Round(badge, 32);
            card.Icon = UiKit.Box(badge.rectTransform, 6, 6, 52, 52, Color.white);
            card.Name = UiKit.Label(card.Root, UiKit.Font, 88, 14, CardW - 100, 30, 20, UiKit.Paper, true);
            card.Level = UiKit.Label(card.Root, UiKit.Font, 88, 44, CardW - 100, 34, 14, UiKit.Mint);
            card.Effect = UiKit.Label(card.Root, UiKit.Font, 16, 84, CardW - 32, 50, 15, UiKit.Paper, false, TextAlignmentOptions.TopLeft);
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
                (int)Localization.Language;
            wallet.Set(freight.Credits, "{0}");
            if (signature == lastSignature) return;
            lastSignature = signature;
            title.text = Localization.Text("bank.title");
            string[] names = { Localization.Text("bank.tools"), Localization.Text("bank.upgrades"), Localization.Text("bank.garage") };
            for (int i = 0; i < tabs.Length; i++)
            {
                tabLabels[i].text = names[i];
                ((Image)tabs[i].targetGraphic).color = i == (int)tab ? (Color)UiKit.Selection : (Color)UiKit.Slate;
                tabLabels[i].color = i == (int)tab ? new Color32(30, 30, 70, 255) : UiKit.Paper;
            }
            actions.Clear();
            int used = tab switch { Tab.Tools => FillTools(freight), Tab.Upgrades => FillUpgrades(freight), _ => FillGarage(freight) };
            for (int i = 0; i < cards.Length; i++) cards[i].Root.gameObject.SetActive(i < used);
            footer.text = Localization.Text("bank.footer");
            closeLabel.text = Localization.Text("bank.close");
            status.text = mining.BuildMessage;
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
                card.Level.text = owned ? Localization.Text("bank.owned") : unlocked ? $"{spec.Price} Credits"
                    : Localization.Format("bank.lockedAfter", spec.RequiredContracts);
                var current = MiningTools.Spec(tools.Active);
                card.Effect.text = $"{spec.Description}\n<color=#C4CAE8>{current.Reach:0} m → <b>{spec.Reach:0} m</b>  ·  " +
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
            return UpgradeCatalog.AxisCount;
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
                card.Icon.sprite = IconKit.Get(!unlocked && !owned ? Icon.Lock : kind == VehicleKind.HoverBike ? Icon.Bike : Icon.Hauler);
                card.Name.text = spec.Name;
                card.Level.text = owned ? Localization.Text("bank.parked") : unlocked ? $"{spec.Price} Credits"
                    : Localization.Format("bank.lockedAfter", spec.RequiredContracts);
                card.Effect.text = spec.Description + $"\n<color=#C4CAE8>{Localization.Text("bank.rideHint")}</color>";
                card.Action.text = owned ? Localization.Text("bank.owned") : !unlocked ? Localization.Text("bank.locked")
                    : $"{Localization.Text("bank.buy")} · {spec.Price}";
                card.Buy.interactable = !owned && unlocked && freight.Credits >= spec.Price;
                actions.Add(() => mining.ChooseVehicle(kind));
            }
            // The drill robot is placed on the planet with J; the big rigs are prepared for acts 5 and 6.
            var robot = cards[used++];
            robot.Icon.sprite = IconKit.Get(Icon.Machine);
            robot.Name.text = Localization.Text("bank.robot");
            robot.Level.text = $"{mining.Elevator.RobotSettings.Price} Credits · J";
            robot.Effect.text = Localization.Text("bank.robotHint");
            robot.Action.text = Localization.Text("bank.onPlanet");
            robot.Buy.interactable = false;
            actions.Add(null);
            foreach (var (name, act) in new[] { ("Laser-Bohrturm", 5), ("Seismik-Hammer", 5), ("Kernbohrturm", 6) })
            {
                var card = cards[used++];
                card.Icon.sprite = IconKit.Get(Icon.Lock);
                card.Name.text = name;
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
