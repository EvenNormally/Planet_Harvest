using System;
using System.Collections.Generic;
using System.IO;
using PlanetHarvest.Core;
using PlanetHarvest.Player;
using UnityEngine;

namespace PlanetHarvest.Progression
{
    /// <summary>
    /// Which unlocks the player has not looked at yet, per save slot, by the keys of <see cref="UnlockFeed"/>. A small file
    /// next to the saves like <see cref="TutorialMemory"/>: not part of a save game, never sent, and losing it only takes the
    /// word "new" off a few cards. Only what a stage brings while it is played becomes new (<see cref="Announce"/>); a slot
    /// without an entry, every older save for example, counts as looked through. A guest's marks live for the session only.
    /// <para>Menus ask <see cref="IsNew"/> and <see cref="HasNewStage"/>, call <see cref="MarkSeen"/> when the player leaves
    /// the page the card was shown on, and compare <see cref="Revision"/> to know when to paint again.</para>
    /// </summary>
    public sealed class UnlockMemory
    {
        public const string FileName = "unlocks.json";
        public const int Version = 1;

        [Serializable]
        private sealed class SlotData
        {
            public string[] fresh;
        }

        [Serializable]
        private sealed class Data
        {
            public int version = Version;
            public SlotData[] slots;
        }

        private static UnlockMemory current;
        private static string folderSeen;

        /// <summary>The memory of the current save folder; no allocation while the folder stays the same.</summary>
        public static UnlockMemory Current
        {
            get
            {
                string folder = SaveSlots.FolderOverride;
                if (current == null || !ReferenceEquals(folder, folderSeen))
                {
                    if (current == null || folder != folderSeen)
                    {
                        current = Load();
                        Revision++;
                    }
                    folderSeen = folder;
                }
                return current;
            }
        }

        public static string FilePath => Path.Combine(SaveSlots.Folder, FileName);

        /// <summary>Forgets what was read, the next look reads the file again (tests).</summary>
        public static void Reset()
        {
            current = null;
            Revision++;
        }

        /// <summary>Changes with every mark set or taken off, and when another memory takes over.</summary>
        public static int Revision { get; private set; }

        private readonly List<string>[] slots = new List<string>[SaveSlots.Count];
        private readonly List<string> guest = new List<string>();
        private readonly List<StageUnlock> found = new List<StageUnlock>();
        private int slot;
        private bool visiting;

        private UnlockMemory()
        {
            for (int i = 0; i < slots.Length; i++) slots[i] = new List<string>();
        }

        private List<string> Fresh => visiting ? guest : slots[slot];

        /// <summary>Unlocks not looked at yet in the running world.</summary>
        public int Count => Fresh.Count;

        /// <summary>
        /// A world was loaded or joined: from now on the marks of this slot count. Marks of stages the world has not
        /// finished (an older save of the slot, a new game) go away. A guest starts without any and writes nothing.
        /// </summary>
        public void Begin(int saveSlot, bool isGuest, int completed, UpgradeCatalog packs = null)
        {
            slot = (uint)saveSlot < SaveSlots.Count ? saveSlot : 0;
            visiting = isGuest;
            Revision++;
            if (visiting)
            {
                guest.Clear();
                return;
            }
            var fresh = Fresh;
            if (fresh.Count == 0) return;
            var open = new HashSet<string>(StringComparer.Ordinal);
            found.Clear();
            for (int stage = 1; stage <= completed; stage++) StageUnlocks.Collect(stage, found, packs);
            foreach (var unlock in found) open.Add(UnlockFeed.Key(unlock));
            if (fresh.RemoveAll(key => !open.Contains(key)) > 0) Save();
        }

        /// <summary>Stage <paramref name="completed"/> was just finished: everything it puts on a card is new.</summary>
        public void Announce(int completed, UpgradeCatalog packs = null)
        {
            found.Clear();
            StageUnlocks.Collect(completed, found, packs);
            var fresh = Fresh;
            bool changed = false;
            foreach (var unlock in found)
            {
                if (!UnlockFeed.HasCard(unlock.Kind)) continue;
                string key = UnlockFeed.Key(unlock);
                if (fresh.Contains(key)) continue;
                fresh.Add(key);
                changed = true;
            }
            if (!changed) return;
            Revision++;
            Save();
        }

