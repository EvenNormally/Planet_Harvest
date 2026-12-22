using System.IO;
using NUnit.Framework;
using PlanetHarvest.Core;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>The frame-rate setting: its choices, what they mean for the engine and how older files load (QA-022).</summary>
    public class FramePacingTests
    {
        [Test]
        public void ChoicesResolveToVSyncATargetOrNoLimit()
        {
            Assert.AreEqual((1, -1), FramePacing.Resolve(FramePacing.VSync, false), "VSync follows the display");
            Assert.AreEqual((0, 60), FramePacing.Resolve(60, false), "a number is a target without VSync");
            Assert.AreEqual((0, 144), FramePacing.Resolve(144, false));
            Assert.AreEqual((0, -1), FramePacing.Resolve(FramePacing.Unlimited, false));
            Assert.AreEqual((1, -1), FramePacing.Resolve(77, false), "an unknown value is the default");
            foreach (int choice in FramePacing.Choices)
                Assert.AreEqual((0, -1), FramePacing.Resolve(choice, true), "measurements never run capped");
        }

        [Test]
        public void SteppingVisitsEveryChoiceAndWrapsAround()
        {
            int limit = FramePacing.Default;
            for (int i = 0; i < FramePacing.Choices.Length; i++)
            {
                Assert.AreEqual(FramePacing.Choices[i], limit);
                limit = FramePacing.Step(limit, 1);
            }
            Assert.AreEqual(FramePacing.Default, limit, "forwards wraps to the first choice");
            Assert.AreEqual(FramePacing.Unlimited, FramePacing.Step(FramePacing.VSync, -1), "backwards wraps to the last");
            Assert.AreEqual(60, FramePacing.Step(120, -1));
        }

        [Test]
        public void OlderSettingsFilesLoadTheDefaultAndTheChoiceSurvivesARestart()
        {
            string path = Path.Combine(Application.temporaryCachePath, "ph-framepacing-" + System.Guid.NewGuid().ToString("N") + ".json");
            try
            {
                File.WriteAllText(path, "{\"masterVolume\":0.5,\"quality\":-1,\"uiScale\":1.0,\"language\":0}");
                var old = GameSettings.Load(path, 2);
                Assert.AreEqual(FramePacing.VSync, old.frameLimit, "a file from before the setting follows the display");
                Assert.AreEqual(.5f, old.masterVolume, 1e-4f, "the rest of the file is kept");
                old.frameLimit = 120;
                old.Save(path);
                Assert.AreEqual(120, GameSettings.Load(path, 2).frameLimit);
                File.WriteAllText(path, "{\"frameLimit\":999}");
                Assert.AreEqual(FramePacing.Default, GameSettings.Load(path, 2).frameLimit, "an invalid value falls back");
            }
            finally
            {
                if (File.Exists(path)) File.Delete(path);
            }
        }
    }
}
