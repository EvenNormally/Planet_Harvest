using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using PlanetHarvest.Buildings;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using PlanetHarvest.UI;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PlanetHarvest.Editor
{
    /// <summary>
    /// Control sheet of every icon of the game (#486): each one at 256 px, at 64 px, at the 38 px of the hotbar and that
    /// 38 px picture doubled, on the tile colour of the interface, scaled the way the interface scales them. Written as
    /// pages to Logs/icon-sheet-N.png with Logs/icon-sheet.txt naming each cell. For looking through after a bake: an
    /// icon is good when the 38 px picture still says what it is. Menu: Planet Harvest/Icons/Kontrollblatt schreiben.
    /// </summary>
    public static class IconSheet
    {
        private const string LibraryPath = "Assets/_Game/ScriptableObjects/IconLibrary.asset";
        private const string Folder = "Logs";
        private const int Big = 256, Mid = 64, Small = 38, Pad = 6, CellWidth = Big + Small * 2 + Pad * 3, CellHeight = Big + Pad * 2;
        private const int Columns = 5, Rows = 4;

        [MenuItem("Planet Harvest/Icons/Kontrollblatt schreiben")]
        public static void Write()
        {
            var library = AssetDatabase.LoadAssetAtPath<IconLibrary>(LibraryPath);
            var before = GameIcons.Library;
            GameIcons.Library = library;
            IconKit.Clear();
            try
            {
                var cells = Cells();
                Directory.CreateDirectory(Folder);
                var index = new StringBuilder();
                int perPage = Columns * Rows, pages = (cells.Count + perPage - 1) / perPage;
                for (int page = 0; page < pages; page++)
                {
                    var sheet = new Color32[Columns * CellWidth * Rows * CellHeight];
                    Color32 gap = UiKit.Deep;
                    for (int i = 0; i < sheet.Length; i++) sheet[i] = gap;
                    for (int slot = 0; slot < perPage && page * perPage + slot < cells.Count; slot++)
                    {
                        var (name, sprite) = cells[page * perPage + slot];
                        int column = slot % Columns, row = slot / Columns;
                        index.AppendLine($"{page + 1}\t{row + 1}\t{column + 1}\t{name}{(sprite ? string.Empty : "\t(fehlt)")}");
                        Cell(sheet, Columns * CellWidth, Rows * CellHeight, column * CellWidth, row * CellHeight, sprite);
                    }
                    var texture = new Texture2D(Columns * CellWidth, Rows * CellHeight, TextureFormat.RGBA32, false);
                    texture.SetPixels32(sheet);
                    texture.Apply();
                    File.WriteAllBytes($"{Folder}/icon-sheet-{page + 1}.png", texture.EncodeToPNG());
                    Object.DestroyImmediate(texture);
                }
                File.WriteAllText($"{Folder}/icon-sheet.txt", "Seite\tZeile\tSpalte\tIcon\n" + index);
                Debug.Log($"IconSheet: {cells.Count} Icons auf {pages} Seiten nach {Folder}/icon-sheet-N.png.");
            }
            finally
            {
                GameIcons.Library = before;
                IconKit.Clear();
            }
        }

        /// <summary>Every icon the game can show: the pictures of the library first, then every symbol of the kit.</summary>
        public static List<(string name, Sprite sprite)> Cells()
        {
            var cells = new List<(string, Sprite)>();
            for (int i = 0; i < MiningTools.Count; i++) cells.Add(("Werkzeug " + (MiningTool)i, GameIcons.Tool((MiningTool)i)));
            cells.Add(("Scanner", GameIcons.Scanner));
            cells.Add(("Bauplan", GameIcons.Blueprint));
            cells.Add(("Dynamit", GameIcons.Dynamite));
            for (int i = 0; i < Vehicles.VehicleBay.Count; i++) cells.Add(("Fahrzeug " + (Vehicles.VehicleKind)i, GameIcons.VehiclePicture((Vehicles.VehicleKind)i)));
            for (int i = 1; i < HarvestInventory.MaterialSlots; i++) cells.Add(("Material " + (MaterialId)i, GameIcons.Material((MaterialId)i)));
            foreach (var id in IconBaker.BuildIds()) cells.Add(("Bauplan-Eintrag " + id, GameIcons.Build(id)));
            foreach (Icon icon in Enum.GetValues(typeof(Icon))) cells.Add(("Symbol " + icon, IconKit.Get(icon)));
            return cells;
        }

        private static void Cell(Color32[] sheet, int width, int height, int left, int top, Sprite sprite)
        {
            Color32 tile = UiKit.DeepTile;
            for (int y = Pad / 2; y < CellHeight - Pad / 2; y++)
            for (int x = Pad / 2; x < CellWidth - Pad / 2; x++)
                sheet[(height - 1 - (top + y)) * width + left + x] = tile;
            if (!sprite) return;
            Paste(sheet, width, height, left + Pad, top + Pad, Scaled(sprite, Big), Big, 1);
            int side = left + Big + Pad * 2;
            Paste(sheet, width, height, side, top + Pad, Scaled(sprite, Mid), Mid, 1);
            var small = Scaled(sprite, Small);
            Paste(sheet, width, height, side, top + Pad * 2 + Mid, small, Small, 1);
            Paste(sheet, width, height, side, top + Pad * 3 + Mid + Small, small, Small, 2);
        }

        /// <summary>The sprite at <paramref name="size"/> pixels, filtered as the interface does (bilinear, no mip levels).</summary>
        private static Color32[] Scaled(Sprite sprite, int size)
        {
            var target = RenderTexture.GetTemporary(size, size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var previous = RenderTexture.active;
            Graphics.Blit(sprite.texture, target);
            RenderTexture.active = target;
            var read = new Texture2D(size, size, TextureFormat.RGBA32, false);
            read.ReadPixels(new Rect(0, 0, size, size), 0, 0);
            read.Apply();
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            var pixels = read.GetPixels32();
            Object.DestroyImmediate(read);
            return pixels;
        }

        /// <summary>Lays a picture (rows from the bottom) over the sheet at its top-left corner, each pixel <paramref name="zoom"/> wide.</summary>
        private static void Paste(Color32[] sheet, int width, int height, int left, int top, Color32[] picture, int size, int zoom)
        {
            for (int y = 0; y < size * zoom; y++)
            for (int x = 0; x < size * zoom; x++)
            {
                Color32 over = picture[(size - 1 - y / zoom) * size + x / zoom];
                int at = (height - 1 - (top + y)) * width + left + x;
                if (at < 0 || at >= sheet.Length) continue;
                sheet[at] = Color32.Lerp(sheet[at], new Color32(over.r, over.g, over.b, 255), over.a / 255f);
            }
        }
    }
}