        /// <summary>Whether the player has not looked at this unlock yet ("build:giant", "tool:Scanner"). No allocation.</summary>
        public bool IsNew(string key)
        {
            if (key == null) return false;
            var fresh = Fresh;
            for (int i = 0; i < fresh.Count; i++)
                if (string.Equals(fresh[i], key, StringComparison.Ordinal)) return true;
            return false;
        }

        /// <summary>
        /// Whether a further stage of a thing is new: "tool:Drill" finds "tool:Drill:2", "beam" finds "beam:2". No allocation.
        /// </summary>
        public bool HasNewStage(string key)
        {
            if (string.IsNullOrEmpty(key)) return false;
            var fresh = Fresh;
            for (int i = 0; i < fresh.Count; i++) if (IsStageOf(fresh[i], key)) return true;
            return false;
        }

        private static bool IsStageOf(string mark, string key) =>
            mark.Length > key.Length && mark[key.Length] == ':' && mark.StartsWith(key, StringComparison.Ordinal);

        /// <summary>The player looked at the card: takes the mark off. True if there was one.</summary>
        public bool MarkSeen(string key)
        {
            if (key == null || !Fresh.Remove(key)) return false;
            Revision++;
            Save();
            return true;
        }

        /// <summary>The player left a page: takes the marks of everything it showed off, with one write.</summary>
        public void MarkSeen(List<string> keys)
        {
            if (keys == null) return;
            var fresh = Fresh;
            bool changed = false;
            for (int i = 0; i < keys.Count; i++) changed |= fresh.Remove(keys[i]);
            if (!changed) return;
            Revision++;
            Save();
        }

        /// <summary>The player looked at the stages of these things ("tool:Drill", "beam"): takes the marks of all of them off, with one write.</summary>
        public void MarkStagesSeen(List<string> keys)
        {
            if (keys == null) return;
            var fresh = Fresh;
            bool changed = false;
            for (int k = 0; k < keys.Count; k++)
            {
                if (string.IsNullOrEmpty(keys[k])) continue;
                for (int i = fresh.Count - 1; i >= 0; i--)
                {
                    if (!IsStageOf(fresh[i], keys[k])) continue;
                    fresh.RemoveAt(i);
                    changed = true;
                }
            }
            if (!changed) return;
            Revision++;
            Save();
        }

        private static UnlockMemory Load()
        {
            var memory = new UnlockMemory();
            if (InMemoryOnly) return memory;
            try
            {
                string path = FilePath;
                if (!File.Exists(path)) return memory;
                var data = JsonUtility.FromJson<Data>(File.ReadAllText(path));
                for (int i = 0; data?.slots != null && i < data.slots.Length && i < memory.slots.Length; i++)
                {
                    var keys = data.slots[i]?.fresh;
                    if (keys == null) continue;
                    foreach (string key in keys)
                        if (!string.IsNullOrEmpty(key) && !memory.slots[i].Contains(key)) memory.slots[i].Add(key);
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Freischaltungen] Merkzettel nicht lesbar, nichts gilt als neu: {e.Message}");
            }
            return memory;
        }

        /// <summary>
        /// Test runs in the editor neither read nor write the player's save folder: while the autosave is suspended the
        /// memory lives in RAM only, unless a test pointed the saves at its own folder.
        /// </summary>
        private static bool InMemoryOnly =>
            Core.ExpeditionCrew.AutosaveSuspended && string.IsNullOrEmpty(SaveSlots.FolderOverride);

        private void Save()
        {
            if (visiting || InMemoryOnly) return;
            try
            {
                var data = new Data { slots = new SlotData[slots.Length] };
                for (int i = 0; i < slots.Length; i++) data.slots[i] = new SlotData { fresh = slots[i].ToArray() };
                string path = FilePath;
                Directory.CreateDirectory(Path.GetDirectoryName(path) ?? ".");
                string temp = path + ".tmp";
                File.WriteAllText(temp, JsonUtility.ToJson(data, true));
                if (File.Exists(path)) File.Delete(path);
                File.Move(temp, path);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Freischaltungen] Merkzettel nicht geschrieben: {e.Message}");
            }
        }
    }
}
