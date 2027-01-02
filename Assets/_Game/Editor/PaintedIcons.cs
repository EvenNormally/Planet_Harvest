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

        [MenuItem("Planet Harvest/Icons/Gemalte Icons übernehmen")]
        public static void Import()
        {
            var artwork = new PaintedIcons();
            const int size = 256;
            foreach (var entry in artwork.sources)
            {
                string original = Originals + entry.Value + ".png";
                if (!File.Exists(original)) throw new FileNotFoundException(original);
            }
            foreach (var entry in artwork.sources)
            {
                string original = Originals + entry.Value + ".png";
                string output = "Assets/_Game/Art/Icons/" + entry.Key + ".png";
                var pixels = UiImageSource.Read(original, size, size, IconBaker.Fill);
                UiImageSource.Write(output, pixels, size, size);
                AssetDatabase.ImportAsset(output, ImportAssetOptions.ForceSynchronousImport);
            }
            IconKit.Clear();
            IconSheet.Write();
            Debug.Log($"GraphicsImport: {artwork.sources.Count} painted icons.");
        }
    }
}
