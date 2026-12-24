using System;
using System.IO;
using UnityEngine;

namespace PlanetHarvest.Core
{
    /// <summary>What the title screen shows of one save slot (read from the slot's newest file).</summary>
    public sealed class SlotInfo
    {
        public int Slot;
        /// <summary>A save or autosave file exists.</summary>
        public bool Exists;
        /// <summary>The file could be read; false = damaged (the slot still counts as used, it can only be deleted).</summary>
        public bool Readable;
        /// <summary>Written by a newer game version than this one (loading is refused, the file is kept).</summary>
        public bool Newer;
        public int Version;
        public double PlaySeconds;
        public long Credits;
        public int Contracts;
        /// <summary>Volume delivered to orbit over all materials, in cm³ (the inventory unit).</summary>
        public long Delivered;
        /// <summary>Crew seats the save holds (1 = solo).</summary>
        public int Crew = 1;
        public bool FinaleDone, Developer;
        public DateTime SavedUtc;

        /// <summary>Slot that can be continued.</summary>
        public bool Playable => Exists && Readable && !Newer;
    }

    /// <summary>
    /// The four save slots (ENTSCHEIDUNGEN.md #260). A slot is two files in the save folder, the manual save and the
    /// autosave; the newer one is the slot's state. Slot 0 keeps the file names of the time before slots, so existing
    /// saves appear as "Expedition 1" without a migration. <see cref="Active"/> is the slot the running expedition
    /// saves to and loads from; the title screen selects it before the game starts.
    /// </summary>
    public static class SaveSlots
    {
        public const int Count = 4;

        /// <summary>Slot of the running expedition (0 after a start without the title: editor, tests, command line).</summary>
        public static int Active { get; private set; }

        public static void Select(int slot)
        {
            if ((uint)slot >= Count) throw new ArgumentOutOfRangeException(nameof(slot));
            Active = slot;
        }

        /// <summary>Tests point this at a temporary folder so no test reads, writes or deletes the player's saves.</summary>
        public static string FolderOverride { get; set; }

        /// <summary>Save folder: the player's data folder, in batch mode (tests, benchmarks) the temporary cache.</summary>
        public static string Folder => !string.IsNullOrEmpty(FolderOverride) ? FolderOverride
            : Application.isBatchMode ? Application.temporaryCachePath : Application.persistentDataPath;

        public static string FileName(int slot) => Checked(slot) == 0 ? "expedition-v1.json.gz" : $"expedition-slot{slot + 1}.json.gz";

        public static string AutoFileName(int slot) =>
            Checked(slot) == 0 ? "expedition-crew-auto.json.gz" : $"expedition-slot{slot + 1}-auto.json.gz";

        private static int Checked(int slot) => (uint)slot < Count ? slot : throw new ArgumentOutOfRangeException(nameof(slot));

        public static string SavePath(string folder, int slot) => Path.Combine(folder, FileName(slot));
        public static string AutoPath(string folder, int slot) => Path.Combine(folder, AutoFileName(slot));

        /// <summary>The slot's newest file (autosave or manual save), null when the slot is empty.</summary>
        public static string Newest(string folder, int slot)
        {
            string save = SavePath(folder, slot), auto = AutoPath(folder, slot);
            bool hasSave = File.Exists(save), hasAuto = File.Exists(auto);
            if (!hasSave && !hasAuto) return null;
            if (!hasSave) return auto;
            if (!hasAuto) return save;
            return File.GetLastWriteTimeUtc(auto) > File.GetLastWriteTimeUtc(save) ? auto : save;
        }

        public static bool HasSave(string folder, int slot) => Newest(folder, slot) != null;

        /// <summary>Summary of a slot for the title screen. Never throws: an unreadable file shows as damaged.</summary>
        public static SlotInfo Describe(string folder, int slot)
        {
            var info = new SlotInfo { Slot = slot };
            string path;
            try { path = Newest(folder, slot); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return info; }
            if (path == null) return info;
            info.Exists = true;
            try
            {
                info.SavedUtc = File.GetLastWriteTimeUtc(path);
                Fill(info, ExpeditionSnapshot.Read(path));
                info.Readable = true;
            }
            catch (Exception e)
            {
                // Damaged or foreign file: the title shows the slot as unreadable.
                Debug.LogWarning($"[Save] slot {slot + 1}: {e.Message}");
            }
            return info;
        }

        /// <summary>Copies the figures of a snapshot into the summary (pure, no file access).</summary>
        public static void Fill(SlotInfo info, ExpeditionSnapshot state)
        {
            info.Version = state.version;
            info.Newer = state.version > ExpeditionSnapshot.CurrentVersion;
            info.PlaySeconds = state.playSeconds >= 0 && state.playSeconds < 1e9 ? state.playSeconds : 0;
            info.FinaleDone = state.finaleDone;
            info.Developer = state.developer;
            info.Crew = 1 + (state.guests?.Length ?? 0);
            var freight = state.freight;
            if (freight == null) return;
            info.Credits = freight.credits;
            // A save from before version 33 counts the 18 stages of its time; the card shows what loading will make of it.
            info.Contracts = state.version >= 2 && state.version < 33
                ? Progression.LegacyProgram.StageAfterV32(Math.Min(Math.Max(freight.rewardedContracts, 0), Progression.LegacyProgram.CountV32))
                : freight.rewardedContracts;
            var delivered = freight.deliveredByMaterial ?? freight.delivered;
            long sum = 0;
            if (delivered != null)
                foreach (long amount in delivered)
                    if (amount > 0 && sum <= long.MaxValue - amount) sum += amount;
            info.Delivered = sum;
        }

        /// <summary>Most recently saved slot that can be continued, -1 when there is none.</summary>
        public static int MostRecent(SlotInfo[] slots)
        {
            int best = -1;
            for (int i = 0; i < slots.Length; i++)
                if (slots[i] != null && slots[i].Playable && (best < 0 || slots[i].SavedUtc > slots[best].SavedUtc)) best = i;
            return best;
        }

        /// <summary>First empty slot, -1 when all four are used.</summary>
        public static int FirstEmpty(SlotInfo[] slots)
        {
            for (int i = 0; i < slots.Length; i++)
                if (slots[i] != null && !slots[i].Exists) return i;
            return -1;
        }

        /// <summary>Deletes a slot for good: save, autosave and their backup copies.</summary>
        public static void Delete(string folder, int slot)
        {
            foreach (string path in new[] { SavePath(folder, slot), AutoPath(folder, slot) })
            {
                File.Delete(path);
                File.Delete(path + ".bak");
                File.Delete(path + ".tmp");
            }
        }

        /// <summary>Play time for labels: "12 min", "3 h 05 min".</summary>
        public static string PlayTime(double seconds)
        {
            long minutes = (long)(Math.Max(0, seconds) / 60);
            return minutes < 60 ? $"{minutes} min" : $"{minutes / 60} h {minutes % 60:00} min";
        }
    }
}
