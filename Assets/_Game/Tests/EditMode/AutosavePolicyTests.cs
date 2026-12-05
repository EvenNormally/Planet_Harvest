using System;
using System.IO;
using NUnit.Framework;
using PlanetHarvest.Core;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>B-11: autosave timing, hold-offs and the setting.</summary>
    public class AutosavePolicyTests
    {
        [Test]
        public void SavesEveryFiveMinutesOfGameTimeByDefault()
        {
            var policy = new AutosavePolicy();
            Assert.AreEqual(5, policy.IntervalMinutes);
            Assert.IsFalse(policy.Tick(299, false));
            Assert.IsTrue(policy.Tick(1, false));
            Assert.AreEqual(0, policy.Elapsed, "The interval restarts after a save");
            Assert.IsFalse(policy.Tick(0, false), "A paused game (0 s) never saves");
        }

        [Test]
        public void ACompletedContractSavesAtTheNextFreeCheck()
        {
            var policy = new AutosavePolicy();
            policy.Tick(10, false);
            policy.ContractCompleted();
            Assert.IsFalse(policy.Tick(.1f, true), "Blocked: waits");
            Assert.IsTrue(policy.ContractDue);
            Assert.IsTrue(policy.Tick(.1f, false));
            Assert.IsFalse(policy.ContractDue);
        }

        [Test]
        public void ADueSaveWaitsWhileBlockedAndManualSavesRestartTheInterval()
        {
            var policy = new AutosavePolicy();
            Assert.IsFalse(policy.Tick(400, true));
            Assert.IsTrue(policy.Tick(.1f, false), "Runs at the first free check");
            policy.Tick(200, false);
            policy.Restart();
            Assert.IsFalse(policy.Tick(200, false), "Manual save at 200 s restarted the interval");
        }

        [Test]
        public void OffMeansNeverEvenAfterAContract()
        {
            var policy = new AutosavePolicy();
            policy.SetInterval(0);
            policy.ContractCompleted();
            Assert.IsFalse(policy.Enabled);
            Assert.IsFalse(policy.Tick(10000, false));
        }

        [Test]
        public void EveryHoldOffBlocks()
        {
            Assert.IsFalse(AutosavePolicy.Blocked(false, false, false, false, false));
            Assert.IsTrue(AutosavePolicy.Blocked(true, false, false, false, false), "guest");
            Assert.IsTrue(AutosavePolicy.Blocked(false, true, false, false, false), "platform warning/sinking");
            Assert.IsTrue(AutosavePolicy.Blocked(false, false, true, false, false), "finale");
            Assert.IsTrue(AutosavePolicy.Blocked(false, false, false, true, false), "title, join");
            Assert.IsTrue(AutosavePolicy.Blocked(false, false, false, false, true), "charges in flight");
        }

        [Test]
        public void TheSettingStepsThroughOffFiveTenFifteenAndSurvivesTheFile()
        {
            Assert.AreEqual(10, AutosavePolicy.Step(5, 1));
            Assert.AreEqual(0, AutosavePolicy.Step(15, 1));
            Assert.AreEqual(15, AutosavePolicy.Step(0, -1));
            Assert.AreEqual(5, AutosavePolicy.Sanitize(7));
            Assert.AreEqual(5, new GameSettings { autosaveMinutes = -3 }.Sanitize(4).autosaveMinutes);
            string path = Path.Combine(Application.temporaryCachePath, Guid.NewGuid() + ".json");
            try
            {
                new GameSettings { autosaveMinutes = 0 }.Save(path);
                Assert.AreEqual(0, GameSettings.Load(path, 4).autosaveMinutes);
                File.WriteAllText(path, "{\"masterVolume\":0.5}");
                Assert.AreEqual(5, GameSettings.Load(path, 4).autosaveMinutes, "Older files without the field load 5 min");
            }
            finally { File.Delete(path); }
        }
    }
}
