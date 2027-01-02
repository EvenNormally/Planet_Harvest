using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Buildings;
using PlanetHarvest.Construction;
using PlanetHarvest.Editor;
using PlanetHarvest.UI;
using UnityEditor;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Every build plan card has a three-quarter picture painted from the model or baked for a new addition:
    /// all <see cref="BuildingCatalog"/> entries (display-only ones too), the beam licence of the station menu and all
    /// <see cref="ConstructionCatalog"/> parts.
    /// </summary>
    public class IconCoverageTests
    {
        private const string LibraryPath = "Assets/_Game/ScriptableObjects/IconLibrary.asset";

        [Test]
        public void BakingKeepsEveryPaintedMaterialAndStillAllowsNewModels()
        {
            var painted = new PaintedIcons();
            var library = AssetDatabase.LoadAssetAtPath<IconLibrary>(LibraryPath);
            var materials = new[]
            {
                Mining.MaterialId.Soil, Mining.MaterialId.Stone, Mining.MaterialId.IronOre, Mining.MaterialId.CopperOre,
                Mining.MaterialId.Quartz, Mining.MaterialId.Water, Mining.MaterialId.Biomass, Mining.MaterialId.Crystal,
                Mining.MaterialId.Gold, Mining.MaterialId.Titanium, Mining.MaterialId.AlienAlloy, Mining.MaterialId.CoreMaterial
            };
            foreach (var material in materials)
            {
                string entry = "Material_" + material;
                Assert.IsFalse(painted.BakeOutputs(entry, true, null).picture, entry);
                var sprite = library.Material(material);
                Assert.IsNotNull(sprite, entry);
                Assert.AreEqual(256, sprite.texture.width, entry);
                Assert.AreEqual(256, sprite.texture.height, entry);
                Assert.IsTrue(System.IO.File.Exists($"Docs/Art/Quellen/UI/Icons/{entry}.png"), entry);
            }
            Assert.IsTrue(painted.BakeOutputs("Build_future", true, null).picture);
            Assert.AreEqual((true, true), painted.BakeOutputs("Tool_Drill", true, Icon.Drill));
            Assert.AreEqual((false, true), painted.BakeOutputs("Material_Soil", true, Icon.Drill));
        }

        [Test]
        public void BuildBakesKeepThePaintedCardsIncludingTheLicenceAndWaterHopper()
        {
            var library = AssetDatabase.LoadAssetAtPath<IconLibrary>(LibraryPath);
            var painted = new PaintedIcons();
            int protectedCards = 0;
            foreach (var id in BuildIds())
            {
                string entry = IconBaker.BuildPrefix + id;
                if (painted.BakeOutputs(entry, true, null).picture) continue; // new models still use the bake
                var sprite = library.Build(id);
                Assert.IsNotNull(sprite, id);
                Assert.AreEqual("Assets/_Game/Art/Icons/" + entry + ".png", AssetDatabase.GetAssetPath(sprite));
                Assert.AreEqual(256, sprite.texture.width, id);
                Assert.AreEqual(256, sprite.texture.height, id);
                protectedCards++;
            }
            Assert.GreaterOrEqual(protectedCards, 51);
            Assert.IsFalse(painted.BakeOutputs("Build_beam", true, null).picture);
            Assert.IsFalse(painted.BakeOutputs("Build_waterbeam", true, null).picture);
        }

        [Test]
        public void VehicleBakesKeepAllSevenPaintedSprites()
        {
            var library = AssetDatabase.LoadAssetAtPath<IconLibrary>(LibraryPath);
            var painted = new PaintedIcons();
            var kinds = new[]
            {
                Vehicles.VehicleKind.HoverBike, Vehicles.VehicleKind.HoverHauler, Vehicles.VehicleKind.GiantDrill,
                Vehicles.VehicleKind.BucketWheel, Vehicles.VehicleKind.DriftCollector, Vehicles.VehicleKind.CrystalCrawler,
                Vehicles.VehicleKind.Leviathan
            };
            foreach (var kind in kinds)
            {
                string name = IconBaker.VehiclePrefix + kind;
                Assert.IsFalse(painted.BakeOutputs(name, true, GameIcons.Symbol(kind)).picture, name);
                var sprite = library.Vehicle(kind);
                Assert.IsNotNull(sprite, name);
                Assert.AreEqual("Assets/_Game/Art/Icons/" + name + ".png", AssetDatabase.GetAssetPath(sprite));
                Assert.AreEqual(256, sprite.texture.width, name);
                Assert.AreEqual(256, sprite.texture.height, name);
            }
        }

        [Test]
        public void ScannerAndPlanArePaintedButToolsAndDynamiteKeepBothModelOutputs()
        {
            var library = AssetDatabase.LoadAssetAtPath<IconLibrary>(LibraryPath);
            var painted = new PaintedIcons();
            Assert.IsFalse(painted.BakeOutputs(IconBaker.ScannerName, true, null).picture);
            Assert.IsFalse(painted.BakeOutputs(IconBaker.BlueprintName, true, Icon.Blueprint).picture);
            Assert.AreEqual("Assets/_Game/Art/Icons/Scanner.png", AssetDatabase.GetAssetPath(library.Scanner));
            Assert.AreEqual("Assets/_Game/Art/Icons/Tool_Blueprint.png", AssetDatabase.GetAssetPath(library.Blueprint));
            foreach (var sprite in new[] { library.Scanner, library.Blueprint })
            {
                Assert.AreEqual(256, sprite.texture.width, sprite.name);
                Assert.AreEqual(256, sprite.texture.height, sprite.name);
            }
            for (int i = 0; i < Player.MiningTools.Count; i++)
            {
                var tool = (Player.MiningTool)i;
                Assert.AreEqual((true, true), painted.BakeOutputs("Tool_" + tool, true, GameIcons.Symbol(tool)), tool.ToString());
            }
            Assert.AreEqual((true, true), painted.BakeOutputs(IconBaker.DynamiteName, true, Icon.Dynamite));
        }

        [Test]
        public void PaintedSilhouettesKeepTheirChannelsAndAreSafeFromTheModelBake()
        {
            var library = AssetDatabase.LoadAssetAtPath<IconLibrary>(LibraryPath);
            var painted = new PaintedIcons();
            int protectedCount = 0;
            foreach (Icon icon in System.Enum.GetValues(typeof(Icon)))
            {
                string name = "Glyph_" + icon;
                var sprite = library.Glyph(icon);
                Assert.IsNotNull(sprite, name);
                Assert.AreEqual("Assets/_Game/Art/Icons/" + name + ".png", AssetDatabase.GetAssetPath(sprite));
                if (painted.BakeOutputs(name, false, icon).glyph) continue;
                protectedCount++;
                var texture = sprite.texture;
                Assert.AreEqual(IconKit.Size, texture.width, name);
                Assert.AreEqual(IconKit.Size, texture.height, name);
                Assert.IsTrue(texture.isReadable, name);
                var importer = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(texture));
                Assert.AreEqual(TextureImporterCompression.Uncompressed, importer.textureCompression, name);
                Assert.IsFalse(importer.mipmapEnabled || importer.sRGBTexture || importer.alphaIsTransparency, name);
                bool flat = IconKit.IsGlyph(icon);
                int filled = 0;
                foreach (var p in texture.GetPixels32())
                {
                    if (p.a > 127) filled++;
                    if (p.g < p.a || p.b != 0 || (flat && (p.a != p.g || p.r != 128)))
                        Assert.Fail(name + " invalid mask channels: " + p);
                }
                Assert.That(filled, Is.InRange(IconKit.Size * IconKit.Size / 16, IconKit.Size * IconKit.Size * 3 / 4), name);
            }
            Assert.GreaterOrEqual(protectedCount, 58);
        }

        [Test]
        public void TheSevenLineStatesAreDistinctEvenAsMonochromeShapesAt38Pixels()
        {
            var library = AssetDatabase.LoadAssetAtPath<IconLibrary>(LibraryPath);
            var shapes = new Dictionary<Icon, bool[]>();
            foreach (var icon in new[] { Icon.StateTick, Icon.StateTriangle, Icon.StateHourglass, Icon.StateCross,
                         Icon.StateDrop, Icon.StateQuestion, Icon.StateRing })
            {
                var pixels = library.Glyph(icon).texture.GetPixels32();
                var shape = new bool[38 * 38];
                for (int y = 0; y < 38; y++)
                for (int x = 0; x < 38; x++)
                {
                    int u = (2 * x + 1) * IconKit.Size / 76, v = (2 * y + 1) * IconKit.Size / 76;
                    shape[y * 38 + x] = pixels[v * IconKit.Size + u].a > 127;
                }
                foreach (var previous in shapes)
                {
                    int different = 0;
                    for (int i = 0; i < shape.Length; i++)
                        if (shape[i] != previous.Value[i]) different++;
                    Assert.Greater(different, 72, icon + " and " + previous.Key + " depend on colour");
                }
                shapes.Add(icon, shape);
            }
        }

        [Test]
        public void FlatAndShadedSymbolsAreCachedPerTintAndStillWorkWithoutALibrary()
        {
            var before = GameIcons.Library;
            try
            {
                foreach (var library in new[] { AssetDatabase.LoadAssetAtPath<IconLibrary>(LibraryPath), null })
                {
                    GameIcons.Library = library;
                    IconKit.Clear();
                    foreach (var icon in new[] { Icon.ActPower, Icon.MouseWheel, Icon.Hand, Icon.StateTick, Icon.Drone })
                    {
                        var first = IconKit.Get(icon, UiKit.Cyan);
                        Assert.IsTrue(first, icon.ToString());
                        Assert.AreSame(first, IconKit.Get(icon, UiKit.Cyan));
                        Assert.AreNotSame(first, IconKit.Get(icon, new UnityEngine.Color32(240, 110, 30, 255)));
                        Assert.AreEqual(IconKit.Size, first.texture.width);
                    }
                }
            }
            finally
            {
                GameIcons.Library = before;
                IconKit.Clear();
            }
        }

        private static List<string> BuildIds()
        {
            var ids = new List<string>();
            foreach (var entry in BuildingCatalog.Entries) ids.Add(entry.Id);
            ids.Add(BuildCardFacts.BeamLine);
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

        /// <summary>
        /// Every hand tool (the alien ones too), every vehicle, the scanner, the dynamite and the build plan have a picture
        /// from their model, and the build plan is a sheet with a pen of its own, not the post that stood for ten things (#483).
        /// </summary>
        [Test]
        public void ToolsVehiclesAndTheBuildPlanHavePicturesFromTheirModels()
        {
            var library = AssetDatabase.LoadAssetAtPath<IconLibrary>(LibraryPath);
            Assert.IsNotNull(library, LibraryPath);
            for (int i = 0; i < PlanetHarvest.Player.MiningTools.Count; i++)
                Assert.IsNotNull(library.Tool((PlanetHarvest.Player.MiningTool)i), ((PlanetHarvest.Player.MiningTool)i).ToString());
            for (int i = 0; i < PlanetHarvest.Vehicles.VehicleBay.Count; i++)
                Assert.IsNotNull(library.Vehicle((PlanetHarvest.Vehicles.VehicleKind)i), ((PlanetHarvest.Vehicles.VehicleKind)i).ToString());
            Assert.IsNotNull(library.Scanner);
            Assert.IsNotNull(library.Dynamite);
            Assert.IsNotNull(library.Blueprint);
            StringAssert.EndsWith("Tool_Blueprint.png", AssetDatabase.GetAssetPath(library.Blueprint));

            var before = GameIcons.Library;
            GameIcons.Library = library;
            try
            {
                var plan = GameIcons.Entry(PlanetHarvest.Player.HotbarEntry.BuildTool, true);
                Assert.AreSame(library.Blueprint, plan, "key 7 shows the build plan");
                Assert.AreNotSame(IconKit.Get(Icon.Machine), IconKit.Get(Icon.Blueprint));
                // Every symbol draws; the things come from the silhouette of their model.
                foreach (Icon icon in System.Enum.GetValues(typeof(Icon))) Assert.IsNotNull(IconKit.Get(icon), icon.ToString());
                var things = new List<Icon> { Icon.Dynamite, Icon.Teleport, Icon.Robot, Icon.Blueprint, Icon.Drone };
                for (int i = 0; i < PlanetHarvest.Player.MiningTools.Count; i++) things.Add(GameIcons.Symbol((PlanetHarvest.Player.MiningTool)i));
                for (int i = 0; i < PlanetHarvest.Vehicles.VehicleBay.Count; i++) things.Add(GameIcons.Symbol((PlanetHarvest.Vehicles.VehicleKind)i));
                foreach (var icon in things)
                {
                    var glyph = library.Glyph(icon);
                    Assert.IsNotNull(glyph, $"no silhouette for {icon} (bake: Planet Harvest/Icons backen)");
                    Assert.IsTrue(glyph.texture.isReadable, $"{icon}: the silhouette must stay readable");
                    Assert.AreEqual(IconKit.Size, glyph.texture.width, icon.ToString());
                }
            }
            finally
            {
                GameIcons.Library = before;
                IconKit.Clear();
            }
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
