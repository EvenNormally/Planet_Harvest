using System;
using PlanetHarvest.Core;

namespace PlanetHarvest.Progression
{
    /// <summary>
    /// The achievements and best scores of the player at this machine (<c>achievements.json</c> beside the saves): they
    /// belong to the profile, not to an expedition, and a guest earns them too. Never sent.
    /// </summary>
    public sealed class AchievementMemory
    {
        public const string FileName = "achievements.json";
        public const int Version = 1;

        [Serializable]
        private sealed class Data
        {
            public int version = Version;
            /// <summary>Numbers of the earned achievements, in the order they came.</summary>
            public int[] earned;
            public int bestScrapball, bestSorter;
        }

        private static AchievementMemory current;
        private static string folderSeen;

        public static AchievementMemory Current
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

        private int[] order = Array.Empty<int>();

        /// <summary>Earned achievements as bits.</summary>
        public int Earned { get; private set; }
        public int EarnedCount => order.Length;
        /// <summary>Changes with every grant (lists compare it).</summary>
        public int Revision { get; private set; }
        public int BestScrapball { get; private set; }
        public int BestSorter { get; private set; }

        public bool Has(AchievementId id) => (Earned & 1 << (int)id) != 0;

        /// <summary>Adds achievements (bits); writes only when something is new.</summary>
        public void Grant(int mask)
        {
            int fresh = mask & ~Earned;
            if (fresh == 0) return;
            Take(fresh);
            Save();
        }

        /// <summary>
        /// A round of a minigame ended. True when it beat an own score from before; the first score only sets the mark.
        /// </summary>
        public bool Score(bool scrapball, int score)
        {
            int before = scrapball ? BestScrapball : BestSorter;
            if (score <= before) return false;
            if (scrapball) BestScrapball = score;
            else BestSorter = score;
            Save();
            return before > 0;
        }

        private void Take(int mask)
        {
            int count = order.Length;
            for (int i = 0; i < Achievements.Count; i++) if ((mask & 1 << i) != 0) count++;
            var next = new int[count];
            Array.Copy(order, next, order.Length);
            int at = order.Length;
            for (int i = 0; i < Achievements.Count; i++) if ((mask & 1 << i) != 0) next[at++] = i;
            order = next;
            Earned |= mask;
            Revision++;
        }

        private void Save() => LocalFile.Write(FileName, new Data { earned = order, bestScrapball = BestScrapball, bestSorter = BestSorter });

        private static AchievementMemory Load()
        {
            var memory = new AchievementMemory();
            var data = LocalFile.Read<Data>(FileName);
            if (data == null) return memory;
            for (int i = 0; data.earned != null && i < data.earned.Length; i++)
                if ((uint)data.earned[i] < Achievements.Count && !memory.Has((AchievementId)data.earned[i])) memory.Take(1 << data.earned[i]);
            memory.BestScrapball = Math.Max(0, data.bestScrapball);
            memory.BestSorter = Math.Max(0, data.bestSorter);
            return memory;
        }
    }
}
