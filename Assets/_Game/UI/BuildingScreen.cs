using System;
using PlanetHarvest.Audio;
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
    /// The one window of every building, beam chain and robot (FieldMenu.Building, ENTSCHEIDUNGEN.md #246, #594 ff.). Docked
    /// to the right edge without dimming, without tabs, in the "Gehäuse" look. From top to bottom: the head on the paint
    /// (picture and name, the lamp with one sentence that says what the device does now and the key that helps, the
    /// level with "upgrade"); the face of the device, one large part that shows what it does (<see cref="SheetPart"/>)
    /// and gives the window its size (#596); a line for what just happened; the actions on the diagram or below it, the main one
    /// yellow with its key (#597). What is rarely needed (move, dismantle, the guide) lies behind the three dots. A key
    /// explains itself while it is under the pointer or selected: price and gain of the next level, what dismantling
    /// gives back. E again runs the main action, Esc/B closes. All commands go through <see cref="EarthMining"/> and the
    /// registry, so a guest asks the host. Texts are rebuilt four times a second while it is open and at once after
    /// every click.
    /// </summary>
    public sealed class BuildingScreen : MonoBehaviour
    {
        public const string ObjectName = "Gebäudefenster";
        public const string MainButton = "Aktion:Haupt", SecondButton = "Aktion:Zweit", SwitchButton = "Aktion:Schalter", UpgradeButton = "Aktion:Ausbauen",
            MoveButton = "Aktion:Versetzen", DemolishButton = "Aktion:Abreissen", HelpButton = "Aktion:Hilfe", FixButton = "Aktion:Lösung",
            CloseButton = CasingFrame.CloseName, MoreButton = CasingFrame.MoreName;
        /// <summary>Object that holds the faces and the guide; exactly one child of it is active.</summary>
        public const string FaceRoot = "Gesicht";
        /// <summary>Plate that explains a key or an entry of the menu.</summary>
        public const string TipName = "Symbolerklärung";
        /// <summary>The row of worded keys at the lower edge.</summary>
        public const string ActionRow = "Aktionen";

        /// <summary>Size of a face that names none of its own (<see cref="DevicePart.Size"/>).</summary>
        public const float Column = 416, PartHeight = 404;
        /// <summary>The largest window a face may ask for (#596).</summary>
        public const float MaxWidth = 640, MaxHeight = 660;
        /// <summary>Head of the window, edge of the glass under a face that brings none, line for messages.</summary>
        /// <summary>Height of the head with its row for the level, and without it (a device that has no levels).</summary>
        public const float HeadHeight = 112, PlainHead = 84;
        public const float GlassEdge = 8, NoteHeight = 30;
        private const float NoteGap = 4, BarGap = 6, TipPad = 10, TextX = CasingKit.Pad + 6, FixWidth = 140, UpgradeWidth = 140, SmallKey = 28;
        private const float RefreshSeconds = .25f, ConfirmSeconds = 4, MessageSeconds = 7;
        private const int MaxPips = 6;

        /// <summary>What explains itself: the keys beside the main one, the level key of the head, the entries of the menu.</summary>
        private enum Tile { Take, Switch, Move, Upgrade, Demolish, Help }
        private const int TileCount = 6, NoTile = -1;

        private sealed class Act
        {
            public Button Button;
            public PointerWatch Watch;
            public CasingKey Key;
            public CasingMenuRow Row;
            public bool There;
        }

        private EarthMining mining;
        private CasingWindow frame;
        private CasingMenu menu;
        private CasingPick pick;
        private RectTransform faceRoot, bar, tip;
        private Image picture, glass, note;
        private CasingShape pips;
        private TextMeshProUGUI level, message, tipLabel;
        private CasingKey fix, main;
        private readonly Act[] tiles = new Act[TileCount];
        private readonly DevicePart[] specials = new DevicePart[Enum.GetValues(typeof(SheetPart)).Length];
        private readonly UpgradeFact[] steps = new UpgradeFact[6];
        private HelpPanel help;
        private RoutePart route;
        private DevicePart face;
        private DeviceTarget shown;
        private SheetStatus state;
        private DemolishTarget dismantling;
        private bool open, near, upgradePossible;
        private string upgradeText;
        private float refreshAt, confirmUntil, openedAt, explainedAt, rowWidth, tipWidth;
        private int openedFrame, explained = NoTile;
        /// <summary>Selected object that explains nothing: the window chose it itself, or the pointer left it.</summary>
        private GameObject quiet;

        /// <summary>A text field of the window has the keyboard.</summary>
        public bool Editing => open && route != null && route.Editing;
        /// <summary>Status sentence as shown (tests).</summary>
        public string StatusText => frame.Status.text;
        public SheetStatus State => state;
        /// <summary>The large part of the device shown now.</summary>
        public DevicePart Face => face;
        /// <summary>The guide covers the face.</summary>
        public bool HelpShown { get; private set; }
        /// <summary>The frame of the window: faces open their pages and lists in it.</summary>
        public CasingWindow Frame => frame;
        /// <summary>The one page of the window that picks from a list (materials, receivers, areas); every face uses it.</summary>
        public CasingPick Pick => pick ??= new CasingPick(frame);

        /// <summary>
        /// Size of the window around a face: the head above, the line for messages and, where the device has actions,
        /// their row below. <paramref name="glazed"/>: the window lays a glass under the face.
        /// </summary>
        public static Vector2 WindowSize(Vector2 face, bool glazed, bool actions, bool leveled = true)
        {
            float edge = glazed ? GlassEdge * 2 : 0;
            return new Vector2(face.x + edge + CasingKit.Pad * 2,
                (leveled ? HeadHeight : PlainHead) + CasingKit.Gap + face.y + edge + NoteGap + NoteHeight + (actions ? BarGap + CasingKit.KeyHeight : 0) + CasingKit.Pad);
        }

        // ------------------------------------------------------------------ building the window

        public void Initialize(EarthMining owner, RectTransform screen)
        {
            mining = owner;
            var size = WindowSize(new Vector2(Column, PartHeight), true, true);
            frame = CasingFrame.Window(screen, ObjectName, size, WindowPlace.DockRight, () => mining.CloseMenu(), true, HeadHeight);
            BuildHead();

            var body = frame.Main;
            glass = CasingKit.Pane(body, "Glas", 0, 0, Column + GlassEdge * 2, PartHeight + GlassEdge * 2, false);
            faceRoot = (RectTransform)new GameObject(FaceRoot, typeof(RectTransform)).transform;
            faceRoot.SetParent(body, false);
            faceRoot.anchorMin = faceRoot.anchorMax = faceRoot.pivot = Vector2.up;
            faceRoot.anchoredPosition = new Vector2(GlassEdge, -GlassEdge);
            faceRoot.sizeDelta = new Vector2(Column, PartHeight);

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
            specials[(int)SheetPart.Tank] = new TankFace();
            specials[(int)SheetPart.Pump] = new PumpFace();
            specials[(int)SheetPart.Hub] = new HubFace();
            specials[(int)SheetPart.Receiver] = new ReceiverFace();
            specials[(int)SheetPart.Funnel] = new FunnelFace();
            specials[(int)SheetPart.Hangar] = new HangarFace();
            specials[(int)SheetPart.Survey] = new SurveyFace();
            specials[(int)SheetPart.Route] = route = new RoutePart();
            specials[(int)SheetPart.Plain] = new PlainFace();
            help = new HelpPanel();
            foreach (var part in specials) part?.Initialize(mining, this, faceRoot, 0, 0, part.Size.x, part.Size.y);
            help.Initialize(mining, this, faceRoot, 0, 0, help.Size.x, help.Size.y);

            // What just happened, or why the key does nothing: on a dark slot, so its colours read (#599).
            note = CasingKit.Sunk(body, "Meldungsfeld", 0, 0, Column, NoteHeight);
            message = CasingKit.Text(note.rectTransform, "Meldung", 10, 0, Column - 20, NoteHeight, 12, CasingKit.LampWarn, TextRole.Body, true);
            CasingKit.Stretch(message.rectTransform, 10, 0, 10, 0);
            note.gameObject.SetActive(false);
            BuildBar(body);
            BuildMenu();
            BuildTip(body);
        }

        /// <summary>
        /// The head: picture and name, below them the lamp with the sentence and the key that helps, then the level
        /// with the key that buys the next one.
        /// </summary>
        private void BuildHead()
        {
            var head = frame.Head;
            const float keys = CasingKit.Pad + 34 + 6 + 34 + 8;
            picture = CasingKit.Picture(head, "Bild", null, CasingKit.Pad + 2, 9, 36, 36, Color.white);
            // Body role: a long name ("Sammeltrichter · <own chain name>") wraps to a second line and shrinks before it is cut.
            UiText.Apply(frame.Title, TextRole.Body, 22);
            CasingFrame.Span(frame.Title.rectTransform, CasingKit.Pad + 46, 7, keys, 38);
            ((RectTransform)frame.Lamp.transform.parent).anchoredPosition = new Vector2(TextX + 2, -54);
            UiText.Apply(frame.Status, TextRole.Body, 13);
            CasingFrame.Span(frame.Status.rectTransform, TextX + 24, 45, CasingKit.Pad, 32);
            fix = CasingControls.Key(head, FixButton, 0, 0, FixWidth, SmallKey, () => Fix(state.Fix), KeyLook.Plain, ButtonVoice.Click, 13);
            CasingFrame.Corner(fix.Rect, CasingKit.Pad, 47);

            pips = CasingGauges.Pips(head, "Stufen", TextX, 87, 66, 8, MaxPips);
            level = CasingKit.Text(head, "Stufe", 0, 0, 10, 24, 13, CasingKit.Cream, TextRole.Caption, true);
            var upgrade = CasingControls.Key(head, UpgradeButton, 0, 0, UpgradeWidth, SmallKey, Upgrade, KeyLook.Plain, ButtonVoice.None, 13);
            CasingFrame.Corner(upgrade.Rect, CasingKit.Pad, 77);
            tiles[(int)Tile.Upgrade] = new Act { Key = upgrade, Button = upgrade.Button, Watch = upgrade.Object.AddComponent<PointerWatch>() };
        }

        /// <summary>The row of actions: what the device takes and gives as worded keys, the main one last and yellow.</summary>
        private void BuildBar(RectTransform body)
        {
            bar = (RectTransform)new GameObject(ActionRow, typeof(RectTransform)).transform;
            bar.SetParent(body, false);
            bar.anchorMin = bar.anchorMax = bar.pivot = Vector2.up;
            bar.sizeDelta = new Vector2(Column, CasingKit.KeyHeight);

            var take = CasingControls.Key(bar, SecondButton, 0, 0, 100, CasingKit.KeyHeight, () => Do(SecondAction), KeyLook.Plain, ButtonVoice.Click, 15);
            tiles[(int)Tile.Take] = new Act { Key = take, Button = take.Button, Watch = take.Object.AddComponent<PointerWatch>() };
            var power = CasingControls.Key(bar, SwitchButton, 0, 0, 100, CasingKit.KeyHeight, Switch, KeyLook.Plain, ButtonVoice.None, 15);
            tiles[(int)Tile.Switch] = new Act { Key = power, Button = power.Button, Watch = power.Object.AddComponent<PointerWatch>() };
            main = CasingControls.Key(bar, MainButton, 0, 0, 100, CasingKit.KeyHeight, () => Do(MainAction), KeyLook.Primary, ButtonVoice.Click, 15);
        }

        /// <summary>Behind the three dots: moving, the guide, dismantling.</summary>
        private void BuildMenu()
        {
            menu = new CasingMenu(frame);
            MakeRow(Tile.Move, MoveButton, Icon.ActMove, UiKit.Paper, Move, true, ButtonVoice.None);
            MakeRow(Tile.Help, HelpButton, Icon.StateQuestion, UiKit.Paper, () => ShowHelp(!HelpShown), true, ButtonVoice.Tab);
            // In the colour of a fault: the cross in the corner closes, this one takes the device down. It asks first,
            // so the menu stays open for the second click.
            MakeRow(Tile.Demolish, DemolishButton, Icon.StateCross, UiKit.Pink, Demolish, false, ButtonVoice.None);
        }

        private void MakeRow(Tile tile, string name, Icon icon, Color32 colour, UnityEngine.Events.UnityAction action, bool closes, ButtonVoice voice)
        {
            var row = menu.Add(name, IconKit.Get(icon, colour), action, closes, voice);
            tiles[(int)tile] = new Act { Row = row, Button = row.Button, Watch = row.Watch };
        }

        /// <summary>Plate over the message line that explains a key; it grows upwards with its text and lets no click through.</summary>
        private void BuildTip(RectTransform body)
        {
            var plate = CasingKit.Tile(body, TipName, 0, 0, Column, SmallKey);
            plate.raycastTarget = true;
            tip = plate.rectTransform;
            tip.anchorMin = tip.anchorMax = tip.pivot = Vector2.zero;
            tipLabel = CasingKit.Text(tip, "Text", TipPad, 5, Column - TipPad * 2, 18, 12, CasingKit.Cream, TextRole.Body);
            tip.gameObject.SetActive(false);
        }

        /// <summary>
        /// Fits the window to the part it shows: the face gives the size, everything else follows (#596).
        /// </summary>
        private void Layout()
        {
            var part = Part;
            Vector2 size = part.Size;
            bool glazed = part.Glazed, actions = HasActions;
            float edge = glazed ? GlassEdge : 0;
            Vector2 area = size + Vector2.one * (edge * 2);
            frame.SetHead(Leveled ? HeadHeight : PlainHead);
            frame.Resize(WindowSize(size, glazed, actions, Leveled));
            if (glass.gameObject.activeSelf != glazed) glass.gameObject.SetActive(glazed);
            if (glazed && glass.rectTransform.sizeDelta != area)
            {
                glass.rectTransform.sizeDelta = area;
                CasingKit.Slice(glass, CasingArt.Glass);
            }
            var at = new Vector2(edge, -edge);
            if (faceRoot.anchoredPosition != at) faceRoot.anchoredPosition = at;
            if (faceRoot.sizeDelta != size) faceRoot.sizeDelta = size;
            part.Fit(size);
            var noteAt = new Vector2(0, -(area.y + NoteGap));
            if (note.rectTransform.anchoredPosition != noteAt) note.rectTransform.anchoredPosition = noteAt;
            if (!Mathf.Approximately(rowWidth, area.x))
            {
                rowWidth = area.x;
                note.rectTransform.sizeDelta = new Vector2(rowWidth, NoteHeight);
                CasingKit.Slice(note, CasingArt.Slot);
                bar.sizeDelta = new Vector2(rowWidth, CasingKit.KeyHeight);
            }
            var barAt = new Vector2(0, -(area.y + NoteGap + NoteHeight + BarGap));
            if (bar.anchoredPosition != barAt) bar.anchoredPosition = barAt;
            if (bar.gameObject.activeSelf != actions) bar.gameObject.SetActive(actions);
            var tipAt = new Vector2(0, actions ? CasingKit.KeyHeight + BarGap : 0);
            if (tip.anchoredPosition != tipAt) tip.anchoredPosition = tipAt;
        }

        /// <summary>The device has a key of its own in the row at the lower edge.</summary>
        private bool HasActions
        {
            get
            {
                var building = Building;
                return (MainAction != SheetAction.None && !Part.HasMain) || (SecondAction != SheetAction.None && Part.Second == null) ||
                    building != null && BuildingSheet.Switchable(building.Kind) && Part.Power == null;
            }
        }

        /// <summary>Share of the spare width of the action row that the main key takes, against 1 for each other key.</summary>
        private const float MainShare = 2;

        private static float Need(CasingKey key, bool withSymbol) => key == null ? 0 : key.Wanted(withSymbol);

        // ------------------------------------------------------------------ frame

        private void Update()
        {
            if (!mining) return;
            bool wanted = mining.Menu == FieldMenu.Building && mining.DeviceExists(mining.Device);
            if (wanted != open)
            {
                open = wanted;
                if (!open)
                {
                    // Lists, the menu and pages of a face close with the window.
                    menu.Close();
                    frame.Reset();
                }
                frame.Root.gameObject.SetActive(open);
                if (open)
                {
                    frame.Root.SetAsLastSibling();
                    openedFrame = Time.frameCount;
                    openedAt = Time.unscaledTime;
                    shown = default;
                }
            }
            if (!open) return;
            if (!shown.Same(mining.Device)) Switched();
            else if (Time.unscaledTime >= refreshAt) Refresh();
            var events = EventSystem.current;
            int now = TileToExplain(events ? events.currentSelectedGameObject : null);
            if (now != explained)
            {
                explained = now;
                explainedAt = Time.unscaledTime;
                FillFooter();
            }
            if (Time.frameCount > openedFrame && mining.MenuInteract && !Editing && CasingBack.Count == 0) Do(KeyAction);
            if (events && (!events.currentSelectedGameObject || !events.currentSelectedGameObject.activeInHierarchy)) SelectFirst();
        }

        /// <summary>The window shows another device: with its face, never with the guide of the one before.</summary>
        private void Switched()
        {
            shown = mining.Device;
            confirmUntil = 0;
            HelpShown = false;
            explained = NoTile;
            menu.Close();
            frame.Reset();
            face = specials[(int)Special] ?? specials[(int)SheetPart.Plain];
            Refresh();
            SelectFirst();
        }

        private SheetPart Special
        {
            get
            {
                if (shown.Kind == DeviceKind.Robot) return SheetPart.Robots;
                if (shown.Kind == DeviceKind.Building) return BuildingSheet.Part(mining.Buildings.Ledger.Find(shown.Id).Kind);
                if (Junction != null) return SheetPart.Junction;
                return shown.Line.IsFunnel(shown.Node) ? SheetPart.Funnel : SheetPart.Route;
            }
        }

        private JunctionMast Junction => shown.Kind == DeviceKind.Node && mining.Beams ? mining.Beams.JunctionOf(shown.Line, shown.Node) : null;

        private DevicePart Part => HelpShown ? help : face;

        private void SelectFirst()
        {
            var events = EventSystem.current;
            if (!events) return;
            var first = main.Object.activeInHierarchy ? main.Object : Part.First;
            quiet = first && first.activeInHierarchy ? first : frame.Close.Object;
            events.SetSelectedGameObject(quiet);
        }

        /// <summary>Lays the guide over the face, or takes it away again.</summary>
        public void ShowHelp(bool on = true)
        {
            if (HelpShown == on) return;
            HelpShown = on;
            Redraw();
        }

        /// <summary>Rebuilds the window now (after a click in one of its parts).</summary>
        public void Redraw(bool select = false)
        {
            if (!open || !mining.DeviceExists(shown) || !shown.Same(mining.Device)) return;
            Refresh();
            var first = select ? Part.First : null;
            if (first && EventSystem.current) EventSystem.current.SetSelectedGameObject(first);
        }

        // ------------------------------------------------------------------ actions

        private SheetAction MainAction => shown.Kind == DeviceKind.Building ? BuildingSheet.Main(mining.Buildings.Ledger.Find(shown.Id).Kind)
            : shown.Kind == DeviceKind.Robot ? SheetAction.StartStop
            : shown.Line.IsFunnel(shown.Node) && Junction == null ? SheetAction.Fill : SheetAction.None;

        private SheetAction SecondAction => shown.Kind == DeviceKind.Building ? BuildingSheet.Second(mining.Buildings.Ledger.Find(shown.Id).Kind)
            : shown.Kind == DeviceKind.Robot ? SheetAction.Take : SheetAction.None;

        /// <summary>What E does now: the main action, or taking out when a store finds nothing to store in the backpack.</summary>
        private SheetAction KeyAction => MainAction == SheetAction.Store && !BuildingSheet.Wants(mining.Buildings.Ledger.Find(shown.Id).Kind,
            mining.Elevator.Freight.Program, mining.Inventory) ? SecondAction : MainAction;

        /// <summary>The nearest find is shown from anywhere, everything else needs the player beside the device.</summary>
        private bool Reachable(SheetAction action) => near || action == SheetAction.Survey;

        internal void ActivateMain() => Do(MainAction);
        internal void ActivateSecond() => Do(SecondAction);
        internal void ActivateFix() => Fix(state.Fix);

        private void Do(SheetAction action)
        {
            if (!open || !mining.DeviceExists(shown)) return;
            near = mining.AtDevice(shown);
            if (action != SheetAction.None && !Reachable(action))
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

        /// <summary>A dimmed tile can still be reached and pressed; it then only says why it does nothing.</summary>
        private void Insist(Tile tile)
        {
            UiSound.Denied();
            Explain(tile);
        }

        private void Explain(Tile tile)
        {
            quiet = null;
            explained = (int)tile;
            explainedAt = Time.unscaledTime;
            Redraw();
        }

        internal void Switch()
        {
            if (Building?.Moving == true) { Insist(Tile.Switch); return; }
            mining.SwitchDevice(shown);
            Redraw();
        }

        private void Move()
        {
            if (!mining.AtDevice(shown) || Building?.Moving == true) { Insist(Tile.Move); return; }
            mining.MoveDevice(shown);
        }

        private void Upgrade()
        {
            // The credits may have changed since the last refresh.
            FillUpgrade(DeviceText.EntryId(mining, shown), Building);
            if (!upgradePossible) { Insist(Tile.Upgrade); return; }
            if (shown.Kind == DeviceKind.Building) mining.Buildings.TryUpgrade(shown.Id);
            Redraw();
        }

        /// <summary>The first click asks and names what comes back, the second one within a few seconds dismantles.</summary>
        private void Demolish()
        {
            if (!mining.AtDevice(shown) || !mining.DescribeDemolish(shown).Allowed) { Insist(Tile.Demolish); return; }
            if (Time.unscaledTime > confirmUntil)
            {
                confirmUntil = Time.unscaledTime + ConfirmSeconds;
                UiSound.Press(ButtonVoice.Click);
                Explain(Tile.Demolish);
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
                case SheetFix.LinkOut: mining.StartBeamAt(shown, what == SheetFix.LinkIn); return;
                case SheetFix.Links: mining.ShowOnMap(shown); return;
                case SheetFix.Part:
                    HelpShown = false;
                    Redraw(true);
                    return;
                case SheetFix.Move: mining.MoveDevice(shown); return;
                case SheetFix.Take: mining.TakeFromDevice(shown); break;
                case SheetFix.Build:
                    mining.CloseMenu();
                    mining.OpenBuildPanel();
                    return;
            }
            Redraw();
        }

        // ------------------------------------------------------------------ what the faces may ask

        /// <summary>Tier, licence and settings the key figures of the device depend on.</summary>
        internal CardContext Context => new CardContext
        {
            BeamTier = shown.Kind == DeviceKind.Node ? shown.Line.Tier(shown.Node) : mining.Beams ? mining.Beams.License : 0,
            CompletedContracts = mining.Elevator.Freight.CompletedContracts, Beam = mining.Beams ? mining.Beams.Settings : null,
            Water = mining.Elevator.WaterSettings, Precision = mining.Precision ? mining.Precision.Spec : null
        };

        /// <summary>Level of the device from 0 and number of levels it has (1 = it has none).</summary>
        internal int LevelIndex => shown.Kind == DeviceKind.Building ? Building.Level : shown.Kind == DeviceKind.Node ? shown.Line.Tier(shown.Node) : 0;
        /// <summary>The head shows the row with the level: the device has levels or says something in their place.</summary>
        public bool Leveled { get; private set; } = true;

        internal int Tiers => shown.Kind == DeviceKind.Building ? Building.Entry.Tiers : shown.Kind == DeviceKind.Node ? BeamTiers.Highest + 1 : 1;

        private Building Building => shown.Kind == DeviceKind.Building ? mining.Buildings.Ledger.Find(shown.Id) : null;
        private Machines.MiningRobot Robot => shown.Kind == DeviceKind.Robot
            ? mining.FleetOf(shown.Fleet).RobotOrNull(mining.RobotIndex(shown)) : null;

        // ------------------------------------------------------------------ texts

        private void Refresh()
        {
            refreshAt = Time.unscaledTime + RefreshSeconds;
            string id = DeviceText.EntryId(mining, shown);
            picture.sprite = GameIcons.Build(id);
            frame.SetTitle(DeviceText.Name(mining, shown));
            string levelText = DeviceText.Level(mining, shown);
            if (level.text != levelText) level.text = levelText;
            int tiers = Tiers;
            bool stepped = tiers > 1;
            Leveled = stepped || levelText.Length > 0;
            if (pips.gameObject.activeSelf != stepped) pips.gameObject.SetActive(stepped);
            if (stepped) CasingGauges.SetPips(pips, LevelIndex + 1, Mathf.Min(tiers, MaxPips));
            CasingFrame.Span(level.rectTransform, stepped ? TextX + 76 : TextX, 79, CasingKit.Pad + (stepped ? UpgradeWidth + 8 : 0), 24);

            state = mining.DeviceStatus(shown);
            bool recalled = Robot?.End == Machines.RobotEnd.Recalled;
            frame.SetStatus(recalled ? Localization.Text("robot.recalled") : DeviceText.Status(state), DeviceText.Tone(state.Tone),
                state.Tone == SheetTone.Stopped);
            bool fixable = state.Fix != SheetFix.None && !face.Offers(state.Fix);
            fix.Show(fixable);
            if (fixable) fix.SetText(Localization.Text("fix." + state.Fix));
            CasingFrame.Span(frame.Status.rectTransform, TextX + 24, 45, CasingKit.Pad + (fixable ? FixWidth + 8 : 0), 32);

            near = mining.AtDevice(shown);
            dismantling = mining.DescribeDemolish(shown);
            FillUpgrade(id, Building);
            Layout();
            FillBar();

            foreach (var part in specials) part?.Show(part == face && !HelpShown);
            help.Show(HelpShown);
            Part.Refresh(shown);
            FillFooter();
        }

        private string ActionText(SheetAction action)
        {
            if (action == SheetAction.StartStop)
                return Localization.Text(Robot?.State switch
                {
                    Machines.RobotState.Stopped => "action.Start",
                    Machines.RobotState.Finished => "fleet.done",
                    _ => "action.Stop"
                });
            return Localization.Text("action." + action);
        }

        /// <summary>Which keys and entries there are, where they stand and which of them can be used now.</summary>
        private void FillBar()
        {
            var building = Building;
            bool still = building?.Moving != true;
            var first = MainAction;
            var second = SecondAction;
            bool switchable = building != null && BuildingSheet.Switchable(building.Kind);
            // E takes out when a store finds nothing to store: then that key is the yellow one.
            bool takes = first != SheetAction.None && KeyAction == second;
            Set(Tile.Take, second != SheetAction.None && Part.Second == null, Reachable(second), takes);
            Set(Tile.Switch, switchable && Part.Power == null, still, false);
            Set(Tile.Move, true, near && still, false);
            Set(Tile.Upgrade, Tiers > 1, upgradePossible, false);
            Set(Tile.Demolish, true, near && dismantling.Allowed, false);
            Set(Tile.Help, true, true, HelpShown);
            if (second != SheetAction.None)
            {
                if (Part.Second != null)
                    Part.Second.Write(ActionText(second), Reachable(second), takes, takes && Reachable(second) ? InputHints.Key(DeviceText.InteractAction) : string.Empty);
                else tiles[(int)Tile.Take].Key.SetText(ActionText(second));
            }
            if (switchable)
            {
                string word = Localization.Text(mining.ShownSwitchedOff(building) ? "device.switchOn" : "device.switchOff");
                if (Part.Power != null) Part.Power.Write(word, still, false, null);
                else tiles[(int)Tile.Switch].Key.SetText(word);
            }
            tiles[(int)Tile.Upgrade].Key.SetText(Localization.Text("head.upgrade"));
            tiles[(int)Tile.Move].Row.SetText(Localization.Text("menu.move"));
            tiles[(int)Tile.Help].Row.SetText(Localization.Text(HelpShown ? "menu.helpBack" : "menu.help"));
            tiles[(int)Tile.Demolish].Row.SetText(Asking ? UiKit.BadTag + Localization.Text("device.demolishSure") + UiKit.EndTag
                : Localization.Text("menu.demolish"));

            bool available = first != SheetAction.None, shows = available && !Part.HasMain;
            main.Show(shows);
            bool usable = available && Reachable(first), keyed = usable && KeyAction == first;
            if (available && Part.HasMain)
            {
                bool ended = first == SheetAction.StartStop && Robot?.State == Machines.RobotState.Finished;
                Part.Main.Write(ActionText(first), usable && !ended, !takes, keyed && !ended ? InputHints.Key(DeviceText.InteractAction) : string.Empty);
            }
            if (shows)
            {
                main.SetText(ActionText(first));
                main.SetLook(takes ? KeyLook.Plain : KeyLook.Primary);
                main.SetKeyCap(keyed ? InputHints.Key(DeviceText.InteractAction) : string.Empty);
                main.Label.alpha = usable ? 1 : .45f;
            }
            var take = tiles[(int)Tile.Take];
            if (take.There) take.Key.SetKeyCap(takes && Reachable(second) ? InputHints.Key(DeviceText.InteractAction) : string.Empty);

            // The keys share the row by what their words need; what is left over goes mostly to the main one. Where the
            // row is too tight for that (three keys in a narrow window), the keys beside the main one drop their symbol.
            var takeKey = take.There ? take.Key : null;
            var switchKey = tiles[(int)Tile.Switch].There ? tiles[(int)Tile.Switch].Key : null;
            var mainKey = shows ? main : null;
            int count = (takeKey != null ? 1 : 0) + (switchKey != null ? 1 : 0) + (mainKey != null ? 1 : 0);
            if (count == 0) return;
            float room = rowWidth - (count - 1) * CasingKit.Gap;
            bool tight = Need(takeKey, true) + Need(switchKey, true) + Need(mainKey, true) > room;
            takeKey?.SetBare(tight);
            switchKey?.SetBare(tight);
            float takeNeed = Need(takeKey, !tight), switchNeed = Need(switchKey, !tight), mainNeed = Need(mainKey, true);
            float need = takeNeed + switchNeed + mainNeed, spare = room - need;
            float weight = (takeKey != null ? 1 : 0) + (switchKey != null ? 1 : 0) + (mainKey != null ? MainShare : 0), x = 0;
            // Too tight even so: every key gives up the same share and its word shrinks.
            float squeeze = spare < 0 ? room / need : 1;
            if (spare < 0) spare = 0;
            if (takeKey != null)
            {
                float w = Mathf.Floor(takeNeed * squeeze + spare / weight);
                takeKey.Place(x, 0, mainKey == null && switchKey == null ? rowWidth : w);
                x += w + CasingKit.Gap;
            }
            if (switchKey != null)
            {
                float w = Mathf.Floor(switchNeed * squeeze + spare / weight);
                switchKey.Place(x, 0, mainKey == null ? rowWidth - x : w);
                x += w + CasingKit.Gap;
            }
            if (shows) main.Place(x, 0, rowWidth - x);
        }

        private void Set(Tile which, bool there, bool usable, bool lit)
        {
            var tile = tiles[(int)which];
            tile.There = there;
            if (tile.Row != null)
            {
                tile.Row.There = there;
                tile.Row.SetUsable(usable);
                return;
            }
            tile.Key.Show(there);
            if (!there) return;
            tile.Key.SetLook(lit ? KeyLook.Primary : KeyLook.Plain);
            float alpha = usable ? 1 : .45f;
            if (!Mathf.Approximately(tile.Key.Label.alpha, alpha)) tile.Key.Label.alpha = alpha;
        }

        /// <summary>What the next level costs and brings, or why it cannot be bought.</summary>
        private void FillUpgrade(string id, Building building)
        {
            upgradePossible = false;
            int at = LevelIndex, tiers = Tiers;
            if (at >= tiers - 1)
            {
                upgradeText = Localization.Text(tiers > 1 ? "device.highest" : "device.noUpgrade");
                return;
            }
            int price;
            string problem = null;
            object argument = null;
            var freight = mining.Elevator.Freight;
            if (building != null)
            {
                problem = BuildRules.UpgradeProblem(building, mining.Licenses, freight.CompletedContracts, freight.Credits, out argument);
                price = building.Entry.Price(at + 1);
            }
            else
            {
                // Masts and funnels get their tier with the licence, all at once and for free (#560).
                price = 0;
                problem = "beam.licenseNeeded";
                argument = BeamTiers.Numeral(at + 1);
            }
            upgradePossible = problem == null;
            string step = shown.Kind == DeviceKind.Node ? Localization.Format("panel.beamLevel", BeamTiers.Numeral(at), BeamTiers.Numeral(at + 1))
                : Localization.Format("panel.upgradeLevel", at + 1, at + 2);
            int count = BuildCardFacts.Upgrade(id, at, Context, steps);
            upgradeText = building != null ? Localization.Format("garage.upgrade", price) + "  ·  " + step : step;
            if (count > 0) upgradeText += "\n" + FactText.Upgrades(steps, count, "  ·  ");
            if (problem != null) upgradeText += "\n" + Warning(Localization.Format(problem, argument));
        }

        private bool Asking => Time.unscaledTime <= confirmUntil;

        private static string Warning(string text) => UiKit.WarnTag + text + UiKit.EndTag;

        private string DemolishText()
        {
            if (dismantling.Kind == DemolishKind.None) return Localization.Text("demolish.title");
            if (!dismantling.Allowed)
                return Warning(dismantling.LockArgument != null ? Localization.Format(dismantling.LockReason, dismantling.LockArgument)
                    : Localization.Text(dismantling.LockReason));
            string text = (Asking ? UiKit.BadTag + Localization.Text("device.demolishSure") + UiKit.EndTag : Localization.Text("demolish.title")) +
                "  ·  " + Localization.Format("device.refund", dismantling.Refund);
            if (dismantling.Content > 0)
                text += "\n" + Localization.Format(dismantling.Destination == ContentDestination.Backpack ? "demolish.toPack" : "demolish.toCapsule",
                    (dismantling.Content + HarvestInventory.CubicMetre - 1) / HarvestInventory.CubicMetre);
            if (dismantling.NoteKey != null)
                text += "\n" + (dismantling.NoteArgument != null ? Localization.Format(dismantling.NoteKey, dismantling.NoteArgument)
                    : Localization.Text(dismantling.NoteKey));
            return text;
        }

        // ------------------------------------------------------------------ key line and explanations

        private DevicePart.ActionKey OnGlass(int index) =>
            index == (int)Tile.Take ? Part.Second : index == (int)Tile.Switch ? Part.Power : null;

        /// <summary>The symbol to explain: under the pointer, waiting for the second click, or selected with keys or stick.</summary>
        private int TileToExplain(GameObject selected)
        {
            // A resting pointer says nothing while the gamepad is in use.
            if (InputHints.Scheme != InputScheme.Gamepad)
            {
                for (int i = 0; i < TileCount; i++)
                {
                    var action = OnGlass(i);
                    if (action != null ? action.Watch.Over : tiles[i].There && tiles[i].Button.gameObject.activeInHierarchy && tiles[i].Watch.Over)
                    {
                        quiet = selected;
                        return i;
                    }
                }
            }
            if (Asking) return (int)Tile.Demolish;
            if (selected == quiet) return NoTile;
            quiet = null;
            for (int i = 0; i < TileCount; i++)
            {
                var action = OnGlass(i);
                if (action != null ? action.Button.gameObject == selected : tiles[i].There && tiles[i].Button.gameObject == selected) return i;
            }
            return NoTile;
        }

        private string Explanation(Tile tile)
        {
            string text;
            switch (tile)
            {
                case Tile.Take: text = ActionText(SecondAction); break;
                case Tile.Switch:
                    text = Localization.Text(mining.ShownSwitchedOff(Building) ? "device.switchOn" : "device.switchOff");
                    return Building.Moving ? text + "\n" + Warning(DeviceText.Status(state)) : text;
                case Tile.Move:
                    text = Localization.Text("window.move");
                    if (Building?.Moving == true) return text + "\n" + Warning(DeviceText.Status(state));
                    break;
                case Tile.Upgrade: return upgradeText;
                case Tile.Demolish: text = DemolishText(); break;
                default: return Localization.Text(HelpShown ? "window.back" : "window.help");
            }
            return near ? text : text + "\n" + Warning(Localization.Text("device.tooFar"));
        }

        /// <summary>
        /// Below the face: an explanation on its plate, else for some seconds what just happened, else why the key of the
        /// main action does nothing. The newer one wins.
        /// </summary>
        private void FillFooter()
        {
            bool recent = mining.MessageTime >= openedAt && Time.unscaledTime - mining.MessageTime < MessageSeconds;
            bool present = explained != NoTile && (tiles[explained].There || OnGlass(explained) != null);
            bool explains = present && !(recent && mining.MessageTime >= explainedAt);
            string said = recent && !explains ? mining.BuildMessage : !explains && KeyAction != SheetAction.None && !Reachable(KeyAction)
                ? Localization.Text("device.tooFar") : string.Empty;
            if (message.text != said) message.text = said;
            bool says = said.Length > 0;
            if (note.gameObject.activeSelf != says) note.gameObject.SetActive(says);
            if (tip.gameObject.activeSelf != explains) tip.gameObject.SetActive(explains);
            if (!explains) return;
            tip.SetAsLastSibling();
            string text = Explanation((Tile)explained);
            if (tipLabel.text == text && Mathf.Approximately(tipWidth, rowWidth)) return;
            tipLabel.text = text;
            tipWidth = rowWidth;
            float width = rowWidth - TipPad * 2;
            float height = Mathf.Max(18, Mathf.Ceil(tipLabel.GetPreferredValues(text, width, 0).y) + 2);
            tipLabel.rectTransform.sizeDelta = new Vector2(width, height);
            tip.sizeDelta = new Vector2(rowWidth, height + 10);
            CasingKit.Slice(tip.GetComponent<Image>(), CasingArt.Tile);
        }
    }

    /// <summary>Knows whether the pointer is over its object (a symbol that explains itself).</summary>
    public sealed class PointerWatch : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public bool Over { get; private set; }

        public void OnPointerEnter(PointerEventData eventData) => Over = true;
        public void OnPointerExit(PointerEventData eventData) => Over = false;
        private void OnDisable() => Over = false;
    }
}
