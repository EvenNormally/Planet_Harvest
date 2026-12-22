using System.Collections.Generic;
using PlanetHarvest.Buildings;
using PlanetHarvest.Construction;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Hotbar: ten fixed tiles (<see cref="Hotbar.ComposeFixed"/>, keys 1–9 and 0) with the model icon and the key
    /// number; consumables show their count. Key 7 is the build plan, pins show their build entry, empty slots only a
    /// faint tile with the number; never materials. The active tile carries the light strip. The HUD uses small tiles
    /// (the name of the active one stands in the backpack bar above), the inventory screen big ones with captions.
    /// </summary>
    public sealed class HotbarView : MonoBehaviour
    {
        /// <summary>Tile of the inventory screen (with caption) and of the HUD (icon and number only).</summary>
        public const float Tile = 94, Step = 102, SmallTile = 52, SmallStep = 57;
        private static readonly Color32 EmptyFrame = new Color32(58, 66, 86, 70);
        private static readonly Color32 EmptyInner = new Color32(20, 22, 32, 90);

        private sealed class TileView
        {
            public RectTransform Rect;
            public Image Frame, Inner, Icon, Light;
            public TextMeshProUGUI Number, Caption, Price;
            public bool Empty;
        }

        private readonly List<TileView> tiles = new List<TileView>();
        private TMP_FontAsset font;
        private float size = Tile, step = Step;
        private int shownRevision = -1, shownSlot = -1, language = -1;

        private bool Small => size < 80;

        /// <summary>Width of a bar of <paramref name="count"/> tiles.</summary>
        public static float WidthOf(int count, float tile, float step) => Mathf.Max(tile, count * step - (step - tile));

        public static HotbarView Create(RectTransform parent, TMP_FontAsset font, string name, Vector2 offset, float tile = Tile, float step = Step)
        {
            var view = new GameObject(name, typeof(RectTransform)).AddComponent<HotbarView>();
            var rect = (RectTransform)view.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, 0);
            rect.anchoredPosition = offset;
            rect.sizeDelta = new Vector2(tile, tile);
            view.font = font;
            view.size = tile;
            view.step = step;
            return view;
        }

        private TileView Make(int index)
        {
            var tile = new TileView();
            bool small = Small;
            float edge = small ? 2 : 3;
            tile.Frame = UiKit.Box((RectTransform)transform, index * step, 0, size, size, UiKit.NavyLight);
            tile.Frame.name = "Hotbar-Kachel";
            UiKit.Round(tile.Frame, small ? 9 : 14);
            tile.Rect = tile.Frame.rectTransform;
            tile.Inner = UiKit.Box(tile.Rect, edge, edge, size - edge * 2, size - edge * 2, UiKit.Ink);
            tile.Inner.name = "Kachelgrund";
            UiKit.Round(tile.Inner, small ? 8 : 12);
            float icon = small ? size - 14 : size - 30;
            tile.Icon = UiKit.Box(tile.Inner.rectTransform, (size - edge * 2 - icon) * .5f, small ? 6 : 2, icon, icon, Color.white);
            tile.Icon.name = "Symbol";
            tile.Icon.preserveAspect = true;
            tile.Number = UiKit.Label(tile.Inner.rectTransform, font, small ? 4 : 5, small ? 0 : 2, 18, small ? 14 : 18, small ? 11 : 13, UiKit.Paper,
                TextRole.Caption, true);
            tile.Caption = UiKit.Label(tile.Inner.rectTransform, font, 2, size - 26, size - 10, 18, 12, UiKit.Muted, TextRole.Caption, true,
                TextAlignmentOptions.Center);
            tile.Caption.gameObject.SetActive(!small);
            tile.Price = UiKit.Label(tile.Inner.rectTransform, font, size - (small ? 34 : 44), small ? 0 : 2, small ? 28 : 38, small ? 14 : 16, 11,
                UiKit.Selection, TextRole.Caption, true, TextAlignmentOptions.MidlineRight);
            // Light strip of the active tile (the machines' light bars: cyan means "this one").
            tile.Light = UiKit.Box(tile.Rect, small ? 8 : 12, size - 4, size - (small ? 16 : 24), 2, UiKit.Cyan);
            tile.Light.name = "Leuchte";
            tile.Light.enabled = false;
            tiles.Add(tile);
            return tile;
        }

        /// <summary>Rebuilds tiles when the entries or the language change; marks the active one.</summary>
        public void Refresh(EarthMining mining)
        {
            var equipment = mining.Equipment;
            var entries = equipment.Entries;
            if (shownRevision != equipment.EntriesRevision || language != Localization.Revision || tiles.Count != entries.Count ||
                NeedsTool(mining))
            {
                shownRevision = equipment.EntriesRevision;
                language = Localization.Revision;
                while (tiles.Count < entries.Count) Make(tiles.Count);
                for (int i = 0; i < tiles.Count; i++)
                {
                    bool used = i < entries.Count;
                    tiles[i].Rect.gameObject.SetActive(used);
                    if (!used) continue;
                    var entry = entries[i];
                    var tile = tiles[i];
                    tile.Empty = entry.Kind == HotbarKind.Empty;
                    tile.Inner.color = tile.Empty ? EmptyInner : UiKit.Ink;
                    tile.Icon.enabled = !tile.Empty;
                    if (!tile.Empty) tile.Icon.sprite = TileIcon(mining, entry);
                    tile.Number.text = ((i + 1) % 10).ToString();
                    tile.Number.color = tile.Empty ? UiKit.Muted : UiKit.Paper;
                    if (!Small) tile.Caption.text = Caption(entry);
                    tile.Price.text = entry.Kind == HotbarKind.Consumable ? Localization.Format("hotbar.count", entry.Count) : string.Empty;
                    tile.Rect.anchoredPosition = new Vector2(i * step, 0);
                }
                ((RectTransform)transform).sizeDelta = new Vector2(WidthOf(entries.Count, size, step), size);
                shownSlot = -1;
            }
            int slot = equipment.Slot;
            if (slot == shownSlot) return;
            shownSlot = slot;
            for (int i = 0; i < tiles.Count; i++)
            {
                bool active = i == slot;
                tiles[i].Frame.color = active ? UiKit.Cyan : tiles[i].Empty ? EmptyFrame : UiKit.NavyLight;
                tiles[i].Light.enabled = active;
                tiles[i].Rect.anchoredPosition = new Vector2(i * step, active ? (Small ? 3 : 6) : 0);
            }
        }

        private string toolShown;

        /// <summary>The tool tiles show the tool names; a swapped active tool only changes the frame, not the tiles.</summary>
        private bool NeedsTool(EarthMining mining)
        {
            string current = mining.Equipment.Tools.Active.ToString();
            if (current == toolShown) return false;
            toolShown = current;
            return true;
        }

        private static Sprite TileIcon(EarthMining mining, HotbarEntry entry) =>
            entry.Kind == HotbarKind.Pin ? PinIcon(entry.Pin) : GameIcons.Entry(entry, mining.Beams && mining.Beams.HasHopper);

        private static string Caption(HotbarEntry entry) => entry.Kind switch
        {
            HotbarKind.Tool => Localization.Text("hotbar.tool" + (int)entry.Tool),
            HotbarKind.Scanner => Localization.Text("hotbar.scanner"),
            HotbarKind.BuildTool => Localization.Text("hotbar.buildPlan"),
            HotbarKind.Consumable => Localization.Text("hotbar.consumable" + (int)entry.Consumable),
            HotbarKind.Pin => PinCaption(entry.Pin),
            _ => string.Empty
        };

        /// <summary>Caption of a hotbar tile as the bar shows it (build panel hotbar overlay); empty for empty slots.</summary>
        public static string CaptionOf(HotbarEntry entry) => Caption(entry);

        /// <summary>
        /// Icon of a pinned build entry: the same baked three-quarter view as its build panel card
        /// (<see cref="GameIcons.Build"/>; older device icons or a flat symbol without one).
        /// </summary>
        public static Sprite PinIcon(string id) => GameIcons.Build(id);

        /// <summary>Name of a pinned build entry (<c>building.&lt;id&gt;</c>, construction kit names); unknown ids show the id.</summary>
        public static string PinCaption(string id)
        {
            if (string.IsNullOrEmpty(id)) return string.Empty;
            string key = BuildingCatalog.TryGet(id, out var entry) ? entry.NameKey
                : ConstructionCatalog.TryGet(id, out var module) ? module.NameKey : null;
            if (key == null) return id;
            string text = Localization.Text(key);
            return text == key ? id : text;
        }
    }
}
