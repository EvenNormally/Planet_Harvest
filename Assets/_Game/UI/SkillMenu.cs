using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Skill tree screen (FieldMenu.Skills, key K): three branches, one tile per node with price, effect, predecessor
    /// and level. A click buys the next level with the shared credits (a guest asks the host).
    /// Names follow Docs/QA/Testvertrag.md.
    /// </summary>
    public sealed class SkillMenu : MonoBehaviour
    {
        private const float Width = 1180, Height = 660, Column = 376, TileHeight = 104;
        /// <summary>A second click on the same node within this time is a double click and is ignored.</summary>
        public const float DoubleClickSeconds = .3f;

        private sealed class Tile
        {
            public int Index;
            public Button Button;
            public TextMeshProUGUI Title, Effect, Requirement, Level, Price;
            public float LastClick = -10;
        }

        private static readonly string[] Branches = { "move", "swim", "tool" };
        private EarthMining mining;
        private RectTransform veil, card;
        private readonly Tile[] tiles = new Tile[SkillCatalog.Count];
        private TextMeshProUGUI title, wallet, footer;
        private readonly TextMeshProUGUI[] headings = new TextMeshProUGUI[3];
        private long shownCredits = -1;
        private int shownRevision = -1, language = -1;
        private bool open;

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
            var rows = new int[Branches.Length];
            for (int b = 0; b < Branches.Length; b++)
                headings[b] = ScreenKit.Heading(card, null, 24 + b * (Column + 8), 62, Column);
            for (int i = 0; i < SkillCatalog.Count; i++)
            {
                var node = SkillCatalog.Nodes[i];
                // "carry" shares the middle column with swimming.
                int branch = node.Id.StartsWith("move") ? 0 : node.Id.StartsWith("tool") ? 2 : 1;
                tiles[i] = MakeTile(i, 20 + branch * (Column + 8), 98 + rows[branch]++ * (TileHeight + 6));
            }
            footer = ScreenKit.KeyHint(card, 28, Height - 34, Width - 56, TextAlignmentOptions.Midline);
        }

        private Tile MakeTile(int index, float x, float y)
        {
            var tile = new Tile { Index = index };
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

        private void Update()
        {
            if (!mining) return;
            bool wanted = mining.Menu == FieldMenu.Skills;
            if (wanted != open)
            {
                open = wanted;
                veil.gameObject.SetActive(open);
                shownRevision = -1;
                if (open) veil.SetAsLastSibling();
            }
            if (!open) return;
            var skills = mining.Equipment.Upgrades.Skills;
            long credits = mining.Elevator.Freight.Credits;
            if (credits == shownCredits && skills.Revision == shownRevision && language == Localization.Revision) return;
            shownCredits = credits;
            shownRevision = skills.Revision;
            language = Localization.Revision;
            title.text = Localization.Text("skill.title");
            wallet.text = Localization.Format("skill.wallet", credits);
            footer.text = Localization.Text("skill.footer");
            for (int b = 0; b < Branches.Length; b++) headings[b].text = Localization.Text("skill.branch." + Branches[b]);
            foreach (var tile in tiles)
            {
                var node = SkillCatalog.Nodes[tile.Index];
                int level = skills.Level(tile.Index);
                bool maxed = skills.IsMaxed(tile.Index);
                tile.Title.text = Localization.Text("skill." + node.Id);
                tile.Effect.text = Localization.Text("skill.effect." + node.Id);
                tile.Level.text = Localization.Format("skill.level", level);
                tile.Requirement.text = node.Requires < 0 ? Localization.Text("skill.noRequirement")
                    : Localization.Format("skill.requires", Localization.Text("skill." + SkillCatalog.Nodes[node.Requires].Id));
                tile.Price.text = maxed ? Localization.Text("skill.complete") : Localization.Format("skill.price", skills.NextPrice(tile.Index));
                tile.Button.interactable = skills.CanBuy(tile.Index, credits);
            }
            var events = EventSystem.current;
            if (events && !events.currentSelectedGameObject) events.SetSelectedGameObject(tiles[0].Button.gameObject);
        }
    }
}
