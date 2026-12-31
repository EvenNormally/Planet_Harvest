using System;
using PlanetHarvest.Core;

namespace PlanetHarvest.Progression
{
    /// <summary>The chronicle of one expedition: play time at which each stage was fired, and what the crew did for fun.</summary>
    [Serializable]
    public sealed class RecordPage
    {
        /// <summary>Play time in seconds when stage n + 1 was done, 0 = not done or not seen.</summary>
        public float[] stages = new float[RecordMemory.Stages];
        /// <summary>Play time at the finale, 0 = not reached.</summary>
        public float finale;
        public int highFives, tableWins;

        /// <summary>Seconds a stage took, -1 when its end or the end before it is not known.</summary>
        public float Took(int stage)
        {
            if (stage < 0 || stage >= stages.Length || stages[stage] <= 0) return -1;
            if (stage == 0) return stages[0];
            return stages[stage - 1] <= 0 ? -1 : Math.Max(0, stages[stage] - stages[stage - 1]);
        }

        internal void Clear()
        {
            Array.Clear(stages, 0, stages.Length);
            finale = 0;
            highFives = tableWins = 0;
        }
    }

    /// <summary>
    /// Times of the expeditions on this machine (<c>records.json</c> beside the saves): one page per save slot and the best
    /// times over all of them. A display only, never saved with a game and never sent; a guest keeps a page for the session.
    /// </summary>
    public sealed class RecordMemory
    {
        public const string FileName = "records.json";
        public const int Version = 1;
        /// <summary>Stages a page has room for.</summary>
        public const int Stages = 12;

        [Serializable]
        private sealed class Data
        {
            public int version = Version;
            public RecordPage[] pages;
            public float[] best;
            public float bestFinale;
        }

        private static RecordMemory current;
        private static string folderSeen;

        public static RecordMemory Current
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

        private readonly RecordPage[] pages = new RecordPage[SaveSlots.Count];
        private readonly float[] best = new float[Stages];
        private int slot = -1;

        public RecordPage Page { get; private set; } = new RecordPage();
        /// <summary>Shortest play time to the finale so far, 0 = none.</summary>
        public float BestFinale { get; private set; }
        /// <summary>Shortest time a stage took so far, 0 = none.</summary>
        public float Best(int stage) => (uint)stage < Stages ? best[stage] : 0;

        private RecordMemory()
        {
            for (int i = 0; i < pages.Length; i++) pages[i] = new RecordPage();
        }

        /// <summary>
        /// Turns to the page of the loaded expedition. Times behind the <paramref name="completed"/> stages belong to a later
        /// state than the one loaded and are forgotten.
        /// </summary>
        public void Open(int saveSlot, bool guest, bool untouched, int completed, bool finaleDone)
        {
            slot = guest || (uint)saveSlot >= (uint)pages.Length ? -1 : saveSlot;
            Page = slot < 0 ? new RecordPage() : pages[slot];
            if (untouched) Page.Clear();
            for (int i = Math.Max(0, completed); i < Stages; i++) Page.stages[i] = 0;
            if (!finaleDone) Page.finale = 0;
        }

        /// <summary>
        /// A stage was fired just now. <paramref name="counts"/>: the time may become a best time (not in a game with
        /// developer help).
        /// </summary>
        public void StageDone(int completed, double seconds, bool counts)
        {
            int stage = completed - 1;
            if ((uint)stage >= Stages) return;
            Page.stages[stage] = Math.Max(1, (float)seconds);
            float took = Page.Took(stage);
            if (counts && slot >= 0 && took > 0 && (best[stage] <= 0 || took < best[stage])) best[stage] = took;
            Save();
        }

        public void FinaleReached(double seconds, bool counts)
        {
            if (Page.finale > 0) return;
            Page.finale = Math.Max(1, (float)seconds);
            if (counts && slot >= 0 && (BestFinale <= 0 || Page.finale < BestFinale)) BestFinale = Page.finale;
            Save();
        }

        public void Count(int highFives, int tableWins)
        {
            if (highFives <= 0 && tableWins <= 0) return;
            Page.highFives += Math.Max(0, highFives);
            Page.tableWins += Math.Max(0, tableWins);
            Save();
        }

        private void Save()
        {
            if (slot >= 0) LocalFile.Write(FileName, new Data { pages = pages, best = best, bestFinale = BestFinale });
        }

        private static RecordMemory Load()
        {
            var memory = new RecordMemory();
            var data = LocalFile.Read<Data>(FileName);
            if (data == null) return memory;
            for (int i = 0; data.pages != null && i < data.pages.Length && i < memory.pages.Length; i++)
            {
                var page = data.pages[i];
                if (page == null) continue;
                if (page.stages == null || page.stages.Length != Stages)
                {
                    var room = new float[Stages];
                    if (page.stages != null) Array.Copy(page.stages, room, Math.Min(Stages, page.stages.Length));
                    page.stages = room;
                }
                memory.pages[i] = page;
            }
            for (int i = 0; data.best != null && i < data.best.Length && i < Stages; i++) memory.best[i] = Math.Max(0, data.best[i]);
            memory.BestFinale = Math.Max(0, data.bestFinale);
            return memory;
        }
    }
}
