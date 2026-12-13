using System.Text;
using PlanetHarvest.Buildings;
using PlanetHarvest.Construction;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Build plan (FieldMenu.Build; V / d-pad up anywhere on foot, key 7, R3 during a preview, plan §2): a visual
    /// catalogue in the style of the inventory reference. Six category pills on top (only the active category's cards
    /// are shown), a three-column card grid that scrolls, and a detail view of the selected card on the right.
    /// <para>Cards: every <see cref="BuildingCatalog"/> entry, the tractor beam licence (logistics; upgrade only) and
    /// every <see cref="ConstructionCatalog"/> part. A card shows the baked model picture (<see cref="GameIcons.Build"/>),
    /// built / limit or the one reason it is locked, the name, two key numbers of <see cref="BuildCardFacts"/> with a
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
    /// <para>States that look different: active category (filled cyan pill), keyboard/pad focus (yellow ring), selected
    /// card (cyan glow rim and lighter fill; it drives the detail view).</para>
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
        /// <summary>Card of the tractor beam licence (no catalogue entry; its upgrade line keeps the id "beam").</summary>
        public const string LicenceId = BuildCardFacts.BeamLine;
        /// <summary>A second click on the same card or upgrade within this time is a double click.</summary>
        public const float DoubleClickSeconds = .3f;
        /// <summary>Category pills: <see cref="BuildingCategory"/> 0..5.</summary>
        public const int Categories = 6;

        // Layout in reference pixels (ScreenKit.Veil scales the sheet to the screen).
        private const float Width = 1180, Height = 700, PillY = 66, PillW = 176, PillH = 40, PillGap = 10, PillX = 24,
            BodyY = 116, BodyH = 524, GridX = 20, GridW = 792, DetailX = 824, DetailW = 336, FooterY = 656,
            CardW = 244, CardH = 196, GapX = 12, GapY = 14, Inset = 6, ViewportX = 12, ViewportY = 12, ViewportH = 500,
            BarW = 66, RowY = 200, RowStep = 21;
        private const int Columns = 3, CardFacts = 2, Rows = 7, FactRowStart = 4;
        private const string CancelAction = "Build/Cancel", RemoveAction = "Build/Remove", MoveAction = "Build/Move",
            UpgradeAction = "Build/Upgrade";

        private static readonly string[] CategoryIds = { "logistics", "vehicles", "robots", "resources", "base", "construction" };
        private static readonly string[] CategoryKeys =
        {
            "building.category.logistics", "building.category.vehicles", "building.category.robots", "building.category.resources",
            "building.category.base", "building.category.construction"
        };
        private static readonly string[] SlotKeys = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "0" };
        private static readonly Key[] DigitKeys =
            { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9, Key.Digit0 };
        private static readonly Color32 SelectedFill = new Color32(46, 70, 124, 250);
        private static readonly Color32 SelectedRim = new Color32(58, 224, 255, 230);
        private static readonly Color32 IdleRim = new Color32(255, 255, 255, 40);
        private static readonly Color32 PictureGround = new Color32(18, 26, 52, 255);
        private static readonly Color LockedPicture = new Color(.5f, .54f, .66f, 1);

        private sealed class FactView
        {
            public RectTransform Rect;
            public Image Icon, Fill;
            public GameObject Track;
            public TextMeshProUGUI Text;
        }

        private sealed class Card
        {
            public string Id;
            public int Index, Category;
            /// <summary>Catalogue entry, or null for a construction part and the licence.</summary>
            public BuildingEntry Entry;
            /// <summary>Construction part, or null.</summary>
            public ModuleEntry Module;
            public bool Licence;
            public RectTransform Rect;
            public Button Button;
            public Image Frame, Picture, Lock, Ring;
            public TextMeshProUGUI Name, Cost, Unlock, Status;
            public readonly FactView[] Facts = new FactView[CardFacts];
            public float LastClick = -10;

            /// <summary>Can be placed and pinned (catalogue entries that are not display-only, construction parts).</summary>
            public bool Placeable => Module != null || (Entry != null && Entry.Selectable);
            public string NameKey => Module != null ? Module.NameKey : Entry != null ? Entry.NameKey : "building." + LicenceId;
            public string PurposeKey => Module != null ? Module.PurposeKey : Entry != null ? Entry.PurposeKey : "building." + LicenceId + ".purpose";
        }

        private sealed class SlotView
        {
            public Button Button;
            public Image Lock;
            public TextMeshProUGUI Key, Caption;
        }

        private EarthMining mining;
        private RectTransform veil, sheet, viewport, content, detail, overlay, upgradeGroup;
        private ScrollRect scroll;
        private Card[] cards;
        private Card[] visible;
        private int visibleCount;
        private Card selected;
        private readonly int[] remembered = { -1, -1, -1, -1, -1, -1 };
        private int category, lastCategory = -1;
        private readonly Button[] pills = new Button[Categories];
        private readonly TextMeshProUGUI[] pillLabels = new TextMeshProUGUI[Categories];
        private TextMeshProUGUI title, wallet, closeHint, footer, demolishLabel, linkLabel;
        private Image detailPicture;
        private TextMeshProUGUI detailName, detailCount, detailPurpose, detailHint;
        private readonly TextMeshProUGUI[] rowKeys = new TextMeshProUGUI[Rows], rowValues = new TextMeshProUGUI[Rows];
        private TextMeshProUGUI upgradeTitle, upgradePrice, upgradeFactsText, upgradeStatus, upgradeLabel;
        private Button upgradeButton, placeButton, pinButton;
        private TextMeshProUGUI placeLabel, pinLabel;
        private string[] upgradeNames;
        private float[] upgradeClicks;
        private string upgradeLine;
        private int upgradeIndex = -1;
        private readonly SlotView[] slots = new SlotView[Hotbar.MaxSlots];
        private TextMeshProUGUI overlayTitle, overlayHint, overlayKeys, unpinLabel, backLabel;
        private Button unpinButton, backButton;
        private string overlayMessage;
        private bool overlayMessageGood, overlayOpen;
        private int overlayOpenedFrame = -1, overlayClosedFrame = -1;
        private readonly CardFact[] facts = new CardFact[BuildCardFacts.MaxFacts];
        private readonly UpgradeFact[] upgradeFacts = new UpgradeFact[BuildCardFacts.MaxUpgradeFacts];
        private CardContext context;
        private readonly StringBuilder builder = new StringBuilder(160), numbers = new StringBuilder(24);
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

        /// <summary>Id of the selected card (catalogue id, "beam" or construction part id), or null.</summary>
        public string SelectedId => selected != null ? selected.Id : null;

        /// <summary>Active category (<see cref="BuildingCategory"/> value).</summary>
        public int ActiveCategory => category;

        /// <summary>Id of a category pill ("logistics" … "construction"; <c>BuildCategory:&lt;id&gt;</c>).</summary>
        public static string CategoryId(int category) => category >= 0 && category < Categories ? CategoryIds[category] : null;

        /// <summary>Category a card id belongs to (catalogue entries, the licence, construction parts), or -1.</summary>
        public static int CategoryOf(string id)
        {
            if (string.IsNullOrEmpty(id)) return -1;
            if (id == LicenceId) return (int)BuildingCategory.Logistics;
            if (BuildingCatalog.TryGet(id, out var entry)) return (int)entry.Category;
            return ConstructionCatalog.TryGet(id, out _) ? (int)BuildingCategory.Construction : -1;
        }

        /// <summary>Upgrade line a card shows: the licence for hopper, mast and the licence card, the entry's own line, or null.</summary>
        public static string UpgradeLineOf(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (id == LicenceId || id == "hopper" || id == "waterbeam" || id == "mast") return BuildCardFacts.BeamLine;
            var lines = BuildingCatalog.UpgradeLines;
            for (int i = 0; i < lines.Count; i++)
                if (lines[i] == id) return id;
            return null;
        }

        // ------------------------------------------------------------------ construction

        public void Initialize(EarthMining owner, RectTransform screen)
        {
            mining = owner;
            veil = ScreenKit.Veil(screen, ObjectName, out sheet, new Vector2(Width, Height));
            var background = sheet.gameObject.AddComponent<Image>();
            background.color = UiKit.Deep;
            background.raycastTarget = true;
            UiKit.Round(background, 30);
            ScreenKit.Rim(background, new Color32(58, 224, 255, 110), 3);
            BuildHeader();
            BuildGrid();
            BuildDetail();
            BuildOverlay();
            footer = ScreenKit.KeyHint(sheet, 28, FooterY, Width - 56, TextAlignmentOptions.Midline);
            footer.name = "Fußzeile";
            category = 0;
            ShowCategory(0, false);
        }

        private void BuildHeader()
        {
            title = Text(sheet, "Titel", 28, 14, 300, 40, 30, UiKit.Paper, TextRole.Title, true);
            wallet = Text(sheet, WalletName, 330, 18, 310, 34, 22, UiKit.Selection, TextRole.Value, true);
            wallet.alignment = TextAlignmentOptions.MidlineRight;
            Button demolish;
            (demolish, demolishLabel) = ScreenKit.Pill(sheet, 816, 16, 150, 38, 16, Demolish);
            demolish.name = DemolishName;
            demolish.navigation = new Navigation { mode = Navigation.Mode.None };
            Button linker;
            (linker, linkLabel) = ScreenKit.Pill(sheet, 652, 16, 150, 38, 16, Link);
            linker.name = LinkName;
            linker.navigation = new Navigation { mode = Navigation.Mode.None };
            closeHint = ScreenKit.KeyHint(sheet, 978, 20, 178, TextAlignmentOptions.MidlineRight);
            closeHint.name = "Schließen";
            for (int i = 0; i < Categories; i++)
            {
                int index = i;
                (pills[i], pillLabels[i]) = ScreenKit.Pill(sheet, PillX + i * (PillW + PillGap), PillY, PillW, PillH, 16,
                    () => ShowCategory(index, true));
                pills[i].name = CategoryPrefix + CategoryIds[i];
                pills[i].navigation = new Navigation { mode = Navigation.Mode.None };
            }
        }

        private void BuildGrid()
        {
            var panel = ScreenKit.Panel(sheet, "Karten", GridX, BodyY, GridW, BodyH).rectTransform;
            viewport = (RectTransform)new GameObject("Raster", typeof(RectTransform), typeof(RectMask2D)).transform;
            viewport.SetParent(panel, false);
            viewport.anchorMin = viewport.anchorMax = viewport.pivot = new Vector2(0, 1);
            viewport.anchoredPosition = new Vector2(ViewportX, -ViewportY);
            viewport.sizeDelta = new Vector2(ContentWidth, ViewportH);
            var catcher = viewport.gameObject.AddComponent<Image>();
            catcher.color = new Color(0, 0, 0, 0);
            content = (RectTransform)new GameObject("Kartenraster", typeof(RectTransform)).transform;
            content.SetParent(viewport, false);
            content.anchorMin = content.anchorMax = content.pivot = new Vector2(0, 1);
            content.sizeDelta = viewport.sizeDelta;
            scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30;

            var entries = BuildingCatalog.Entries;
            var modules = ConstructionCatalog.Entries;
            cards = new Card[entries.Count + 1 + modules.Count];
            int n = 0;
            for (int i = 0; i < entries.Count; i++)
            {
                cards[n] = MakeCard(n, entries[i].Id, (int)entries[i].Category, entries[i], null, false);
                n++;
                // The licence card follows the mast (both are the beam chain).
                if (entries[i].Id == "mast")
                {
                    cards[n] = MakeCard(n, LicenceId, (int)BuildingCategory.Logistics, null, null, true);
                    n++;
                }
            }
            if (n == entries.Count)
            {
                cards[n] = MakeCard(n, LicenceId, (int)BuildingCategory.Logistics, null, null, true);
                n++;
            }
            for (int i = 0; i < modules.Count; i++, n++)
                cards[n] = MakeCard(n, modules[i].Id, (int)BuildingCategory.Construction, null, modules[i], false);
            visible = new Card[cards.Length];
        }

        private static float ContentWidth => 2 * Inset + Columns * CardW + (Columns - 1) * GapX;

        private Card MakeCard(int index, string id, int cardCategory, BuildingEntry entry, ModuleEntry module, bool licence)
        {
            var c = new Card
            {
                Id = id, Index = index, Category = Mathf.Clamp(cardCategory, 0, Categories - 1), Entry = entry, Module = module,
                Licence = licence
            };
            c.Frame = UiKit.Box(content, 0, 0, CardW, CardH, UiKit.DeepTile);
            c.Frame.name = EntryPrefix + id;
            UiKit.Round(c.Frame, 18);
            c.Frame.raycastTarget = true;
            c.Rect = c.Frame.rectTransform;
            c.Button = c.Frame.gameObject.AddComponent<Button>();
            c.Button.targetGraphic = c.Frame;
            var colors = c.Button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.1f, 1.18f, 1.3f);
            colors.selectedColor = new Color(1.05f, 1.1f, 1.2f);
            colors.pressedColor = new Color(.8f, 1.3f, 1.5f);
            colors.disabledColor = new Color(.85f, .85f, .9f, 1);
            colors.colorMultiplier = 1.2f;
            colors.fadeDuration = .08f;
            c.Button.colors = colors;
            c.Button.onClick.AddListener(() => OnCardClick(c));
            c.Frame.gameObject.AddComponent<ButtonJuice>();
            ScreenKit.Rim(c.Frame, IdleRim, 2);

            var ground = UiKit.Box(c.Rect, 10, 10, 96, 84, PictureGround);
            ground.name = "Bildfeld";
            UiKit.Round(ground, 12);
            c.Picture = UiKit.Box(ground.rectTransform, 4, 4, 88, 76, Color.white);
            c.Picture.name = "Bild";
            c.Picture.preserveAspect = true;
            c.Lock = UiKit.Box(ground.rectTransform, 68, 4, 24, 24, Color.white);
            c.Lock.name = "Schloss";
            c.Lock.sprite = IconKit.Get(Icon.Lock);
            c.Lock.preserveAspect = true;
            c.Lock.enabled = false;
            c.Status = Text(c.Rect, "Status", 112, 8, 122, 46, 12, UiKit.Mint, TextRole.Body, false);
            c.Status.alignment = TextAlignmentOptions.TopRight;
            c.Name = Text(c.Rect, "Name", 10, 98, 224, 22, 16, UiKit.Paper, TextRole.Heading, true);
            for (int k = 0; k < CardFacts; k++) c.Facts[k] = MakeFact(c.Rect, 10, 122 + k * 22, 224);
            c.Cost = Text(c.Rect, "Kosten", 10, 168, 96, 20, 14, UiKit.Selection, TextRole.Value, true);
            c.Unlock = Text(c.Rect, "Freischaltung", 110, 168, 124, 20, 13, UiKit.Mint, TextRole.Value, false);
            c.Unlock.alignment = TextAlignmentOptions.MidlineRight;
            // Focus ring: a rounded frame just outside the card (border only), yellow like the kit's selection colour.
            c.Ring = UiKit.Box(c.Rect, -6, -6, CardW + 12, CardH + 12, new Color32(255, 210, 63, 235));
            c.Ring.name = "Fokusring";
            c.Ring.sprite = UiKit.Rounded;
            c.Ring.type = Image.Type.Sliced;
            c.Ring.fillCenter = false;
            c.Ring.pixelsPerUnitMultiplier = UiKit.SpriteRadius / 4f;
            c.Ring.raycastTarget = false;
            c.Ring.enabled = false;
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
            view.Icon = UiKit.Box(view.Rect, 0, 1, 18, 18, Color.white);
            view.Icon.name = "Symbol";
            view.Icon.preserveAspect = true;
            view.Text = Text(view.Rect, "Zahl", 22, 0, w - 22 - BarW - 8, 20, 14, UiKit.Paper, TextRole.Value, true);
            view.Fill = ScreenKit.Bar(view.Rect, w - BarW, 6, BarW, 8);
            view.Fill.color = UiKit.Cyan;
            view.Track = view.Fill.transform.parent.gameObject;
            return view;
        }

        private void BuildDetail()
        {
            var image = ScreenKit.Panel(sheet, DetailName, DetailX, BodyY, DetailW, BodyH);
            detail = image.rectTransform;
            var ground = UiKit.Box(detail, 16, 12, 304, 116, PictureGround);
            ground.name = "Bildfeld";
            UiKit.Round(ground, 16);
            detailPicture = UiKit.Box(ground.rectTransform, 8, 4, 288, 108, Color.white);
            detailPicture.name = "Bild";
            detailPicture.preserveAspect = true;
            detailName = Text(detail, "Name", 16, 134, 200, 26, 19, UiKit.Paper, TextRole.Heading, true);
            detailCount = Text(detail, "Anzahl", 220, 134, 100, 26, 15, UiKit.Mint, TextRole.Value, true);
            detailCount.alignment = TextAlignmentOptions.MidlineRight;
            detailPurpose = Text(detail, "Zweck", 16, 162, 304, 34, 13, UiKit.Muted, TextRole.Body, false);
            detailPurpose.alignment = TextAlignmentOptions.TopLeft;
            string[] names = { "Kosten", "Freischaltung", "Stellfläche", "Limit", "Wert", "Wert", "Wert" };
            for (int i = 0; i < Rows; i++)
            {
                float y = RowY + i * RowStep;
                rowKeys[i] = Text(detail, "Bezeichnung", 16, y, 136, 20, 13, UiKit.Muted, TextRole.Caption, false);
                rowValues[i] = Text(detail, names[i], 156, y, 164, 20, 13, UiKit.Paper, TextRole.Value, true);
            }
            upgradeGroup = (RectTransform)new GameObject("Ausbau", typeof(RectTransform)).transform;
            upgradeGroup.SetParent(detail, false);
            upgradeGroup.anchorMin = upgradeGroup.anchorMax = upgradeGroup.pivot = Vector2.up;
            upgradeGroup.anchoredPosition = new Vector2(0, -352);
            upgradeGroup.sizeDelta = new Vector2(DetailW, 100);
            var line = UiKit.Box(upgradeGroup, 16, 0, DetailW - 32, 1, new Color32(255, 255, 255, 60));
            line.name = "Trenner";
            upgradeTitle = Text(upgradeGroup, "Ausbaustufe", 16, 4, 200, 20, 14, UiKit.Paper, TextRole.Value, true);
            upgradePrice = Text(upgradeGroup, "Ausbaupreis", 220, 4, 100, 20, 14, UiKit.Selection, TextRole.Value, true);
            upgradePrice.alignment = TextAlignmentOptions.MidlineRight;
            upgradeFactsText = Text(upgradeGroup, "Ausbauwerte", 16, 26, 304, 38, 12, UiKit.Mint, TextRole.Body, false);
            upgradeFactsText.alignment = TextAlignmentOptions.TopLeft;
            // Two lines: the longest lock reason ("Freischaltung nach 4 erfüllten Aufträgen") does not fit in one.
            upgradeStatus = Text(upgradeGroup, "Ausbaustatus", 16, 65, 184, 35, 12, UiKit.Muted, TextRole.Body, false);
            upgradeStatus.alignment = TextAlignmentOptions.MidlineLeft;
            (upgradeButton, upgradeLabel) = ScreenKit.Pill(upgradeGroup, 204, 66, 116, 32, 14, UpgradeSelected);
            upgradeButton.navigation = new Navigation { mode = Navigation.Mode.None };
            var lines = BuildingCatalog.UpgradeLines;
            upgradeNames = new string[lines.Count];
            upgradeClicks = new float[lines.Count];
            for (int i = 0; i < lines.Count; i++)
            {
                upgradeNames[i] = UpgradePrefix + lines[i];
                upgradeClicks[i] = -10;
            }
            upgradeButton.name = UpgradePrefix;
            (placeButton, placeLabel) = ScreenKit.Pill(detail, 16, 458, 146, 36, 15, PlaceSelected);
            placeButton.name = PlaceName;
            placeButton.navigation = new Navigation { mode = Navigation.Mode.None };
            ScreenKit.SetActive(placeButton, placeLabel, true);
            (pinButton, pinLabel) = ScreenKit.Pill(detail, 170, 458, 150, 36, 15, () => OpenHotbarOverlay());
            pinButton.name = PinName;
            pinButton.navigation = new Navigation { mode = Navigation.Mode.None };
            detailHint = Text(detail, "Hinweis", 16, 498, 304, 22, 12, UiKit.Muted, TextRole.Body, false);
        }

        private void BuildOverlay()
        {
            overlay = ScreenKit.Panel(sheet, OverlayName, DetailX, BodyY, DetailW, BodyH).rectTransform;
            overlayTitle = Text(overlay, "Titel", 16, 12, 304, 26, 17, UiKit.Paper, TextRole.Heading, true);
            for (int i = 0; i < Hotbar.MaxSlots; i++)
            {
                int index = i;
                var view = new SlotView();
                float x = 16 + (i % 2) * 156, y = 46 + (i / 2) * 64;
                TextMeshProUGUI hidden;
                (view.Button, hidden) = ScreenKit.Pill(overlay, x, y, 148, 56, 13, () => Assign(index));
                hidden.gameObject.SetActive(false);
                view.Button.name = SlotPrefix + i;
                var image = view.Button.GetComponent<Image>();
                UiKit.Round(image, 14);
                var box = (RectTransform)view.Button.transform;
                view.Key = Text(box, "Taste", 10, 4, 30, 20, 15, UiKit.Selection, TextRole.Value, true);
                view.Caption = Text(box, "Inhalt", 10, 26, 128, 24, 13, UiKit.Paper, TextRole.Value, false);
                view.Lock = UiKit.Box(box, 118, 6, 20, 20, Color.white);
                view.Lock.name = "Schloss";
                view.Lock.sprite = IconKit.Get(Icon.Lock);
                view.Lock.preserveAspect = true;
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
            (unpinButton, unpinLabel) = ScreenKit.Pill(overlay, 16, 368, 148, 36, 15, Unpin);
            unpinButton.name = UnpinName;
            unpinButton.navigation = new Navigation { mode = Navigation.Mode.None };
            (backButton, backLabel) = ScreenKit.Pill(overlay, 172, 368, 148, 36, 15, CloseHotbarOverlay);
            backButton.name = "HotbarZurück";
            backButton.navigation = new Navigation { mode = Navigation.Mode.None };
            overlayHint = Text(overlay, "Hinweis", 16, 412, 304, 50, 13, UiKit.Mint, TextRole.Body, false);
            overlayHint.alignment = TextAlignmentOptions.TopLeft;
            overlayKeys = ScreenKit.KeyHint(overlay, 16, 470, 304, TextAlignmentOptions.MidlineLeft);
            overlayKeys.name = "Tasten";
            overlay.gameObject.SetActive(false);
        }

        private static TextMeshProUGUI Text(RectTransform parent, string name, float x, float y, float w, float h, int size,
            Color color, TextRole role, bool bold)
        {
            var label = UiKit.Label(parent, UiKit.Font, x, y, w, h, size, color, role, bold);
            label.name = name;
            return label;
        }

        // ------------------------------------------------------------------ categories and selection

        /// <summary>Shows one category (click on its pill, Tab, LB/RB, tests) and selects its remembered card.</summary>
        public void ShowCategory(int index) => ShowCategory(index, true);

        private void ShowCategory(int index, bool focus)
        {
            if (cards == null) return;
            if (overlayOpen) CloseHotbarOverlay();
            category = Wrap(index);
            if (open) lastCategory = category;
            for (int i = 0; i < Categories; i++) ScreenKit.SetActive(pills[i], pillLabels[i], i == category);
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
            float height = Mathf.Max(ViewportH, 2 * Inset + rows * (CardH + GapY) - GapY);
            content.sizeDelta = new Vector2(ContentWidth, height);
            content.anchoredPosition = Vector2.zero;
            scroll.StopMovement();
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
            upgradeButton.name = upgradeIndex >= 0 ? upgradeNames[upgradeIndex] : UpgradePrefix;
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

        private static void Look(Card c, bool chosen)
        {
            c.Frame.color = chosen ? SelectedFill : UiKit.DeepTile;
            ScreenKit.Rim(c.Frame, chosen ? SelectedRim : IdleRim, chosen ? 4 : 2);
        }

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
            if (c != selected) Select(c, true);
            if (again) Place(c);
        }

        private void PlaceSelected() => Place(selected);

        /// <summary>Starts the preview of a card (one call per frame; the rules and the reason live in EarthMining).</summary>
        private void Place(Card c)
        {
            if (c == null || !mining || mining.Menu != FieldMenu.Build || Time.frameCount == placedFrame) return;
            placedFrame = Time.frameCount;
            // The licence is bought, not placed (its upgrade button); display entries name their reason in ChooseEntry.
            if (c.Licence) return;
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
                overlayMessage = Localization.Format("panel.pinned", SlotKeys[slot]);
                overlayMessageGood = true;
            }
            else
            {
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
            TrackFocus();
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
            for (int i = 0; i < cards.Length; i++) cards[i].Ring.enabled = false;
        }

        /// <summary>
        /// Tab / LB / RB switch the category; Enter and pad A place the focused card; the demolish, move and upgrade
        /// keys of the build controls (N, M / pad X, T / pad Y) demolish, open the hotbar overlay and upgrade. Inside the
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
            if (step != 0) ShowCategory(category + step, true);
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
            if (hit != selected && !overlayOpen) Select(hit, false);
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
                hash = hash * 31 + mining.RobotCount(RobotFleet.Precision);
                hash = hash * 31 + mining.RobotCount(RobotFleet.Sweeper);
                hash = hash * 31 + mining.RobotCount(RobotFleet.Giant);
                var pins = mining.Pins;
                if (pins != null) hash = hash * 31 + pins.Revision;
                if (mining.Equipment) hash = hash * 31 + mining.Equipment.EntriesRevision;
                hash = hash * 31 + Localization.Revision;
                hash = hash * 31 + InputHints.Revision;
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

            title.text = Localization.Text("panel.title").ToUpperInvariant();
            wallet.text = Localization.Format("panel.wallet", freight.Credits);
            demolishLabel.text = Localization.Text("demolish.title");
            linkLabel.text = Localization.Text("panel.link");
            closeHint.text = UiText.Keys(Localization.Format("panel.close", InputHints.Chip(CancelAction)));
            for (int i = 0; i < Categories; i++) pillLabels[i].text = Localization.Text(CategoryKeys[i]);
            footer.text = UiText.Keys(InputHints.Scheme == InputScheme.Gamepad
                ? Localization.Format("panel.footerPad", InputHints.Chip(MoveAction), InputHints.Chip(UpgradeAction), InputHints.Chip(CancelAction))
                : Localization.Format("panel.footer", InputHints.Chip(RemoveAction), InputHints.Chip(MoveAction), InputHints.Chip(UpgradeAction),
                    InputHints.Chip(CancelAction)));
            for (int i = 0; i < cards.Length; i++) FillCard(cards[i], freight.CompletedContracts);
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
        /// that are no lock (display-only entry, licence at its highest tier).
        /// </summary>
        private string Problem(Card c, out object argument, out bool info)
        {
            argument = null;
            info = false;
            var buildings = mining ? mining.Buildings : null;
            if (c.Licence)
            {
                if (!buildings) return null;
                string reason = buildings.UpgradeProblem(LicenceId, out argument);
                info = reason == "building.maxLevel";
                return reason;
            }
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
            if (c.Licence)
            {
                int level = LicenceLevel;
                return level < BeamTiers.Highest ? BeamTiers.LicenseContracts(level + 1) : 0;
            }
            return c.Entry.Selectable ? c.Entry.UnlockContracts(0) : 0;
        }

        private string CountText(Card c, int completed)
        {
            if (c.Module != null) return Localization.Text("panel.ready");
            if (c.Licence) return Localization.Format("panel.licence", BeamTiers.Numeral(LicenceLevel));
            var buildings = mining.Buildings;
            int count = buildings ? buildings.CountOf(c.Entry) : 0;
            int limit = buildings ? buildings.LimitOf(c.Entry) : BuildingCatalog.Limit(c.Entry, completed, -1);
            return limit >= BuildingCatalog.Unlimited ? Localization.Format("panel.countOpen", count) : Localization.Format("panel.count", count, limit);
        }

        private int PriceOf(Card c)
        {
            if (c.Module != null) return c.Module.Price;
            if (c.Licence) return mining.Beams ? mining.Beams.NextLicensePrice : 0;
            return mining.Buildings ? mining.Buildings.PriceOf(c.Entry) : c.Entry.Price(0);
        }

        private string CostText(Card c, bool levels)
        {
            if (c.Entry != null && (!c.Entry.Selectable || c.Entry.Tiers == 0)) return Localization.Text("panel.noCost");
            int price = PriceOf(c);
            if (c.Licence && price <= 0) return Localization.Text(levels ? "building.maxLevel" : "panel.maxShort");
            if (levels && c.Entry != null && c.Entry.Upgradeable) return Localization.Format("panel.costLevels", price, c.Entry.Tiers);
            return Localization.Format("panel.cost", price);
        }

        private string UnlockText(Card c, int completed, out bool unlocked)
        {
            int unlock = UnlockOf(c);
            unlocked = unlock <= completed;
            return unlock <= 0 ? Localization.Text("panel.free") : Localization.Format("panel.fromContract", unlock);
        }

        private int FactsOf(Card c) => BuildCardFacts.Fill(c.Licence ? "mast" : c.Id, context, facts);

        private void FillCard(Card c, int completed)
        {
            c.Name.text = Localization.Text(c.NameKey);
            string problem = Problem(c, out object argument, out bool info);
            bool locked = problem != null && !info;
            if (problem != null)
            {
                c.Status.text = Localization.Format(problem, argument);
                c.Status.color = info ? UiKit.Muted : UiKit.Pink;
            }
            else
            {
                c.Status.text = CountText(c, completed);
                c.Status.color = UiKit.Mint;
            }
            c.Lock.enabled = locked;
            c.Picture.color = locked ? LockedPicture : Color.white;
            c.Cost.text = CostText(c, false);
            c.Unlock.text = UnlockText(c, completed, out bool unlocked);
            c.Unlock.color = unlocked ? UiKit.Mint : UiKit.Pink;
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
            view.Text.text = ValueText(fact.Kind, fact.Value, fact.Value2, fact.UnitKey);
            view.Track.SetActive(fact.HasBar);
            if (fact.HasBar) ScreenKit.SetBar(view.Fill, fact.Share, BarW);
        }

        private static Icon KindIcon(FactKind kind) => kind switch
        {
            FactKind.Size => Icon.Machine,
            FactKind.Area => Icon.Radius,
            FactKind.Rate => Icon.Drill,
            FactKind.Range => Icon.Teleport,
            FactKind.Capacity => Icon.Backpack,
            FactKind.Count => Icon.Star,
            FactKind.Speed => Icon.Speed,
            FactKind.Depth => Icon.Drill,
            FactKind.Rise => Icon.Speed,
            FactKind.Radius => Icon.Radius,
            FactKind.Height => Icon.Machine,
            _ => Icon.Star
        };

        private void FillDetail(Card c, int completed)
        {
            detailName.text = Localization.Text(c.NameKey);
            detailCount.text = c.Module != null ? string.Empty : CountText(c, completed);
            detailPurpose.text = Localization.Text(c.PurposeKey);
            SetRow(0, "panel.rowCost", CostText(c, true), UiKit.Selection);
            string unlock = UnlockText(c, completed, out bool unlocked);
            SetRow(1, "panel.rowUnlock", unlock, unlocked ? UiKit.Mint : UiKit.Pink);
            SetRow(2, "panel.rowSize", SizeText(c), UiKit.Paper);
            SetRow(3, "panel.rowLimit", LimitText(c, completed), UiKit.Paper);
            int count = FactsOf(c);
            int row = FactRowStart;
            for (int i = 0; i < count && row < Rows; i++)
            {
                var fact = facts[i];
                // Footprint and limit have their own rows.
                if (fact.Kind == FactKind.Size || fact.LabelKey == BuildCardFacts.LabelLimit || !Shows(fact)) continue;
                SetRow(row++, fact.LabelKey, ValueText(fact.Kind, fact.Value, fact.Value2, fact.UnitKey), UiKit.Paper);
            }
            for (; row < Rows; row++) SetRow(row, null, null, UiKit.Paper);
            FillUpgrade(c);
            placeLabel.text = Localization.Text("panel.place");
            pinLabel.text = Localization.Text("panel.pin");
            placeButton.interactable = c.Placeable;
            pinButton.interactable = c.Placeable;
            string problem = Problem(c, out object argument, out bool info);
            detailHint.text = problem != null ? Localization.Format(problem, argument) : Localization.Text("panel.ready");
            detailHint.color = problem == null ? UiKit.Mint : info ? UiKit.Muted : UiKit.Pink;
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
            if (c.Licence) return null;
            if (c.Module != null)
            {
                var m = c.Module;
                float w = m.Slot == ModuleSlot.Vertex ? ConstructionCatalog.WallThickness : m.Cells.x * Planets.Placement.SurfaceGrid.CellSize;
                float d = m.Slot == ModuleSlot.Floor ? m.Cells.y * Planets.Placement.SurfaceGrid.CellSize : ConstructionCatalog.WallThickness;
                return Localization.Format("panel.size", Number(w), Number(d));
            }
            var e = c.Entry;
            return e.IsGrid
                ? Localization.Format("panel.sizeGrid", Number(e.Size.x), Number(e.Size.y), e.Cells.x, e.Cells.y)
                : Localization.Format("panel.size", Number(e.Size.x), Number(e.Size.y));
        }

        private string LimitText(Card c, int completed)
        {
            if (c.Licence) return null;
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
            upgradePrice.text = price > 0 && !maxed ? Localization.Format("panel.cost", price) : string.Empty;
            int count = maxed ? 0 : BuildCardFacts.Upgrade(upgradeLine, level, context, upgradeFacts);
            builder.Clear();
            for (int i = 0; i < count; i++)
            {
                var fact = upgradeFacts[i];
                if (builder.Length > 0) builder.Append("  ·  ");
                builder.Append(Localization.Text(fact.LabelKey)).Append(' ');
                // "Kapazität 400 → 1600 m³"; a planet-wide or plain count step names both ends in full.
                builder.Append(float.IsPositiveInfinity(fact.Next) ? ValueText(fact.Kind, fact.Now, 0, fact.UnitKey) : Number(fact.Now));
                builder.Append(" → ").Append(ValueText(fact.Kind, fact.Next, 0, fact.UnitKey));
            }
            upgradeFactsText.text = builder.ToString();
            upgradeStatus.text = problem != null ? Localization.Format(problem, argument) : Localization.Text("panel.ready");
            upgradeStatus.color = problem == null ? UiKit.Mint : maxed ? UiKit.Muted : UiKit.Pink;
            upgradeLabel.text = Localization.Text("panel.upgradeButton");
            upgradeButton.interactable = !maxed;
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
                view.Key.text = SlotKeys[i];
                bool locked = i == Hotbar.BuildPlanSlot || i < tools;
                string caption = entries != null && i < entries.Count ? HotbarView.CaptionOf(entries[i]) : null;
                if (string.IsNullOrEmpty(caption))
                    caption = Localization.Text(i == Hotbar.BuildPlanSlot ? "hotbar.buildPlan" : "panel.slotFree");
                ScreenKit.SetActive(view.Button, view.Caption, i == mine);
                view.Caption.text = caption;
                view.Key.color = i == mine ? new Color32(14, 24, 52, 255) : UiKit.Selection;
                view.Lock.enabled = locked;
            }
            unpinLabel.text = Localization.Text("panel.unpin");
            backLabel.text = Localization.Text("panel.back");
            unpinButton.interactable = mine >= 0;
            overlayHint.text = overlayMessage ?? string.Empty;
            overlayHint.color = overlayMessageGood ? UiKit.Mint : UiKit.Pink;
            overlayKeys.text = UiText.Keys(Localization.Format("panel.pinKeys", InputHints.Chip(CancelAction)));
        }

        // ------------------------------------------------------------------ numbers

        /// <summary>"6100 m³/min", "64 × 64 m", "planet-wide": number(s) put into the unit format of the key.</summary>
        private string ValueText(FactKind kind, float value, float value2, string unitKey)
        {
            if (float.IsPositiveInfinity(value)) return Localization.Text("fact.planetWide");
            if (kind == FactKind.Count && value >= BuildingCatalog.Unlimited) return Localization.Text("panel.unlimited");
            string number;
            if ((kind == FactKind.Size || kind == FactKind.Area) && value2 > 0)
            {
                numbers.Clear();
                numbers.Append(Number(value)).Append(" × ").Append(Number(value2));
                number = numbers.ToString();
            }
            else number = Number(value);
            return Localization.Format(unitKey, number);
        }

        /// <summary>Whole numbers from 100 on, otherwise one decimal at most (current culture, like the other panels).</summary>
        private static string Number(float value)
        {
            if (float.IsNaN(value)) return "–";
            return Mathf.Abs(value) >= 100 ? Mathf.RoundToInt(value).ToString() : value.ToString("0.#");
        }
    }
}
