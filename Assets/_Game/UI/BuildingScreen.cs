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
    /// The one window of every building, beam chain and robot (FieldMenu.Building, ENTSCHEIDUNGEN.md #246, look and size
    /// #332). Docked to the right edge without dimming, so the world stays in view. Always the same places: on top
    /// picture, name, level pips and one sentence that says what the device does now with the button that helps; in the
    /// overview column the flow picture (inlet, device, outlet), what it is for, one gauge with its numbers, its content by
    /// material and the actions in a fixed order (use, take, on/off, move, upgrade, dismantle). Devices without a part of
    /// their own open narrow, and tabs swap the column (overview, connections, route, guide); devices with rules or lists
    /// open wide and show that part beside the overview. E again runs the main action, Esc/B closes. All commands go
    /// through <see cref="EarthMining"/> and the registry, so a guest asks the host. Texts are rebuilt four times a second
    /// while it is open and at once after every click.
    /// </summary>
    public sealed class BuildingScreen : MonoBehaviour
    {
        public const string ObjectName = "Gebäudefenster";
        public const string MainButton = "Aktion:Haupt", SecondButton = "Aktion:Zweit", SwitchButton = "Aktion:Schalter", UpgradeButton = "Aktion:Ausbauen",
            MoveButton = "Aktion:Versetzen", DemolishButton = "Aktion:Abreissen", FixButton = "Aktion:Lösung", CloseButton = "Fenster:Schließen",
            TabPrefix = "Reiter:";
        public enum Tab { Special, Links, Route, Help, Overview }

        /// <summary>Two sizes, docked to the right edge: one column, or two with the device's own part beside the overview.</summary>
        public const float NarrowWidth = 440, WideWidth = 880, Height = 600, Column = 416, Pad = 12;
        public const float BodyY = 162, PartHeight = 404;
        private const float RightX = Pad + Column + 24, ActionsY = 250, TabY = 130, TabHeight = 26, TileHeight = 30, TileStep = 36;
        private const float RefreshSeconds = .25f, ConfirmSeconds = 4, MessageSeconds = 7;
        private const int FactRows = 4, ContentChips = 8, MaxPips = 6, TabCount = 5;

        private EarthMining mining;
        private RectTransform veil, card, overview, sentenceRect, closeRect, flowIn, flowOut;
        private Image picture, lamp, flowPicture, edge;
        private Image[] pips;
        private TextMeshProUGUI title, level, status, fixLabel, closeLabel, purpose, contentHeading, storeText, footer, message,
            mainLabel, secondLabel, switchLabel, upgradeLabel, moveLabel, demolishLabel, note, overviewHeading, flowInName, flowInValue,
            flowOutName, flowOutValue, gaugeValue, gaugeName;
        private Button fix, main, second, power, upgrade, move, demolish;
        private RectTransform mainKey;
        private GameObject storeGroup, gaugeGroup;
        private Glide gauge;
        private UiShape storeBar;
        private FlowDashes flowLeft, flowRight;
        private readonly TextMeshProUGUI[] factNames = new TextMeshProUGUI[FactRows], factValues = new TextMeshProUGUI[FactRows];
        private readonly Image[] contentIcons = new Image[ContentChips];
        private readonly TextMeshProUGUI[] contentValues = new TextMeshProUGUI[ContentChips];
        private readonly Button[] tabs = new Button[TabCount];
        private readonly TextMeshProUGUI[] tabLabels = new TextMeshProUGUI[TabCount];
        private readonly DevicePart[] specials = new DevicePart[11];
        private readonly CardFact[] facts = new CardFact[8];
        private readonly UpgradeFact[] steps = new UpgradeFact[6];
        private readonly System.Collections.Generic.List<DeviceLink> flowLinks = new System.Collections.Generic.List<DeviceLink>(16);
        private LinksPanel links;
        private HelpPanel help;
        private RoutePart route;
        private DevicePart special;
        private DeviceTarget shown;
        private SheetStatus state;
        private bool open, wide;
        private float refreshAt, confirmUntil, openedAt;
        private int openedFrame;

        public Tab Current { get; private set; }
        public LinksPanel Links => links;
        /// <summary>A text field of the window has the keyboard.</summary>
        public bool Editing => open && route != null && route.Editing;
        /// <summary>Status sentence as shown (tests).</summary>
        public string StatusText => status.text;
        public SheetStatus State => state;
        /// <summary>The window shows two columns (tests).</summary>
        public bool Wide => wide;

        // ------------------------------------------------------------------ building the window

        public void Initialize(EarthMining owner, RectTransform screen)
        {
            mining = owner;
            veil = ScreenKit.Dock(screen, ObjectName, out card, new Vector2(NarrowWidth, Height));
            var background = card.gameObject.AddComponent<Image>();
            // Fully opaque: the window carries a lot of small text, and in linear colour space even a few percent of
            // bright sky or sand show clearly through a dark plate.
            Color32 plate = UiKit.Ink;
            plate.a = 255;
            background.color = plate;
            background.raycastTarget = true;
            UiKit.Round(background, 22);
            // The light strip on the left edge takes the colour of the device's state.
            edge = UiKit.Box(card, 0, 14, 3, Height - 28, UiKit.Cyan);
            edge.name = "Zustandskante";

            picture = UiKit.Box(card, Pad, 10, 66, 66, Color.white);
            picture.name = "Bild";
            picture.preserveAspect = true;
            // Body role: a long name ("Sammeltrichter · <own chain name>") wraps to a second line and shrinks before it is cut.
            title = Text(card, "Titel", 88, 4, NarrowWidth - 88 - 50, 40, 20, UiKit.Paper, TextRole.Body, true);
            pips = ScreenKit.Pips(card, 88, 46, MaxPips, 16);
            level = Text(card, "Stufe", 88, 56, 220, 20, 12, UiKit.Selection, TextRole.Caption, true);
            Button close;
            // A small cross: the word and its key stand in the footer.
            (close, closeLabel) = Pill(card, CloseButton, NarrowWidth - Pad - 30, 10, 30, 26, 12, () => mining.CloseMenu());
            closeRect = (RectTransform)close.transform;
            closeLabel.gameObject.SetActive(false);
            var cross = UiKit.Box(closeRect, 7, 5, 16, 16, UiKit.Paper);
            cross.name = "Symbol";
            cross.sprite = IconKit.Get(Icon.StateCross);

            var sentence = UiKit.Box(card, Pad, 84, Column, 40, UiKit.Deep);
            sentence.name = "Zustand";
            UiKit.Round(sentence, 12);
            sentenceRect = sentence.rectTransform;
            lamp = UiGauges.Lamp(sentenceRect, "Lampe", 12, 14);
            status = Text(sentenceRect, "Satz", 32, 3, Column - 40, 34, 13, UiKit.Paper, TextRole.Body, true);
            (fix, fixLabel) = Pill(sentenceRect, FixButton, Column - 146, 6, 140, 28, 12, () => Fix(state.Fix));

            overviewHeading = Text(card, "Übersichtstitel", Pad + 2, TabY, 200, TabHeight, 12, UiKit.Cyan, TextRole.Caption, true);
            overviewHeading.characterSpacing = 2;
            for (int i = 0; i < TabCount; i++)
            {
                var tab = (Tab)i;
                (tabs[i], tabLabels[i]) = Pill(card, TabPrefix + tab, Pad, TabY, 100, TabHeight, 12, () => ShowTab(tab));
                // Tabs are narrow: the word may use the tile almost to its edges.
                tabLabels[i].rectTransform.anchoredPosition = new Vector2(4, -1);
            }
            BuildOverview();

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
            // Every part gets the same column: beside the overview in the wide window, in its place in the narrow one.
            foreach (var part in specials) part?.Initialize(mining, this, card, RightX, BodyY, Column, PartHeight);
            links.Initialize(mining, this, card, RightX, BodyY, Column, PartHeight);
            help.Initialize(mining, this, card, RightX, BodyY, Column, PartHeight);
            route.Initialize(mining, this, card, RightX, BodyY, Column, PartHeight);

            footer = ScreenKit.KeyHint(card, Pad + 2, Height - 30, Column - 4, TextAlignmentOptions.MidlineLeft);
            footer.name = "Fußzeile";
            message = Text(card, "Meldung", Pad + 2, Height - 34, Column - 4, 30, 12, UiKit.Selection, TextRole.Body, true);
        }

        /// <summary>
        /// The overview column: what flows in and out, what the device is for, its numbers with one gauge, its content by
        /// material and the actions in a fixed order.
        /// </summary>
        private void BuildOverview()
        {
            overview = (RectTransform)new GameObject("Übersicht", typeof(RectTransform)).transform;
            overview.SetParent(card, false);
            overview.anchorMin = overview.anchorMax = overview.pivot = new Vector2(0, 1);
            overview.anchoredPosition = new Vector2(Pad, -BodyY);
            overview.sizeDelta = new Vector2(Column, PartHeight);

            // Flow picture: inlet → device → outlet; the dashes run while material moves.
            var flow = ScreenKit.Panel(overview, "Fluss", 0, 0, Column, 54, 12).rectTransform;
            flowIn = Cell(flow, "Eingang", 8, out flowInName, out flowInValue, TextAlignmentOptions.MidlineLeft);
            flowOut = Cell(flow, "Ausgang", Column - 8 - 112, out flowOutName, out flowOutValue, TextAlignmentOptions.MidlineRight);
            flowLeft = UiGauges.Flow(flow, "Zufluss", 124, 24, 56, 6, UiKit.Cyan, 4);
            flowRight = UiGauges.Flow(flow, "Abfluss", Column - 124 - 56, 24, 56, 6, UiKit.Cyan, 4);
            flowPicture = UiKit.Box(flow, Column * .5f - 21, 6, 42, 42, Color.white);
            flowPicture.name = "Gerät";
            flowPicture.preserveAspect = true;

            purpose = Text(overview, "Zweck", 2, 58, Column - 4, 46, 12, UiKit.Muted, TextRole.Body, false, TextAlignmentOptions.TopLeft);

            // One gauge (load of a pump, fill of a store) beside the numbers.
            var gaugeRect = (RectTransform)new GameObject("Anzeige", typeof(RectTransform)).transform;
            gaugeRect.SetParent(overview, false);
            gaugeRect.anchorMin = gaugeRect.anchorMax = gaugeRect.pivot = new Vector2(0, 1);
            gaugeRect.anchoredPosition = new Vector2(0, -106);
            gaugeRect.sizeDelta = new Vector2(72, 68);
            gaugeGroup = gaugeRect.gameObject;
            gauge = UiGauges.Ring(gaugeRect, "Ring", 10, 0, 52, UiKit.Orange, 5);
            gaugeValue = Text(gaugeRect, "Wert", 10, 16, 52, 20, 12, UiKit.Paper, TextRole.Caption, true, TextAlignmentOptions.Center);
            gaugeName = Text(gaugeRect, "Name", 0, 53, 72, 15, 11, UiKit.Muted, TextRole.Caption, false, TextAlignmentOptions.Center);
            for (int i = 0; i < FactRows; i++)
            {
                factNames[i] = Text(overview, "Kennzahl", 80, 106 + i * 17, 190, 17, 12, UiKit.Muted, TextRole.Caption);
                factValues[i] = Text(overview, "Wert", 272, 106 + i * 17, Column - 274, 17, 12, UiKit.Paper, TextRole.Caption, true,
                    TextAlignmentOptions.MidlineRight);
            }

            var store = (RectTransform)new GameObject("Inhalt", typeof(RectTransform)).transform;
            store.SetParent(overview, false);
            store.anchorMin = store.anchorMax = store.pivot = new Vector2(0, 1);
            store.anchoredPosition = new Vector2(0, -180);
            store.sizeDelta = new Vector2(Column, 64);
            storeGroup = store.gameObject;
            contentHeading = Text(store, "Überschrift", 2, 0, 200, 16, 12, UiKit.Cyan, TextRole.Caption, true);
            contentHeading.characterSpacing = 2;
            storeText = Text(store, "Füllstand", Column - 162, 0, 160, 16, 12, UiKit.Paper, TextRole.Caption, true, TextAlignmentOptions.MidlineRight);
            storeBar = UiGauges.Stack(store, "Füllung", 2, 19, Column - 4, 7);
            for (int i = 0; i < ContentChips; i++)
            {
                float x = 2 + i % 4 * 104, y = 29 + i / 4 * 18;
                contentIcons[i] = UiKit.Box(store, x, y + 1, 16, 16, Color.white);
                contentIcons[i].name = "Material";
                contentIcons[i].preserveAspect = true;
                contentValues[i] = Text(store, "Menge", x + 20, y, 80, 18, 12, UiKit.Paper, TextRole.Caption, true);
            }

            // Actions, always in the same places: use, take, switch, move, upgrade, dismantle.
            var box = (RectTransform)new GameObject("Aktionen", typeof(RectTransform)).transform;
            box.SetParent(overview, false);
            box.anchorMin = box.anchorMax = box.pivot = new Vector2(0, 1);
            box.anchoredPosition = new Vector2(0, -ActionsY);
            box.sizeDelta = new Vector2(Column, PartHeight - ActionsY);
            const float w = (Column - 8) * .5f, right = w + 8;
            (main, mainLabel) = Tile(box, MainButton, 0, 0, w, Icon.ActLoad, () => Do(MainAction));
            mainKey = UiGauges.KeyCap((RectTransform)main.transform, "Taste", w - 30, 6, 18);
            (second, secondLabel) = Tile(box, SecondButton, right, 0, w, Icon.ActUnload, () => Do(SecondAction));
            (power, switchLabel) = Tile(box, SwitchButton, 0, TileStep, w, Icon.ActPower, Switch);
            (move, moveLabel) = Tile(box, MoveButton, right, TileStep, w, Icon.ActMove, () => mining.MoveDevice(shown));
            (upgrade, upgradeLabel) = Tile(box, UpgradeButton, 0, TileStep * 2, w, Icon.ActUpgrade, Upgrade);
            (demolish, demolishLabel) = Tile(box, DemolishButton, right, TileStep * 2, w, Icon.StateCross, Demolish);
            note = Text(box, "Hinweis", 2, TileStep * 3, Column - 4, PartHeight - ActionsY - TileStep * 3, 12, UiKit.Muted, TextRole.Body, false,
                TextAlignmentOptions.TopLeft);
        }

        private static RectTransform Cell(RectTransform parent, string name, float x, out TextMeshProUGUI heading, out TextMeshProUGUI value,
            TextAlignmentOptions alignment)
        {
            var cell = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            cell.SetParent(parent, false);
            cell.anchorMin = cell.anchorMax = cell.pivot = new Vector2(0, 1);
            cell.anchoredPosition = new Vector2(x, -8);
            cell.sizeDelta = new Vector2(112, 38);
            heading = Text(cell, "Titel", 0, 0, 112, 16, 11, UiKit.Cyan, TextRole.Caption, true, alignment);
            heading.characterSpacing = 2;
            value = Text(cell, "Wert", 0, 17, 112, 19, 12, UiKit.Paper, TextRole.Caption, true, alignment);
            return cell;
        }

        /// <summary>Action tile: symbol on the left, the word beside it.</summary>
        private static (Button button, TextMeshProUGUI label) Tile(RectTransform parent, string name, float x, float y, float w, Icon icon,
            UnityEngine.Events.UnityAction action)
        {
            var tile = Pill(parent, name, x, y, w, TileHeight, 12, action);
            var symbol = UiKit.Box((RectTransform)tile.button.transform, 9, 7, 16, 16, UiKit.Paper);
            symbol.name = "Symbol";
            symbol.sprite = IconKit.Get(icon);
            tile.label.rectTransform.anchoredPosition = new Vector2(30, -1);
            tile.label.rectTransform.sizeDelta = new Vector2(w - 36, TileHeight - 2);
            tile.label.alignment = TextAlignmentOptions.MidlineLeft;
            return tile;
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

        /// <summary>One column or two: the header follows the width, the parts move into the free column.</summary>
        private void Resize(bool twoColumns)
        {
            wide = twoColumns;
            float width = wide ? WideWidth : NarrowWidth;
            card.sizeDelta = new Vector2(width, Height);
            closeRect.anchoredPosition = new Vector2(width - Pad - 30, -10);
            sentenceRect.sizeDelta = new Vector2(width - Pad * 2, 40);
            ((RectTransform)fix.transform).anchoredPosition = new Vector2(width - Pad * 2 - 146, -6);
            title.rectTransform.sizeDelta = new Vector2(width - 88 - 50, 40);
            float partX = wide ? RightX : Pad;
            foreach (var part in specials) part?.MoveTo(partX);
            links.MoveTo(partX);
            help.MoveTo(partX);
            route.MoveTo(partX);
            overviewHeading.gameObject.SetActive(wide);
            float footerWidth = width - Pad * 2 - 4;
            footer.rectTransform.sizeDelta = new Vector2(footerWidth, footer.rectTransform.sizeDelta.y);
            message.rectTransform.sizeDelta = new Vector2(footerWidth, 30);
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
            // A device with a part of its own (rules, lists) shows it beside the overview; all others open on the overview.
            Resize(special != null);
            Current = special != null ? Tab.Special : Tab.Overview;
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
            var first = main.gameObject.activeInHierarchy && main.interactable ? main.gameObject : Part?.First;
            events.SetSelectedGameObject(first ? first : tabs[(int)Tab.Help].gameObject);
        }

        private DevicePart Part => Current == Tab.Special ? special : Current == Tab.Links ? links : Current == Tab.Route ? route
            : Current == Tab.Help ? help : null;

        public void ShowTab(Tab tab)
        {
            if (tab == Tab.Special && special == null || tab == Tab.Links && !HasLinks || tab == Tab.Route && !HasRoute ||
                tab == Tab.Overview && wide) return;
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
            picture.sprite = flowPicture.sprite = GameIcons.Build(id);
            title.text = DeviceText.Name(mining, shown);
            level.text = DeviceText.Level(mining, shown);
            int tiers = Tiers;
            for (int i = 0; i < pips.Length; i++) pips[i].gameObject.SetActive(tiers > 1 && i < tiers);
            ScreenKit.SetPips(pips, LevelIndex + 1);
            level.rectTransform.anchoredPosition = new Vector2(88, tiers > 1 ? -58 : -44);
            state = mining.DeviceStatus(shown);
            Color32 tone = DeviceText.Tone(state.Tone);
            status.text = DeviceText.Status(state);
            UiGauges.SetLamp(lamp, tone, state.Tone == SheetTone.Stopped);
            edge.color = tone;
            bool fixable = state.Fix != SheetFix.None;
            fix.gameObject.SetActive(fixable);
            if (fixable) fixLabel.text = Localization.Text("fix." + state.Fix);
            ScreenKit.SetActive(fix, fixLabel, true);
            status.rectTransform.sizeDelta = new Vector2(sentenceRect.sizeDelta.x - 40 - (fixable ? 148 : 0), 34);
            FillTabs();
            if (overview.gameObject.activeSelf)
            {
                FillFlow();
                FillLeft(id);
                FillRight(id);
            }
            Part?.Refresh(shown);
            var key = KeyAction;
            bool recent = mining.MessageTime >= openedAt && Time.unscaledTime - mining.MessageTime < MessageSeconds;
            // What just happened takes the place of the key line for a few seconds.
            message.text = recent ? mining.BuildMessage : string.Empty;
            footer.text = recent ? string.Empty : UiText.Keys(key != SheetAction.None
                ? Localization.Format("device.footerMain", InputHints.Chip(DeviceText.InteractAction), ActionText(key))
                : Localization.Text("device.footer"));
        }

        private void FillTabs()
        {
            // Narrow: overview first, then connections, route, guide. Wide: the device's part first.
            int count = 0;
            for (int i = 0; i < TabCount; i++)
            {
                bool there = i == (int)Tab.Special ? special != null : i == (int)Tab.Links ? HasLinks : i == (int)Tab.Route ? HasRoute
                    : i != (int)Tab.Overview || !wide;
                tabs[i].gameObject.SetActive(there);
                if (!there) continue;
                count++;
                tabLabels[i].text = Localization.Text(i == (int)Tab.Special ? "device.tab." + Special : "device.tab." + (Tab)i);
                ScreenKit.SetActive(tabs[i], tabLabels[i], i == (int)Current);
            }
            float step = (Column + 4) / Mathf.Max(3, count), x = wide ? RightX : Pad;
            Place(Tab.Overview, ref x, step);
            for (int i = 0; i < (int)Tab.Overview; i++) Place((Tab)i, ref x, step);
            overviewHeading.text = Localization.Text("device.tab.Overview");
            overview.gameObject.SetActive(wide || Current == Tab.Overview);
            foreach (var part in specials) part?.Show(part == special && Current == Tab.Special);
            links.Show(Current == Tab.Links);
            route.Show(Current == Tab.Route);
            help.Show(Current == Tab.Help);
        }

        private void Place(Tab tab, ref float x, float step)
        {
            var button = tabs[(int)tab];
            if (!button.gameObject.activeSelf) return;
            var rect = (RectTransform)button.transform;
            rect.anchoredPosition = new Vector2(x, -TabY);
            rect.sizeDelta = new Vector2(step - 4, TabHeight);
            tabLabels[(int)tab].rectTransform.sizeDelta = new Vector2(step - 12, TabHeight - 2);
            x += step;
        }

        /// <summary>Inlet → device → outlet: how many connections each side has; the dashes run while the device works.</summary>
        private void FillFlow()
        {
            bool hasIn = DeviceLinks.HasInlet(mining, shown), hasOut = DeviceLinks.HasOutlet(mining, shown);
            Color32 tone = state.Tone == SheetTone.Good ? UiKit.Cyan : state.Tone == SheetTone.Warning ? UiKit.Selection : UiKit.Steel;
            float rate = state.Tone == SheetTone.Good ? 1 : 0;
            Side(hasIn, true, flowIn, flowInName, flowInValue, flowLeft, tone, rate, "device.flow.in");
            Side(hasOut, false, flowOut, flowOutName, flowOutValue, flowRight, tone, rate, "device.flow.out");
        }

        private void Side(bool there, bool incoming, RectTransform cell, TextMeshProUGUI heading, TextMeshProUGUI value, FlowDashes dashes,
            Color32 tone, float rate, string key)
        {
            if (cell.gameObject.activeSelf != there) cell.gameObject.SetActive(there);
            if (dashes.gameObject.activeSelf != there) dashes.gameObject.SetActive(there);
            if (!there) return;
            flowLinks.Clear();
            DeviceLinks.Existing(mining, shown, incoming, flowLinks);
            int count = flowLinks.Count;
            heading.text = Localization.Text(key);
            value.text = count > 0 ? Localization.Format("device.flow.count", count) : Localization.Text("device.flow.open");
            value.color = count > 0 ? UiKit.Paper : UiKit.Selection;
            dashes.Rate = count > 0 ? rate : 0;
            dashes.GetComponent<Graphic>().color = count > 0 ? tone : UiKit.Steel;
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
            bool pump = shown.Kind == DeviceKind.Building && mining.Buildings.Hint(shown.Id) is var hint && hint.IsPump;
            if (pump && used < FactRows)
                Fact(used++, "device.waterLeft", Localization.Format("unit.m3", mining.Buildings.Hint(shown.Id).BodyRemaining / HarvestInventory.CubicMetre));
            for (int i = used; i < FactRows; i++) Fact(i, null, null);

            var content = Content;
            const long unit = HarvestInventory.CubicMetre;
            // One gauge: how hard a pump works, otherwise how full the device is.
            float share = pump ? mining.Buildings.PumpEffort(shown.Id)
                : content != null && content.Capacity > 0 ? (float)((double)content.Amount / content.Capacity) : -1;
            bool gauged = share >= 0;
            if (gaugeGroup.activeSelf != gauged) gaugeGroup.SetActive(gauged);
            if (gauged)
            {
                share = Mathf.Clamp01(share);
                gauge.Set(share);
                gauge.Shape.color = share >= .98f && !pump ? UiKit.Selection : UiKit.Orange;
                gaugeValue.text = Localization.Format("unit.percent", Mathf.RoundToInt(share * 100));
                gaugeName.text = Localization.Text(pump ? "device.gauge.load" : "device.gauge.fill");
            }
            float factX = gauged ? 80 : 2;
            for (int i = 0; i < FactRows; i++)
            {
                factNames[i].rectTransform.anchoredPosition = new Vector2(factX, -(106 + i * 17));
                factNames[i].rectTransform.sizeDelta = new Vector2(270 - factX, 17);
            }

            storeGroup.SetActive(content != null);
            if (content == null) return;
            contentHeading.text = Localization.Text("device.content");
            storeText.text = Localization.Format("device.fill", content.Amount / unit, content.Capacity / unit);
            int row = 0, part = 0;
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
            {
                long amount = content.AmountOf((MaterialId)m);
                if (amount <= 0) continue;
                if (part < UiShape.MaxParts && content.Capacity > 0)
                    storeBar.SetPart(part++, (float)((double)amount / content.Capacity), IconKit.MaterialColor((MaterialId)m));
                if (row >= ContentChips) continue;
                SetContent(row, true);
                contentIcons[row].sprite = GameIcons.Material((MaterialId)m);
                contentValues[row].text = Localization.Format("unit.m3", (amount / (double)unit).ToString(amount < 10 * unit ? "0.#" : "0"));
                row++;
            }
            storeBar.TrimParts(part);
            for (; row < ContentChips; row++) SetContent(row, false);
        }

        private void SetContent(int row, bool on)
        {
            contentIcons[row].gameObject.SetActive(on);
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
            bool keyed = main.gameObject.activeSelf && KeyAction == MainAction && main.interactable;
            if (mainKey.gameObject.activeSelf != keyed) mainKey.gameObject.SetActive(keyed);
            if (keyed)
            {
                float cap = UiGauges.SetKeyCap(mainKey, InputHints.Key(DeviceText.InteractAction));
                mainKey.anchoredPosition = new Vector2(((RectTransform)main.transform).sizeDelta.x - cap - 8, -6);
            }

            var building = shown.Kind == DeviceKind.Building ? mining.Buildings.Ledger.Find(shown.Id) : null;
            bool switchable = building != null && BuildingSheet.Switchable(building.Kind);
            power.interactable = switchable && !building.Moving;
            switchLabel.text = Localization.Text(!switchable ? shown.Kind == DeviceKind.Robot ? "device.switchAbove" : "device.alwaysOn"
                : EarthMining.IsSwitchedOff(building) ? "device.switchOn" : "device.switchOff");

            string upgradeText = FillUpgrade(id, building);

            moveLabel.text = Localization.Text("device.move");
            move.interactable = near && building?.Moving != true;
            var target = mining.DescribeDemolish(shown);
            bool asks = Time.unscaledTime <= confirmUntil;
            demolishLabel.text = Localization.Text(asks ? "device.demolishSure" : "demolish.title");
            demolishLabel.color = asks ? (Color)UiKit.Pink : UiKit.Paper;
            demolish.interactable = near && target.Allowed;
            // One note under the tiles: too far, what dismantling gives back (while it asks or is locked), else the next level.
            note.text = !near ? UiKit.WarnTag + Localization.Text("device.tooFar") + UiKit.EndTag
                : asks || !target.Allowed ? DemolishText(target) : upgradeText;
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

        /// <summary>Fills the upgrade tile and returns what the next level brings (or why it cannot be bought).</summary>
        private string FillUpgrade(string id, Building building)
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
            if (maxed)
            {
                upgrade.interactable = false;
                upgradeLabel.text = Localization.Text("panel.upgradeButton");
                return Localization.Text(tiers > 1 ? "device.highest" : "device.noUpgrade");
            }
            string step = shown.Kind == DeviceKind.Node ? Localization.Format("panel.beamLevel", BeamTiers.Numeral(at), BeamTiers.Numeral(at + 1))
                : Localization.Format("panel.upgradeLevel", at + 1, at + 2);
            int count = BuildCardFacts.Upgrade(id, at, Context, steps);
            upgrade.interactable = problem == null;
            upgradeLabel.text = Localization.Format("garage.upgrade", price);
            string text = step + "  ·  " + FactText.Upgrades(steps, count, "  ·  ");
            return problem != null ? UiKit.WarnTag + Localization.Format(problem, argument) + UiKit.EndTag + "\n" + text : text;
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
