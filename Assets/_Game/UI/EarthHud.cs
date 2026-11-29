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
    [RequireComponent(typeof(EarthMining))]
    public sealed class EarthHud : MonoBehaviour
    {
        private static readonly Color32 Ink = UiKit.Ink;
        private static readonly Color32 Slate = UiKit.Slate;
        private static readonly Color32 Paper = UiKit.Paper;
        private static readonly Color32 Muted = UiKit.Muted;
        private static readonly Color32 Mint = UiKit.Mint;
        private static readonly MaterialId[] Materials = { MaterialId.None, MaterialId.Soil, MaterialId.Stone, MaterialId.IronOre };
        private static readonly string[] Names = { "Handbohrer", "Erde", "Stein", "Eisenerz" };
        private readonly Image[] outlines = new Image[4];
        // Ore chips top left, in the colours of the terrain veins (art bible).
        private static readonly MaterialId[] ChipMaterials = { MaterialId.CopperOre, MaterialId.IronOre, MaterialId.Quartz, MaterialId.Crystal };
        private static readonly string[] ChipSymbols = { "Cu", "Fe", "Qz", "Xc" };
        private static readonly Color32[] ChipColors =
        {
            new Color32(51,219,224,255), new Color32(255,158,36,255), new Color32(236,220,255,255), new Color32(247,107,219,255)
        };
        private readonly TextMeshProUGUI[] chipAmounts = new TextMeshProUGUI[4];
        private Image packBar, planetBar;
        private TextMeshProUGUI packLabel, planetLabel;
        private const float GaugeWidth = 230, ContractBarWidth = 180, CompassHalfWidth = 170;
        private RectTransform compass, tipPanel;
        private TextMeshProUGUI tip;
        private readonly RectTransform[] compassMarks = new RectTransform[8];
        private static readonly string[] CompassNames = { "N", "NO", "O", "SO", "S", "SW", "W", "NW" };
        private readonly TextMeshProUGUI[] quantities = new TextMeshProUGUI[4];
        private EarthMining mining;
        private TMP_FontAsset font;
        private TextMeshProUGUI level, title, instruction, progress, soil, stone, flight, hint;
        private Image bar;
        private TextMeshProUGUI telemetry, crewStatus, crewButton, keyHint;
        public SettingsPanel Settings { get; private set; }
        public EndingScreen Ending { get; private set; }
        private TMP_InputField address;
        private TextMeshProUGUI beltTool, menuTitle, wallet, holdings, footer;
        private readonly TextMeshProUGUI[] toolLabels = new TextMeshProUGUI[MiningTools.Count];
        private readonly Button[] toolButtons = new Button[MiningTools.Count];
        private readonly TextMeshProUGUI[] upgradeLabels = new TextMeshProUGUI[UpgradeCatalog.AxisCount];
        private readonly Button[] upgradeButtons = new Button[UpgradeCatalog.AxisCount];
        private RectTransform modal, gameplay;
        private FieldMenu displayedMenu;
        private EventSystem events;
        private float nextRefresh;
        private (int slot, MaterialId target, MaterialId bin, bool shop, int inventory, int freight,
            MiningTool active, FieldMenu menu, int upgrades, int machine) last;
        public bool EditingAddress => address && address.isFocused;
        private bool initialized, showPerformance;
        private int measuredFrames;
        private float sampleTime, fps;

        private Punch orderPunch;
        private CountUp creditCounter;
        private RectTransform toast;
        private TextMeshProUGUI toastLabel;
        private Image flash;
        private int seenContracts = -1;
        private float toastUntil;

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
                    toastLabel.text = Localization.Format("hud.contractDone", done.BonusCredits);
                    toast.gameObject.SetActive(true);
                    toast.GetComponent<Punch>().Play();
                    orderPunch.Play();
                    toastUntil = Time.unscaledTime + 3.5f;
                }
                seenContracts = freight.CompletedContracts;
                if (toast.gameObject.activeSelf && Time.unscaledTime > toastUntil) toast.gameObject.SetActive(false);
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
            canvas.AddComponent<GraphicRaycaster>();
            var root = (RectTransform)new GameObject("Spielanzeige", typeof(RectTransform)).transform;
            root.SetParent(screen, false);
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = root.offsetMax = Vector2.zero;
            gameplay = root;

            // Layout after the visual reference (Docs/Art/ART_BIBLE.md): brand + ore chips top left, compass top
            // centre, contract top right, bars bottom left, hotbar bottom centre.
            var brand = Rect(root, "Marke", new Vector2(0,1), new Vector2(22,-14), new Vector2(260,26));
            var ring = Panel(brand, "Planetensymbol", new Vector2(0,.5f), new Vector2(9,0), new Vector2(16,16), Mint);
            UiKit.Round(ring.GetComponent<Image>(), 8);
            var brandLabel = Label(brand, 30, 0, 230, 26, 17, Paper, true);
            brandLabel.text = "PLANET HARVEST";
            for (int i = 0; i < ChipMaterials.Length; i++)
            {
                var chip = Panel(root, "Rohstoff", new Vector2(0,1), new Vector2(22,-46 - i*36), new Vector2(150,31), UiKit.Navy);
                UiKit.Round(chip.GetComponent<Image>(), 15);
                var gem = Panel(chip, "Symbol", new Vector2(0,.5f), new Vector2(18,0), new Vector2(13,13), ChipColors[i]);
                gem.localRotation = Quaternion.Euler(0,0,45);
                Label(chip, 34, 3, 40, 25, 16, Paper, true).text = ChipSymbols[i];
                chipAmounts[i] = Label(chip, 70, 3, 68, 25, 16, Paper, true, TextAlignmentOptions.MidlineRight);
            }

            var order = Panel(root, "Lieferauftrag", Vector2.one, new Vector2(-22,-16), new Vector2(312,168), UiKit.Navy);
            UiKit.Round(order.GetComponent<Image>());
            orderPunch = order.gameObject.AddComponent<Punch>();
            level = Label(order, 18,10,276,17,12,Mint,true);
            title = Label(order, 17,28,280,32,25,Paper,true);
            instruction = Label(order, 18,62,280,22,15,Paper);
            var track = Box(order, 18,92,180,8,UiKit.NavyLight);
            UiKit.Round(track, 4);
            bar = Box(order, 18,92,180,8,UiKit.Selection);
            UiKit.Round(bar, 4);
            progress = Label(order, 204,82,92,28,15,Muted,true,TextAlignmentOptions.MidlineRight);
            Box(order, 18,114,276,1,UiKit.NavyLight);
            soil = Label(order,18,120,276,17,14,Paper);
            stone = Label(order,18,139,150,17,14,Paper,true);
            creditCounter = stone.gameObject.AddComponent<CountUp>();
            flight = Label(order,150,139,144,17,12,Muted,false,TextAlignmentOptions.MidlineRight);

            tipPanel = Panel(root, "Nächster Schritt", Vector2.one, new Vector2(-22,-192), new Vector2(312,58), new Color32(255,210,63,235));
            UiKit.Round(tipPanel.GetComponent<Image>());
            Label(tipPanel, 14, 5, 284, 14, 11, new Color32(28,33,64,255), true).text = "NÄCHSTER SCHRITT";
            tip = Label(tipPanel, 14, 19, 288, 36, 13, new Color32(28,33,64,255));
            tip.textWrappingMode = TextWrappingModes.Normal;
            BuildCompass(root);

            var bottom = new Vector2(.5f,0);
            var belt = Rect(root,"Ausrüstung",bottom,new Vector2(0,14),new Vector2(372,80));
            for (int i = 0; i < 4; i++)
            {
                int x = i * 94;
                outlines[i] = Box(belt,x,0,86,80,UiKit.NavyLight);
                UiKit.Round(outlines[i], 12);
                var tileImage = Box(outlines[i].rectTransform,3,3,80,74,new Color32(28,33,64,255));
                UiKit.Round(tileImage, 10);
                var tile = tileImage.rectTransform;
                Label(tile,6,2,17,17,13,Paper,true).text = (i+1).ToString();
                var glyph = Rect(tile,"Symbol",new Vector2(0,1),new Vector2(23,-6),new Vector2(34,34))
                    .gameObject.AddComponent<EquipmentGlyph>();
                glyph.Slot = i;
                glyph.raycastTarget = false;
                quantities[i] = Label(tile,44,2,30,18,14,Paper,true,TextAlignmentOptions.MidlineRight);
                var caption = Label(tile,0,50,80,20,12,Muted,true,TextAlignmentOptions.Center);
                caption.text = Names[i];
                if (i == 0) beltTool = caption;
            }
            var help = Panel(root,"Aktion",bottom,new Vector2(0,104),new Vector2(400,30),UiKit.Navy);
            UiKit.Round(help.GetComponent<Image>(), 15);
            hint = Label(help,6,1,388,28,15,Paper,false,TextAlignmentOptions.Center);
            BuildCrosshair(root);

            var gauges = Rect(root, "Anzeigen", Vector2.zero, new Vector2(22,18), new Vector2(300,74));
            packBar = Gauge(gauges, 0, new Color32(255,158,36,255), out packLabel);
            planetBar = Gauge(gauges, 40, new Color32(51,219,224,255), out planetLabel);
            var pocket = Panel(root, "Inventartaste", Vector2.zero, new Vector2(22,100), new Vector2(300,96), UiKit.Navy);
            UiKit.Round(pocket.GetComponent<Image>());
            keyHint = Label(pocket,12,4,280,22,13,Paper,true);
            telemetry = Label(pocket,12,27,284,66,12,Muted,false,TextAlignmentOptions.TopLeft);
            toast = Panel(root, "Meldung", new Vector2(.5f,1), new Vector2(0,-64), new Vector2(420,52), UiKit.Selection);
            UiKit.Round(toast.GetComponent<Image>(), 26);
            toast.gameObject.AddComponent<Punch>();
            toastLabel = Label(toast, 10, 6, 400, 40, 22, new Color32(30,30,70,255), true, TextAlignmentOptions.Center);
            toast.gameObject.SetActive(false);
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
            modal = Panel(root,"Feldmenü",new Vector2(.5f,.5f),Vector2.zero,new Vector2(590,652),Ink);
            UiKit.Round(modal.GetComponent<Image>(), 30);
            modal.gameObject.AddComponent<UiFader>();
            menuTitle = Label(modal,22,16,320,42,30,Paper,true);
            wallet = Label(modal,346,21,218,28,18,Mint,true,TextAlignmentOptions.MidlineRight);
            Label(modal,22,78,183,23,14,Mint,true).text = "ROHSTOFFE";
            Label(modal,221,78,340,23,14,Mint,true).text = "WERKZEUGE";
            holdings = Label(modal,22,110,188,170,17,Paper,false,TextAlignmentOptions.TopLeft);
            for (int i = 0; i < MiningTools.Count; i++)
            {
                var tool = (MiningTool)i;
                var row = Box(modal,221,107+i*59,347,52,Slate);
                toolButtons[i] = MenuButton(row, () => mining.ChooseTool(tool));
                toolLabels[i] = Label(row.rectTransform,10,3,330,46,15,Paper);
            }
            Label(modal,221,292,340,23,14,Mint,true).text = "UPGRADES";
            for (int i = 0; i < upgradeLabels.Length; i++)
            {
                var axis = (UpgradeAxis)i;
                var row = Box(modal,221,320+i*44,347,40,Slate);
                upgradeButtons[i] = MenuButton(row, () => mining.ChooseUpgrade(axis));
                upgradeLabels[i] = Label(row.rectTransform,10,2,330,36,13,Paper);
            }
            footer = Label(modal,22,450,548,28,15,Muted);
            var close = Box(modal,22,492,160,32,Slate);
            MenuButton(close, () => mining.CloseMenu());
            Label(close.rectTransform,5,1,150,30,15,Paper,true,TextAlignmentOptions.Center).text = "Schließen";
            Label(modal,209,494,360,26,14,Muted,false,TextAlignmentOptions.MidlineRight).text = "1–3  Werkzeug   ·   4–6  Upgrade   ·   Esc  Zurück";
            crewStatus = Label(modal,22,531,548,21,14,Mint);
            address = AddressField(modal);
            var hostButton = Box(modal,22,562,150,33,Slate);
            MenuButton(hostButton, () =>
            {
                if (mining.Crew.Hosting || mining.Crew.IsGuest) mining.Crew.StopSession();
                else mining.Crew.Host();
            });
            crewButton = Label(hostButton.rectTransform,4,1,142,31,14,Paper,true,TextAlignmentOptions.Center);
            var join = Box(modal,414,562,154,33,Slate);
            MenuButton(join, () => mining.Crew.Join(address.text));
            Label(join.rectTransform,4,1,146,31,14,Paper,true,TextAlignmentOptions.Center).text = "IP beitreten";
            Label(modal,22,605,548,31,14,Muted).text = "F5  Speichern     F9  Laden     ·     Spielstand liegt beim Host";
            modal.gameObject.SetActive(false);
        }

        private TMP_InputField AddressField(RectTransform panel)
        {
            var field = Box(panel,181,562,224,33,Slate);
            field.raycastTarget = true;
            var input = field.gameObject.AddComponent<TMP_InputField>();
            var value = Label(field.rectTransform,8,0,208,33,16,Paper);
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
            bool menuChanged = displayedMenu != mining.Menu;
            if (!menuChanged && Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + .08f;
            var cargo = mining.Elevator.Freight;
            var pack = mining.Inventory;
            const long unit = HarvestInventory.CubicMetre;
            long carried = pack.Amount + (mining.Crew.Paired ? mining.Crew.PartnerLoad : 0);
            var planet = PlanetProgress.Measure(mining.Planet.Data.InitialCount, cargo, carried);
            telemetry.text = $"Rucksack   {pack.Amount / unit} / {pack.Capacity / unit} m³   ·   {DrillStroke.Name(mining.Profile)}\nIm Flug {planet.InFlight / unit} m³   ·   am Lift {planet.AtElevator / unit} m³\n{BeamStatus()}\n{mining.Crew.Status}";
            if (!string.IsNullOrEmpty(mining.BuildMessage)) telemetry.text += $"   ·   {mining.BuildMessage}";
            soil.text = $"Planet im Orbit   {planet.OrbitFraction * 100:F4} %";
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
            planetLabel.text = $"Planet {planet.OrbitFraction * 100:F2} %";
            if (showPerformance) telemetry.text += $"   ·   {fps:F0} FPS";
            crewStatus.text = mining.Crew.Paired ? $"{mining.Crew.Status}    ·    Partner trägt {mining.Crew.PartnerLoad/unit} m³" : mining.Crew.Status;
            crewButton.text = mining.Crew.Hosting || mining.Crew.IsGuest ? "Trennen" : "Crew hosten";
            var state = (mining.Equipment.Slot, mining.Target, mining.Bin ? mining.Bin.Material : MaterialId.None,
                mining.AtWorkshop || mining.AtPad || mining.NearVehicle != null || mining.Riding != null, pack.Revision, cargo.Revision, mining.Equipment.Tools.Active, mining.Menu,
                mining.Equipment.Upgrades.Revision,
                mining.AimedRobot ? mining.AimedRobot.Robot.Revision : mining.AtHopper ? -2 - mining.Beams.Chain.Revision
                    : mining.AtPump ? -100000 - mining.Pump.Pump.Revision : mining.AimingAtPlant ? -3 : -1);
            var planner = mining.Planner;
            if (planner && planner.Active != Mining.BuildChoice.None && displayedMenu == FieldMenu.Closed && !menuChanged)
            {
                // Build mode: what is placed, why the preview is red (or that it is clear), and the controls.
                hint.text = $"{planner.Title}  ·  <color={(planner.HasTarget && planner.Preview.Valid ? "#7CFFA0" : "#FF8A80")}>{planner.Status}</color>\n<size=80%>{planner.Hint}</size>";
                initialized = false;
                return;
            }
            if (initialized && last.Equals(state)) return;
            last = state;
            initialized = true;
            displayedMenu = mining.Menu;
            bool open = displayedMenu == FieldMenu.Inventory;
            gameplay.gameObject.SetActive(displayedMenu == FieldMenu.Closed);
            modal.gameObject.SetActive(open);
            keyHint.text = Localization.Text("hud.keys") + "     F10";
            if (!open && displayedMenu != FieldMenu.Closed) return;
            if (open)
            {
                bool shop = displayedMenu == FieldMenu.Workshop;
                menuTitle.text = shop ? "Upgrade-Bank" : "Inventar";
                wallet.text = $"{cargo.Credits} Credits";
                var stock = new System.Text.StringBuilder();
                foreach (var resource in cargo.Program.Materials)
                    stock.AppendLine($"{resource.Name}   {pack.AmountOf(resource.Id)/unit} m³");
                holdings.text = stock.ToString();
                for (int i = 0; i < toolLabels.Length; i++)
                {
                    var tool = (MiningTool)i;
                    var spec = MiningTools.Spec(tool);
                    bool owned = mining.Equipment.Tools.Owns(tool);
                    string action = tool == last.active ? "Ausgerüstet" : owned ? "Ausrüsten" : shop ? $"{spec.Price} Credits" : "Upgrade-Bank";
                    toolLabels[i].text = $"{i+1}   <b>{spec.Name}</b>    ·    {action}\n      {spec.Description}";
                    toolButtons[i].interactable = owned || (shop && cargo.Credits >= spec.Price);
                }
                var upgrades = mining.Equipment.Upgrades;
                for (int i = 0; i < upgradeLabels.Length; i++)
                {
                    var axis = (UpgradeAxis)i;
                    int level = upgrades.Level(axis), max = upgrades.Catalog.MaxLevel(axis);
                    string next = upgrades.IsMaxed(axis) ? "Höchste Stufe erreicht"
                        : $"Nächste Stufe {Describe(axis, upgrades.Catalog.Step(axis, level + 1).Value)}   ·   " +
                          (shop ? $"{upgrades.NextPrice(axis)} Credits" : "an der Upgrade-Bank");
                    upgradeLabels[i].text = $"{i+4}   <b>{upgrades.Catalog.Name(axis)}</b>    Stufe {level}/{max}  ·  {Describe(axis, upgrades.Catalog.Step(axis, level).Value)}\n      {next}";
                    upgradeButtons[i].interactable = shop && !upgrades.IsMaxed(axis) && cargo.Credits >= upgrades.NextPrice(axis);
                }
                footer.text = shop ? "Credits erhältst du, sobald eine volle Ladung den Orbit erreicht." : "Neue Werkzeuge und Upgrades gibt es an der Upgrade-Bank in der Raumstation (Teleporter an der Basis).";
                if (menuChanged) events.SetSelectedGameObject(toolButtons[(int)last.active].gameObject);
                return;
            }
            if (menuChanged) events.SetSelectedGameObject(null);
            var contracts = cargo.Contracts;
            var contract = contracts.Current;
            level.text = contract == null ? "AUFTRÄGE ABGESCHLOSSEN"
                : $"AUFTRAG {contracts.Completed + 1} / {contracts.Count}   ·   {contract.Act.ToUpperInvariant()}";
            title.text = contract == null ? "Freier Abbau" : contract.Title;
            instruction.text = contract == null ? "Weitere Lieferungen bringen Credits." : Requirements(cargo, contract);
            float share = contract == null ? 1 : (float)contracts.CurrentProgress / contract.RequiredVolume;
            bar.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Mathf.Max(8, ContractBarWidth * share));
            progress.text = contract == null ? $"{contracts.Count} / {contracts.Count}"
                : $"{contracts.CurrentProgress / unit} / {contract.RequiredVolume / unit} m³";
            creditCounter.Set(cargo.Credits, "Guthaben    {0} Credits");
            flight.text = cargo.Flying == MaterialId.None ? "Voll beladen = Abflug" :
                cargo.Flying.Name() + (cargo.Returning ? " · Rückkehr" : " · Aufstieg");
            beltTool.text = MiningTools.Spec(last.active).Name;
            for (int i = 0; i < outlines.Length; i++)
            {
                outlines[i].color = i == last.slot ? (Color)UiKit.Selection : UiKit.NavyLight;
                if (i > 0) quantities[i].text = (pack.AmountOf(Materials[i]) / unit).ToString();
            }
            if (mining.Riding != null) hint.text = Localization.Text("vehicle.riding");
            else if (mining.AtPad) hint.text = Localization.Text(mining.Location == Station.CrewLocation.Planet ? "teleport.toStation" : "teleport.toPlanet");
            else if (mining.NearVehicle != null) hint.text = Localization.Format("vehicle.mount", global::PlanetHarvest.Vehicles.VehicleBay.Spec(mining.NearVehicle.Value).Name);
            else if (last.shop) hint.text = "E   Upgrade-Bank öffnen";
            else if (mining.AimingAtPlant)
                hint.text = pack.Free < unit ? "Rucksack voll" : "LMB   Pflanze ernten (Biomasse)";
            else if (mining.AtPump)
            {
                var pump = mining.Pump.Pump;
                hint.text = !pump.Built ? $"E   Pumpe bauen ({mining.Pump.Settings.PumpPrice} Credits)"
                    : pump.Tank.Amount > 0 ? $"E   {pump.Tank.Amount / unit} m³ Wasser übernehmen"
                    : pump.State == Logistics.PumpState.Dry ? "Der See ist leer" : "E   Pumpe starten/stoppen";
            }
            else if (mining.AimedRobot)
            {
                var robot = mining.AimedRobot.Robot;
                string phase = robot.State switch
                {
                    Machines.RobotState.Working => "arbeitet", Machines.RobotState.Full => "Trichter voll",
                    Machines.RobotState.Finished => "Bereich fertig", _ => "gestoppt"
                };
                hint.text = robot.Hopper.Amount > 0
                    ? $"E   {robot.Hopper.Amount / unit} m³ übernehmen  ·  {phase} {robot.Progress * 100:F0} %"
                    : $"E   Start/Stopp  ·  {phase} {robot.Progress * 100:F0} %  ·  J abbauen";
            }
            else if (mining.AtHopper) hint.text = mining.Beams.Chain.Hopper.Free < unit ? "Trichter voll · Strahl arbeitet" : "E   Sammeltrichter befüllen";
            else if (last.bin != MaterialId.None)
                hint.text = cargo.Container(last.bin).Free == 0 ? "Voll beladen · wartet auf den Lift"
                    : pack.AmountOf(last.bin) > 0 ? $"E   {last.bin.Name()} einladen" : cargo.Container(last.bin).Amount > 0 ? "E   Teilladung versenden" : $"{last.bin.Name()}container · leer";
            else if (pack.Free < unit) hint.text = "Rucksack voll · am Lift mit E entladen";
            else if (last.target != MaterialId.None)
                hint.text = last.slot == 0 ? $"LMB   {last.target.Name()} abbauen" : "1   Werkzeug ausrüsten";
            else if (mining.Location == Station.CrewLocation.Station) hint.text = Localization.Text("teleport.aboard");
            else hint.text = "LMB  Bohren    ·    R  Form wechseln    ·    E  Verladen";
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
            value = Label(parent, 52, y + 6, (int)GaugeWidth - 16, 20, 14, Paper, true);
            return fill;
        }

        private void BuildCompass(RectTransform root)
        {
            compass = Rect(root, "Kompass", new Vector2(.5f, 1), new Vector2(0, -16), new Vector2(CompassHalfWidth * 2, 30));
            var line = Panel(compass, "Linie", new Vector2(.5f, .5f), new Vector2(0, -2), new Vector2(CompassHalfWidth * 2, 2), new Color32(246,244,222,150));
            line.GetComponent<Image>().raycastTarget = false;
            var marker = Label(compass, (int)CompassHalfWidth - 8, -14, 16, 14, 13, UiKit.Selection, true, TextAlignmentOptions.Center);
            marker.text = "▼";
            for (int i = 0; i < compassMarks.Length; i++)
            {
                bool cardinal = i % 2 == 0;
                var mark = Label(compass, 0, 2, 40, 24, cardinal ? 19 : 13, i == 0 ? (Color)UiKit.Selection : (Color)Paper, cardinal,
                    TextAlignmentOptions.Center);
                mark.text = CompassNames[i];
                compassMarks[i] = mark.rectTransform;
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
                if (shown) compassMarks[i].anchoredPosition = new Vector2(CompassHalfWidth + offset - 20, -2);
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
            if (!beams.Unlocked) return "Traktorstrahl nach dem Landevertrag";
            if (!beams.HasHopper) return $"B  Sammeltrichter bauen ({beams.NextPrice} Cr)";
            string link = beams.MastCount == 0 ? "ohne Mast" : beams.Connected ? "am Lift" : "nicht verbunden";
            string jam = beams.Chain.Blocked ? "  ·  Rückstau" : string.Empty;
            return $"Strahl {beams.MastCount} Masten, {link}, {beams.Chain.LumpCount} m³{jam}   ·   B/N";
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

        private TextMeshProUGUI Label(RectTransform p,int x,int y,int w,int h,int size,Color tint,
            bool bold = false, TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft)
        {
            var label = Rect(p,"Text",Vector2.up,new Vector2(x,-y),new Vector2(w,h)).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font;
            label.fontSize = size;
            label.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            label.color = tint;
            label.alignment = alignment;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.raycastTarget = false;
            if (bold && size >= 20) label.outlineWidth = .12f;
            return label;
        }
    }
}
