using System.Collections.Generic;
using PlanetHarvest.Audio;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using PlanetHarvest.Player;
using TMPro;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// The field HUD in the look of the machines' own displays (ENTSCHEIDUNGEN.md #328 ff.). It keeps to three corners
    /// and the bottom centre: contract strip and next step top left, compass and toasts top centre, status chips top
    /// right, hotbar with the backpack bar bottom centre, the key list bottom right. Beside the crosshair the aim card
    /// names the device the player looks at, and a material the first time; a known material stands in the look line
    /// bottom left. The find feed below it and the vehicle card appear only when they have something to say. Every key in it comes from <see cref="ActionGuide"/> and follows the device in hand.
    /// Texts are written only when their source changed; all wording comes from <see cref="Localization"/>.
    /// </summary>
    [RequireComponent(typeof(EarthMining))]
    public sealed class EarthHud : MonoBehaviour
    {
        /// <summary>Text keys of the plant names by <see cref="Planets.Flora.FloraSpecies"/> (built once: no string work per frame).</summary>
        private static readonly string[] PlantKeys = System.Array.ConvertAll(
            System.Enum.GetNames(typeof(Planets.Flora.FloraSpecies)), name => "flora." + name);

        private static readonly Color32 Paper = UiKit.Paper;
        private const float CompassHalfWidth = 150, TipWidth = 300, TipTextWidth = TipWidth - 28;
        /// <summary>Bottom edge of the hotbar, and of the backpack bar above it (layout pixels).</summary>
        public const float HotbarBottom = 12, PackBottom = HotbarBottom + HotbarView.SmallTile + 7;

        private OreList ores;
        private HotbarView hotbar;
        private ContractStrip contractStrip;
        private StatusChips chips;
        private PackBar packBar;
        private AimCard aim;
        private LookLine look;
        private readonly FirstLook firstLook = new FirstLook();
        private ActionList actions;
        private Image unloadRing;
        private Glide thrustRing;
        private Image[] dashPips;
        private RectTransform compass, tipPanel, infoBox, vehicleCard, dashRow;
        private TextMeshProUGUI tip, tipHeading, hint, vehicleText;
        private Punch tipPunch;
        private Glide tipSteps;
        private string tipShown, tipHeadingShown;
        private float tipShareShown = -2;
        private TutorialGuide tutorial;
        /// <summary>The tutorial as the HUD sees it: the card, the way mark and the guide page read the same step.</summary>
        public TutorialGuide TutorialGuide => tutorial;
        private readonly TextMeshProUGUI[] compassMarks = new TextMeshProUGUI[8];
        private EarthMining mining;
        private RadialPlayer runner;
        private TMP_FontAsset font;
        private int seenMaterials = -1, seenArrivals = -1;
        public SettingsPanel Settings { get; private set; }
        public ShaderPanel Shader { get; private set; }
        /// <summary>Choice of the miner and the pixel face editor (title screen, inventory tab).</summary>
        public CharacterScreen Character { get; private set; }
        public EndingScreen Ending { get; private set; }
        /// <summary>Full-screen canvas root (tests and screenshots).</summary>
        public RectTransform CanvasRoot { get; private set; }

        private Station.StationSpot cardSpot;
        private int cardOffer = int.MinValue, cardLanguage = -1;
        private string cardTitle, cardInfo, cardVerb;
        private bool cardPossible;
        private Color32 cardTone;

        /// <summary>What the local crew member is offered at the mount of the tool wall looked at.</summary>
        private Station.ToolOffer MountOffer(Station.StationSpot spot) =>
            Station.ToolOffer.For(spot.Place, mining.Equipment.Tools, mining.Equipment.Consumables, mining.Elevator.Freight);

        private static bool IsMount(Station.StationSpot spot) => spot && spot.Desk == Station.StationDesk.Tools;

        /// <summary>
        /// The look card of the desk or tool mount looked at aboard the station. A mount needs no window (#524): the card
        /// names the tool, what it does, its price or why it cannot be had yet, and what the key does. Written anew only
        /// when the spot, the offer or the language changed.
        /// </summary>
        private void DeskCard()
        {
            var spot = mining.Spot;
            bool mount = IsMount(spot);
            var offer = mount ? MountOffer(spot) : default;
            int signature = mount ? offer.Signature() : -1;
            if (spot == cardSpot && signature == cardOffer && cardLanguage == Localization.Revision && cardTitle != null) return;
            cardSpot = spot;
            cardOffer = signature;
            cardLanguage = Localization.Revision;
            if (!mount)
            {
                cardTitle = Localization.Text(spot ? Station.StationDesks.NameKey(spot.Desk) : "guide.spot.bank");
                cardInfo = Localization.Text(spot ? "guide.spot.deskInfo" : "guide.spot.bankInfo");
                cardVerb = Localization.Text("guide.open");
                cardPossible = true;
                cardTone = UiKit.Muted;
                return;
            }
            int place = spot.Place;
            string about = place == Station.ToolRoom.ScannerPlace ? BankToolCards.ScannerEffect(offer.Level)
                : place == Station.ToolRoom.ExplosivePlace
                    ? Localization.Format("bank.dynamiteStock", mining.Equipment.Consumables.Count(Player.ConsumableKind.Dynamite), Player.Consumables.MaxStack)
                    : Player.MiningTools.Spec((Player.MiningTool)place).Description;
            cardTitle = Station.ToolRoom.NameOf(place);
            cardInfo = about + "\n" + offer.Line();
            cardVerb = offer.Verb();
            cardPossible = offer.Possible;
            // Locked or too dear in ochre (#331), owned in mint, on sale plain.
            cardTone = offer.Block != Station.MountBlock.None ? UiKit.Selection
                : offer.State == Station.MountState.Owned ? UiKit.Mint : UiKit.Muted;
        }

        /// <summary>Root of the HUD blocks (coverage test).</summary>
        public RectTransform HudRoot { get; private set; }
        private RectTransform gameplay;
        private GameMenus menus;
        /// <summary>The inventory screen (reference layout) and the shipping terminal menu.</summary>
        public InventoryScreen Inventory { get; private set; }
        public ShippingMenu Shipping { get; private set; }
        public MinigameView Minigame { get; private set; }
        /// <summary>Build panel, and the one window of every building, chain and robot (#246).</summary>
        public BuildPanel Builds { get; private set; }
        public BuildingScreen Building { get; private set; }
        /// <summary>Destination list of the base teleporter and the marker of the survey find (plan §5).</summary>
        public TeleportScreen Teleports { get; private set; }
        public LogisticsScreen Logistics { get; private set; }
        public SurveyMarkerView SurveyMarker { get; private set; }
        public TutorialMarker TutorialMark { get; private set; }
        public TutorialScreen TutorialPage { get; private set; }
        public LogbookScreen LogbookView { get; private set; }
        /// <summary>Marks, moments of a stage, achievements and the pinned goal as the HUD sees them.</summary>
        public ProgressWatch Progress => progress;
        private ProgressWatch progress;
        /// <summary>The key list bottom right, the aim card and the look line bottom left (tests).</summary>
        public ActionList Actions => actions;
        public AimCard Aim => aim;
        public LookLine Look => look;
        public StatusChips Chips => chips;
        private FieldMenu displayedMenu;
        private EventSystem events;
        private float nextRefresh;
        /// <summary>Crosshair parts: tinted red while the aimed rock is too hard for the tool in hand.</summary>
        private readonly List<Image> crosshair = new List<Image>(5);
        private bool crosshairLocked;
        public bool EditingAddress => (menus && menus.EditingAddress) || (Shader && Shader.Editing) || (Building && Building.Editing);
        private bool showPerformance, expanded;
        private int measuredFrames, staticLanguage = -1;
        private float sampleTime, fps;

        private Image flash;
        private int seenContracts = -1;
        private Toaster toaster;
        private float seenMessage = -10;
        // Quota watch (FinaleCommentary): last seen mined share and the world it belongs to (-1 = not seeded yet).
        private double seenMined = -1;
        /// <summary>Further celebrations of the contract strip after a large shot.</summary>
        private const float EncoreSeconds = .5f;
        private int encores;
        private float nextEncore;
        private int seenWorld = -1;
        /// <summary>The world the counters above belong to: a loaded or joined one changes them without anything having happened.</summary>
        private int heardWorld = -1;
        private float stageHeardAt = float.NegativeInfinity;

        /// <summary>Toast area below the compass (tests read what is shown or queued).</summary>
        public Toaster Toasts => toaster;

        /// <summary>How strongly the planet chip still lifts after a visible quota jump, 0 when at rest.</summary>
        public float QuotaPulse => chips ? chips.LiftOf(HudChip.Planet) : 0;

        /// <summary>
        /// Called with every HUD refresh (public for tests): a visible quota jump lifts the planet chip, a crossed
        /// threshold brings the elevator's comment with the missing planetary mass, from 95 % on with a view shake
        /// (ENTSCHEIDUNGEN.md #126). A loaded or joined world only reseeds; after the finale the elevator is silent.
        /// </summary>
        public void ObserveQuota(double mined)
        {
            if (double.IsNaN(mined)) return;
            if (seenMined < 0 || seenWorld != mining.WorldLoads)
            {
                seenWorld = mining.WorldLoads;
                seenMined = mined;
                return;
            }
            double before = seenMined;
            seenMined = mined;
            if (FinaleCommentary.IsJump(before, mined)) chips.Lift(HudChip.Planet);
            if (mining.FinaleDone) return;
            int index = FinaleCommentary.Crossed(before, mined);
            if (index < 0) return;
            SoundBoard.Play(SoundId.Milestone);
            toaster.Show(Localization.Format("finale.commentLine", Localization.Text(FinaleCommentary.Key(index)),
                FinaleCommentary.MissingPercent(mined)), index >= FinaleCommentary.FinalStretch);
            float peak = FinaleCommentary.ShakePeak(index);
            if (peak > 0 && mining.View) ViewShake.Start(mining.View, mining.View.transform.position, 1, peak, 1.4f);
        }

        /// <summary>Names of the materials of a mask (bit = <see cref="MaterialId"/>), separated by commas.</summary>
        private static string MaterialNames(int mask)
        {
            string names = string.Empty;
            for (int i = 0; i < HarvestInventory.MaterialSlots; i++)
                if ((mask & (1 << i)) != 0) names += (names.Length > 0 ? ", " : string.Empty) + ((MaterialId)i).Name();
            return names;
        }

        /// <summary>Seconds a sound waits so that it follows the finished stage of the same moment.</summary>
        private float AfterStage(float seconds) => Mathf.Clamp(stageHeardAt + seconds - Time.unscaledTime, 0, seconds);

        private void Update()
        {
            UpdateCompass();
            if (flash)
            {
                // Teleport: a short bright flash that fades out.
                float age = Time.unscaledTime - mining.LastTeleport;
                flash.color = new Color(.6f, .9f, 1f, Mathf.Clamp01(1 - age / .55f) * .85f);
            }
            var freight = mining && mining.Elevator ? mining.Elevator.Freight : null;
            bool sameWorld = mining && heardWorld == mining.WorldLoads;
            if (mining) heardWorld = mining.WorldLoads;
            if (freight != null)
            {
                if (seenContracts >= 0 && freight.CompletedContracts > seenContracts)
                {
                    var done = freight.Program.Contracts[freight.CompletedContracts - 1];
                    toaster.Show(Localization.Format("hud.contractDone", Localization.Number(done.BonusCredits)), true);
                    contractStrip.Celebrate();
                    if (sameWorld)
                    {
                        UiSound.Stage();
                        stageHeardAt = Time.unscaledTime;
                    }
                    // The larger the shot, the longer the strip celebrates.
                    encores = PlanetHarvest.Logistics.ShotProfile.Of(freight).Grade - 1;
                    nextEncore = Time.unscaledTime + EncoreSeconds;
                    // What the stage opened, more chains per port included, is told by UnlockShow.
                }
                bool stageDone = freight.CompletedContracts != seenContracts;
                seenContracts = freight.CompletedContracts;
                // Materials picked up for the first time and arrivals of a shot: toasts on every machine (state is
                // synchronised). What a new stage asks for stands on its cards (UnlockShow), not in a message as well.
                if (freight.Unlocks.Mask != seenMaterials)
                {
                    int fresh = freight.Unlocks.Mask & ~seenMaterials;
                    if (seenMaterials >= 0 && fresh != 0 && sameWorld && !stageDone && freight.Unlocks.Count > 2)
                    {
                        UiSound.Material(AfterStage(UiCues.MaterialAfterStage));
                        toaster.Show(Localization.Format("hud.newContainer", MaterialNames(fresh)), true);
                    }
                    seenMaterials = freight.Unlocks.Mask;
                }
                if (seenArrivals >= 0 && freight.Arrivals > seenArrivals && freight.LastArrival.material != MaterialId.None)
                {
                    var arrival = freight.LastArrival;
                    if (sameWorld && arrival.credits > 0) UiSound.Credits(AfterStage(UiCues.CreditsAfterStage));
                    toaster.Show(Localization.Format("hud.arrival", Localization.Number(arrival.credits), Localization.Number(arrival.volume / HarvestInventory.CubicMetre)),
                        PlanetHarvest.Logistics.ShotProfile.Of(freight).Grade >= PlanetHarvest.Logistics.ShotProfile.CameraCut);
                }
                seenArrivals = freight.Arrivals;
            }
            if (encores > 0 && Time.unscaledTime >= nextEncore)
            {
                encores--;
                nextEncore = Time.unscaledTime + EncoreSeconds;
                contractStrip.Celebrate();
            }
            if (unloadRing)
            {
                // One ring for both holds: unloading at the hopper and firing at the console.
                float hold = mining ? Mathf.Max(mining.UnloadProgress, Mathf.Max(mining.FireProgress, mining.StowProgress)) : 0;
                unloadRing.gameObject.SetActive(hold > 0 && mining.Menu == FieldMenu.Closed);
                unloadRing.fillAmount = hold;
            }
            // Status messages (build results, teleports, scanner) always go to the toast area, never over buttons.
            if (mining && mining.MessageTime > seenMessage)
            {
                seenMessage = mining.MessageTime;
                if (!string.IsNullOrEmpty(mining.BuildMessage)) toaster.Show(mining.BuildMessage, false);
            }
            while (mining && mining.TakeCelebration(out string news)) toaster.Show(news, true);
            if (!sameWorld) toaster.Hush();
            WatchProspecting();
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (keyboard?.f3Key.wasPressedThisFrame == true) showPerformance = !showPerformance;
            // F1: the whole key list (everything that works right now) instead of the nearest five lines.
            if (keyboard?.f1Key.wasPressedThisFrame == true && mining && mining.Menu == FieldMenu.Closed && !EditingAddress)
            {
                expanded = !expanded;
                guideSeen = int.MinValue;
                nextRefresh = 0;
            }
            sampleTime += Time.unscaledDeltaTime;
            measuredFrames++;
            if (sampleTime < .5f) return;
            fps = measuredFrames / sampleTime;
            sampleTime = 0;
            measuredFrames = 0;
        }

        private void Start()
        {
            mining = GetComponent<EarthMining>();
            runner = GetComponent<RadialPlayer>();
            font = UiKit.Font;
            var canvas = new GameObject("Feldanzeige", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvas.transform.SetParent(transform, false);
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280,720);
            // Height decides the scale: 16:9 and 21:9 show the same layout height, wider screens just get more room.
            scaler.matchWidthOrHeight = 1f;
            var screen = (RectTransform)canvas.transform;
            CanvasRoot = screen;
            canvas.AddComponent<GraphicRaycaster>();
            var safe = (RectTransform)new GameObject("Spielanzeige", typeof(RectTransform)).transform;
            safe.SetParent(screen, false);
            safe.anchorMin = Vector2.zero;
            safe.anchorMax = Vector2.one;
            safe.offsetMin = safe.offsetMax = Vector2.zero;
            safe.gameObject.AddComponent<SafeArea>();
            gameplay = safe;
            // The HUD always gets at least 1080 x 600 layout pixels; big UI scales on small screens shrink it instead
            // of pushing the corners into each other.
            var root = (RectTransform)new GameObject("HUD", typeof(RectTransform)).transform;
            root.SetParent(safe, false);
            root.gameObject.AddComponent<HudScaler>();
            HudRoot = root;
            GameIcons.Library = mining.Elevator && mining.Elevator.Models ? mining.Elevator.Models.Icons : null;

            // Top left: the contract, below it the next step (only while the onboarding has one).
            contractStrip = ContractStrip.Create(root, font);
            tipPanel = HudKit.Plate(root, "Nächster Schritt", new Vector2(0, 1), new Vector2(HudKit.Margin, -(14 + ContractStrip.Height + 6)),
                new Vector2(TipWidth, 60), UiKit.Navy);
            HudKit.Edge(tipPanel, UiKit.Selection);
            tipPunch = tipPanel.gameObject.AddComponent<Punch>();
            tipHeading = UiKit.Label(tipPanel, font, 14, 6, TipTextWidth, 14, 11, UiKit.Selection, TextRole.Caption, true);
            tipHeading.characterSpacing = 2;
            tip = UiKit.Label(tipPanel, font, 14, 22, TipTextWidth, 32, 12, Paper, TextRole.Body);
            tip.alignment = TextAlignmentOptions.TopLeft;
            // Steps of the running chapter, below the text (created after both labels: layout tests read the second label as the text).
            tipSteps = UiGauges.Segments(tipPanel, "Schritte", 14, 50, TipTextWidth, 5, 4, UiKit.Selection);
            tipSteps.gameObject.SetActive(false);
            tutorial = new TutorialGuide(mining);
            BuildCompass(root);
            chips = StatusChips.Create(root, font);

            // Bottom centre: hotbar, the backpack bar on it, and the context line above (modes, hints without a key).
            hotbar = HotbarView.Create(root, font, "Ausrüstung", new Vector2(0, HotbarBottom), HotbarView.SmallTile, HotbarView.SmallStep);
            float barWidth = HotbarView.WidthOf(Hotbar.MaxSlots, HotbarView.SmallTile, HotbarView.SmallStep);
            packBar = PackBar.Create(root, font, barWidth, PackBottom);
            infoBox = HudKit.Plate(root, "Aktion", new Vector2(.5f, 0), new Vector2(0, PackBottom + PackBar.Height + 6), new Vector2(300, 26), UiKit.Navy, 10);
            hint = UiKit.Label(infoBox, font, 6, 1, 288, 24, 13, Paper, TextRole.Hint, false, TextAlignmentOptions.Center);
            var hintBox = infoBox.gameObject.AddComponent<AutoBox>();
            hintBox.Label = hint;
            hintBox.MinWidth = 160;
            hintBox.MaxWidth = 760;
            hintBox.MinHeight = 26;
            hintBox.Padding = 12;
            infoBox.gameObject.SetActive(false);

            var sight = Layer(root, "Zielanzeige");
            BuildCrosshair(sight);
            unloadRing = HudKit.Rect(sight, "Abladen", new Vector2(.5f, .5f), Vector2.zero, new Vector2(64, 64)).gameObject.AddComponent<Image>();
            unloadRing.color = UiKit.Orange;
            unloadRing.raycastTarget = false;
            unloadRing.sprite = UiKit.Ring;
            unloadRing.type = Image.Type.Filled;
            unloadRing.fillMethod = Image.FillMethod.Radial360;
            unloadRing.fillOrigin = (int)Image.Origin360.Top;
            unloadRing.fillClockwise = true;
            unloadRing.gameObject.SetActive(false);
            // Thruster fuel as a thin ring around the crosshair and dash charges as pips below it; both only while
            // they are not full.
            var thrustHost = HudKit.Rect(sight, "Schub", new Vector2(.5f, .5f), Vector2.zero, new Vector2(46, 46));
            thrustRing = UiGauges.Ring(thrustHost, "Schubring", 0, 0, 46, UiKit.Cyan, 2.5f);
            thrustHost.gameObject.SetActive(false);
            dashRow = HudKit.Rect(sight, "Sprintladungen", new Vector2(.5f, .5f), new Vector2(0, -34), new Vector2(40, 6));
            dashPips = ScreenKit.Pips(dashRow, 0, 0, MaxDashPips, 10);
            dashRow.gameObject.SetActive(false);

            aim = AimCard.Create(root, font);
            actions = ActionList.Create(root, font);
            actions.CentreWidth = barWidth;
            actions.CentreTop = PackBottom + PackBar.Height;
            actions.Above = infoBox;
            ores = OreList.Create(root, font, mining.Elevator.Freight.Program);
            look = LookLine.Create(root, font);
            ores.Above = look.Rect;
            // Bottom left while driving: the vehicle with its mode and what it does.
            vehicleCard = HudKit.Plate(root, "Fahrzeug", Vector2.zero, new Vector2(HudKit.Margin, 14), new Vector2(VehicleCardWidth, 30), UiKit.Navy);
            HudKit.Edge(vehicleCard, UiKit.Cyan);
            vehicleText = UiKit.Label(vehicleCard, font, 12, 4, VehicleCardWidth - 24, 22, 12, Paper, TextRole.Hint, false, TextAlignmentOptions.TopLeft);
            var vehicleBox = vehicleCard.gameObject.AddComponent<AutoBox>();
            vehicleBox.Label = vehicleText;
            vehicleBox.MinWidth = vehicleBox.MaxWidth = VehicleCardWidth;
            vehicleBox.MinHeight = 30;
            vehicleBox.Padding = 12;
            vehicleCard.gameObject.SetActive(false);

            toaster = Toaster.Create(root, font);
            flash = HudKit.Rect(screen, "Teleportblitz", new Vector2(.5f, .5f), Vector2.zero, Vector2.zero).gameObject.AddComponent<Image>();
            flash.color = new Color(.6f, .9f, 1f, 0);
            flash.raycastTarget = false;
            flash.rectTransform.anchorMin = Vector2.zero;
            flash.rectTransform.anchorMax = Vector2.one;
            flash.rectTransform.sizeDelta = Vector2.zero;
            BuildEvents(screen);
            Inventory = gameObject.AddComponent<InventoryScreen>();
            Inventory.Initialize(mining, screen);
            Shipping = gameObject.AddComponent<ShippingMenu>();
            Shipping.Initialize(mining, screen);
            gameObject.AddComponent<SkillMenu>().Initialize(mining, screen);
            Minigame = gameObject.AddComponent<MinigameView>();
            Minigame.Initialize(mining, screen);
            gameObject.AddComponent<EmoteWheel>().Initialize(() => mining ? mining.Fun : null, screen);
            gameObject.AddComponent<BankMenu>().Initialize(mining, screen);
            // Build panel (V / d-pad up on foot, key 7).
            Builds = gameObject.AddComponent<BuildPanel>();
            Builds.Initialize(mining, screen);
            // The one window of every building, chain and robot (#246).
            Building = gameObject.AddComponent<BuildingScreen>();
            Building.Initialize(mining, screen);
            Teleports = gameObject.AddComponent<TeleportScreen>();
            Teleports.Initialize(mining, screen);
            // Logistics overview (#301): Tab in the logistics mode, inventory tab, shipping terminal.
            Logistics = gameObject.AddComponent<LogisticsScreen>();
            Logistics.Initialize(mining, screen);
            SurveyMarker = gameObject.AddComponent<SurveyMarkerView>();
            SurveyMarker.Initialize(mining, Layer(root, "Zielmarken"), compass, CompassHalfWidth);
            // Way mark of the tutorial: where the open step sends the player.
            TutorialMark = gameObject.AddComponent<TutorialMarker>();
            TutorialMark.Initialize(mining, compass, CompassHalfWidth);
            TutorialPage = gameObject.AddComponent<TutorialScreen>();
            TutorialPage.Initialize(mining, screen);
            LogbookView = gameObject.AddComponent<LogbookScreen>();
            LogbookView.Initialize(mining, screen);
            progress = new ProgressWatch(mining, toaster, chips, contractStrip, Minigame);
            Settings = gameObject.AddComponent<SettingsPanel>();
            Settings.Initialize(mining, screen, font);
            Shader = gameObject.AddComponent<ShaderPanel>();
            Shader.Initialize(mining, screen, font);
            Character = gameObject.AddComponent<CharacterScreen>();
            Character.Initialize(mining, screen);
            Ending = gameObject.AddComponent<EndingScreen>();
            Ending.Initialize(mining, screen, font);
            menus = gameObject.AddComponent<GameMenus>();
            menus.Initialize(mining, screen, font);
        }

        private const float VehicleCardWidth = 270;
        private const int MaxDashPips = 4;

        private void BuildEvents(RectTransform root)
        {
            events = EventSystem.current;
            if (events) return;
            var host = new GameObject("Menü-Eingabe",typeof(EventSystem),typeof(InputSystemUIInputModule));
            host.transform.SetParent(root,false);
            events = host.GetComponent<EventSystem>();
        }

        /// <summary>Texts that only change with the language.</summary>
        private void TranslateModal()
        {
            if (staticLanguage == Localization.Revision) return;
            staticLanguage = Localization.Revision;
            tipShown = null;
            for (int i = 0; i < compassMarks.Length; i++) compassMarks[i].text = Localization.Text("compass." + i);
        }

        // ---------------------------------------------------------------- prospecting toasts (#257)
        private float nextProspect;
        private int prospectWorld = -1;
        /// <summary>Distance (m) at which a glowing ore sign explains itself.</summary>
        public const float OreSignReach = 6;

        /// <summary>
        /// Twice a second on the planet: a new biome names its rich ores, a deeper layer what it holds, the first ore sign
        /// of each ore what lies below it. Once per expedition each (<see cref="Progression.LogbookMemory"/>); the start
        /// biome and layer stay silent.
        /// </summary>
        private void WatchProspecting()
        {
            if (Time.unscaledTime < nextProspect || !mining || mining.Location != Station.CrewLocation.Planet
                || mining.Menu != FieldMenu.Closed) return;
            nextProspect = Time.unscaledTime + .5f;
            var page = progress?.Page;
            if (page == null) return;
            // A loaded world sets the player down somewhere else: that place is read, not discovered.
            bool moved = prospectWorld != mining.WorldLoads;
            prospectWorld = mining.WorldLoads;
            var planet = mining.Planet;
            var field = planet ? planet.Earth : null;
            if (field == null) return;
            Vector3 local = planet.transform.InverseTransformPoint(mining.transform.position);
            var biome = field.BiomeAt(local);
            var layer = field.Strata.Classify(field.Depth(local), local.magnitude);
            if (page.biomes == 0)
            {
                page.biomes = 1 << (int)biome;
                page.layer = Mathf.Min((int)layer, (int)Planets.Stratum.CoreShell);
                progress.Changed();
                return;
            }
            if ((page.biomes & (1 << (int)biome)) == 0)
            {
                page.biomes |= 1 << (int)biome;
                progress.Changed();
                Found(Progression.OreGuide.BiomeLine(biome), SoundId.Discovery, moved);
                return;
            }
            if ((int)layer > page.layer && layer <= Planets.Stratum.CoreShell)
            {
                page.layer = (int)layer;
                progress.Changed();
                string line = Progression.OreGuide.LayerLine(layer);
                if (line != null)
                {
                    Found(line, SoundId.Discovery, moved);
                    return;
                }
            }
            var decoration = mining.Landscape ? mining.Landscape.Decoration : null;
            if (decoration && decoration.NearestOreSign(local, OreSignReach, out var ore, out float depth)
                && (page.signs & (1 << (int)ore)) == 0)
            {
                page.signs |= 1 << (int)ore;
                progress.Changed();
                Found(Progression.OreGuide.SignLine(ore, depth), SoundId.ProspectSign, moved);
            }
        }

        private void Found(string line, SoundId sound, bool silent)
        {
            if (!silent) SoundBoard.Play(sound);
            toaster.Show(line, false);
            if (silent) toaster.Hush();
        }

        // ------------------------------------------------------------------ guidance

        private readonly HashSet<string> stepsHeard = new HashSet<string>();
        private string stepHeard;
        private bool stepInterrupts, stepQuiet;
        private int stepWorld = -1, stepLanguage = -1;

        /// <summary>
        /// A step of the guidance is ticked off when the next one replaces it; nothing is heard on load or in another
        /// language. Steps are told apart by their name, not their wording: a text that counts credits is one step.
        /// The end of a chapter is said by its message, so the tick stays silent then (one event, one sound).
        /// </summary>
        private void HearStep(string step)
        {
            bool fresh = stepWorld != mining.WorldLoads || stepLanguage != Localization.Revision;
            bool quiet = stepQuiet;
            stepQuiet = false;
            if (!fresh && step == stepHeard) return;
            // The way of the cannon to the heart is a running number, no step.
            bool interrupts = mining.FirstBuildingWaits, countdown = mining.FinaleWaitsForElevator;
            if (fresh)
            {
                stepWorld = mining.WorldLoads;
                stepLanguage = Localization.Revision;
                stepsHeard.Clear();
            }
            else if (!countdown && !quiet && UiCues.StepDone(stepHeard, step, interrupts, stepInterrupts, step != null && stepsHeard.Contains(step)))
                SoundBoard.Play(SoundId.OnboardingStep);
            stepHeard = countdown ? null : step;
            stepInterrupts = interrupts;
            if (stepHeard != null) stepsHeard.Add(stepHeard);
        }

        /// <summary>
        /// One look of the tutorial at the game, also while a menu is open (that is when its windows are seen), and the
        /// message for a finished chapter. Silent while the hints are switched off.
        /// </summary>
        private void WatchTutorial()
        {
            tutorial.Look(displayedMenu == FieldMenu.Closed && tipPanel.gameObject.activeSelf);
            if (!tutorial.Tips || (!tutorial.ChapterDone && !tutorial.Finished)) return;
            stepQuiet = true;
            if (tutorial.Finished) toaster.Show(Localization.Text("tutorial.done"), true);
            else toaster.Show(Localization.Format("tutorial.chapterDone", TutorialText.ChapterName(tutorial.DoneChapter)), false);
        }

        /// <summary>
        /// What the next-step card says: the way of the cannon in the finale, the first building, the open step of the
        /// tutorial, then where a missing ore lies (#257). Null when there is nothing to say.
        /// </summary>
        private string NextStep(EarthFreight cargo, HarvestInventory pack, out string name, out string heading, out float share)
        {
            heading = null;
            share = -1;
            name = null;
            var prospect = Progression.OreGuide.Prospect(cargo, pack);
            switch (Progression.Tutorial.Card(mining.FinaleWaitsForElevator, mining.FirstBuildingWaits, tutorial.HasStep, tutorial.Tips, prospect,
                progress.HasGoal))
            {
                case CardTopic.Finale: return Localization.Format("hud.heartElevator", mining.Elevator.DropToHeart);
                case CardTopic.FirstBuilding: return name = Localization.Text("tip.building");
                case CardTopic.Step:
                    name = Progression.Tutorial.Key(tutorial.Step);
                    string text = tutorial.Text;
                    heading = tutorial.Heading;
                    share = tutorial.ChapterShare;
                    return text;
                case CardTopic.Prospect: return name = Progression.OreGuide.Hint(prospect);
                // No name: a goal is no step of the guidance, nothing is ticked off when it changes.
                case CardTopic.Goal:
                    heading = Localization.Text("goal.heading");
                    share = progress.GoalShare;
                    return progress.GoalText;
                default: return null;
            }
        }

        private void LateUpdate()
        {
            if (mining?.Elevator == null) return;
            TranslateModal();
            bool menuChanged = displayedMenu != mining.Menu;
            if (!menuChanged && Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + .08f;
            var cargo = mining.Elevator.Freight;
            var pack = mining.Inventory;
            long carried = pack.Amount + (mining.Crew.Paired ? mining.Crew.PartnerLoad : 0);
            // The planet chip shows the campaign goal (mined share, ENTSCHEIDUNGEN.md #104).
            var planet = mining.MeasureProgress(carried);
            ObserveQuota(planet.MinedFraction);
            progress.Look(planet);
            if (menuChanged)
            {
                displayedMenu = mining.Menu;
                gameplay.gameObject.SetActive(displayedMenu == FieldMenu.Closed);
                if (displayedMenu == FieldMenu.Closed) events.SetSelectedGameObject(null);
                else expanded = false;
                guideSeen = int.MinValue;
            }
            WatchTutorial();
            if (displayedMenu != FieldMenu.Closed) return;

            RefreshChips(planet, cargo);
            int seaBody = mining.Planet && mining.Planet.Earth != null ? mining.Planet.Earth.SeaIndex : -1;
            // After the last contract the strip tells the stages of the dismantling, up to the finale.
            var plan = cargo.Contracts.AllComplete && !mining.FinaleDone ? DismantlePlan.At(planet.MinedFraction, planet.MinableCells, mining.Marks) : default;
            contractStrip.Refresh(cargo, seaBody >= 0 && mining.Water != null ? mining.Water.Fill(seaBody) : -1, plan);
            string step = NextStep(cargo, pack, out string stepName, out string stepHeading, out float stepShare);
            if (tipPanel.gameObject.activeSelf != (step != null)) tipPanel.gameObject.SetActive(step != null);
            HearStep(stepName);
            if (step != null && (step != tipShown || stepHeading != tipHeadingShown || !Mathf.Approximately(stepShare, tipShareShown)))
            {
                // The pinned goal (a heading without a name) counts credits: it lifts the card when it appears, not with every credit.
                bool punch = step != tipShown && (stepName != null || stepHeading == null || stepHeading != tipHeadingShown);
                ShowTip(step, stepHeading, stepShare);
                if (punch) tipPunch.Play(.6f);
            }
            ores.Refresh(cargo, pack, mining.WorldLoads);
            hotbar.Refresh(mining);
            RefreshPack(pack, cargo);
            RefreshVehicle();
            RefreshMove();
            TintCrosshair(mining.TargetLocked && mining.Equipment.HoldsTool);
            RefreshGuide(cargo, pack);
        }

        // ------------------------------------------------------------------ status chips

        private int planetSeen = -1, cabinSeen = int.MinValue, robotsSeen = -1, framesSeen = -1, chipLanguage = -1;
        private long creditsSeen = -1;
        private string crewSeen;

        private void RefreshChips(in PlanetProgress planet, EarthFreight cargo)
        {
            const long unit = HarvestInventory.CubicMetre;
            bool translated = chipLanguage != Localization.Revision;
            chipLanguage = Localization.Revision;
            // Below 0.01 % the share would stand still at "0.00 %" for hours: cubic metres move with every stroke.
            bool volume = planet.MinedFraction < .0001;
            int share = volume ? -2 - planet.RemovedCells : Mathf.RoundToInt((float)(planet.MinedFraction * 10000));
            if (share != planetSeen || translated)
            {
                planetSeen = share;
                chips.Set(HudChip.Planet, volume ? Localization.Format("hud.chip.planetVolume", Localization.Number(planet.RemovedCells))
                    : Localization.Format("hud.chip.planet", planet.MinedFraction * 100), Paper);
            }
            chips.Ring(HudChip.Planet).Set((float)planet.MinedFraction);
            if (cargo.Credits != creditsSeen || translated)
            {
                creditsSeen = cargo.Credits;
                chips.SetCredits(cargo.Credits, Localization.Text("hud.chip.credits"));
            }
            // The cannon chip: what the stage still waits for, the loader at work, "ready to fire", the shot under way.
            var fire = mining.Elevator.PlatformAlarm ? FireCheck.Held : cargo.CheckFire();
            var stage = cargo.Contracts.Current;
            int percent = stage != null && stage.RequiredVolume > 0 ? (int)(cargo.StageProgressTotal * 100 / stage.RequiredVolume) : 100;
            int cabin = unchecked(((((int)cargo.Flying * 2 + (cargo.Returning ? 1 : 0)) * 8 + (int)fire) * 4 + (cargo.Igniting ? 2 : cargo.ShotFlying ? 1 : 0)) * 128 + percent);
            if (cabin != cabinSeen || translated)
            {
                cabinSeen = cabin;
                bool busy = cargo.Flying != MaterialId.None;
                string text = cargo.ShotFlying ? Localization.Text(cargo.Igniting ? "hud.chip.ignition" : "hud.chip.shot")
                    : fire == FireCheck.Ready ? Localization.Text("hud.chip.fireReady")
                    : fire == FireCheck.NoStage ? Localization.Text("hud.chip.cannonIdle")
                    : busy && !cargo.Returning ? Localization.Format("hud.chip.loaderUp", cargo.Flying.Name())
                    : Localization.Format("hud.chip.stage", percent);
                chips.Set(HudChip.Cabin, text, fire == FireCheck.Ready ? (Color32)UiKit.Mint : busy || cargo.ShotFlying ? Paper : (Color32)UiKit.Muted);
            }
            // The ring follows the stage: how full its containers are, then the shot's flight.
            chips.Ring(HudChip.Cabin).Set(cargo.ShotFlying ? cargo.ShotProgress : percent * .01f);

            // Robots: how many work. Full or stuck ones only tint the chip; what is wrong stands on the robot itself.
            int robots = 0, working = 0, idle = 0;
            for (int i = 0; i < Machines.RobotCatalog.Count; i++)
            {
                var fleet = mining.FleetOf(RobotFleet.Precision + i);
                if (!fleet || fleet.Count == 0) continue;
                fleet.Status(out int w, out int f, out int n, out long _);
                robots += fleet.Count;
                working += w;
                idle += f + n;
            }
            int robotState = (robots * 1024 + working) * 2 + (idle > 0 ? 1 : 0);
            if (robotState != robotsSeen || translated)
            {
                robotsSeen = robotState;
                if (robots == 0) chips.Hide(HudChip.Robots);
                else chips.Set(HudChip.Robots, Localization.Format("hud.chip.robots", working, robots), idle > 0 ? UiKit.Selection : Paper);
            }
            // Crew: only in a shared game (hosting with guests, or as a guest).
            string crew = mining.Crew.IsGuest || mining.Crew.Paired ? mining.Crew.Status : null;
            if (crew != crewSeen)
            {
                crewSeen = crew;
                if (crew == null) chips.Hide(HudChip.Crew);
                else chips.Set(HudChip.Crew, crew, Paper);
            }
            int frames = showPerformance ? Mathf.RoundToInt(fps) : -1;
            if (frames != framesSeen || translated)
            {
                framesSeen = frames;
                if (frames < 0) chips.Hide(HudChip.Frames);
                else chips.Set(HudChip.Frames, Localization.Format("hud.fps", fps), UiKit.Muted);
            }
        }

        // ------------------------------------------------------------------ backpack bar, vehicle card, movement

        private int packSeen = int.MinValue, toolSeen = int.MinValue;
        private string toolText, loadText;

        private void RefreshPack(HarvestInventory pack, EarthFreight cargo)
        {
            const long unit = HarvestInventory.CubicMetre;
            var equipment = mining.Equipment;
            var entry = equipment.Current;
            int tool = unchecked((((equipment.Slot * 31 + ToolSignature()) * 31 + Mathf.RoundToInt(mining.ToolHeat * 100)) * 31 +
                (mining.ToolOverheated ? 1 : 0)) * 31 + Mathf.RoundToInt(mining.ToolReadyIn) + equipment.EntriesRevision * 7919 + Localization.Revision * 104729);
            if (tool != toolSeen)
            {
                toolSeen = tool;
                toolText = entry.Kind == HotbarKind.Tool ? ToolStatus() : HotbarView.CaptionOf(entry);
            }
            var riding = mining.Riding;
            var driver = riding != null ? mining.Vehicles.Driver(riding.Value) : null;
            if (driver != null)
            {
                // Driving a heavy vehicle: the bar is its cargo hold (the maw of the leviathan counts what it sent up).
                if (driver.Spec.OrbitSuction)
                {
                    packBar.Show(1, UiKit.Cyan);
                    packBar.Texts(toolText, Localization.Format("leviathan.swallowed", driver.SwallowedTotal / unit), Paper);
                }
                else
                {
                    var hold = driver.Cargo;
                    packBar.Show(hold.Capacity > 0 ? (float)hold.Amount / hold.Capacity : 0, driver.Full ? (Color32)UiKit.Selection : (Color32)UiKit.Orange);
                    packBar.Texts(toolText, Localization.Format(driver.Full ? "heavy.cargoFull" : "heavy.cargo", hold.Amount / unit, hold.Capacity / unit),
                        driver.Full ? (Color32)UiKit.Selection : Paper);
                }
                packSeen = int.MinValue;
                return;
            }
            int signature = unchecked(pack.Revision * 31 + Localization.Revision);
            if (signature != packSeen)
            {
                packSeen = signature;
                long baseLoad = pack.Amount - pack.OreInReserve;
                loadText = pack.OreReserve > 0
                    ? Localization.Format("hud.packLoad", baseLoad / unit, UiText.PackCapacity(pack)) + "  ·  " +
                      Localization.Format("hud.oreCompartment", pack.OreInReserve / unit, pack.OreReserve / unit)
                    : Localization.Format("hud.packLoad", pack.Amount / unit, UiText.PackCapacity(pack));
                if (pack.Free < unit) loadText = Localization.Format("hud.packFull", loadText);
                packBar.Show(pack, cargo.Program);
            }
            float fill = pack.Capacity > 0 ? (float)pack.Amount / pack.Capacity : 0;
            packBar.Texts(toolText, loadText, pack.Free < unit ? (Color32)UiKit.Pink : fill >= .9f ? (Color32)UiKit.Selection : Paper);
        }

        private readonly System.Text.StringBuilder vehicleBuilder = new System.Text.StringBuilder(192);
        private string vehicleShown;
        private int hoverSeen = int.MinValue;
        private static readonly string[] dockCardKeys = { null, "dock.card.1", "dock.card.2", "dock.card.3", "dock.card.4", "dock.card.5" };

        /// <summary>The vehicle card: name, and for heavy vehicles mode, pattern and what the machine reports.</summary>
        private void RefreshVehicle()
        {
            var riding = mining.Riding;
            bool show = riding != null;
            if (vehicleCard.gameObject.activeSelf != show) vehicleCard.gameObject.SetActive(show);
            ores.Lift = show ? vehicleCard.sizeDelta.y + 6 : 0;
            if (!show) { vehicleShown = null; hoverSeen = int.MinValue; return; }
            var driver = mining.Vehicles.Driver(riding.Value);
            var hold = driver == null ? mining.Vehicles.Cargo(riding.Value) : null;
            var docking = mining.Buildings ? mining.Buildings.DockingOf(riding.Value) : global::PlanetHarvest.Buildings.DockActivity.Idle;
            if (driver == null)
            {
                // Hover vehicles: the card only changes with the hold and with what a dock does, so it is only written then.
                int seen = unchecked((((int)riding.Value * 31 + (hold != null ? hold.Revision : -1)) * 31 + (int)docking) * 31 + Localization.Revision);
                if (seen == hoverSeen && vehicleShown != null) return;
                hoverSeen = seen;
            }
            var text = vehicleBuilder;
            text.Length = 0;
            text.Append("<b>").Append(Localization.Data(global::PlanetHarvest.Vehicles.VehicleBay.Spec(riding.Value).Name)).Append("</b>");
            if (hold != null && hold.Capacity > 0)
                text.Append('\n').Append(UiKit.MutedTag).Append(Localization.Format("heavy.cargo", hold.Amount / HarvestInventory.CubicMetre,
                    hold.Capacity / HarvestInventory.CubicMetre)).Append(UiKit.EndTag);
            if (docking != global::PlanetHarvest.Buildings.DockActivity.Idle)
            {
                // What the cargo dock under the vehicle does: the driver sees it without getting off.
                bool waits = docking == global::PlanetHarvest.Buildings.DockActivity.Blocked || docking == global::PlanetHarvest.Buildings.DockActivity.Paused;
                text.Append('\n').Append(waits ? UiKit.WarnTag : UiKit.MutedTag).Append(Localization.Text(dockCardKeys[(int)docking])).Append(UiKit.EndTag);
            }
            if (driver != null)
            {
                string mode = Localization.Text(driver.StateKey);
                string pattern = Localization.Text(driver.PatternNameKey);
                text.Append('\n').Append(UiKit.MutedTag).Append(driver.Spec.Dig switch
                {
                    global::PlanetHarvest.Vehicles.VehicleDig.Maw => Localization.Format("heavy.statusSwim", mode, pattern, driver.SwimDepth),
                    global::PlanetHarvest.Vehicles.VehicleDig.Tunnel => Localization.Format("heavy.statusDrill", mode, pattern, driver.ShownPitch),
                    global::PlanetHarvest.Vehicles.VehicleDig.Strip => Localization.Format("heavy.statusStrip", mode, pattern, driver.CutHeight, driver.FloorDepth),
                    _ => Localization.Format("heavy.statusCrawler", mode, pattern)
                }).Append(UiKit.EndTag);
                string extra = HeavyExtra(driver);
                if (extra != null) text.Append('\n').Append(UiKit.WarnTag).Append(extra).Append(UiKit.EndTag);
            }
            // Compared before it is written: the card text only changes when the machine does something else.
            if (vehicleShown != null && vehicleShown.Length == text.Length && Same(vehicleShown, text)) return;
            vehicleShown = text.ToString();
            vehicleText.text = vehicleShown;
        }

        private static bool Same(string shown, System.Text.StringBuilder text)
        {
            for (int i = 0; i < shown.Length; i++) if (shown[i] != text[i]) return false;
            return true;
        }

        private int moveSeen2 = int.MinValue;

        /// <summary>Thruster fuel ring and dash pips at the crosshair, only while one of them is not full.</summary>
        private void RefreshMove()
        {
            if (runner == null) return;
            bool thrust = runner.ThrustLevel > 0 && runner.ThrustFuel < .995f && mining.Riding == null;
            var host = thrustRing.transform.parent.gameObject;
            if (host.activeSelf != thrust) host.SetActive(thrust);
            if (thrust)
            {
                thrustRing.Shape.color = runner.ThrustFuel < .25f ? (Color32)UiKit.Selection : (Color32)UiKit.Cyan;
                thrustRing.Set(runner.ThrustFuel);
            }
            int max = runner.DashLevel > 0 ? Mathf.Min(MaxDashPips, runner.DashMaxCharges) : 0;
            int charges = max > 0 ? Mathf.Min(max, runner.DashCharges) : 0;
            bool dash = max > 0 && charges < max && mining.Riding == null;
            if (dashRow.gameObject.activeSelf != dash) dashRow.gameObject.SetActive(dash);
            int state = max * 8 + charges;
            if (!dash || state == moveSeen2) return;
            moveSeen2 = state;
            for (int i = 0; i < dashPips.Length; i++) dashPips[i].gameObject.SetActive(i < max);
            ScreenKit.SetPips(dashPips, charges);
            dashRow.anchoredPosition = new Vector2(-(max * 14 - 4) * .5f + 20, -34);
        }

        // ------------------------------------------------------------------ key list, aim card and context line

        private readonly List<GuideAction> guideActions = new List<GuideAction>(32);
        private readonly List<GuideRow> guideRows = new List<GuideRow>(32);
        private int guideSeen = int.MinValue;

        /// <summary>
        /// What the player can do now: fills the key list (bottom right), the aim card (beside the crosshair) and the
        /// context line (above the backpack bar). Rebuilt only when the situation, the language or the bound keys change.
        /// </summary>
        private void RefreshGuide(EarthFreight cargo, HarvestInventory pack)
        {
            const long unit = HarvestInventory.CubicMetre;
            var planner = mining.Planner;
            var fun = mining.Fun ? mining.Fun.State : GuideFun.None;
            int mode = planner && planner.Active != BuildChoice.None ? 1 : mining.Demolishing ? 2 : mining.Linking ? 3
                : mining.Riding != null ? 5 : mining.LogisticsMode ? 4 : fun != GuideFun.None ? 6 : 0;
            int signature = unchecked((Localization.Revision * 31 + InputHints.Revision) * 31 + mode * 7 + (expanded ? 3 : 0));
            switch (mode)
            {
                case 1: signature = unchecked(signature * 31 + planner.TextSignature); break;
                case 2: signature = unchecked(signature * 31 + mining.DemolishRevision); break;
                case 3:
                    // Sources go out of reach by themselves: read again twice a second.
                    signature = unchecked((signature * 31 + mining.LinkRevision) * 31 +
                        (mining.Beams ? mining.Beams.LayoutRevision : 0) * 7 + (int)(Time.unscaledTime * 2));
                    break;
                case 4: signature = unchecked(signature * 31 + mining.LogisticsStatus.Revision); break;
                case 5:
                    var ridden = mining.Vehicles.Driver(mining.Riding.Value);
                    signature = unchecked(signature * 31 + (int)mining.Riding.Value * 17 + (ridden != null ? ridden.HintKey.GetHashCode() : 0));
                    break;
                case 6: signature = unchecked(signature * 31 + (int)fun); break;
                default:
                    // The time of a first look runs out by itself: the signature changes once when it does.
                    signature = unchecked((signature * 31 + FootSignature(cargo, pack)) * 31 + (firstLook.Running(Time.unscaledTime) ? 1 : 0));
                    break;
            }
            if (signature == guideSeen) return;
            guideSeen = signature;
            string info = null, plain = null;
            switch (mode)
            {
                case 1:
                    // Build preview: what is placed and why it is red (or that it is clear); the controls go to the key list.
                    info = planner.Title + "  ·  " + (planner.HasTarget && planner.Preview.Valid ? UiKit.GoodTag : UiKit.BadTag) + planner.Status + UiKit.EndTag;
                    ActionGuide.Parse(planner.Hint, guideRows, out plain);
                    break;
                case 2:
                    info = DemolishHud.Body(mining.DemolishAim);
                    ActionGuide.Parse(DemolishHud.KeyLine(), guideRows, out plain);
                    break;
                case 3:
                    info = LinkHud.Body(mining);
                    ActionGuide.Parse(LinkHud.KeyLine(), guideRows, out plain);
                    break;
                case 4:
                    var stats = mining.LogisticsStatus;
                    info = Localization.Format("logistics.hud", stats.Count, stats.Networks.Count, stats.Problems.Count + stats.MoreProblems);
                    ActionGuide.Parse(Localization.Text("logistics.hudKeys"), guideRows, out plain);
                    break;
                case 5:
                    var driver = mining.Vehicles.Driver(mining.Riding.Value);
                    if (driver != null) ActionGuide.Parse(Localization.Text(driver.HintKey), guideRows, out plain);
                    else
                    {
                        ActionGuide.Riding(null, guideActions, global::PlanetHarvest.Vehicles.HoldAccess.Open(mining.Riding.Value));
                        ActionGuide.Resolve(guideActions, guideRows);
                    }
                    break;
                case 6:
                    // Emote, seat or game table: the few keys that count there.
                    ActionGuide.Fun(fun, guideActions);
                    ActionGuide.Resolve(guideActions, guideRows);
                    break;
                default:
                    var context = FootContext(cargo, pack);
                    ActionGuide.OnFoot(context, guideActions);
                    ActionGuide.Resolve(guideActions, guideRows);
                    info = FootInfo(context, cargo, pack);
                    // Not under the unfolded key list: a first look must not run out unseen.
                    if (!expanded) ShowAim(context, cargo, pack);
                    break;
            }
            if (mode != 0 || expanded)
            {
                aim.Hide();
                look.Hide();
            }
            if (plain != null) info = info == null ? plain : info + "\n<size=90%>" + UiKit.MutedTag + plain + UiKit.EndTag + "</size>";
            bool hasInfo = !string.IsNullOrEmpty(info);
            if (infoBox.gameObject.activeSelf != hasInfo) infoBox.gameObject.SetActive(hasInfo);
            if (hasInfo && hint.text != info) hint.text = info;
            // Modes bring their whole key line; on foot the list shows the nearest actions until it is expanded.
            actions.Show(guideRows, expanded, mode == 0 ? GuideTier.Common : GuideTier.More, mode == 0 ? ActionGuide.CompactRows : 10,
                Localization.Text("guide.allKeys"));
        }

        /// <summary>Changes whenever the on-foot key list, the aim card or the context line must be rebuilt. No allocation.</summary>
        private int FootSignature(EarthFreight cargo, HarvestInventory pack)
        {
            const long unit = HarvestInventory.CubicMetre;
            unchecked
            {
                int hash = mining.Equipment.Slot;
                hash = hash * 31 + (int)mining.Target;
                hash = hash * 31 + (mining.Bin ? (int)mining.Bin.Material + 1 : 0);
                hash = hash * 31 + (mining.AtWorkshop ? 1 : 0) + (mining.AtPad ? 2 : 0) + (mining.NearVehicle != null ? 4 + (int)mining.NearVehicle.Value * 8 : 0) +
                    mining.AtLift * 512 + (mining.AtTerminal ? 2048 : 0) + (mining.AtIntake ? 4096 : 0) + (mining.AimingAtPlant ? 8192 : 0) +
                    (mining.ToolBusy ? 16384 : 0) + (int)mining.Location * 32768;
                if (mining.AimingAtPlant) hash = hash * 31 + mining.AimedPlant.Id.GetHashCode() * 32 + (int)(mining.PlantProgress * 20);
                hash = hash * 31 + pack.Revision;
                hash = hash * 31 + cargo.Revision;
                hash = hash * 31 + (int)mining.Equipment.Tools.Active;
                hash = hash * 31 + mining.Equipment.Upgrades.Revision;
                hash = hash * 31 + mining.Equipment.EntriesRevision;
                hash = hash * 31 + AimSignature(mining.AtHopper ? -2 - (mining.AimedHopper != null ? mining.AimedHopper.Chain.Revision * 64 + mining.AimedHopper.Port : 0) : -1);
                hash = hash * 31 + ToolSignature();
                hash = hash * 31 + SiteSignature();
                hash = hash * 31 + (mining.AimedFind < 0 ? -1 : mining.AimedFind * 2 + (mining.Finds.IsDiscovered(mining.AimedFind) ? 1 : 0));
                hash = hash * 31 + (int)(pack.Amount / unit);
                // Which desk or mount is looked at, and for a mount what it offers now: card and key change from one
                // mount to the next without the look ever leaving the wall.
                var spot = mining.Spot;
                // A crew member in reach, a raised hand, free seats and the score of a table change card and key.
                if (mining.Fun) hash = hash * 31 + mining.Fun.GuideSignature;
                if (spot) hash = hash * 31 + (int)spot.Desk * 64 + spot.Place + 1;
                if (IsMount(spot)) hash = hash * 31 + MountOffer(spot).Signature();
                if (mining.Location == Station.CrewLocation.Station && mining.Hub)
                    hash = hash * 31 + mining.Hub.ArcadeAt(mining.Hub.ToLocal(mining.transform.position)) * 2 + (mining.AtWardrobe ? 1 : 0);
                if (mining.AtShutterSwitch) hash = hash * 31 + 1 + (mining.Hub.ShuttersShut ? 2 : 0) + (mining.Hub.ShuttersBusy ? 4 : 0);
                return hash;
            }
        }

        /// <summary>Excavation site under the crosshair: which one, its whole percent, counted or not, finished or not.</summary>
        private int SiteSignature()
        {
            int site = mining.AimedSite;
            if (site < 0 || mining.Digs == null) return -1;
            return site * 1024 + SitePercent(site) + (mining.Digs.IsDone(site) ? 512 : 0);
        }

        /// <summary>Dug share in whole percent, −1 while the cells of the site are still being counted.</summary>
        private int SitePercent(int site) => mining.Digs.IsKnown(site) ? Mathf.FloorToInt(mining.Digs.Progress(site) * 100) : -1;

        /// <summary>The device under the crosshair, if any (robot, building, chain mast, hopper).</summary>
        private bool AimedDevice(out DeviceTarget target)
        {
            if (mining.AimedMachine is Machines.MiningRobot robot) { target = DeviceTarget.Robot(mining.AimedFleet, robot.Id); return true; }
            if (mining.Buildings && mining.Buildings.Aimed > 0) { target = DeviceTarget.Building(mining.Buildings.Aimed); return true; }
            if (mining.AimedCapsule < 0 && mining.AimedMast != null && mining.AimedMastNode >= 0) { target = DeviceTarget.Of(mining.AimedMast, mining.AimedMastNode); return true; }
            target = default;
            return false;
        }

        /// <summary>The piece of furniture under the crosshair (#545): no device, it has no window.</summary>
        private bool AimedFurniture(out Buildings.Building furniture)
        {
            furniture = mining.Buildings && mining.Buildings.Aimed > 0 && mining.AimedMachine == null ? mining.Buildings.Ledger.Find(mining.Buildings.Aimed) : null;
            if (furniture != null && Fun.Furnishings.Is(furniture.Kind)) return true;
            furniture = null;
            return false;
        }

        private GuideContext FootContext(EarthFreight cargo, HarvestInventory pack)
        {
            const long unit = HarvestInventory.CubicMetre;
            var equipment = mining.Equipment;
            var tools = equipment.Tools;
            var skills = equipment.Upgrades.Skills;
            bool onPlanet = mining.Location == Station.CrewLocation.Planet;
            var context = new GuideContext
            {
                OnPlanet = onPlanet,
                AimsRock = mining.Target != MaterialId.None,
                AimsHeart = mining.Target == MaterialId.PlanetHeart,
                AimsPlant = mining.AimingAtPlant,
                TargetLocked = mining.TargetLocked, TargetWaterLocked = mining.TargetWaterLocked,
                TargetName = mining.Target != MaterialId.None ? mining.Target.Name() : null,
                PackFull = pack.Free < unit,
                ToolBusy = mining.ToolBusy,
                Scanner = mining.ScannerUnlocked,
                Sonar = skills.BearingLevel > 0 || skills.Sonar,
                Collector = mining.Vehicles && mining.Vehicles.OwnsCollector,
                Beams = mining.Beams != null && mining.Beams.Unlocked,
                Robots = mining.FleetOf(RobotFleet.Precision) is Machines.MiningRobotFleet precise && precise.Unlocked,
                GiantRobots = mining.FleetOf(RobotFleet.Giant) is Machines.MiningRobotFleet giant && giant.Unlocked,
                Removable = (mining.Buildings && mining.Buildings.Ledger.Count > 0) || (mining.Beams != null && mining.Beams.Lines.Count > 0),
                Skills = true,
                Dynamite = equipment.Consumables.Has(ConsumableKind.Dynamite),
                Dash = runner && runner.DashLevel > 0,
                Thrust = runner && runner.ThrustLevel > 0,
                ClimbOut = runner && (runner.Climbing || ((pack.Free < unit || runner.Pitch < -20) && runner.FacesHighRock))
            };
            if (mining.AimedSite >= 0 && mining.Digs != null)
            {
                context.SiteName = SiteText.Name(mining.Digs, mining.AimedSite);
                context.SitePercent = SitePercent(mining.AimedSite);
                context.SiteDone = mining.Digs.IsDone(mining.AimedSite);
            }
            if (mining.AimedFind >= 0)
            {
                string model = mining.Finds.PlaceOf(mining.AimedFind).Model;
                context.FindKnown = mining.Finds.IsDiscovered(mining.AimedFind);
                context.FindName = context.FindKnown ? FindText.Name(model) : Localization.Text("find.unknown");
                context.FindText = context.FindKnown ? FindText.About(model) : Localization.Text("find.unknownHint");
            }
            var entry = equipment.Current;
            switch (entry.Kind)
            {
                case HotbarKind.Tool:
                    var input = HandToolCatalog.Input(tools.Active);
                    context.Hand = GuideHand.Tool;
                    context.HoldToUse = input == ToolInput.Continuous || input == ToolInput.Charge;
                    context.ToolOptions = HandToolCatalog.Options(tools.Active, tools.Level(tools.Active));
                    context.HandName = MiningTools.Spec(tools.Active).Name;
                    break;
                case HotbarKind.Scanner:
                    context.Hand = GuideHand.Scanner;
                    context.ScannerFilter = tools.ScannerLevel >= Progression.ResidueScanner.FilterLevel;
                    break;
                case HotbarKind.Consumable:
                    context.Hand = GuideHand.Consumable;
                    context.HandName = HotbarView.CaptionOf(entry);
                    break;
                case HotbarKind.BuildTool: context.Hand = GuideHand.BuildPlan; break;
                case HotbarKind.Pin:
                    context.Hand = GuideHand.Pin;
                    context.HandName = HotbarView.CaptionOf(entry);
                    break;
                default: context.Hand = GuideHand.Empty; break;
            }
            // The same order in which the interact key is spent (EarthMining.Update).
            var fun = mining.Fun;
            if (fun && fun.AimedMate >= 0)
            {
                // A crew member in reach of the hand: a raised hand is met, anybody else is nudged (#544).
                context.Spot = fun.MateHandUp ? GuideSpot.HighFive : GuideSpot.Mate;
                context.SpotName = mining.Crew.NameOf(fun.AimedMate);
            }
            else if (AimedFurniture(out var furniture))
            {
                // Furniture has no window (#545): the key sits down or starts a game, on a plant it does nothing.
                if (Fun.Furnishings.Seats(furniture.Kind) > 0)
                {
                    context.Spot = GuideSpot.Seat;
                    if (fun.FreeSeats(furniture) == 0) { context.SpotBlocked = true; context.SpotReason = "guide.spot.seatFull"; }
                }
                else if (Fun.Furnishings.IsTable(furniture.Kind)) context.Spot = GuideSpot.Table;
            }
            else if (AimedDevice(out _)) context.Spot = GuideSpot.Device;
            else if (mining.AimedCapsule >= 0)
            {
                context.Spot = GuideSpot.Capsule;
                context.SpotAmount = mining.AimedCapsuleAmount / unit;
                if (pack.Free < unit) { context.SpotBlocked = true; context.SpotReason = "guide.reason.packFull"; }
            }
            else if (mining.AtPad) context.Spot = onPlanet ? GuideSpot.PadDestinations : GuideSpot.PadToPlanet;
            else if (mining.NearVehicle != null)
            {
                context.Spot = GuideSpot.Vehicle;
                context.SpotName = Localization.Data(global::PlanetHarvest.Vehicles.VehicleBay.Spec(mining.NearVehicle.Value).Name);
                context.SpotHold = global::PlanetHarvest.Vehicles.HoldAccess.Open(mining.NearVehicle.Value);
            }
            else if (mining.AtLift != 0) context.Spot = mining.AtLift == 1 ? GuideSpot.LiftToRim : GuideSpot.LiftToDeck;
            else if (mining.AtShutterSwitch)
            {
                context.Spot = GuideSpot.Shutters;
                context.SpotVerb = mining.Hub.ShuttersShut ? "guide.shuttersOpen" : "guide.shuttersShut";
                if (mining.Hub.ShuttersBusy) { context.SpotBlocked = true; context.SpotReason = "guide.reason.shuttersMove"; }
            }
            else if (mining.AtWorkshop && IsMount(mining.Spot))
            {
                // A mount of the tool wall: the key buys or equips what hangs there (#524).
                var offer = MountOffer(mining.Spot);
                context.Spot = GuideSpot.Mount;
                context.SpotVerb = offer.VerbKey();
                context.SpotAmount = offer.Amount;
                if (!offer.Possible) { context.SpotBlocked = true; context.SpotReason = offer.ReasonKey(); }
            }
            else if (mining.AtWorkshop) context.Spot = GuideSpot.Bank;
            else if (mining.AtHopper && mining.AimedHopper != null) context.Spot = GuideSpot.Device;
            else if (mining.AtIntake)
            {
                context.Spot = GuideSpot.Intake;
                context.SpotAmount = pack.Amount / unit;
                if (pack.Amount < unit) { context.SpotBlocked = true; context.SpotReason = "guide.reason.packEmpty"; }
            }
            else if (mining.AtTerminal) context.Spot = GuideSpot.Terminal;
            else if (mining.AtConsole)
            {
                context.Spot = GuideSpot.Fire;
                var fire = mining.Elevator.PlatformAlarm ? FireCheck.Held : cargo.CheckFire();
                if (fire != FireCheck.Ready) { context.SpotBlocked = true; context.SpotReason = EarthMining.FireKey(fire); }
            }
            else if (mining.Bin)
            {
                context.Spot = GuideSpot.Bin;
                context.SpotName = mining.Bin.Material.Name();
                if (pack.AmountOf(mining.Bin.Material) <= 0) { context.SpotBlocked = true; context.SpotReason = "guide.reason.nothingToLoad"; }
                else if (cargo.NeededForContract(mining.Bin.Material) <= 0) { context.SpotBlocked = true; context.SpotReason = "guide.reason.binFull"; }
            }
            else if (!onPlanet && mining.Hub && mining.Hub.ArcadeAt(mining.Hub.ToLocal(mining.transform.position)) != 0)
                context.Spot = GuideSpot.Arcade;
            else if (mining.AtWardrobe) context.Spot = GuideSpot.Wardrobe;
            return context;
        }

        /// <summary>The context line on foot: what the key list cannot say in two words (where to unload, the aimed chain).</summary>
        private string FootInfo(in GuideContext context, EarthFreight cargo, HarvestInventory pack)
        {
            const long unit = HarvestInventory.CubicMetre;
            if (context.Spot == GuideSpot.Device && (mining.AtHopper || mining.AimedMast != null)) return ChainLine();
            if (context.Spot != GuideSpot.None) return null;
            if (context.Hand == GuideHand.Consumable && context.OnPlanet)
                return Localization.Format("guide.dynamiteInfo", mining.Equipment.Current.Count, mining.Equipment.Consumables.BlastRadius.ToString("0.#"));
            if (context.PackFull && context.ClimbOut && context.OnPlanet)
                return Localization.Format("hint.climbOut", InputHints.Key(ActionGuide.Jump));
            if (context.PackFull) return Localization.Text("hint.packFullUnload");
            if (pack.Amount >= unit && context.OnPlanet &&
                Vector3.Distance(mining.transform.position, mining.Elevator.transform.position) < mining.Elevator.PlatformRadius + 4)
                return Localization.Text("hint.goIntake");
            if (context.AimsRock && context.Hand != GuideHand.Tool && !context.AimsHeart) return Localization.Text("hint.equipTool");
            if (!context.OnPlanet) return Localization.Text("teleport.aboard");
            return null;
        }

        /// <summary>
        /// Rock in front of the player: a material seen for the first time introduces itself on the aim card for a few
        /// seconds, a known one stands in the look line. Both turn pink with what it needs while the tool in hand cannot
        /// cut it.
        /// </summary>
        private void ShowRock(in GuideContext context, EarthFreight cargo, HarvestInventory pack, bool cardFree = true)
        {
            var material = mining.Target;
            string hardness = Localization.Format("guide.hardness", mining.TargetHardness);
            string needs = !context.TargetLocked ? null : mining.TargetWaterLocked ? Localization.Text("hud.waterLocked") : !mining.TargetNeedsKnown ? Localization.Text("hud.toolNeedsNothing")
                : Localization.Format("hud.toolNeeds", MiningTools.Spec(mining.TargetNeeds).Name, mining.TargetNeedsStage);
            bool owned = pack.AmountOf(material) > 0 || cargo.Delivered(material) > 0;
            if (cardFree && firstLook.Card(material, owned, Time.unscaledTime))
            {
                string layer = Localization.Text("stratum." + (int)mining.TargetStratum);
                aim.Show(context.TargetName, hardness, needs == null ? layer : layer + "  ·  " + needs,
                    needs != null ? UiKit.Pink : UiKit.Muted, false, -1, null, null, needs == null);
                look.Hide();
                return;
            }
            if (cardFree) aim.Hide();
            look.Show(material, context.TargetName, hardness, needs);
        }

        /// <summary>"Dig: Lighthouse 43 %" beside the crosshair; the material keeps its look line below.</summary>
        private void ShowSite(in GuideContext context)
        {
            if (context.SiteDone)
            {
                aim.Show(context.SiteName, null, Localization.Text("site.done"), UiKit.Mint, false, -1, null, null, true);
                return;
            }
            bool counted = context.SitePercent >= 0;
            aim.Show(Localization.Format("site.dig", context.SiteName), counted ? Localization.Format("site.percent", context.SitePercent) : null,
                Localization.Text(counted ? "site.digHint" : "site.counting"), UiKit.Muted, false, counted ? context.SitePercent / 100f : -1, null, null, true);
        }

        /// <summary>
        /// The aim card on foot: the device, container, capsule or vehicle in front of the player. Rock goes to
        /// <see cref="ShowRock"/>, except the planet heart, which always keeps its card.
        /// </summary>
        private void ShowAim(in GuideContext context, EarthFreight cargo, HarvestInventory pack)
        {
            const long unit = HarvestInventory.CubicMetre;
            bool rock = context.AimsRock && context.OnPlanet;
            if (ActionGuide.ShowsSite(context))
            {
                if (rock) ShowRock(context, cargo, pack, false);
                else look.Hide();
                ShowSite(context);
                return;
            }
            if (ActionGuide.ShowsFind(context))
            {
                if (rock) ShowRock(context, cargo, pack, false);
                else look.Hide();
                aim.Show(context.FindName, null, context.FindText, context.FindKnown ? UiKit.Cyan : UiKit.Muted, false, -1, null, null, true);
                return;
            }
            if (rock && context.Spot == GuideSpot.None && !context.AimsPlant && !context.AimsHeart)
            {
                ShowRock(context, cargo, pack);
                return;
            }
            look.Hide();
            string key = InputHints.Key(ActionGuide.Interact);
            bool free = !context.SpotBlocked;
            if (context.Spot == GuideSpot.None && AimedFurniture(out var decor))
            {
                // Furniture without a use: its name and what it is for, no key.
                aim.Show(Localization.Text(decor.Entry.NameKey), null,
                    Localization.Text(Fun.Furnishings.IsTrampoline(decor.Kind) ? "guide.spot.trampoline" : decor.Entry.PurposeKey), UiKit.Muted, false, -1, null, null, false);
                return;
            }
            switch (context.Spot)
            {
                case GuideSpot.Seat:
                {
                    AimedFurniture(out var seat);
                    int seats = Fun.Furnishings.Seats(seat.Kind), open = mining.Fun.FreeSeats(seat);
                    aim.Show(Localization.Text(seat.Entry.NameKey), null,
                        free ? Localization.Format("guide.spot.seatFree", open, seats) : Localization.Text("guide.spot.seatFull"),
                        free ? (Color32)UiKit.Muted : (Color32)UiKit.Selection, false, -1, key, Localization.Text("guide.sit"), free);
                    return;
                }
                case GuideSpot.Table:
                {
                    AimedFurniture(out var board);
                    var table = mining.Fun.Tables.Of(board);
                    bool running = table != null && table.Manned && !table.Game.Over;
                    aim.Show(Localization.Text(board.Entry.NameKey), null, running
                            ? Localization.Format("guide.spot.tableRunning", table.Game.ScoreA, table.Game.ScoreB)
                            : Localization.Format("guide.spot.tableFree", Fun.AirHockeyRules.WinScore),
                        running ? (Color32)UiKit.Mint : (Color32)UiKit.Muted, false, -1, key, Localization.Text("guide.playTable"), true);
                    return;
                }
                case GuideSpot.Mate:
                    aim.Show(context.SpotName, null, Localization.Text("guide.spot.mate"), UiKit.Muted, false, -1, key,
                        Localization.Format("guide.nudge", context.SpotName), true);
                    return;
                case GuideSpot.HighFive:
                    aim.Show(context.SpotName, null, Localization.Text("guide.spot.handUp"), UiKit.Mint, false, -1, key,
                        Localization.Text("guide.highFive"), true);
                    return;
                case GuideSpot.Device:
                {
                    DeviceTarget target;
                    if (!AimedDevice(out target)) target = DeviceTarget.Of(mining.AimedHopper, 0);
                    var status = mining.DeviceStatus(target);
                    float fill = -1;
                    if (target.Kind == DeviceKind.Building)
                    {
                        var device = mining.Buildings.Hint(target.Id);
                        if (device.Capacity > 0) fill = (float)device.Stored / device.Capacity;
                    }
                    else if (target.Kind == DeviceKind.Robot && mining.AimedMachine is Machines.MiningRobot robot && robot.Hopper.Capacity > 0)
                        fill = (float)robot.Hopper.Amount / robot.Hopper.Capacity;
                    aim.Show(DeviceText.Name(mining, target), DeviceText.Level(mining, target), DeviceText.Status(status), DeviceText.Tone(status.Tone),
                        status.Tone == Buildings.SheetTone.Stopped, fill, key, Localization.Text("guide.open"), true);
                    return;
                }
                case GuideSpot.Capsule:
                    aim.Show(Localization.Format("capsule.name", context.SpotAmount), null,
                        free ? Localization.Format("guide.packFree", pack.Free / unit) : Localization.Text("guide.reason.packFull"),
                        free ? (Color32)UiKit.Muted : (Color32)UiKit.Selection, false, -1, key, Localization.Format("guide.take", context.SpotAmount), free);
                    return;
                case GuideSpot.PadDestinations:
                    aim.Show(Localization.Text("teleport.basePad"), null, Localization.Text("guide.spot.padPlanet"), UiKit.Muted, false, -1, key,
                        Localization.Text("guide.destinations"), true);
                    return;
                case GuideSpot.PadToPlanet:
                    aim.Show(Localization.Text("teleport.basePad"), null, Localization.Text("guide.spot.padStation"), UiKit.Muted, false, -1, key,
                        Localization.Text("guide.toPlanet"), true);
                    return;
                case GuideSpot.Vehicle:
                    aim.Show(context.SpotName, null, Localization.Text("guide.spot.vehicle"), UiKit.Muted, false, -1, key,
                        Localization.Format("guide.ride", context.SpotName), true);
                    return;
                case GuideSpot.LiftToRim:
                case GuideSpot.LiftToDeck:
                    aim.Show(Localization.Text("guide.spot.lift"), null, Localization.Text("guide.spot.liftInfo"), UiKit.Muted, false, -1, key,
                        Localization.Text(context.Spot == GuideSpot.LiftToRim ? "guide.liftRim" : "guide.liftDeck"), true);
                    return;
                case GuideSpot.Bank:
                case GuideSpot.Mount:
                    DeskCard();
                    aim.Show(cardTitle, null, cardInfo, cardTone, false, -1, key, cardVerb, cardPossible);
                    return;
                case GuideSpot.Intake:
                    aim.Show(Localization.Text("guide.spot.intake"), null,
                        free ? Localization.Format("hud.packLoad", pack.Amount / unit, UiText.PackCapacity(pack)) : Localization.Text("guide.reason.packEmpty"),
                        free ? (Color32)UiKit.Mint : (Color32)UiKit.Muted, false, pack.Capacity > 0 ? (float)pack.Amount / pack.Capacity : 0, key,
                        Localization.Format("guide.hold", Localization.Format("guide.unload", context.SpotAmount)), free);
                    return;
                case GuideSpot.Terminal:
                    aim.Show(Localization.Text("guide.spot.terminal"), null, Localization.Text("guide.spot.terminalInfo"), UiKit.Muted, false, -1, key,
                        Localization.Text("guide.open"), true);
                    return;
                case GuideSpot.Fire:
                {
                    var stage = cargo.Contracts.Current;
                    aim.Show(Localization.Text("guide.spot.console"), null, Localization.Text(free ? "fire.ready" : context.SpotReason),
                        free ? (Color32)UiKit.Mint : (Color32)UiKit.Selection, false,
                        stage != null && stage.RequiredVolume > 0 ? (float)cargo.StageProgressTotal / stage.RequiredVolume : 0, key,
                        Localization.Format("guide.hold", Localization.Text("guide.fire")), free);
                    return;
                }
                case GuideSpot.Bin:
                {
                    long load = cargo.StageLoad(mining.Bin.Material), size = cargo.StageCapacity(mining.Bin.Material);
                    aim.Show(Localization.Format("guide.spot.bin", context.SpotName), null,
                        Localization.Format("device.fill", load / unit, (size + unit - 1) / unit) +
                        (free ? string.Empty : "  ·  " + Localization.Text(context.SpotReason)),
                        free ? (Color32)UiKit.Muted : (Color32)UiKit.Selection, false, size > 0 ? (float)load / size : 0, key,
                        Localization.Format("guide.binLoad", context.SpotName), free);
                    return;
                }
                case GuideSpot.Arcade:
                    aim.Show(Localization.Text("guide.spot.arcade"), null, Localization.Text("guide.spot.arcadeInfo"), UiKit.Muted, false, -1, key,
                        Localization.Text("guide.arcade"), true);
                    return;
                case GuideSpot.Wardrobe:
                    aim.Show(Localization.Text("guide.spot.wardrobe"), null, Localization.Text("guide.spot.wardrobeInfo"), UiKit.Muted, false, -1, key,
                        Localization.Text("guide.wardrobe"), true);
                    return;
                case GuideSpot.Shutters:
                    aim.Show(Localization.Text("guide.spot.shutters"), null, Localization.Text(free ? "guide.spot.shuttersInfo" : context.SpotReason),
                        free ? (Color32)UiKit.Muted : (Color32)UiKit.Selection, false, -1, key, Localization.Text(context.SpotVerb), free);
                    return;
            }
            if (context.AimsPlant)
            {
                bool room = mining.Inventory.FreeFor(MaterialId.Biomass) > 0;
                int species = mining.AimedPlant.Species;
                aim.Show(Localization.Text(species >= 0 && species < PlantKeys.Length ? PlantKeys[species] : "guide.spot.plant"), null, room
                        ? Localization.Format("guide.spot.plantYield", mining.AimedPlant.Yield) : Localization.Text("guide.spot.plantLost"),
                    room ? (Color32)UiKit.Mint : (Color32)UiKit.Selection, false, mining.PlantProgress, null, null, true);
                return;
            }
            if (rock && context.AimsHeart)
            {
                aim.Show(context.TargetName, null, Localization.Text("hint.planetHeart"), UiKit.Pink, false, -1, null, null, false);
                return;
            }
            aim.Hide();
        }

        /// <summary>The field action that opens the build plan (Player/OpenBuildPanel, V / d-pad up).</summary>
        public const string BuildPlanAction = "Player/OpenBuildPanel";

        // ------------------------------------------------------------------ heavy vehicle (cached line)

        private string heavyExtra;
        private (int bench, int arming, int hard, int pulse, int language) heavySeen = (-1, -1, -1, -1, -1);

        /// <summary>
        /// Second status line of the driven heavy vehicle (#254): progress of a change-over and the bench verdict of the
        /// bucket wheel and "too hard for this stage" (host-side states), the pulse charge of the crawler (the guest
        /// rider counts its own). Null when there is nothing to say; a guest gets the host's one-off messages as toasts.
        /// </summary>
        private string HeavyExtra(global::PlanetHarvest.Vehicles.HeavyVehicleDriver driver)
        {
            bool host = mining.Crew == null || !mining.Crew.IsGuest;
            var spec = driver.Spec;
            int bench = -1, arming = -1, hard = -1, pulse = -1, crater = -1;
            if (host)
            {
                float progress = driver.ModeProgress;
                if (progress > 0) arming = Mathf.RoundToInt(progress * 100);
                else if (spec.Dig == global::PlanetHarvest.Vehicles.VehicleDig.Strip && driver.Mode == global::PlanetHarvest.Vehicles.HeavyMode.Work &&
                    (driver.WorkLevel > 0 || driver.BenchState != global::PlanetHarvest.Vehicles.BenchDecision.Keep))
                    bench = (int)driver.BenchState;
                if (driver.TooHard) hard = driver.HardestRefused;
            }
            if (driver.Charging)
            {
                pulse = Mathf.RoundToInt(driver.ChargeShare * 100);
                crater = Mathf.RoundToInt(driver.PulseRadius * 10);
            }
            if (bench < 0 && arming < 0 && hard < 0 && pulse < 0) return null;
            var seen = (bench, arming, hard, pulse * 1000 + crater, Localization.Revision);
            if (heavyExtra != null && seen == heavySeen) return heavyExtra;
            heavySeen = seen;
            var text = new System.Text.StringBuilder(96);
            if (arming >= 0) text.Append(Localization.Format("heavy.armingProgress", arming / 100f));
            else if (bench >= 0) text.Append(Localization.Text(BenchKey((global::PlanetHarvest.Vehicles.BenchDecision)bench)));
            if (pulse >= 0) Join(text).Append(Localization.Format("heavy.pulseCharge", pulse / 100f, crater / 10f));
            if (hard >= 0) Join(text).Append(Localization.Format("heavy.tooHard", hard));
            heavyExtra = text.ToString();
            return heavyExtra;
        }

        private static System.Text.StringBuilder Join(System.Text.StringBuilder text) => text.Length > 0 ? text.Append("  ·  ") : text;

        private static string BenchKey(global::PlanetHarvest.Vehicles.BenchDecision decision)
        {
            switch (decision)
            {
                case global::PlanetHarvest.Vehicles.BenchDecision.SetFirst: return "bwe.levelSet";
                case global::PlanetHarvest.Vehicles.BenchDecision.Relevel: return "bwe.levelChanged";
                case global::PlanetHarvest.Vehicles.BenchDecision.RefuseNeedsConfirm: return "bwe.needsConfirm";
                case global::PlanetHarvest.Vehicles.BenchDecision.RefuseUneven: return "bwe.uneven";
                default: return "bwe.levelKept";
            }
        }

        /// <summary>
        /// Full-size layer of the HUD with a canvas of its own, for parts that move or fill frame by frame: a change
        /// there batches only this layer again. It draws at its place among its siblings (no sorting of its own) and has no
        /// raycaster, nothing on it can be clicked. The canvas comes after the parent, so it is a nested one from the start.
        /// </summary>
        private static RectTransform Layer(RectTransform root, string name)
        {
            var layer = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            layer.SetParent(root, false);
            layer.gameObject.AddComponent<Canvas>();
            layer.anchorMin = Vector2.zero;
            layer.anchorMax = Vector2.one;
            layer.offsetMin = layer.offsetMax = Vector2.zero;
            return layer;
        }

        private void BuildCompass(RectTransform root)
        {
            compass = HudKit.Rect(root, "Kompass", new Vector2(.5f, 1), new Vector2(0, -12), new Vector2(CompassHalfWidth * 2, 24));
            // The marks move with every turn of the view: only this strip is batched again, not the whole canvas.
            compass.gameObject.AddComponent<Canvas>();
            // The line runs below the letters, never through them; the notch in the middle is the view direction.
            var line = UiKit.Box(compass, 0, 23, CompassHalfWidth * 2, 2, new Color32(244, 240, 226, 130));
            line.name = "Linie";
            var notch = UiKit.Box(compass, CompassHalfWidth - 1.5f, 19, 3, 8, UiKit.Selection);
            notch.name = "Blickmarke";
            for (int i = 0; i < compassMarks.Length; i++)
            {
                bool cardinal = i % 2 == 0;
                var mark = UiKit.Label(compass, font, 0, 0, 40, 20, cardinal ? 16 : 12, i == 0 ? (Color)UiKit.Selection : (Color)Paper,
                    TextRole.Value, cardinal, TextAlignmentOptions.Center);
                UiText.Readable(mark);
                compassMarks[i] = mark;
            }
        }

        /// <summary>Heading on the sphere: north is the planet axis projected into the local horizon.</summary>
        private void UpdateCompass()
        {
            if (!compass || mining == null || mining.Planet == null) return;
            var view = Camera.main;
            if (!view) return;
            Vector3 up = (view.transform.position - mining.Planet.transform.position).normalized;
            Vector3 north = Vector3.ProjectOnPlane(mining.Planet.transform.up, up);
            if (north.sqrMagnitude < 1e-4f) north = Vector3.ProjectOnPlane(mining.Planet.transform.forward, up);
            Vector3 facing = Vector3.ProjectOnPlane(view.transform.forward, up);
            if (facing.sqrMagnitude < 1e-4f) return;
            float heading = Vector3.SignedAngle(north, facing, up);
            for (int i = 0; i < compassMarks.Length; i++)
            {
                float offset = Mathf.DeltaAngle(heading, i * 45f) / 90f * CompassHalfWidth;
                bool shown = Mathf.Abs(offset) < CompassHalfWidth - 12;
                compassMarks[i].gameObject.SetActive(shown);
                if (shown) compassMarks[i].rectTransform.anchoredPosition = new Vector2(CompassHalfWidth + offset - 20, 0);
            }
        }

        private void BuildCrosshair(RectTransform root)
        {
            var centre = new Vector2(.5f, .5f);
            var dot = Mark(root, "Visier", centre, Vector2.zero, new Vector2(4, 4));
            crosshair.Add(dot);
            for (int i = 0; i < 4; i++)
            {
                var mark = Mark(root, "Visierbogen", centre, Vector2.zero, new Vector2(9, 3));
                var dash = mark.rectTransform;
                dash.localRotation = Quaternion.Euler(0, 0, 45 + i * 90);
                dash.anchoredPosition = (Vector2)(dash.localRotation * Vector3.right) * 13;
                dash.localRotation *= Quaternion.Euler(0, 0, 90);
                crosshair.Add(mark);
            }
        }

        // --- Hand tools (Plan 3.3): aimed layer and hardness, locked crosshair, tool status ---

        /// <summary>True while the crosshair shows the "too hard" red (tests).</summary>
        public bool CrosshairLocked => crosshairLocked;

        private void TintCrosshair(bool locked)
        {
            if (locked == crosshairLocked) return;
            crosshairLocked = locked;
            foreach (var part in crosshair) if (part) part.color = locked ? (Color32)UiKit.Pink : Paper;
        }

        /// <summary>
        /// "Basalt · Härte 3 · Eisen", and when the tool in hand cannot cut it "… · benötigt: Laserpickel (Stufe 3)" in red.
        /// </summary>
        public string TargetLine()
        {
            if (mining == null || mining.Target == MaterialId.None) return string.Empty;
            string line = Localization.Format("hud.toolTarget", Localization.Text("stratum." + (int)mining.TargetStratum),
                mining.TargetHardness, mining.Target.Name());
            if (!mining.TargetLocked) return line;
            string needs = mining.TargetWaterLocked ? Localization.Text("hud.waterLocked") : !mining.TargetNeedsKnown ? Localization.Text("hud.toolNeedsNothing")
                : Localization.Format("hud.toolNeeds", MiningTools.Spec(mining.TargetNeeds).Name, mining.TargetNeedsStage);
            return line + "  ·  " + UiKit.BadTag + needs + UiKit.EndTag;
        }

        /// <summary>Tool in hand, its stage, the R choice and what it is doing (heat, continuous cut, armed plan).</summary>
        public string ToolStatus()
        {
            var tools = mining.Equipment.Tools;
            var tool = tools.Active;
            string status = MiningTools.Spec(tool).Name + " " + Localization.Format("tool.stageShort", tools.Level(tool));
            string option = mining.ToolOptionKey;
            if (option != null) status += " · " + Localization.Text(option);
            switch (HandToolCatalog.Input(tool))
            {
                case ToolInput.Continuous:
                    if (mining.ContinuousState != ContinuousState.Idle && mining.ContinuousState != ContinuousState.Released)
                        status += " · " + Localization.Text("tool.state." + (int)mining.ContinuousState);
                    break;
                case ToolInput.Charge:
                    status += mining.ToolOverheated ? " · " + Localization.Text("tool.overheated")
                        : mining.ToolHeat > 0 ? " · " + Localization.Format("tool.heat", Mathf.RoundToInt(mining.ToolHeat * 100)) : string.Empty;
                    break;
                case ToolInput.Plan:
                    if (mining.PlanArmed) status += " · " + Localization.Text("tool.planArmedShort");
                    break;
            }
            float wait = mining.ToolReadyIn;
            if (wait > .5f) status += " · " + Localization.Format("tool.recharge", wait.ToString("0"));
            return status;
        }

        /// <summary>Changes whenever the target line or the tool part of the hint must be rebuilt.</summary>
        private int ToolSignature()
        {
            var tools = mining.Equipment.Tools;
            return (((int)mining.TargetStratum * 2 + (mining.TargetLocked ? 1 : 0)) * 8 + tools.Level(tools.Active)) * 16 +
                (int)mining.ContinuousState + (int)mining.Profile * 4096 + (mining.PlanArmed ? 1 << 16 : 0) +
                (mining.TargetNeedsKnown ? ((int)mining.TargetNeeds + 1) << 18 : 0) + (mining.TargetWaterLocked ? 1 << 28 : 0);
        }

        // ------------------------------------------------------------------ chain and robot status (cached lines)

        private string chainLine;
        private Logistics.BeamLine chainSeen;
        private (int masts, int port, int endpoint, Logistics.BeamBottleneck limit, int node, int tier, int rate, long backlog,
            int breakNode, int distance, int range, bool replica, int language) chainState;

        /// <summary>
        /// Status line of the aimed chain (else the chain under construction or the newest one): target, throughput,
        /// bottleneck and backlog (plan 6.3). A guest does not run the chains: it shows only what the replicated state
        /// carries (interruptions, full target, backlog), never throughput or bottleneck. Rebuilt on change only.
        /// </summary>
        private string ChainLine()
        {
            var beams = mining.Beams;
            if (beams == null || !beams.Unlocked) return null;
            // The aimed hopper or mast names its own chain (status and bottleneck), else the chain under construction.
            var line = mining.AtHopper && mining.AimedHopper != null ? mining.AimedHopper : mining.AimedMast ?? beams.StatusLine;
            if (line == null)
            {
                chainSeen = null;
                return null;
            }
            var status = beams.Status(line);
            bool replica = beams.Replica || (mining.Crew != null && mining.Crew.IsGuest);
            const long unit = HarvestInventory.CubicMetre;
            var seen = (status.Masts, status.Port, status.Endpoint, status.Bottleneck, status.BottleneckNode, status.BottleneckTier,
                replica ? -1 : Mathf.RoundToInt(status.CubicMetresPerMinute), status.Backlog / unit, status.BreakNode,
                Tenths(status.BreakDistance), Tenths(status.BreakRange), replica, Localization.Revision);
            if (chainLine != null && ReferenceEquals(line, chainSeen) && seen == chainState) return chainLine;
            chainSeen = line;
            chainState = seen;
            chainLine = MachineStatusText.ChainLine(status, replica);
            return chainLine;
        }

        private static int Tenths(float metres) =>
            float.IsNaN(metres) || float.IsInfinity(metres) || System.Math.Abs(metres) > 1e6f ? int.MaxValue : Mathf.RoundToInt(metres * 10);

        /// <summary>
        /// Signature of what the action hint describes: the machine part of the old HUD plus the aimed device and capsule.
        /// No allocation.
        /// </summary>
        private int AimSignature(int machine)
        {
            unchecked
            {
                const long unit = HarvestInventory.CubicMetre;
                int hash = machine;
                var buildings = mining.Buildings;
                // Devices: what they do changes by itself, so their lines are read again twice a second while aimed at.
                bool device = mining.AimedMachine != null || mining.AimedMast != null || mining.AtHopper;
                if (buildings && buildings.Aimed > 0)
                {
                    device = true;
                    hash = (hash * 31 + buildings.Aimed) * 31 + buildings.Ledger.Revision;
                }
                if (device)
                {
                    hash = hash * 31 + (int)(Time.unscaledTime * 2);
                    if (mining.Beams) hash = hash * 31 + mining.Beams.LayoutRevision;
                }
                if (mining.AimedCapsule >= 0)
                {
                    hash = hash * 31 + mining.AimedCapsule + 11;
                    hash = hash * 31 + (int)(mining.AimedCapsuleAmount / unit);
                }
                var robot = mining.AimedMachine;
                if (robot != null)
                {
                    hash = hash * 31 + 101 + (int)mining.AimedFleet * 100 + mining.AimedRobot + (mining.AimedBox ? 7919 : 0);
                    hash = hash * 31 + robot.Revision;
                    hash = hash * 31 + (int)(robot.Hopper.Amount / unit);
                    hash = hash * 31 + (int)robot.Status;
                    hash = hash * 31 + Mathf.FloorToInt(robot.Progress * 100);
                }
                if (mining.AimedMast != null)
                {
                    hash = hash * 31 + mining.AimedMastNode + 17;
                    hash = hash * 31 + mining.AimedMast.Tier(mining.AimedMastNode);
                    hash = hash * 31 + mining.AimedMast.LayoutRevision;
                }
                return hash;
            }
        }

        /// <summary>
        /// Shows the next-step tip; the card grows downwards with the text (at full font size, both languages), so no
        /// tip is cut at any resolution. [Key] tokens become key chips. <paramref name="heading"/>: the chapter of a
        /// tutorial step instead of "next step"; <paramref name="share"/>: how much of that chapter is done (below 0 = no bar).
        /// </summary>
        public void ShowTip(string text, string heading = null, float share = -1)
        {
            tipShown = text;
            tipHeadingShown = heading;
            tipShareShown = share;
            text = UiText.Keys(text);
            tipHeading.text = heading ?? Localization.Text("hud.nextStep");
            tip.text = text;
            tip.fontSize = tip.fontSizeMax;
            float height = Mathf.Max(18, tip.GetPreferredValues(text, TipTextWidth, 0).y + 4);
            tip.rectTransform.sizeDelta = new Vector2(TipTextWidth, height);
            bool bar = share >= 0;
            if (tipSteps.gameObject.activeSelf != bar) tipSteps.gameObject.SetActive(bar);
            if (bar)
            {
                ((RectTransform)tipSteps.transform).anchoredPosition = new Vector2(14, -(22 + height + 3));
                tipSteps.Shape.Count = Progression.Tutorial.Last(tutorial.Chapter) - Progression.Tutorial.First(tutorial.Chapter) + 1;
                tipSteps.Set(share);
            }
            tipPanel.sizeDelta = new Vector2(TipWidth, 22 + height + (bar ? 16 : 6));
        }

        /// <summary>The next-step card (layout tests).</summary>
        public RectTransform TipCard => tipPanel;

        private static Image Mark(RectTransform parent, string name, Vector2 anchor, Vector2 offset, Vector2 size)
        {
            var image = HudKit.Rect(parent, name, anchor, offset, size).gameObject.AddComponent<Image>();
            image.color = UiKit.Paper;
            image.raycastTarget = false;
            return image;
        }
    }

    /// <summary>
    /// Pure text rules of the HUD status lines (tractor-beam chain, robots): status data in,
    /// localization key and arguments out. No Unity objects, so EditMode tests call it directly; callers rebuild their
    /// text only when the data changed.
    /// </summary>
    public static class MachineStatusText
    {
        /// <summary>Separator between the parts of a status line.</summary>
        public const string Separator = " · ";

        /// <summary>Display name of a chain node by its mast number (<see cref="Logistics.BeamLine.MastNumber"/>): 0 = the funnel, k = mast k.</summary>
        public static string NodeName(int node) =>
            node <= 0 ? Localization.Text("chain.hopper") : Localization.Format("chain.mast", node);

        /// <summary>Key of the chain's name part and its argument (material name, endpoint id, or null).</summary>
        public static string NameKey(in Logistics.BeamLineStatus status, out object argument)
        {
            argument = null;
            if (status.Material != MaterialId.None)
            {
                argument = status.Material.Name();
                return "chain.name";
            }
            if (Logistics.BeamJunction.IsJunction(status.Endpoint))
            {
                argument = status.Endpoint - Logistics.BeamJunction.EndpointBase;
                return "chain.nameJunction";
            }
            if (status.Endpoint > 0)
            {
                argument = status.Endpoint;
                return "chain.nameEndpoint";
            }
            return "chain.nameOpen";
        }

        /// <summary>
        /// Whether the throughput is shown: only where the chain runs (host, solo) and once it has masts and a target.
        /// A guest's replica never steps the chain, its measured throughput is always 0.
        /// </summary>
        public static bool ShowsRate(in Logistics.BeamLineStatus status, bool replica) =>
            !replica && status.Masts > 0 && (status.Port > 0 || status.Endpoint > 0);

        /// <summary>
        /// Key of the limit part and up to three arguments, or null when there is nothing to say. Keys:
        /// "chain.limitSection" (node name, tier numeral), "chain.limitTarget", "chain.limitBreak" (node name, distance,
        /// reach), "chain.limitPortRange" (material, distance, reach), "chain.limitTargetRange" (distance, reach),
        /// "beam.endpointOffline", "chain.limitBroken", "chain.limitNoInflow", "chain.limitNoTarget". On a guest
        /// (<paramref name="replica"/>) the bottleneck section and "no inflow" are unknown (they come from the running
        /// simulation) and are left out; interruptions (judged from the replicated geometry), the refusing target (the
        /// replicated blocked flag) and "no target" stay.
        /// </summary>
        public static string LimitKey(in Logistics.BeamLineStatus status, bool replica, out object first, out object second,
            out object third)
        {
            first = second = third = null;
            switch (status.Bottleneck)
            {
                case Logistics.BeamBottleneck.Section:
                    if (replica || status.BottleneckNode < 0) return null;
                    first = NodeName(status.BottleneckNode);
                    second = Logistics.BeamTiers.Numeral(status.BottleneckTier);
                    return "chain.limitSection";
                case Logistics.BeamBottleneck.Target:
                    return "chain.limitTarget";
                case Logistics.BeamBottleneck.Interrupted:
                    if (status.BreakNode < 0 || float.IsNaN(status.BreakDistance)) return "chain.limitBroken";
                    // No target object to measure against (endpoint gone or offline).
                    if (float.IsInfinity(status.BreakDistance)) return "beam.endpointOffline";
                    if (status.BreakNode >= status.Masts)
                    {
                        // The last mast's hand-over: port (or endpoint) out of its port range.
                        if (status.Material != MaterialId.None)
                        {
                            first = status.Material.Name();
                            second = status.BreakDistance;
                            third = status.BreakRange;
                            return "chain.limitPortRange";
                        }
                        first = status.BreakDistance;
                        second = status.BreakRange;
                        return "chain.limitTargetRange";
                    }
                    first = NodeName(status.BreakNode);
                    second = status.BreakDistance;
                    third = status.BreakRange;
                    return "chain.limitBreak";
                case Logistics.BeamBottleneck.NoInflow:
                    return replica ? null : "chain.limitNoInflow";
                case Logistics.BeamBottleneck.NoTarget:
                    return "chain.limitNoTarget";
                default:
                    return null;
            }
        }

        /// <summary>Whether the backlog (at least 1 m³ waiting before a limit) is shown.</summary>
        public static bool ShowsBacklog(in Logistics.BeamLineStatus status, bool replica)
        {
            if (status.Backlog < HarvestInventory.CubicMetre) return false;
            switch (status.Bottleneck)
            {
                case Logistics.BeamBottleneck.Section: return !replica;
                case Logistics.BeamBottleneck.Target:
                case Logistics.BeamBottleneck.Interrupted:
                case Logistics.BeamBottleneck.NoTarget: return true;
                default: return false;
            }
        }

        /// <summary>
        /// The whole chain line, e.g. "Kette Stein · 120 m³/min · Engpass Mast 1 (Mk I) · Rückstau 136 m³". Allocates;
        /// call it only when the status changed.
        /// </summary>
        public static string ChainLine(in Logistics.BeamLineStatus status, bool replica)
        {
            var text = new System.Text.StringBuilder(96);
            string nameKey = NameKey(status, out object name);
            text.Append(Localization.Format(nameKey, name));
            if (ShowsRate(status, replica)) text.Append(Separator).Append(Localization.Format("chain.rate", status.CubicMetresPerMinute));
            string limit = LimitKey(status, replica, out object first, out object second, out object third);
            if (limit != null) text.Append(Separator).Append(Localization.Format(limit, first, second, third));
            if (ShowsBacklog(status, replica))
                text.Append(Separator).Append(Localization.Format("chain.backlog", status.Backlog / HarvestInventory.CubicMetre));
            return text.ToString();
        }

        /// <summary>Key of a robot state (stopped, working, full with backlog, no taker, finished, finished with rest).</summary>
        public static string RobotKey(Machines.RobotStatus status)
        {
            switch (status)
            {
                case Machines.RobotStatus.Working: return "robot.working";
                case Machines.RobotStatus.Backlog: return "robot.backlog";
                case Machines.RobotStatus.NoTaker: return "robot.noTaker";
                case Machines.RobotStatus.Finished: return "robot.finished";
                case Machines.RobotStatus.FinishedWithRest: return "robot.finishedRest";
                case Machines.RobotStatus.Shared: return "robot.shared";
                case Machines.RobotStatus.AtCore: return "robot.atCore";
                default: return "robot.stopped";
            }
        }

        /// <summary>
        /// Localized robot state: "kein Abnehmer" names the material without a taker, "Rückstau" the material that piles up
        /// most, "fertig mit Rest" the cells left standing and their hardness class.
        /// </summary>
        public static string Robot(Machines.MiningRobot robot) => Robot(robot.Status,
            robot.Status == Machines.RobotStatus.Backlog ? Machines.RobotHopper.Largest(robot.Hopper) : robot.Untaken,
            robot.RefusedCells, robot.HardestRefused);

        public static string Robot(Machines.RobotStatus status, MaterialId material, int refusedCells, int hardestRefused)
        {
            switch (status)
            {
                case Machines.RobotStatus.Backlog when material != MaterialId.None:
                    return Localization.Format("robot.backlogOf", material.Name());
                case Machines.RobotStatus.NoTaker: return Localization.Format("robot.noTaker", material.Name());
                case Machines.RobotStatus.FinishedWithRest: return Localization.Format("robot.finishedRest", refusedCells, hardestRefused);
                default: return Localization.Text(RobotKey(status));
            }
        }

        /// <summary>Line of a robot type; robots without a taker are named only when there are any.</summary>
        public static string Fleet(string name, int count, int working, int full, int noTaker, long heldCubicMetres)
        {
            string line = Localization.Format("robot.fleetStatus", name, count, working, full, heldCubicMetres);
            return noTaker > 0 ? line + Separator + Localization.Format("robot.fleetNoTaker", noTaker) : line;
        }
    }
}
