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
    /// The one window of every building, beam chain and robot (FieldMenu.Building, ENTSCHEIDUNGEN.md #246, #332). Docked
    /// to the right edge without dimming, always the same size, without tabs. From top to bottom: picture, name and level
    /// pips; one sentence that says what the device does now with the button that helps; one row of actions (the main one
    /// with its word and key, the others as symbols); the face of the device, one large part that shows what it does
    /// (<see cref="SheetPart"/>); the key line. The line explains a symbol while it is under the pointer or selected: price
    /// and gain of the next level, what dismantling gives back. "?" lays the guide over the face. E again runs the main
    /// action, Esc/B closes. All commands go through <see cref="EarthMining"/> and the registry, so a guest asks the host.
    /// Texts are rebuilt four times a second while it is open and at once after every click.
    /// </summary>
    public sealed class BuildingScreen : MonoBehaviour
    {
        public const string ObjectName = "Gebäudefenster";
        public const string MainButton = "Aktion:Haupt", SecondButton = "Aktion:Zweit", SwitchButton = "Aktion:Schalter", UpgradeButton = "Aktion:Ausbauen",
            MoveButton = "Aktion:Versetzen", DemolishButton = "Aktion:Abreissen", HelpButton = "Aktion:Hilfe", FixButton = "Aktion:Lösung",
            CloseButton = "Fenster:Schließen";
        /// <summary>Object that holds the faces and the guide; exactly one child of it is active.</summary>
        public const string FaceRoot = "Gesicht";
        /// <summary>Plate that explains a symbol of the action row.</summary>
        public const string TipName = "Symbolerklärung";

        /// <summary>Size of the window; <see cref="Column"/> × <see cref="PartHeight"/> is the size of every face.</summary>
        public const float Width = 440, Height = 600, Column = 416, Pad = 12;
        public const float BodyY = 162, PartHeight = 404;
        private const float BarY = 130, BarHeight = 28, IconWidth = 32, BarGap = 4, SymbolSize = 16, TipPad = 10;
        private const float RefreshSeconds = .25f, ConfirmSeconds = 4, MessageSeconds = 7;
        private const int MaxPips = 6;

        /// <summary>The tiles that are only a symbol, in their order in the row.</summary>
        private enum Tile { Take, Switch, Move, Upgrade, Demolish, Help }
        private const int TileCount = 6, NoTile = -1;

        private sealed class IconTile
        {
            public Button Button;
            public TextMeshProUGUI Label;
            public Image Symbol;
            public PointerWatch Watch;
            public bool There;
        }

        private EarthMining mining;
        private RectTransform veil, card, sentenceRect, mainKey, tip;
        private Image picture, lamp, edge, mainSymbol;
        private Image[] pips;
        private TextMeshProUGUI title, level, status, fixLabel, footer, message, mainLabel, tipLabel;
        private Button fix, main;
        private readonly IconTile[] tiles = new IconTile[TileCount];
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
        private float refreshAt, confirmUntil, openedAt, explainedAt;
        private int openedFrame, explained = NoTile;
        /// <summary>Selected object that explains nothing: the window chose it itself, or the pointer left it.</summary>
        private GameObject quiet;

        /// <summary>A text field of the window has the keyboard.</summary>
        public bool Editing => open && route != null && route.Editing;
        /// <summary>Status sentence as shown (tests).</summary>
        public string StatusText => status.text;
        public SheetStatus State => state;
        /// <summary>The large part of the device shown now.</summary>
        public DevicePart Face => face;
        /// <summary>The guide covers the face.</summary>
        public bool HelpShown { get; private set; }

        // ------------------------------------------------------------------ building the window

        public void Initialize(EarthMining owner, RectTransform screen)
        {
            mining = owner;
            veil = ScreenKit.Dock(screen, ObjectName, out card, new Vector2(Width, Height));
            var background = card.gameObject.AddComponent<Image>();
            // Fully opaque: the window carries small text, and in linear colour space even a few percent of bright sky or
            // sand show clearly through a dark plate.
            Color32 plate = UiKit.Ink;
            plate.a = 255;
            background.color = plate;
            background.raycastTarget = true;
            UiKit.Round(background, 22);
            // The light strip on the left edge takes the colour of the device's state.
            edge = UiKit.Box(card, 0, 14, 3, Height - 28, UiKit.Cyan);
            edge.name = "Zustandskante";

            picture = UiKit.Picture(card, "Bild", null, Pad, 10, 66, 66);
            // Body role: a long name ("Sammeltrichter · <own chain name>") wraps to a second line and shrinks before it is cut.
            title = Text(card, "Titel", 88, 4, Width - 88 - 50, 40, 20, UiKit.Paper, TextRole.Body, true);
            pips = ScreenKit.Pips(card, 88, 46, MaxPips, 16);
            level = Text(card, "Stufe", 88, 56, 220, 20, 12, UiKit.Selection, TextRole.Caption, true);
            // A small cross: the word and its key stand in the footer.
            var (close, closeLabel) = Pill(card, CloseButton, Width - Pad - 30, 10, 30, 26, 12, () => mining.CloseMenu(), ButtonVoice.Back);
            closeLabel.gameObject.SetActive(false);
            UiKit.Picture((RectTransform)close.transform, "Symbol", IconKit.Get(Icon.StateCross, UiKit.Paper), 7, 5, SymbolSize, SymbolSize);

            var sentence = UiKit.Box(card, Pad, 84, Column, 40, UiKit.Deep);
            sentence.name = "Zustand";
            UiKit.Round(sentence, 12);
            sentenceRect = sentence.rectTransform;
            lamp = UiGauges.Lamp(sentenceRect, "Lampe", 12, 14);
            status = Text(sentenceRect, "Satz", 32, 3, Column - 40, 34, 13, UiKit.Paper, TextRole.Body, true);
            (fix, fixLabel) = Pill(sentenceRect, FixButton, Column - 146, 6, 140, 28, 12, () => Fix(state.Fix));

            BuildBar();

            var body = (RectTransform)new GameObject(FaceRoot, typeof(RectTransform)).transform;
            body.SetParent(card, false);
            body.anchorMin = body.anchorMax = body.pivot = Vector2.up;
            body.anchoredPosition = new Vector2(Pad, -BodyY);
            body.sizeDelta = new Vector2(Column, PartHeight);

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
            foreach (var part in specials) part?.Initialize(mining, this, body, 0, 0, Column, PartHeight);
            help.Initialize(mining, this, body, 0, 0, Column, PartHeight);

            footer = ScreenKit.KeyHint(card, Pad + 2, Height - 30, Column - 4, TextAlignmentOptions.MidlineLeft);
            footer.name = "Fußzeile";
            message = Text(card, "Meldung", Pad + 2, Height - 34, Column - 4, 30, 12, UiKit.Selection, TextRole.Body, true);
            BuildTip();
        }

        /// <summary>The row of actions: the main one with its word, the others as symbols.</summary>
        private void BuildBar()
        {
            var bar = (RectTransform)new GameObject("Aktionen", typeof(RectTransform)).transform;
            bar.SetParent(card, false);
            bar.anchorMin = bar.anchorMax = bar.pivot = Vector2.up;
            bar.anchoredPosition = new Vector2(Pad, -BarY);
            bar.sizeDelta = new Vector2(Column, BarHeight);

            (main, mainLabel) = Pill(bar, MainButton, 0, 0, Column, BarHeight, 13, () => Do(MainAction));
            UiText.Apply(mainLabel, TextRole.Caption, 13);
            mainLabel.alignment = TextAlignmentOptions.MidlineLeft;
            mainLabel.rectTransform.anchoredPosition = new Vector2(32, -1);
            mainSymbol = UiKit.Picture((RectTransform)main.transform, "Symbol", null, 10, (BarHeight - SymbolSize) * .5f, SymbolSize, SymbolSize);
            mainKey = UiGauges.KeyCap((RectTransform)main.transform, "Taste", 0, 5, 18);

            MakeTile(bar, Tile.Take, SecondButton, Icon.ActUnload, UiKit.Paper, () => Do(SecondAction));
            MakeTile(bar, Tile.Switch, SwitchButton, Icon.ActPower, UiKit.Paper, Switch, ButtonVoice.None);
            MakeTile(bar, Tile.Move, MoveButton, Icon.ActMove, UiKit.Paper, Move, ButtonVoice.None);
            MakeTile(bar, Tile.Upgrade, UpgradeButton, Icon.ActUpgrade, UiKit.Selection, Upgrade, ButtonVoice.None);
            // In the colour of a fault: the cross in the corner closes, this one takes the device down.
            MakeTile(bar, Tile.Demolish, DemolishButton, Icon.StateCross, UiKit.Pink, Demolish, ButtonVoice.None);
            MakeTile(bar, Tile.Help, HelpButton, Icon.StateQuestion, UiKit.Paper, () => ShowHelp(!HelpShown), ButtonVoice.Tab);
        }

        private void MakeTile(RectTransform bar, Tile tile, string name, Icon icon, Color32 colour, UnityEngine.Events.UnityAction action,
            ButtonVoice voice = ButtonVoice.Click)
        {
            var (button, label) = Pill(bar, name, 0, 0, IconWidth, BarHeight, 12, action, voice);
            label.gameObject.SetActive(false);
            tiles[(int)tile] = new IconTile
            {
                Button = button, Label = label, Watch = button.gameObject.AddComponent<PointerWatch>(),
                Symbol = UiKit.Picture((RectTransform)button.transform, "Symbol", IconKit.Get(icon, colour), (IconWidth - SymbolSize) * .5f,
                    (BarHeight - SymbolSize) * .5f, SymbolSize, SymbolSize)
            };
        }

        /// <summary>Plate over the key line that explains a symbol; it grows upwards with its text and lets no click through.</summary>
        private void BuildTip()
        {
            var plate = UiKit.Box(card, 0, 0, Column, BarHeight, UiKit.Deep);
            plate.name = TipName;
            plate.raycastTarget = true;
            UiKit.Round(plate, 14);
            tip = plate.rectTransform;
            tip.anchorMin = tip.anchorMax = tip.pivot = Vector2.zero;
            tip.anchoredPosition = new Vector2(Pad, 4);
            tipLabel = Text(tip, "Text", TipPad, 5, Column - TipPad * 2, 18, 12, UiKit.Paper, TextRole.Body);
            tip.gameObject.SetActive(false);
        }

        private static TextMeshProUGUI Text(RectTransform parent, string name, float x, float y, float w, float h, int size, Color color,
            TextRole role, bool bold = false, TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft)
        {
            var label = UiKit.Label(parent, UiKit.Font, x, y, w, h, size, color, role, bold, alignment);
            label.name = name;
            return label;
        }

        private static (Button button, TextMeshProUGUI label) Pill(RectTransform parent, string name, float x, float y, float w, float h,
            float size, UnityEngine.Events.UnityAction action, ButtonVoice voice = ButtonVoice.Click)
        {
            var pill = ScreenKit.Pill(parent, x, y, w, h, size, action, voice);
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
            var events = EventSystem.current;
            int now = TileToExplain(events ? events.currentSelectedGameObject : null);
            if (now != explained)
            {
                explained = now;
                explainedAt = Time.unscaledTime;
                FillFooter();
            }
            if (Time.frameCount > openedFrame && mining.MenuInteract && !Editing) Do(KeyAction);
            if (events && (!events.currentSelectedGameObject || !events.currentSelectedGameObject.activeInHierarchy)) SelectFirst();
        }

        /// <summary>The window shows another device: with its face, never with the guide of the one before.</summary>
        private void Switched()
        {
            shown = mining.Device;
            confirmUntil = 0;
            HelpShown = false;
            explained = NoTile;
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
            var first = main.gameObject.activeInHierarchy ? main.gameObject : Part.First;
            quiet = first && first.activeInHierarchy ? first : tiles[(int)Tile.Help].Button.gameObject;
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

        private void Switch()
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
            else if (shown.Kind == DeviceKind.Node) mining.UpgradeBeamNode(shown.Line, shown.Node);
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
        internal int Tiers => shown.Kind == DeviceKind.Building ? Building.Entry.Tiers : shown.Kind == DeviceKind.Node ? BeamTiers.Highest + 1 : 1;

        private Building Building => shown.Kind == DeviceKind.Building ? mining.Buildings.Ledger.Find(shown.Id) : null;

        // ------------------------------------------------------------------ texts

        private void Refresh()
        {
            refreshAt = Time.unscaledTime + RefreshSeconds;
            string id = DeviceText.EntryId(mining, shown);
            picture.sprite = GameIcons.Build(id);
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
            status.rectTransform.sizeDelta = new Vector2(Column - 40 - (fixable ? 148 : 0), 34);

            near = mining.AtDevice(shown);
            dismantling = mining.DescribeDemolish(shown);
            FillUpgrade(id, Building);
            FillBar();

            foreach (var part in specials) part?.Show(part == face && !HelpShown);
            help.Show(HelpShown);
            Part.Refresh(shown);
            FillFooter();
        }

        private string ActionText(SheetAction action)
        {
            if (action == SheetAction.StartStop)
                return Localization.Text(mining.FleetOf(shown.Fleet).Robot(mining.RobotIndex(shown)).State == Machines.RobotState.Stopped
                    ? "action.Start" : "action.Stop");
            return Localization.Text("action." + action);
        }

        private static Icon Symbol(SheetAction action) => action switch
        {
            SheetAction.Take => Icon.ActUnload, SheetAction.Survey => Icon.ActScan, SheetAction.Teleport => Icon.ActWalk,
            SheetAction.StartStop => Icon.ActPower, _ => Icon.ActLoad
        };

        /// <summary>Which tiles there are, where they stand and which of them can be used now.</summary>
        private void FillBar()
        {
            var building = Building;
            bool still = building?.Moving != true;
            var first = MainAction;
            var second = SecondAction;
            Set(Tile.Take, second != SheetAction.None, Reachable(second), first != SheetAction.None && KeyAction == second);
            Set(Tile.Switch, building != null && BuildingSheet.Switchable(building.Kind), still, false);
            Set(Tile.Move, true, near && still, false);
            Set(Tile.Upgrade, Tiers > 1, upgradePossible, false);
            Set(Tile.Demolish, true, near && dismantling.Allowed, false);
            Set(Tile.Help, true, true, HelpShown);
            ScreenKit.Rim(tiles[(int)Tile.Demolish].Button.targetGraphic, Asking ? UiKit.Pink : default(Color32));

            int count = 0;
            for (int i = 0; i < TileCount; i++) if (tiles[i].There) count++;
            float x = 0;
            bool shows = first != SheetAction.None;
            if (main.gameObject.activeSelf != shows) main.gameObject.SetActive(shows);
            if (shows)
            {
                float width = Column - count * (IconWidth + BarGap);
                x = width + BarGap;
                bool usable = Reachable(first), keyed = usable && KeyAction == first;
                mainLabel.text = ActionText(first);
                ScreenKit.SetActive(main, mainLabel, keyed);
                mainLabel.alpha = usable ? 1 : .45f;
                mainSymbol.sprite = IconKit.Get(Symbol(first), UiKit.Paper);
                mainSymbol.color = new Color(1, 1, 1, usable ? 1 : .4f);
                ((RectTransform)main.transform).sizeDelta = new Vector2(width, BarHeight);
                if (mainKey.gameObject.activeSelf != keyed) mainKey.gameObject.SetActive(keyed);
                float cap = 0;
                if (keyed)
                {
                    cap = UiGauges.SetKeyCap(mainKey, InputHints.Key(DeviceText.InteractAction)) + 8;
                    mainKey.anchoredPosition = new Vector2(width - cap, -5);
                }
                mainLabel.rectTransform.sizeDelta = new Vector2(width - 32 - cap - 6, BarHeight - 2);
            }
            for (int i = 0; i < TileCount; i++)
            {
                if (!tiles[i].There) continue;
                ((RectTransform)tiles[i].Button.transform).anchoredPosition = new Vector2(x, 0);
                x += IconWidth + BarGap;
            }
        }

        private void Set(Tile which, bool there, bool usable, bool lit)
        {
            var tile = tiles[(int)which];
            tile.There = there;
            if (tile.Button.gameObject.activeSelf != there) tile.Button.gameObject.SetActive(there);
            if (!there) return;
            ScreenKit.SetActive(tile.Button, tile.Label, lit);
            tile.Symbol.color = new Color(1, 1, 1, usable ? 1 : .4f);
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
                price = mining.Beams.UpgradePrice(shown.Line, shown.Node, at + 1);
                if (at + 1 > mining.Beams.License) { problem = "beam.licenseNeeded"; argument = BeamTiers.Numeral(at + 1); }
                else if (freight.Credits < price) { problem = "place.credits"; argument = price; }
            }
            upgradePossible = problem == null;
            string step = shown.Kind == DeviceKind.Node ? Localization.Format("panel.beamLevel", BeamTiers.Numeral(at), BeamTiers.Numeral(at + 1))
                : Localization.Format("panel.upgradeLevel", at + 1, at + 2);
            int count = BuildCardFacts.Upgrade(id, at, Context, steps);
            upgradeText = Localization.Format("garage.upgrade", price) + "  ·  " + step;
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

        /// <summary>The symbol to explain: under the pointer, waiting for the second click, or selected with keys or stick.</summary>
        private int TileToExplain(GameObject selected)
        {
            // A resting pointer says nothing while the gamepad is in use.
            if (InputHints.Scheme != InputScheme.Gamepad)
                for (int i = 0; i < TileCount; i++)
                    if (tiles[i].There && tiles[i].Watch.Over)
                    {
                        quiet = selected;
                        return i;
                    }
            if (Asking) return (int)Tile.Demolish;
            if (selected == quiet) return NoTile;
            quiet = null;
            for (int i = 0; i < TileCount; i++) if (tiles[i].There && tiles[i].Button.gameObject == selected) return i;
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

        /// <summary>The bottom line: an explanation, else for some seconds what just happened, else the keys. The newer one wins.</summary>
        private void FillFooter()
        {
            bool recent = mining.MessageTime >= openedAt && Time.unscaledTime - mining.MessageTime < MessageSeconds;
            bool explains = explained != NoTile && tiles[explained].There && !(recent && mining.MessageTime >= explainedAt);
            message.text = recent && !explains ? mining.BuildMessage : string.Empty;
            footer.text = recent || explains ? string.Empty : KeyLine();
            if (tip.gameObject.activeSelf != explains) tip.gameObject.SetActive(explains);
            if (!explains) return;
            string text = Explanation((Tile)explained);
            if (tipLabel.text == text) return;
            tipLabel.text = text;
            const float width = Column - TipPad * 2;
            float height = Mathf.Max(18, Mathf.Ceil(tipLabel.GetPreferredValues(text, width, 0).y) + 2);
            tipLabel.rectTransform.sizeDelta = new Vector2(width, height);
            tip.sizeDelta = new Vector2(Column, height + 10);
        }

        private string KeyLine()
        {
            string close = MenuKeys.Of(GuideKey.Pause);
            var key = KeyAction;
            if (key == SheetAction.None) return UiText.Keys(Localization.Format("window.close", close));
            if (!Reachable(key)) return Warning(Localization.Text("device.tooFar")) + "   " + UiText.Keys(Localization.Format("window.close", close));
            return UiText.Keys(Localization.Format("window.keys", InputHints.Chip(DeviceText.InteractAction), ActionText(key), close));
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
