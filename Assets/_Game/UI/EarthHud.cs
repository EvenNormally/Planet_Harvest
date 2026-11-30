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
        private static readonly MaterialId[] Materials = { MaterialId.None, MaterialId.Soil, MaterialId.Stone, MaterialId.IronOre };
        private readonly Image[] outlines = new Image[4];
        // Ore chips top left, in the colours of the terrain veins (art bible), with the material's name.
        private static readonly MaterialId[] ChipMaterials = { MaterialId.CopperOre, MaterialId.IronOre, MaterialId.Quartz, MaterialId.Crystal };
        private static readonly Color32[] ChipColors =
        {
            new Color32(51,219,224,255), new Color32(255,158,36,255), new Color32(236,220,255,255), new Color32(247,107,219,255)
        };
        private readonly TextMeshProUGUI[] chipAmounts = new TextMeshProUGUI[4], chipNames = new TextMeshProUGUI[4];
        private readonly TextMeshProUGUI[] beltCaptions = new TextMeshProUGUI[4];
        private Image packBar, planetBar;
        private TextMeshProUGUI packLabel, planetLabel;
        private const float GaugeWidth = 230, ContractBarWidth = 190, CompassHalfWidth = 170, CardWidth = 330;
        private RectTransform compass, tipPanel;
        private TextMeshProUGUI tip, tipHeading;
        private readonly TextMeshProUGUI[] compassMarks = new TextMeshProUGUI[8];
        private readonly TextMeshProUGUI[] quantities = new TextMeshProUGUI[4];
        private EarthMining mining;
        private TMP_FontAsset font;
        private TextMeshProUGUI level, title, instruction, progress, orbit, balance, flight, hint;
        private Image bar;
        private TextMeshProUGUI info, crewStatus, crewButton;
        public SettingsPanel Settings { get; private set; }
        public EndingScreen Ending { get; private set; }
        /// <summary>Full-screen canvas root (tests and screenshots).</summary>
        public RectTransform CanvasRoot { get; private set; }
        private TMP_InputField address;
        private TextMeshProUGUI menuTitle, wallet, holdings, footer;
        private readonly TextMeshProUGUI[] staticModal = new TextMeshProUGUI[7];
        private readonly TextMeshProUGUI[] toolLabels = new TextMeshProUGUI[MiningTools.Count];
        private readonly Button[] toolButtons = new Button[MiningTools.Count];
        private readonly TextMeshProUGUI[] upgradeLabels = new TextMeshProUGUI[UpgradeCatalog.AxisCount];
        private readonly Button[] upgradeButtons = new Button[UpgradeCatalog.AxisCount];
        private RectTransform modal, gameplay;
        private FieldMenu displayedMenu;
        private EventSystem events;
        private float nextRefresh;
        private (int slot, MaterialId target, MaterialId bin, bool shop, int inventory, int freight,
            MiningTool active, FieldMenu menu, int upgrades, int machine, int language) last;
        public bool EditingAddress => address && address.isFocused;
        private bool initialized, showPerformance;
        private int measuredFrames, staticLanguage = -1;
        private float sampleTime, fps;

        private Punch orderPunch;
        private CountUp creditCounter;
        private Image flash;
        private int seenContracts = -1;
        private Toaster toaster;
        private float seenMessage = -10;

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
                }
                seenContracts = freight.CompletedContracts;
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
            for (int i = 0; i < ChipMaterials.Length; i++)
            {
                var chip = Panel(root, "Rohstoff", new Vector2(0,1), new Vector2(22,-46 - i*38), new Vector2(178,33), UiKit.Navy);
                UiKit.Round(chip.GetComponent<Image>(), 16);
                var gem = Panel(chip, "Symbol", new Vector2(0,.5f), new Vector2(18,0), new Vector2(13,13), ChipColors[i]);
                gem.localRotation = Quaternion.Euler(0,0,45);
                chipNames[i] = Label(chip, 34, 3, 100, 27, 14, Paper, TextRole.Value, true);
                chipAmounts[i] = Label(chip, 134, 3, 36, 27, 15, Paper, TextRole.Value, true, TextAlignmentOptions.MidlineRight);
            }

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
            var belt = Rect(root,"Ausrüstung",bottom,new Vector2(0,14),new Vector2(372,80));
            for (int i = 0; i < 4; i++)
            {
                int x = i * 94;
                outlines[i] = Box(belt,x,0,86,80,UiKit.NavyLight);
                UiKit.Round(outlines[i], 12);
                var tileImage = Box(outlines[i].rectTransform,3,3,80,74,DarkInk);
                UiKit.Round(tileImage, 10);
                var tile = tileImage.rectTransform;
                Label(tile,6,2,17,17,13,Paper,TextRole.Value,true).text = (i+1).ToString();
                var glyph = Rect(tile,"Symbol",new Vector2(0,1),new Vector2(23,-6),new Vector2(34,34))
                    .gameObject.AddComponent<EquipmentGlyph>();
                glyph.Slot = i;
                glyph.raycastTarget = false;
                quantities[i] = Label(tile,44,2,30,18,14,Paper,TextRole.Value,true,TextAlignmentOptions.MidlineRight);
                beltCaptions[i] = Label(tile,3,50,74,20,12,Muted,TextRole.Caption,true,TextAlignmentOptions.Center);
            }
            // Action hint above the hotbar: grows with its text, both languages fit.
            var help = Panel(root,"Aktion",bottom,new Vector2(0,104),new Vector2(400,30),UiKit.Navy);
            help.pivot = new Vector2(.5f, 0);
            UiKit.Round(help.GetComponent<Image>(), 15);
            hint = Label(help,6,1,388,28,15,Paper,TextRole.Hint,false,TextAlignmentOptions.Center);
            var hintBox = help.gameObject.AddComponent<AutoBox>();
            hintBox.Label = hint;
            hintBox.MinWidth = 300;
            hintBox.MaxWidth = 760;
            BuildCrosshair(root);

            // Left column from the top: brand, ore chips, gauges, info box. The bottom row belongs to the hotbar.
            var gauges = Rect(root, "Anzeigen", new Vector2(0,1), new Vector2(22,-204), new Vector2(300,74));
            packBar = Gauge(gauges, 0, new Color32(255,158,36,255), out packLabel);
            planetBar = Gauge(gauges, 40, new Color32(51,219,224,255), out planetLabel);
            // Info box: keys as chips, then backpack, cabin, beam and crew status. Grows downwards.
            var pocket = Panel(root, "Inventartaste", new Vector2(0,1), new Vector2(22,-286), new Vector2(420,96), UiKit.Navy);
            pocket.pivot = new Vector2(0,1);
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
            BuildMenu(screen);
            gameObject.AddComponent<BankMenu>().Initialize(mining, screen);
            Settings = gameObject.AddComponent<SettingsPanel>();
            Settings.Initialize(mining, screen, font);
            Ending = gameObject.AddComponent<EndingScreen>();
            Ending.Initialize(mining, screen, font);
            gameObject.AddComponent<GameMenus>().Initialize(mining, screen, font);
        }

        private void BuildMenu(RectTransform root)
        {
            events = EventSystem.current;
            if (!events)
            {
                var host = new GameObject("Menü-Eingabe",typeof(EventSystem),typeof(InputSystemUIInputModule));
                host.transform.SetParent(root,false);
                events = host.GetComponent<EventSystem>();
            }
            modal = Panel(root,"Feldmenü",new Vector2(.5f,.5f),Vector2.zero,new Vector2(620,660),Ink);
            UiKit.Round(modal.GetComponent<Image>(), 30);
            modal.gameObject.AddComponent<UiFader>();
            modal.gameObject.AddComponent<FitToScreen>();
            menuTitle = Label(modal,22,14,330,44,30,Paper,TextRole.Title,true);
            wallet = Label(modal,360,20,236,30,18,Mint,TextRole.Value,true,TextAlignmentOptions.MidlineRight);
            staticModal[0] = Label(modal,22,74,190,22,14,Mint,TextRole.Heading,true);
            staticModal[1] = Label(modal,230,74,368,22,14,Mint,TextRole.Heading,true);
            holdings = Label(modal,22,104,196,180,14,Paper,TextRole.Body,false,TextAlignmentOptions.TopLeft);
            for (int i = 0; i < MiningTools.Count; i++)
            {
                var tool = (MiningTool)i;
                var row = Box(modal,230,100+i*30,368,27,Slate);
                toolButtons[i] = MenuButton(row, () => mining.ChooseTool(tool));
                toolLabels[i] = Label(row.rectTransform,10,1,350,25,13,Paper,TextRole.Value);
            }
            staticModal[2] = Label(modal,230,286,368,22,14,Mint,TextRole.Heading,true);
            for (int i = 0; i < upgradeLabels.Length; i++)
            {
                var axis = (UpgradeAxis)i;
                var row = Box(modal,230,312+i*46,368,42,Slate);
                upgradeButtons[i] = MenuButton(row, () => mining.ChooseUpgrade(axis));
                upgradeLabels[i] = Label(row.rectTransform,10,2,350,38,12,Paper,TextRole.Body);
            }
            footer = Label(modal,22,456,576,36,13,Muted,TextRole.Body);
            var close = Box(modal,22,500,170,34,Slate);
            MenuButton(close, () => mining.CloseMenu());
            staticModal[3] = Label(close.rectTransform,6,1,158,32,15,Paper,TextRole.Value,true,TextAlignmentOptions.Center);
            staticModal[4] = Label(modal,204,500,394,34,13,Muted,TextRole.Hint,false,TextAlignmentOptions.MidlineRight);
            crewStatus = Label(modal,22,544,576,22,13,Mint,TextRole.Value);
            address = AddressField(modal);
            var hostButton = Box(modal,22,574,160,34,Slate);
            MenuButton(hostButton, () =>
            {
                if (mining.Crew.Hosting || mining.Crew.IsGuest) mining.Crew.StopSession();
                else mining.Crew.Host();
            });
            crewButton = Label(hostButton.rectTransform,6,1,148,32,14,Paper,TextRole.Value,true,TextAlignmentOptions.Center);
            var join = Box(modal,434,574,164,34,Slate);
            MenuButton(join, () => mining.Crew.Join(address.text));
            staticModal[5] = Label(join.rectTransform,6,1,152,32,14,Paper,TextRole.Value,true,TextAlignmentOptions.Center);
            staticModal[6] = Label(modal,22,616,576,30,12,Muted,TextRole.Hint);
            modal.gameObject.SetActive(false);
        }

        /// <summary>Texts of the modal that only change with the language.</summary>
        private void TranslateModal()
        {
            if (staticLanguage == Localization.Revision) return;
            staticLanguage = Localization.Revision;
            staticModal[0].text = Localization.Text("inv.resources");
            staticModal[1].text = Localization.Text("inv.tools");
            staticModal[2].text = Localization.Text("inv.upgrades");
            staticModal[3].text = Localization.Text("inv.close");
            staticModal[4].text = UiText.Keys(Localization.Text("inv.keys"));
            staticModal[5].text = Localization.Text("inv.join");
            staticModal[6].text = UiText.Keys(Localization.Text("inv.saveHint"));
            tipHeading.text = Localization.Text("hud.nextStep");
            for (int i = 0; i < chipNames.Length; i++) chipNames[i].text = ChipMaterials[i].Name();
            for (int i = 1; i < beltCaptions.Length; i++) beltCaptions[i].text = Materials[i].Name();
            for (int i = 0; i < compassMarks.Length; i++) compassMarks[i].text = Localization.Text("compass." + i);
        }

        private TMP_InputField AddressField(RectTransform panel)
        {
            var field = Box(panel,192,574,232,34,Slate);
            field.raycastTarget = true;
            var input = field.gameObject.AddComponent<TMP_InputField>();
            var value = Label(field.rectTransform,8,0,216,34,16,Paper,TextRole.Value);
            input.textViewport = field.rectTransform;
            input.textComponent = value;
            input.lineType = TMP_InputField.LineType.SingleLine;
            input.characterValidation = TMP_InputField.CharacterValidation.None;
            input.characterLimit = 45;
            input.text = "127.0.0.1";
            return input;
        }

        private static Button MenuButton(Image image, UnityEngine.Events.UnityAction action)
        {
            image.raycastTarget = true;
            UiKit.Round(image, Mathf.Min(22, image.rectTransform.sizeDelta.y / 2));
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            UiKit.Tint(button);
            button.onClick.AddListener(action);
            image.gameObject.AddComponent<ButtonJuice>();
            return button;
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
            var planet = PlanetProgress.Measure(mining.Planet.Data.InitialCount, cargo, carried);
            var text = new System.Text.StringBuilder(256);
            text.Append("<b>").Append(UiText.Keys(Localization.Text("hud.keysLine"))).Append("</b>\n<color=#DAE0F8>")
                .Append(Localization.Format("hud.pack", pack.Amount / unit, pack.Capacity / unit, Localization.Text("shape." + (int)mining.Profile))).Append('\n')
                .Append(Localization.Format("hud.flight", planet.InFlight / unit, planet.AtElevator / unit)).Append('\n')
                .Append(UiText.Keys(BeamStatus())).Append('\n').Append(mining.Crew.Status);
            if (showPerformance) text.Append("   ·   ").Append(Localization.Format("hud.fps", fps));
            info.text = text.Append("</color>").ToString();
            orbit.text = Localization.Format("hud.orbit", planet.OrbitFraction * 100);
            string step = Onboarding.NextStep(new OnboardingState(pack.Amount / unit, planet.AtElevator / unit,
                cargo.TotalDelivered / unit, cargo.CompletedContracts, cargo.Credits, CheapestUpgrade(),
                UpgradesBought(), mining.Beams != null && mining.Beams.Unlocked, mining.Beams != null && mining.Beams.HasHopper));
            tipPanel.gameObject.SetActive(step != null);
            if (step != null) tip.text = step;
            for (int i = 0; i < chipAmounts.Length; i++) chipAmounts[i].text = (pack.AmountOf(ChipMaterials[i]) / unit).ToString();
            float fill = pack.Capacity > 0 ? (float)pack.Amount / pack.Capacity : 0;
            packBar.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Mathf.Max(10, GaugeWidth * fill));
            packLabel.text = $"{pack.Amount / unit} / {pack.Capacity / unit} m³";
            planetBar.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,
                Mathf.Max(10, GaugeWidth * Mathf.Clamp01((float)planet.OrbitFraction)));
            planetLabel.text = Localization.Format("hud.planet", planet.OrbitFraction * 100);
            crewStatus.text = mining.Crew.Paired ? Localization.Format("inv.partner", mining.Crew.Status, mining.Crew.PartnerLoad / unit) : mining.Crew.Status;
            crewButton.text = Localization.Text(mining.Crew.Hosting || mining.Crew.IsGuest ? "inv.disconnect" : "inv.host");
            var planner = mining.Planner;
            if (planner && planner.Active != Mining.BuildChoice.None && displayedMenu == FieldMenu.Closed && !menuChanged)
            {
                // Build mode: what is placed, why the preview is red (or that it is clear), and the controls.
                hint.text = $"{planner.Title}  ·  <color={(planner.HasTarget && planner.Preview.Valid ? "#7CFFA0" : "#FF8A80")}>{planner.Status}</color>\n" +
                    $"<size=85%>{UiText.Keys(planner.Hint)}</size>";
                initialized = false;
                return;
            }
            var state = (mining.Equipment.Slot, mining.Target, mining.Bin ? mining.Bin.Material : MaterialId.None,
                mining.AtWorkshop || mining.AtPad || mining.NearVehicle != null || mining.Riding != null, pack.Revision, cargo.Revision, mining.Equipment.Tools.Active, mining.Menu,
                mining.Equipment.Upgrades.Revision,
                mining.AimedRobot ? mining.AimedRobot.Robot.Revision : mining.AtHopper ? -2 - mining.Beams.Chain.Revision
                    : mining.AtPump ? -100000 - mining.Pump.Pump.Revision : mining.AimingAtPlant ? -3 : -1, Localization.Revision);
            if (initialized && last.Equals(state)) return;
            last = state;
            initialized = true;
            displayedMenu = mining.Menu;
            bool open = displayedMenu == FieldMenu.Inventory;
            gameplay.gameObject.SetActive(displayedMenu == FieldMenu.Closed);
            modal.gameObject.SetActive(open);
            if (!open && displayedMenu != FieldMenu.Closed) return;
            if (open)
            {
                bool shop = displayedMenu == FieldMenu.Workshop;
                menuTitle.text = Localization.Text(shop ? "inv.bankTitle" : "inv.title");
                wallet.text = Localization.Format("inv.credits", cargo.Credits);
                var stock = new System.Text.StringBuilder();
                foreach (var resource in cargo.Program.Materials)
                {
                    long amount = pack.AmountOf(resource.Id) / unit;
                    if (amount > 0 || resource.Id == MaterialId.Soil || resource.Id == MaterialId.Stone)
                        stock.Append(resource.Name).Append("  <b>").Append(amount).Append(" m³</b>\n");
                }
                holdings.text = stock.ToString();
                for (int i = 0; i < toolLabels.Length; i++)
                {
                    var tool = (MiningTool)i;
                    var spec = MiningTools.Spec(tool);
                    bool owned = mining.Equipment.Tools.Owns(tool);
                    string action = Localization.Text(tool == last.active ? "inv.equipped" : owned ? "inv.equip" : "inv.atBank");
                    toolLabels[i].text = $"{(i < 3 ? i + 1 : i + 4)}   <b>{spec.Name}</b>   ·   {action}";
                    toolButtons[i].interactable = owned || (shop && cargo.Credits >= spec.Price);
                }
                var upgrades = mining.Equipment.Upgrades;
                for (int i = 0; i < upgradeLabels.Length; i++)
                {
                    var axis = (UpgradeAxis)i;
                    int level = upgrades.Level(axis), max = upgrades.Catalog.MaxLevel(axis);
                    string next = upgrades.IsMaxed(axis) ? Localization.Text("inv.maxed")
                        : Localization.Format("inv.next", Describe(axis, upgrades.Catalog.Step(axis, level + 1).Value)) + "   ·   " +
                          (shop ? Localization.Format("inv.credits", upgrades.NextPrice(axis)) : Localization.Text("inv.nextAtBank"));
                    upgradeLabels[i].text = $"{i+4}   <b>{upgrades.Catalog.Name(axis)}</b>   {Localization.Format("inv.level", level, max)}  ·  " +
                        $"{Describe(axis, upgrades.Catalog.Step(axis, level).Value)}\n{next}";
                    upgradeButtons[i].interactable = shop && !upgrades.IsMaxed(axis) && cargo.Credits >= upgrades.NextPrice(axis);
                }
                footer.text = Localization.Text(shop ? "inv.footerShop" : "inv.footer");
                if (menuChanged) events.SetSelectedGameObject(toolButtons[(int)last.active].gameObject);
                return;
            }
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
            flight.text = cargo.Flying == MaterialId.None ? Localization.Text("hud.fullLaunches")
                : cargo.Returning ? Localization.Text("hud.cabinDown") : Localization.Format("hud.cabinUp", cargo.Flying.Name());
            beltCaptions[0].text = MiningTools.Spec(last.active).Name;
            for (int i = 0; i < outlines.Length; i++)
            {
                outlines[i].color = i == last.slot ? (Color)UiKit.Selection : UiKit.NavyLight;
                if (i > 0) quantities[i].text = (pack.AmountOf(Materials[i]) / unit).ToString();
            }
            hint.text = UiText.Keys(Hint(cargo, pack));
        }

        private string Hint(EarthFreight cargo, HarvestInventory pack)
        {
            const long unit = HarvestInventory.CubicMetre;
            if (mining.Riding != null) return Localization.Text("vehicle.riding");
            if (mining.AtPad) return Localization.Text(mining.Location == Station.CrewLocation.Planet ? "teleport.toStation" : "teleport.toPlanet");
            if (mining.NearVehicle != null) return Localization.Format("vehicle.mount", global::PlanetHarvest.Vehicles.VehicleBay.Spec(mining.NearVehicle.Value).Name);
            if (last.shop) return Localization.Text("hint.openBank");
            if (mining.AimingAtPlant) return Localization.Text(pack.Free < unit ? "hint.packFull" : "hint.harvestPlant");
            if (mining.AtPump)
            {
                var pump = mining.Pump.Pump;
                return !pump.Built ? Localization.Format("hint.buildPump", mining.Pump.Settings.PumpPrice)
                    : pump.Tank.Amount > 0 ? Localization.Format("hint.takeWater", pump.Tank.Amount / unit)
                    : pump.State == Logistics.PumpState.Dry ? Localization.Text("hint.lakeEmpty") : Localization.Text("hint.pumpToggle");
            }
            if (mining.AimedRobot)
            {
                var robot = mining.AimedRobot.Robot;
                string phase = Localization.Text(robot.State switch
                {
                    Machines.RobotState.Working => "robot.working", Machines.RobotState.Full => "robot.full",
                    Machines.RobotState.Finished => "robot.finished", _ => "robot.stopped"
                });
                return robot.Hopper.Amount > 0
                    ? Localization.Format("hint.robotTake", robot.Hopper.Amount / unit, phase, robot.Progress * 100)
                    : Localization.Format("hint.robotToggle", phase, robot.Progress * 100);
            }
            if (mining.AtHopper) return Localization.Text(mining.Beams.Chain.Hopper.Free < unit ? "hint.hopperFull" : "hint.hopperLoad");
            if (last.bin != MaterialId.None)
                return cargo.Container(last.bin).Free == 0 ? Localization.Text("hint.binWaiting")
                    : pack.AmountOf(last.bin) > 0 ? Localization.Format("hint.binLoad", last.bin.Name())
                    : cargo.Container(last.bin).Amount > 0 ? Localization.Text("hint.binPartial") : Localization.Format("hint.binEmpty", last.bin.Name());
            if (pack.Free < unit) return Localization.Text("hint.packFullUnload");
            if (last.target != MaterialId.None)
                return last.slot == 0 ? Localization.Format("hint.mine", last.target.Name()) : Localization.Text("hint.equipTool");
            if (mining.Location == Station.CrewLocation.Station) return Localization.Text("teleport.aboard");
            return Localization.Text("hint.default");
        }

        private long CheapestUpgrade()
        {
            var upgrades = mining.Equipment.Upgrades;
            long cheapest = long.MaxValue;
            for (int i = 0; i < UpgradeCatalog.AxisCount; i++)
                if (!upgrades.IsMaxed((UpgradeAxis)i)) cheapest = System.Math.Min(cheapest, upgrades.NextPrice((UpgradeAxis)i));
            return cheapest;
        }

        private int UpgradesBought()
        {
            int bought = 0;
            for (int i = 0; i < UpgradeCatalog.AxisCount; i++) bought += mining.Equipment.Upgrades.Level((UpgradeAxis)i);
            return bought;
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
            Panel(root, "Visier", centre, Vector2.zero, new Vector2(4, 4), Paper);
            for (int i = 0; i < 4; i++)
            {
                var dash = Panel(root, "Visierbogen", centre, Vector2.zero, new Vector2(9, 3), Paper);
                dash.localRotation = Quaternion.Euler(0, 0, 45 + i * 90);
                dash.anchoredPosition = (Vector2)(dash.localRotation * Vector3.right) * 13;
                dash.localRotation *= Quaternion.Euler(0, 0, 90);
            }
        }

        private string BeamStatus()
        {
            var beams = mining.Beams;
            if (beams == null) return string.Empty;
            if (!beams.Unlocked) return Localization.Text("beam.locked");
            if (!beams.HasHopper) return Localization.Format("beam.buildHopper", beams.NextPrice);
            string link = Localization.Text(beams.MastCount == 0 ? "beam.noMast" : beams.Connected ? "beam.linked" : "beam.unlinked");
            string jam = beams.Chain.Blocked ? Localization.Text("beam.jam") : string.Empty;
            return Localization.Format("beam.status", beams.MastCount, link, beams.Chain.LumpCount, jam);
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
}
