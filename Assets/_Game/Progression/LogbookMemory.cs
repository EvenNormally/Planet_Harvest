using System;
using PlanetHarvest.Core;

namespace PlanetHarvest.Progression
{
    /// <summary>What one expedition has seen and a save game does not know.</summary>
    [Serializable]
    public sealed class LogbookPage
    {
        /// <summary>Visited biomes (bit = <see cref="Planets.SurfaceBiome"/>) and explained ore signs (bit = material).</summary>
        public int biomes, signs;
        /// <summary>Deepest layer reached (<see cref="Planets.Stratum"/>), 0 = none yet.</summary>
        public int layer;
        /// <summary>Building types that ever stood (bit = <see cref="Buildings.BuildingKind"/>).</summary>
        public int built;
        /// <summary>The pinned goal (<see cref="GoalKey"/>), empty = none, and how many of it stood when it was pinned.</summary>
        public string goal = string.Empty;
        public int goalBase;

        internal LogbookPage Copy() => (LogbookPage)MemberwiseClone();

        internal void Clear()
        {
            biomes = signs = layer = built = goalBase = 0;
            goal = string.Empty;
        }
    }

    /// <summary>
    /// The logbook's memory on this machine, one page per save slot (<c>logbook.json</c> beside the saves). Solo and host
    /// write the page of their slot; a guest gets an empty page for the session, because the world belongs to the host.
    /// </summary>
    public sealed class LogbookMemory
    {
        public const string FileName = "logbook.json";
        public const int Version = 1;

        [Serializable]
        private sealed class Data
        {
            public int version = Version;
            public LogbookPage[] pages;
        }

        private static LogbookMemory current;
        private static string folderSeen;

        /// <summary>The memory of the current save folder; compared by reference, so reading it every frame allocates nothing.</summary>
        public static LogbookMemory Current
        {
            get
            {
                string folder = SaveSlots.FolderOverride;
                if (current == null || !ReferenceEquals(folder, folderSeen))
                {
                    if (current == null || folder != folderSeen) current = Load();
                    folderSeen = folder;
                }
                return current;
            }
        }

        public static void Reset() => current = null;

        private readonly LogbookPage[] pages = new LogbookPage[SaveSlots.Count];
        private int slot = -1;

        /// <summary>The page of the running expedition. Change it, then call <see cref="Save"/>.</summary>
        public LogbookPage Page { get; private set; } = new LogbookPage();

        private LogbookMemory()
        {
            for (int i = 0; i < pages.Length; i++) pages[i] = new LogbookPage();
        }

        /// <summary>
        /// Turns to the page of the expedition that was just loaded. <paramref name="guest"/>: an empty page that is never
        /// written; <paramref name="untouched"/>: a new expedition, its page starts empty.
        /// </summary>
        public void Open(int saveSlot, bool guest, bool untouched)
        {
            slot = guest || (uint)saveSlot >= (uint)pages.Length ? -1 : saveSlot;
            Page = slot < 0 ? new LogbookPage() : pages[slot];
            if (untouched) Page.Clear();
        }

        /// <summary>A copy of a slot's page (tests).</summary>
        public LogbookPage PageOf(int saveSlot) => pages[saveSlot].Copy();

        /// <summary>Writes the pages; a guest's page stays in memory.</summary>
        public void Save()
        {
            if (slot >= 0) LocalFile.Write(FileName, new Data { pages = pages });
        }

        private static LogbookMemory Load()
        {
            var memory = new LogbookMemory();
            var data = LocalFile.Read<Data>(FileName);
            for (int i = 0; data?.pages != null && i < data.pages.Length && i < memory.pages.Length; i++)
            {
                if (data.pages[i] == null) continue;
                memory.pages[i] = data.pages[i];
                memory.pages[i].goal ??= string.Empty;
            }
            return memory;
        }
    }
}
