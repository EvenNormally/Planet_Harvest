using System;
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
    /// node with price, effect, requirement and level. Retired nodes get no tile. A level that waits for contracts shows
    /// "from contract N". A click buys the next level with the shared credits (a guest asks the host).
    /// Names follow Docs/QA/Testvertrag.md: tiles "SkillNode:&lt;id&gt;", tabs "SkillTab:&lt;tab&gt;".
    /// </summary>
    public sealed class SkillMenu : MonoBehaviour
    {
        private const float Width = 1180, Height = 660, Column = 376, TileHeight = 104, TabY = 62, TabHeight = 44, GridY = 122;
        /// <summary>A second click on the same node within this time is a double click and is ignored.</summary>
        public const float DoubleClickSeconds = .3f;

        private sealed class Tile
        {
            public int Index, Tab;
            public Button Button;
            public TextMeshProUGUI Title, Effect, Requirement, Level, Price;
            public float LastClick = -10;
        }

        /// <summary>Tab keys: skill.tab.&lt;key&gt; and the object name SkillTab:&lt;key&gt;.</summary>
        public static readonly string[] Tabs = { "move", "carry", "sense" };
        private EarthMining mining;
        private RectTransform veil, card;
        private readonly Tile[] tiles = new Tile[SkillCatalog.Count];
        private readonly Button[] tabButtons = new Button[3];
        private readonly TextMeshProUGUI[] tabLabels = new TextMeshProUGUI[3];
        private TextMeshProUGUI title, wallet, footer;
        private long shownCredits = -1;
        private int shownRevision = -1, shownContracts = -1, language = -1, tab;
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
            ScreenKit.Rim(background, new Color32(58, 224, 255, 110), 3);
            title = UiKit.Label(card, UiKit.Font, 28, 14, 460, 36, 30, UiKit.Paper, TextRole.Title, true);
            wallet = UiKit.Label(card, UiKit.Font, Width - 330, 16, 300, 36, 22, UiKit.Selection, TextRole.Value, true,
                TextAlignmentOptions.MidlineRight);
            wallet.name = "Guthaben";
            for (int t = 0; t < Tabs.Length; t++)
            {
                int index = t;
                (tabButtons[t], tabLabels[t]) = ScreenKit.Pill(card, 20 + t * (Column + 8), TabY, Column, TabHeight, 18, () => ShowTab(index));
                tabButtons[t].name = "SkillTab:" + Tabs[t];
            }
            var slots = new int[Tabs.Length];
            for (int i = 0; i < SkillCatalog.Count; i++)
            {
                int t = TabOf(i);
                if (t < 0) continue;
                int slot = slots[t]++;
                tiles[i] = MakeTile(i, t, 20 + slot % 3 * (Column + 8), GridY + slot / 3 * (TileHeight + 6));
            }
            footer = ScreenKit.KeyHint(card, 28, Height - 34, Width - 56, TextAlignmentOptions.Midline);
            ShowTab(0);
        }

        private Tile MakeTile(int index, int tabIndex, float x, float y)
        {
            var tile = new Tile { Index = index, Tab = tabIndex };
            var (button, label) = ScreenKit.Pill(card, x, y, Column, TileHeight, 14, () => Buy(tile));
            label.gameObject.SetActive(false);
            button.name = "SkillNode:" + SkillCatalog.Nodes[index].Id;
            var box = (RectTransform)button.transform;
            var image = button.GetComponent<Image>();
            UiKit.Round(image, 14);
            tile.Button = button;
            tile.Title = Text(box, "Titel", 14, 6, Column - 110, 22, 17, UiKit.Paper, true);
            tile.Level = Text(box, "Stufe", Column - 92, 6, 78, 22, 15, UiKit.Mint, true);
            tile.Level.alignment = TextAlignmentOptions.MidlineRight;
            tile.Effect = Text(box, "Wirkung", 14, 30, Column - 28, 34, 13, UiKit.Paper, false);
            tile.Requirement = Text(box, "Voraussetzung", 14, 66, Column - 150, 32, 12, UiKit.Muted, false);
            tile.Price = Text(box, "Preis", Column - 134, 70, 120, 24, 16, UiKit.Selection, true);
            tile.Price.alignment = TextAlignmentOptions.MidlineRight;
            return tile;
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
            if (step != 0) ShowTab((tab + step + Tabs.Length) % Tabs.Length);
            var skills = mining.Equipment.Upgrades.Skills;
            var freight = mining.Elevator.Freight;
            long credits = freight.Credits;
            int completed = freight.CompletedContracts;
            if (credits == shownCredits && skills.Revision == shownRevision && completed == shownContracts &&
                language == Localization.Revision) return;
            shownCredits = credits;
            shownRevision = skills.Revision;
            shownContracts = completed;
            language = Localization.Revision;
            title.text = Localization.Text("skill.screenTitle");
            wallet.text = Localization.Format("skill.wallet", credits);
            footer.text = UiText.Keys(Localization.Text("skill.footerTabs"));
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
                tile.Price.text = maxed ? Localization.Text("skill.complete") : Localization.Format("skill.price", skills.NextPrice(tile.Index));
                tile.Button.interactable = skills.CanBuy(tile.Index, credits, completed);
            }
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
