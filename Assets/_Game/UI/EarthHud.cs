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
    /// The field HUD: ore chips top left, compass top centre, contract card and next step top right, gauges and
    /// info box bottom left, hotbar with action hint bottom centre, toasts below the compass. Every text has a
    /// <see cref="TextRole"/> (wrapping, minimum size), boxes with changing text grow with it (<see cref="AutoBox"/>),
    /// all wording comes from <see cref="Localization"/>, and the full-screen panels fit the screen at any UI scale.
    /// </summary>
    [RequireComponent(typeof(EarthMining))]
    public sealed class EarthHud : MonoBehaviour
    {
        private static readonly Color32 Ink = UiKit.Ink;
        private static readonly Color32 Slate = UiKit.Slate;
        private static readonly Color32 Paper = UiKit.Paper;
        private static readonly Color32 Muted = UiKit.Muted;
        private static readonly Color32 Mint = UiKit.Mint;
        private static readonly Color32 DarkInk = new Color32(28, 33, 64, 255);
        private OreList ores;
        private HotbarView hotbar;
        private RectTransform gaugeColumn, infoColumn;
        private Image unloadRing;
        private int seenUnlocks = -1, seenArrivals = -1;
        private Image packBar, planetBar;
        private TextMeshProUGUI packLabel, planetLabel;
        private const float GaugeWidth = 230, ContractBarWidth = 190, CompassHalfWidth = 170, CardWidth = 330;
        private RectTransform compass, tipPanel;
        private TextMeshProUGUI tip, tipHeading;
        private readonly TextMeshProUGUI[] compassMarks = new TextMeshProUGUI[8];
        private EarthMining mining;
        private RadialPlayer runner;
        private TMP_FontAsset font;
        private TextMeshProUGUI level, title, instruction, progress, orbit, balance, flight, hint;
        private Image bar;
        private TextMeshProUGUI info;
        public SettingsPanel Settings { get; private set; }
        public EndingScreen Ending { get; private set; }
        /// <summary>Full-screen canvas root (tests and screenshots).</summary>
        public RectTransform CanvasRoot { get; private set; }
        private RectTransform gameplay;
        private GameMenus menus;
        /// <summary>The inventory screen (reference layout) and the shipping terminal menu.</summary>
        public InventoryScreen Inventory { get; private set; }
        public ShippingMenu Shipping { get; private set; }
        public MinigameView Minigame { get; private set; }
        /// <summary>Build panel, workshop building screen and robot depot list.</summary>
        public BuildPanel Builds { get; private set; }
        public WorkshopScreen Garage { get; private set; }
        public DepotScreen RobotDepot { get; private set; }
        /// <summary>Rules screen of a sorter (#238).</summary>
        public SorterScreen Sorters { get; private set; }
        public CourierScreen Couriers { get; private set; }
        /// <summary>Destination list of the base teleporter and the marker of the survey find (plan §5).</summary>
        public TeleportScreen Teleports { get; private set; }
        public SurveyMarkerView SurveyMarker { get; private set; }
        private FieldMenu displayedMenu;
        private EventSystem events;
        private float nextRefresh;
        private (int slot, MaterialId target, MaterialId bin, bool shop, int inventory, int freight,
            MiningTool active, FieldMenu menu, int upgrades, int machine, int language, int place, int tool, int hints) last;
        /// <summary>Crosshair parts: tinted red while the aimed rock is too hard for the tool in hand.</summary>
        private readonly System.Collections.Generic.List<Image> crosshair = new System.Collections.Generic.List<Image>(5);
        private bool crosshairLocked;
        private static readonly Color32 LockedRed = new Color32(255, 92, 80, 255);
        public bool EditingAddress => menus && menus.EditingAddress;
        private bool initialized, showPerformance;
        private int measuredFrames, staticLanguage = -1, buildSeen = int.MinValue, demolishSeen = int.MinValue, linkSeen = int.MinValue;
        private float sampleTime, fps;

        private Punch orderPunch;
        private CountUp creditCounter;
        private Image flash;
        private int seenContracts = -1;
        private Toaster toaster;
        private float seenMessage = -10;
        // Quota watch (FinaleCommentary): last seen mined share and the world it belongs to (-1 = not seeded yet).
        private double seenMined = -1;
        private int seenWorld = -1;
        private Punch planetPunch, planetLabelPunch;

        /// <summary>Toast area below the compass (tests read what is shown or queued).</summary>
        public Toaster Toasts => toaster;

        /// <summary>How strongly the planet gauge still pulses after a visible quota jump, 0 when at rest.</summary>
        public float QuotaPulse => planetPunch ? planetPunch.Amount : 0;

        /// <summary>
        /// Called with every HUD refresh (public for tests): a visible quota jump makes the planet gauge pulse, a crossed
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
            if (FinaleCommentary.IsJump(before, mined))
            {
                planetPunch.Play();
                planetLabelPunch.Play();
            }
            if (mining.FinaleDone) return;
            int index = FinaleCommentary.Crossed(before, mined);
            if (index < 0) return;
            toaster.Show(Localization.Format("finale.commentLine", Localization.Text(FinaleCommentary.Key(index)),
                FinaleCommentary.MissingPercent(mined)), index >= FinaleCommentary.FinalStretch);
            float peak = FinaleCommentary.ShakePeak(index);
            if (peak > 0 && mining.View) ViewShake.Start(mining.View, mining.View.transform.position, 1, peak, 1.4f);
        }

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
            if (freight != null)
            {
                if (seenContracts >= 0 && freight.CompletedContracts > seenContracts)
                {
                    var done = freight.Program.Contracts[freight.CompletedContracts - 1];
                    toaster.Show(Localization.Format("hud.contractDone", done.BonusCredits), true);
                    orderPunch.Play();
                    // A finished act lifts the logistics tier: bigger containers and cabin loads (ENTSCHEIDUNGEN.md #124).
                    if (Progression.LogisticsTiers.Tier(freight.CompletedContracts) > Progression.LogisticsTiers.Tier(seenContracts))
                        toaster.Show(Localization.Format("hud.logisticsTier", Progression.LogisticsTiers.Tier(freight.CompletedContracts) + 1,
                            Progression.LogisticsTiers.Factor(freight.CompletedContracts)), true);
                }
                seenContracts = freight.CompletedContracts;
                // New container from orbit and cabin arrivals: toasts on every machine (state is synchronised).
                if (seenUnlocks >= 0 && freight.Unlocks.Revision > seenUnlocks && freight.Unlocks.Latest != MaterialId.None &&
                    freight.Unlocks.Count > 2)
                    toaster.Show(Localization.Format("hud.newContainer", freight.Unlocks.Latest.Name()), true);
                seenUnlocks = freight.Unlocks.Revision;
                if (seenArrivals >= 0 && freight.Arrivals > seenArrivals && freight.LastArrival.material != MaterialId.None)
                {
                    var arrival = freight.LastArrival;
                    var contract = freight.Contracts.Current;
                    string progressText = contract == null ? string.Empty
                        : "  ·  " + Localization.Format("hud.arrivalProgress", freight.Contracts.CurrentProgress / HarvestInventory.CubicMetre,
                            contract.RequiredVolume / HarvestInventory.CubicMetre);
                    toaster.Show(Localization.Format("hud.arrival", arrival.credits, arrival.material.Name(),
                        arrival.volume / HarvestInventory.CubicMetre) + progressText, false);
                }
                seenArrivals = freight.Arrivals;
            }
            if (unloadRing)
            {
                float hold = mining ? mining.UnloadProgress : 0;
                unloadRing.gameObject.SetActive(hold > 0 && mining.Menu == FieldMenu.Closed);
                unloadRing.fillAmount = hold;
            }
            // Status messages (build results, teleports, scanner) always go to the toast area, never over buttons.
            if (mining && mining.MessageTime > seenMessage)
            {
                seenMessage = mining.MessageTime;
                if (!string.IsNullOrEmpty(mining.BuildMessage)) toaster.Show(mining.BuildMessage, false);
            }
            if (UnityEngine.InputSystem.Keyboard.current?.f3Key.wasPressedThisFrame == true) showPerformance = !showPerformance;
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

            // Layout after the visual reference (Docs/Art/ART_BIBLE.md): brand + ore chips top left, compass top
            // centre, contract top right, bars bottom left, hotbar bottom centre.
            var brand = Rect(root, "Marke", new Vector2(0,1), new Vector2(22,-14), new Vector2(260,26));
            var ring = Panel(brand, "Planetensymbol", new Vector2(0,.5f), new Vector2(9,0), new Vector2(16,16), Mint);
            UiKit.Round(ring.GetComponent<Image>(), 8);
            var brandLabel = Label(brand, 30, 0, 230, 26, 17, Paper, TextRole.Heading, true);
            brandLabel.text = Localization.Text("hud.brand");
            UiText.Readable(brandLabel);
            GameIcons.Library = mining.Elevator && mining.Elevator.Models ? mining.Elevator.Models.Icons : null;
            ores = OreList.Create(root, font, mining.Elevator.Freight.Program);

            var order = Panel(root, "Lieferauftrag", Vector2.one, new Vector2(-22,-16), new Vector2(CardWidth,200), UiKit.Navy);
            UiKit.Round(order.GetComponent<Image>());
            orderPunch = order.gameObject.AddComponent<Punch>();
            level = Label(order, 18,10,(int)CardWidth-36,16,12,Mint,TextRole.Caption,true);
            title = Label(order, 17,28,(int)CardWidth-34,32,24,Paper,TextRole.Title,true);
            instruction = Label(order, 18,62,(int)CardWidth-36,36,14,Paper,TextRole.Body);
            var track = Box(order, 18,108,(int)ContractBarWidth,8,UiKit.NavyLight);
            UiKit.Round(track, 4);
            bar = Box(order, 18,108,(int)ContractBarWidth,8,UiKit.Selection);
            UiKit.Round(bar, 4);
            progress = Label(order, 214,100,(int)CardWidth-232,24,14,Muted,TextRole.Value,true,TextAlignmentOptions.MidlineRight);
            Box(order, 18,128,(int)CardWidth-36,1,UiKit.NavyLight);
            orbit = Label(order,18,134,(int)CardWidth-36,18,13,Paper,TextRole.Value);
            balance = Label(order,18,154,(int)CardWidth-36,20,15,Paper,TextRole.Value,true);
            creditCounter = balance.gameObject.AddComponent<CountUp>();
            flight = Label(order,18,175,(int)CardWidth-36,18,12,Muted,TextRole.Caption);

            tipPanel = Panel(root, "Nächster Schritt", Vector2.one, new Vector2(-22,-226), new Vector2(CardWidth,66), new Color32(255,210,63,240));
            UiKit.Round(tipPanel.GetComponent<Image>());
            tipHeading = Label(tipPanel, 14, 6, (int)CardWidth-28, 16, 12, DarkInk, TextRole.Caption, true);
            tip = Label(tipPanel, 14, 22, (int)CardWidth-28, 40, 13, DarkInk, TextRole.Body);
            BuildCompass(root);

            var bottom = new Vector2(.5f,0);
            hotbar = HotbarView.Create(root, font, "Ausrüstung", new Vector2(0,12));
            // Action hint above the hotbar: grows with its text, both languages fit.
            var help = Panel(root,"Aktion",bottom,new Vector2(0,114),new Vector2(400,30),UiKit.Navy);
            help.pivot = new Vector2(.5f, 0);
            UiKit.Round(help.GetComponent<Image>(), 15);
            hint = Label(help,6,1,388,28,15,Paper,TextRole.Hint,false,TextAlignmentOptions.Center);
            var hintBox = help.gameObject.AddComponent<AutoBox>();
            hintBox.Label = hint;
            hintBox.MinWidth = 300;
            hintBox.MaxWidth = 760;
            BuildCrosshair(root);
            unloadRing = Panel(root, "Abladen", new Vector2(.5f,.5f), Vector2.zero, new Vector2(64,64), UiKit.Orange).GetComponent<Image>();
            unloadRing.sprite = UiKit.Ring;
            unloadRing.type = Image.Type.Filled;
            unloadRing.fillMethod = Image.FillMethod.Radial360;
            unloadRing.fillOrigin = (int)Image.Origin360.Top;
            unloadRing.fillClockwise = true;
            unloadRing.gameObject.SetActive(false);

            // Left column from the top: brand, ore chips, gauges, info box. The bottom row belongs to the hotbar.
            var gauges = Rect(root, "Anzeigen", new Vector2(0,1), new Vector2(22,-204), new Vector2(300,74));
            gaugeColumn = gauges;
            packBar = Gauge(gauges, 0, new Color32(255,158,36,255), out packLabel);
            planetBar = Gauge(gauges, 40, new Color32(51,219,224,255), out planetLabel);
            planetPunch = planetBar.gameObject.AddComponent<Punch>();
            planetLabelPunch = planetLabel.gameObject.AddComponent<Punch>();
            // Info box: keys as chips, then backpack, cabin, beam and crew status. Grows downwards.
            var pocket = Panel(root, "Inventartaste", new Vector2(0,1), new Vector2(22,-286), new Vector2(420,96), UiKit.Navy);
            pocket.pivot = new Vector2(0,1);
            infoColumn = pocket;
            UiKit.Round(pocket.GetComponent<Image>());
            info = Label(pocket,12,4,396,88,13,Paper,TextRole.Hint,false,TextAlignmentOptions.TopLeft);
            var infoBox = pocket.gameObject.AddComponent<AutoBox>();
            infoBox.Label = info;
            infoBox.MinWidth = infoBox.MaxWidth = 420;
            infoBox.Padding = 12;
            toaster = Toaster.Create(root, font);
            flash = Panel(screen, "Teleportblitz", new Vector2(.5f,.5f), Vector2.zero, Vector2.zero, new Color(.6f,.9f,1f,0)).GetComponent<Image>();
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
            gameObject.AddComponent<BankMenu>().Initialize(mining, screen);
            // Build panel (V / d-pad up on foot, key 7), workshop building screen and robot depot list (plan §3, §4.1, §5.3).
            Builds = gameObject.AddComponent<BuildPanel>();
            Builds.Initialize(mining, screen);
            Garage = gameObject.AddComponent<WorkshopScreen>();
            Garage.Initialize(mining, screen);
            RobotDepot = gameObject.AddComponent<DepotScreen>();
            RobotDepot.Initialize(mining, screen);
            Sorters = gameObject.AddComponent<SorterScreen>();
            Sorters.Initialize(mining, screen);
            Couriers = gameObject.AddComponent<CourierScreen>();
            Couriers.Initialize(mining, screen);
            Teleports = gameObject.AddComponent<TeleportScreen>();
            Teleports.Initialize(mining, screen);
            SurveyMarker = gameObject.AddComponent<SurveyMarkerView>();
            SurveyMarker.Initialize(mining, root, compass, CompassHalfWidth);
            Settings = gameObject.AddComponent<SettingsPanel>();
            Settings.Initialize(mining, screen, font);
            Ending = gameObject.AddComponent<EndingScreen>();
            Ending.Initialize(mining, screen, font);
            menus = gameObject.AddComponent<GameMenus>();
            menus.Initialize(mining, screen, font);
        }

        private void BuildEvents(RectTransform root)
        {
            events = EventSystem.current;
            if (events) return;
            var host = new GameObject("Menü-Eingabe",typeof(EventSystem),typeof(InputSystemUIInputModule));
            host.transform.SetParent(root,false);
            events = host.GetComponent<EventSystem>();
        }

        /// <summary>Texts of the modal that only change with the language.</summary>
        private void TranslateModal()
        {
            if (staticLanguage == Localization.Revision) return;
            staticLanguage = Localization.Revision;
            tipHeading.text = Localization.Text("hud.nextStep");
            for (int i = 0; i < compassMarks.Length; i++) compassMarks[i].text = Localization.Text("compass." + i);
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
            const long unit = HarvestInventory.CubicMetre;
            long carried = pack.Amount + (mining.Crew.Paired ? mining.Crew.PartnerLoad : 0);
            // The gauge shows the campaign goal (mined share, ENTSCHEIDUNGEN.md #104); the contract card keeps the orbit share.
            var planet = mining.MeasureProgress(carried);
            var text = new System.Text.StringBuilder(256);
            text.Append("<b>").Append(UiText.Keys(Localization.Text("hud.keysLine"))).Append("</b>\n<color=#DAE0F8>")
                .Append(Localization.Format("hud.pack", pack.Amount / unit, UiText.PackCapacity(pack), ToolStatus())).Append('\n')
                .Append(Localization.Format("hud.flight", planet.InFlight / unit, planet.AtElevator / unit)).Append('\n')
                .Append(UiText.Keys(BeamStatus())).Append('\n');
            string chain = ChainLine();
            if (chain != null) text.Append(chain).Append('\n');
            text.Append(mining.Crew.Status);
            string uplink = UplinkLine();
            if (uplink != null) text.Append('\n').Append(uplink);
            string boosts = MoveLine();
            if (boosts != null) text.Append('\n').Append(boosts);
            HeavyMachineLines(text);
            if (showPerformance) text.Append("   ·   ").Append(Localization.Format("hud.fps", fps));
            info.text = text.Append("</color>").ToString();
            orbit.text = Localization.Format("hud.orbit", planet.OrbitFraction * 100);
            string step = mining.FinaleWaitsForElevator ? Localization.Format("hud.heartElevator", mining.Elevator.DropToHeart) : Onboarding.NextStep(new OnboardingState(pack.Amount / unit, planet.AtElevator / unit,
                cargo.TotalDelivered / unit, cargo.CompletedContracts, cargo.Credits, CheapestUpgrade(),
                UpgradesBought(), mining.Beams != null && mining.Beams.Unlocked, mining.Beams != null && mining.Beams.HasHopper));
            tipPanel.gameObject.SetActive(step != null);
            if (step != null && step != tip.text) ShowTip(step);
            ores.Refresh(cargo, pack);
            // Gauges and info box follow the ore list (it grows with every unlocked material).
            float below = 46 + ores.Height + 10;
            gaugeColumn.anchoredPosition = new Vector2(22, -below);
            infoColumn.anchoredPosition = new Vector2(22, -(below + 80));
            hotbar.Refresh(mining);
            // The bar shows the base part; the ore compartment (skill "carry.ore") is the add-on text behind the label.
            float fill = pack.Capacity > 0 ? Mathf.Clamp01((float)System.Math.Min(pack.Amount, pack.Capacity) / pack.Capacity) : 0;
            packBar.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Mathf.Max(10, GaugeWidth * fill));
            long baseLoad = pack.Amount - pack.OreInReserve;
            packLabel.text = pack.OreReserve > 0
                ? $"{baseLoad / unit} / {UiText.PackCapacity(pack)} m³  ·  " +
                  Localization.Format("hud.oreCompartment", pack.OreInReserve / unit, pack.OreReserve / unit)
                : $"{pack.Amount / unit} / {UiText.PackCapacity(pack)} m³";
            HeavyCargoGauge();
            planetBar.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,
                Mathf.Max(10, GaugeWidth * Mathf.Clamp01((float)planet.MinedFraction)));
            planetLabel.text = Localization.Format("hud.planet", planet.MinedFraction * 100);
            ObserveQuota(planet.MinedFraction);
            TintCrosshair(mining.TargetLocked && mining.Equipment.HoldsTool && mining.Menu == FieldMenu.Closed);
            var planner = mining.Planner;
            if (planner && planner.Active != Mining.BuildChoice.None && displayedMenu == FieldMenu.Closed && !menuChanged)
            {
                // Build mode: what is placed, why the preview is red (or that it is clear), and the controls. The text
                // is rebuilt only when one of its inputs changed (BuildPlanner.TextSignature).
                int signature = planner.TextSignature;
                if (signature != buildSeen)
                {
                    buildSeen = signature;
                    hint.text = $"{planner.Title}  ·  <color={(planner.HasTarget && planner.Preview.Valid ? "#7CFFA0" : "#FF8A80")}>{planner.Status}</color>\n" +
                        $"<size=85%>{UiText.Keys(planner.Hint)}</size>";
                }
                initialized = false;
                return;
            }
            buildSeen = int.MinValue;
            if (mining.Demolishing && displayedMenu == FieldMenu.Closed && !menuChanged)
            {
                // Demolish mode: the marked object, its refund or lock, and the two controls.
                int signature = unchecked((mining.DemolishRevision * 31 + Localization.Revision) * 31 + InputHints.Revision);
                if (signature != demolishSeen)
                {
                    demolishSeen = signature;
                    hint.text = DemolishHud.Compose(mining.DemolishAim);
                }
                initialized = false;
                return;
            }
            demolishSeen = int.MinValue;
            if (mining.Linking && displayedMenu == FieldMenu.Closed && !menuChanged)
            {
                // Link mode (#233): chain, aim and sources; refreshed twice a second for sources that go out of reach.
                int signature = unchecked(((mining.LinkRevision * 31 + Localization.Revision) * 31 + InputHints.Revision) * 31 +
                    (mining.Beams ? mining.Beams.LayoutRevision : 0) * 7 + (int)(Time.unscaledTime * 2));
                if (signature != linkSeen)
                {
                    linkSeen = signature;
                    hint.text = LinkHud.Compose(mining);
                }
                initialized = false;
                return;
            }
            linkSeen = int.MinValue;
            int place = mining.AtIntake ? 1 + (int)(pack.Amount / unit) : mining.AtTerminal ? -1 : 0;
            var state = (mining.Equipment.Slot, mining.Target, mining.Bin ? mining.Bin.Material : MaterialId.None,
                mining.AtWorkshop || mining.AtPad || mining.NearVehicle != null || mining.Riding != null || mining.AtLift != 0, pack.Revision, cargo.Revision, mining.Equipment.Tools.Active, mining.Menu,
                mining.Equipment.Upgrades.Revision,
                AimSignature(mining.AtHopper ? -2 - (mining.AimedHopper != null ? mining.AimedHopper.Chain.Revision * 64 + mining.AimedHopper.Port : 0)
                    : mining.AimingAtPlant ? -3 : -1), Localization.Revision, place,
                ToolSignature(), InputHints.Revision);
            if (initialized && last.Equals(state)) return;
            last = state;
            initialized = true;
            displayedMenu = mining.Menu;
            gameplay.gameObject.SetActive(displayedMenu == FieldMenu.Closed);
            if (displayedMenu != FieldMenu.Closed) return;
            if (menuChanged) events.SetSelectedGameObject(null);
            var contracts = cargo.Contracts;
            var contract = contracts.Current;
            level.text = contract == null ? Localization.Text("hud.contractsDone")
                : Localization.Format("hud.contract", contracts.Completed + 1, contracts.Count, contract.Act.ToUpperInvariant());
            title.text = contract == null ? Localization.Text("hud.freeMining") : contract.Title;
            instruction.text = contract == null ? Localization.Text("hud.freeMiningHint") : Requirements(cargo, contract);
            float share = contract == null ? 1 : (float)contracts.CurrentProgress / contract.RequiredVolume;
            bar.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Mathf.Max(8, ContractBarWidth * share));
            progress.text = contract == null ? $"{contracts.Count} / {contracts.Count}"
                : $"{contracts.CurrentProgress / unit} / {contract.RequiredVolume / unit} m³";
            creditCounter.Set(cargo.Credits, Localization.Text("hud.balance"));
            string cabin = cargo.Flying == MaterialId.None ? Localization.Text("hud.cabinReady")
                : cargo.Returning ? Localization.Text("hud.cabinDown") : Localization.Format("hud.cabinUp", cargo.Flying.Name());
            flight.text = cargo.Queue.Count > 0 ? cabin + "  ·  " + Localization.Format("hud.queue", cargo.Queue.Count) : cabin;
            hint.text = UiText.Keys(Hint(cargo, pack));
        }

        private string Hint(EarthFreight cargo, HarvestInventory pack)
        {
            const long unit = HarvestInventory.CubicMetre;
            if (mining.Riding != null) return Localization.Text(global::PlanetHarvest.Vehicles.VehicleBay.Spec(mining.Riding.Value).Dig switch
            {
                global::PlanetHarvest.Vehicles.VehicleDig.Tunnel => "heavy.ridingDrill",
                global::PlanetHarvest.Vehicles.VehicleDig.Strip => "heavy.ridingStrip",
                _ => "vehicle.riding"
            });
            if (mining.AimedMachine is Machines.MiningRobot aimed) return mining.AimedBox ? BoxHint(aimed) : RobotHint(aimed);
            // Grid building, salvage capsule, tractor masts (plan §6.3).
            if (mining.Buildings && mining.Buildings.Aimed > 0) return BuildingHint(mining.Buildings.AimedHint);
            if (mining.AimedCapsule >= 0)
                return Localization.Format("capsule.name", mining.AimedCapsuleAmount / unit) + "  ·  " + Localization.Text("aim.capsuleTake");
            if (mining.AimedMast != null && mining.AimedMastNode > 0)
                return Localization.Format("aim.mast", mining.AimedMastNode, Logistics.BeamTiers.Numeral(mining.AimedMast.Tier(mining.AimedMastNode)));
            if (mining.AtPad) return Localization.Text(mining.Location == Station.CrewLocation.Planet ? "teleport.toStation" : "teleport.toPlanet");
            if (mining.NearVehicle != null) return Localization.Format("vehicle.mount", global::PlanetHarvest.Vehicles.VehicleBay.Spec(mining.NearVehicle.Value).Name);
            if (mining.AtLift != 0) return Localization.Text(mining.AtLift == 1 ? "hint.liftToRim" : "hint.liftToDeck");
            if (last.shop) return Localization.Text("hint.openBank");
            if (mining.AimingAtPlant) return Localization.Text(pack.Free < unit ? "hint.packFull" : "hint.harvestPlant");
            if (mining.AtHopper)
            {
                var line = mining.AimedHopper;
                if (line == null || !line.HasTarget) return Localization.Text("hint.hopperNoPort");
                // A chain into a buffer store or sorter takes whatever that building takes.
                if (line.Port <= 0) return Localization.Text(line.Chain.Hopper.Free < unit ? "hint.hopperFull" : "hint.hopperLoad");
                var material = mining.Beams.PortMaterial(line.Port);
                return line.Chain.Hopper.Free < unit ? Localization.Text("hint.hopperFull")
                    : Localization.Format("hint.hopperLoadMaterial", material.Name(), pack.AmountOf(material) / unit);
            }
            if (mining.AtIntake)
                return pack.Amount < unit ? Localization.Text("hint.intakeEmpty") : Localization.Format("hint.intake", pack.Amount / unit);
            if (mining.AtTerminal) return Localization.Text("hint.terminal");
            if (last.bin != MaterialId.None)
            {
                var bin = cargo.Container(last.bin);
                string fill = Localization.Format("hint.binFill", last.bin.Name(), bin.Amount / unit, bin.Capacity / unit);
                return pack.AmountOf(last.bin) > 0 && bin.Free > 0 ? Localization.Format("hint.binLoad", last.bin.Name()) + "  ·  " + fill
                    : fill + "  ·  " + Localization.Text("hint.binUseTerminal");
            }
            if (mining.Equipment.HoldsConsumable && mining.Location == Station.CrewLocation.Planet)
                return Localization.Format("hint.dynamite", mining.Equipment.Current.Count, mining.Equipment.Consumables.BlastRadius.ToString("0.#"));
            if (pack.Free < unit) return Localization.Text("hint.packFullUnload");
            if (pack.Amount >= unit && mining.Location == Station.CrewLocation.Planet &&
                Vector3.Distance(mining.transform.position, mining.Elevator.transform.position) < mining.Elevator.PlatformRadius + 4)
                return Localization.Text("hint.goIntake");
            if (last.target == MaterialId.PlanetHeart) return Localization.Text("hint.planetHeart");
            if (last.target != MaterialId.None)
                return mining.Equipment.HoldsTool ? Localization.Format("hint.mine", last.target.Name()) + "\n" + TargetLine()
                    : Localization.Text("hint.equipTool");
            if (mining.Location == Station.CrewLocation.Station) return Localization.Text("teleport.aboard");
            // "V · Bauplan öffnen" with the control really bound (d-pad up on a gamepad, a rebound key); the line is
            // rebuilt only when the language or InputHints.Revision changes (state tuple above).
            return Localization.Format("hint.default", InputHints.Chip(BuildPlanAction));
        }

        /// <summary>The field action that opens the build plan (Player/OpenBuildPanel, V / d-pad up).</summary>
        public const string BuildPlanAction = "Player/OpenBuildPanel";

        /// <summary>
        /// First purchase of the guidance: the cheapest tool stage (hand drill stage 1 at the start, Plan 3.3); only when
        /// no tool stage can be bought the cheapest remaining upgrade axis.
        /// </summary>
        private long CheapestUpgrade()
        {
            long cheapest = Onboarding.CheapestToolStage(mining.Equipment.Tools, mining.Elevator.Freight);
            if (cheapest != long.MaxValue) return cheapest;
            var upgrades = mining.Equipment.Upgrades;
            for (int i = 0; i < UpgradeCatalog.AxisCount; i++)
                if (!upgrades.IsMaxed((UpgradeAxis)i)) cheapest = System.Math.Min(cheapest, upgrades.NextPrice((UpgradeAxis)i));
            return cheapest;
        }

        /// <summary>Bought tool stages plus upgrade levels (any first purchase ends the upgrade tip).</summary>
        private int UpgradesBought()
        {
            int bought = Onboarding.ToolStagesBought(mining.Equipment.Tools);
            for (int i = 0; i < UpgradeCatalog.AxisCount; i++) bought += mining.Equipment.Upgrades.Level((UpgradeAxis)i);
            return bought;
        }

        // ------------------------------------------------------------------ uplink, dash and thrusters (cached lines)

        private string uplinkLine, moveLine, heavyExtra;
        private (UplinkStatus status, int level, MaterialId blocked, int language) uplinkSeen = (UplinkStatus.Off, -1, MaterialId.None, -1);
        private (int charges, int max, int fuel, int thrust, int language) moveSeen = (-1, -1, -1, -1, -1);
        private (int bench, int confirm, int hard, int ramp, int language) heavySeen = (-1, -1, -1, -1, -1);

        /// <summary>Backpack uplink line (rate, backlog, nothing deliverable, paused); null while off. Rebuilt on change only.</summary>
        private string UplinkLine()
        {
            var status = mining.UplinkStatus;
            if (status == UplinkStatus.Off) return null;
            var seen = (status, mining.UplinkLevel, mining.UplinkBlocked, Localization.Revision);
            if (uplinkLine != null && seen == uplinkSeen) return uplinkLine;
            uplinkSeen = seen;
            string rate = Localization.Format("hud.uplink.rate", mining.UplinkRate);
            switch (status)
            {
                case UplinkStatus.Backlog:
                    uplinkLine = mining.UplinkBlocked != MaterialId.None
                        ? rate + "  ·  " + Localization.Format("hud.uplink.backlog", mining.UplinkBlocked.Name()) : rate;
                    break;
                case UplinkStatus.NothingDeliverable:
                    uplinkLine = Localization.Text("hud.uplink.nothing");
                    break;
                case UplinkStatus.Paused:
                    uplinkLine = Localization.Text("hud.uplink.paused");
                    break;
                default:
                    uplinkLine = rate;
                    break;
            }
            return uplinkLine;
        }

        /// <summary>Dash charges and thruster fuel, only for bought stages; null without both. Rebuilt on change only.</summary>
        private string MoveLine()
        {
            if (runner == null || (runner.DashLevel <= 0 && runner.ThrustLevel <= 0)) return null;
            int charges = runner.DashLevel > 0 ? runner.DashCharges : -1;
            int max = runner.DashLevel > 0 ? runner.DashMaxCharges : -1;
            int fuel = runner.ThrustLevel > 0 ? Mathf.RoundToInt(runner.ThrustFuel * 100) : -1;
            var seen = (charges, max, fuel, runner.ThrustLevel, Localization.Revision);
            if (moveLine != null && seen == moveSeen) return moveLine;
            moveSeen = seen;
            string dash = charges >= 0 ? Localization.Format("move.dashCharges", charges, max) : null;
            string thrust = fuel >= 0 ? Localization.Format("move.thrustFuel", fuel / 100f) : null;
            moveLine = dash != null && thrust != null ? dash + "  ·  " + thrust : dash ?? thrust;
            return moveLine;
        }

        /// <summary>
        /// Host-side states of the driven heavy vehicle (Plan 3.4): bench verdict or the running confirmation of the
        /// bucket wheel, "too hard for this stage", the ramp profile of the tunnel borer. Null when there is nothing to say.
        /// A guest's replica does not know these states; its one-off messages arrive as toasts.
        /// </summary>
        private string HeavyExtra(global::PlanetHarvest.Vehicles.HeavyVehicleDriver driver)
        {
            if (mining.Crew != null && mining.Crew.IsGuest) return null;
            var spec = driver.Spec;
            int bench = -1, confirm = -1, ramp = -1;
            if (spec.Dig == global::PlanetHarvest.Vehicles.VehicleDig.Strip)
            {
                float progress = driver.ConfirmProgress;
                if (progress > 0) confirm = Mathf.RoundToInt(progress * 100);
                else if (driver.WorkLevel > 0 || driver.BenchState != global::PlanetHarvest.Vehicles.BenchDecision.Keep)
                    bench = (int)driver.BenchState;
            }
            if (spec.Dig == global::PlanetHarvest.Vehicles.VehicleDig.Tunnel && driver.Stage.RampProfile) ramp = driver.RampMode ? 1 : 0;
            int hard = driver.TooHard ? driver.HardestRefused : -1;
            if (bench < 0 && confirm < 0 && ramp < 0 && hard < 0) return null;
            var seen = (bench, confirm, hard, ramp, Localization.Revision);
            if (heavyExtra != null && seen == heavySeen) return heavyExtra;
            heavySeen = seen;
            var text = new System.Text.StringBuilder(96);
            if (confirm >= 0) text.Append(Localization.Format("bwe.confirming", confirm / 100f));
            else if (bench >= 0) text.Append(Localization.Text(BenchKey((global::PlanetHarvest.Vehicles.BenchDecision)bench)));
            if (ramp >= 0) Join(text).Append(Localization.Text(ramp == 1 ? "heavy.rampOn" : "heavy.rampOff"));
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

        /// <summary>Bar with icon and value; returns the fill image.</summary>
        private Image Gauge(RectTransform parent, int y, Color32 color, out TextMeshProUGUI value)
        {
            var badge = Box(parent, 0, y, 34, 32, UiKit.Navy);
            UiKit.Round(badge, 16);
            var gem = Panel(badge.rectTransform, "Symbol", new Vector2(.5f,.5f), Vector2.zero, new Vector2(13,13), color);
            gem.localRotation = Quaternion.Euler(0,0,45);
            var track = Box(parent, 40, y + 6, (int)GaugeWidth, 20, UiKit.Navy);
            UiKit.Round(track, 10);
            var fill = Box(parent, 40, y + 6, (int)GaugeWidth, 20, color);
            UiKit.Round(fill, 10);
            value = Label(parent, 52, y + 6, (int)GaugeWidth - 16, 20, 14, Paper, TextRole.Value, true);
            UiText.Readable(value, .18f);
            return fill;
        }

        private void BuildCompass(RectTransform root)
        {
            compass = Rect(root, "Kompass", new Vector2(.5f, 1), new Vector2(0, -16), new Vector2(CompassHalfWidth * 2, 30));
            // The line runs below the letters, never through them.
            var line = Panel(compass, "Linie", new Vector2(.5f, .5f), new Vector2(0, -16), new Vector2(CompassHalfWidth * 2, 2), new Color32(246,244,222,150));
            line.GetComponent<Image>().raycastTarget = false;
            var marker = Label(compass, (int)CompassHalfWidth - 8, -14, 16, 14, 13, UiKit.Selection, TextRole.Value, true, TextAlignmentOptions.Center);
            marker.text = "▼";
            UiText.Readable(marker);
            for (int i = 0; i < compassMarks.Length; i++)
            {
                bool cardinal = i % 2 == 0;
                var mark = Label(compass, 0, 2, 40, 24, cardinal ? 19 : 13, i == 0 ? (Color)UiKit.Selection : (Color)Paper,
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
                if (shown) compassMarks[i].rectTransform.anchoredPosition = new Vector2(CompassHalfWidth + offset - 20, -2);
            }
        }

        private void BuildCrosshair(RectTransform root)
        {
            var centre = new Vector2(.5f, .5f);
            var dot = Panel(root, "Visier", centre, Vector2.zero, new Vector2(4, 4), Paper);
            crosshair.Add(dot.GetComponent<Image>());
            for (int i = 0; i < 4; i++)
            {
                var dash = Panel(root, "Visierbogen", centre, Vector2.zero, new Vector2(9, 3), Paper);
                dash.localRotation = Quaternion.Euler(0, 0, 45 + i * 90);
                dash.anchoredPosition = (Vector2)(dash.localRotation * Vector3.right) * 13;
                dash.localRotation *= Quaternion.Euler(0, 0, 90);
                crosshair.Add(dash.GetComponent<Image>());
            }
        }

        // --- Hand tools (Plan 3.3): aimed layer and hardness, locked crosshair, tool status ---

        /// <summary>True while the crosshair shows the "too hard" red (tests).</summary>
        public bool CrosshairLocked => crosshairLocked;

        private void TintCrosshair(bool locked)
        {
            if (locked == crosshairLocked) return;
            crosshairLocked = locked;
            foreach (var part in crosshair) if (part) part.color = locked ? LockedRed : Paper;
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
            string needs = !mining.TargetNeedsKnown ? Localization.Text("hud.toolNeedsNothing")
                : Localization.Format("hud.toolNeeds", MiningTools.Spec(mining.TargetNeeds).Name, mining.TargetNeedsStage);
            return $"{line}  ·  <color=#FF8A80>{needs}</color>";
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
                (mining.TargetNeedsKnown ? ((int)mining.TargetNeeds + 1) << 18 : 0);
        }

        // --- Großmaschinen: cargo gauge while driving a heavy vehicle, status lines, aimed robot ---

        /// <summary>While driving a heavy vehicle the first gauge shows its cargo hold instead of the backpack.</summary>
        private void HeavyCargoGauge()
        {
            var riding = mining.Riding;
            var driver = riding != null ? mining.Vehicles.Driver(riding.Value) : null;
            if (driver == null) return;
            const long unit = HarvestInventory.CubicMetre;
            if (driver.Spec.OrbitSuction)
            {
                // No hold: the gauge counts what the maw has sent to orbit.
                packBar.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, GaugeWidth);
                packLabel.text = Localization.Format("leviathan.swallowed", driver.SwallowedTotal / unit);
                return;
            }
            var hold = driver.Cargo;
            float fill = hold.Capacity > 0 ? (float)hold.Amount / hold.Capacity : 0;
            packBar.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Mathf.Max(10, GaugeWidth * fill));
            packLabel.text = Localization.Format(driver.Full ? "heavy.cargoFull" : "heavy.cargo", hold.Amount / unit, hold.Capacity / unit);
        }

        /// <summary>Info box lines: the driven heavy vehicle (dig, pitch or bench depth, unloading) and one line per robot type.</summary>
        private void HeavyMachineLines(System.Text.StringBuilder text)
        {
            const long unit = HarvestInventory.CubicMetre;
            var riding = mining.Riding;
            var driver = riding != null ? mining.Vehicles.Driver(riding.Value) : null;
            if (driver != null)
            {
                string mode = Localization.Text(driver.Unloading ? "heavy.modeUnload" : driver.Full ? "heavy.modeFull"
                    : driver.Digging ? "heavy.modeDig" : "heavy.modeDrive");
                text.Append('\n').Append(driver.Spec.OrbitSuction ? Localization.Format("heavy.statusSwim", mode, driver.SwimDepth)
                    : driver.Spec.Dig == global::PlanetHarvest.Vehicles.VehicleDig.Tunnel
                    ? Localization.Format("heavy.statusDrill", mode, driver.ShownPitch)
                    : Localization.Format("heavy.statusStrip", mode, driver.FloorDepth));
                string extra = HeavyExtra(driver);
                if (extra != null) text.Append('\n').Append(extra);
            }
            for (int i = 0; i < fleetLines.Length; i++)
            {
                var fleet = mining.FleetOf(RobotFleet.Precision + i);
                if (!fleet || fleet.Count == 0) continue;
                fleet.Status(out int working, out int full, out int noTaker, out long held);
                var seen = (fleet.Count, working, full, noTaker, held / unit, Localization.Revision);
                if (fleetLines[i] == null || seen != fleetSeen[i])
                {
                    fleetSeen[i] = seen;
                    fleetLines[i] = MachineStatusText.Fleet(Localization.Text(fleet.Spec.NameKey), fleet.Count, working, full, noTaker, held / unit);
                }
                text.Append('\n').Append(fleetLines[i]);
            }
        }

        // ------------------------------------------------------------------ chain and robot status (cached lines)

        private string chainLine;
        /// <summary>One line per robot type (<see cref="RobotFleet"/> from precision on).</summary>
        private readonly string[] fleetLines = new string[Machines.RobotCatalog.Count];
        private Logistics.BeamLine chainSeen;
        private (int masts, int port, int endpoint, Logistics.BeamBottleneck limit, int node, int tier, int rate, long backlog,
            int breakNode, int distance, int range, bool replica, int language) chainState;
        private readonly (int count, int working, int full, int noTaker, long held, int language)[] fleetSeen =
            new (int, int, int, int, long, int)[Machines.RobotCatalog.Count];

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

        /// <summary>Aimed robot box (#237): fill, linked chains and what E does.</summary>
        private string BoxHint(Machines.MiningRobot robot)
        {
            const long unit = HarvestInventory.CubicMetre;
            var fleet = mining.FleetOf(mining.AimedFleet);
            int chains = fleet && mining.Beams ? mining.Beams.LinkCount(fleet.BoxLink(mining.AimedRobot)) : 0;
            string linked = chains > 0 ? Localization.Format("box.chains", chains) : Localization.Text("box.noChain");
            return Localization.Format("box.hint", Localization.Text(robot.Spec.NameKey), robot.Hopper.Amount / unit,
                robot.Hopper.Capacity / unit, linked);
        }

        private static string RobotHint(Machines.MiningRobot robot)
        {
            const long unit = HarvestInventory.CubicMetre;
            string name = Localization.Text(robot.Spec.NameKey), phase = MachineStatusText.Robot(robot);
            if (robot.Hopper.Amount > 0 && robot.State != Machines.RobotState.Working)
                return Localization.Format("robot.hintTake", name, phase, robot.Hopper.Amount / unit);
            return robot.State == Machines.RobotState.Finished
                ? Localization.Format("robot.hintRemove", name, phase)
                : Localization.Format("robot.hint", name, phase, robot.Progress * 100, robot.Hopper.Amount / unit, robot.Hopper.Capacity / unit);
        }

        /// <summary>
        /// Aimed grid building: name, level, lamp or support share, store fill, sorter coupling, the hangar line of the drone
        /// fleet, open workshop orders ("exit blocked") and what E does there. Built only when the aim signature changed.
        /// </summary>
        private string BuildingHint(in Buildings.BuildingHint aimed)
        {
            const long unit = HarvestInventory.CubicMetre;
            string name = Localization.Text(aimed.NameKey);
            string lamp = aimed.SwitchedOff ? Localization.Text("aim.lamp.switchedOff")
                : aimed.Support == Planets.Placement.SupportState.Lost ? Localization.Format("aim.lamp.noSupport", aimed.SupportShare * 100)
                : aimed.Support == Planets.Placement.SupportState.Endangered ? Localization.Format("aim.lamp.atRisk", aimed.SupportShare * 100)
                : aimed.Lamp == Buildings.BuildingLamp.Stopped ? Localization.Text("aim.lamp.stopped") : Localization.Text("aim.lamp.works");
            var text = new System.Text.StringBuilder(160);
            text.Append(Localization.Format("aim.building", name, aimed.Level + 1, System.Math.Max(1, aimed.Tiers), lamp));
            if (aimed.Kind == Buildings.BuildingKind.Sorter)
            {
                if (aimed.Waiting != MaterialId.None)
                    text.Append("  ·  ").Append(Localization.Format("aim.sorterWaiting", aimed.Stored / unit, aimed.Waiting.Name()));
            }
            else if (aimed.Capacity > 0) text.Append("  ·  ").Append(Localization.Format("aim.stored", aimed.Stored / unit, aimed.Capacity / unit));
            if (aimed.IsPump)
                text.Append('\n').Append(Localization.Format(PumpKey(aimed.Pump), Mathf.RoundToInt(aimed.PumpRate), aimed.BodyRemaining / unit));
            if (aimed.Kind == Buildings.BuildingKind.Sorter && mining.Buildings)
            {
                text.Append('\n').Append(SorterText.Summary(mining.Buildings.Ledger.Find(aimed.Id)?.Config, mining.Elevator.Freight.Program));
                int stuck = mining.Buildings.StuckOutlet(aimed.Id, out var waiting);
                if (stuck >= 0) text.Append("\n<color=#FFB74D>").Append(Localization.Format("sorter.stuck", (char)('A' + stuck), waiting.Name())).Append("</color>");
            }
            if (aimed.Kind == Buildings.BuildingKind.Hangar && mining.Drones != null)
            {
                string hangar = mining.Drones.HangarStatus(aimed.Id);
                if (!string.IsNullOrEmpty(hangar)) text.Append('\n').Append(hangar);
            }
            if (aimed.Kind == Buildings.BuildingKind.Workshop)
            {
                var bay = mining.Vehicles;
                for (int i = 0; i < global::PlanetHarvest.Vehicles.VehicleBay.Count; i++)
                {
                    var kind = (global::PlanetHarvest.Vehicles.VehicleKind)i;
                    if (!bay.OrderOpen(kind)) continue;
                    string vehicle = global::PlanetHarvest.Vehicles.VehicleBay.Spec(kind).Name;
                    // The order's own state: waiting for its place, in the bay, drones assembling, place blocked.
                    string state = bay.OrderStatusKey(kind);
                    text.Append('\n').Append(vehicle).Append(" · ").Append(state != null ? Localization.Text(state) : string.Empty);
                    if (!bay.OrderWaiting(kind) && !bay.OrderQueued(kind))
                        text.Append(" · ").Append(Mathf.CeilToInt(bay.OrderRemaining(kind))).Append(" s");
                }
            }
            if (!string.IsNullOrEmpty(aimed.UseKey)) text.Append('\n').Append(Localization.Format(aimed.UseKey, name));
            return text.ToString();
        }

        /// <summary>Status line of a pump: {0} = rate in m³/min, {1} = m³ left in its water body.</summary>
        private static string PumpKey(Buildings.PumpStatus status)
        {
            switch (status)
            {
                case Buildings.PumpStatus.Pumping: return "pump.status.pumping";
                case Buildings.PumpStatus.Full: return "pump.status.full";
                case Buildings.PumpStatus.OutOfReach: return "pump.status.outOfReach";
                case Buildings.PumpStatus.Empty: return "pump.status.empty";
                case Buildings.PumpStatus.NoWater: return "pump.status.noWater";
                default: return "pump.status.paused";
            }
        }

        /// <summary>
        /// Signature of what the action hint describes: the machine part of the old HUD plus the aimed building (level, lamp,
        /// support, store, coupling; hangars once a second, workshops with their open orders), capsule, robot and mast.
        /// No allocation.
        /// </summary>
        private int AimSignature(int machine)
        {
            unchecked
            {
                const long unit = HarvestInventory.CubicMetre;
                int hash = machine;
                var buildings = mining.Buildings;
                if (buildings && buildings.Aimed > 0)
                {
                    var aimed = buildings.AimedHint;
                    hash = hash * 31 + aimed.Id;
                    hash = hash * 31 + aimed.Level;
                    hash = hash * 31 + (int)aimed.Lamp;
                    hash = hash * 31 + (int)aimed.Support;
                    hash = hash * 31 + Mathf.RoundToInt(aimed.SupportShare * 100);
                    hash = hash * 31 + (aimed.SwitchedOff ? 1 : 0) + (aimed.Moving ? 2 : 0) + (aimed.Paused ? 4 : 0);
                    hash = hash * 31 + (int)(aimed.Stored / unit);
                    if (aimed.IsPump) hash = (hash * 31 + (int)aimed.Pump) * 31 + (int)(aimed.BodyRemaining / unit) + Mathf.RoundToInt(aimed.PumpRate) * 7;
                    hash = hash * 31 + (mining.Buildings ? mining.Buildings.Ledger.Revision : 0);
                    hash = hash * 31 + (int)aimed.Waiting;
                    if (aimed.Kind == Buildings.BuildingKind.Hangar) hash = hash * 31 + (int)Time.unscaledTime;
                    if (aimed.Kind == Buildings.BuildingKind.Workshop)
                    {
                        var bay = mining.Vehicles;
                        for (int i = 0; i < global::PlanetHarvest.Vehicles.VehicleBay.Count; i++)
                        {
                            var kind = (global::PlanetHarvest.Vehicles.VehicleKind)i;
                            hash = hash * 31 + (int)bay.OrderState(kind) * 1000 + Mathf.CeilToInt(bay.OrderRemaining(kind) * 10);
                        }
                    }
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
                    if (mining.AimedBox && mining.Beams) hash = hash * 31 + mining.Beams.LayoutRevision;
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

        private string BeamStatus()
        {
            var beams = mining.Beams;
            if (beams == null) return string.Empty;
            if (!beams.Unlocked) return Localization.Text("beam.locked");
            var line = beams.StatusLine;
            if (line == null) return Localization.Format("beam.buildHopper", beams.NextPrice);
            string link = Localization.Text(line.MastCount == 0 ? "beam.noMast" : beams.IsConnected(line) ? "beam.linked"
                : line.Port > 0 ? "beam.broken" : "beam.unlinked");
            string jam = line.Chain.Blocked ? Localization.Text("beam.jam") : string.Empty;
            int connected = 0;
            foreach (var chain in beams.Lines) if (beams.IsConnected(chain)) connected++;
            return Localization.Format("beam.statusLines", beams.Lines.Count, connected, line.MastCount, link, line.Chain.LumpCount, jam);
        }

        private static string Describe(UpgradeAxis axis, float value) =>
            axis == UpgradeAxis.Capacity ? $"{value:0} m³" : $"×{value:0.##}";

        /// <summary>Compact per-material progress such as "Erde 12/20 · Stein 3/12 m³".</summary>
        private static string Requirements(EarthFreight cargo, ContractSpec contract)
        {
            const long unit = HarvestInventory.CubicMetre;
            var text = new System.Text.StringBuilder();
            foreach (var requirement in contract.Requirements)
            {
                if (text.Length > 0) text.Append("  ·  ");
                text.Append(cargo.Program.Material(requirement.Material).Name).Append(' ')
                    .Append(cargo.Contracts.Progress(requirement.Material) / unit).Append('/').Append(requirement.CubicMetres);
            }
            return text.Append(" m³").ToString();
        }

        /// <summary>
        /// Shows the next-step tip; the card grows downwards with the text (at full font size, both languages), so no
        /// tip is cut at any resolution (tip.beam at 1920×1080).
        /// </summary>
        public void ShowTip(string text)
        {
            tip.text = text;
            float width = CardWidth - 28;
            tip.fontSize = tip.fontSizeMax;
            float height = Mathf.Max(40, tip.GetPreferredValues(text, width, 0).y + 4);
            tip.rectTransform.sizeDelta = new Vector2(width, height);
            tipPanel.sizeDelta = new Vector2(CardWidth, 22 + height + 6);
        }

        /// <summary>The next-step card (layout tests).</summary>
        public RectTransform TipCard => tipPanel;

        private static RectTransform Rect(RectTransform parent, string name, Vector2 anchor, Vector2 offset, Vector2 size)
        {
            var rect = (RectTransform)new GameObject(name,typeof(RectTransform)).transform;
            rect.SetParent(parent,false);
            rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
            rect.anchoredPosition = offset;
            rect.sizeDelta = size;
            return rect;
        }

        private static RectTransform Panel(RectTransform parent,string name,Vector2 anchor,Vector2 pos,Vector2 size,Color color)
        {
            var rect = Rect(parent,name,anchor,pos,size);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return rect;
        }

        private static Image Box(RectTransform p,int x,int y,int w,int h,Color tint) =>
            Panel(p,"Fläche",Vector2.up,new Vector2(x,-y),new Vector2(w,h),tint).GetComponent<Image>();

        private TextMeshProUGUI Label(RectTransform p, int x, int y, int w, int h, float size, Color tint, TextRole role,
            bool bold = false, TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft)
        {
            var label = UiKit.Label(p, font, x, y, w, h, size, tint, role, bold, alignment);
            if (bold && size >= 20) label.outlineWidth = .12f;
            return label;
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

        /// <summary>Display name of a chain node: 0 = the hopper, k = mast k.</summary>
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
