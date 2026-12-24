using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using PlanetHarvest.Art;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// The shader panel in the running game (Einstellungen > Grafik > Shader): live values, input focus, the drill stays
    /// still, cancel and presets; and the contour pass runs only while contours are on.
    /// </summary>
    public class ShaderLookPlayTests
    {
        private string folder;

        [SetUp]
        public void UseTemporaryFolder()
        {
            folder = Path.Combine(Application.temporaryCachePath, "look-play-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            SaveSlots.FolderOverride = folder;
            ShaderLook.Reload();
        }

        [TearDown]
        public void RemoveFolder()
        {
            GameDriver.DisposeCurrent();
            SaveSlots.FolderOverride = null;
            ShaderLook.Reload();
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }

        [UnityTest]
        public IEnumerator PanelTunesTheLookLiveAndCancelRestoresEverything()
        {
            var game = new GameDriver();
            yield return game.Load();
            var mining = game.Miner;
            var panel = Object.FindFirstObjectByType<ShaderPanel>();
            Assert.IsNotNull(panel);
            var factory = ShaderLook.Factory.Clone();
            Assert.IsTrue(ShaderLook.ContoursActive, "the scene start pushes the look");
            Assert.AreEqual(factory.sunIntensity, RenderSettings.sun.intensity, 1e-4f);

            mining.OpenMenu(FieldMenu.Settings);
            mining.OpenMenu(FieldMenu.Shader);
            yield return null;
            yield return null;
            Assert.AreEqual(FieldMenu.Shader, mining.Menu);
            Assert.IsFalse(game.Player.Captured, "the cursor is free for the sliders");
            Assert.AreEqual(1, Time.timeScale, "the scene keeps running behind the panel");
            Assert.IsTrue(mining.Equipment.gameObject.activeInHierarchy, "hand and tool stay in view");
            var card = GameDriver.Find("Shader-Panel");
            Assert.IsTrue(card.activeInHierarchy);

            panel.Change("dotSpacing", 20);
            panel.Change("sunIntensity", 2);
            panel.Change("haze", 2);
            panel.Change("saturation", -30);
            panel.Change("shadowTint", new Color(.2f, .3f, .4f));
            Assert.AreEqual(20, Shader.GetGlobalVector("_PH_Dots").x, 1e-4f);
            Assert.AreEqual(2, RenderSettings.sun.intensity, 1e-4f);
            Assert.AreEqual(Planets.PlanetAtmosphere.HazeDensity * 2, RenderSettings.fogDensity, 1e-6f);
            Assert.AreEqual(new Color(.2f, .3f, .4f).linear.g, Shader.GetGlobalVector("_PH_ShadowTint").y, 1e-4f);
            // The values survive the next frames (the atmosphere and the grade are not written back by anyone).
            yield return new WaitForSeconds(.3f);
            Assert.AreEqual(2, RenderSettings.sun.intensity, 1e-4f);
            Assert.AreEqual(Planets.PlanetAtmosphere.HazeDensity * 2, RenderSettings.fogDensity, 1e-6f);

            panel.Change("dotDiameter", 50);
            Assert.LessOrEqual(ShaderLook.Current.dotDiameter, ShaderLookSettings.MaxDotDiameter(20, ShaderLook.Current.dotDensity) + 1e-3f,
                "the diameter is limited by the finest pitch");
            // The worn metal answers the panel too: a new steel colour rebuilds the palette table, the wear amount is pushed.
            panel.Change("wear", .3f);
            Assert.AreEqual(.3f, Shader.GetGlobalVector("_PH_Wear").y, 1e-4f);
            panel.Change("steelColor", new Color(.6f, .3f, .3f));
            Assert.AreEqual(new Color(.6f, .3f, .3f).linear.r, Shader.GetGlobalVector("_PH_WearSteel").x, 1e-4f);
            Assert.IsNotNull(Shader.GetGlobalTexture("_PH_PaletteLut"));

            // The player's building palette repaints at once, beside the works colours of the hand tools.
            var chosen = BuildingPalette.Current;
            BuildingPalette.Current = BuildingColours.Works;
            Assert.AreSame(Shader.GetGlobalTexture("_PH_PaletteLut"), Shader.GetGlobalTexture("_PH_BuildingLut"), "works colours: one table");
            BuildingPalette.Current = BuildingColours.Polar;
            var polar = BuildingPalette.RolesOf(BuildingColours.Polar, ShaderLook.Active);
            Assert.AreSame(IndustrialPalette.BuildingLut(polar), Shader.GetGlobalTexture("_PH_BuildingLut"));
            Assert.AreEqual(polar.Rust.linear.r, Shader.GetGlobalVector("_PH_BuildingRust").x, 1e-4f);
            Assert.AreNotSame(Shader.GetGlobalTexture("_PH_PaletteLut"), Shader.GetGlobalTexture("_PH_BuildingLut"), "the hand tools keep their table");
            BuildingPalette.Current = chosen;

            panel.ToggleCompare();
            Assert.AreEqual(factory.dotSpacing, Shader.GetGlobalVector("_PH_Dots").x, 1e-4f, "A: the applied look");
            Assert.AreEqual(factory.sunIntensity, RenderSettings.sun.intensity, 1e-4f);
            panel.ToggleCompare();
            Assert.AreEqual(20, Shader.GetGlobalVector("_PH_Dots").x, 1e-4f, "B: the edited look");

            panel.SetHidden(true);
            Assert.IsFalse(card.activeInHierarchy, "hidden for a free view");
            Assert.AreEqual(FieldMenu.Shader, mining.Menu);
            panel.SetHidden(false);
            Assert.IsTrue(card.activeInHierarchy);

            ShaderLook.ResetAll();
            Assert.IsTrue(ShaderLook.Current.SameAs(factory));
            panel.Change("contourWidth", 3);
            panel.Cancel();
            yield return null;
            yield return null;
            Assert.AreEqual(FieldMenu.Closed, mining.Menu);
            Assert.IsTrue(game.Player.Captured, "look control is back");
            Assert.IsTrue(ShaderLook.Current.SameAs(factory), "cancel restores all previous values");
            Assert.AreEqual(factory.contourWidth, Shader.GetGlobalVector("_PH_Contour").x, 1e-4f);
            Assert.IsFalse(File.Exists(ShaderLookStore.FilePath));
        }

        [UnityTest]
        public IEnumerator EscapeCancelsAndPresetsSurviveARestart()
        {
            var game = new GameDriver();
            yield return game.Load();
            var mining = game.Miner;
            var panel = Object.FindFirstObjectByType<ShaderPanel>();
            var factory = ShaderLook.Factory.Clone();

            mining.OpenMenu(FieldMenu.Shader);
            yield return null;
            panel.Change("dotSpacing", 15);
            panel.Change("contours", 0);
            panel.SavePreset("Testlook");
            Assert.AreEqual(1, ShaderLook.Store.PresetCount);
            panel.SavePreset(Localization.Text("look.factory"));
            Assert.AreEqual(1, ShaderLook.Store.PresetCount, "the factory name is reserved");
            yield return game.Press(Key.Escape);
            yield return null;
            Assert.AreEqual(FieldMenu.Closed, mining.Menu, "Esc closes the panel");
            Assert.IsTrue(ShaderLook.Current.SameAs(factory), "and drops what was not applied");

            // Next start: the preset is still there, the look is the factory one.
            ShaderLook.Reload();
            Assert.AreEqual(1, ShaderLook.Store.PresetCount);
            Assert.IsTrue(ShaderLook.Current.SameAs(factory));
            mining.OpenMenu(FieldMenu.Shader);
            yield return null;
            panel.StepPreset(0);
            Assert.AreEqual(0, panel.Preset, "the saved preset is still the selected one");
            panel.LoadPreset();
            Assert.AreEqual(15, ShaderLook.Current.dotSpacing);
            Assert.IsFalse(ShaderLook.Current.contours);
            panel.Apply();
            Assert.AreEqual(FieldMenu.Shader, mining.Menu, "the panel stays open after applying");
            ShaderLook.Reload();
            Assert.AreEqual(15, ShaderLook.Applied.dotSpacing, "applied values come back at the next start");

            panel.StepPreset(-1);
            panel.DeletePreset();
            Assert.AreEqual(1, ShaderLook.Store.PresetCount, "the factory preset cannot be deleted");
            panel.StepPreset(1);
            panel.DeletePreset();
            Assert.AreEqual(0, ShaderLook.Store.PresetCount);
            ShaderLook.Reload();
            Assert.AreEqual(0, ShaderLook.Store.PresetCount, "deleted for good");
            panel.StepPreset(0);
            panel.LoadPreset();
            Assert.IsTrue(ShaderLook.Current.SameAs(factory), "Variante B is always available");
            panel.Cancel();
            yield return null;
        }

        [UnityTest]
        public IEnumerator ContourPassRunsOnlyWhileContoursAreOnAndTheDrillRestsBehindThePanel()
        {
            var game = new GameDriver();
            yield return game.Load();
            var mining = game.Miner;
            var panel = Object.FindFirstObjectByType<ShaderPanel>();
            bool rendering = !Application.isBatchMode || SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;
            yield return new WaitForSeconds(.3f);
            int enqueued = ShaderLookFeature.Enqueued, ink = ShaderLookFeature.InkEnqueued;
            yield return new WaitForSeconds(.3f);
            Assert.IsTrue(ShaderLook.InkActive, "the factory look draws ink lines on the equipment");
            if (rendering)
            {
                Assert.Greater(ShaderLookFeature.Enqueued, enqueued, "contours on: the pass is enqueued");
                Assert.Greater(ShaderLookFeature.InkEnqueued, ink, "ink on: the equipment lines are drawn");
            }

            game.Look(70);
            mining.OpenMenu(FieldMenu.Shader);
            yield return null;
            // Terrain contours off, ink still on: only the equipment lines are drawn.
            panel.Change("contours", 0);
            yield return null;
            yield return null;
            enqueued = ShaderLookFeature.Enqueued;
            ink = ShaderLookFeature.InkEnqueued;
            int removed = mining.Planet.Data.RemovedCount;
            yield return game.HoldMouse(MouseButton.Left, 1.2f);
            Assert.AreEqual(enqueued, ShaderLookFeature.Enqueued, "contours off: no terrain lines");
            if (rendering) Assert.Greater(ShaderLookFeature.InkEnqueued, ink, "the ink lines switch on their own");
            Assert.AreEqual(removed, mining.Planet.Data.RemovedCount, "clicking in the panel never drills");
            // Both off: nothing at all.
            panel.Change("ink", 0);
            yield return null;
            yield return null;
            ink = ShaderLookFeature.InkEnqueued;
            yield return new WaitForSeconds(.3f);
            Assert.AreEqual(ink, ShaderLookFeature.InkEnqueued, "ink off: nothing is enqueued");
            Assert.AreEqual(enqueued, ShaderLookFeature.Enqueued);
            panel.Cancel();
            yield return null;
            yield return null;
            Assert.IsTrue(ShaderLook.ContoursActive);
            Assert.IsTrue(ShaderLook.InkActive);
        }
    }
}
