using System;
using System.IO;
using NUnit.Framework;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>The four save slots of the start screen (ENTSCHEIDUNGEN.md #260).</summary>
    public class SaveSlotsTests
    {
        private string folder;

        [SetUp]
        public void CreateFolder()
        {
            folder = Path.Combine(Application.temporaryCachePath, "slots-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
        }

        [TearDown]
        public void RemoveFolder()
        {
            SaveSlots.Select(0);
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }

        private static ExpeditionSnapshot Snapshot(double seconds, long credits, int contracts, long delivered)
        {
            var freight = new FreightSnapshot { credits = credits, rewardedContracts = contracts,
                deliveredByMaterial = new long[HarvestInventory.MaterialSlots] };
            freight.deliveredByMaterial[(int)MaterialId.Stone] = delivered;
            return new ExpeditionSnapshot { version = ExpeditionSnapshot.CurrentVersion, playSeconds = seconds, freight = freight };
        }

        [Test]
        public void SlotOneKeepsTheFileNamesFromBeforeSlots()
        {
            Assert.AreEqual(4, SaveSlots.Count);
            Assert.AreEqual("expedition-v1.json.gz", SaveSlots.FileName(0));
            Assert.AreEqual("expedition-crew-auto.json.gz", SaveSlots.AutoFileName(0));
            var names = new System.Collections.Generic.HashSet<string>();
            for (int slot = 0; slot < SaveSlots.Count; slot++)
            {
                Assert.IsTrue(names.Add(SaveSlots.FileName(slot)), "save names differ");
                Assert.IsTrue(names.Add(SaveSlots.AutoFileName(slot)), "autosave names differ");
            }
            Assert.Throws<ArgumentOutOfRangeException>(() => SaveSlots.FileName(4));
            Assert.Throws<ArgumentOutOfRangeException>(() => SaveSlots.AutoFileName(-1));
            Assert.Throws<ArgumentOutOfRangeException>(() => SaveSlots.Select(4));
            SaveSlots.Select(3);
            Assert.AreEqual(3, SaveSlots.Active);
        }

        [Test]
        public void TheNewerOfSaveAndAutosaveIsTheSlotsState()
        {
            Assert.IsNull(SaveSlots.Newest(folder, 1));
            Assert.IsFalse(SaveSlots.HasSave(folder, 1));
            string save = SaveSlots.SavePath(folder, 1), auto = SaveSlots.AutoPath(folder, 1);
            ExpeditionSnapshot.Write(auto, Snapshot(60, 1, 0, 0));
            Assert.AreEqual(auto, SaveSlots.Newest(folder, 1), "autosave alone");
            ExpeditionSnapshot.Write(save, Snapshot(120, 2, 0, 0));
            File.SetLastWriteTimeUtc(auto, DateTime.UtcNow.AddMinutes(-10));
            Assert.AreEqual(save, SaveSlots.Newest(folder, 1));
            File.SetLastWriteTimeUtc(auto, DateTime.UtcNow.AddMinutes(10));
            Assert.AreEqual(auto, SaveSlots.Newest(folder, 1));
            Assert.IsFalse(SaveSlots.HasSave(folder, 0), "other slots stay empty");
        }

        [Test]
        public void DescribeReadsTheFiguresOfASlot()
        {
            var empty = SaveSlots.Describe(folder, 2);
            Assert.IsFalse(empty.Exists);
            Assert.IsFalse(empty.Playable);

            var state = Snapshot(3 * 3600 + 5 * 60, 1240, 5, 820 * HarvestInventory.CubicMetre);
            state.guests = new[] { new MinerSnapshot { seat = 1 } };
            state.finaleDone = true;
            ExpeditionSnapshot.Write(SaveSlots.SavePath(folder, 2), state);
            var info = SaveSlots.Describe(folder, 2);
            Assert.IsTrue(info.Exists && info.Readable && info.Playable);
            Assert.AreEqual(2, info.Slot);
            Assert.AreEqual(1240, info.Credits);
            Assert.AreEqual(5, info.Contracts);
            Assert.AreEqual(820 * HarvestInventory.CubicMetre, info.Delivered);
            Assert.AreEqual(2, info.Crew);
            Assert.IsTrue(info.FinaleDone);
            Assert.AreEqual("3 h 05 min", SaveSlots.PlayTime(info.PlaySeconds));
            Assert.AreEqual("12 min", SaveSlots.PlayTime(12 * 60 + 59));
            Assert.AreEqual("0 min", SaveSlots.PlayTime(-5));
        }

        [Test]
        public void DamagedAndNewerSavesCannotBePlayed()
        {
            File.WriteAllText(SaveSlots.SavePath(folder, 0), "not a save");
            var damaged = SaveSlots.Describe(folder, 0);
            Assert.IsTrue(damaged.Exists, "the slot counts as used");
            Assert.IsFalse(damaged.Readable);
            Assert.IsFalse(damaged.Playable);

            var future = Snapshot(60, 1, 0, 0);
            future.version = ExpeditionSnapshot.CurrentVersion + 1;
            ExpeditionSnapshot.Write(SaveSlots.SavePath(folder, 1), future);
            var newer = SaveSlots.Describe(folder, 1);
            Assert.IsTrue(newer.Readable && newer.Newer);
            Assert.IsFalse(newer.Playable);
        }

        [Test]
        public void ContinuePicksTheLatestPlayableSlotAndNewTheFirstEmptyOne()
        {
            ExpeditionSnapshot.Write(SaveSlots.SavePath(folder, 0), Snapshot(60, 1, 0, 0));
            ExpeditionSnapshot.Write(SaveSlots.AutoPath(folder, 2), Snapshot(60, 1, 0, 0));
            File.WriteAllText(SaveSlots.SavePath(folder, 1), "broken");
            File.SetLastWriteTimeUtc(SaveSlots.SavePath(folder, 0), DateTime.UtcNow.AddHours(-2));
            File.SetLastWriteTimeUtc(SaveSlots.AutoPath(folder, 2), DateTime.UtcNow.AddHours(-1));
            var slots = new SlotInfo[SaveSlots.Count];
            for (int i = 0; i < slots.Length; i++) slots[i] = SaveSlots.Describe(folder, i);
            Assert.AreEqual(2, SaveSlots.MostRecent(slots), "the damaged slot 2 is newer but cannot be continued");
            Assert.AreEqual(3, SaveSlots.FirstEmpty(slots));
            ExpeditionSnapshot.Write(SaveSlots.SavePath(folder, 3), Snapshot(60, 1, 0, 0));
            slots[3] = SaveSlots.Describe(folder, 3);
            Assert.AreEqual(-1, SaveSlots.FirstEmpty(slots), "all four are used");
            Assert.AreEqual(3, SaveSlots.MostRecent(slots));
            Assert.AreEqual(-1, SaveSlots.MostRecent(new SlotInfo[SaveSlots.Count]));
        }

        [Test]
        public void DeleteRemovesSaveAutosaveAndBackupsOfOneSlotOnly()
        {
            for (int slot = 1; slot <= 2; slot++)
            {
                // Written twice: the second write leaves the backup copy.
                for (int i = 0; i < 2; i++)
                {
                    ExpeditionSnapshot.Write(SaveSlots.SavePath(folder, slot), Snapshot(60, i, 0, 0));
                    ExpeditionSnapshot.Write(SaveSlots.AutoPath(folder, slot), Snapshot(60, i, 0, 0));
                }
            }
            Assert.IsTrue(File.Exists(SaveSlots.SavePath(folder, 1) + ".bak"));
            SaveSlots.Delete(folder, 1);
            Assert.IsFalse(SaveSlots.HasSave(folder, 1));
            Assert.IsEmpty(Directory.GetFiles(folder, "expedition-slot2*"), "nothing of the slot stays");
            Assert.IsTrue(SaveSlots.HasSave(folder, 2), "the neighbour slot is untouched");
            Assert.DoesNotThrow(() => SaveSlots.Delete(folder, 1), "deleting an empty slot is harmless");
        }
    }
}
