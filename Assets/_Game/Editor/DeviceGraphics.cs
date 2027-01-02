using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using PlanetHarvest.UI;
using UnityEditor;
using UnityEngine;

namespace PlanetHarvest.Editor
{
    /// <summary>Writes individual layers at twice their layout size, then indexes the whole UI folder.</summary>
    public static class DeviceGraphics
    {
        public const string Folder = "Assets/_Game/Art/UI";
        public const string LibraryPath = "Assets/_Game/ScriptableObjects/DeviceArtLibrary.asset";
        public const string Manifest = UiImageSource.Root + "/Geraete.tsv";

        [MenuItem("Planet Harvest/UI/Grafiken übernehmen")]
        public static void Import()
        {
            var icons = AssetDatabase.LoadAssetAtPath<IconLibrary>(IconBaker.LibraryPath);
            if (!icons) throw new FileNotFoundException(IconBaker.LibraryPath);
            var formats = ReadFormats();
            EnsureFolder("Assets/_Game/Art", "UI");
            foreach (var format in formats)
            {
                string name = format.Key;
                EnsureFolder(Folder, name.Substring(0, name.IndexOf('/')));
                int width = Mathf.RoundToInt(format.Value.width * CasingArt.Scale);
                int height = Mathf.RoundToInt(format.Value.height * CasingArt.Scale);
                string source = UiImageSource.Root + "/" + name + ".png";
                var pixels = UiImageSource.Read(source, width, height, .99f, fitAxes: format.Value.axes);
                string path = Folder + "/" + name + ".png";
                UiImageSource.Write(path, pixels, width, height);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                Configure(path);
            }

            var entries = new List<DeviceArtLibrary.Part>();
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) continue;
                Configure(path);
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (!sprite) throw new InvalidDataException(path);
                string key = path.Substring(Folder.Length + 1, path.Length - Folder.Length - 5);
                entries.Add(new DeviceArtLibrary.Part { Path = key, Image = sprite });
            }
            entries.Sort((a, b) => string.CompareOrdinal(a.Path, b.Path));
            var library = AssetDatabase.LoadAssetAtPath<DeviceArtLibrary>(LibraryPath);
            if (!library)
            {
                library = ScriptableObject.CreateInstance<DeviceArtLibrary>();
                AssetDatabase.CreateAsset(library, LibraryPath);
            }
            library.Assign(entries.ToArray());
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssetIfDirty(library);
            if (icons.Devices != library)
            {
                icons.AssignDevices(library);
                EditorUtility.SetDirty(icons);
                AssetDatabase.SaveAssetIfDirty(icons);
            }
            Debug.Log($"GraphicsImport: {entries.Count} device layers in {LibraryPath}.");
        }

        // Validate every row and source before touching any existing sprite.
        private static Dictionary<string, (int width, int height, bool axes)> ReadFormats()
        {
            var result = new Dictionary<string, (int, int, bool)>(StringComparer.OrdinalIgnoreCase);
            foreach (string line in File.ReadAllLines(Manifest))
            {
                if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#", StringComparison.Ordinal)) continue;
                string[] cells = line.Split('\t');
                if (cells.Length != 4 || !Regex.IsMatch(cells[0], @"^[a-zA-Z0-9_]+/[a-zA-Z0-9_]+$") ||
                    !int.TryParse(cells[1], out int w) || w < 1 || w > 1024 ||
                    !int.TryParse(cells[2], out int h) || h < 1 || h > 1024 ||
                    (cells[3] != "fit" && cells[3] != "axes")) throw new InvalidDataException(Manifest + ": " + line);
                string source = UiImageSource.Root + "/" + cells[0] + ".png";
                if (!File.Exists(source)) throw new FileNotFoundException(source);
                result.Add(cells[0], (w, h, cells[3] == "axes"));
            }
            if (result.Count == 0) throw new InvalidDataException(Manifest);
            return result;
        }

        private static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + name)) AssetDatabase.CreateFolder(parent, name);
        }

        private static void Configure(string path)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (!importer) throw new InvalidDataException(path);
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            if (importer.textureType == TextureImporterType.Sprite && importer.spriteImportMode == SpriteImportMode.Single &&
                importer.alphaIsTransparency && importer.sRGBTexture && !importer.mipmapEnabled && !importer.isReadable &&
                importer.textureCompression == TextureImporterCompression.Uncompressed && settings.spriteMeshType == SpriteMeshType.FullRect &&
                importer.npotScale == TextureImporterNPOTScale.None && importer.maxTextureSize >= 2048) return;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.sRGBTexture = true;
            importer.mipmapEnabled = false;
            importer.isReadable = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 2048;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
        }
    }
}
