using PlanetHarvest.Buildings;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// The one window of every building, beam chain and robot (FieldMenu.Building, ENTSCHEIDUNGEN.md #246). Always the same
    /// places: on top picture, name, level and one sentence that says what the device does now with the button that helps;
    /// on the left what it is for, its numbers and its content; in the middle its special part, its connections and a short
    /// guide; on the right the actions in a fixed order (main action, second action, on/off, upgrade, move, dismantle).
    /// E again runs the main action, Esc/B closes. All commands go through <see cref="EarthMining"/> and the registry, so a
    /// guest asks the host. Texts are rebuilt four times a second while it is open and at once after every click.
    /// </summary>
    public sealed class BuildingScreen : MonoBehaviour
    {
        public const string ObjectName = "Gebäudefenster";
        public const string MainButton = "Aktion:Haupt", SecondButton = "Aktion:Zweit", SwitchButton = "Aktion:Schalter", UpgradeButton = "Aktion:Ausbauen",
            MoveButton = "Aktion:Versetzen", DemolishButton = "Aktion:Abreissen", FixButton = "Aktion:Lösung", CloseButton = "Fenster:Schließen",
            TabPrefix = "Reiter:";
        public enum Tab { Special, Links, Route, Help }

        private const float Width = 1240, Height = 690, BodyY = 118, BodyHeight = 522;
        private const float LeftX = 20, LeftWidth = 250, MiddleX = 284, MiddleWidth = 700, RightX = 998, RightWidth = 222;
        private const float TabStep = 176, TabHeight = 32, PartY = BodyY + TabHeight + 10, PartHeight = BodyHeight - TabHeight - 10;
        private const float RefreshSeconds = .25f, ConfirmSeconds = 4, MessageSeconds = 7;
        private const int FactRows = 4, ContentRows = 12;

        private EarthMining mining;
        private RectTransform veil;
        private Image picture, lamp, sentence, storeFill;
        private TextMeshProUGUI title, level, status, fixLabel, closeLabel, purpose, factHeading, contentHeading, storeText, footer, message,
            mainLabel, secondLabel, switchLabel, upgradeHeading, upgradeFacts, upgradeLabel, upgradeNote, moveLabel, demolishLabel, demolishNote;
        private Button fix, main, second, power, upgrade, move, demolish;
        private GameObject storeGroup;
        private readonly TextMeshProUGUI[] factNames = new TextMeshProUGUI[FactRows], factValues = new TextMeshProUGUI[FactRows];
        private readonly Image[] contentIcons = new Image[ContentRows];
        private readonly TextMeshProUGUI[] contentNames = new TextMeshProUGUI[ContentRows], contentValues = new TextMeshProUGUI[ContentRows];
        private readonly Button[] tabs = new Button[4];
        private readonly TextMeshProUGUI[] tabLabels = new TextMeshProUGUI[4];
        private readonly DevicePart[] specials = new DevicePart[11];
        private readonly CardFact[] facts = new CardFact[8];
        private readonly UpgradeFact[] steps = new UpgradeFact[6];
        private LinksPanel links;
        private HelpPanel help;
        private RoutePart route;
        private DevicePart special;
        private DeviceTarget shown;
        private SheetStatus state;
        private bool open;
        private float refreshAt, confirmUntil, openedAt;
        private int openedFrame;

        public Tab Current { get; private set; }
        public LinksPanel Links => links;
        /// <summary>A text field of the window has the keyboard.</summary>
        public bool Editing => open && route != null && route.Editing;
        /// <summary>Status sentence as shown (tests).</summary>
        public string StatusText => status.text;
        public SheetStatus State => state;

        // ------------------------------------------------------------------ building the window

        public void Initialize(EarthMining owner, RectTransform screen)
        {
            mining = owner;
            veil = ScreenKit.Veil(screen, ObjectName, out var card, new Vector2(Width, Height));
            var background = card.gameObject.AddComponent<Image>();
            background.color = UiKit.Deep;
            background.raycastTarget = true;
            UiKit.Round(background, 30);
            ScreenKit.Rim(background, new Color32(58, 224, 255, 110), 3);

            picture = UiKit.Box(card, 24, 16, 88, 88, Color.white);
            picture.name = "Bild";
            picture.preserveAspect = true;
            title = Text(card, "Titel", 124, 12, 620, 38, 28, UiKit.Paper, TextRole.Title, true);
            level = Text(card, "Stufe", 760, 14, 180, 34, 17, UiKit.Selection, TextRole.Value, true, TextAlignmentOptions.MidlineRight);
            TextMeshProUGUI label;
            Button close;
            (close, closeLabel) = Pill(card, CloseButton, Width - 170, 16, 146, 32, 13, () => mining.CloseMenu());
            sentence = UiKit.Box(card, 124, 56, Width - 148, 46, UiKit.DeepTile);
            sentence.name = "Zustand";
            UiKit.Round(sentence, 14);
            lamp = UiKit.Box(sentence.rectTransform, 14, 14, 18, 18, Color.white);
            lamp.name = "Lampe";
            UiKit.Round(lamp, 9);
            status = Text(sentence.rectTransform, "Satz", 44, 3, Width - 148 - 44 - 250, 40, 17, UiKit.Paper, TextRole.Body, true);
            (fix, fixLabel) = Pill(sentence.rectTransform, FixButton, Width - 148 - 234, 6, 224, 34, 15, () => Fix(state.Fix));

            BuildLeft(card);

            for (int i = 0; i < tabs.Length; i++)
            {
                var tab = (Tab)i;
                (tabs[i], tabLabels[i]) = Pill(card, TabPrefix + tab, MiddleX + i * TabStep, BodyY, TabStep - 8, TabHeight, 14, () => ShowTab(tab));
            }
            specials[(int)SheetPart.Vehicles] = new WorkshopScreen();
            specials[(int)SheetPart.Robots] = new DepotScreen();
            specials[(int)SheetPart.Sorting] = new SorterScreen();
            specials[(int)SheetPart.Routes] = new CourierScreen();
            specials[(int)SheetPart.Teleports] = new TeleportPanel();
            specials[(int)SheetPart.Junction] = new JunctionPart();
            specials[(int)SheetPart.Storage] = new StoragePart();
            specials[(int)SheetPart.Merging] = new MergerPart();
            specials[(int)SheetPart.Dock] = new DockPart();
            specials[(int)SheetPart.Collect] = new CollectorPart();
            links = new LinksPanel();
            help = new HelpPanel();
            route = new RoutePart();
            foreach (var part in specials) part?.Initialize(mining, this, card, MiddleX, PartY, MiddleWidth, PartHeight);
            links.Initialize(mining, this, card, MiddleX, PartY, MiddleWidth, PartHeight);
            help.Initialize(mining, this, card, MiddleX, PartY, MiddleWidth, PartHeight);
            route.Initialize(mining, this, card, MiddleX, PartY, MiddleWidth, PartHeight);

            BuildRight(card);

            footer = ScreenKit.KeyHint(card, 24, Height - 38, 480, TextAlignmentOptions.MidlineLeft);
            footer.name = "Fußzeile";
            message = Text(card, "Meldung", 510, Height - 38, Width - 534, 28, 15, UiKit.Selection, TextRole.Value, true, TextAlignmentOptions.MidlineRight);
        }

        private void BuildLeft(RectTransform card)
        {
            var box = ScreenKit.Panel(card, "Übersicht", LeftX, BodyY, LeftWidth, BodyHeight, 18).rectTransform;
            const float inner = LeftWidth - 28;
            purpose = Text(box, "Zweck", 14, 10, inner, 58, 14, UiKit.Paper, TextRole.Body, false, TextAlignmentOptions.TopLeft);
            factHeading = Text(box, "Kennzahlen", 14, 74, inner, 22, 14, UiKit.Cyan, TextRole.Heading, true);
            for (int i = 0; i < FactRows; i++)
            {
                factNames[i] = Text(box, "Kennzahl", 14, 98 + i * 23, inner * .56f, 22, 13, UiKit.Muted, TextRole.Body);
                factValues[i] = Text(box, "Wert", 14 + inner * .5f, 98 + i * 23, inner * .5f, 22, 13, UiKit.Paper, TextRole.Value, true,
                    TextAlignmentOptions.MidlineRight);
            }
            var store = (RectTransform)new GameObject("Inhalt", typeof(RectTransform)).transform;
            store.SetParent(box, false);
            store.anchorMin = store.anchorMax = store.pivot = new Vector2(0, 1);
            store.anchoredPosition = new Vector2(0, -204);
            store.sizeDelta = new Vector2(LeftWidth, 300);
            storeGroup = store.gameObject;
            contentHeading = Text(store, "Überschrift", 14, 0, inner, 22, 14, UiKit.Cyan, TextRole.Heading, true);
            storeText = Text(store, "Füllstand", 14, 0, inner, 22, 13, UiKit.Paper, TextRole.Value, true, TextAlignmentOptions.MidlineRight);
            storeFill = ScreenKit.Bar(store, 14, 28, inner, 14);
            for (int i = 0; i < ContentRows; i++)
            {
                float y = 50 + i * 22;
                contentIcons[i] = UiKit.Box(store, 14, y, 20, 20, Color.white);
                contentIcons[i].name = "Material";
                contentIcons[i].preserveAspect = true;
                contentNames[i] = Text(store, "Name", 42, y, inner - 104, 21, 13, UiKit.Paper, TextRole.Body);
                contentNames[i].overflowMode = TextOverflowModes.Truncate;
                contentValues[i] = Text(store, "Menge", 14 + inner - 76, y, 76, 21, 13, UiKit.Paper, TextRole.Value, true, TextAlignmentOptions.MidlineRight);
            }
        }

        private void BuildRight(RectTransform card)
        {
            var box = ScreenKit.Panel(card, "Aktionen", RightX, BodyY, RightWidth, BodyHeight, 18).rectTransform;
            const float x = 12, w = RightWidth - 24;
            (main, mainLabel) = Pill(box, MainButton, x, 12, w, 46, 15, () => Do(MainAction));
            (second, secondLabel) = Pill(box, SecondButton, x, 66, w, 36, 14, () => Do(SecondAction));
            (power, switchLabel) = Pill(box, SwitchButton, x, 110, w, 36, 14, Switch);
            upgradeHeading = Text(box, "Ausbauüberschrift", x + 2, 156, w, 22, 14, UiKit.Cyan, TextRole.Heading, true);
            upgradeFacts = Text(box, "Ausbauwerte", x + 2, 180, w, 78, 12, UiKit.Paper, TextRole.Body, false, TextAlignmentOptions.TopLeft);
            (upgrade, upgradeLabel) = Pill(box, UpgradeButton, x, 262, w, 38, 14, Upgrade);
            upgradeNote = Text(box, "Ausbauhinweis", x + 2, 304, w, 38, 12, UiKit.Muted, TextRole.Body, false, TextAlignmentOptions.TopLeft);
            (move, moveLabel) = Pill(box, MoveButton, x, 350, w, 36, 14, () => mining.MoveDevice(shown));
            (demolish, demolishLabel) = Pill(box, DemolishButton, x, 394, w, 36, 14, Demolish);
            demolishNote = Text(box, "Abrisshinweis", x + 2, 436, w, 76, 12, UiKit.Muted, TextRole.Body, false, TextAlignmentOptions.TopLeft);
        }

        private static TextMeshProUGUI Text(RectTransform parent, string name, float x, float y, float w, float h, int size, Color color,
            TextRole role, bool bold = false, TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft)
        {
            var label = UiKit.Label(parent, UiKit.Font, x, y, w, h, size, color, role, bold, alignment);
            label.name = name;
            return label;
        }

        private static (Button button, TextMeshProUGUI label) Pill(RectTransform parent, string name, float x, float y, float w, float h,
            float size, UnityEngine.Events.UnityAction action)
        {
            var pill = ScreenKit.Pill(parent, x, y, w, h, size, action);
            pill.button.name = name;
            return pill;
        }

        // ------------------------------------------------------------------ frame

        private void Update()
        {
            if (!mining) return;
            bool wanted = mining.Menu == FieldMenu.Building && mining.DeviceExists(mining.Device);
            if (wanted != open)
            {
                open = wanted;
                veil.gameObject.SetActive(open);
                if (open)
                {
                    veil.SetAsLastSibling();
                    openedFrame = Time.frameCount;
                    openedAt = Time.unscaledTime;
                    shown = default;
                }
            }
            if (!open) return;
            if (!shown.Same(mining.Device)) Switched();
            else if (Time.unscaledTime >= refreshAt) Refresh();
            if (Time.frameCount > openedFrame && mining.MenuInteract && !Editing) Do(KeyAction);
            var events = EventSystem.current;
            if (open && events && (!events.currentSelectedGameObject || !events.currentSelectedGameObject.activeInHierarchy)) SelectFirst();
        }

        /// <summary>The window shows another device: its special part first, otherwise its connections, otherwise the guide.</summary>
        private void Switched()
        {
            shown = mining.Device;
            confirmUntil = 0;
            special = specials[(int)Special];
            Current = special != null ? Tab.Special : HasLinks ? Tab.Links : Tab.Help;
            links.Refresh(shown);
            links.Choose(false, false);
            Refresh();
            SelectFirst();
        }

        private SheetPart Special => shown.Kind == DeviceKind.Robot ? SheetPart.Robots
            : shown.Kind == DeviceKind.Building ? BuildingSheet.Part(mining.Buildings.Ledger.Find(shown.Id).Kind)
            : Junction != null ? SheetPart.Junction : SheetPart.None;

        private JunctionMast Junction => shown.Kind == DeviceKind.Node && mining.Beams ? mining.Beams.JunctionOf(shown.Line, shown.Node) : null;

        private bool HasLinks => DeviceLinks.HasInlet(mining, shown) || DeviceLinks.HasOutlet(mining, shown);

        /// <summary>Hopper or mast: the whole route it belongs to.</summary>
        private bool HasRoute => shown.Kind == DeviceKind.Node;

        private void SelectFirst()
        {
            var events = EventSystem.current;
            if (!events) return;
            var first = main.gameObject.activeSelf && main.interactable ? main.gameObject : Part?.First;
            events.SetSelectedGameObject(first ? first : tabs[(int)Tab.Help].gameObject);
        }

        private DevicePart Part => Current == Tab.Special ? special : Current == Tab.Links ? links : Current == Tab.Route ? route : help;

        public void ShowTab(Tab tab)
        {
            if (tab == Tab.Special && special == null || tab == Tab.Links && !HasLinks || tab == Tab.Route && !HasRoute) return;
            Current = tab;
            Refresh();
        }

        public void ShowSpecial() => ShowTab(Tab.Special);

        /// <summary>Rebuilds the window now (after a click in one of its parts).</summary>
        public void Redraw(bool select = false)
        {
            if (!open || !mining.DeviceExists(shown) || !shown.Same(mining.Device)) return;
            Refresh();
            var first = select ? Part?.First : null;
            if (first && EventSystem.current) EventSystem.current.SetSelectedGameObject(first);
        }

        // ------------------------------------------------------------------ actions

        private SheetAction MainAction => shown.Kind == DeviceKind.Building ? BuildingSheet.Main(mining.Buildings.Ledger.Find(shown.Id).Kind)
            : shown.Kind == DeviceKind.Robot ? SheetAction.StartStop : shown.Node == 0 && Junction == null ? SheetAction.Fill : SheetAction.None;

        private SheetAction SecondAction => shown.Kind == DeviceKind.Building ? BuildingSheet.Second(mining.Buildings.Ledger.Find(shown.Id).Kind)
            : shown.Kind == DeviceKind.Robot ? SheetAction.Take : SheetAction.None;

        /// <summary>What E does now: the main action, or taking out when a store finds nothing to store in the backpack.</summary>
        private SheetAction KeyAction => MainAction == SheetAction.Store && !BuildingSheet.Wants(mining.Buildings.Ledger.Find(shown.Id).Kind,
            mining.Elevator.Freight.Program, mining.Inventory) ? SecondAction : MainAction;

        private void Do(SheetAction action)
        {
            if (!open || !mining.DeviceExists(shown)) return;
            if (action != SheetAction.None && action != SheetAction.Survey && !mining.AtDevice(shown))
            {
                mining.Notify(Localization.Text("device.tooFar"));
                Redraw();
                return;
            }
            switch (action)
            {
                case SheetAction.Store: mining.Buildings.TryStore(shown.Id); break;
                case SheetAction.Take: mining.TakeFromDevice(shown); break;
                case SheetAction.Survey: mining.Buildings.ShowFind(shown.Id); break;
                case SheetAction.Teleport: if (mining.TeleportToBase()) mining.CloseMenu(); break;
                case SheetAction.Fill: mining.FillHopper(shown.Line); break;
                case SheetAction.StartStop: mining.SwitchDevice(shown); break;
                default: return;
            }
            Redraw();
        }

        private void Switch()
        {
            mining.SwitchDevice(shown);
            Redraw();
        }

        private void Upgrade()
        {
            if (shown.Kind == DeviceKind.Building) mining.Buildings.TryUpgrade(shown.Id);
            else if (shown.Kind == DeviceKind.Node) mining.UpgradeBeamNode(shown.Line, shown.Node);
            Redraw();
        }

        /// <summary>The first click asks and names what comes back, the second one within a few seconds dismantles.</summary>
        private void Demolish()
        {
            if (Time.unscaledTime > confirmUntil)
            {
                confirmUntil = Time.unscaledTime + ConfirmSeconds;
                Redraw();
                return;
            }
            confirmUntil = 0;
            if (!mining.DemolishDevice(shown)) Redraw();
        }

        private void Fix(SheetFix what)
        {
            switch (what)
            {
                case SheetFix.Lower: mining.Buildings.TryLower(shown.Id); break;
                case SheetFix.SwitchOn: mining.SwitchDevice(shown); break;
                case SheetFix.LinkIn:
                case SheetFix.LinkOut:
                    ShowTab(Tab.Links);
                    links.Choose(true, what == SheetFix.LinkIn);
                    return;
                case SheetFix.Links:
                    ShowTab(Tab.Links);
                    links.Choose(false, false);
                    return;
                case SheetFix.Part: ShowSpecial(); return;
                case SheetFix.Move: mining.MoveDevice(shown); return;
                case SheetFix.Take: mining.TakeFromDevice(shown); break;
                case SheetFix.Build:
                    mining.CloseMenu();
                    mining.OpenBuildPanel();
                    return;
            }
            Redraw();
        }

        // ------------------------------------------------------------------ texts

        private void Refresh()
        {
            refreshAt = Time.unscaledTime + RefreshSeconds;
            string id = DeviceText.EntryId(mining, shown);
            picture.sprite = GameIcons.Build(id);
            title.text = DeviceText.Name(mining, shown);
            level.text = DeviceText.Level(mining, shown);
            state = mining.DeviceStatus(shown);
            status.text = DeviceText.Status(state);
            lamp.color = DeviceText.Tone(state.Tone);
            ScreenKit.Rim(sentence, Faded(DeviceText.Tone(state.Tone)), 2);
            fix.gameObject.SetActive(state.Fix != SheetFix.None);
            if (state.Fix != SheetFix.None) fixLabel.text = Localization.Text("fix." + state.Fix);
            ScreenKit.SetActive(fix, fixLabel, true);
            closeLabel.text = Localization.Text("device.close");
            FillLeft(id);
            FillTabs();
            Part?.Refresh(shown);
            FillRight(id);
            var key = KeyAction;
            footer.text = UiText.Keys(key != SheetAction.None
                ? Localization.Format("device.footerMain", InputHints.Chip(DeviceText.InteractAction), ActionText(key))
                : Localization.Text("device.footer"));
            bool recent = mining.MessageTime >= openedAt && Time.unscaledTime - mining.MessageTime < MessageSeconds;
            message.text = recent ? mining.BuildMessage : string.Empty;
        }

        private static Color32 Faded(Color32 color) => new Color32(color.r, color.g, color.b, 150);

        private void FillTabs()
        {
            for (int i = 0; i < tabs.Length; i++)
            {
                bool there = i == (int)Tab.Special ? special != null : i == (int)Tab.Links ? HasLinks : i != (int)Tab.Route || HasRoute;
                tabs[i].gameObject.SetActive(there);
                if (!there) continue;
                tabLabels[i].text = Localization.Text(i == (int)Tab.Special ? "device.tab." + Special : "device.tab." + (Tab)i);
                ScreenKit.SetActive(tabs[i], tabLabels[i], i == (int)Current);
            }
            // Tabs close the gap a missing one leaves.
            float x = MiddleX;
            for (int i = 0; i < tabs.Length; i++)
            {
                if (!tabs[i].gameObject.activeSelf) continue;
                var rect = (RectTransform)tabs[i].transform;
                rect.anchoredPosition = new Vector2(x, rect.anchoredPosition.y);
                x += TabStep;
            }
            foreach (var part in specials) part?.Show(part == special && Current == Tab.Special);
            links.Show(Current == Tab.Links);
            route.Show(Current == Tab.Route);
            help.Show(Current == Tab.Help);
        }

        private CardContext Context => new CardContext
        {
            BeamTier = shown.Kind == DeviceKind.Node ? shown.Line.Tier(shown.Node) : mining.Beams ? mining.Beams.License : 0,
            CompletedContracts = mining.Elevator.Freight.CompletedContracts, Beam = mining.Beams ? mining.Beams.Settings : null,
            Water = mining.Elevator.WaterSettings, Precision = mining.Precision ? mining.Precision.Spec : null
        };

        private void FillLeft(string id)
        {
            purpose.text = Localization.Text(BuildingSheet.PurposeKey(id));
            factHeading.text = Localization.Text("device.numbers");
            int used = 0;
            var context = Context;
            // Values of the level it has: the upgrade step's "now", at the highest level the last step's "next".
            int at = LevelIndex, tiers = Tiers;
            int count = tiers > 1 ? BuildCardFacts.Upgrade(id, Mathf.Min(at, tiers - 2), context, steps) : 0;
            for (int i = 0; i < count && used < FactRows; i++)
                Fact(used++, steps[i].LabelKey, FactText.Value(steps[i].Kind, at > tiers - 2 ? steps[i].Next : steps[i].Now, 0, steps[i].UnitKey));
            if (count == 0)
            {
                count = BuildCardFacts.Fill(id, context, facts);
                for (int i = 0; i < count && used < FactRows; i++)
                    if (facts[i].Kind != FactKind.Size && facts[i].LabelKey != BuildCardFacts.LabelLimit && facts[i].Value > 0)
                        Fact(used++, facts[i].LabelKey, FactText.Value(facts[i].Kind, facts[i].Value, facts[i].Value2, facts[i].UnitKey));
            }
            if (shown.Kind == DeviceKind.Building && used < FactRows && mining.Buildings.Hint(shown.Id) is var hint && hint.IsPump)
                Fact(used++, "device.waterLeft", Localization.Format("unit.m3", hint.BodyRemaining / HarvestInventory.CubicMetre));
            for (int i = used; i < FactRows; i++) Fact(i, null, null);
            factHeading.gameObject.SetActive(used > 0);

            var content = Content;
            storeGroup.SetActive(content != null);
            if (content == null) return;
            const long unit = HarvestInventory.CubicMetre;
            contentHeading.text = Localization.Text("device.content");
            storeText.text = Localization.Format("device.fill", content.Amount / unit, content.Capacity / unit);
            ScreenKit.SetBar(storeFill, content.Capacity > 0 ? (float)((double)content.Amount / content.Capacity) : 0, LeftWidth - 28);
            int row = 0;
            for (int m = 1; m < HarvestInventory.MaterialSlots && row < ContentRows; m++)
            {
                long amount = content.AmountOf((MaterialId)m);
                if (amount <= 0) continue;
                SetContent(row, true);
                contentIcons[row].sprite = GameIcons.Material((MaterialId)m);
                contentNames[row].text = ((MaterialId)m).Name();
                contentValues[row].text = Localization.Format("unit.m3", (amount / (double)unit).ToString(amount < 10 * unit ? "0.#" : "0"));
                row++;
            }
            for (; row < ContentRows; row++) SetContent(row, false);
        }

        private void SetContent(int row, bool on)
        {
            contentIcons[row].gameObject.SetActive(on);
            contentNames[row].gameObject.SetActive(on);
            contentValues[row].gameObject.SetActive(on);
        }

        private void Fact(int row, string key, string value)
        {
            factNames[row].text = key != null ? Localization.Text(key) : string.Empty;
            factValues[row].text = value ?? string.Empty;
        }

        private HarvestInventory Content => shown.Kind == DeviceKind.Building ? mining.Buildings.Ledger.Find(shown.Id).Content
            : shown.Kind == DeviceKind.Robot ? mining.FleetOf(shown.Fleet).Robot(mining.RobotIndex(shown)).Hopper
            : Junction != null ? Junction.Logic.Loop : shown.Node == 0 ? shown.Line.Chain.Hopper : null;

        private int LevelIndex => shown.Kind == DeviceKind.Building ? mining.Buildings.Ledger.Find(shown.Id).Level
            : shown.Kind == DeviceKind.Node ? shown.Line.Tier(shown.Node) : 0;

        private int Tiers => shown.Kind == DeviceKind.Building ? mining.Buildings.Ledger.Find(shown.Id).Entry.Tiers
            : shown.Kind == DeviceKind.Node ? BeamTiers.Highest + 1 : 1;

        private string ActionText(SheetAction action)
        {
            if (action == SheetAction.StartStop)
                return Localization.Text(mining.FleetOf(shown.Fleet).Robot(mining.RobotIndex(shown)).State == Machines.RobotState.Stopped
                    ? "action.Start" : "action.Stop");
            return Localization.Text("action." + action);
        }

        private void FillRight(string id)
        {
            bool near = mining.AtDevice(shown);
            SetAction(main, mainLabel, MainAction, near, KeyAction == MainAction);
            SetAction(second, secondLabel, SecondAction, near, KeyAction == SecondAction);

            var building = shown.Kind == DeviceKind.Building ? mining.Buildings.Ledger.Find(shown.Id) : null;
            bool switchable = building != null && BuildingSheet.Switchable(building.Kind);
            power.interactable = switchable && !building.Moving;
            switchLabel.text = Localization.Text(!switchable ? shown.Kind == DeviceKind.Robot ? "device.switchAbove" : "device.alwaysOn"
                : EarthMining.IsSwitchedOff(building) ? "device.switchOn" : "device.switchOff");

            FillUpgrade(id, building);

            moveLabel.text = Localization.Text("device.move");
            move.interactable = near && building?.Moving != true;
            var target = mining.DescribeDemolish(shown);
            bool asks = Time.unscaledTime <= confirmUntil;
            demolishLabel.text = Localization.Text(asks ? "device.demolishSure" : "demolish.title");
            demolishLabel.color = asks ? (Color)new Color32(255, 138, 128, 255) : UiKit.Paper;
            demolish.interactable = near && target.Allowed;
            demolishNote.text = !near ? Localization.Text("device.tooFar") : DemolishText(target);
            Dim(main, mainLabel);
            Dim(second, secondLabel);
            Dim(power, switchLabel);
            Dim(upgrade, upgradeLabel);
            Dim(move, moveLabel);
            Dim(demolish, demolishLabel);
        }

        /// <summary>A button that cannot be used now reads as such: grey label, half transparent.</summary>
        private static void Dim(Button button, TextMeshProUGUI label)
        {
            bool usable = button.interactable;
            label.alpha = usable ? 1 : .45f;
            var image = button.targetGraphic;
            if (!image) return;
            var color = image.color;
            color.a = usable ? 1 : .4f;
            image.color = color;
        }

        private void SetAction(Button button, TextMeshProUGUI label, SheetAction action, bool near, bool highlight)
        {
            button.gameObject.SetActive(action != SheetAction.None);
            if (action == SheetAction.None) return;
            button.interactable = near || action == SheetAction.Survey;
            label.text = ActionText(action);
            ScreenKit.SetActive(button, label, highlight && button.interactable);
        }

        private void FillUpgrade(string id, Building building)
        {
            int at = LevelIndex, tiers = Tiers, price = 0;
            bool maxed = at >= tiers - 1;
            string problem = null;
            object argument = null;
            var freight = mining.Elevator.Freight;
            if (building != null)
            {
                problem = BuildRules.UpgradeProblem(building, freight.CompletedContracts, freight.Credits, out argument);
                if (!maxed) price = building.Entry.Price(at + 1);
            }
            else if (shown.Kind == DeviceKind.Node && !maxed)
            {
                price = mining.Beams.UpgradePrice(shown.Line, shown.Node, at + 1);
                if (at + 1 > mining.Beams.License) { problem = "beam.licenseNeeded"; argument = BeamTiers.Numeral(at + 1); }
                else if (freight.Credits < price) { problem = "place.credits"; argument = price; }
            }
            upgradeHeading.text = Localization.Text("panel.upgradeButton");
            if (maxed)
            {
                upgradeFacts.text = Localization.Text(tiers > 1 ? "device.highest" : "device.noUpgrade");
                upgradeNote.text = string.Empty;
                upgrade.gameObject.SetActive(false);
                return;
            }
            string step = shown.Kind == DeviceKind.Node ? Localization.Format("panel.beamLevel", BeamTiers.Numeral(at), BeamTiers.Numeral(at + 1))
                : Localization.Format("panel.upgradeLevel", at + 1, at + 2);
            int count = BuildCardFacts.Upgrade(id, at, Context, steps);
            upgradeFacts.text = step + "\n" + FactText.Upgrades(steps, count, "\n");
            upgrade.gameObject.SetActive(true);
            upgrade.interactable = problem == null;
            upgradeLabel.text = Localization.Format("garage.upgrade", price);
            upgradeNote.text = problem != null ? Localization.Format(problem, argument) : string.Empty;
        }

        private static string DemolishText(in DemolishTarget target)
        {
            if (target.Kind == DemolishKind.None) return string.Empty;
            if (!target.Allowed)
                return target.LockArgument != null ? Localization.Format(target.LockReason, target.LockArgument) : Localization.Text(target.LockReason);
            string text = Localization.Format("device.refund", target.Refund);
            if (target.Content > 0)
                text += "\n" + Localization.Format(target.Destination == ContentDestination.Backpack ? "demolish.toPack" : "demolish.toCapsule",
                    (target.Content + HarvestInventory.CubicMetre - 1) / HarvestInventory.CubicMetre);
            if (target.NoteKey != null)
                text += "\n" + (target.NoteArgument != null ? Localization.Format(target.NoteKey, target.NoteArgument) : Localization.Text(target.NoteKey));
            return text;
        }
    }
}
