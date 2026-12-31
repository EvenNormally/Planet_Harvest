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

        /// <summary>The two cuts of the windows and menus (ENTSCHEIDUNGEN.md #601): body text and everything that carries weight.</summary>
        public const string MediumPath = "Assets/_Game/Resources/Fonts/Fredoka Medium SDF.asset",
            SemiBoldPath = "Assets/_Game/Resources/Fonts/Fredoka SemiBold SDF.asset";

        /// <summary>
        /// Builds the cuts "Medium" and "SemiBold" from the same Fredoka file: it is a variable font, and the asset of the
        /// HUD holds its lightest cut, which the HUD thickens artificially. The windows of the "Gehäuse" look use real
        /// cuts instead. The asset of the HUD is not touched.
        /// </summary>
        [MenuItem("Planet Harvest/UI/Fredoka-Schnitte für Fenster erzeugen")]
        public static void BuildCuts()
        {
            BuildCut("Medium", MediumPath);
            BuildCut("SemiBold", SemiBoldPath);
            AssetDatabase.SaveAssets();
        }

        private static void BuildCut(string style, string assetPath)
        {
            string file = System.IO.Path.GetFullPath(SourcePath);
            // Named cuts of a variable font are faces above the 16th bit.
            int face = -1;
            for (int i = 0; i < 16 && face < 0; i++)
                if (FontEngine.LoadFontFace(file, 72, i << 16) == FontEngineError.Success && FontEngine.GetFaceInfo().styleName == style) face = i << 16;
            if (face < 0) throw new System.InvalidOperationException($"Fredoka has no cut \"{style}\".");
            if (AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath)) AssetDatabase.DeleteAsset(assetPath);
            var asset = TMP_FontAsset.CreateFontAsset(file, face, 72, 8, GlyphRenderMode.SDFAA, 1024, 1024);
            string name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            asset.name = name;
            var characters = new System.Text.StringBuilder();
            for (char c = (char)32; c < 127; c++) characters.Append(c);
            for (char c = (char)160; c < 256; c++) characters.Append(c);
            characters.Append("–—·…→←↑↓×✓€’“”„");
            asset.TryAddCharacters(characters.ToString(), out _);
            AssetDatabase.CreateAsset(asset, assetPath);
            foreach (var texture in asset.atlasTextures)
            {
                texture.name = name + " Atlas";
                AssetDatabase.AddObjectToAsset(texture, asset);
            }
            asset.material.name = name + " Material";
            AssetDatabase.AddObjectToAsset(asset.material, asset);
            asset.atlasPopulationMode = AtlasPopulationMode.Static;
            // What a cut lacks comes from the asset of the HUD, then from its fallback.
            var light = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetPath);
            if (light) asset.fallbackFontAssetTable = new System.Collections.Generic.List<TMP_FontAsset> { light };
            EditorUtility.SetDirty(asset);
        }
    }
}
