using System.Collections.Generic;
using PlanetHarvest.Audio;
using PlanetHarvest.Buildings;
using PlanetHarvest.Construction;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using PlanetHarvest.Progression;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Build plan (FieldMenu.Build; V / d-pad up anywhere on foot, key 7, R3 during a preview, plan §2): a visual
    /// catalogue in a window of the "Gehäuse" look (<see cref="CasingFrame"/>). Seven categories in one switch on top (only the
    /// active category's cards are shown), a glass with a three-column card grid that scrolls, and on the right the glass with
    /// the selected card in detail, below it the keys "Hotbar zuweisen" and the yellow "Platzieren".
    /// <para>Cards: every <see cref="BuildingCatalog"/> entry and every <see cref="ConstructionCatalog"/> part; the
    /// licences of beams and building stages are sold aboard the station (<see cref="Progression.UpgradeLicenses"/>). A card shows the baked model picture (<see cref="GameIcons.Build"/>),
    /// built / limit or the one reason it cannot be built, the name, two key numbers of <see cref="BuildCardFacts"/> with a
    /// comparison bar, price and unlock. The detail view adds purpose, cost, unlock, footprint, every number, the limit
    /// and the upgrade as "now → next · price · [Ausbauen]" (<see cref="BuildCardFacts.Upgrade"/>).</para>
    /// <para>Flow: a click selects, "Platzieren", Enter, a double click (<see cref="DoubleClickSeconds"/>) or pad A
    /// place (<see cref="EarthMining.ChooseEntry"/>; it closes the panel and starts the preview, nothing is charged
    /// here). Tab / LB / RB switch the category, arrows / stick / d-pad move the focus (the selection follows it), the
    /// demolish key (N) starts the demolish mode, the move key (pad X) opens the hotbar overlay, the upgrade key (pad Y)
    /// buys the shown upgrade. The last category and the last card per category are remembered while the game runs.
    /// Locked or unaffordable entries name exactly one reason (<see cref="BuildingRegistry.Problem"/>); browsing costs
    /// nothing. V/R3, RMB, Esc/Start, B, I and Select close the panel (<see cref="EarthMining"/>); while the hotbar
    /// overlay is open, <see cref="Modal"/> is true and Esc/B/RMB only close the overlay.</para>
    /// <para>States that look different: active category and selected card (lighter tile with the cyan light strip; the
    /// card drives the detail view), keyboard/pad focus (cyan ring), stage missing (ochre padlock, dimmed
    /// picture and reason), stage there but something else missing, credits for example (ochre lamp and reason, no padlock).</para>
    /// <para>What a stage has just opened (<see cref="UnlockMemory"/>): the category counts it, its card springs open when it
    /// is first seen and says "new" until the category or the panel is left.</para>
    /// <para>"Anheften" beside the picture of the chosen card (the snap key of the build controls, <see cref="SavingsGoalPin"/>) pins the building as
    /// the savings goal. Its stages are pinned aboard the station, where their licences are sold.</para>
    /// <para>No per-frame allocation: texts are rebuilt only when a shown value changed (signature of credits,
    /// contracts, buildings, devices, pins, language and input device) or the selection changed.</para>
    /// <para>Names follow Docs/QA/Testvertrag.md: veil "Baupanel", balance "Guthaben", button "Abbauen", categories
    /// "BuildCategory:&lt;id&gt;", cards "BuildEntry:&lt;id&gt;" with "Name", "Kosten", "Freischaltung", "Status" and the
    /// picture "Bild"; detail texts "Zweck", "Kosten", "Freischaltung", "Stellfläche", buttons "Platzieren",
    /// "HotbarZuweisen", "BuildingUpgrade:&lt;line&gt;"; hotbar overlay "HotbarZuweisung" with "HotbarSlot:&lt;n&gt;"
    /// (n = 0..9, slot index), "HotbarEntfernen" and the message "Hinweis".</para>
    /// </summary>
    public sealed class BuildPanel : MonoBehaviour
    {
        public const string ObjectName = "Baupanel";
        public const string EntryPrefix = "BuildEntry:", CategoryPrefix = "BuildCategory:", UpgradePrefix = "BuildingUpgrade:",
            SlotPrefix = "HotbarSlot:";
        public const string LinkName = "Verknuepfen";
        public const string WalletName = "Guthaben", DemolishName = "Abbauen", PlaceName = "Platzieren", PinName = "HotbarZuweisen",
            UnpinName = "HotbarEntfernen", OverlayName = "HotbarZuweisung", DetailName = "Details";
        /// <summary>A second click on the same card or upgrade within this time is a double click.</summary>
        public const float DoubleClickSeconds = .3f;
        /// <summary>Category pills: <see cref="BuildingCategory"/> 0..6.</summary>
        public const int Categories = 7;

        // Layout in reference pixels: the window, then places in its body (CasingFrame scales the window to the screen).
        private const float Width = 1180, Height = 688, SwitchH = 44, BodyY = 52, BodyH = 526, GridW = 792, DetailX = 800, DetailW = 348,
            PaneH = 472, KeyY = 480, FooterY = 583, CardW = 246, CardH = 196, GapX = 11, GapY = 12, Inset = 6, ViewportH = BodyH - 8,
            BarW = 66, PriceY = 200, RowY = 236, RowStep = 20;
        private const int Columns = 3, CardFacts = 2, Rows = 6, FactRowStart = 3, BarSegments = 8;
        private const string CancelAction = "Build/Cancel", RemoveAction = "Build/Remove", MoveAction = "Build/Move",
            UpgradeAction = "Build/Upgrade", GoalAction = "Build/Snap";

        private static readonly string[] CategoryIds = { "logistics", "vehicles", "robots", "resources", "base", "construction", "furnishing" };
        private static readonly string[] CategoryKeys =
        {
            "building.category.logistics", "building.category.vehicles", "building.category.robots", "building.category.resources",
            "building.category.base", "building.category.construction", "building.category.furnishing"
        };
        private static readonly string[] SlotKeys = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "0" };
        private static readonly Key[] DigitKeys =
            { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9, Key.Digit0 };
        /// <summary>Tint of the picture of an entry whose stage is missing: there, but not lit.</summary>
        private static readonly Color32 LockedTint = new Color32(118, 128, 146, 255);
        /// <summary>Symbols of the category tabs, in the order of <see cref="CategoryIds"/>.</summary>
        private static readonly Icon[] CategoryIcons = { Icon.ActFlow, Icon.ActMount, Icon.Robot, Icon.ActMine, Icon.Building, Icon.ActBuild, Icon.Seat };

        private sealed class FactView
        {
            public RectTransform Rect;
            public Image Icon;
            public CasingGlide Bar;
            public TextMeshProUGUI Text;
        }

        private sealed class Card
        {
            public string Id;
            public int Index, Category;
            /// <summary>Catalogue entry, or null for a construction part.</summary>
            public BuildingEntry Entry;
            /// <summary>Construction part, or null.</summary>
            public ModuleEntry Module;
            public RectTransform Rect;
            public Button Button;
            public Image Frame, Picture, Lock, Ring, Light, Coin;
            public TextMeshProUGUI Name, Cost, Unlock, Status;
            /// <summary>Key of its unlock (<see cref="UnlockFeed.BuildKey"/>) and the word "new" on the picture.</summary>
            public string Key;
            public CasingBadge New;
            /// <summary>Not looked at yet; and: its opening was played since the panel shows it.</summary>
            public bool Fresh, Opened;
            public readonly FactView[] Facts = new FactView[CardFacts];
            public float LastClick = -10;

            /// <summary>Can be placed and pinned (catalogue entries that are not display-only, construction parts).</summary>
            public bool Placeable => Module != null || (Entry != null && Entry.Selectable);
            public string NameKey => Module != null ? Module.NameKey : Entry.NameKey;
            public string PurposeKey => Module != null ? Module.PurposeKey : Entry.PurposeKey;
        }

        private sealed class SlotView
        {
            public Button Button;
            public Image Lock, Light;
            public RectTransform Key;
            public TextMeshProUGUI Caption;
        }

        private EarthMining mining;
        private CasingWindow window;
        private RectTransform veil, sheet, content, detail, overlay, upgradeGroup;
        private ScrollRect scroll;
        private Card[] cards;
        private Card[] visible;
        private int visibleCount;
        private Card selected;
        /// <summary>Last selected card per category (-1 = none yet); one place per category, however many there are.</summary>
        private readonly int[] remembered = NoneRemembered();

        private static int[] NoneRemembered()
        {
            var none = new int[Categories];
            for (int i = 0; i < none.Length; i++) none[i] = -1;
            return none;
        }
        private int category, lastCategory = -1;
        private CasingSwitch pills;
        private readonly CasingBadge[] counters = new CasingBadge[Categories];
        private readonly List<string> looked = new List<string>();
        private float pillWord;
        /// <summary>A card of the open category waits for its opening.</summary>
        private bool openings;
        private CasingKey demolishKey, linkKey, placeKey, pinKey, upgradeKey, unpinKey, backKey;
        /// <summary>Pins the chosen building as the savings goal; not to be confused with <see cref="pinKey"/> (the hotbar).</summary>
        private SavingsGoalPin goalPin;
        private TextMeshProUGUI wallet, footer;
        private Image detailPicture, detailLock, detailLamp;
        private TextMeshProUGUI detailName, detailCount, detailPurpose, detailHint;
        private Image priceCoin, upgradeCoin;
        private TextMeshProUGUI priceCaption;
        private CasingReadout price;
        private readonly CasingGlide[] rowBars = new CasingGlide[Rows];
        private CasingGlide upgradeSteps;
        private readonly TextMeshProUGUI[] rowKeys = new TextMeshProUGUI[Rows], rowValues = new TextMeshProUGUI[Rows];
        private TextMeshProUGUI upgradeTitle, upgradePrice, upgradeFactsText, upgradeStatus;
        private string[] upgradeNames;
        private float[] upgradeClicks;
        private string upgradeLine;
        private int upgradeIndex = -1;
        private readonly SlotView[] slots = new SlotView[Hotbar.MaxSlots];
        private TextMeshProUGUI overlayTitle, overlayHint, overlayKeys;
        private string overlayMessage;
        private bool overlayMessageGood, overlayOpen;
        private int overlayOpenedFrame = -1, overlayClosedFrame = -1;
        private readonly CardFact[] facts = new CardFact[BuildCardFacts.MaxFacts];
        private readonly UpgradeFact[] upgradeFacts = new UpgradeFact[BuildCardFacts.MaxUpgradeFacts];
        private CardContext context;
        private IconLibrary pictureSource;
        private bool picturesSet;
        private GameObject lastFocused;
        private int shownSignature, openedFrame = -1, placedFrame = -1, upgradedFrame = -1, demolishFrame = -1, pinnedFrame = -1;
        private bool open, dirty = true;

        /// <summary>True while the panel is on screen.</summary>
        public bool Open => open;

        /// <summary>
        /// True while the hotbar overlay is open (and in the frame it closed): Esc, B and RMB belong to the overlay then,
        /// EarthMining must not close the whole panel.
        /// </summary>
        public bool Modal => overlayOpen || overlayClosedFrame == Time.frameCount;

        /// <summary>True while the hotbar overlay ("Hotbar zuweisen") is shown.</summary>
        public bool HotbarOverlayOpen => overlayOpen;

        /// <summary>Id of the selected card (catalogue id or construction part id), or null.</summary>
        public string SelectedId => selected != null ? selected.Id : null;

        /// <summary>Active category (<see cref="BuildingCategory"/> value).</summary>
        public int ActiveCategory => category;

        /// <summary>Id of a category pill ("logistics" … "construction"; <c>BuildCategory:&lt;id&gt;</c>).</summary>
        public static string CategoryId(int category) => category >= 0 && category < Categories ? CategoryIds[category] : null;

        /// <summary>Category a card id belongs to (catalogue entries, construction parts), or -1.</summary>
        public static int CategoryOf(string id)
        {
            if (string.IsNullOrEmpty(id)) return -1;
            if (BuildingCatalog.TryGet(id, out var entry)) return (int)entry.Category;
            return ConstructionCatalog.TryGet(id, out _) ? (int)BuildingCategory.Construction : -1;
        }

        /// <summary>Upgrade line a card shows: the beam line for hopper and mast, the entry's own line, or null.</summary>
        public static string UpgradeLineOf(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (id == "hopper" || id == "waterbeam" || id == "mast") return BuildCardFacts.BeamLine;
            var lines = BuildingCatalog.UpgradeLines;
            for (int i = 0; i < lines.Count; i++)
                if (lines[i] == id) return id;
            return null;
        }

        // ------------------------------------------------------------------ construction

        public void Initialize(EarthMining owner, RectTransform screen)
        {
            mining = owner;
            window = CasingFrame.Window(screen, ObjectName, new Vector2(Width, Height), WindowPlace.Centre, Close);
            veil = window.Root;
            sheet = window.Main;
            NoFocus(window.Close.Button);
            BuildHeader();
            BuildGrid();
            BuildDetail();
            BuildOverlay();
            footer = CasingKit.Text(sheet, "Fußzeile", 0, FooterY, DetailX + DetailW, 22, 14, CasingKit.Cream, TextRole.Hint, true,
                TextAlignmentOptions.Midline);
            category = 0;
            ShowCategory(0, false);
        }

        /// <summary>The cross: the same way out as V, B and Esc.</summary>
        private void Close()
        {
            if (mining && mining.Menu == FieldMenu.Build) mining.CloseBuildPanel(true);
        }

        /// <summary>Keyboard and pad focus stays on the cards; this control is reached with the pointer or its own key.</summary>
        private static void NoFocus(Selectable control) => control.navigation = new Navigation { mode = Navigation.Mode.None };

        private void BuildHeader()
        {
            // From the right: cross, demolish, link, balance. The title keeps what is left.
            const float y = 11, h = 36, demolishX = 60, demolishW = 146, linkX = demolishX + demolishW + 8, linkW = 146,
                purseX = linkX + linkW + 12, purseW = 190;
            demolishKey = CasingControls.Key(window.Head, DemolishName, 0, 0, demolishW, h, Demolish, KeyLook.Plain, ButtonVoice.None, 15);
            CasingFrame.Corner(demolishKey.Rect, demolishX, y);
            demolishKey.SetSymbol(IconKit.Get(Icon.StateCross, CasingKit.Cream));
            NoFocus(demolishKey.Button);
            linkKey = CasingControls.Key(window.Head, LinkName, 0, 0, linkW, h, Link, KeyLook.Plain, ButtonVoice.Click, 15);
            CasingFrame.Corner(linkKey.Rect, linkX, y);
            linkKey.SetSymbol(IconKit.Get(Icon.ActLink, CasingKit.Cream));
            NoFocus(linkKey.Button);
            var purse = CasingKit.Sunk(window.Head, "Kontostand", 0, 0, purseW, h).rectTransform;
            CasingFrame.Corner(purse, purseX, y);
            CasingKit.Picture(purse, "Credits", IconKit.Get(Icon.Credits), 12, 7, 22, 22, Color.white);
            wallet = CasingKit.Text(purse, WalletName, 42, 1, purseW - 54, h - 2, 19, CasingKit.Readout, TextRole.Value, true);
            CasingFrame.Span(window.Title.rectTransform, CasingKit.Pad + 6, y, purseX + purseW + 12, 36);

            const float part = (DetailX + DetailW) / Categories;
            pills = CasingControls.Switch(sheet, "Kategorien", 0, 0, DetailX + DetailW, SwitchH, Categories, i => ShowCategory(i, true));
            for (int i = 0; i < Categories; i++)
            {
                pills.Buttons[i].name = CategoryPrefix + CategoryIds[i];
                NoFocus(pills.Buttons[i]);
                // Symbol at the left end of the position; the word keeps the rest.
                CasingKit.Picture((RectTransform)pills.Buttons[i].transform, "Symbol", IconKit.Get(CategoryIcons[i], CasingKit.Cream), 12, 8, 20, 20,
                    Color.white);
                var word = pills.Labels[i];
                word.rectTransform.anchoredPosition = new Vector2(40, 0);
                word.rectTransform.sizeDelta = new Vector2(pillWord = part - 52, word.rectTransform.sizeDelta.y);
                word.alignment = TextAlignmentOptions.MidlineLeft;
                counters[i] = CasingReveal.Counter((RectTransform)pills.Buttons[i].transform, "Neu", part - 28, (SwitchH - 8 - CasingReveal.CounterSize) / 2);
            }
        }

        private void BuildGrid()
        {
            // The list is the glass itself: the cards are the tiles on it.
            scroll = CasingControls.Scroll(sheet, "Karten", 0, BodyY, GridW, BodyH);
            CasingKit.Slice(scroll.GetComponent<Image>(), CasingArt.Glass);
            NoFocus(scroll.verticalScrollbar);
            content = scroll.content;

            var entries = BuildingCatalog.Entries;
            var modules = ConstructionCatalog.Entries;
            int offered = 0;
            for (int i = 0; i < entries.Count; i++) if (entries[i].Offered) offered++;
            cards = new Card[offered + modules.Count];
            int n = 0;
            for (int i = 0; i < entries.Count; i++)
            {
                if (!entries[i].Offered) continue;
                cards[n] = MakeCard(n, entries[i].Id, (int)entries[i].Category, entries[i], null);
                n++;
            }
            for (int i = 0; i < modules.Count; i++, n++)
                cards[n] = MakeCard(n, modules[i].Id, (int)BuildingCategory.Construction, null, modules[i]);
            visible = new Card[cards.Length];
        }

        /// <summary>Price on a card: left end behind the coin and right end (without a coin the text starts at 12).</summary>
        private const float CostX = 32, CostRight = 126, CostY = 167;

        private Card MakeCard(int index, string id, int cardCategory, BuildingEntry entry, ModuleEntry module)
        {
            var c = new Card
            {
                Id = id, Index = index, Category = Mathf.Clamp(cardCategory, 0, Categories - 1), Entry = entry, Module = module,
                Key = UnlockFeed.BuildKey(id)
            };
            c.Button = CatalogTile.Make(content, EntryPrefix + id, 0, 0, CardW, CardH, () => OnCardClick(c), ButtonVoice.None, out c.Light);
            c.Frame = (Image)c.Button.targetGraphic;
            c.Rect = c.Frame.rectTransform;
            c.Frame.gameObject.AddComponent<ButtonJuice>();
            c.Ring = CasingControls.Focus(c.Frame, null).Frame;

            var ground = CasingKit.Sunk(c.Rect, "Bildfeld", 10, 10, 96, 84).rectTransform;
            c.Picture = CasingKit.Picture(ground, "Bild", null, 4, 4, 88, 76, Color.white);
            c.Picture.preserveAspect = true;
            c.Lock = CasingKit.Picture(ground, "Schloss", IconKit.Get(Icon.Lock, CasingKit.LampWarn), 67, 5, 24, 24, Color.white);
            c.Lock.enabled = false;
            c.New = CasingReveal.Badge(ground, "Neu", 5, 84 - CasingReveal.BadgeHeight - 5);
            c.Status = CasingKit.Text(c.Rect, "Status", 112, 9, CardW - 124, 48, 12, CasingKit.LampOk, TextRole.Body, false,
                TextAlignmentOptions.TopRight);
            c.Name = CasingKit.Text(c.Rect, "Name", 12, 98, CardW - 24, 22, 16, CasingKit.Cream, TextRole.Heading, true);
            for (int k = 0; k < CardFacts; k++) c.Facts[k] = MakeFact(c.Rect, 12, 122 + k * 22, CardW - 24);
            c.Coin = CasingKit.Picture(c.Rect, "Credits", IconKit.Get(Icon.Credits), 12, CostY + 2, 16, 16, Color.white);
            c.Cost = CasingKit.Text(c.Rect, "Kosten", CostX, CostY, CostRight - CostX, 20, 14, CasingKit.Readout, TextRole.Value, true);
            c.Unlock = CasingKit.Text(c.Rect, "Freischaltung", 128, CostY, CardW - 140, 20, 13, CasingKit.LampOk, TextRole.Value, false,
                TextAlignmentOptions.MidlineRight);
            return c;
        }

        private static FactView MakeFact(RectTransform parent, float x, float y, float w)
        {
            var view = new FactView();
            view.Rect = (RectTransform)new GameObject("Wert", typeof(RectTransform)).transform;
            view.Rect.SetParent(parent, false);
            view.Rect.anchorMin = view.Rect.anchorMax = view.Rect.pivot = Vector2.up;
            view.Rect.anchoredPosition = new Vector2(x, -y);
            view.Rect.sizeDelta = new Vector2(w, 20);
            view.Icon = CasingKit.Picture(view.Rect, "Symbol", null, 0, 1, 18, 18, Color.white);
            view.Icon.preserveAspect = true;
            view.Text = CasingKit.Text(view.Rect, "Zahl", 22, 0, w - 22 - BarW - 8, 20, 14, CasingKit.Cream, TextRole.Value, true);
            view.Bar = CasingGauges.Bar(view.Rect, "Vergleich", w - BarW, 6, BarW, 8, BarSegments, CasingKit.Readout);
            return view;
        }

        /// <summary>Key "Anheften" in the picture field of the detail view; the picture makes room for it.</summary>
        private const float GoalW = 154, GoalH = 32, PictureX = 8, PictureW = DetailW - Edge * 2 - PictureX * 2;
        private const float Edge = 14, RowValueX = 154, RowValueW = DetailW - Edge - RowValueX, RowBarX = 262;

        private void BuildDetail()
        {
            const float inner = DetailW - Edge * 2;
            // One group for the glass and the keys below it: the hotbar overlay takes its place as a whole.
            detail = Group(sheet, DetailName, DetailX, BodyY, DetailW, BodyH);
            var pane = CasingKit.Pane(detail, "Detailglas", 0, 0, DetailW, PaneH, false).rectTransform;
            var ground = CasingKit.Sunk(pane, "Bildfeld", Edge, 10, inner, 100).rectTransform;
            detailPicture = CasingKit.Picture(ground, "Bild", null, PictureX, 4, PictureW, 92, Color.white);
            detailPicture.preserveAspect = true;
            detailLock = CasingKit.Picture(ground, "Schloss", IconKit.Get(Icon.Lock, CasingKit.LampWarn), inner - 40, 8, 30, 30, Color.white);
            detailLock.enabled = false;
            goalPin = SavingsGoalPin.Button(ground, mining, inner - GoalW - 8, 100 - GoalH - 8, GoalW, GoalH, 13);
            NoFocus(goalPin.Key.Button);
            detailName = CasingKit.Text(pane, "Name", Edge, 114, 212, 24, 18, CasingKit.Cream, TextRole.Heading, true);
            detailCount = CasingKit.Text(pane, "Anzahl", Edge + 216, 114, inner - 216, 24, 14, CasingKit.LampOk, TextRole.Value, true,
                TextAlignmentOptions.MidlineRight);
            detailPurpose = CasingKit.Text(pane, "Zweck", Edge, 138, inner, 34, 13, CasingKit.Dim, TextRole.Body, false, TextAlignmentOptions.TopLeft);
            // Can it be placed now? The lamp and the one reason.
            detailLamp = CasingKit.Lamp(pane, "Zustand", Edge + 2, 178, 14);
            detailHint = CasingKit.Text(pane, "Hinweis", Edge + 26, 174, inner - 26, 22, 13, CasingKit.Dim, TextRole.Value, true);

            var tile = CasingKit.Tile(pane, "Preiskachel", Edge, PriceY, inner, 32).rectTransform;
            priceCaption = CasingKit.Text(tile, "Bezeichnung", 12, 0, 88, 32, 13, CasingKit.Dim, TextRole.Caption);
            priceCoin = CasingKit.Picture(tile, "Credits", IconKit.Get(Icon.Credits), 104, 8, 16, 16, Color.white);
            price = CasingGauges.Readout(tile, "Preis", 124, 4, inner - 136, 19, TextAlignmentOptions.MidlineRight, false);
            price.Value.name = "Kosten";
            string[] names = { "Freischaltung", "Stellfläche", "Limit", "Wert", "Wert", "Wert" };
            for (int i = 0; i < Rows; i++)
            {
                float y = RowY + i * RowStep;
                rowKeys[i] = CasingKit.Text(pane, "Bezeichnung", Edge, y, 136, 20, 13, CasingKit.Dim, TextRole.Caption);
                rowValues[i] = CasingKit.Text(pane, names[i], RowValueX, y, RowValueW, 20, 13, CasingKit.Cream, TextRole.Value, true);
                if (i >= FactRowStart)
                    rowBars[i] = CasingGauges.Bar(pane, "Vergleich", RowBarX, y + 7, DetailW - Edge - RowBarX, 7, BarSegments, CasingKit.Readout);
            }

            upgradeGroup = Group(pane, "Ausbau", 0, 360, DetailW, 104);
            CasingKit.Hair(upgradeGroup, Edge, 0, inner, 1.5f);
            upgradeTitle = CasingKit.Text(upgradeGroup, "Ausbaustufe", Edge, 4, 204, 20, 14, CasingKit.Cream, TextRole.Value, true);
            upgradeCoin = CasingKit.Picture(upgradeGroup, "Credits", IconKit.Get(Icon.Credits), 222, 6, 16, 16, Color.white);
            upgradePrice = CasingKit.Text(upgradeGroup, "Ausbaupreis", 242, 4, DetailW - Edge - 242, 20, 14, CasingKit.Readout, TextRole.Value, true,
                TextAlignmentOptions.MidlineRight);
            // One segment per level: reached ones are lit.
            upgradeSteps = CasingGauges.Bar(upgradeGroup, "Stufen", Edge, 26, inner, 6, 3, CasingKit.Primary);
            upgradeFactsText = CasingKit.Text(upgradeGroup, "Ausbauwerte", Edge, 35, inner, 34, 12, CasingKit.LampOk, TextRole.Body, false,
                TextAlignmentOptions.TopLeft);
            // Two lines: the longest lock reason ("Freischaltung nach 4 erfüllten Aufträgen") does not fit in one.
            upgradeStatus = CasingKit.Text(upgradeGroup, "Ausbaustatus", Edge, 70, 186, 34, 12, CasingKit.Dim, TextRole.Body);
            upgradeKey = CasingControls.Key(upgradeGroup, UpgradePrefix, 214, 70, DetailW - Edge - 214, 33, UpgradeSelected, KeyLook.Plain,
                ButtonVoice.Click, 14);
            NoFocus(upgradeKey.Button);
            var lines = BuildingCatalog.UpgradeLines;
            upgradeNames = new string[lines.Count];
            upgradeClicks = new float[lines.Count];
            for (int i = 0; i < lines.Count; i++)
            {
                upgradeNames[i] = UpgradePrefix + lines[i];
                upgradeClicks[i] = -10;
            }

            const float pinW = 158;
            pinKey = CasingControls.Key(detail, PinName, 0, KeyY, pinW, CasingKit.KeyHeight, () => OpenHotbarOverlay(), KeyLook.Plain, ButtonVoice.Click, 14);
            NoFocus(pinKey.Button);
            placeKey = CasingControls.Key(detail, PlaceName, pinW + 8, KeyY, DetailW - pinW - 8, CasingKit.KeyHeight, PlaceSelected, KeyLook.Primary);
            NoFocus(placeKey.Button);
        }

        /// <summary>Empty part that holds others, placed like everything from the top left.</summary>
        private static RectTransform Group(RectTransform parent, string name, float x, float y, float w, float h)
        {
            var group = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            group.SetParent(parent, false);
            group.anchorMin = group.anchorMax = group.pivot = Vector2.up;
            group.anchoredPosition = new Vector2(x, -y);
            group.sizeDelta = new Vector2(w, h);
            return group;
        }

        private void BuildOverlay()
        {
            const float inner = DetailW - Edge * 2, slotW = (inner - 8) / 2, slotH = 56, slotStep = 62;
            overlay = CasingKit.Pane(sheet, OverlayName, DetailX, BodyY, DetailW, BodyH, false).rectTransform;
            overlayTitle = CasingKit.Text(overlay, "Titel", Edge, 12, inner, 26, 17, CasingKit.Cream, TextRole.Heading, true);
            for (int i = 0; i < Hotbar.MaxSlots; i++)
            {
                int index = i;
                var view = new SlotView();
                view.Button = CatalogTile.Make(overlay, SlotPrefix + i, Edge + i % 2 * (slotW + 8), 46 + i / 2 * slotStep, slotW, slotH, () => Assign(index),
                    ButtonVoice.None, out view.Light);
                var box = (RectTransform)view.Button.transform;
                CasingControls.Focus((Image)view.Button.targetGraphic, null);
                view.Key = UiGauges.KeyCap(box, "Taste", 10, 6);
                view.Caption = CasingKit.Text(box, "Inhalt", 10, 28, slotW - 20, 22, 13, CasingKit.Cream, TextRole.Value);
                view.Lock = CasingKit.Picture(box, "Schloss", IconKit.Get(Icon.Lock, CasingKit.Dim), slotW - 30, 6, 20, 20, Color.white);
                slots[i] = view;
            }
            for (int i = 0; i < Hotbar.MaxSlots; i++)
            {
                var nav = new Navigation { mode = Navigation.Mode.Explicit };
                if (i % 2 == 1) nav.selectOnLeft = slots[i - 1].Button;
                if (i % 2 == 0 && i + 1 < Hotbar.MaxSlots) nav.selectOnRight = slots[i + 1].Button;
                if (i >= 2) nav.selectOnUp = slots[i - 2].Button;
                if (i + 2 < Hotbar.MaxSlots) nav.selectOnDown = slots[i + 2].Button;
                slots[i].Button.navigation = nav;
            }
            unpinKey = CasingControls.Key(overlay, UnpinName, Edge, 364, slotW, 40, Unpin, KeyLook.Plain, ButtonVoice.Click, 15);
            NoFocus(unpinKey.Button);
            backKey = CasingControls.Key(overlay, "HotbarZurück", Edge + slotW + 8, 364, slotW, 40, CloseHotbarOverlay, KeyLook.Plain, ButtonVoice.Back, 15);
            backKey.SetGlyph(CasingGlyph.Back);
            NoFocus(backKey.Button);
            overlayHint = CasingKit.Text(overlay, "Hinweis", Edge, 414, inner, 50, 13, CasingKit.LampOk, TextRole.Body, false, TextAlignmentOptions.TopLeft);
            overlayKeys = CasingKit.Text(overlay, "Tasten", Edge, 474, inner, 40, 14, CasingKit.Cream, TextRole.Hint, true);
            overlay.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ categories and selection

        /// <summary>Shows one category (click on its pill, Tab, LB/RB, tests) and selects its remembered card.</summary>
        public void ShowCategory(int index) => ShowCategory(index, true);

        private void ShowCategory(int index, bool focus)
        {
            if (cards == null) return;
            if (overlayOpen) CloseHotbarOverlay();
            if (Wrap(index) != category) LeaveCategory();
            category = Wrap(index);
            if (open) lastCategory = category;
            pills.Set(category);
            visibleCount = 0;
            for (int i = 0; i < cards.Length; i++)
            {
                bool on = cards[i].Category == category;
                cards[i].Rect.gameObject.SetActive(on);
                if (on) visible[visibleCount++] = cards[i];
            }
            for (int k = 0; k < visibleCount; k++)
            {
                var c = visible[k];
                c.Rect.anchoredPosition = new Vector2(Inset + k % Columns * (CardW + GapX), -(Inset + k / Columns * (CardH + GapY)));
                var nav = new Navigation { mode = Navigation.Mode.Explicit };
                if (k % Columns > 0) nav.selectOnLeft = visible[k - 1].Button;
                if (k % Columns < Columns - 1 && k + 1 < visibleCount) nav.selectOnRight = visible[k + 1].Button;
                if (k >= Columns) nav.selectOnUp = visible[k - Columns].Button;
                if (k + Columns < visibleCount) nav.selectOnDown = visible[k + Columns].Button;
                else if (k / Columns < (visibleCount - 1) / Columns) nav.selectOnDown = visible[visibleCount - 1].Button;
                c.Button.navigation = nav;
            }
            int rows = (visibleCount + Columns - 1) / Columns;
            CasingControls.SetScrollHeight(scroll, Mathf.Max(ViewportH, 2 * Inset + rows * (CardH + GapY) - GapY), true);
            var target = remembered[category] >= 0 && cards[remembered[category]].Category == category
                ? cards[remembered[category]] : FirstAvailableIn(category);
            if (target != null) Select(target, focus);
            dirty = true;
        }

        private static int Wrap(int value) => (value % Categories + Categories) % Categories;

        private void Select(Card c, bool focus)
        {
            if (c == null) return;
            if (selected != null && selected != c) Look(selected, false);
            selected = c;
            Look(c, true);
            remembered[c.Category] = c.Index;
            upgradeLine = UpgradeLineOf(c.Id);
            upgradeIndex = IndexOfLine(upgradeLine);
            upgradeKey.Object.name = upgradeIndex >= 0 ? upgradeNames[upgradeIndex] : UpgradePrefix;
            detailPicture.sprite = c.Picture.sprite;
            Reveal(c);
            if (focus) Focus(c.Button.gameObject);
            dirty = true;
        }

        private static int IndexOfLine(string line)
        {
            if (line == null) return -1;
            var lines = BuildingCatalog.UpgradeLines;
            for (int i = 0; i < lines.Count; i++)
                if (lines[i] == line) return i;
            return -1;
        }

        private static void Look(Card c, bool chosen) => CatalogTile.Choose(c.Button, c.Light, chosen);

        /// <summary>Scrolls the grid so the card is fully visible (keyboard and pad focus never leave the view).</summary>
        private void Reveal(Card c)
        {
            if (c.Category != category) return;
            float top = -c.Rect.anchoredPosition.y - Inset;
            float bottom = top + CardH + 2 * Inset;
            float view = ViewportH;
            float position = content.anchoredPosition.y;
            if (top < position) position = top;
            else if (bottom > position + view) position = bottom - view;
            position = Mathf.Clamp(position, 0, Mathf.Max(0, content.sizeDelta.y - view));
            if (Mathf.Abs(position - content.anchoredPosition.y) < .01f) return;
            scroll.StopMovement();
            content.anchoredPosition = new Vector2(0, position);
        }

        private static void Focus(GameObject target)
        {
            var events = EventSystem.current;
            if (events && target) events.SetSelectedGameObject(target);
        }

        /// <summary>First card of a category that can be placed right now (pad A builds it), else its first card.</summary>
        private Card FirstAvailableIn(int index)
        {
            Card first = null;
            for (int i = 0; i < cards.Length; i++)
            {
                var c = cards[i];
                if (c.Category != index) continue;
                if (first == null) first = c;
                // Before the first opening the game systems may not be ready: the first card is enough then.
                if (open && c.Placeable && Problem(c, out _, out _) == null) return c;
            }
            return first;
        }

        /// <summary>Category of the first card that can be placed now, else logistics.</summary>
        private int InitialCategory()
        {
            for (int i = 0; i < cards.Length; i++)
                if (cards[i].Entry != null && cards[i].Placeable && Problem(cards[i], out _, out _) == null) return cards[i].Category;
            return 0;
        }

        private Card CardOf(GameObject target)
        {
            if (!target) return null;
            for (int i = 0; i < cards.Length; i++)
                if (cards[i].Button.gameObject == target) return cards[i];
            return null;
        }

        // ------------------------------------------------------------------ actions

        private void OnCardClick(Card c)
        {
            if (!mining || mining.Menu != FieldMenu.Build) return;
            if (overlayOpen) CloseHotbarOverlay();
            float now = Time.unscaledTime;
            bool again = c == selected && now - c.LastClick <= DoubleClickSeconds;
            c.LastClick = now;
            if (c != selected)
            {
                UiSound.Press(ButtonVoice.Pick);
                Select(c, true);
            }
            if (again) Place(c);
        }

        private void PlaceSelected() => Place(selected);

        /// <summary>Starts the preview of a card (one call per frame; the rules and the reason live in EarthMining).</summary>
        private void Place(Card c)
        {
            if (c == null || !mining || mining.Menu != FieldMenu.Build || Time.frameCount == placedFrame) return;
            placedFrame = Time.frameCount;
            // Display entries name their reason in ChooseEntry.
            if (!mining.ChooseEntry(c.Id)) dirty = true;
        }

        private void UpgradeSelected()
        {
            if (upgradeIndex < 0 || !mining || mining.Menu != FieldMenu.Build || !mining.Buildings) return;
            if (Time.unscaledTime - upgradeClicks[upgradeIndex] < DoubleClickSeconds || Time.frameCount == upgradedFrame) return;
            upgradeClicks[upgradeIndex] = Time.unscaledTime;
            upgradedFrame = Time.frameCount;
            mining.Buildings.TryUpgradeLine(upgradeLine);
            dirty = true;
        }

        private void Link()
        {
            if (!mining || mining.Menu != FieldMenu.Build || Time.frameCount == demolishFrame) return;
            demolishFrame = Time.frameCount;
            if (!mining.StartLinking()) dirty = true;
        }

        private void Demolish()
        {
            if (!mining || mining.Menu != FieldMenu.Build || Time.frameCount == demolishFrame) return;
            demolishFrame = Time.frameCount;
            if (!mining.StartDemolish()) dirty = true;
        }

        /// <summary>Opens "Hotbar zuweisen" for the selected card (placeable entries only). Returns true when it shows.</summary>
        public bool OpenHotbarOverlay()
        {
            if (!open || selected == null || !selected.Placeable || !mining || !mining.Equipment) return false;
            if (overlayOpen) return true;
            overlayOpen = true;
            overlayOpenedFrame = Time.frameCount;
            overlayMessage = null;
            detail.gameObject.SetActive(false);
            overlay.gameObject.SetActive(true);
            Focus(slots[OverlayFocusSlot()].Button.gameObject);
            dirty = true;
            return true;
        }

        /// <summary>Back from the hotbar overlay to the detail view.</summary>
        public void CloseHotbarOverlay()
        {
            if (!overlayOpen) return;
            overlayOpen = false;
            overlayClosedFrame = Time.frameCount;
            overlay.gameObject.SetActive(false);
            detail.gameObject.SetActive(true);
            if (selected != null && open) Focus(selected.Button.gameObject);
            dirty = true;
        }

        /// <summary>Slot that gets the focus: where the entry is pinned, else the first slot that takes a pin.</summary>
        private int OverlayFocusSlot()
        {
            var pins = mining.Pins;
            int mine = pins != null && selected != null ? pins.SlotOf(selected.Id) : -1;
            if (mine >= 0) return mine;
            int tools = mining.Equipment ? Hotbar.ToolTiles(mining.Equipment.Tools) : 0;
            for (int i = 0; i < Hotbar.MaxSlots; i++)
                if (i != Hotbar.BuildPlanSlot && i >= tools) return i;
            return Hotbar.MaxSlots - 1;
        }

        private void Assign(int slot)
        {
            if (!overlayOpen || selected == null || !mining || Time.frameCount == pinnedFrame) return;
            pinnedFrame = Time.frameCount;
            if (mining.PinBuild(slot, selected.Id, out string reason))
            {
                UiSound.Press(ButtonVoice.Click);
                overlayMessage = Localization.Format("panel.pinned", SlotKeys[slot]);
                overlayMessageGood = true;
            }
            else
            {
                UiSound.Denied();
                overlayMessage = Localization.Text(reason ?? "hotbar.slotInvalid");
                overlayMessageGood = false;
            }
            dirty = true;
        }

        private void Unpin()
        {
            if (!overlayOpen || selected == null || !mining) return;
            var pins = mining.Pins;
            int slot = pins != null ? pins.SlotOf(selected.Id) : -1;
            if (slot >= 0 && mining.UnpinBuild(slot))
            {
                overlayMessage = Localization.Text("panel.unpinned");
                overlayMessageGood = true;
            }
            dirty = true;
        }

        // ------------------------------------------------------------------ frame

        private void Update()
        {
            if (!mining) return;
            bool wanted = mining.Menu == FieldMenu.Build;
            if (wanted != open)
            {
                open = wanted;
                veil.gameObject.SetActive(open);
                if (open) Opened();
                else Closed();
            }
            if (!open) return;
            HandleInput();
            if (mining.Menu != FieldMenu.Build) return;
            int signature = Signature();
            if (dirty || signature != shownSignature) Refresh();
            if (openings) PlayOpenings();
            TrackFocus();
        }

        /// <summary>Marks the new cards, the counts on the categories, and whether an opening of this category is still due.</summary>
        private void ShowNews()
        {
            var memory = UnlockMemory.Current;
            openings = false;
            for (int k = 0; k < Categories; k++)
            {
                int news = 0;
                for (int i = 0; i < cards.Length; i++)
                {
                    var c = cards[i];
                    if (c.Category != k) continue;
                    c.Fresh = memory.IsNew(c.Key);
                    if (!c.Fresh) c.Opened = false;
                    c.New.Show(c.Fresh);
                    if (!c.Fresh) continue;
                    news++;
                    openings |= k == category && !c.Opened;
                }
                counters[k].Count(news);
                var word = pills.Labels[k].rectTransform;
                word.sizeDelta = new Vector2(pillWord - (news > 0 ? CasingReveal.CounterSize : 0), word.sizeDelta.y);
            }
        }

        /// <summary>Springs the new cards open as they come into view, one after the other; those further down wait for the scroll.</summary>
        private void PlayOpenings()
        {
            int played = 0;
            openings = false;
            float from = content.anchoredPosition.y;
            for (int i = 0; i < visibleCount; i++)
            {
                var c = visible[i];
                if (!c.Fresh || c.Opened) continue;
                float middle = CardH / 2 - c.Rect.anchoredPosition.y - from;
                if (middle < 0 || middle > ViewportH)
                {
                    openings = true;
                    continue;
                }
                c.Opened = true;
                CasingReveal.Play(c.Rect, c.Lock, .15f + played * .12f, played == 0);
                played++;
            }
        }

        /// <summary>The category or the panel is left: the cards that were seen are no longer new.</summary>
        private void LeaveCategory()
        {
            looked.Clear();
            for (int i = 0; i < cards.Length; i++)
                if (cards[i].Opened)
                {
                    looked.Add(cards[i].Key);
                    cards[i].Opened = false;
                }
            if (looked.Count > 0) UnlockMemory.Current.MarkSeen(looked);
        }

        private void Opened()
        {
            openedFrame = Time.frameCount;
            veil.SetAsLastSibling();
            overlayOpen = false;
            overlay.gameObject.SetActive(false);
            detail.gameObject.SetActive(true);
            overlayMessage = null;
            lastFocused = null;
            ShowCategory(lastCategory >= 0 ? lastCategory : InitialCategory(), true);
            lastCategory = category;
            Refresh();
        }

        private void Closed()
        {
            if (overlayOpen)
            {
                overlayOpen = false;
                overlayClosedFrame = Time.frameCount;
            }
            lastFocused = null;
            LeaveCategory();
            for (int i = 0; i < cards.Length; i++) cards[i].Ring.enabled = false;
        }

        /// <summary>
        /// Tab / LB / RB switch the category; Enter and pad A place the focused card; the demolish, move and upgrade
        /// keys of the build controls (N, M / pad X, T / pad Y) demolish, open the hotbar overlay and upgrade, the snap key
        /// (G / L3), which has nothing to snap here, pins the savings goal. Inside the
        /// overlay: digits 1–0 assign, Esc / B / RMB / the move key go back.
        /// </summary>
        private void HandleInput()
        {
            var keys = Keyboard.current;
            var pad = Gamepad.current;
            var input = mining.Planner ? mining.Planner.Input : null;
            // The panel's own open frame never acts (the key that opened it is still down).
            bool fresh = Time.frameCount != openedFrame;
            if (overlayOpen)
            {
                if (!fresh || Time.frameCount == overlayOpenedFrame) return;
                bool back = keys?.escapeKey.wasPressedThisFrame == true || pad?.buttonEast.wasPressedThisFrame == true ||
                    Mouse.current?.rightButton.wasPressedThisFrame == true || (input != null && input.Move);
                if (back)
                {
                    UiSound.Press(ButtonVoice.Back);
                    CloseHotbarOverlay();
                    return;
                }
                if (keys != null)
                    for (int i = 0; i < DigitKeys.Length; i++)
                        if (keys[DigitKeys[i]].wasPressedThisFrame)
                        {
                            Assign(i);
                            break;
                        }
                return;
            }
            int step = 0;
            if (keys?.tabKey.wasPressedThisFrame == true) step = keys.shiftKey.isPressed ? -1 : 1;
            if (pad?.rightShoulder.wasPressedThisFrame == true) step = 1;
            if (pad?.leftShoulder.wasPressedThisFrame == true) step = -1;
            if (step != 0)
            {
                UiSound.Press(ButtonVoice.Tab);
                ShowCategory(category + step, true);
            }
            if (!fresh) return;
            bool submit = keys?.enterKey.wasPressedThisFrame == true || keys?.numpadEnterKey.wasPressedThisFrame == true ||
                pad?.buttonSouth.wasPressedThisFrame == true;
            if (submit)
            {
                var events = EventSystem.current;
                var focused = events ? events.currentSelectedGameObject : null;
                // Enter on a button of the detail view is that button's own submit; on a card (or nothing) it places.
                var c = focused ? CardOf(focused) : selected;
                if (c != null) Place(c);
            }
            if (input == null || mining.Menu != FieldMenu.Build) return;
            if (input.Remove) Demolish();
            else if (input.Move) OpenHotbarOverlay();
            else if (input.Upgrade) UpgradeSelected();
            else if (input.Snap) goalPin.Press();
        }

        /// <summary>Keeps a focus target, draws the focus ring and lets the selection follow keyboard and pad focus.</summary>
        private void TrackFocus()
        {
            var events = EventSystem.current;
            if (!events) return;
            var focused = events.currentSelectedGameObject;
            if (!focused || !focused.activeInHierarchy)
            {
                var target = overlayOpen ? slots[OverlayFocusSlot()].Button.gameObject : selected != null ? selected.Button.gameObject : null;
                if (target)
                {
                    events.SetSelectedGameObject(target);
                    focused = target;
                }
            }
            if (focused == lastFocused) return;
            lastFocused = focused;
            Card hit = null;
            for (int i = 0; i < cards.Length; i++)
            {
                bool on = cards[i].Button.gameObject == focused;
                cards[i].Ring.enabled = on;
                if (on) hit = cards[i];
            }
            if (hit == null) return;
            if (hit != selected && !overlayOpen)
            {
                UiSound.Press(ButtonVoice.Pick);
                Select(hit, false);
            }
            else Reveal(hit);
        }

        /// <summary>Changes whenever a shown value could change. No allocation.</summary>
        private int Signature()
        {
            unchecked
            {
                var freight = mining.Elevator.Freight;
                int hash = (int)freight.Credits;
                hash = hash * 31 + (int)(freight.Credits >> 32);
                hash = hash * 31 + freight.CompletedContracts;
                if (mining.Buildings) hash = hash * 31 + mining.Buildings.Revision;
                var beams = mining.Beams;
                if (beams)
                {
                    hash = hash * 31 + beams.Lines.Count;
                    hash = hash * 31 + beams.TotalMasts;
                    hash = hash * 31 + beams.License;
                    hash = hash * 31 + beams.BuildTier;
                }
                hash = hash * 31 + mining.Licenses.Revision;
                hash = hash * 31 + mining.RobotCount(RobotFleet.Precision);
                hash = hash * 31 + mining.RobotCount(RobotFleet.Sweeper);
                hash = hash * 31 + mining.RobotCount(RobotFleet.Giant);
                var pins = mining.Pins;
                if (pins != null) hash = hash * 31 + pins.Revision;
                if (mining.Equipment) hash = hash * 31 + mining.Equipment.EntriesRevision;
                hash = hash * 31 + Localization.Revision;
                hash = hash * 31 + InputHints.Revision;
                hash = hash * 31 + UnlockMemory.Revision;
                return hash;
            }
        }

        // ------------------------------------------------------------------ texts

        private void Refresh()
        {
            dirty = false;
            shownSignature = Signature();
            var freight = mining.Elevator.Freight;
            context.BeamTier = mining.Beams ? mining.Beams.License : 0;
            context.CompletedContracts = freight.CompletedContracts;
            context.Beam = mining.Beams ? mining.Beams.Settings : null;
            context.Water = mining.Elevator ? mining.Elevator.WaterSettings : null;
            context.Precision = mining.Precision ? mining.Precision.Spec : null;
            if (!picturesSet || pictureSource != GameIcons.Library) SetPictures();

            window.SetTitle(Localization.Text("panel.title"));
            wallet.text = Localization.Format("panel.cost", Localization.Number(freight.Credits));
            demolishKey.SetText(Localization.Text("demolish.title"));
            linkKey.SetText(Localization.Text("panel.link"));
            for (int i = 0; i < Categories; i++) pills.SetText(i, Localization.Text(CategoryKeys[i]));
            footer.text = UiText.Keys(InputHints.Scheme == InputScheme.Gamepad
                ? Localization.Format("panel.footerPad", InputHints.Chip(MoveAction), InputHints.Chip(UpgradeAction), InputHints.Chip(CancelAction))
                : Localization.Format("panel.footer", InputHints.Chip(RemoveAction), InputHints.Chip(MoveAction), InputHints.Chip(UpgradeAction),
                    InputHints.Chip(CancelAction)));
            for (int i = 0; i < cards.Length; i++) FillCard(cards[i], freight.CompletedContracts);
            ShowNews();
            if (selected != null) FillDetail(selected, freight.CompletedContracts);
            if (overlayOpen) FillOverlay();
        }

        private void SetPictures()
        {
            pictureSource = GameIcons.Library;
            picturesSet = true;
            for (int i = 0; i < cards.Length; i++) cards[i].Picture.sprite = GameIcons.Build(cards[i].Id);
            if (selected != null) detailPicture.sprite = selected.Picture.sprite;
        }

        /// <summary>
        /// The one reason a card cannot be placed now (key and argument) or null. <paramref name="info"/> marks reasons
        /// that are no lock (display-only entry).
        /// </summary>
        private string Problem(Card c, out object argument, out bool info)
        {
            argument = null;
            info = false;
            var buildings = mining ? mining.Buildings : null;
            if (c.Module != null) return ModuleProblem(c.Module, out argument);
            if (!c.Entry.Selectable)
            {
                info = true;
                return "panel.displayOnly";
            }
            return buildings ? buildings.Problem(c.Entry, out argument) : null;
        }

        /// <summary>Catalogue rules of a construction part (unlock, credits) in the order of <see cref="ModuleRules.Check"/>.</summary>
        private string ModuleProblem(ModuleEntry module, out object argument)
        {
            argument = null;
            var freight = mining.Elevator.Freight;
            if (freight.CompletedContracts < module.UnlockContracts)
            {
                argument = module.UnlockContracts;
                return "place.lockedAfter";
            }
            if (freight.Credits < module.Price)
            {
                argument = module.Price;
                return "place.credits";
            }
            return null;
        }

        private int LicenceLevel => mining && mining.Beams ? mining.Beams.License : 0;

        private int UnlockOf(Card c)
        {
            if (c.Module != null) return c.Module.UnlockContracts;
            return c.Entry.Selectable ? c.Entry.UnlockContracts(0) : 0;
        }

        private string CountText(Card c, int completed)
        {
            if (c.Module != null) return Localization.Text("panel.ready");
            var buildings = mining.Buildings;
            int count = buildings ? buildings.CountOf(c.Entry) : 0;
            int limit = buildings ? buildings.LimitOf(c.Entry) : BuildingCatalog.Limit(c.Entry, completed, -1);
            return limit >= BuildingCatalog.Unlimited ? Localization.Format("panel.countOpen", count) : Localization.Format("panel.count", count, limit);
        }

        private int PriceOf(Card c)
        {
            if (c.Module != null) return c.Module.Price;
            return mining.Buildings ? mining.Buildings.PriceOf(c.Entry) : c.Entry.Price(0);
        }

        /// <summary>The cost line shows an amount (not "already standing").</summary>
        private static bool HasPrice(Card c) => c.Entry == null || (c.Entry.Selectable && c.Entry.Tiers > 0);

        private string CostText(Card c, bool levels)
        {
            if (c.Entry != null && (!c.Entry.Selectable || c.Entry.Tiers == 0)) return Localization.Text("panel.noCost");
            int price = PriceOf(c);
            if (levels && c.Entry != null && c.Entry.Upgradeable) return Localization.Format("panel.costLevels", Localization.Number(price), c.Entry.Tiers);
            return Localization.Format("panel.cost", Localization.Number(price));
        }

        private string UnlockText(Card c, int completed, out bool unlocked)
        {
            int unlock = UnlockOf(c);
            unlocked = unlock <= completed;
            if (unlock <= 0) return Localization.Text("panel.free");
            // The stage that runs right now brings it: nothing to look up, just finish it.
            if (unlock == completed + 1) return Localization.Text("unlock.withStage");
            return Localization.Format("panel.fromContract", unlock);
        }

        private int FactsOf(Card c) => BuildCardFacts.Fill(c.Id, context, facts);

        private void FillCard(Card c, int completed)
        {
            c.Name.text = Localization.Text(c.NameKey);
            string problem = Problem(c, out object argument, out bool info);
            // The padlock means one thing: the stage is missing. Everything else only colours the reason.
            bool locked = UnlockOf(c) > completed;
            if (problem != null)
            {
                c.Status.text = Localization.Format(problem, argument);
                c.Status.color = info ? CasingKit.Dim : CasingKit.LampWarn;
            }
            else
            {
                c.Status.text = CountText(c, completed);
                c.Status.color = CasingKit.LampOk;
            }
            c.Lock.enabled = locked;
            c.Picture.color = locked ? (Color)LockedTint : Color.white;
            c.Cost.text = CostText(c, false);
            bool priced = HasPrice(c);
            c.Coin.enabled = priced;
            float left = priced ? CostX : 12;
            c.Cost.rectTransform.anchoredPosition = new Vector2(left, -CostY);
            c.Cost.rectTransform.sizeDelta = new Vector2(CostRight - left, 20);
            c.Unlock.text = UnlockText(c, completed, out bool unlocked);
            c.Unlock.color = unlocked ? CasingKit.LampOk : CasingKit.LampWarn;
            int count = FactsOf(c);
            int shown = 0;
            for (int i = 0; i < count && shown < CardFacts; i++)
            {
                var fact = facts[i];
                if (!Shows(fact)) continue;
                ShowFact(c.Facts[shown++], fact);
            }
            for (int k = shown; k < CardFacts; k++) c.Facts[k].Rect.gameObject.SetActive(false);
        }

        private static bool Shows(in CardFact fact) => !float.IsNaN(fact.Value) && (fact.Value > 0 || float.IsPositiveInfinity(fact.Value));

        private void ShowFact(FactView view, in CardFact fact)
        {
            view.Rect.gameObject.SetActive(true);
            view.Icon.sprite = IconKit.Get(KindIcon(fact.Kind));
            view.Text.text = FactText.Value(fact.Kind, fact.Value, fact.Value2, fact.UnitKey);
            view.Bar.gameObject.SetActive(fact.HasBar);
            if (fact.HasBar) view.Bar.Snap(fact.Share);
        }

        private static Icon KindIcon(FactKind kind) => kind switch
        {
            FactKind.Size => Icon.Measure,
            FactKind.Area => Icon.Radius,
            FactKind.Rate => Icon.ActMine,
            FactKind.Range => Icon.ActFlow,
            FactKind.Capacity => Icon.Backpack,
            FactKind.Count => Icon.Star,
            FactKind.Speed => Icon.Speed,
            FactKind.Depth => Icon.ActMine,
            FactKind.Rise => Icon.Speed,
            FactKind.Radius => Icon.Radius,
            FactKind.Height => Icon.Measure,
            _ => Icon.Star
        };

        private void FillDetail(Card c, int completed)
        {
            detailName.text = Localization.Text(c.NameKey);
            detailCount.text = c.Module != null ? string.Empty : CountText(c, completed);
            detailPurpose.text = Localization.Text(c.PurposeKey);
            priceCaption.text = Localization.Text("panel.rowCost");
            price.Set(CostText(c, true));
            priceCoin.enabled = HasPrice(c);
            string unlock = UnlockText(c, completed, out bool unlocked);
            SetRow(0, "panel.rowUnlock", unlock, unlocked ? CasingKit.LampOk : CasingKit.LampWarn);
            SetRow(1, "panel.rowSize", SizeText(c), CasingKit.Cream);
            SetRow(2, "panel.rowLimit", LimitText(c, completed), CasingKit.Cream);
            int count = FactsOf(c);
            int row = FactRowStart;
            for (int i = 0; i < count && row < Rows; i++)
            {
                var fact = facts[i];
                // Footprint and limit have their own rows.
                if (fact.Kind == FactKind.Size || fact.LabelKey == BuildCardFacts.LabelLimit || !Shows(fact)) continue;
                SetRow(row, fact.LabelKey, FactText.Value(fact.Kind, fact.Value, fact.Value2, fact.UnitKey), CasingKit.Cream);
                ShowBar(row, fact.HasBar, fact.Share);
                row++;
            }
            for (; row < Rows; row++)
            {
                SetRow(row, null, null, CasingKit.Cream);
                ShowBar(row, false, 0);
            }
            FillUpgrade(c);
            placeKey.SetText(Localization.Text("panel.place"));
            placeKey.SetKeyCap(InputHints.Short(InputHints.Scheme == InputScheme.Gamepad ? "<Gamepad>/buttonSouth" : "<Keyboard>/enter"));
            pinKey.SetText(Localization.Text("panel.pin"));
            placeKey.Button.interactable = c.Placeable;
            pinKey.Button.interactable = c.Placeable;
            string problem = Problem(c, out object argument, out bool info);
            bool locked = UnlockOf(c) > completed;
            detailHint.text = problem != null ? Localization.Format(problem, argument) : Localization.Text("panel.ready");
            detailHint.color = problem == null ? CasingKit.LampOk : info ? CasingKit.Dim : CasingKit.LampWarn;
            CasingKit.SetLamp(detailLamp, problem == null ? CasingKit.LampOk : info ? CasingKit.Track : CasingKit.LampWarn, false);
            detailLock.enabled = locked;
            detailPicture.color = locked ? (Color)LockedTint : Color.white;
            FillGoal(c, locked);
        }

        /// <summary>
        /// The key that pins a building as the savings goal. Parts of the kit are bought by the dozen and are no goal; where
        /// no further one may stand there is nothing to save for, unless it is the goal already and has to come off.
        /// </summary>
        private void FillGoal(Card c, bool locked)
        {
            if (c.Entry == null || !c.Placeable) goalPin.Hide();
            else
            {
                var goal = SavingsGoalPin.Building(c.Id);
                int limit = mining.Buildings ? mining.Buildings.LimitOf(c.Entry) : 0;
                bool full = !locked && limit > 0 && mining.Buildings.CountOf(c.Entry) >= limit;
                if (full && !SavingsGoalPin.IsPinned(goal)) goalPin.Hide();
                else goalPin.Bind(goal);
            }
            goalPin.Key.SetKeyCap(InputHints.Key(GoalAction, InputHints.Scheme));
            detailPicture.rectTransform.sizeDelta = new Vector2(goalPin.Shown ? PictureW - GoalW - 8 : PictureW, 92);
        }

        private void PlaceValue(int row, float x, float w)
        {
            var rect = rowValues[row].rectTransform;
            rect.anchoredPosition = new Vector2(x, rect.anchoredPosition.y);
            rect.sizeDelta = new Vector2(w, rect.sizeDelta.y);
        }

        /// <summary>Comparison bar of a number row (share of the largest value in the category); without one the text gets the room.</summary>
        private void ShowBar(int row, bool on, float share)
        {
            var bar = rowBars[row];
            if (bar.gameObject.activeSelf != on) bar.gameObject.SetActive(on);
            if (on) bar.Set(share);
            PlaceValue(row, RowValueX, on ? RowBarX - RowValueX - 6 : RowValueW);
        }

        /// <summary>One label/value row of the detail view; a null value hides the row.</summary>
        private void SetRow(int row, string key, string value, Color color)
        {
            bool on = value != null;
            if (rowKeys[row].gameObject.activeSelf != on)
            {
                rowKeys[row].gameObject.SetActive(on);
                rowValues[row].gameObject.SetActive(on);
            }
            if (!on) return;
            rowKeys[row].text = Localization.Text(key);
            rowValues[row].text = value;
            rowValues[row].color = color;
        }

        private string SizeText(Card c)
        {
            if (c.Module != null)
            {
                var m = c.Module;
                float w = m.Slot == ModuleSlot.Vertex ? ConstructionCatalog.WallThickness : m.Cells.x * Planets.Placement.SurfaceGrid.CellSize;
                float d = m.Slot == ModuleSlot.Floor ? m.Cells.y * Planets.Placement.SurfaceGrid.CellSize : ConstructionCatalog.WallThickness;
                return Localization.Format("panel.size", FactText.Number(w), FactText.Number(d));
            }
            var e = c.Entry;
            return e.IsGrid
                ? Localization.Format("panel.sizeGrid", FactText.Number(e.Size.x), FactText.Number(e.Size.y), e.Cells.x, e.Cells.y)
                : Localization.Format("panel.size", FactText.Number(e.Size.x), FactText.Number(e.Size.y));
        }

        private string LimitText(Card c, int completed)
        {
            if (c.Module != null) return Localization.Format("module.limit", ConstructionCatalog.MaxModules);
            int limit = mining.Buildings ? mining.Buildings.LimitOf(c.Entry) : BuildingCatalog.Limit(c.Entry, completed, -1);
            return limit >= BuildingCatalog.Unlimited ? Localization.Text("panel.unlimited") : limit.ToString();
        }

        private void FillUpgrade(Card c)
        {
            bool shown = upgradeLine != null;
            if (upgradeGroup.gameObject.activeSelf != shown) upgradeGroup.gameObject.SetActive(shown);
            if (!shown) return;
            var buildings = mining.Buildings;
            bool beam = upgradeLine == BuildCardFacts.BeamLine;
            int level = buildings ? buildings.UpgradeLevel(upgradeLine) : beam ? LicenceLevel : 0;
            object argument = null;
            string problem = buildings ? buildings.UpgradeProblem(upgradeLine, out argument) : "place.invalid";
            bool maxed = problem == "building.maxLevel";
            string step = beam
                ? maxed ? Localization.Format("panel.beamMax", BeamTiers.Numeral(level))
                    : Localization.Format("panel.beamLevel", BeamTiers.Numeral(level), BeamTiers.Numeral(level + 1))
                : maxed ? Localization.Format("panel.upgradeMax", level + 1) : Localization.Format("panel.upgradeLevel", level + 1, level + 2);
            upgradeTitle.text = Localization.Format("panel.upgradeTitle", step);
            int price = buildings ? buildings.UpgradePrice(upgradeLine) : 0;
            if (price <= 0 && !maxed && !beam && BuildingCatalog.TryGet(upgradeLine, out var entry)) price = entry.Price(level + 1);
            bool priced = price > 0 && !maxed;
            upgradePrice.text = priced ? Localization.Format("panel.cost", Localization.Number(price)) : string.Empty;
            upgradeCoin.enabled = priced;
            int levels = beam ? BeamTiers.Count : BuildingCatalog.TryGet(upgradeLine, out var line) ? line.Tiers : level + 1;
            upgradeSteps.Shape.Count = levels;
            upgradeSteps.Snap((level + 1) / (float)Mathf.Max(1, levels));
            int count = maxed ? 0 : BuildCardFacts.Upgrade(upgradeLine, level, context, upgradeFacts);
            upgradeFactsText.text = FactText.Upgrades(upgradeFacts, count, "  ·  ");
            upgradeStatus.text = problem != null ? Localization.Format(problem, argument) : Localization.Text("panel.ready");
            upgradeStatus.color = problem == null ? CasingKit.LampOk : maxed ? CasingKit.Dim : CasingKit.LampWarn;
            upgradeKey.SetText(Localization.Text("panel.upgradeButton"));
            upgradeKey.Button.interactable = !maxed;
        }

        private void FillOverlay()
        {
            if (selected == null) return;
            overlayTitle.text = Localization.Format("panel.pinTitle", Localization.Text(selected.NameKey));
            var equipment = mining.Equipment;
            var entries = equipment ? equipment.Entries : null;
            int tools = equipment ? Hotbar.ToolTiles(equipment.Tools) : 0;
            var pins = mining.Pins;
            int mine = pins != null ? pins.SlotOf(selected.Id) : -1;
            for (int i = 0; i < slots.Length; i++)
            {
                var view = slots[i];
                UiGauges.SetKeyCap(view.Key, SlotKeys[i]);
                bool locked = i == Hotbar.BuildPlanSlot || i < tools;
                string caption = entries != null && i < entries.Count ? HotbarView.CaptionOf(entries[i]) : null;
                if (string.IsNullOrEmpty(caption))
                    caption = Localization.Text(i == Hotbar.BuildPlanSlot ? "hotbar.buildPlan" : "panel.slotFree");
                CatalogTile.Choose(view.Button, view.Light, i == mine);
                view.Caption.text = caption;
                view.Caption.color = i == mine ? CasingKit.Readout : CasingKit.Cream;
                view.Lock.enabled = locked;
            }
            unpinKey.SetText(Localization.Text("panel.unpin"));
            backKey.SetText(Localization.Text("panel.back"));
            unpinKey.Button.interactable = mine >= 0;
            overlayHint.text = overlayMessage ?? string.Empty;
            overlayHint.color = overlayMessageGood ? CasingKit.LampOk : CasingKit.LampFault;
            overlayKeys.text = UiText.Keys(Localization.Format("frame.pinKeys",
                InputHints.Scheme == InputScheme.Gamepad ? "A" : InputHints.Raw(GuideKey.Slots), InputHints.Chip(CancelAction)));
        }
    }
}
