using System;
using System.IO;
using PlanetHarvest.Core;
using UnityEngine;

namespace PlanetHarvest.Progression
{
    /// <summary>
    /// What the tutorial remembers on this machine: whether its hints show at all, and per save slot the marks of steps
    /// that leave no trace in the game (<see cref="TutorialSeen"/>). A small file next to the saves, like the character
    /// profile: not part of a save game, never sent, and losing it only brings a few hints back.
    /// </summary>
    public sealed class TutorialMemory
    {
        public const string FileName = "tutorial.json";
        public const int Version = 1;

        [Serializable]
        private sealed class Data
        {
            public int version = Version;
            public bool tips = true;
            public int[] seen;
            public bool guestPlanet;
        }

        private static TutorialMemory current;
        private static string folderSeen;

        /// <summary>
        /// The memory of the current save folder (tests switch the folder, then this reads the other file). Read every
        /// frame by the HUD: the folder is compared by reference, so nothing is allocated while it stays the same.
        /// </summary>
        public static TutorialMemory Current
        {
            get
            {
                string folder = SaveSlots.FolderOverride;
                if (current == null || !ReferenceEquals(folder, folderSeen))
                {
                    if (current == null || folder != folderSeen) current = Load(FilePath);
                    folderSeen = folder;
                }
                return current;
            }
        }

        public static string FilePath => Path.Combine(SaveSlots.Folder, FileName);
        public static void Reset() => current = null;

        private readonly int[] seen = new int[SaveSlots.Count];

        /// <summary>The next-step card shows the tutorial; off leaves only what the game cannot do without.</summary>
        public bool Tips { get; private set; } = true;

        /// <summary>
        /// This player saw the planet from the cupola as a guest. A guest has no slot of their own here and keeps every other
        /// mark for the session only, but nobody needs that first look twice.
        /// </summary>
        public bool GuestPlanet { get; private set; }

        public void RememberGuestPlanet()
        {
            if (GuestPlanet) return;
            GuestPlanet = true;
            Save();
        }

        public TutorialSeen Seen(int slot) => (uint)slot < SaveSlots.Count ? (TutorialSeen)seen[slot] : TutorialSeen.None;

        public void SetTips(bool on)
        {
            if (Tips == on) return;
            Tips = on;
            Save();
        }

        /// <summary>Stores the marks of a slot; writes only when they changed.</summary>
        public void Remember(int slot, TutorialSeen marks)
        {
            if ((uint)slot >= SaveSlots.Count || seen[slot] == (int)marks) return;
            seen[slot] = (int)marks;
            Save();
        }

        private static TutorialMemory Load(string path)
        {
            var memory = new TutorialMemory();
            try
            {
                if (!File.Exists(path)) return memory;
                var data = JsonUtility.FromJson<Data>(File.ReadAllText(path));
                if (data == null) return memory;
                memory.Tips = data.tips;
                memory.GuestPlanet = data.guestPlanet;
                for (int i = 0; data.seen != null && i < data.seen.Length && i < memory.seen.Length; i++) memory.seen[i] = data.seen[i];
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Anleitung] Merkzettel nicht lesbar, alle Hinweise zeigen wieder: {e.Message}");
            }
            return memory;
        }

        /// <summary>
        /// Test runs in the editor must not write into the player's save folder: while the autosave is suspended the memory
        /// lives in RAM only, unless a test pointed the saves at its own folder.
        /// </summary>
        private static bool WritesSuspended =>
            Core.ExpeditionCrew.AutosaveSuspended && string.IsNullOrEmpty(SaveSlots.FolderOverride);

        private void Save()
        {
            if (WritesSuspended) return;
            try
            {
                string path = FilePath;
                Directory.CreateDirectory(Path.GetDirectoryName(path) ?? ".");
                string temp = path + ".tmp";
                File.WriteAllText(temp, JsonUtility.ToJson(new Data { tips = Tips, seen = (int[])seen.Clone(), guestPlanet = GuestPlanet }, true));
                if (File.Exists(path)) File.Delete(path);
                File.Move(temp, path);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Anleitung] Merkzettel nicht geschrieben: {e.Message}");
            }
        }
    }
}
