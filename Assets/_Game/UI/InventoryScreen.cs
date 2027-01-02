using System.Collections.Generic;
using PlanetHarvest.Audio;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using PlanetHarvest.Progression;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    public enum ResourceFilter { All, Ores, Liquid, Organic }

    /// <summary>
    /// Key chips of the field menus (inventory, skills, logistics, character). Esc/Start, Tab/Select come from
    /// <see cref="InputHints"/>; the tab, act and submit keys are read straight from the device by these screens and
    /// cannot be rebound, so naming an action here would show a wrong key after a rebind. They follow the scheme.
    /// </summary>
    internal static class MenuKeys
    {
        private static bool Pad => InputHints.Scheme == InputScheme.Gamepad;
        public static string Tabs => Pad ? "[LB]/[RB]" : "[Q]/[R]";
        /// <summary>One of the <see cref="Tabs"/> keys went down in this frame (inventory and world map change places).</summary>
        public static bool TabPressed => Keyboard.current?.qKey.wasPressedThisFrame == true || Keyboard.current?.rKey.wasPressedThisFrame == true ||
            Gamepad.current?.leftShoulder.wasPressedThisFrame == true || Gamepad.current?.rightShoulder.wasPressedThisFrame == true;
        /// <summary>Acts on the focused tile of the inventory.</summary>
        public static string Act => Pad ? "[A]" : "[E]";
        /// <summary>Presses the focused button.</summary>
        public static string Submit => Pad ? "[A]" : "[Enter]";
        /// <summary>Buys or picks with the pointer.</summary>
        public static string Click => Pad ? "[A]" : "[" + InputHints.Short("<Mouse>/leftButton") + "]";
        public static string Of(GuideKey key) => "[" + InputHints.Raw(key) + "]";
    }

    /// <summary>
    /// A tile on glass that is chosen with a click (a material of the inventory, a card or a hotbar slot of the build plan):
    /// lighter under pointer and focus, lighter still with a cyan light strip while it is the chosen one.
    /// </summary>
    internal static class CatalogTile
    {
        private static readonly Color Hover = new Color(1.4f, 1.4f, 1.45f), Chosen = new Color(1.65f, 1.75f, 1.9f), ChosenHover = new Color(1.9f, 2f, 2.15f);

        public static Button Make(RectTransform parent, string name, float x, float y, float w, float h, UnityAction action, ButtonVoice voice, out Image light)
        {
            var plate = CasingKit.Tile(parent, name, x, y, w, h);
            plate.raycastTarget = true;
            var button = plate.gameObject.AddComponent<Button>();
            button.targetGraphic = plate;
            Paint(button, false);
            ButtonSound.Give(button, voice);
            if (action != null) button.onClick.AddListener(action);
            light = CasingKit.Box(plate.rectTransform, 12, h - 6, w - 24, 2.5f, CasingKit.Readout);
            light.name = "Leuchte";
            light.enabled = false;
            return button;
        }

        public static void Choose(Button button, Image light, bool chosen)
        {
            if (light.enabled == chosen) return;
            light.enabled = chosen;
            Paint(button, chosen);
        }

        private static void Paint(Button button, bool chosen)
        {
            var colors = button.colors;
            colors.normalColor = chosen ? Chosen : Color.white;
            colors.highlightedColor = colors.selectedColor = chosen ? ChosenHover : Hover;
            colors.pressedColor = CasingKit.KeyDown;
            colors.disabledColor = CasingKit.KeyOff;
            colors.colorMultiplier = 1;
            colors.fadeDuration = .07f;
            button.colors = colors;
        }
    }

    /// <summary>
    /// Inventory (FieldMenu.Inventory) as a window of the "Gehäuse" look (<see cref="CasingFrame"/>): the head with title,
    /// a switch between backpack and logistics, and credits; the page shows the collected resources as a filterable tile grid with
    /// amount badges and the backpack bar (m³), on the right the crew figure (3D preview), equipment slots, active upgrades
    /// and the detail card of the selected tile. The logistics tab is the world map, a menu of its own. The hotbar stays
    /// visible below, key chips on the right. Q/R or the shoulder buttons change between the two, E selects, Esc/B closes.
    /// Tools, upgrades and the look of the figure belong to the station, building to the build plan (#561).
    /// </summary>
    public sealed class InventoryScreen : MonoBehaviour
    {
        public const float Width = 1220, Height = 660;
        // Places in the body of the window (1188 × 578).
        private const float LeftWidth = 700, RightX = 708, RightWidth = 480, PaneH = 484, BarY = 492, BarW = 768, BarH = 86, Edge = 14;
        private const int Columns = 4, MinimumTiles = 12;
        private const float TileW = 160, TileH = 108, TileGap = 8;

        // The three transfer actions are the backpack, the chosen sample and the vehicle next to the hold.
        private const string StowAllName = "Laderaum:Einlagern", StowOneName = "Laderaum:Auswahl", TakeAllName = "Laderaum:Entnehmen";
        private const float SampleW = 112, SampleH = 42, SampleY = 34, SampleSize = 74;
        private const float RigW = 258, RigH = 158, HoldY = 261, HoldW = 244, HoldH = 96, HoldX = (RightWidth - HoldW) * .5f;
        private const float ActionW = HoldX - Edge - 5, ActionH = HoldH, CargoSize = 38;
        private Sprite sampleBay, suitRig, freightBay, packShell;
        private bool painted;
        private Image detailBay;
        private TransferControl packKey, sampleKey, vehicleKey;

        private sealed class TransferControl
        {
            public Button Button;
            public Image Picture;
            public TextMeshProUGUI Label;

            public void Write(string key, bool ready, bool primary = false)
            {
                Button.interactable = ready;
                Label.text = Localization.Text(key);
                Label.color = !ready ? CasingKit.Dim : primary ? CasingKit.Primary : CasingKit.Cream;
            }
        }

        private sealed class Tile
        {
            public MaterialId Material;
            public Button Button;
            public Image Frame, Icon, Light, Colour, Plus, Bay;
            public TextMeshProUGUI Badge;
        }

        private EarthMining mining;
        private CasingWindow window;
        private RectTransform veil, body, gridContent;
        private ScrollRect gridScroll;
        private CasingSwitch tabs, filters;
        private readonly List<Tile> tiles = new List<Tile>();
        private TextMeshProUGUI wallet, resourcesHeading, packPercent, equipmentHeading, upgradesHeading, detailName, detailText, footer;
        private CasingReadout packLoad;
        private TextMeshProUGUI reserve;
        private readonly TextMeshProUGUI[] slotCaptions = new TextMeshProUGUI[3];
        private readonly Image[] slotIcons = new Image[3];
        private readonly Image[] upgradeIcons = new Image[UpgradeCatalog.AxisCount];
        private readonly TextMeshProUGUI[] upgradeNames = new TextMeshProUGUI[UpgradeCatalog.AxisCount];
        private readonly CasingShape[] upgradePips = new CasingShape[UpgradeCatalog.AxisCount];
        private CasingShape toolPips;
        private Image detailIcon, detailFrame, detailColour;
        // Hold of the vehicle in reach (#475): takes the place of the upgrade list while it can be reached.
        private const int HoldChips = 5;
        private RectTransform upgradeGroup, holdGroup;
        private TextMeshProUGUI holdHeading, holdLoad;
        private UiShape holdBar;
        private CasingKey stowAll, stowOne, takeAll;
        private readonly Button[] holdChips = new Button[HoldChips];
        private readonly Image[] holdChipIcons = new Image[HoldChips];
        private readonly TextMeshProUGUI[] holdChipLabels = new TextMeshProUGUI[HoldChips];
        private readonly MaterialId[] holdChipMaterials = new MaterialId[HoldChips];
        /// <summary>The hold panel is shown (tests).</summary>
        public bool HoldShown => holdGroup && holdGroup.gameObject.activeSelf;
        private UiShape packBar;
        private RawImage figure;
        private InventoryPreview preview;
        private HotbarView hotbar;
        private bool open;
        private float nextRefresh;
        private int language = -1, footerShown = -1, shownSignature;
        private MaterialId selected = MaterialId.None;
        private readonly List<MaterialId> visible = new List<MaterialId>(MinimumTiles);

        public ResourceFilter Filter { get; private set; }
        /// <summary>Resource tiles with content in the current filter (tests).</summary>
        public int ResourceTiles => visible.Count;
        public RectTransform Root => veil;
        public bool PreviewRendering => preview && figure && figure.texture && open;

        public void Initialize(EarthMining owner, RectTransform screen)
        {
            mining = owner;
            window = CasingFrame.Window(screen, "Inventar", new Vector2(Width, Height), WindowPlace.Centre, () => mining.CloseMenu());
            veil = window.Root;
            body = window.Main;
            sampleBay = DeviceArtLibrary.Get("Inventar/SampleBay");
            suitRig = DeviceArtLibrary.Get("Inventar/SuitRig");
            freightBay = DeviceArtLibrary.Get("Inventar/FreightBay");
            packShell = DeviceArtLibrary.Get("Trichter/PackShell");
            painted = sampleBay && suitRig && freightBay && packShell;
            BuildHeader();
            BuildBackpack();
            // The hotbar is the one of the HUD, on a glass of its own. Smaller than there, so all ten tiles (with dynamite) fit.
            var glass = CasingKit.Pane(body, "Hotbar-Glas", 0, BarY, BarW, BarH, false).rectTransform;
            hotbar = HotbarView.Create(glass, UiKit.Font, "Inventar-Hotbar", new Vector2(9.5f, 8));
            var bar = (RectTransform)hotbar.transform;
            bar.anchorMin = bar.anchorMax = bar.pivot = Vector2.zero;
            bar.localScale = Vector3.one * .74f;
            footer = CasingKit.Text(body, "Tasten", BarW + 16, BarY + (BarH - 40) / 2, RightX + RightWidth - BarW - 20, 40, 14, CasingKit.Cream,
                TextRole.Hint, true, TextAlignmentOptions.MidlineRight);
            preview = InventoryPreview.Create(mining.Elevator ? mining.Elevator.Models : null);
            preview.transform.SetParent(transform, true);
            figure.texture = preview.Texture;
        }

        private void BuildHeader()
        {
            // The logistics overview (#301) is a menu of its own; the same keys lead back here.
            tabs = CasingControls.Switch(window.Head, "Reiter", TabLeft, 8, 360, 42, 2, i =>
            {
                if (i == 0) Focus();
                else mining.OpenMenu(FieldMenu.Logistics);
            });
            tabs.Buttons[0].name = "Reiter:Rucksack";
            tabs.Buttons[1].name = LogisticsTabName;
            TabIcon(0, Icon.Backpack);
            TabIcon(1, Icon.ActFlow);
            tabs.Set(0);
            var purse = CasingKit.Sunk(window.Head, "Kontostand", 0, 0, 170, 36).rectTransform;
            CasingFrame.Corner(purse, 60, 11);
            CasingKit.Picture(purse, "Credits-Symbol", IconKit.Get(Icon.Credits), 12, 7, 22, 22, Color.white);
            wallet = CasingKit.Text(purse, "Guthaben", 42, 1, 116, 34, 19, CasingKit.Readout, TextRole.Value, true);
            CasingFrame.Span(window.Title.rectTransform, CasingKit.Pad + 6, 11, Width - TabLeft + 12, 36);
        }

        // The two tabs stand behind the title.
        private const float TabLeft = 236;
        /// <summary>Name of the logistics tab (test contract).</summary>
        public const string LogisticsTabName = "Reiter:Logistik";

        /// <summary>Symbol at the left end of a tab; the word keeps the rest.</summary>
        private void TabIcon(int index, Icon icon)
        {
            CasingKit.Picture((RectTransform)tabs.Buttons[index].transform, "Reiter-Symbol", IconKit.Get(icon, CasingKit.Cream), 14, 7, 20, 20, Color.white);
            var word = tabs.Labels[index].rectTransform;
            word.anchoredPosition = new Vector2(42, 0);
            word.sizeDelta = new Vector2(122, word.sizeDelta.y);
            tabs.Labels[index].alignment = TextAlignmentOptions.MidlineLeft;
        }

        /// <summary>Heading of a block on the glass: symbol and words.</summary>
        private static TextMeshProUGUI Heading(RectTransform parent, Icon icon, float x, float y, float w)
        {
            CasingKit.Picture(parent, "Symbol", IconKit.Get(icon, CasingKit.Readout), x, y + 3, 20, 20, Color.white);
            return CasingKit.Text(parent, "Überschrift", x + 28, y, w - 28, 26, 15, CasingKit.Cream, TextRole.Heading, true);
        }

        private void BuildBackpack()
        {
            var left = CasingKit.Pane(body, "Gesammelte Ressourcen", 0, 0, LeftWidth, PaneH, false).rectTransform;
            resourcesHeading = Heading(left, Icon.Gem, Edge, 15, 270);
            filters = CasingControls.Switch(left, "Filter", LeftWidth - 10 - 392, 10, 392, 36, 4, i => ShowFilter((ResourceFilter)i));
            filters.Set((int)Filter);
            // The tiles lie on the glass itself: the list brings no plate of its own.
            gridScroll = CasingControls.Scroll(left, "Raster", 6, 52, LeftWidth - 12, 360);
            gridScroll.GetComponent<Image>().color = Color.clear;
            gridScroll.verticalScrollbar.navigation = new Navigation { mode = Navigation.Mode.None };
            gridContent = gridScroll.content;
            int count = Mathf.Max(MinimumTiles, mining.Elevator.Freight.Program.Materials.Count);
            for (int i = 0; i < count; i++) tiles.Add(MakeTile(i));
            CasingKit.Picture(left, "Rucksack-Symbol", IconKit.Get(Icon.Backpack, CasingKit.Cream), Edge, 427, 36, 36, Color.white);
            packLoad = CasingGauges.Readout(left, "Rucksack", 60, 421, 220, 24);
            // One part per material, in the colour of the mark on its tile.
            packBar = UiGauges.Stack(left, "Füllung", 292, 437, 316, 16);
            packBar.Track = CasingKit.Track;
            reserve = CasingKit.Text(left, "Erzfach", 292, 455, 316, 19, 13, CasingKit.Cream, TextRole.Caption,
                false, TextAlignmentOptions.MidlineRight);
            packPercent = CasingKit.Text(left, "Anteil", 614, 429, LeftWidth - 614 - Edge, 32, 17, CasingKit.Cream, TextRole.Value, true,
                TextAlignmentOptions.MidlineRight);

            var right = CasingKit.Pane(body, "Ausrüstung", RightX, 0, RightWidth, PaneH, false).rectTransform;
            equipmentHeading = Heading(right, Icon.Star, Edge, 12, 260);
            var stage = CasingKit.Sunk(right, "Vorschau", Edge, 46, 268, 176);
            if (painted) CasingKit.Picture(stage.rectTransform, "Anzughalter", suitRig, 5, 6, RigW, RigH, Color.white);
            figure = new GameObject("Figur", typeof(RectTransform)).AddComponent<RawImage>();
            figure.rectTransform.SetParent(stage.rectTransform, false);
            figure.rectTransform.anchorMin = figure.rectTransform.anchorMax = figure.rectTransform.pivot = new Vector2(.5f, .5f);
            figure.rectTransform.sizeDelta = new Vector2(170, 170);
            figure.raycastTarget = false;
            for (int i = 0; i < 3; i++)
            {
                var slot = CasingKit.Tile(right, "Ausrüstungsplatz", 294, 46 + i * 60, 54, 54);
                slotIcons[i] = CasingKit.Picture(slot.rectTransform, "Symbol", null, 7, 7, 40, 40, Color.white);
                slotIcons[i].preserveAspect = true;
                // The tool slot keeps room for its stage pips below the name.
                slotCaptions[i] = CasingKit.Text(right, "Platzname", 356, i == 0 ? 47 : 50 + i * 60, RightWidth - 356 - Edge, i == 0 ? 32 : 46, 12,
                    CasingKit.Cream, TextRole.Body, true);
            }
            toolPips = Pips(right, "Werkzeugstufe", 356, 85, 100, MiningTools.MaxStage);
            upgradeGroup = Group(right, "Aktive Upgrades");
            upgradesHeading = Heading(upgradeGroup, Icon.Speed, Edge, 230, 300);
            var upgrades = mining.Equipment.Upgrades;
            Icon[] axisIcons = { Icon.Radius, Icon.Speed, Icon.Backpack };
            for (int i = 0; i < UpgradeCatalog.AxisCount; i++)
            {
                float y = 262 + i * 32;
                upgradeIcons[i] = CasingKit.Picture(upgradeGroup, "Upgrade-Symbol", IconKit.Get(axisIcons[i]), Edge, y, 26, 26, Color.white);
                upgradeNames[i] = CasingKit.Text(upgradeGroup, "Ausbauname", 50, y, 240, 26, 14, CasingKit.Cream, TextRole.Value, true);
                upgradePips[i] = Pips(upgradeGroup, "Ausbaustufe", 300, y + 10, RightWidth - 300 - Edge, upgrades.Catalog.MaxLevel((UpgradeAxis)i));
            }
            BuildHold(right);
            detailFrame = CasingKit.Tile(right, "Detailkarte", Edge, 364, RightWidth - Edge * 2, 108);
            if (painted) BuildSample(detailFrame.rectTransform);
            else detailIcon = CasingKit.Picture(detailFrame.rectTransform, "Symbol", null, 12, 14, 80, 80, Color.white);
            detailIcon.preserveAspect = true;
            // The divider carries the material colour (the same as in the backpack bar).
            detailColour = CasingKit.Box(detailFrame.rectTransform, 102, 14, 3, 80, CasingKit.GlassLine);
            detailColour.name = "Materialfarbe";
            detailName = CasingKit.Text(detailFrame.rectTransform, "Name", 116, 9, 324, 26, 18, CasingKit.Cream, TextRole.Heading, true);
            detailText = CasingKit.Text(detailFrame.rectTransform, "Beschreibung", 116, 38, 324, 62, 13, CasingKit.Dim, TextRole.Body, false,
                TextAlignmentOptions.TopLeft);
        }

        private void BuildSample(RectTransform parent)
        {
            const float size = 86, width = 100, height = 100;
            detailBay = CasingKit.Picture(parent, "Probenhalter", sampleBay, 6, 54, 96, 36, Color.white);
            detailIcon = CasingKit.Picture(parent, "Symbol", null, 11, 5, size, size, Color.white);
            // Without a reachable hold this remains just the large view of the selected sample.
            var hit = CasingKit.Box(parent, 2, 4, width, height, Color.clear);
            hit.name = StowOneName;
            sampleKey = new TransferControl
            {
                Button = CasingControls.DiagramKey(detailBay, () => MoveHold(selected, true), voice: ButtonVoice.Move, hit: hit),
                Label = CasingKit.Text(hit.rectTransform, "Befehl", 3, 63, width - 6, 34, 13, CasingKit.Cream, TextRole.Body, true,
                    TextAlignmentOptions.Center)
            };
            hit.gameObject.SetActive(false);
        }

        private void ShowSample(bool hasHold, bool filled)
        {
            detailBay.enabled = filled;
            sampleKey.Button.gameObject.SetActive(hasHold);
            float size = hasHold ? 64 : 86;
            detailIcon.rectTransform.sizeDelta = new Vector2(size, size);
            detailIcon.rectTransform.anchoredPosition = new Vector2(54 - size * .5f, hasHold ? -1 : -5);
            detailBay.rectTransform.anchoredPosition = new Vector2(6, hasHold ? -30 : -54);
        }

        /// <summary>Level pips on glass: reached pieces are lit.</summary>
        private static CasingShape Pips(RectTransform parent, string name, float x, float y, float w, int levels)
        {
            var pips = CasingGauges.Pips(parent, name, x, y, w, 7, levels);
            pips.color = CasingKit.Primary;
            pips.Track = CasingKit.Track;
            return pips;
        }

        /// <summary>Empty layer over a panel, so a block of it can be shown and hidden as one.</summary>
        private static RectTransform Group(RectTransform parent, string name)
        {
            var group = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            group.SetParent(parent, false);
            group.anchorMin = group.anchorMax = group.pivot = new Vector2(0, 1);
            group.anchoredPosition = Vector2.zero;
            // No area of its own: the parts carry their places, and a group as large as the panel would lie over its neighbours.
            group.sizeDelta = Vector2.zero;
            return group;
        }

        /// <summary>
        /// The hold of the vehicle in reach: fill by material, its largest contents as chips (a click takes that material
        /// into the backpack) and the three moves "stow all", "stow the selected material" and "take all".
        /// </summary>
        private void BuildHold(RectTransform right)
        {
            holdGroup = Group(right, "Laderaum");
            holdHeading = Heading(holdGroup, Icon.Hauler, Edge, 230, 300);
            holdLoad = CasingKit.Text(holdGroup, "Laderaum-Stand", 320, 230, RightWidth - 320 - Edge, 26, 15, CasingKit.Cream, TextRole.Value, true,
                TextAlignmentOptions.MidlineRight);
            holdGroup.gameObject.SetActive(false);
            if (painted)
            {
                BuildTransferRack();
                return;
            }
            holdBar = UiGauges.Stack(holdGroup, "Laderaum-Füllung", Edge, 262, RightWidth - Edge * 2, 12);
            holdBar.Track = CasingKit.Track;
            const float chipW = 86, chipGap = 5.5f;
            for (int i = 0; i < HoldChips; i++)
            {
                int index = i;
                holdChips[i] = CatalogTile.Make(holdGroup, "Laderaum-Material", Edge + i * (chipW + chipGap), 281, chipW, 34,
                    () => MoveHold(holdChipMaterials[index], false), ButtonVoice.Move, out _);
                var chip = (Image)holdChips[i].targetGraphic;
                CasingControls.Focus(chip, null);
                holdChipIcons[i] = CasingKit.Picture(chip.rectTransform, "Symbol", null, 5, 3, 28, 28, Color.white);
                holdChipIcons[i].preserveAspect = true;
                holdChipLabels[i] = CasingKit.Text(chip.rectTransform, "Menge", 34, 0, chipW - 42, 34, 13, CasingKit.Cream, TextRole.Value, true,
                    TextAlignmentOptions.MidlineRight);
            }
            // "Stow all" is the main action while a hold is in reach, so it is the yellow key of the window then.
            const float keyW = 146, keyGap = 7, keyY = 321, keyH = 36;
            stowAll = CasingControls.Key(holdGroup, StowAllName, Edge, keyY, keyW, keyH, () => MoveHold(MaterialId.None, true), KeyLook.Primary,
                ButtonVoice.Move, 13);
            stowOne = CasingControls.Key(holdGroup, StowOneName, Edge + keyW + keyGap, keyY, keyW, keyH, () => MoveHold(selected, true), KeyLook.Plain,
                ButtonVoice.Move, 13);
            takeAll = CasingControls.Key(holdGroup, TakeAllName, Edge + 2 * (keyW + keyGap), keyY, keyW, keyH, () => MoveHold(MaterialId.None, false),
                KeyLook.Plain, ButtonVoice.Move, 13);
        }

        private void BuildTransferRack()
        {
            const float inside = 12, top = 17, gaugeH = 9, chipY = 29, chipH = 46, step = (HoldW - 2 * inside) / HoldChips;
            var bay = CasingKit.Picture(holdGroup, "Ladebucht", freightBay, HoldX, HoldY, HoldW, HoldH, Color.white).rectTransform;
            holdBar = UiGauges.Stack(bay, "Laderaum-Füllung", inside, top, HoldW - 2 * inside, gaugeH);
            holdBar.Track = CasingKit.Track;
            // Each occupied position takes its own material out. The unit is in the load heading.
            for (int i = 0; i < HoldChips; i++)
            {
                int index = i;
                var hit = CasingKit.Box(bay, inside + i * step, chipY, step - 1, chipH, Color.clear);
                hit.name = "Laderaum-Material";
                var item = CasingKit.Picture(hit.rectTransform, "Symbol", null, (step - 1 - CargoSize) * .5f, -3,
                    CargoSize, CargoSize, Color.white);
                item.preserveAspect = true;
                holdChips[i] = CasingControls.DiagramKey(item, () => MoveHold(holdChipMaterials[index], false), voice: ButtonVoice.Move, hit: hit);
                holdChipIcons[i] = item;
                holdChipLabels[i] = CasingKit.Text(hit.rectTransform, "Menge", 0, 30, step - 1, 17, 13, CasingKit.Cream, TextRole.Value, true,
                    TextAlignmentOptions.Center);
            }
            packKey = Transfer(StowAllName, Edge, "Rucksack", packShell, 54, () => MoveHold(MaterialId.None, true));
            vehicleKey = Transfer(TakeAllName, RightWidth - Edge - ActionW, "Fahrzeug", null, 68, () => MoveHold(MaterialId.None, false));
        }

        private TransferControl Transfer(string name, float x, string part, Sprite picture, float size, UnityAction press)
        {
            const float middle = 32, labelY = 61;
            var hit = CasingKit.Box(holdGroup, x, HoldY, ActionW, ActionH, Color.clear);
            hit.name = name;
            var image = CasingKit.Picture(hit.rectTransform, part, picture, (ActionW - size) * .5f, middle - size * .5f, size, size, Color.white);
            image.preserveAspect = true;
            return new TransferControl
            {
                Picture = image,
                Button = CasingControls.DiagramKey(image, press, voice: ButtonVoice.Move, hit: hit),
                Label = CasingKit.Text(hit.rectTransform, "Befehl", 2, labelY, ActionW - 4, ActionH - labelY, 13, CasingKit.Cream, TextRole.Body,
                    true, TextAlignmentOptions.Center)
            };
        }

        private void MoveHold(MaterialId material, bool stow)
        {
            mining.MoveHold(material, stow);
            Refresh();
            // The chosen chip may have disappeared or the transfer just filled the destination.
            var events = EventSystem.current;
            if (!events) return;
            var target = events.currentSelectedGameObject;
            if (!target || !target.activeInHierarchy || (target.TryGetComponent(out Button key) && !key.IsInteractable())) Focus();
        }

        /// <summary>Shows the hold of the vehicle in reach in place of the upgrade list; without one the list is back.</summary>
        private void RefreshHold(EarthFreight freight, HarvestInventory pack)
        {
            const long unit = HarvestInventory.CubicMetre;
            var kind = mining.HoldInReach;
            var hold = kind != null ? mining.Vehicles.Cargo(kind.Value) : null;
            bool shown = hold != null;
            if (holdGroup.gameObject.activeSelf != shown) holdGroup.gameObject.SetActive(shown);
            if (upgradeGroup.gameObject.activeSelf == shown) upgradeGroup.gameObject.SetActive(!shown);
            if (painted) ShowSample(shown, selected != MaterialId.None);
            if (!shown) return;
            holdHeading.text = Localization.Format("hold.title", Localization.Data(global::PlanetHarvest.Vehicles.VehicleBay.Spec(kind.Value).Name));
            holdLoad.text = Localization.Format("hold.load", hold.Amount / unit, hold.Capacity / unit);
            holdLoad.color = hold.Free < unit ? CasingKit.LampWarn : CasingKit.Cream;
            float whole = System.Math.Max(1, System.Math.Max(hold.Capacity, hold.Amount));
            int used = 0;
            foreach (var spec in freight.Program.Materials)
            {
                long amount = hold.AmountOf(spec.Id);
                if (amount > 0 && used < UiShape.MaxParts) holdBar.SetPart(used++, amount / whole, IconKit.MaterialColor(spec.Id));
            }
            holdBar.TrimParts(used);
            // The largest contents first; what does not fit on five chips still comes out with "take all".
            for (int i = 0; i < HoldChips; i++) holdChipMaterials[i] = MaterialId.None;
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
            {
                long amount = hold.AmountOf((MaterialId)m);
                if (amount <= 0) continue;
                var candidate = (MaterialId)m;
                for (int i = 0; i < HoldChips; i++)
                {
                    if (holdChipMaterials[i] != MaterialId.None && hold.AmountOf(holdChipMaterials[i]) >= hold.AmountOf(candidate)) continue;
                    (holdChipMaterials[i], candidate) = (candidate, holdChipMaterials[i]);
                    if (candidate == MaterialId.None) break;
                }
            }
            for (int i = 0; i < HoldChips; i++)
            {
                bool filled = holdChipMaterials[i] != MaterialId.None;
                holdChips[i].gameObject.SetActive(filled);
                if (!filled) continue;
                holdChipIcons[i].sprite = GameIcons.Material(holdChipMaterials[i]);
                long amount = hold.AmountOf(holdChipMaterials[i]) / unit;
                holdChipLabels[i].text = painted ? Localization.Number(amount) : Localization.Format("inv.badge", amount);
                holdChips[i].interactable = pack.FreeFor(holdChipMaterials[i]) > 0;
            }
            bool stow = pack.Amount > 0 && hold.Free > 0;
            bool one = selected != MaterialId.None && pack.AmountOf(selected) > 0 && hold.FreeFor(selected) > 0;
            bool take = hold.Amount > 0 && pack.Free > 0;
            if (painted)
            {
                vehicleKey.Picture.sprite = GameIcons.VehiclePicture(kind.Value);
                packKey.Write("hold.stowAll", stow, true);
                sampleKey.Write("hold.stowOne", one);
                vehicleKey.Write("hold.takeAll", take);
            }
            else
            {
                stowAll.SetText(Localization.Text("hold.stowAll"));
                stowOne.SetText(Localization.Text("hold.stowOne"));
                takeAll.SetText(Localization.Text("hold.takeAll"));
                stowAll.Button.interactable = stow;
                stowOne.Button.interactable = one;
                takeAll.Button.interactable = take;
            }
        }

        private Tile MakeTile(int index)
        {
            var tile = new Tile();
            int column = index % Columns, line = index / Columns;
            tile.Button = CatalogTile.Make(gridContent, "Kachel", column * (TileW + TileGap) + 2, line * (TileH + TileGap) + 4, TileW, TileH,
                () => Select(tile.Material), ButtonVoice.Click, out tile.Light);
            tile.Frame = (Image)tile.Button.targetGraphic;
            CasingControls.Focus(tile.Frame, null);
            if (painted)
                tile.Bay = CasingKit.Picture(tile.Frame.rectTransform, "Probenhalter", sampleBay, (TileW - SampleW) * .5f, SampleY,
                    SampleW, SampleH, Color.white);
            float size = painted ? SampleSize : 72;
            tile.Icon = CasingKit.Picture(tile.Frame.rectTransform, "Symbol", null, (TileW - size) * .5f, painted ? 0 : 6, size, size, Color.white);
            tile.Icon.preserveAspect = true;
            // Key to the backpack bar: the material's colour.
            tile.Colour = CasingKit.Picture(tile.Frame.rectTransform, "Materialfarbe", CasingArt.Light, 12, TileH - 27, 14, 14, Color.white);
            tile.Badge = CasingKit.Text(tile.Frame.rectTransform, "Mengenmarke", 34, TileH - 32, TileW - 46, 24, 16, CasingKit.Cream, TextRole.Value, true,
                TextAlignmentOptions.MidlineRight);
            tile.Plus = CasingKit.Picture(tile.Frame.rectTransform, "Frei", CasingArt.Glyph(CasingGlyph.Plus), (TileW - 26) / 2, (TileH - 26) / 2, 26, 26,
                CasingKit.GlassLine);
            return tile;
        }

        public void ShowFilter(ResourceFilter filter)
        {
            Filter = filter;
            filters.Set((int)filter);
            Refresh();
        }

        private void Select(MaterialId material)
        {
            if (material == MaterialId.None) return;
            selected = material;
            Refresh();
        }

        private static bool Matches(ResourceFilter filter, MaterialId material) => filter switch
        {
            ResourceFilter.Ores => material.IsTerrain(),
            ResourceFilter.Liquid => material == MaterialId.Water,
            ResourceFilter.Organic => material == MaterialId.Biomass,
            _ => true
        };

        private void Translate()
        {
            if (language == Localization.Revision) return;
            language = Localization.Revision;
            window.SetTitle(Localization.Text("inv.title"));
            tabs.SetText(0, Localization.Text("bank.pack"));
            tabs.SetText(1, Localization.Text("building.category.logistics"));
            for (int i = 0; i < FilterKeys.Length; i++) filters.SetText(i, Localization.Text(FilterKeys[i]));
            resourcesHeading.text = Localization.Text("inv.collectedHeading");
            equipmentHeading.text = Localization.Text("inv.equipmentHeading");
            upgradesHeading.text = Localization.Text("inv.upgradesHeading");
        }

        private static readonly string[] FilterKeys = { "inv.showAll", "inv.showOres", "inv.showLiquid", "inv.showOrganic" };

        // Keep the live 3D figure, but only rebuild strings when a displayed value actually changes.
        private int Signature(EarthFreight freight)
        {
            unchecked
            {
                var equipment = mining.Equipment;
                int hash = freight.Revision;
                hash = hash * 31 + freight.Credits.GetHashCode();
                hash = hash * 31 + freight.CompletedContracts;
                hash = hash * 31 + freight.Unlocks.Revision;
                hash = hash * 31 + (mining.MinedFraction >= ResidueScanner.MinedShare ? 1 : 0);
                hash = hash * 31 + mining.Inventory.Revision;
                hash = hash * 31 + equipment.Tools.Revision;
                hash = hash * 31 + (int)equipment.Tools.Active;
                hash = hash * 31 + equipment.Upgrades.Revision;
                hash = hash * 31 + equipment.EntriesRevision;
                hash = hash * 31 + equipment.Slot;
                var kind = mining.HoldInReach;
                if (kind.HasValue)
                {
                    hash = hash * 31 + (int)kind.Value;
                    hash = hash * 31 + (mining.Vehicles.Cargo(kind.Value)?.Revision ?? 0);
                }
                hash = hash * 31 + Localization.Revision;
                hash = hash * 31 + InputHints.Revision;
                hash = hash * 31 + (int)Filter;
                return hash * 31 + (int)selected;
            }
        }

        private void Refresh()
        {
            if (!mining || mining.Elevator == null) return;
            Translate();
            var freight = mining.Elevator.Freight;
            wallet.text = Localization.Number(freight.Credits);
            RefreshFooter();
            hotbar.Refresh(mining);
            RefreshBackpack(freight);
            shownSignature = Signature(freight);
        }

        /// <summary>Keys of the page; rebuilt only when language or input device changed.</summary>
        private void RefreshFooter()
        {
            int signature = unchecked(Localization.Revision * 31 + InputHints.Revision);
            if (signature == footerShown) return;
            footerShown = signature;
            footer.text = UiText.Keys(Localization.Format("field.keysBackpack", MenuKeys.Tabs, MenuKeys.Act, MenuKeys.Of(GuideKey.Pause)));
        }

        /// <summary>The whole backpack by material (every filter), in program order like the bar of the HUD.</summary>
        private void RefreshPackBar(EarthFreight freight, HarvestInventory pack)
        {
            // Ore may use its own compartment on top of the capacity: the bar is then full, never longer than its track.
            float whole = System.Math.Max(1, System.Math.Max(pack.Capacity, pack.Amount));
            int used = 0;
            foreach (var spec in freight.Program.Materials)
            {
                long amount = pack.AmountOf(spec.Id);
                if (amount > 0 && used < UiShape.MaxParts) packBar.SetPart(used++, amount / whole, IconKit.MaterialColor(spec.Id));
            }
            packBar.TrimParts(used);
        }

        private void RefreshBackpack(EarthFreight freight)
        {
            const long unit = HarvestInventory.CubicMetre;
            var pack = mining.Inventory;
            visible.Clear();
            // Collected resources: unlocked materials the backpack holds, in stage order.
            foreach (var material in freight.Program.Materials)
                if (freight.Unlocks.IsUnlocked(material.Id) && pack.AmountOf(material.Id) > 0 && Matches(Filter, material.Id)) visible.Add(material.Id);
            visible.Sort((a, b) => Rank(freight, a).CompareTo(Rank(freight, b)));
            if (!visible.Contains(selected)) selected = visible.Count > 0 ? visible[0] : MaterialId.None;
            int count = Mathf.Max(MinimumTiles, Mathf.CeilToInt(visible.Count / (float)Columns) * Columns);
            for (int i = 0; i < tiles.Count; i++)
            {
                var tile = tiles[i];
                bool used = i < count;
                tile.Frame.gameObject.SetActive(used);
                if (!used) continue;
                bool filled = i < visible.Count;
                tile.Material = filled ? visible[i] : MaterialId.None;
                if (tile.Bay) tile.Bay.enabled = filled;
                tile.Icon.gameObject.SetActive(filled);
                tile.Badge.gameObject.SetActive(filled);
                tile.Colour.gameObject.SetActive(filled);
                tile.Plus.gameObject.SetActive(!filled);
                tile.Button.interactable = filled;
                if (filled)
                {
                    tile.Icon.sprite = GameIcons.Material(tile.Material);
                    tile.Colour.color = IconKit.MaterialColor(tile.Material);
                    tile.Badge.text = Localization.Format("inv.badge", pack.AmountOf(tile.Material) / unit);
                }
                bool chosen = filled && tile.Material == selected;
                CatalogTile.Choose(tile.Button, tile.Light, chosen);
            }
            CasingControls.SetScrollHeight(gridScroll, Mathf.CeilToInt(count / (float)Columns) * (TileH + TileGap));
            float share = pack.Capacity > 0 ? (float)pack.Amount / pack.Capacity : 0;
            packLoad.Set(Localization.Number(pack.Amount / unit), Localization.Format("inv.ofCapacity", UiText.PackCapacity(pack)), Localization.Text("bank.pack"));
            RefreshPackBar(freight, pack);
            reserve.text = pack.OreInReserve > 0
                ? Localization.Format("hud.oreCompartment", Localization.Number(pack.OreInReserve / unit), Localization.Number(pack.OreReserve / unit))
                : string.Empty;
            packPercent.text = $"{share * 100:F0} %";
            packPercent.color = share >= 1 ? CasingKit.LampWarn : CasingKit.Cream;
            var tools = mining.Equipment.Tools;
            var upgrades = mining.Equipment.Upgrades;
            slotIcons[0].sprite = GameIcons.Tool(tools.Active);
            slotCaptions[0].text = MiningTools.Spec(tools.Active).Name;
            CasingGauges.SetPips(toolPips, tools.Level(tools.Active), MiningTools.MaxStage);
            slotIcons[1].sprite = painted ? packShell : IconKit.Get(Icon.Backpack);
            int packLevel = upgrades.Level(UpgradeAxis.Capacity);
            slotCaptions[1].text = Localization.Format("inv.slotPack", upgrades.Capacity / unit, packLevel > 0 ? " " + ScreenKit.Roman(packLevel) : string.Empty);
            bool scanner = mining.ScannerUnlocked;
            bool global = scanner && ResidueScanner.Unlocked(freight, mining.MinedFraction);
            slotIcons[2].sprite = scanner ? GameIcons.Scanner : IconKit.Get(Icon.Lock);
            slotCaptions[2].text = !scanner ? Localization.Text("inv.slotSoon") : global ? Localization.Text("inv.slotScanner")
                : Localization.Format("inv.slotLocal", HandToolCatalog.ScannerRadius);
            slotCaptions[2].color = scanner ? CasingKit.Cream : CasingKit.LampWarn;
            for (int i = 0; i < UpgradeCatalog.AxisCount; i++)
            {
                var axis = (UpgradeAxis)i;
                int level = upgrades.Level(axis);
                upgradeNames[i].text = level > 0 ? $"{upgrades.Catalog.Name(axis)} {ScreenKit.Roman(level)}" : upgrades.Catalog.Name(axis);
                CasingGauges.SetPips(upgradePips[i], level, upgrades.Catalog.MaxLevel(axis));
            }
            RefreshHold(freight, pack);
            detailFrame.gameObject.SetActive(true);
            if (selected == MaterialId.None)
            {
                bool filtered = Filter != ResourceFilter.All && pack.Amount > 0;
                detailIcon.sprite = filtered ? IconKit.Get(Icon.Gem, CasingKit.Dim)
                    : painted && !HoldShown ? packShell : IconKit.Get(Icon.Backpack);
                detailColour.color = CasingKit.GlassLine;
                detailName.text = Localization.Text(filtered ? "inv.noMatch" : "inv.emptyHeading");
                detailText.text = Localization.Text(filtered ? "inv.clearFilter" : "inv.emptyText");
                return;
            }
            var spec = freight.Program.Material(selected);
            detailIcon.sprite = GameIcons.Material(selected);
            detailColour.color = IconKit.MaterialColor(selected);
            detailName.text = spec.Name;
            long need = freight.NeededForContract(selected);
            detailText.text = Localization.Format("inv.detail", spec.DensityKgPerCubicMetre, spec.MilliCreditsPerCubicMetre / 1000f,
                pack.AmountOf(selected) / unit, freight.StageLoad(selected) / unit) +
                (need > 0 ? "\n" + UiKit.WarnTag + Localization.Format("inv.detailNeed", (need + unit - 1) / unit) + UiKit.EndTag : string.Empty);
        }

        private static int Rank(EarthFreight freight, MaterialId material)
        {
            int stage = freight.Unlocks.StageOf(material);
            return (stage < 0 ? 1000 : stage) * 100 + freight.Program.IndexOf(material);
        }

        private void Focus()
        {
            var events = EventSystem.current;
            if (!events) return;
            events.SetSelectedGameObject(tiles.Count > 0 && tiles[0].Button.interactable ? tiles[0].Button.gameObject : tabs.Buttons[0].gameObject);
        }

        private void Update()
        {
            if (!open || mining.Menu != FieldMenu.Inventory) return;
            // The map brings its own opening sound.
            if (MenuKeys.TabPressed) mining.OpenMenu(FieldMenu.Logistics);
            else if (Keyboard.current?.eKey.wasPressedThisFrame == true) Activate();
        }

        /// <summary>E: acts on the focused tile or button.</summary>
        private void Activate()
        {
            var current = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
            if (current && current.TryGetComponent(out Button button) && button.interactable) button.onClick.Invoke();
        }

        private void LateUpdate()
        {
            if (!mining || mining.Elevator == null) return;
            bool wanted = mining.Menu == FieldMenu.Inventory;
            if (wanted != open)
            {
                open = wanted;
                veil.gameObject.SetActive(open);
                if (open) { Refresh(); Focus(); }
            }
            preview.Show(open);
            if (!open) return;
            preview.ShowPack(mining.Inventory);
            // Gamepad/keyboard focus on a tile selects it for the detail card.
            var focused = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
            if (focused)
                foreach (var tile in tiles)
                    if (tile.Button.gameObject == focused && tile.Material != MaterialId.None && tile.Material != selected)
                    {
                        selected = tile.Material;
                        nextRefresh = 0;
                    }
            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + .1f;
            if (shownSignature != Signature(mining.Elevator.Freight)) Refresh();
            KeepSelectionVisible();
        }

        private void KeepSelectionVisible()
        {
            var current = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
            if (!current || !current.transform.IsChildOf(gridContent)) return;
            var rect = (RectTransform)current.transform;
            float top = -rect.anchoredPosition.y, bottom = top + TileH + 4;
            float view = gridScroll.viewport.rect.height, offset = gridContent.anchoredPosition.y;
            if (top < offset) offset = top;
            else if (bottom > offset + view) offset = bottom - view;
            gridContent.anchoredPosition = new Vector2(0, Mathf.Max(0, offset));
        }
    }
}
