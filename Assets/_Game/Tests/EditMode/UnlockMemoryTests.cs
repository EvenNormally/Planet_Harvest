using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using PlanetHarvest.Progression;

namespace PlanetHarvest.Tests
{
    /// <summary>What counts as new in the menus: only stages finished while playing, per slot, off again once looked at.</summary>
    public class UnlockMemoryTests
    {
        private string before, folder;

        [SetUp]
        public void OwnFolder()
        {
            before = SaveSlots.FolderOverride;
            folder = Path.Combine(Path.GetTempPath(), "ph-unlocks-" + System.Guid.NewGuid().ToString("N"));
            SaveSlots.FolderOverride = folder;
            UnlockMemory.Reset();
        }

        [TearDown]
        public void PutBack()
        {
            SaveSlots.FolderOverride = before;
            UnlockMemory.Reset();
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }

        private static string Fork => UnlockFeed.ToolKey(MiningTool.ResonanceFork);

        [Test]
        public void WithoutAnEntryNothingIsNew()
        {
            var memory = UnlockMemory.Current;
            memory.Begin(0, false, StageGate.Count);
            Assert.AreEqual(0, memory.Count);
            Assert.IsFalse(memory.IsNew(Fork));
            Assert.IsFalse(memory.IsNew(null));
            Assert.IsFalse(memory.HasNewStage(null));
            Assert.IsFalse(File.Exists(UnlockMemory.FilePath), "loading writes nothing");
        }

        [Test]
        public void AFinishedStageMarksWhatItBringsUntilItIsSeen()
        {
            var memory = UnlockMemory.Current;
            memory.Begin(0, false, StageGate.Resonator - 1);
            int revision = UnlockMemory.Revision;
            memory.Announce(StageGate.Resonator);
            Assert.AreNotEqual(revision, UnlockMemory.Revision);
            Assert.IsTrue(memory.IsNew(Fork));
            Assert.IsTrue(memory.IsNew(UnlockFeed.BuildKey("giant")));
            Assert.IsFalse(memory.IsNew(UnlockFeed.BuildKey("workshop")), "an earlier stage");
            int count = memory.Count;
            memory.Announce(StageGate.Resonator);
            Assert.AreEqual(count, memory.Count, "announced twice, marked once");
            Assert.IsTrue(memory.MarkSeen(Fork));
            Assert.IsFalse(memory.MarkSeen(Fork));
            Assert.IsFalse(memory.IsNew(Fork));
            revision = UnlockMemory.Revision;
            memory.MarkSeen(new List<string> { UnlockFeed.BuildKey("giant"), "build:nothing", null });
            Assert.IsFalse(memory.IsNew(UnlockFeed.BuildKey("giant")));
            Assert.AreEqual(revision + 1, UnlockMemory.Revision);
            Assert.AreEqual(count - 2, memory.Count);
        }

        [Test]
        public void StagesOfAThingAreFoundUnderItsName()
        {
            var found = new List<StageUnlock>();
            int stage = 0;
            while (!found.Exists(u => u.Kind == UnlockKind.ToolStage)) StageUnlocks.Collect(++stage, found);
            string thing = UnlockFeed.ToolKey((MiningTool)found.Find(u => u.Kind == UnlockKind.ToolStage).Index);
            var memory = UnlockMemory.Current;
            memory.Begin(0, false, stage - 1);
            memory.Announce(stage);
            Assert.IsTrue(memory.HasNewStage(thing));
            Assert.IsFalse(memory.HasNewStage(thing.Substring(0, thing.Length - 1)), "only whole names");
            memory.MarkStagesSeen(new List<string> { thing, null });
            Assert.IsFalse(memory.HasNewStage(thing));
        }

        [Test]
        public void MarksOutliveTheSessionInTheirSlotOnly()
        {
            var memory = UnlockMemory.Current;
            memory.Begin(1, false, StageGate.Resonator - 1);
            memory.Announce(StageGate.Resonator);
            Assert.IsTrue(File.Exists(UnlockMemory.FilePath));
            UnlockMemory.Reset();
            memory = UnlockMemory.Current;
            memory.Begin(0, false, StageGate.Resonator);
            Assert.AreEqual(0, memory.Count, "another slot");
            memory.Begin(1, false, StageGate.Resonator);
            Assert.IsTrue(memory.IsNew(Fork));
        }

        [Test]
        public void AnOlderSaveOfTheSlotTakesTheMarksBack()
        {
            var memory = UnlockMemory.Current;
            memory.Begin(0, false, StageGate.Resonator - 1);
            memory.Announce(StageGate.Resonator);
            memory.Begin(0, false, StageGate.Resonator - 1);
            Assert.AreEqual(0, memory.Count);
        }

        [Test]
        public void AGuestWritesNothing()
        {
            var memory = UnlockMemory.Current;
            memory.Begin(0, true, 0);
            memory.Announce(StageGate.Landing);
            Assert.Greater(memory.Count, 0);
            Assert.IsFalse(File.Exists(UnlockMemory.FilePath));
            memory.Begin(0, false, StageGate.Landing);
            Assert.AreEqual(0, memory.Count, "the own slot knows nothing of the visit");
        }

        [Test]
        public void ABrokenFileOnlyLosesTheMarks()
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(UnlockMemory.FilePath, "{ not json");
            UnlockMemory.Reset();
            UnityEngine.TestTools.LogAssert.Expect(UnityEngine.LogType.Warning, new System.Text.RegularExpressions.Regex("Merkzettel"));
            Assert.AreEqual(0, UnlockMemory.Current.Count);
        }
    }
}
