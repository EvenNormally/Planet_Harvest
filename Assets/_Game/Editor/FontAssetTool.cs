using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace PlanetHarvest.Editor
{
    /// <summary>
    /// Builds the static TMP font asset of the cartoon UI from Fredoka (SIL OFL 1.1, Art/Fonts/Fredoka_OFL.txt).
    /// Static atlas with Latin-1 and the symbols the HUD uses, so play mode never rewrites the asset; anything
    /// else falls back to LiberationSans.
    /// </summary>
    public static class FontAssetTool
    {
        public const string SourcePath = "Assets/_Game/Art/Fonts/Fredoka.ttf";
        public const string AssetPath = "Assets/_Game/Resources/Fonts/Fredoka SDF.asset";

        [MenuItem("Planet Harvest/UI/Fredoka-Schrift erzeugen")]
        public static void Build()
        {
            var font = AssetDatabase.LoadAssetAtPath<Font>(SourcePath);
            if (!font) throw new System.IO.FileNotFoundException(SourcePath);
            if (AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetPath)) AssetDatabase.DeleteAsset(AssetPath);
            if (!AssetDatabase.IsValidFolder("Assets/_Game/Resources/Fonts")) AssetDatabase.CreateFolder("Assets/_Game/Resources", "Fonts");
            var asset = TMP_FontAsset.CreateFontAsset(font, 72, 8, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
            asset.name = "Fredoka SDF";
            var characters = new System.Text.StringBuilder();
            for (char c = (char)32; c < 127; c++) characters.Append(c);
            for (char c = (char)160; c < 256; c++) characters.Append(c);
            characters.Append("–—·…→←↑↓×✓€’“”„");
            asset.TryAddCharacters(characters.ToString(), out _);
            AssetDatabase.CreateAsset(asset, AssetPath);
            foreach (var texture in asset.atlasTextures)
            {
                texture.name = "Fredoka SDF Atlas";
                AssetDatabase.AddObjectToAsset(texture, asset);
            }
            asset.material.name = "Fredoka SDF Material";
            AssetDatabase.AddObjectToAsset(asset.material, asset);
            asset.atlasPopulationMode = AtlasPopulationMode.Static;
            var fallback = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
            if (fallback) asset.fallbackFontAssetTable = new System.Collections.Generic.List<TMP_FontAsset> { fallback };
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
        }
    }
}
