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
    /// Skill screen (FieldMenu.Skills, key K) in the "Gehäuse" look: three tabs (movement / carrying &amp; delivering /
    /// sensing), the tree of the tab on the left glass, the chosen node on the right one. A node's successors stand one
    /// column to its right, joined by a line that lights up once the node is owned. A tile shows symbol, name, level pips
    /// and price; a yellow frame means that its next level can be bought now, a cyan one that it is chosen. A click only
    /// chooses: effect, requirement and key figures stand beside the tree, and the yellow key buys the next level with the
    /// shared credits (a guest asks the host). Retired nodes get no tile.
    /// Names: tiles "SkillNode:&lt;id&gt;" with the texts "Preis" and "Stufe", tabs "SkillTab:&lt;tab&gt;", the chosen node
    /// <see cref="DetailName"/> with the texts "Wirkung" and "Voraussetzung", the key <see cref="BuyName"/>.
    /// </summary>
    public sealed class SkillMenu : MonoBehaviour
    {
        public const string BuyName = "Skill:Kaufen", DetailName = "Skill:Detail";
        private const float Width = 1080, Height = 620, PaneY = CasingKit.Row + CasingKit.Gap;
        // Three columns with room for the lines between them and four rows fill the glass of the tree.
        private const float TreeWidth = 704, Edge = 14, Column = 208, ColumnGap = 26, TileHeight = 104, RowGap = 14, DetailWidth = 336;
        private const int Columns = 3;
        /// <summary>A second press on the key for the same node within this time is a double click and is ignored.</summary>
        public const float DoubleClickSeconds = .3f;

        private sealed class Tile
        {
            public int Index, Tab;
            public int Column, Row;
            public StationTile Plate;
            public Image Symbol, PriceSymbol;
            public CasingShape Pips;
            public TextMeshProUGUI Title, Level, Price;
            /// <summary>Name in <see cref="UnlockMemory"/>, the word "new", and whether the opening was played on this visit.</summary>
            public string News;
            public CasingBadge New;
            public bool Opened;
            public float LastClick = -10;
        }

        /// <summary>Piece of the line from a node to its successors.</summary>
        private struct Link
        {
            public int Parent;
            public Image Line;
        }

        /// <summary>Tab keys: skill.tab.&lt;key&gt; and the object name SkillTab:&lt;key&gt;.</summary>
        public static readonly string[] Tabs = { "move", "carry", "sense" };
        private EarthMining mining;
        private CasingWindow window;
        private readonly Tile[] tiles = new Tile[SkillCatalog.Count];
        private readonly List<Link> links = new List<Link>();
        private readonly int[] freeRow = new int[Columns];
        /// <summary>One holder per tab with its lines and tiles, and the node chosen on it.</summary>
        private readonly RectTransform[] pages = new RectTransform[3];
        private readonly Tile[] chosen = new Tile[3];
        private CasingSwitch tabSwitch;
        private readonly CasingBadge[] counters = new CasingBadge[3];
        private readonly List<string> looked = new List<string>();
        private CasingReadout wallet;
        // The chosen node.
        private Image symbol, lamp;
        private TextMeshProUGUI nodeName, tabName, effectCaption, effect, requirement, footer;
        private CasingStat levelStat, priceStat;
        private CasingKey buy;
        private SavingsGoalPin pin;
        private long shownCredits = -1;
        private int shownRevision = -1, shownContracts = -1, language = -1, shownHints = -1, shownNews = -1, tab;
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
            window = CasingFrame.Window(screen, "Skilltree", new Vector2(Width, Height), WindowPlace.Centre, () => mining.CloseMenu());
            wallet = StationPurse.Add(window, 170);
            Vector2 room = window.BodySize;
            tabSwitch = CasingControls.Switch(window.Main, "Reiter", 0, 0, room.x, CasingKit.Row, Tabs.Length, ShowTab);
            for (int t = 0; t < Tabs.Length; t++)
            {
                tabSwitch.Buttons[t].name = "SkillTab:" + Tabs[t];
                CasingKit.Picture((RectTransform)tabSwitch.Buttons[t].transform, "Reiter-Symbol", IconKit.Get(TabIcons[t], CasingKit.Cream), 14, 7, 22, 22,
                    Color.white);
                counters[t] = CasingReveal.Counter((RectTransform)tabSwitch.Buttons[t].transform, "Neu", room.x / Tabs.Length - 32,
                    (CasingKit.Row - 8 - CasingReveal.CounterSize) / 2);
            }

            var tree = CasingKit.Pane(window.Main, "Baum", 0, PaneY, TreeWidth, room.y - PaneY, false).rectTransform;
            for (int i = 0; i < SkillCatalog.Count; i++)
                if (TabOf(i) >= 0) tiles[i] = new Tile { Index = i, Tab = TabOf(i), News = UnlockFeed.SkillKey(SkillCatalog.Nodes[i].Id) };
            for (int t = 0; t < Tabs.Length; t++)
            {
                pages[t] = (RectTransform)new GameObject("Seite " + Tabs[t], typeof(RectTransform)).transform;
                pages[t].SetParent(tree, false);
                CasingKit.Stretch(pages[t], 0, 0, 0, 0);
                Array.Clear(freeRow, 0, freeRow.Length);
                foreach (var tile in tiles)
                {
                    if (tile == null || tile.Tab != t) continue;
                    chosen[t] ??= tile;
                    if (!HasParent(tile)) Place(tile, 0, Mathf.Max(freeRow));
                }
            }
            // Lines first, so they lie under the tiles.
            foreach (var tile in tiles) if (tile != null) MakeLinks(tile);
            foreach (var tile in tiles) if (tile != null) MakeTile(tile);
            MakeDetail(TreeWidth + CasingKit.Gap, room.y);
            ShowTab(0);
        }

        /// <summary>The glass with the chosen node and the key below it.</summary>
        private void MakeDetail(float x, float bottom)
        {
            float height = bottom - PaneY - CasingKit.KeyHeight - CasingKit.Gap, wide = DetailWidth - 32, half = (wide - CasingKit.Gap) * .5f;
            var glass = CasingKit.Pane(window.Main, DetailName, x, PaneY, DetailWidth, height, false).rectTransform;
            symbol = CasingGauges.Node(glass, "Bild", 16, 14, 62, IconKit.Get(Icon.Star));
            nodeName = CasingKit.Text(glass, "Name", 90, 16, DetailWidth - 106, 32, 21, CasingKit.Cream, TextRole.Heading, true);
            // Beside the first row of the tree and under the last tab: both lead to it.
            const float pinWidth = 118;
            pin = SavingsGoalPin.Button(glass, mining, DetailWidth - 16 - pinWidth, 48, pinWidth, 34, 12);
            tabName = CasingKit.Text(glass, "Bereich", 90, 48, DetailWidth - 110 - pinWidth, 22, 14, CasingKit.Dim, TextRole.Caption);
            levelStat = CasingGauges.Stat(glass, "Stufenwert", 16, 88, half, 60, null, true);
            priceStat = CasingGauges.Stat(glass, "Preiswert", 16 + half + CasingKit.Gap, 88, half, 60, IconKit.Get(Icon.Credits));
            priceStat.Value.enableAutoSizing = true;
            priceStat.Value.fontSizeMin = 12;
            priceStat.Value.fontSizeMax = 18;
            var about = CasingKit.Tile(glass, "Wirkungsfeld", 16, 156, wide, 146).rectTransform;
            effectCaption = CasingKit.Text(about, "Titel", 14, 8, wide - 28, 20, 13, CasingKit.Dim, TextRole.Caption);
            effect = CasingKit.Text(about, "Wirkung", 14, 32, wide - 28, 106, 16, CasingKit.Cream, TextRole.Body, false, TextAlignmentOptions.TopLeft);
            effect.enableAutoSizing = true;
            effect.fontSizeMin = 13;
            effect.fontSizeMax = 16;
            var needs = CasingKit.Tile(glass, "Bedingung", 16, 310, wide, 62).rectTransform;
            lamp = CasingKit.Lamp(needs, "Lampe", 14, 23, 16);
            requirement = CasingKit.Text(needs, "Voraussetzung", 42, 6, wide - 54, 50, 15, CasingKit.Cream, TextRole.Body);
            footer = CasingKit.Text(glass, "Tasten", 16, 380, wide, height - 388, 13, CasingKit.Dim, TextRole.Hint);
            buy = CasingControls.Key(window.Main, BuyName, x, bottom - CasingKit.KeyHeight, DetailWidth, CasingKit.KeyHeight, Buy, KeyLook.Primary);
        }

        private static readonly Icon[] TabIcons = { Icon.ActWalk, Icon.Backpack, Icon.ActScan };

        /// <summary>Symbol of a node: what it changes, read without the text.</summary>
        internal static Icon SymbolOf(int index) => index switch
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

        private static float X(int column) => Edge + column * (Column + ColumnGap);
        private static float Y(int row) => Edge + row * (TileHeight + RowGap);

        /// <summary>Lines from a node to its successors: a stem, one upright per step down, one branch per successor.</summary>
        private void MakeLinks(Tile tile)
        {
            const float thick = 4;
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
            var line = CasingKit.Box(pages[parent.Tab], x, y, w, h, CasingKit.Track);
            line.name = "Verbindung";
            links.Add(new Link { Parent = parent.Index, Line = line });
        }

        private void MakeTile(Tile tile)
        {
            tile.Plate = new StationTile(pages[tile.Tab], "SkillNode:" + SkillCatalog.Nodes[tile.Index].Id, X(tile.Column), Y(tile.Row), Column, TileHeight,
                () => Choose(tile));
            var box = tile.Plate.Rect;
            tile.Symbol = CasingKit.Picture(box, "Symbol", IconKit.Get(SymbolOf(tile.Index), CasingKit.Cream), 11, 10, 28, 28, Color.white);
            tile.Title = CasingKit.Text(box, "Titel", 48, 8, Column - 58, 22, 15, CasingKit.Cream, TextRole.Value, true);
            tile.Pips = CasingGauges.Pips(box, "Stufen", 48, 37, 84, 8, SkillCatalog.Nodes[tile.Index].MaxLevel);
            tile.Pips.Track = CasingKit.Track;
            tile.Pips.color = CasingKit.Primary;
            tile.Level = CasingKit.Text(box, "Stufe", 136, 31, Column - 146, 20, 13, CasingKit.Dim, TextRole.Caption, true, TextAlignmentOptions.MidlineRight);
            CasingKit.Hair(box, 10, 62, Column - 20, 1);
            tile.PriceSymbol = CasingKit.Picture(box, "Preissymbol", IconKit.Get(Icon.Credits), 13, 73, 20, 20, Color.white);
            tile.Price = CasingKit.Text(box, "Preis", 42, 70, Column - 54, 26, 18, CasingKit.Readout, TextRole.Value, true);
            tile.New = CasingReveal.Badge(box, "Neu", 5, 41);
        }

        /// <summary>
        /// Look of a tile: a cyan frame = chosen, a yellow one = the next level can be bought now; grey as long as nothing
        /// is owned and nothing can be bought.
        /// </summary>
        private void Paint(Tile tile, int level, bool maxed, bool buyable, bool waits)
        {
            bool lit = level > 0 || buyable, picked = chosen[tile.Tab] == tile;
            tile.Plate.Mark(picked || buyable, picked ? CasingKit.Readout : CasingKit.Primary);
            tile.Symbol.color = lit ? Color.white : new Color(1, 1, 1, .45f);
            tile.Title.color = lit ? CasingKit.Cream : CasingKit.Dim;
            tile.Level.color = level > 0 ? CasingKit.Cream : CasingKit.Dim;
            CasingGauges.SetPips(tile.Pips, level, SkillCatalog.Nodes[tile.Index].MaxLevel);
            tile.PriceSymbol.sprite = maxed ? IconKit.Get(Icon.StateTick, CasingKit.LampOk)
                : waits ? IconKit.Get(Icon.Lock, CasingKit.Dim) : IconKit.Get(Icon.Credits);
            tile.Price.color = PriceColour(maxed, buyable, waits);
        }

        private static Color32 PriceColour(bool maxed, bool buyable, bool waits) =>
            maxed ? CasingKit.LampOk : buyable ? CasingKit.Readout : waits ? CasingKit.Dim : CasingKit.LampFault;

        /// <summary>Shows a node beside the tree. With a gamepad the focus moves on to the key, so a second press buys.</summary>
        private void Choose(Tile tile)
        {
            chosen[tile.Tab] = tile;
            Refresh();
            var events = EventSystem.current;
            if (events && InputHints.Scheme == InputScheme.Gamepad && buy.Button.interactable) events.SetSelectedGameObject(buy.Object);
        }

        /// <summary>The yellow key: buys the next level of the chosen node.</summary>
        private void Buy()
        {
            var tile = chosen[tab];
            if (tile == null || Time.unscaledTime - tile.LastClick < DoubleClickSeconds) return;
            tile.LastClick = Time.unscaledTime;
            mining.ChooseSkill(tile.Index);
        }

        /// <summary>Shows one tab: only its tiles are active.</summary>
        public void ShowTab(int index)
        {
            index = Mathf.Clamp(index, 0, Tabs.Length - 1);
            if (index != tab) MarkSeen();
            tab = index;
            for (int t = 0; t < pages.Length; t++) pages[t].gameObject.SetActive(t == tab);
            tabSwitch.Set(tab);
            shownRevision = -1;
            if (open) Focus();
        }

        private void Focus()
        {
            var events = EventSystem.current;
            if (!events) return;
            events.SetSelectedGameObject(chosen[tab] != null ? chosen[tab].Plate.Button.gameObject : tabSwitch.Buttons[tab].gameObject);
        }

        private void Update()
        {
            if (!mining) return;
            bool wanted = mining.Menu == FieldMenu.Skills;
            if (wanted != open)
            {
                open = wanted;
                if (!open)
                {
                    window.Reset();
                    MarkSeen();
                }
                window.Root.gameObject.SetActive(open);
                shownRevision = -1;
                if (open)
                {
                    window.Root.SetAsLastSibling();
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
            if (freight.Credits == shownCredits && skills.Revision == shownRevision && freight.CompletedContracts == shownContracts &&
                language == Localization.Revision && shownHints == InputHints.Revision && shownNews == UnlockMemory.Revision) return;
            Refresh();
            var events = EventSystem.current;
            if (events && !events.currentSelectedGameObject) Focus();
        }

        private void Refresh()
        {
            var skills = mining.Equipment.Upgrades.Skills;
            var freight = mining.Elevator.Freight;
            long credits = freight.Credits;
            int completed = freight.CompletedContracts;
            shownCredits = credits;
            shownRevision = skills.Revision;
            shownContracts = completed;
            language = Localization.Revision;
            shownHints = InputHints.Revision;
            window.SetTitle(Localization.Text("skill.title"));
            wallet.Set(Localization.Number(credits));
            // The skill key closes the screen too, but only the keyboard has one.
            string back = MenuKeys.Of(GuideKey.Pause);
            if (InputHints.Raw(GuideKey.Skills) != InputHints.Unbound) back = MenuKeys.Of(GuideKey.Skills) + "/" + back;
            footer.text = UiText.Keys(Localization.Format("skill.keys", MenuKeys.Tabs, MenuKeys.Click, back));
            for (int t = 0; t < Tabs.Length; t++) tabSwitch.SetText(t, Localization.Text("skill.tab." + Tabs[t]));
            foreach (var tile in tiles)
            {
                if (tile == null) continue;
                int level = skills.Level(tile.Index);
                bool maxed = skills.IsMaxed(tile.Index), buyable = skills.CanBuy(tile.Index, credits, completed), waits = Waits(skills, tile.Index, completed);
                tile.Title.text = Localization.Text("skill." + SkillCatalog.Nodes[tile.Index].Id);
                tile.Level.text = Localization.Format("skill.level", level);
                tile.Price.text = maxed ? Localization.Text("skill.complete") : Localization.Number(skills.NextPrice(tile.Index));
                Paint(tile, level, maxed, buyable, waits);
                if (tile == chosen[tab]) ShowNode(tile, skills, credits, completed);
            }
            foreach (var link in links) link.Line.color = skills.Level(link.Parent) > 0 ? CasingKit.Readout : CasingKit.Track;
            ShowNews();
        }

        /// <summary>Marks the nodes with a level the last stages opened; those of the open tab light up once.</summary>
        private void ShowNews()
        {
            var memory = UnlockMemory.Current;
            shownNews = UnlockMemory.Revision;
            int played = 0;
            for (int t = 0; t < Tabs.Length; t++)
            {
                int count = 0;
                foreach (var tile in tiles)
                {
                    if (tile == null || tile.Tab != t) continue;
                    bool fresh = memory.HasNewStage(tile.News);
                    tile.New.Show(fresh);
                    if (!fresh) tile.Opened = false;
                    if (!fresh) continue;
                    count++;
                    if (!open || t != tab || tile.Opened) continue;
                    tile.Opened = true;
                    CasingReveal.Play(tile.Plate.Rect, tile.PriceSymbol, .15f + played * .12f, played == 0);
                    played++;
                }
                counters[t].Count(count);
            }
        }

        /// <summary>The tab or the screen is left: the nodes that lit up have been seen.</summary>
        private void MarkSeen()
        {
            looked.Clear();
            foreach (var tile in tiles)
            {
                if (tile == null || !tile.Opened) continue;
                tile.Opened = false;
                looked.Add(tile.News);
            }
            if (looked.Count > 0) UnlockMemory.Current.MarkStagesSeen(looked);
        }

        /// <summary>The next level waits for its predecessor or for a stage of the cannon.</summary>
        private static bool Waits(SkillSet skills, int index, int completed) =>
            !skills.IsMaxed(index) && !(skills.PrerequisiteMet(index) && skills.ContractsMet(index, completed));

        /// <summary>The chosen node: key figures, what the next level does, what it waits for, and the key.</summary>
        private void ShowNode(Tile tile, SkillSet skills, long credits, int completed)
        {
            var node = SkillCatalog.Nodes[tile.Index];
            int level = skills.Level(tile.Index), price = skills.NextPrice(tile.Index);
            bool maxed = skills.IsMaxed(tile.Index), buyable = skills.CanBuy(tile.Index, credits, completed), waits = Waits(skills, tile.Index, completed);
            symbol.sprite = IconKit.Get(SymbolOf(tile.Index), CasingKit.Cream);
            nodeName.text = Localization.Text("skill." + node.Id);
            tabName.text = Localization.Text("skill.tab." + Tabs[tile.Tab]);
            levelStat.SetCaption(Localization.Text("upgrade.level"));
            levelStat.Set($"{level} / {node.MaxLevel}", level / (float)node.MaxLevel);
            priceStat.SetCaption(Localization.Text("upgrade.price"));
            priceStat.Set(maxed ? Localization.Text("skill.complete") : Localization.Number(price));
            priceStat.Value.color = PriceColour(maxed, buyable, waits);
            effectCaption.text = Localization.Text(maxed ? "upgrade.effect" : "upgrade.next");
            effect.text = Effect(tile.Index, level);
            requirement.text = Requirement(skills, tile.Index, completed);
            CasingKit.SetLamp(lamp, waits ? CasingKit.LampWarn : CasingKit.LampOk, false);
            buy.Button.interactable = buyable;
            buy.SetText(maxed ? Localization.Text("skill.complete") : waits ? Localization.Text("bank.locked")
                : !buyable ? Localization.Format("bank.missing", Localization.Number(price - credits))
                : Localization.Text(level > 0 ? "head.upgrade" : "bank.buy"));
            pin.Bind(new StageUnlock(UnlockKind.Skill, tile.Index, level + 1, node.Id));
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
