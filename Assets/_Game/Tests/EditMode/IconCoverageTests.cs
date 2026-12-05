using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Buildings;
using PlanetHarvest.Construction;
using PlanetHarvest.UI;
using UnityEditor;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Every build plan card has a baked three-quarter picture ("Planet Harvest/Icons backen" or "Bauplan-Bilder backen"):
    /// all <see cref="BuildingCatalog"/> entries (display-only ones too), the tractor beam licence card and all
    /// <see cref="ConstructionCatalog"/> parts.
    /// </summary>
    public class IconCoverageTests
    {
        private const string LibraryPath = "Assets/_Game/ScriptableObjects/IconLibrary.asset";

        private static List<string> BuildIds()
        {
            var ids = new List<string>();
            foreach (var entry in BuildingCatalog.Entries) ids.Add(entry.Id);
            ids.Add(BuildPanel.LicenceId);
            foreach (var module in ConstructionCatalog.Entries) ids.Add(module.Id);
            return ids;
        }

        [Test]
        public void EveryBuildEntryHasABakedPicture()
        {
            var library = AssetDatabase.LoadAssetAtPath<IconLibrary>(LibraryPath);
            Assert.IsNotNull(library, LibraryPath);
            var missing = new List<string>();
            foreach (var id in BuildIds())
                if (library.Build(id) == null) missing.Add(id);
            Assert.IsEmpty(missing, "no Build_<id> sprite in the icon library (bake: Planet Harvest/Bauplan-Bilder backen): " +
                string.Join(", ", missing));
        }

        /// <summary>A bake can write a fully transparent image (seen once for the hopper): every picture shows something.</summary>
        [Test]
        public void NoBuildPictureIsEmpty()
        {
            var library = AssetDatabase.LoadAssetAtPath<IconLibrary>(LibraryPath);
            Assert.IsNotNull(library, LibraryPath);
            var empty = new List<string>();
            foreach (var id in BuildIds())
            {
                var sprite = library.Build(id);
                if (sprite == null) continue; // reported by EveryBuildEntryHasABakedPicture
                var image = new UnityEngine.Texture2D(2, 2);
                try
                {
                    Assert.IsTrue(UnityEngine.ImageConversion.LoadImage(image, System.IO.File.ReadAllBytes(AssetDatabase.GetAssetPath(sprite))), id);
                    var pixels = image.GetPixels32();
                    int solid = 0;
                    for (int i = 0; i < pixels.Length; i++)
                        if (pixels[i].a > 128) solid++;
                    if (solid < pixels.Length / 50) empty.Add($"{id} ({solid} of {pixels.Length} pixels)");
                }
                finally { UnityEngine.Object.DestroyImmediate(image); }
            }
            Assert.IsEmpty(empty, "empty pictures (bake again: Planet Harvest/Bauplan-Bilder backen): " + string.Join(", ", empty));
        }

        [Test]
        public void BuildPicturesAreSpriteAssetsNamedAfterTheirEntry()
        {
            var library = AssetDatabase.LoadAssetAtPath<IconLibrary>(LibraryPath);
            Assert.IsNotNull(library, LibraryPath);
            foreach (var id in BuildIds())
            {
                var sprite = library.Build(id);
                if (sprite == null) continue; // reported by EveryBuildEntryHasABakedPicture
                string path = AssetDatabase.GetAssetPath(sprite);
                StringAssert.EndsWith("Build_" + id + ".png", path, id);
            }
            Assert.IsNull(library.Build("noSuchEntry"));
            Assert.IsNull(library.Build(null));
            Assert.GreaterOrEqual(library.BuildCount, BuildIds().Count, "one picture per card");
        }
    }
}
