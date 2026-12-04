using PlanetHarvest.Buildings;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Build panel (FieldMenu.Build; V or R3 with the build tool in hand, plan §3): every catalogue entry of
    /// <see cref="BuildingCatalog"/> in five category columns with name, purpose, cost, unlock (real contract number or
    /// "free"), footprint, count/limit or the one reason it is locked (<see cref="BuildingRegistry.Problem"/>), the shared
    /// balance and the upgrade lines (<see cref="BuildingCatalog.UpgradeLines"/>: level, price, reason). Browsing costs
    /// nothing: a click on an entry closes the panel and starts its preview (<see cref="EarthMining.ChooseBuilding"/>), a
    /// locked entry names its reason and the panel stays open; an upgrade line buys at once. Mouse, keyboard (arrows,
    /// Enter, Tab = next category) and gamepad (d-pad, A, LB/RB = category) all work; V/R3, Esc/Start and B close it
    /// (<see cref="EarthMining"/>). Texts are rebuilt only when an input changed.
    /// Names follow Docs/QA/Testvertrag.md: veil "Baupanel", balance "Guthaben", entries "BuildEntry:&lt;id&gt;" with the
    /// texts "Zweck", "Kosten", "Freischaltung", upgrade lines "BuildingUpgrade:&lt;line&gt;".
    /// </summary>
    public sealed class BuildPanel : MonoBehaviour
    {
        public const string ObjectName = "Baupanel";
        private const float Width = 1180, Height = 700, Column = 222, Gap = 8, Left = 19, TileHeight = 112, GridY = 96,
            UpgradeY = 596, UpgradeHeight = 62;
        /// <summary>A second click on the same upgrade line within this time is a double click and is ignored.</summary>
        public const float DoubleClickSeconds = .3f;
        private const int Categories = 5;

        private sealed class Tile
        {
            public BuildingEntry Entry;
            public int Category;
            public Button Button;
            public Image Image;
            public TextMeshProUGUI Name, Purpose, Cost, Unlock, Size, Status;
        }

        private sealed class UpgradeTile
        {
            public string Line;
            public Button Button;
            public TextMeshProUGUI Name, Level, Price, Status;
            public float LastClick = -10;
        }

        private EarthMining mining;
        private RectTransform veil, card;
        private Tile[] tiles;
        private UpgradeTile[] upgrades;
        private readonly TextMeshProUGUI[] headings = new TextMeshProUGUI[Categories];
        private TextMeshProUGUI title, wallet, upgradeHeading, footer;
        private int shownSignature, chosenFrame = -1, openedFrame = -1;
        private bool open, dirty = true;

        /// <summary>True while the panel is on screen.</summary>
        public bool Open => open;

        public void Initialize(EarthMining owner, RectTransform screen)
        {
            mining = owner;
            veil = ScreenKit.Veil(screen, ObjectName, out card, new Vector2(Width, Height));
            var background = card.gameObject.AddComponent<Image>();
            background.color = UiKit.Deep;
            background.raycastTarget = true;
            UiKit.Round(background, 30);
            ScreenKit.Rim(background, new Color32(58, 224, 255, 110), 3);
            title = UiKit.Label(card, UiKit.Font, 28, 14, 520, 36, 30, UiKit.Paper, TextRole.Title, true);
            title.name = "Titel";
            wallet = UiKit.Label(card, UiKit.Font, Width - 400, 16, 370, 36, 22, UiKit.Selection, TextRole.Value, true,
                TextAlignmentOptions.MidlineRight);
            wallet.name = "Guthaben";
            for (int c = 0; c < Categories; c++)
            {
                headings[c] = ScreenKit.Heading(card, null, Left + c * (Column + Gap) + 4, 60, Column - 8);
                headings[c].name = "Kategorie";
            }
            var entries = BuildingCatalog.Entries;
            tiles = new Tile[entries.Count];
            var rows = new int[Categories];
            for (int i = 0; i < entries.Count; i++)
            {
                int category = Mathf.Clamp((int)entries[i].Category, 0, Categories - 1);
                int row = rows[category]++;
                tiles[i] = MakeTile(entries[i], category, Left + category * (Column + Gap), GridY + row * (TileHeight + 6));
            }
            upgradeHeading = ScreenKit.Heading(card, null, Left + 4, UpgradeY - 30, 400);
            upgradeHeading.name = "Ausbauten";
            var lines = BuildingCatalog.UpgradeLines;
            upgrades = new UpgradeTile[lines.Count];
            float upgradeWidth = (Width - 2 * Left - (lines.Count - 1) * Gap) / Mathf.Max(1, lines.Count);
            for (int i = 0; i < lines.Count; i++)
                upgrades[i] = MakeUpgrade(lines[i], Left + i * (upgradeWidth + Gap), UpgradeY, upgradeWidth);
            footer = ScreenKit.KeyHint(card, 28, Height - 36, Width - 56, TextAlignmentOptions.Midline);
            footer.name = "Fußzeile";
        }

        private Tile MakeTile(BuildingEntry entry, int category, float x, float y)
        {
            var tile = new Tile { Entry = entry, Category = category };
            var (button, label) = ScreenKit.Pill(card, x, y, Column, TileHeight, 14, () => Choose(tile));
            label.gameObject.SetActive(false);
            button.name = "BuildEntry:" + entry.Id;
            tile.Button = button;
            tile.Image = button.GetComponent<Image>();
            UiKit.Round(tile.Image, 14);
            var box = (RectTransform)button.transform;
            tile.Name = Text(box, "Name", 10, 5, Column - 20, 20, 15, UiKit.Paper, TextRole.Value, true);
            tile.Purpose = Text(box, "Zweck", 10, 26, Column - 20, 30, 12, UiKit.Muted, TextRole.Body, false);
            tile.Purpose.alignment = TextAlignmentOptions.TopLeft;
            tile.Cost = Text(box, "Kosten", 10, 57, 104, 18, 13, UiKit.Selection, TextRole.Value, true);
            tile.Unlock = Text(box, "Freischaltung", 116, 57, Column - 126, 18, 12, UiKit.Mint, TextRole.Value, false);
            tile.Unlock.alignment = TextAlignmentOptions.MidlineRight;
            tile.Size = Text(box, "Stellfläche", 10, 75, Column - 20, 16, 11, UiKit.Muted, TextRole.Caption, false);
            tile.Status = Text(box, "Status", 10, 91, Column - 20, 18, 12, UiKit.Paper, TextRole.Body, false);
            return tile;
        }

        private UpgradeTile MakeUpgrade(string line, float x, float y, float width)
        {
            var tile = new UpgradeTile { Line = line };
            var (button, label) = ScreenKit.Pill(card, x, y, width, UpgradeHeight, 13, () => Upgrade(tile));
            label.gameObject.SetActive(false);
            button.name = "BuildingUpgrade:" + line;
            UiKit.Round(button.GetComponent<Image>(), 14);
            var box = (RectTransform)button.transform;
            tile.Button = button;
            tile.Name = Text(box, "Name", 10, 3, width - 20, 18, 13, UiKit.Paper, TextRole.Value, true);
            tile.Level = Text(box, "Stufe", 10, 21, width - 20, 16, 12, UiKit.Mint, TextRole.Body, false);
            tile.Price = Text(box, "Preis", 10, 39, 70, 18, 12, UiKit.Selection, TextRole.Value, true);
            tile.Status = Text(box, "Status", 80, 39, width - 90, 18, 11, UiKit.Muted, TextRole.Caption, false);
            tile.Status.alignment = TextAlignmentOptions.MidlineRight;
            return tile;
        }

        private static TextMeshProUGUI Text(RectTransform parent, string name, float x, float y, float w, float h, int size,
            Color color, TextRole role, bool bold)
        {
            var label = UiKit.Label(parent, UiKit.Font, x, y, w, h, size, color, role, bold);
            label.name = name;
            return label;
        }

        // ------------------------------------------------------------------ actions

        /// <summary>Entry clicked (mouse, Enter, pad A): one call per frame, the rules live in EarthMining.</summary>
        private void Choose(Tile tile)
        {
            if (!mining || mining.Menu != FieldMenu.Build || Time.frameCount == chosenFrame) return;
            chosenFrame = Time.frameCount;
            if (!mining.ChooseBuilding(tile.Entry)) dirty = true;
        }

        private void Upgrade(UpgradeTile tile)
        {
            if (!mining || mining.Menu != FieldMenu.Build || !mining.Buildings) return;
            if (Time.unscaledTime - tile.LastClick < DoubleClickSeconds || Time.frameCount == chosenFrame) return;
            tile.LastClick = Time.unscaledTime;
            chosenFrame = Time.frameCount;
            mining.Buildings.TryUpgradeLine(tile.Line);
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
                dirty = true;
                if (open)
                {
                    openedFrame = Time.frameCount;
                    veil.SetAsLastSibling();
                    Refresh();
                    Focus(FirstAvailable());
                }
            }
            if (!open) return;
            Navigate();
            if (!open) return;
            int signature = Signature();
            if (dirty || signature != shownSignature) Refresh();
            var events = EventSystem.current;
            if (events && !events.currentSelectedGameObject) Focus(FirstAvailable());
        }

        /// <summary>Tab / LB / RB switch the category column, Enter and pad A choose the focused entry.</summary>
        private void Navigate()
        {
            var keys = Keyboard.current;
            var pad = Gamepad.current;
            int step = 0;
            if (keys?.tabKey.wasPressedThisFrame == true) step = keys.shiftKey.isPressed ? -1 : 1;
            if (pad?.rightShoulder.wasPressedThisFrame == true) step = 1;
            if (pad?.leftShoulder.wasPressedThisFrame == true) step = -1;
            if (step != 0) Focus(FirstOf(Wrap(SelectedCategory() + step)));
            // The panel's own open frame never chooses (the key that opened it is still down).
            if (Time.frameCount == openedFrame) return;
            bool submit = keys?.enterKey.wasPressedThisFrame == true || keys?.numpadEnterKey.wasPressedThisFrame == true ||
                pad?.buttonSouth.wasPressedThisFrame == true;
            if (!submit) return;
            var events = EventSystem.current;
            var selected = events ? events.currentSelectedGameObject : null;
            if (!selected) return;
            foreach (var tile in tiles)
                if (tile.Button.gameObject == selected) { Choose(tile); return; }
            foreach (var tile in upgrades)
                if (tile.Button.gameObject == selected) { Upgrade(tile); return; }
        }

        private static int Wrap(int category) => (category % Categories + Categories) % Categories;

        private int SelectedCategory()
        {
            var events = EventSystem.current;
            var selected = events ? events.currentSelectedGameObject : null;
            if (selected)
                foreach (var tile in tiles)
                    if (tile.Button.gameObject == selected) return tile.Category;
            return -1;
        }

        /// <summary>First entry of a category (skips empty categories forwards).</summary>
        private Tile FirstOf(int category)
        {
            for (int c = 0; c < Categories; c++)
            {
                int wanted = Wrap(category + c);
                foreach (var tile in tiles)
                    if (tile.Category == wanted) return tile;
            }
            return tiles.Length > 0 ? tiles[0] : null;
        }

        /// <summary>First entry that can be chosen right now (the pad's A builds it), else the first entry.</summary>
        private Tile FirstAvailable()
        {
            if (mining.Buildings)
                foreach (var tile in tiles)
                    if (tile.Entry.Selectable && mining.Buildings.Problem(tile.Entry, out _) == null) return tile;
            return tiles.Length > 0 ? tiles[0] : null;
        }

        private static void Focus(Tile tile)
        {
            var events = EventSystem.current;
            if (events && tile != null) events.SetSelectedGameObject(tile.Button.gameObject);
        }

        /// <summary>Changes whenever a shown value could change (balance, contracts, buildings, devices, language). No allocation.</summary>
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
                hash = hash * 31 + mining.RobotCount(RobotFleet.Drill);
                hash = hash * 31 + mining.RobotCount(RobotFleet.Precision);
                hash = hash * 31 + mining.RobotCount(RobotFleet.Sweeper);
                hash = hash * 31 + mining.RobotCount(RobotFleet.Giant);
                if (mining.Pump && mining.Pump.Pump != null) hash = hash * 31 + (mining.Pump.Pump.Built ? 1 : 0);
                hash = hash * 31 + Localization.Revision;
                return hash;
            }
        }

        // ------------------------------------------------------------------ texts

        private void Refresh()
        {
            dirty = false;
            shownSignature = Signature();
            var buildings = mining.Buildings;
            var freight = mining.Elevator.Freight;
            title.text = Localization.Text("panel.title");
            wallet.text = Localization.Format("panel.wallet", freight.Credits);
            for (int c = 0; c < Categories; c++) headings[c].text = Localization.Text("building.category." + CategoryKey(c));
            upgradeHeading.text = Localization.Text("panel.upgrades");
            footer.text = UiText.Keys(Localization.Text("panel.footer"));
            foreach (var tile in tiles) FillTile(tile, buildings, freight.CompletedContracts);
            foreach (var tile in upgrades) FillUpgrade(tile, buildings);
        }

        private static string CategoryKey(int category) => (BuildingCategory)category switch
        {
            BuildingCategory.Logistics => "logistics",
            BuildingCategory.Vehicles => "vehicles",
            BuildingCategory.Robots => "robots",
            BuildingCategory.Resources => "resources",
            _ => "base"
        };

        private void FillTile(Tile tile, BuildingRegistry buildings, int completed)
        {
            var entry = tile.Entry;
            tile.Name.text = Localization.Text(entry.NameKey);
            tile.Purpose.text = Localization.Text(entry.PurposeKey);
            int price = buildings ? buildings.PriceOf(entry) : entry.Price(0);
            tile.Cost.text = !entry.Selectable || entry.Tiers == 0 ? Localization.Text("panel.noCost")
                : entry.Upgradeable ? Localization.Format("panel.costLevels", price, entry.Tiers)
                : Localization.Format("panel.cost", price);
            int unlock = UnlockOf(entry);
            bool unlocked = unlock <= completed;
            tile.Unlock.text = unlock <= 0 ? Localization.Text("panel.free") : Localization.Format("panel.fromContract", unlock);
            tile.Unlock.color = unlocked ? UiKit.Mint : UiKit.Pink;
            tile.Size.text = entry.IsGrid
                ? Localization.Format("panel.sizeGrid", entry.Size.x.ToString("0.#"), entry.Size.y.ToString("0.#"), entry.Cells.x, entry.Cells.y)
                : Localization.Format("panel.size", entry.Size.x.ToString("0.#"), entry.Size.y.ToString("0.#"));
            string problem = null;
            object argument = null;
            if (!entry.Selectable) problem = "panel.displayOnly";
            else if (buildings) problem = buildings.Problem(entry, out argument);
            if (problem != null)
            {
                tile.Status.text = Localization.Format(problem, argument);
                tile.Status.color = UiKit.Pink;
            }
            else
            {
                int count = buildings ? buildings.CountOf(entry) : 0;
                int limit = buildings ? buildings.LimitOf(entry) : BuildingCatalog.Limit(entry, completed, -1);
                tile.Status.text = limit >= BuildingCatalog.Unlimited ? Localization.Format("panel.countOpen", count)
                    : Localization.Format("panel.count", count, limit);
                tile.Status.color = UiKit.Mint;
            }
            // Locked entries stay clickable (they name their reason); they only look dimmer.
            tile.Image.color = problem == null ? Color.white : new Color(.78f, .78f, .86f, 1f);
        }

        /// <summary>Real unlock of an entry: devices ask their own systems, grid buildings their first level.</summary>
        private int UnlockOf(BuildingEntry entry)
        {
            switch (entry.Id)
            {
                case "hopper":
                case "mast":
                    return mining.Beams ? mining.Beams.Settings.UnlockAfterContracts : entry.UnlockContracts(0);
                case "robot":
                    return mining.Robot ? mining.Robot.Settings.UnlockAfterContracts : entry.UnlockContracts(0);
                case "pump":
                    return mining.Pump ? mining.Pump.Settings.UnlockAfterContracts : entry.UnlockContracts(0);
                case "sweeper":
                    return mining.Sweepers ? mining.Sweepers.Spec.UnlockAfterContracts : entry.UnlockContracts(0);
                case "giant":
                    return mining.Fleet ? mining.Fleet.Spec.UnlockAfterContracts : entry.UnlockContracts(0);
                default:
                    return entry.Selectable ? entry.UnlockContracts(0) : 0;
            }
        }

        private void FillUpgrade(UpgradeTile tile, BuildingRegistry buildings)
        {
            bool beam = tile.Line == "beam";
            tile.Name.text = Localization.Text("building." + tile.Line);
            if (!buildings)
            {
                tile.Level.text = tile.Price.text = tile.Status.text = string.Empty;
                return;
            }
            int level = buildings.UpgradeLevel(tile.Line);
            int price = buildings.UpgradePrice(tile.Line);
            string problem = buildings.UpgradeProblem(tile.Line, out object argument);
            bool maxed = problem == "building.maxLevel";
            if (beam)
                tile.Level.text = maxed ? Localization.Format("panel.beamMax", BeamTiers.Numeral(level))
                    : Localization.Format("panel.beamLevel", BeamTiers.Numeral(level), BeamTiers.Numeral(level + 1));
            else
                tile.Level.text = maxed ? Localization.Format("panel.upgradeMax", level + 1)
                    : Localization.Format("panel.upgradeLevel", level + 1, level + 2);
            tile.Price.text = price > 0 ? Localization.Format("panel.cost", price) : string.Empty;
            tile.Status.text = problem != null ? Localization.Format(problem, argument) : Localization.Text("panel.ready");
            tile.Status.color = problem != null ? UiKit.Pink : UiKit.Mint;
        }
    }
}
