using System;
using System.Collections.Generic;
using System.IO;
using PlanetHarvest.UI;
using UnityEditor;
using UnityEngine;

namespace PlanetHarvest.Editor
{
    /// <summary>Each row names the destination and its original, both without the PNG extension.</summary>
    public sealed class PaintedIcons
    {
        private const string ListPath = UiImageSource.Root + "/Icons.tsv";
        private const string Originals = UiImageSource.Root + "/Icons/";
        private readonly Dictionary<string, string> sources = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public PaintedIcons()
        {
            // A missing or malformed list must stop a bake before it writes anything.
            foreach (string line in File.ReadAllLines(ListPath))
            {
                if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#", StringComparison.Ordinal)) continue;
                string[] pair = line.Split('\t');
                if (pair.Length != 2 || !Valid(pair[0]) || !Valid(pair[1])) throw new InvalidDataException(ListPath + ": " + line);
                sources.Add(pair[0], pair[1]);
            }
            if (sources.Count == 0) throw new InvalidDataException(ListPath);
        }

        private static bool Valid(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return false;
            foreach (char c in name)
                if (c != '_' && !char.IsLetterOrDigit(c)) return false;
            return true;
        }

        /// <summary>A model may still have one baked output and one hand-painted output.</summary>
        public (bool picture, bool glyph) BakeOutputs(string name, bool picture, Icon? glyph) =>
            (picture && !sources.ContainsKey(name), glyph.HasValue && !sources.ContainsKey(IconBaker.GlyphPrefix + glyph.Value));

        // Flat action and mouse symbols retain the exact requested tint. Their original supplies coverage only.
        private static Color32[] Mask(Icon icon, Color32[] pixels, bool emblem)
        {
            if (!IconKit.IsGlyph(icon)) return IconBaker.Silhouette(pixels, IconKit.Size, emblem);
            for (int i = 0; i < pixels.Length; i++)
            {
                byte coverage = pixels[i].a;
                pixels[i] = new Color32(128, coverage, 0, coverage);
            }
            return pixels;
        }

        [MenuItem("Planet Harvest/Icons/Gemalte Icons übernehmen")]
        public static void Import()
        {
            var artwork = new PaintedIcons();
            foreach (var entry in artwork.sources)
            {
                string original = Originals + entry.Value + ".png";
                if (!File.Exists(original)) throw new FileNotFoundException(original);
            }

            int glyphs = 0;
            foreach (var entry in artwork.sources)
            {
                string original = Originals + entry.Value + ".png";
                string output = "Assets/_Game/Art/Icons/" + entry.Key + ".png";
                bool glyph = entry.Key.StartsWith(IconBaker.GlyphPrefix, StringComparison.Ordinal);
                int size = glyph ? IconKit.Size : 256;
                var icon = glyph ? Enum.Parse<Icon>(entry.Key.Substring(IconBaker.GlyphPrefix.Length)) : default;
                var pixels = UiImageSource.Read(original, size, size, IconBaker.Fill, glyph && IconKit.IsGlyph(icon));
                if (glyph)
                {
                    pixels = Mask(icon, pixels, entry.Key == entry.Value && icon != Icon.Drone);
                    glyphs++;
                }
                bool needsSettings = !File.Exists(output + ".meta");
                UiImageSource.Write(output, pixels, size, size);
                AssetDatabase.ImportAsset(output, ImportAssetOptions.ForceSynchronousImport);
                if (needsSettings) IconBaker.Import(output);
            }
            if (glyphs > 0) IconBaker.RefreshGlyphs();
            IconKit.Clear();
            IconSheet.Write();
            Debug.Log($"GraphicsImport: {artwork.sources.Count - glyphs} painted icons and {glyphs} silhouettes.");
        }
    }
}
