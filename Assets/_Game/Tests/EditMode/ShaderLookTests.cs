using System;
using System.IO;
using NUnit.Framework;
using PlanetHarvest.Art;
using PlanetHarvest.Core;
using PlanetHarvest.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// The stylised look (Docs/Art/ShaderLook/Prompt.md, ENTSCHEIDUNGEN #272–#278): value ranges, the local store with
    /// presets, apply / cancel / reset, and the picture rules: only the terrain shader can be marked for contours and only
    /// the worn equipment shader and the paint of the station for ink lines.
    /// </summary>
    public class ShaderLookTests
    {
        private string folder;

        [SetUp]
        public void UseTemporaryFolder()
        {
            folder = Path.Combine(Application.temporaryCachePath, "look-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            SaveSlots.FolderOverride = folder;
            ShaderLook.Reload();
        }

        [TearDown]
        public void RemoveFolder()
        {
            SaveSlots.FolderOverride = null;
            ShaderLook.Reload();
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }

        [Test]
        public void FactoryLookIsInRangeAndEveryValueIsExplainedInBothLanguages()
        {
            var factory = ShaderLookSettings.VariantB();
            Assert.IsTrue(factory.contours, "Variante B draws terrain contours");
            Assert.IsTrue(factory.dots, "Variante B draws the dot raster");
            Assert.IsTrue(factory.ink, "Variante B draws ink lines on the equipment");
            Assert.Greater(factory.dotDensity, 0, "Variante B: deeper shadow brings more dots");
            Assert.Greater(factory.wear, 0, "Variante B: the equipment is worn");
            Assert.IsTrue(factory.SameAs(factory.Clone().Sanitize()), "the factory values are already valid");
            Assert.LessOrEqual(factory.contourWidth, 2.5f, "lines of about 2 pixels at 1080p");
            var groupSizes = new int[LookParams.GroupCount];
            foreach (var p in LookParams.All) groupSizes[(int)p.Group]++;
            foreach (int size in groupSizes)
            {
                Assert.Greater(size, 0, "every group has values");
                Assert.LessOrEqual(size, LookParams.MaxGroupSize, "every group fits the panel page");
            }
            var language = Localization.Language;
            try
            {
                foreach (var p in LookParams.All)
                foreach (GameLanguage l in Enum.GetValues(typeof(GameLanguage)))
                {
                    Localization.Language = l;
                    Assert.AreNotEqual(p.NameKey, Localization.Text(p.NameKey), $"{p.Id}: name ({l})");
                    Assert.AreNotEqual(p.HelpKey, Localization.Text(p.HelpKey), $"{p.Id}: explanation ({l})");
                    if (p.Unit.Length > 0) Assert.AreNotEqual(p.Unit, Localization.Text(p.Unit), $"{p.Id}: unit ({l})");
                }
            }
            finally { Localization.Language = language; }
            for (int g = 0; g < LookParams.GroupCount; g++)
            {
                Assert.AreNotEqual("look.group." + (LookGroup)g, Localization.Text("look.group." + (LookGroup)g));
                Assert.AreNotEqual("look.tab." + (LookGroup)g, Localization.Text("look.tab." + (LookGroup)g));
            }
        }

        [Test]
        public void ProjectDefaultAssetMatchesTheBuiltInFactoryLook()
        {
            var config = Resources.Load<ShaderLookConfig>(ShaderLookConfig.ResourceName);
            Assert.IsNotNull(config, "Resources/ShaderLook.asset (Planet Harvest > Grafik > Shader-Look einrichten)");
            Assert.IsTrue(config.Defaults().SameAs(ShaderLook.Factory), "the game uses the project default as factory look");
        }

        [Test]
        public void SanitizeKeepsDotsRoundAndRepairsBrokenValues()
        {
            var look = new ShaderLookSettings { dotSpacing = 6, dotDiameter = 20, contourFadeStart = 80, contourFadeEnd = 10, saturation = float.NaN,
                exposure = float.PositiveInfinity, contourOpacity = 7, dotAngle = -30, dotColor = new Color(float.NaN, 0, 0),
                inkFadeStart = 300, inkFadeEnd = 20, wear = 4, rustColor = new Color(float.PositiveInfinity, 0, 0) };
            look.Sanitize();
            var factory = ShaderLookSettings.VariantB();
            Assert.LessOrEqual(look.dotDiameter, look.dotSpacing * .5f * ShaderLookSettings.MaxDotFill + 1e-4f,
                "dots never touch, also where all three rasters are in (half the pitch)");
            Assert.GreaterOrEqual(look.contourFadeEnd, look.contourFadeStart + ShaderLookSettings.MinFadeSpan);
            Assert.GreaterOrEqual(look.inkFadeEnd, look.inkFadeStart + ShaderLookSettings.MinFadeSpan);
            Assert.AreEqual(1, look.wear);
            Assert.AreEqual(factory.rustColor, look.rustColor);
            Assert.AreEqual(factory.saturation, look.saturation);
            Assert.AreEqual(factory.exposure, look.exposure);
            Assert.AreEqual(1, look.contourOpacity);
            Assert.AreEqual(0, look.dotAngle);
            Assert.AreEqual(factory.dotColor, look.dotColor);
        }

        [Test]
        public void ValuesAreClampedRoundedAndTheDiameterFollowsThePitch()
        {
            var look = ShaderLookSettings.VariantB();
            var spacing = LookParams.Find("dotSpacing");
            var diameter = LookParams.Find("dotDiameter");
            var density = LookParams.Find("dotDensity");
            spacing.Set(look, 20.04f);
            Assert.AreEqual(20f, look.dotSpacing, 1e-4f);
            density.Set(look, 0);
            diameter.Set(look, 99);
            Assert.AreEqual(18.4f, look.dotDiameter, 1e-4f, "one raster: 92 % of the pitch");
            Assert.AreEqual(18.4f, diameter.Limit(look), 1e-4f);
            density.Set(look, 1);
            Assert.AreEqual(9.2f, diameter.Limit(look), 1e-4f, "three rasters: 92 % of half the pitch");
            diameter.Set(look, 99);
            Assert.AreEqual(9.2f, look.dotDiameter, 1e-4f);
            spacing.Set(look, -5);
            Assert.AreEqual(spacing.Min, look.dotSpacing);
            spacing.Set(look, float.NaN);
            Assert.AreEqual(spacing.Min, look.dotSpacing, "NaN is ignored");
            LookParams.Find("contours").Set(look, 0);
            Assert.IsFalse(look.contours);
            LookParams.Find("contourColor").Set(look, new Color(2, -1, .5f, .2f));
            Assert.AreEqual(new Color(1, 0, .5f, 1), look.contourColor);
        }

        [Test]
        public void StoreKeepsAppliedValuesAndNamedPresetsAcrossRestarts()
        {
            var store = ShaderLookStore.Load();
            Assert.IsNull(store.Applied, "nothing applied yet: the factory look is used");
            Assert.AreEqual(0, store.PresetCount);
            var mine = new ShaderLookSettings { dotSpacing = 12, contourOpacity = .3f, dotColor = new Color(.2f, .4f, .6f) };
            var other = new ShaderLookSettings { contours = false, bloom = 1.5f };
            store.SetApplied(mine);
            Assert.AreEqual(0, store.SavePreset("  Grube fein  ", mine));
            Assert.AreEqual(1, store.SavePreset("Hafen", other));
            Assert.AreEqual(0, store.SavePreset("grube FEIN", other), "the same name replaces the preset");
            Assert.AreEqual(-1, store.SavePreset("   ", mine), "a preset needs a name");
            Assert.IsTrue(store.Save());

            var again = ShaderLookStore.Load();
            Assert.IsTrue(mine.Clone().Sanitize().SameAs(again.Applied));
            Assert.AreEqual(2, again.PresetCount);
            Assert.AreEqual("Grube fein", again.PresetName(0));
            Assert.IsTrue(other.SameAs(again.PresetValues(0)));
            Assert.IsTrue(again.DeletePreset(0));
            Assert.IsFalse(again.DeletePreset(5));
            Assert.IsTrue(again.Save());
            var third = ShaderLookStore.Load();
            Assert.AreEqual(1, third.PresetCount);
            Assert.AreEqual("Hafen", third.PresetName(0));

            for (int i = 0; third.PresetCount < ShaderLookStore.MaxPresets; i++) third.SavePreset("P" + i, mine);
            Assert.AreEqual(-1, third.SavePreset("zu viel", mine), "the list is limited");
            Assert.AreEqual(ShaderLookStore.MaxPresetName, ShaderLookStore.CleanName(new string('x', 80)).Length);
        }

        [Test]
        public void DamagedOrForeignFilesFallBackToSafeDefaults()
        {
            File.WriteAllText(ShaderLookStore.FilePath, "{ this is not json ");
            var broken = ShaderLookStore.Load();
            Assert.IsNull(broken.Applied);
            Assert.AreEqual(0, broken.PresetCount);

            File.WriteAllText(ShaderLookStore.FilePath, "{\"version\":2,\"hasApplied\":true,\"applied\":{\"dotSpacing\":-400,\"dotDiameter\":1e9," +
                "\"contourWidth\":900,\"bloom\":-3},\"presets\":[{\"name\":\"\",\"values\":{}},{\"name\":\"ok\",\"values\":{\"haze\":50}},null," +
                "{\"name\":\"ok\",\"values\":{}}]}");
            var clamped = ShaderLookStore.Load();
            Assert.IsNotNull(clamped.Applied);
            Assert.AreEqual(LookParams.Find("dotSpacing").Min, clamped.Applied.dotSpacing);
            Assert.LessOrEqual(clamped.Applied.dotDiameter, clamped.Applied.dotSpacing);
            Assert.AreEqual(LookParams.Find("contourWidth").Max, clamped.Applied.contourWidth);
            Assert.AreEqual(0, clamped.Applied.bloom);
            Assert.AreEqual(1, clamped.PresetCount, "nameless, empty and duplicate presets are dropped");
            Assert.AreEqual(LookParams.Find("haze").Max, clamped.PresetValues(0).haze);

            File.WriteAllText(ShaderLookStore.FilePath, string.Empty);
            Assert.IsNull(ShaderLookStore.Load().Applied);
            ShaderLook.Reload();
            Assert.IsTrue(ShaderLook.Current.SameAs(ShaderLook.Factory), "the game starts with the factory look");
        }

        [Test]
        public void CancelRestoresApplyPersistsAndResetWorksPerGroup()
        {
            var factory = ShaderLook.Factory.Clone();
            ShaderLook.Current.dotSpacing = 14;
            ShaderLook.Current.contourOpacity = .2f;
            ShaderLook.Current.saturation = -20;
            ShaderLook.Push();
            Assert.IsTrue(ShaderLook.Dirty);
            Assert.AreEqual(14, Shader.GetGlobalVector("_PH_Dots").x, 1e-4f, "changes reach the shaders at once");

            ShaderLook.Comparing = true;
            Assert.AreEqual(factory.dotSpacing, Shader.GetGlobalVector("_PH_Dots").x, 1e-4f, "A shows the applied values");
            ShaderLook.Comparing = false;
            Assert.AreEqual(14, Shader.GetGlobalVector("_PH_Dots").x, 1e-4f, "B shows the edited values");

            ShaderLook.ResetGroup(LookGroup.Dots);
            Assert.AreEqual(factory.dotSpacing, ShaderLook.Current.dotSpacing);
            Assert.AreEqual(.2f, ShaderLook.Current.contourOpacity, "other groups keep their values");
            ShaderLook.Cancel();
            Assert.IsTrue(ShaderLook.Current.SameAs(factory), "cancel puts every previous value back");
            Assert.IsFalse(File.Exists(ShaderLookStore.FilePath), "nothing is written without applying");

            ShaderLook.Current.dotSpacing = 11;
            ShaderLook.Current.contours = false;
            Assert.IsTrue(ShaderLook.Apply());
            Assert.IsFalse(ShaderLook.Dirty);
            Assert.IsFalse(ShaderLook.ContoursActive, "no contour pass while contours are off");
            ShaderLook.Reload();
            Assert.AreEqual(11, ShaderLook.Applied.dotSpacing, "applied values are loaded at the next start");
            Assert.IsFalse(ShaderLook.Applied.contours);
            Assert.IsTrue(ShaderLook.Factory.SameAs(factory), "the factory look never changes");

            ShaderLook.ResetAll();
            Assert.IsTrue(ShaderLook.Current.SameAs(factory));
            Assert.IsTrue(ShaderLook.Apply());
            Assert.IsNull(ShaderLookStore.Load().Applied, "back on the factory look the player follows the project default again");
        }

        [Test]
        public void DotsAndContoursSwitchIndependently()
        {
            ShaderLook.Current.dots = false;
            ShaderLook.Push();
            Assert.AreEqual(0, Shader.GetGlobalVector("_PH_Dots").w, "dots off");
            Assert.IsTrue(ShaderLook.ContoursActive, "contours stay on");
            ShaderLook.Current.dots = true;
            ShaderLook.Current.contours = false;
            ShaderLook.Push();
            Assert.Greater(Shader.GetGlobalVector("_PH_Dots").w, 0, "dots on");
            Assert.IsFalse(ShaderLook.ContoursActive);
            Assert.AreEqual(1, Shader.GetGlobalVector("_PH_Look").x, "the shaders know the look is set");
            ShaderLook.Cancel();
        }

        [Test]
        public void OnlyTheTerrainShaderCanBeMarkedForContoursAndOnlyEquipmentAndStationForInk()
        {
            var terrain = new ShaderTagId("PHTerrainMask");
            var ink = new ShaderTagId("PHInkMask");
            var light = new ShaderTagId("LightMode");
            int marked = 0, inked = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Shader", new[] { "Assets/_Game" }))
            {
                var shader = AssetDatabase.LoadAssetAtPath<Shader>(AssetDatabase.GUIDToAssetPath(guid));
                for (int pass = 0; pass < shader.passCount; pass++)
                {
                    var mode = shader.FindPassTagValue(pass, light);
                    if (mode == terrain)
                    {
                        marked++;
                        Assert.AreEqual("Planet Harvest/Earth Terrain", shader.name, "tools, figures, buildings, grass and water never get a terrain contour");
                    }
                    if (mode == ink)
                    {
                        inked++;
                        Assert.That(shader.name, Is.EqualTo(IndustrialPalette.WornShaderName).Or.EqualTo(IndustrialPalette.StationShaderName),
                            "figures, plants, containers, terrain and water never get an ink line");
                    }
                }
            }
            Assert.AreEqual(1, marked, "the terrain shader has the mask pass");
            Assert.AreEqual(2, inked, "the worn equipment shader and the station's have the ink mask pass");
            Assert.IsNotNull(Resources.Load<Shader>("TerrainContour"));
            Assert.IsNotNull(Resources.Load<Shader>("FieldFinishWorn"));
            var station = Resources.Load<Shader>(Station.SpaceStationHub.ShaderName);
            Assert.IsNotNull(station, "Resources/FieldFinishStation.shader");
            Assert.AreEqual(IndustrialPalette.StationShaderName, station.name);
            Assert.IsTrue(station.isSupported, "the station shader compiles");
            var plain = Resources.Load<Shader>("FieldFinish");
            foreach (string keyword in new[] { Station.SpaceStationHub.RoomKeyword, Station.SpaceStationHub.HullKeyword })
            {
                Assert.IsTrue(station.keywordSpace.FindKeyword(keyword).isValid, keyword);
                Assert.IsFalse(plain.keywordSpace.FindKeyword(keyword).isValid, keyword + ": the plain finish no longer pays for the station");
            }
            Assert.AreEqual(2, Resources.Load<Shader>("TerrainContour").passCount, "contour and ink");
        }

        [Test]
        public void InkAndWearReachTheShadersAndSwitchIndependently()
        {
            ShaderLook.Push();
            Assert.IsTrue(ShaderLook.InkActive);
            Assert.AreEqual(1, Shader.GetGlobalVector("_PH_Wear").x, "the worn shader knows the look is set");
            Assert.IsNotNull(Shader.GetGlobalTexture("_PH_PaletteLut"), "palette table");
            Assert.IsNotNull(Shader.GetGlobalTexture("_PH_WearDetail"), "wear texture");
            ShaderLook.Current.ink = false;
            ShaderLook.Current.wear = .2f;
            ShaderLook.Push();
            Assert.IsFalse(ShaderLook.InkActive, "no ink pass while the ink lines are off");
            Assert.IsTrue(ShaderLook.ContoursActive, "terrain contours stay on");
            Assert.AreEqual(.2f, Shader.GetGlobalVector("_PH_Wear").y, 1e-4f);
            ShaderLook.Current.ink = true;
            ShaderLook.Current.inkOpacity = 0;
            ShaderLook.Push();
            Assert.IsFalse(ShaderLook.InkActive, "opacity 0 switches the pass off as well");
            ShaderLook.Current.dotDensity = .4f;
            ShaderLook.Current.dotContact = .3f;
            ShaderLook.Push();
            Assert.AreEqual(.4f, Shader.GetGlobalVector("_PH_DotsShade").w, 1e-4f, "density");
            Assert.AreEqual(.3f, Shader.GetGlobalVector("_PH_DotsAxis").z, 1e-4f, "contact share");
            ShaderLook.Cancel();
        }

        /// <summary>
        /// A file of version 1 (Variante A): its applied look is dropped so the new factory look shows; its presets keep
        /// what they meant (one raster, the old contour step) and get the new groups at their factory values.
        /// </summary>
        [Test]
        public void OldFilesShowTheNewFactoryLookAndKeepTheirPresets()
        {
            File.WriteAllText(ShaderLookStore.FilePath, "{\"version\":1,\"hasApplied\":true,\"applied\":{\"dotSpacing\":8.6,\"dotDiameter\":5.4}," +
                "\"presets\":[{\"name\":\"Alt\",\"values\":{\"dotSpacing\":8.6,\"dotDiameter\":5.4,\"contours\":true,\"bloom\":0.9}}]}");
            var store = ShaderLookStore.Load();
            Assert.IsNull(store.Applied, "the old applied look is dropped");
            Assert.AreEqual(1, store.PresetCount);
            var old = store.PresetValues(0);
            var factory = ShaderLookSettings.VariantB();
            Assert.AreEqual(8.6f, old.dotSpacing, 1e-4f);
            Assert.AreEqual(5.4f, old.dotDiameter, 1e-4f, "one raster: the old diameter still fits");
            Assert.AreEqual(.9f, old.bloom, 1e-4f);
            Assert.AreEqual(0, old.dotDensity, "one raster as before");
            Assert.AreEqual(.8f, old.contourMinStep, 1e-4f, "the old fixed contour step");
            Assert.AreEqual(factory.ink, old.ink, "new groups at their factory values");
            Assert.AreEqual(factory.inkWidth, old.inkWidth, 1e-4f);
            Assert.AreEqual(factory.wear, old.wear, 1e-4f);
            Assert.AreEqual(factory.steelColor, old.steelColor);
            ShaderLook.Reload();
            Assert.IsTrue(ShaderLook.Current.SameAs(ShaderLook.Factory), "the game starts with Variante B");
        }

        /// <summary>The ground structure: strength, relief and tile size reach the terrain shader with its texture.</summary>
        [Test]
        public void GroundStructureReachesTheTerrainShaderAndZeroSwitchesItOff()
        {
            var factory = ShaderLookSettings.VariantB();
            Assert.Greater(factory.terrainTexture, 0, "the factory look grains the ground");
            Assert.LessOrEqual(factory.terrainTexture, .6f, "but only slightly: wide areas must stay calm");
            ShaderLook.Push();
            var pushed = Shader.GetGlobalVector("_PH_Terrain");
            Assert.AreEqual(factory.terrainTexture, pushed.x, 1e-4f, "strength");
            Assert.AreEqual(factory.terrainRelief, pushed.y, 1e-4f, "relief");
            Assert.AreEqual(1 / factory.terrainScale, pushed.z, 1e-5f, "tiles per metre");
            Assert.AreEqual(factory.terrainScale, pushed.w, 1e-4f, "tile size");
            var texture = Shader.GetGlobalTexture("_PH_TerrainDetail") as Texture3D;
            Assert.IsNotNull(texture, "the volume texture of the structure");
            Assert.AreEqual(TextureWrapMode.Repeat, texture.wrapMode);
            Assert.Greater(texture.mipmapCount, 1, "mip levels fade the grain out in the distance");
            ShaderLook.Current.terrainTexture = 0;
            ShaderLook.Current.terrainRelief = 0;
            ShaderLook.Push();
            Assert.AreEqual(0, Shader.GetGlobalVector("_PH_Terrain").x, "strength 0: flat colour as before");
            Assert.AreEqual(0, Shader.GetGlobalVector("_PH_Terrain").y);
            ShaderLook.ResetGroup(LookGroup.Terrain);
            Assert.AreEqual(factory.terrainTexture, Shader.GetGlobalVector("_PH_Terrain").x, 1e-4f, "the group resets on its own");
            ShaderLook.Cancel();
        }

        /// <summary>The station: its paint reaches the shader, zero switches wear and dots off, the ground keeps its values.</summary>
        [Test]
        public void TheStationHasValuesOfItsOwnThatReachItsShader()
        {
            var factory = ShaderLookSettings.VariantB();
            Assert.IsTrue(factory.stationInk, "the station is drawn like the equipment");
            Assert.Less(factory.stationWear, factory.wear * .5f, "but far less worn: its white stays white");
            Assert.Less(factory.stationHull, .75f, "white paint in the sun stays below the bloom");
            ShaderLook.Push();
            var paint = Shader.GetGlobalVector("_PH_StationLook");
            Assert.AreEqual(factory.stationWear, paint.x, 1e-4f, "wear");
            Assert.AreEqual(factory.stationSoot, paint.y, 1e-4f, "soot");
            Assert.AreEqual(factory.stationHull, paint.z, 1e-4f, "white of the hull");
            Assert.AreEqual(factory.stationHaze, paint.w, 1e-4f, "haze");
            var more = Shader.GetGlobalVector("_PH_StationMore");
            Assert.AreEqual(factory.stationDots, more.x, 1e-4f, "dots");
            Assert.AreEqual(factory.stationScratch, more.y, 1e-4f, "scratches in the paint");
            Assert.AreEqual(factory.stationPanels, more.z, 1e-4f, "joints of the panels");
            Assert.Greater(factory.stationScratch, 0, "wear comes from the paint, not from parts");
            Assert.Less(factory.stationPanels, .6f, "large calm plates: the joints stay faint");
            float worn = Shader.GetGlobalVector("_PH_Wear").y;
            ShaderLook.Current.stationWear = 0;
            ShaderLook.Current.stationDots = 0;
            ShaderLook.Push();
            Assert.AreEqual(0, Shader.GetGlobalVector("_PH_StationLook").x);
            Assert.AreEqual(0, Shader.GetGlobalVector("_PH_StationMore").x);
            Assert.AreEqual(worn, Shader.GetGlobalVector("_PH_Wear").y, 1e-4f, "the equipment on the ground keeps its wear");
            ShaderLook.ResetGroup(LookGroup.Station);
            Assert.AreEqual(factory.stationWear, Shader.GetGlobalVector("_PH_StationLook").x, 1e-4f, "the group resets on its own");
            ShaderLook.Cancel();
        }

        /// <summary>A file written before the ground structure existed: the player's own look keeps its values and gets the structure.</summary>
        [Test]
        public void FilesFromBeforeTheGroundStructureGetItAtFactoryValues()
        {
            File.WriteAllText(ShaderLookStore.FilePath, "{\"version\":2,\"hasApplied\":true,\"applied\":{\"contours\":true,\"contourWidth\":2.4,\"dots\":true,\"dotSpacing\":13.0,\"dotDiameter\":5.0,\"wear\":0.3,\"wearScale\":1.6}," +
                "\"presets\":[{\"name\":\"Eigen\",\"values\":{\"dotSpacing\":11.0,\"dotDiameter\":4.0,\"wearScale\":2.0}}]}");
            var factory = ShaderLookSettings.VariantB();
            var store = ShaderLookStore.Load(factory);
            var applied = store.Applied;
            Assert.IsNotNull(applied, "the applied look of the same version is kept");
            Assert.AreEqual(2.4f, applied.contourWidth, 1e-4f);
            Assert.AreEqual(.3f, applied.wear, 1e-4f);
            Assert.AreEqual(factory.terrainTexture, applied.terrainTexture, 1e-4f, "missing: factory strength, not 0");
            Assert.AreEqual(factory.terrainRelief, applied.terrainRelief, 1e-4f);
            Assert.AreEqual(factory.terrainScale, applied.terrainScale, 1e-4f, "missing: factory tile size, not the smallest");
            var preset = store.PresetValues(0);
            Assert.AreEqual(11f, preset.dotSpacing, 1e-4f);
            Assert.AreEqual(factory.terrainTexture, preset.terrainTexture, 1e-4f, "presets get the structure as well");
            Assert.AreEqual(factory.terrainScale, preset.terrainScale, 1e-4f);
        }

        /// <summary>The texture wraps without a seam, and no channel shifts the brightness of the ground.</summary>
        [Test]
        public void GroundTextureTilesSeamlesslyAndKeepsTheMeanBrightness()
        {
            const int size = 32;
            var texels = TerrainTextures.Compute(size);
            Assert.AreEqual(size * size * size, texels.Length);
            var again = TerrainTextures.Compute(size);
            for (int n = 0; n < texels.Length; n += 97)
                Assert.AreEqual(texels[n], again[n], "the same input gives the same texels");
            double[] sum = new double[4], squares = new double[4], inside = new double[4], seam = new double[4];
            long steps = 0;
            for (int z = 0; z < size; z++)
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                Color32 c = texels[(z * size + y) * size + x];
                // Step to the neighbour in x: inside the cube, and across the border where the texture repeats.
                Color32 next = texels[(z * size + y) * size + (x + 1) % size];
                for (int channel = 0; channel < 4; channel++)
                {
                    double v = c[channel] / 255.0;
                    sum[channel] += v;
                    squares[channel] += v * v;
                    double step = System.Math.Abs(next[channel] - c[channel]) / 255.0;
                    if (x == size - 1) seam[channel] += step; else inside[channel] += step;
                }
                steps++;
            }
            for (int channel = 0; channel < 4; channel++)
            {
                double mean = sum[channel] / steps;
                double deviation = System.Math.Sqrt(squares[channel] / steps - mean * mean);
                Assert.AreEqual(.5, mean, .012, $"channel {channel}: mean brightness stays");
                Assert.AreEqual(TerrainTextures.Spread, deviation, .03, $"channel {channel}: the common spread");
                double insideStep = inside[channel] / (steps - size * size), seamStep = seam[channel] / (size * size);
                Assert.Less(seamStep, insideStep * 1.6 + .004, $"channel {channel}: the border is no rougher than the inside");
            }
        }

        [Test]
        public void RenderersContainTheContourFeatureOnce()
        {
            // Entered by Editor/ShaderLookSetup (Planet Harvest > Grafik > Shader-Look einrichten).
            foreach (string path in new[] { "Assets/Settings/PC_Renderer.asset", "Assets/Settings/Mobile_Renderer.asset" })
            {
                int features = 0;
                foreach (var part in AssetDatabase.LoadAllAssetsAtPath(path))
                    if (part && part.GetType().Name == "ShaderLookFeature") features++;
                Assert.AreEqual(1, features, path);
            }
        }
    }
}
