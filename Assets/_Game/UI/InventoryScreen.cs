using System.Collections.Generic;
using PlanetHarvest.Audio;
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
    /// Inventory after Docs/Art/Referenzen/Referenz_Inventar.png (FieldMenu.Inventory): header with logo, title,
    /// two tabs (backpack, logistics) and credits; the page shows the collected resources as a filterable tile grid with
    /// amount badges and the backpack bar (m³), on the right the crew figure (3D preview), equipment slots, active upgrades
    /// and the detail card of the selected tile. The logistics tab is the world map, a menu of its own. The hotbar stays
    /// visible below, key chips on the right. Q/R or the shoulder buttons change between the two, E selects, Esc/B closes.
    /// Tools, upgrades and the look of the figure belong to the station, building to the build plan (#561).
    /// </summary>
    public sealed class InventoryScreen : MonoBehaviour
    {
        public const float Width = 1220, Height = 660;
        private const float LeftWidth = 700, RightX = 736, RightWidth = 464, BodyY = 84, BodyHeight = 476;
        private const int Columns = 4, MinimumTiles = 12;
        private const float TileW = 158, TileH = 100, TileGap = 12;

        private sealed class Tile
        {
            public MaterialId Material;
            public Button Button;
            public Image Frame, Icon, Light, Colour;
            public TextMeshProUGUI Badge, Plus;
        }

        private EarthMining mining;
        private RectTransform veil, card, backpack, gridContent, gridViewport;
        private Button backpackTab, logisticsTab;
        private TextMeshProUGUI backpackTabLabel, logisticsTabLabel;
        private readonly Button[] filters = new Button[4];
        private readonly TextMeshProUGUI[] filterLabels = new TextMeshProUGUI[4];
        private readonly List<Tile> tiles = new List<Tile>();
        private TextMeshProUGUI title, subtitle, wallet, resourcesHeading, packLabel, packPercent, equipmentHeading, upgradesHeading,
            detailName, detailText, footer;
        private readonly TextMeshProUGUI[] slotCaptions = new TextMeshProUGUI[3];
        private readonly Image[] slotIcons = new Image[3];
        private readonly Image[] upgradeIcons = new Image[UpgradeCatalog.AxisCount];
        private readonly TextMeshProUGUI[] upgradeNames = new TextMeshProUGUI[UpgradeCatalog.AxisCount];
        private readonly Image[][] upgradePips = new Image[UpgradeCatalog.AxisCount][];
        private Image[] toolPips;
        private Image detailIcon, detailFrame, detailColour;
        // Hold of the vehicle in reach (#475): takes the place of the upgrade list while it can be reached.
        private const int HoldChips = 5;
        private RectTransform upgradeGroup, holdGroup;
        private TextMeshProUGUI holdHeading, holdLoad, stowAllLabel, stowOneLabel, takeAllLabel;
        private UiShape holdBar;
        private Button stowAll, stowOne, takeAll;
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
        private int language = -1, footerShown = -1;
        private MaterialId selected = MaterialId.None;
        private readonly List<MaterialId> visible = new List<MaterialId>();

        public ResourceFilter Filter { get; private set; }
        /// <summary>Resource tiles with content in the current filter (tests).</summary>
        public int ResourceTiles => visible.Count;
        public RectTransform Root => veil;
        public bool PreviewRendering => preview && figure && figure.texture && open;

        public void Initialize(EarthMining owner, RectTransform screen)
        {
            mining = owner;
            veil = ScreenKit.Veil(screen, "Inventar", out card, new Vector2(Width, Height));
            var background = card.gameObject.AddComponent<Image>();
            background.color = UiKit.Deep;
            background.raycastTarget = true;
            UiKit.Round(background, 30);
            BuildHeader();
            BuildBackpack();
            hotbar = HotbarView.Create(card, UiKit.Font, "Inventar-Hotbar", new Vector2(20, 10));
            var bar = (RectTransform)hotbar.transform;
            bar.anchorMin = bar.anchorMax = bar.pivot = Vector2.zero;
            // Smaller than in the HUD, so all ten tiles (with dynamite) end before the key hints at x 800: 20 + 1012 × .74 = 769.
            bar.localScale = Vector3.one * .74f;
            footer = ScreenKit.KeyHint(card, 800, Height - 58, Width - 820, TextAlignmentOptions.MidlineRight);
            preview = InventoryPreview.Create(mining.Elevator ? mining.Elevator.Models : null);
            preview.transform.SetParent(transform, true);
            figure.texture = preview.Texture;
        }

        private void BuildHeader()
        {
            var logo = UiKit.Box(card, 26, 16, 48, 48, Color.white);
            logo.name = "Logo";
            logo.sprite = IconKit.Get(Icon.Radius, UiKit.Orange);
            var divider = UiKit.Box(card, 84, 20, 2, 40, UiKit.Steel);
            divider.name = "Trenner";
            title = UiKit.Label(card, UiKit.Font, 96, 12, TabLeft - 102, 38, 30, UiKit.Paper, TextRole.Title, true);
            subtitle = UiKit.Label(card, UiKit.Font, 98, 51, TabLeft - 104, 18, 11, UiKit.Muted, TextRole.Caption, true);
            subtitle.characterSpacing = 18;
            (backpackTab, backpackTabLabel) = ScreenKit.Pill(card, TabLeft, 16, TabWidth, 48, 18, Focus, ButtonVoice.Tab);
            TabIcon(backpackTab, backpackTabLabel, IconKit.Get(Icon.Backpack, UiKit.Paper));
            ScreenKit.SetActive(backpackTab, backpackTabLabel, true);
            // The logistics overview (#301) is a menu of its own; the same keys lead back here.
            (logisticsTab, logisticsTabLabel) = ScreenKit.Pill(card, TabLeft + TabStride, 16, TabWidth, 48, 18,
                () => mining.OpenMenu(FieldMenu.Logistics), ButtonVoice.Tab);
            logisticsTab.name = LogisticsTabName;
            TabIcon(logisticsTab, logisticsTabLabel, IconKit.Get(Icon.StateTick, UiKit.Paper));
            ScreenKit.SetActive(logisticsTab, logisticsTabLabel, false);
            var coin = UiKit.Box(card, 1074, 24, 30, 30, Color.white);
            coin.name = "Credits-Symbol";
            coin.sprite = IconKit.Get(Icon.Credits);
            wallet = UiKit.Label(card, UiKit.Font, 1108, 20, 92, 38, 22, UiKit.Selection, TextRole.Value, true);
        }

        // Two tabs behind the title.
        private const float TabLeft = 306, TabStride = 176, TabWidth = 168;
        /// <summary>Name of the logistics tab (test contract).</summary>
        public const string LogisticsTabName = "Reiter:Logistik";

        private static void TabIcon(Button tab, TextMeshProUGUI label, Sprite sprite)
        {
            var icon = UiKit.Box(tab.GetComponent<RectTransform>(), 10, 12, 24, 24, Color.white);
            icon.name = "Reiter-Symbol";
            icon.sprite = sprite;
            label.rectTransform.anchoredPosition = new Vector2(36, -1);
            label.rectTransform.sizeDelta = new Vector2(TabWidth - 40, 46);
            label.enableAutoSizing = true;
            label.fontSizeMin = 10;
            label.fontSizeMax = 18;
        }

        private void BuildBackpack()
        {
            backpack = (RectTransform)new GameObject("Rucksack", typeof(RectTransform)).transform;
            backpack.SetParent(card, false);
            backpack.anchorMin = backpack.anchorMax = backpack.pivot = new Vector2(0, 1);
            // The page covers only the body between header and hotbar (no overlap with tabs or footer).
            backpack.sizeDelta = new Vector2(Width, BodyHeight);
            backpack.anchoredPosition = new Vector2(0, -BodyY);
            var left = ScreenKit.Panel(backpack, "Gesammelte Ressourcen", 20, 0, LeftWidth, BodyHeight).rectTransform;
            resourcesHeading = ScreenKit.Heading(left, IconKit.Get(Icon.Gem, UiKit.Cyan), 16, 14, 290);
            for (int i = 0; i < filters.Length; i++)
            {
                int index = i;
                (filters[i], filterLabels[i]) = ScreenKit.Pill(left, 312 + i * 94, 14, 88, 32, 13, () => ShowFilter((ResourceFilter)index), ButtonVoice.Tab);
            }
            gridViewport = (RectTransform)new GameObject("Raster", typeof(RectTransform), typeof(RectMask2D)).transform;
            gridViewport.SetParent(left, false);
            gridViewport.anchorMin = gridViewport.anchorMax = gridViewport.pivot = new Vector2(0, 1);
            gridViewport.anchoredPosition = new Vector2(16, -60);
            gridViewport.sizeDelta = new Vector2(Columns * TileW + (Columns - 1) * TileGap, 3 * TileH + 2 * TileGap + 8);
            gridContent = (RectTransform)new GameObject("Kacheln", typeof(RectTransform)).transform;
            gridContent.SetParent(gridViewport, false);
            gridContent.anchorMin = gridContent.anchorMax = gridContent.pivot = new Vector2(0, 1);
            gridContent.sizeDelta = gridViewport.sizeDelta;
            var scroll = gridViewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = gridViewport;
            scroll.content = gridContent;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30;
            var catcher = gridViewport.gameObject.AddComponent<Image>();
            catcher.color = Color.clear;
            int count = Mathf.Max(MinimumTiles, mining.Elevator.Freight.Program.Materials.Count);
            for (int i = 0; i < count; i++) tiles.Add(MakeTile(i));
            var packIcon = UiKit.Box(left, 16, 412, 36, 36, Color.white);
            packIcon.name = "Rucksack-Symbol";
            packIcon.sprite = IconKit.Get(Icon.Backpack, UiKit.Paper);
            packLabel = UiKit.Label(left, UiKit.Font, 60, 414, 250, 32, 17, UiKit.Paper, TextRole.Value, true);
            // One part per material, in the colour of the mark on its tile.
            packBar = UiGauges.Stack(left, "Füllung", 318, 423, 290, 14);
            packPercent = UiKit.Label(left, UiKit.Font, 614, 414, 70, 32, 16, UiKit.Paper, TextRole.Value, true, TextAlignmentOptions.MidlineRight);

            var right = ScreenKit.Panel(backpack, "Ausrüstung", RightX, 0, RightWidth, BodyHeight).rectTransform;
            equipmentHeading = ScreenKit.Heading(right, IconKit.Get(Icon.Star, UiKit.Cyan), 16, 12, 260);
            var stage = UiKit.Box(right, 16, 46, 262, 176, UiKit.DeepTile);
            stage.name = "Vorschau";
            UiKit.Round(stage, 16);
            figure = new GameObject("Figur", typeof(RectTransform)).AddComponent<RawImage>();
            figure.rectTransform.SetParent(stage.rectTransform, false);
            figure.rectTransform.anchorMin = figure.rectTransform.anchorMax = figure.rectTransform.pivot = new Vector2(.5f, .5f);
            figure.rectTransform.sizeDelta = new Vector2(176, 176);
            figure.raycastTarget = false;
            for (int i = 0; i < 3; i++)
            {
                var slot = UiKit.Box(right, 292, 46 + i * 60, 54, 54, UiKit.DeepTile);
                slot.name = "Ausrüstungsplatz";
                UiKit.Round(slot, 12);
                slotIcons[i] = UiKit.Box(slot.rectTransform, 7, 7, 40, 40, Color.white);
                slotIcons[i].name = "Symbol";
                slotIcons[i].preserveAspect = true;
                // The tool slot keeps room for its stage pips below the name.
                slotCaptions[i] = UiKit.Label(right, UiKit.Font, 352, i == 0 ? 47 : 50 + i * 60, 100, i == 0 ? 32 : 46, 12, UiKit.Paper,
                    TextRole.Body, true);
            }
            toolPips = ScreenKit.Pips(right, 352, 84, MiningTools.MaxStage, 14);
            upgradeGroup = Group(right, "Aktive Upgrades");
            upgradesHeading = ScreenKit.Heading(upgradeGroup, IconKit.Get(Icon.Speed, UiKit.Cyan), 16, 230, 300);
            var upgrades = mining.Equipment.Upgrades;
            Icon[] axisIcons = { Icon.Radius, Icon.Speed, Icon.Backpack };
            for (int i = 0; i < UpgradeCatalog.AxisCount; i++)
            {
                float y = 262 + i * 32;
                upgradeIcons[i] = UiKit.Box(upgradeGroup, 18, y, 26, 26, Color.white);
                upgradeIcons[i].name = "Upgrade-Symbol";
                upgradeIcons[i].sprite = IconKit.Get(axisIcons[i]);
                upgradeNames[i] = UiKit.Label(upgradeGroup, UiKit.Font, 52, y, 230, 26, 14, UiKit.Paper, TextRole.Value, true);
                int levels = Mathf.Max(1, upgrades.Catalog.MaxLevel((UpgradeAxis)i));
                float pip = Mathf.Min(22, (150 - 4 * (levels - 1)) / (float)levels);
                upgradePips[i] = ScreenKit.Pips(upgradeGroup, 292, y + 8, levels, pip);
            }
            BuildHold(right);
            detailFrame = UiKit.Box(right, 16, 362, RightWidth - 32, 100, UiKit.DeepTile);
            detailFrame.name = "Detailkarte";
            UiKit.Round(detailFrame, 16);
            detailIcon = UiKit.Box(detailFrame.rectTransform, 10, 10, 80, 80, Color.white);
            detailIcon.name = "Symbol";
            detailIcon.preserveAspect = true;
            // The divider carries the material colour (the same as in the backpack bar).
            detailColour = UiKit.Box(detailFrame.rectTransform, 100, 12, 3, 76, UiKit.Steel);
            detailColour.name = "Materialfarbe";
            detailName = UiKit.Label(detailFrame.rectTransform, UiKit.Font, 112, 6, 300, 26, 17, UiKit.Paper, TextRole.Heading, true);
            detailText = UiKit.Label(detailFrame.rectTransform, UiKit.Font, 112, 34, 306, 62, 12, UiKit.Muted, TextRole.Body, false,
                TextAlignmentOptions.TopLeft);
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
            holdHeading = ScreenKit.Heading(holdGroup, IconKit.Get(Icon.Hauler, UiKit.Cyan), 16, 230, 290);
            holdLoad = UiKit.Label(holdGroup, UiKit.Font, 300, 230, RightWidth - 316, 30, 15, UiKit.Paper, TextRole.Value, true, TextAlignmentOptions.MidlineRight);
            holdBar = UiGauges.Stack(holdGroup, "Laderaum-Füllung", 16, 264, RightWidth - 32, 12);
            const float chipW = 82, chipGap = 5.5f;
            for (int i = 0; i < HoldChips; i++)
            {
                int index = i;
                var chip = UiKit.Box(holdGroup, 16 + i * (chipW + chipGap), 284, chipW, 34, UiKit.DeepTile);
                chip.name = "Laderaum-Material";
                UiKit.Round(chip, 10);
                chip.raycastTarget = true;
                holdChips[i] = chip.gameObject.AddComponent<Button>();
                holdChips[i].targetGraphic = chip;
                UiKit.Tint(holdChips[i]);
                ButtonSound.Give(holdChips[i], ButtonVoice.Move);
                holdChips[i].onClick.AddListener(() => MoveHold(holdChipMaterials[index], false));
                holdChipIcons[i] = UiKit.Box(chip.rectTransform, 3, 3, 28, 28, Color.white);
                holdChipIcons[i].name = "Symbol";
                holdChipIcons[i].preserveAspect = true;
                holdChipLabels[i] = UiKit.Label(chip.rectTransform, UiKit.Font, 32, 0, chipW - 36, 34, 13, UiKit.Paper, TextRole.Value, true,
                    TextAlignmentOptions.MidlineRight);
            }
            const float pillW = 140, pillGap = 6;
            (stowAll, stowAllLabel) = ScreenKit.Pill(holdGroup, 16, 324, pillW, 30, 12, () => MoveHold(MaterialId.None, true), ButtonVoice.Move);
            (stowOne, stowOneLabel) = ScreenKit.Pill(holdGroup, 16 + pillW + pillGap, 324, pillW, 30, 12, () => MoveHold(selected, true), ButtonVoice.Move);
            (takeAll, takeAllLabel) = ScreenKit.Pill(holdGroup, 16 + 2 * (pillW + pillGap), 324, pillW, 30, 12, () => MoveHold(MaterialId.None, false), ButtonVoice.Move);
            holdGroup.gameObject.SetActive(false);
        }

        private void MoveHold(MaterialId material, bool stow)
        {
            mining.MoveHold(material, stow);
            Refresh();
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
            if (!shown) return;
            holdHeading.text = Localization.Format("hold.title", Localization.Data(global::PlanetHarvest.Vehicles.VehicleBay.Spec(kind.Value).Name));
            holdLoad.text = Localization.Format("hold.load", hold.Amount / unit, hold.Capacity / unit);
            holdLoad.color = hold.Free < unit ? UiKit.Selection : UiKit.Paper;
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
                holdChipLabels[i].text = Localization.Format("inv.badge", hold.AmountOf(holdChipMaterials[i]) / unit);
                holdChips[i].interactable = pack.FreeFor(holdChipMaterials[i]) > 0;
            }
            stowAllLabel.text = Localization.Text("hold.stowAll");
            stowOneLabel.text = Localization.Text("hold.stowOne");
            takeAllLabel.text = Localization.Text("hold.takeAll");
            stowAll.interactable = pack.Amount > 0 && hold.Free > 0;
            stowOne.interactable = selected != MaterialId.None && pack.AmountOf(selected) > 0 && hold.FreeFor(selected) > 0;
            takeAll.interactable = hold.Amount > 0 && pack.Free > 0;
        }

        private Tile MakeTile(int index)
        {
            var tile = new Tile();
            int column = index % Columns, line = index / Columns;
            tile.Frame = UiKit.Box(gridContent, column * (TileW + TileGap) + 2, line * (TileH + TileGap) + 4, TileW - 4, TileH, UiKit.DeepTile);
            tile.Frame.name = "Kachel";
            UiKit.Round(tile.Frame, 16);
            tile.Frame.raycastTarget = true;
            tile.Button = tile.Frame.gameObject.AddComponent<Button>();
            tile.Button.targetGraphic = tile.Frame;
            UiKit.Tint(tile.Button);
            ButtonSound.Give(tile.Button);
            tile.Button.onClick.AddListener(() => Select(tile.Material));
            tile.Icon = UiKit.Box(tile.Frame.rectTransform, (TileW - 4 - 76) / 2, 6, 76, 76, Color.white);
            tile.Icon.name = "Symbol";
            tile.Icon.preserveAspect = true;
            var badge = UiKit.Box(tile.Frame.rectTransform, TileW - 4 - 76, TileH - 30, 70, 24, UiKit.Ink);
            badge.name = "Mengenmarke";
            UiKit.Round(badge, 10);
            tile.Badge = UiKit.Label(badge.rectTransform, UiKit.Font, 4, 0, 62, 24, 15, UiKit.Paper, TextRole.Value, true, TextAlignmentOptions.MidlineRight);
            // Key to the backpack bar: the material's colour.
            tile.Colour = UiKit.Box(tile.Frame.rectTransform, 10, TileH - 23, 12, 12, UiKit.Steel);
            tile.Colour.name = "Materialfarbe";
            UiKit.Round(tile.Colour, 6);
            tile.Light = ScreenKit.Light(tile.Frame.rectTransform, TileH);
            tile.Light.gameObject.SetActive(false);
            tile.Plus = UiKit.Label(tile.Frame.rectTransform, UiKit.Font, 0, 20, TileW - 4, 60, 44, UiKit.Steel, TextRole.Title, true,
                TextAlignmentOptions.Center);
            tile.Plus.text = "+";
            return tile;
        }

        public void ShowFilter(ResourceFilter filter)
        {
            Filter = filter;
            for (int i = 0; i < filters.Length; i++) ScreenKit.SetActive(filters[i], filterLabels[i], i == (int)filter);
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
            title.text = Localization.Text("inv.title").ToUpperInvariant();
            subtitle.text = Localization.Text("hud.brand");
            backpackTabLabel.text = Localization.Text("inv.tabBackpack");
            logisticsTabLabel.text = Localization.Text("inv.tabLogistics");
            string[] filterKeys = { "inv.filterAll", "inv.filterOres", "inv.filterLiquid", "inv.filterOrganic" };
            for (int i = 0; i < filterLabels.Length; i++) filterLabels[i].text = Localization.Text(filterKeys[i]);
            resourcesHeading.text = Localization.Text("inv.collected");
            equipmentHeading.text = Localization.Text("inv.equipment");
            upgradesHeading.text = Localization.Text("inv.activeUpgrades");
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
                tile.Icon.gameObject.SetActive(filled);
                tile.Badge.transform.parent.gameObject.SetActive(filled);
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
                tile.Light.gameObject.SetActive(chosen);
                tile.Frame.color = chosen ? UiKit.TileActive : UiKit.DeepTile;
            }
            gridContent.sizeDelta = new Vector2(gridContent.sizeDelta.x, Mathf.CeilToInt(count / (float)Columns) * (TileH + TileGap) + 8);
            float share = pack.Capacity > 0 ? (float)pack.Amount / pack.Capacity : 0;
            packLabel.text = Localization.Format("inv.pack", pack.Amount / unit, UiText.PackCapacity(pack));
            RefreshPackBar(freight, pack);
            packPercent.text = $"{share * 100:F0} %";
            packPercent.color = share >= 1 ? UiKit.Selection : UiKit.Paper;
            var tools = mining.Equipment.Tools;
            var upgrades = mining.Equipment.Upgrades;
            slotIcons[0].sprite = GameIcons.Tool(tools.Active);
            slotCaptions[0].text = MiningTools.Spec(tools.Active).Name;
            ScreenKit.SetPips(toolPips, tools.Level(tools.Active));
            slotIcons[1].sprite = IconKit.Get(Icon.Backpack);
            int packLevel = upgrades.Level(UpgradeAxis.Capacity);
            slotCaptions[1].text = Localization.Format("inv.slotPack", upgrades.Capacity / unit, packLevel > 0 ? " " + ScreenKit.Roman(packLevel) : string.Empty);
            bool scanner = ResidueScanner.Unlocked(freight, mining.MinedFraction);
            slotIcons[2].sprite = scanner ? GameIcons.Scanner : IconKit.Get(Icon.Lock);
            slotCaptions[2].text = Localization.Text(scanner ? "inv.slotScanner" : "inv.slotSoon");
            slotCaptions[2].color = scanner ? UiKit.Paper : UiKit.Selection;
            for (int i = 0; i < UpgradeCatalog.AxisCount; i++)
            {
                var axis = (UpgradeAxis)i;
                int level = upgrades.Level(axis);
                upgradeNames[i].text = level > 0 ? $"{upgrades.Catalog.Name(axis).ToUpperInvariant()} {ScreenKit.Roman(level)}"
                    : upgrades.Catalog.Name(axis).ToUpperInvariant();
                ScreenKit.SetPips(upgradePips[i], upgrades.Level(axis));
            }
            RefreshHold(freight, pack);
            detailFrame.gameObject.SetActive(true);
            if (selected == MaterialId.None)
            {
                detailIcon.sprite = IconKit.Get(Icon.Backpack);
                detailColour.color = UiKit.Steel;
                detailName.text = Localization.Text("inv.emptyTitle");
                detailText.text = Localization.Text("inv.emptyText");
                return;
            }
            var spec = freight.Program.Material(selected);
            detailIcon.sprite = GameIcons.Material(selected);
            detailColour.color = IconKit.MaterialColor(selected);
            detailName.text = spec.Name.ToUpperInvariant();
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
            events.SetSelectedGameObject(tiles.Count > 0 && tiles[0].Button.interactable ? tiles[0].Button.gameObject : backpackTab.gameObject);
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
            Refresh();
            KeepSelectionVisible();
        }

        private void KeepSelectionVisible()
        {
            var current = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
            if (!current || !current.transform.IsChildOf(gridContent)) return;
            var rect = (RectTransform)current.transform;
            float top = -rect.anchoredPosition.y, bottom = top + TileH + 8;
            float view = gridViewport.rect.height, offset = gridContent.anchoredPosition.y;
            if (top < offset) offset = top;
            else if (bottom > offset + view) offset = bottom - view;
            gridContent.anchoredPosition = new Vector2(0, Mathf.Max(0, offset));
        }
    }
}
