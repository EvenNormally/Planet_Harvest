using System;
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
    /// <summary>
    /// Character screen (FieldMenu.Skills, key K): three tabs (movement / carrying &amp; delivering / sensing), one tile per
    /// node with symbol, level pips, effect, requirement and price. The tiles stand as a tree: a node's successors are one
    /// column to its right, joined by a line that lights up once the node is owned. Owned nodes carry the cyan light
    /// strip, a level that can be bought now an ochre frame and price plate, everything else is grey. Retired nodes get no
    /// tile. A level that waits for contracts shows "from contract N". A click buys the next level with the shared credits
    /// (a guest asks the host).
    /// Names follow Docs/QA/Testvertrag.md: tiles "SkillNode:&lt;id&gt;", tabs "SkillTab:&lt;tab&gt;".
    /// </summary>
    public sealed class SkillMenu : MonoBehaviour
    {
        private const float Width = 1180, Height = 660, TabWidth = 374, TabStride = 383, TabY = 62, TabHeight = 44, GridY = 122;
        // Three columns with room for the lines between them (3 × 340 + 2 × 60 = 1140), four rows above the footer.
        private const float Column = 340, ColumnGap = 60, TileHeight = 106, RowGap = 16, PriceWidth = 112;
        private const int Columns = 3;
        /// <summary>A second click on the same node within this time is a double click and is ignored.</summary>
        public const float DoubleClickSeconds = .3f;

        private sealed class Tile
        {
            public int Index, Tab;
            public int Column, Row;
            public Button Button;
            public Image Symbol, Frame, PricePlate, PriceSymbol;
            public Image[] Pips;
            public TextMeshProUGUI Hidden, Title, Effect, Requirement, Level, Price;
            public float LastClick = -10;
        }

        /// <summary>Piece of the line from a node to its successors.</summary>
        private struct Link
        {
            public int Parent, Tab;
            public Image Line;
        }

        /// <summary>Tab keys: skill.tab.&lt;key&gt; and the object name SkillTab:&lt;key&gt;.</summary>
        public static readonly string[] Tabs = { "move", "carry", "sense" };
        private EarthMining mining;
        private RectTransform veil, card;
        private readonly Tile[] tiles = new Tile[SkillCatalog.Count];
        private readonly List<Link> links = new List<Link>();
        private readonly int[] freeRow = new int[Columns];
        private readonly Button[] tabButtons = new Button[3];
        private readonly TextMeshProUGUI[] tabLabels = new TextMeshProUGUI[3];
        private TextMeshProUGUI title, wallet, footer;
        private long shownCredits = -1;
        private int shownRevision = -1, shownContracts = -1, language = -1, shownHints = -1, tab;
        private bool open;

        /// <summary>The tab on show (0 movement, 1 carrying &amp; delivering, 2 sensing).</summary>
        public int Tab => tab;

        /// <summary>Tab of a catalog node by its id prefix; -1 for retired nodes (hidden).</summary>
        public static int TabOf(int index)
        {
            var node = SkillCatalog.Nodes[index];
            if (node.Retired) return -1;
            if (node.Id.StartsWith("move", StringComparison.Ordinal) || node.Id.StartsWith("swim", StringComparison.Ordinal)) return 0;
            if (node.Id.StartsWith("carry", StringComparison.Ordinal)) return 1;
            return 2;
        }

        public void Initialize(EarthMining owner, RectTransform screen)
        {
            mining = owner;
            veil = ScreenKit.Veil(screen, "Skilltree", out card, new Vector2(Width, Height));
            var background = card.gameObject.AddComponent<Image>();
            background.color = UiKit.Deep;
            background.raycastTarget = true;
            UiKit.Round(background, 30);
            title = UiKit.Label(card, UiKit.Font, 28, 14, 460, 36, 30, UiKit.Paper, TextRole.Title, true);
            var purse = UiKit.Box(card, Width - 200, 16, 180, 36, ScreenKit.Well);
            purse.name = "Guthabenplatte";
            UiKit.Round(purse, 16);
            UiKit.Picture(purse.rectTransform, "Credits-Symbol", IconKit.Get(Icon.Credits), 12, 6, 24, 24);
            wallet = UiKit.Label(purse.rectTransform, UiKit.Font, 42, 2, 124, 32, 20, UiKit.Selection, TextRole.Value, true,
                TextAlignmentOptions.MidlineRight);
            wallet.name = "Guthaben";
            for (int t = 0; t < Tabs.Length; t++)
            {
                int index = t;
                (tabButtons[t], tabLabels[t]) = ScreenKit.Pill(card, 20 + t * TabStride, TabY, TabWidth, TabHeight, 18, () => ShowTab(index), ButtonVoice.Tab);
                tabButtons[t].name = "SkillTab:" + Tabs[t];
                UiKit.Picture((RectTransform)tabButtons[t].transform, "Reiter-Symbol", IconKit.Get(TabIcons[t], UiKit.Paper), 16, 11, 22, 22);
            }
            for (int i = 0; i < SkillCatalog.Count; i++)
                if (TabOf(i) >= 0) tiles[i] = new Tile { Index = i, Tab = TabOf(i) };
            for (int t = 0; t < Tabs.Length; t++)
            {
                Array.Clear(freeRow, 0, freeRow.Length);
                foreach (var tile in tiles)
                    if (tile != null && tile.Tab == t && !HasParent(tile)) Place(tile, 0, Mathf.Max(freeRow));
            }
            // Lines first, so they lie under the tiles.
            foreach (var tile in tiles) if (tile != null) MakeLinks(tile);
            foreach (var tile in tiles) if (tile != null) MakeTile(tile);
            footer = ScreenKit.KeyHint(card, 28, Height - 34, Width - 56, TextAlignmentOptions.Midline);
            ShowTab(0);
        }

        private static readonly Icon[] TabIcons = { Icon.ActWalk, Icon.Backpack, Icon.ActScan };

        /// <summary>Symbol of a node: what it changes, read without the text.</summary>
        private static Icon SymbolOf(int index) => index switch
        {
            SkillCatalog.MoveSpeed => Icon.ActWalk, SkillCatalog.MoveSprint => Icon.Speed, SkillCatalog.MoveJump => Icon.ActJump,
            SkillCatalog.MoveAirJump => Icon.ActUpgrade, SkillCatalog.MoveDash => Icon.ActMove, SkillCatalog.MoveThrust => Icon.ActUnload,
            SkillCatalog.SwimSpeed => Icon.StateDrop, SkillCatalog.SwimDive => Icon.ActLoad, SkillCatalog.CarryRemote => Icon.ActFlow,
            SkillCatalog.CarryOre => Icon.Backpack, SkillCatalog.ToolSonar => Icon.ActScan, SkillCatalog.ToolSonarRange => Icon.Radius,
            SkillCatalog.SenseBearing => Icon.Gem, _ => Icon.Star
        };

        /// <summary>The node has a predecessor on the same tab (a line leads to it).</summary>
        private bool HasParent(Tile tile)
        {
            int parent = SkillCatalog.Nodes[tile.Index].Requires;
            return parent >= 0 && tiles[parent] != null && tiles[parent].Tab == tile.Tab;
        }

        /// <summary>Puts a node into the tree: its first successor beside it, the others below that one.</summary>
        private void Place(Tile tile, int column, int row)
        {
            tile.Column = Mathf.Min(column, Columns - 1);
            tile.Row = Mathf.Max(row, freeRow[tile.Column]);
            freeRow[tile.Column] = tile.Row + 1;
            foreach (var next in tiles)
                if (next != null && HasParent(next) && SkillCatalog.Nodes[next.Index].Requires == tile.Index) Place(next, column + 1, tile.Row);
        }

        private static float X(int column) => 20 + column * (Column + ColumnGap);
        private static float Y(int row) => GridY + row * (TileHeight + RowGap);

        /// <summary>Lines from a node to its successors: a stem, one upright per step down, one branch per successor.</summary>
        private void MakeLinks(Tile tile)
        {
            const float thick = 3;
            float left = X(tile.Column) + Column, middle = left + ColumnGap * .5f;
            int from = -1;
            foreach (var next in tiles)
            {
                if (next == null || !HasParent(next) || SkillCatalog.Nodes[next.Index].Requires != tile.Index || next.Column <= tile.Column) continue;
                if (from < 0)
                {
                    from = tile.Row;
                    AddLink(tile, left, Y(tile.Row) + (TileHeight - thick) * .5f, ColumnGap * .5f, thick);
                }
                float centre = Y(next.Row) + (TileHeight - thick) * .5f;
                if (next.Row > from) AddLink(tile, middle, Y(from) + (TileHeight + thick) * .5f, thick, Y(next.Row) - Y(from));
                from = next.Row;
                float start = next.Row > tile.Row ? middle + thick : middle;
                AddLink(tile, start, centre, X(next.Column) - start, thick);
            }
        }

        private void AddLink(Tile parent, float x, float y, float w, float h)
        {
            var line = UiKit.Box(card, x, y, w, h, UiKit.NavyLight);
            line.name = "Verbindung";
            links.Add(new Link { Parent = parent.Index, Tab = parent.Tab, Line = line });
        }

        private void MakeTile(Tile tile)
        {
            (tile.Button, tile.Hidden) = ScreenKit.Pill(card, X(tile.Column), Y(tile.Row), Column, TileHeight, 14, () => Buy(tile));
            tile.Hidden.gameObject.SetActive(false);
            tile.Button.name = "SkillNode:" + SkillCatalog.Nodes[tile.Index].Id;
            var box = (RectTransform)tile.Button.transform;
            UiKit.Round(tile.Button.GetComponent<Image>(), 14);
            // Ochre frame while the next level can be bought.
            tile.Frame = UiKit.Box(box, 0, 0, Column, TileHeight, UiKit.Selection);
            tile.Frame.name = "Kaufrahmen";
            UiKit.Outline(tile.Frame, 14);
            tile.Symbol = UiKit.Picture(box, "Symbol", IconKit.Get(SymbolOf(tile.Index), UiKit.Paper), 13, 9, 24, 24);
            tile.Title = Text(box, "Titel", 46, 5, Column - 46 - 90, 21, 16, UiKit.Paper, true);
            tile.Level = Text(box, "Stufe", Column - 88, 5, 74, 21, 13, UiKit.Muted, true);
            tile.Level.alignment = TextAlignmentOptions.MidlineRight;
            tile.Pips = ScreenKit.Pips(box, 46, 28, SkillCatalog.Nodes[tile.Index].MaxLevel, 20);
            tile.Effect = Text(box, "Wirkung", 14, 41, Column - 28, 33, 12, UiKit.Paper, false);
            tile.Requirement = Text(box, "Voraussetzung", 14, 74, Column - 14 - PriceWidth - 22, 28, 12, UiKit.Muted, false);
            // Predecessor and stage in one line ("Benötigt: Flinke Fühler · nach Stufe 4") are wider than the column: shrink, never cut.
            tile.Requirement.enableAutoSizing = true;
            tile.Requirement.fontSizeMin = 9;
            tile.Requirement.fontSizeMax = 12;
            tile.PricePlate = UiKit.Box(box, Column - PriceWidth - 14, 76, PriceWidth, 23, UiKit.Ink);
            tile.PricePlate.name = "Preisplatte";
            UiKit.Round(tile.PricePlate, 8);
            tile.PriceSymbol = UiKit.Picture(tile.PricePlate.rectTransform, "Preissymbol", IconKit.Get(Icon.Credits), 7, 3.5f, 16, 16);
            tile.Price = Text(tile.PricePlate.rectTransform, "Preis", 27, 1, PriceWidth - 36, 21, 14, UiKit.Selection, true);
            tile.Price.alignment = TextAlignmentOptions.MidlineRight;
        }

        /// <summary>
        /// Look of a tile: owned = light strip, buyable now = ochre frame and plate, otherwise grey. A node whose
        /// predecessor or contract is missing says so in ochre.
        /// </summary>
        private static void Paint(Tile tile, int level, bool maxed, bool buyable, bool waits)
        {
            bool owned = level > 0;
            ScreenKit.SetActive(tile.Button, tile.Hidden, owned);
            // An owned node stays lit when nothing can be bought (the button is then disabled).
            var colors = tile.Button.colors;
            Color resting = owned ? UiKit.TileActive : UiKit.TileOff;
            if (colors.disabledColor != resting)
            {
                colors.disabledColor = resting;
                tile.Button.colors = colors;
            }
            bool lit = owned || buyable;
            tile.Frame.gameObject.SetActive(buyable);
            tile.Symbol.color = lit ? Color.white : (Color)UiKit.Steel;
            tile.Title.color = tile.Effect.color = lit ? UiKit.Paper : UiKit.Muted;
            tile.Level.color = owned ? UiKit.Mint : UiKit.Muted;
            ScreenKit.SetPips(tile.Pips, level);
            tile.Requirement.color = waits ? UiKit.Selection : UiKit.Muted;
            tile.PricePlate.color = buyable ? UiKit.Selection : UiKit.Ink;
            tile.PriceSymbol.sprite = maxed ? IconKit.Get(Icon.StateTick, UiKit.Mint)
                : IconKit.Get(Icon.Credits, buyable ? UiKit.OnBright : waits ? UiKit.Steel : UiKit.Selection);
            tile.Price.color = maxed ? UiKit.Mint : buyable ? UiKit.OnBright : waits ? UiKit.Muted : UiKit.Selection;
        }

        private static TextMeshProUGUI Text(RectTransform parent, string name, float x, float y, float w, float h, int size,
            Color color, bool bold)
        {
            var label = UiKit.Label(parent, UiKit.Font, x, y, w, h, size, color, bold ? TextRole.Value : TextRole.Body, bold);
            label.name = name;
            return label;
        }

        private void Buy(Tile tile)
        {
            if (Time.unscaledTime - tile.LastClick < DoubleClickSeconds) return;
            tile.LastClick = Time.unscaledTime;
            mining.ChooseSkill(tile.Index);
        }

        /// <summary>Shows one tab: only its tiles are active.</summary>
        public void ShowTab(int index)
        {
            tab = Mathf.Clamp(index, 0, Tabs.Length - 1);
            foreach (var tile in tiles)
                if (tile != null) tile.Button.gameObject.SetActive(tile.Tab == tab);
            foreach (var link in links) link.Line.gameObject.SetActive(link.Tab == tab);
            for (int t = 0; t < Tabs.Length; t++) ScreenKit.SetActive(tabButtons[t], tabLabels[t], t == tab);
            shownRevision = -1;
            if (open) Focus();
        }

        private void Focus()
        {
            var events = EventSystem.current;
            if (!events) return;
            GameObject target = tabButtons[tab].gameObject;
            foreach (var tile in tiles)
                if (tile != null && tile.Tab == tab) { target = tile.Button.gameObject; break; }
            events.SetSelectedGameObject(target);
        }

        private void Update()
        {
            if (!mining) return;
            bool wanted = mining.Menu == FieldMenu.Skills;
            if (wanted != open)
            {
                open = wanted;
                veil.gameObject.SetActive(open);
                shownRevision = -1;
                if (open)
                {
                    veil.SetAsLastSibling();
                    ShowTab(tab);
                }
            }
            if (!open) return;
            var keys = Keyboard.current;
            var pad = Gamepad.current;
            int step = 0;
            if (keys?.qKey.wasPressedThisFrame == true || pad?.leftShoulder.wasPressedThisFrame == true) step = -1;
            if (keys?.rKey.wasPressedThisFrame == true || pad?.rightShoulder.wasPressedThisFrame == true) step = 1;
            if (step != 0)
            {
                UiSound.Press(ButtonVoice.Tab);
                ShowTab((tab + step + Tabs.Length) % Tabs.Length);
            }
            var skills = mining.Equipment.Upgrades.Skills;
            var freight = mining.Elevator.Freight;
            long credits = freight.Credits;
            int completed = freight.CompletedContracts;
            if (credits == shownCredits && skills.Revision == shownRevision && completed == shownContracts &&
                language == Localization.Revision && shownHints == InputHints.Revision) return;
            shownCredits = credits;
            shownRevision = skills.Revision;
            shownContracts = completed;
            language = Localization.Revision;
            shownHints = InputHints.Revision;
            title.text = Localization.Text("skill.screenTitle").ToUpperInvariant();
            wallet.text = Localization.Number(credits);
            // The skill key closes the screen too, but only the keyboard has one.
            string back = MenuKeys.Of(GuideKey.Pause);
            if (InputHints.Raw(GuideKey.Skills) != InputHints.Unbound) back = MenuKeys.Of(GuideKey.Skills) + "/" + back;
            footer.text = UiText.Keys(Localization.Format("field.keysSkills", MenuKeys.Tabs, MenuKeys.Click, back));
            for (int t = 0; t < Tabs.Length; t++) tabLabels[t].text = Localization.Text("skill.tab." + Tabs[t]);
            foreach (var tile in tiles)
            {
                if (tile == null) continue;
                var node = SkillCatalog.Nodes[tile.Index];
                int level = skills.Level(tile.Index);
                bool maxed = skills.IsMaxed(tile.Index);
                tile.Title.text = Localization.Text("skill." + node.Id);
                tile.Effect.text = Effect(tile.Index, level);
                tile.Level.text = Localization.Format("skill.level", level);
                tile.Requirement.text = Requirement(skills, tile.Index, completed);
                tile.Price.text = maxed ? Localization.Text("skill.complete") : Localization.Number(skills.NextPrice(tile.Index));
                bool buyable = skills.CanBuy(tile.Index, credits, completed);
                bool waits = !maxed && !(skills.PrerequisiteMet(tile.Index) && skills.ContractsMet(tile.Index, completed));
                tile.Button.interactable = buyable;
                Paint(tile, level, maxed, buyable, waits);
            }
            foreach (var link in links) link.Line.color = skills.Level(link.Parent) > 0 ? UiKit.CyanGlow : UiKit.NavyLight;
            var events = EventSystem.current;
            if (events && !events.currentSelectedGameObject) Focus();
        }

        /// <summary>Predecessor and contract threshold of the next level ("from contract N" while it waits).</summary>
        private static string Requirement(SkillSet skills, int index, int completed)
        {
            var node = SkillCatalog.Nodes[index];
            string predecessor = node.Requires >= 0 ? Localization.Text("skill." + SkillCatalog.Nodes[node.Requires].Id) : null;
            int needed = skills.NextRequiredContracts(index);
            bool waits = !skills.IsMaxed(index) && completed < needed;
            if (waits && predecessor != null && skills.Level(node.Requires) == 0)
                return Localization.Format("skill.requiresFrom", predecessor, needed);
            if (waits) return Localization.Format("skill.fromContract", needed);
            return predecessor != null ? Localization.Format("skill.requires", predecessor) : Localization.Text("skill.noRequirement");
        }

        /// <summary>Effect text; staged skills describe the level the next purchase gives (the top level when complete).</summary>
        private static string Effect(int index, int level)
        {
            string key = "skill.effect." + SkillCatalog.Nodes[index].Id;
            int shown = Mathf.Min(level + 1, SkillCatalog.Nodes[index].MaxLevel);
            switch (index)
            {
                case SkillCatalog.CarryRemote:
                    return Localization.Format(key, shown, PackUplink.RateCubicMetresPerSecond(shown));
                case SkillCatalog.MoveDash:
                    return Localization.Format(key, shown, MovementBoost.DashDistance(shown), MovementBoost.DashCharges(shown),
                        MovementBoost.DashCooldown(shown));
                case SkillCatalog.MoveThrust:
                    return Localization.Format(key, shown, MovementBoost.ThrustClimbRate(shown), MovementBoost.ThrustFuel(shown));
                case SkillCatalog.CarryOre:
                    return Localization.Format(key, shown, Mathf.RoundToInt(SkillSet.OreCompartmentShareAt(shown) * 100));
                default:
                    return Localization.Text(key);
            }
        }
    }
}
