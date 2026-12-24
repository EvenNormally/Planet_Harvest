using System;
using System.IO;
using NUnit.Framework;
using PlanetHarvest.Art;
using PlanetHarvest.Core;
using PlanetHarvest.UI;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>The colour palettes for the buildings: every one complete, the works colours as before, the choice survives a restart.</summary>
    public class BuildingPaletteTests
    {
        private static readonly BuildingColours[] All = (BuildingColours[])Enum.GetValues(typeof(BuildingColours));

        private static float Luma(Color c) => c.r * .3f + c.g * .59f + c.b * .11f;

        private static float Apart(Color a, Color b) => Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b);

        private static Color Hex(string hex)
        {
            Assert.IsTrue(ColorUtility.TryParseHtmlString(hex, out var colour), hex);
            return colour;
        }

        [Test]
        public void EveryPaletteFillsEveryRoleWithColoursThatStayApart()
        {
            Assert.AreEqual(All.Length, BuildingPalette.Count, "one palette per choice");
            var look = ShaderLookSettings.VariantB();
            for (int i = 0; i < All.Length; i++)
            {
                Assert.AreEqual(i, (int)All[i], "stored numbers without gaps");
                var roles = BuildingPalette.RolesOf(All[i], look);
                foreach (var colour in new[] { roles.Steel, roles.Iron, roles.Paint, roles.Warn, roles.Rust })
                {
                    Assert.AreEqual(1, colour.a, All[i] + ": every role is set");
                    Assert.Greater(colour.maxColorComponent, .1f, All[i] + ": no black role");
                    Assert.LessOrEqual(colour.maxColorComponent, .95f, All[i] + ": no burnt-out role");
                }
                Assert.Greater(Luma(roles.Steel), Luma(roles.Iron) + .1f, All[i] + ": the body is lighter than the dark parts");
                Assert.Greater(Apart(roles.Warn, roles.Steel), .25f, All[i] + ": signals stand out from the body");
                Assert.Greater(Apart(roles.Warn, roles.Paint), .25f, All[i] + ": signals and second colour differ");
                Assert.Greater(roles.Warn.r, roles.Warn.b + .2f, All[i] + ": signals stay warm");
                Assert.Less(roles.Body, 1f, All[i] + ": paint is never complete");
                for (int j = 0; j < i; j++)
                    Assert.IsFalse(roles.Same(BuildingPalette.RolesOf(All[j], look)), All[i] + " differs from " + All[j]);
            }
        }

        [Test]
        public void TheWorksPaletteIsTheLookAsItWas()
        {
            Assert.AreEqual(BuildingColours.Works, BuildingPalette.Default);
            Assert.AreEqual(BuildingColours.Works, BuildingPalette.Shown, "outside play mode (icon bakes) only the works colours");
            var roles = BuildingPalette.RolesOf(BuildingColours.Works, ShaderLookSettings.VariantB());
            Assert.AreEqual(new Color(.46f, .48f, .50f, 1), roles.Steel);
            Assert.AreEqual(new Color(.22f, .22f, .23f, 1), roles.Iron);
            Assert.AreEqual(new Color(.26f, .42f, .42f, 1), roles.Paint);
            Assert.AreEqual(new Color(.70f, .55f, .27f, 1), roles.Warn);
            Assert.AreEqual(new Color(.50f, .25f, .13f, 1), roles.Rust);
            Assert.AreEqual(0, roles.Body, "bare steel");
            // The colour sliders of the shader panel still reach the works colours.
            var look = ShaderLookSettings.VariantB();
            look.steelColor = new Color(.6f, .3f, .3f);
            Assert.AreEqual(look.steelColor, BuildingPalette.RolesOf(BuildingColours.Works, look).Steel);
        }

        [Test]
        public void ColouredPalettesPaintTheBodyAndKeepFunctionalColours()
        {
            var look = ShaderLookSettings.VariantB();
            var works = BuildingPalette.RolesOf(BuildingColours.Works, look);
            foreach (var colours in All)
            {
                if (colours == BuildingColours.Works) continue;
                var roles = BuildingPalette.RolesOf(colours, look);
                Assert.AreEqual(BuildingPalette.BodyCover, IndustrialPalette.Map(Hex("#D9D6CF"), roles).a, 1e-3f, colours + ": light parts are painted");
                Assert.AreEqual(0, IndustrialPalette.Map(Hex("#2B2F35"), roles).a, 1e-3f, colours + ": dark parts stay cast iron");
                // Mid tones are body too: with little paint they would chip down to grey steel and wash the palette out.
                Assert.AreEqual(BuildingPalette.BodyCover, IndustrialPalette.Map(Hex("#6E7378"), roles).a, 1e-3f, colours + ": mid tones are painted");
                // Status red keeps its hue in every palette: it is a message, not a decoration.
                Color red = IndustrialPalette.Map(Hex("#CF2030"), roles), before = IndustrialPalette.Map(Hex("#CF2030"), works);
                Assert.Less(Apart(red, before), .02f, colours + ": red status colour");
            }
        }

        [Test]
        public void HandToolsKeepTheWorksColours()
        {
            Assert.AreEqual(0, IndustrialPalette.Worn.GetFloat("_WorksPaint"), "buildings follow the palette");
            Assert.AreEqual(1, IndustrialPalette.WornSmall.GetFloat("_WorksPaint"), "hand tools and their icons do not");
        }

        [Test]
        public void SteppingWrapsAndEveryPaletteHasANameInBothLanguages()
        {
            var colours = BuildingPalette.Default;
            foreach (var expected in All)
            {
                Assert.AreEqual(expected, colours);
                colours = BuildingPalette.Step(colours, 1);
            }
            Assert.AreEqual(BuildingPalette.Default, colours, "forwards wraps to the first");
            Assert.AreEqual(All[All.Length - 1], BuildingPalette.Step(BuildingPalette.Default, -1), "backwards wraps to the last");
            var language = Localization.Language;
            try
            {
                foreach (var spoken in new[] { GameLanguage.German, GameLanguage.English })
                {
                    Localization.Language = spoken;
                    foreach (var choice in All)
                        Assert.AreNotEqual(BuildingPalette.NameKey(choice), Localization.Text(BuildingPalette.NameKey(choice)), choice + " / " + spoken);
                }
            }
            finally { Localization.Language = language; }
        }

        [Test]
        public void OlderSettingsFilesLoadTheWorksColoursAndTheChoiceSurvivesARestart()
        {
            string path = Path.Combine(Application.temporaryCachePath, "ph-palette-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                File.WriteAllText(path, "{\"masterVolume\":0.5}");
                var settings = GameSettings.Load(path, 2);
                Assert.AreEqual(BuildingColours.Works, settings.buildingColours, "a file from before the setting");
                settings.buildingColours = BuildingColours.Forest;
                settings.Save(path);
                Assert.AreEqual(BuildingColours.Forest, GameSettings.Load(path, 2).buildingColours);
                File.WriteAllText(path, "{\"buildingColours\":99}");
                Assert.AreEqual(BuildingColours.Works, GameSettings.Load(path, 2).buildingColours, "an unknown value falls back");
            }
            finally
            {
                if (File.Exists(path)) File.Delete(path);
            }
        }
    }
}
