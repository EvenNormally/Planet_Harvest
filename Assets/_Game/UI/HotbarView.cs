using System.Collections.Generic;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Hotbar after the inventory reference: one tile per <see cref="HotbarEntry"/> (tools, scanner, buildings, never
    /// materials) with a big model icon, the key number top left, the name below and the price for buildings; the
    /// active tile has an orange frame and sits a little higher. Shared by the HUD and the inventory screen.
    /// </summary>
    public sealed class HotbarView : MonoBehaviour
    {
        public const float Tile = 94, Step = 102;

        private sealed class TileView
        {
            public RectTransform Rect;
            public Image Frame, Icon;
            public TextMeshProUGUI Number, Caption, Price;
        }

        private readonly List<TileView> tiles = new List<TileView>();
        private TMP_FontAsset font;
        private int shownRevision = -1, shownSlot = -1, language = -1, shownMasts = -1;

        public static HotbarView Create(RectTransform parent, TMP_FontAsset font, string name, Vector2 offset)
        {
            var view = new GameObject(name, typeof(RectTransform)).AddComponent<HotbarView>();
            var rect = (RectTransform)view.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, 0);
            rect.anchoredPosition = offset;
            rect.sizeDelta = new Vector2(Tile, Tile);
            view.font = font;
            return view;
        }

        private TileView Make(int index)
        {
            var tile = new TileView();
            tile.Frame = UiKit.Box((RectTransform)transform, index * Step, 0, Tile, Tile, UiKit.NavyLight);
            tile.Frame.name = "Hotbar-Kachel";
            UiKit.Round(tile.Frame, 14);
            tile.Rect = tile.Frame.rectTransform;
            var inner = UiKit.Box(tile.Rect, 3, 3, Tile - 6, Tile - 6, UiKit.Ink);
            inner.name = "Kachelgrund";
            UiKit.Round(inner, 12);
            tile.Icon = UiKit.Box(inner.rectTransform, 12, 2, Tile - 30, Tile - 30, Color.white);
            tile.Icon.name = "Symbol";
            tile.Icon.preserveAspect = true;
            tile.Number = UiKit.Label(inner.rectTransform, font, 5, 2, 18, 18, 13, UiKit.Paper, TextRole.Value, true);
            tile.Caption = UiKit.Label(inner.rectTransform, font, 2, Tile - 26, Tile - 10, 18, 12, UiKit.Muted, TextRole.Caption, true,
                TextAlignmentOptions.Center);
            tile.Price = UiKit.Label(inner.rectTransform, font, Tile - 44, 2, 38, 16, 11, UiKit.Selection, TextRole.Caption, true,
                TextAlignmentOptions.MidlineRight);
            tiles.Add(tile);
            return tile;
        }

        /// <summary>Rebuilds tiles when the entries change; marks the active one.</summary>
        public void Refresh(EarthMining mining)
        {
            var equipment = mining.Equipment;
            var entries = equipment.Entries;
            // Beam tiles follow the next part, its build tier and the licence (name, price).
            int masts = mining.Beams ? mining.Beams.MastCount + (mining.Beams.HasHopper ? 100 : 0) + mining.Beams.BuildTier * 1000 +
                mining.Beams.License * 10000 : 0;
            if (shownRevision != equipment.EntriesRevision || language != Localization.Revision || tiles.Count != entries.Count ||
                shownMasts != masts || NeedsTool(mining))
            {
                shownRevision = equipment.EntriesRevision;
                language = Localization.Revision;
                shownMasts = masts;
                while (tiles.Count < entries.Count) Make(tiles.Count);
                for (int i = 0; i < tiles.Count; i++)
                {
                    bool used = i < entries.Count;
                    tiles[i].Rect.gameObject.SetActive(used);
                    if (!used) continue;
                    var entry = entries[i];
                    bool hopper = mining.Beams && mining.Beams.HasHopper;
                    tiles[i].Icon.sprite = GameIcons.Entry(entry, hopper);
                    tiles[i].Number.text = ((i + 1) % 10).ToString();
                    tiles[i].Caption.text = Caption(mining, entry);
                    tiles[i].Price.text = Price(mining, entry);
                    tiles[i].Rect.anchoredPosition = new Vector2(i * Step, 0);
                }
                ((RectTransform)transform).sizeDelta = new Vector2(Mathf.Max(Tile, entries.Count * Step - (Step - Tile)), Tile);
                shownSlot = -1;
            }
            int slot = equipment.Slot;
            if (slot == shownSlot) return;
            shownSlot = slot;
            for (int i = 0; i < tiles.Count; i++)
            {
                bool active = i == slot;
                tiles[i].Frame.color = active ? UiKit.Orange : UiKit.NavyLight;
                tiles[i].Rect.anchoredPosition = new Vector2(i * Step, active ? 6 : 0);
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

        private static string Caption(EarthMining mining, HotbarEntry entry) => entry.Kind switch
        {
            HotbarKind.Tool => Localization.Text("hotbar.tool" + (int)entry.Tool),
            HotbarKind.Scanner => Localization.Text("hotbar.scanner"),
            HotbarKind.BuildTool => Localization.Text("hotbar.buildTool"),
            HotbarKind.Consumable => Localization.Text("hotbar.consumable" + (int)entry.Consumable),
            _ => entry.Building == BuildChoice.Robot ? Localization.Text("hotbar.robot") : BeamCaption(mining)
        };

        /// <summary>
        /// Hopper or mast; with a licence beyond Mk I the short name with the selected build tier ("Mast Mk II",
        /// "Trichter II"), short enough for the tile caption.
        /// </summary>
        private static string BeamCaption(EarthMining mining)
        {
            var beams = mining.Beams;
            bool mast = beams && beams.HasHopper;
            if (!beams || beams.License <= 0) return Localization.Text(mast ? "hotbar.mast" : "hotbar.hopper");
            return Localization.Format(mast ? "hotbar.mastTier" : "hotbar.hopperTier", Logistics.BeamTiers.Numeral(beams.BuildTier));
        }

        /// <summary>Price of the next part at the selected build tier (beam), or of the robot.</summary>
        private static string Price(EarthMining mining, HotbarEntry entry)
        {
            if (entry.Kind == HotbarKind.Consumable) return Localization.Format("hotbar.count", entry.Count);
            if (entry.Kind != HotbarKind.Building || !mining.Beams) return string.Empty;
            int price = entry.Building == BuildChoice.Robot ? mining.Robot.Settings.Price : mining.Beams.NextPrice;
            return Localization.Format("hotbar.price", price);
        }
    }
}
