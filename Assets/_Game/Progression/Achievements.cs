using System;
using System.Collections.Generic;

namespace PlanetHarvest.Progression
{
    /// <summary>
    /// Achievements of a player. The numbers are the file format of <see cref="AchievementMemory"/> and later the names on
    /// Steam: append only, never renumber.
    /// </summary>
    public enum AchievementId
    {
        FirstShot = 0,
        FirstTool = 1,
        Cubic1000 = 2,
        FirstChain = 3,
        FirstRuin = 4,
        ThreeBiomes = 5,
        FirstEbb = 6,
        FirstRobot = 7,
        FirstVehicle = 8,
        Hardness3 = 9,
        Cubic10000 = 10,
        FirstSeaFind = 11,
        Basalt = 12,
        FirstCity = 13,
        Hardness5 = 14,
        Million = 15,
        DrySea = 16,
        AllSeaFinds = 17,
        AllBiomes = 18,
        LastStage = 19,
        Leviathan = 20,
        AllCities = 21,
        AllSites = 22,
        Quarter = 23,
        Half = 24,
        NinetyPercent = 25,
        Finale = 26,
        HighFive = 27,
        TableWin = 28,
        MinigameBest = 29,
        ShotOfFour = 30
    }

    /// <summary>What the achievements read of the game, filled by the HUD side from live state.</summary>
    public struct AchievementFacts
    {
        public int Contracts, StageCount;
        public long Removed;
        public double Mined;
        public bool FinaleDone;
        /// <summary>A tool beside the pick is owned, and the hardest rock an owned tool cuts.</summary>
        public bool SecondTool;
        public int Hardness;
        /// <summary>A beam chain has delivered; a robot stands; vehicles owned.</summary>
        public bool ChainDelivered, Robot, Vehicle, Leviathan;
        public int Biomes, BiomeCount;
        /// <summary>Deepest layer reached (<see cref="Planets.Stratum"/>).</summary>
        public int Layer;
        public int Sites, SiteCount, Cities, CityCount, Finds, FindCount;
        /// <summary>Counted since the game was started: hands clapped, tables won, own best scores beaten.</summary>
        public int HighFives, TableWins, BestScores;
        /// <summary>A shot flies while four stand together.</summary>
        public bool ShotOfFour;
    }

    /// <summary>
    /// Pure rules of the achievements: which are reached in a state of the game. They are read from the state, not from
    /// events, so a loaded game knows them at once and grants what it already holds without a message.
    /// </summary>
    public static class Achievements
    {
        public const int Count = 31;

        public static string TitleKey(AchievementId id) => TitleKeys[(int)id];
        public static string AboutKey(AchievementId id) => AboutKeys[(int)id];

        private static readonly string[] TitleKeys = Build("deed.");
        private static readonly string[] AboutKeys = Build("deed.about.");

        private static string[] Build(string head)
        {
            var keys = new string[Count];
            for (int i = 0; i < Count; i++) keys[i] = head + (AchievementId)i;
            return keys;
        }

        public static bool Reached(AchievementId id, in AchievementFacts f)
        {
            switch (id)
            {
                case AchievementId.FirstShot: return f.Contracts >= StageGate.Landing;
                case AchievementId.FirstTool: return f.SecondTool;
                case AchievementId.Cubic1000: return f.Removed >= 1000;
                case AchievementId.FirstChain: return f.ChainDelivered;
                case AchievementId.FirstRuin: return f.Sites > 0;
                case AchievementId.ThreeBiomes: return f.Biomes >= 3;
                case AchievementId.FirstEbb: return f.Contracts >= StageGate.FirstEbb;
                case AchievementId.FirstRobot: return f.Robot;
                case AchievementId.FirstVehicle: return f.Vehicle;
                case AchievementId.Hardness3: return f.Hardness >= 3;
                case AchievementId.Cubic10000: return f.Removed >= 10000;
                case AchievementId.FirstSeaFind: return f.Finds > 0;
                case AchievementId.Basalt: return f.Layer >= (int)Planets.Stratum.Basalt;
                case AchievementId.FirstCity: return f.Cities > 0;
                case AchievementId.Hardness5: return f.Hardness >= 5;
                case AchievementId.Million: return f.Removed >= 1000000;
                case AchievementId.DrySea: return f.Contracts >= StageGate.DrySea;
                case AchievementId.AllSeaFinds: return All(f.Finds, f.FindCount);
                case AchievementId.AllBiomes: return All(f.Biomes, f.BiomeCount);
                case AchievementId.LastStage: return All(f.Contracts, f.StageCount);
                case AchievementId.Leviathan: return f.Leviathan;
                case AchievementId.AllCities: return All(f.Cities, f.CityCount);
                case AchievementId.AllSites: return All(f.Sites, f.SiteCount);
                case AchievementId.Quarter: return f.Mined >= .25;
                case AchievementId.Half: return f.Mined >= .5;
                case AchievementId.NinetyPercent: return f.Mined >= .9;
                case AchievementId.Finale: return f.FinaleDone;
                case AchievementId.HighFive: return f.HighFives > 0;
                case AchievementId.TableWin: return f.TableWins > 0;
                case AchievementId.MinigameBest: return f.BestScores > 0;
                case AchievementId.ShotOfFour: return f.ShotOfFour;
                default: return false;
            }
        }

        /// <summary>Reached achievements as bits (bit = number of the achievement).</summary>
        public static int Mask(in AchievementFacts facts)
        {
            int mask = 0;
            for (int i = 0; i < Count; i++) if (Reached((AchievementId)i, facts)) mask |= 1 << i;
            return mask;
        }

        private static bool All(int done, int all) => all > 0 && done >= all;
    }

    /// <summary>
    /// Decides which achievements are granted loudly, silently or not at all (pure). The first look at a loaded world
    /// takes over what it holds without a message. A guest did not dig what the host's world already holds when it joins:
    /// that is only noted, not granted; what happens from then on counts for the guest too. In a game with developer help
    /// nothing counts.
    /// </summary>
    public sealed class AchievementWatch
    {
        private readonly Queue<AchievementId> news = new Queue<AchievementId>();
        private bool started;
        private int ignored;

        /// <summary>A world was loaded or joined.</summary>
        public void Begin()
        {
            started = false;
            ignored = 0;
            news.Clear();
        }

        /// <summary>Returns the achievements to add to <paramref name="earned"/> (bits).</summary>
        public int Look(in AchievementFacts facts, int earned, bool guest, bool tainted)
        {
            if (tainted) { news.Clear(); return 0; }
            int reached = Achievements.Mask(facts);
            bool first = !started;
            started = true;
            if (first && guest) ignored = reached;
            int fresh = reached & ~earned & ~ignored;
            if (!first)
                for (int i = 0; i < Achievements.Count; i++)
                    if ((fresh & 1 << i) != 0) news.Enqueue((AchievementId)i);
            return fresh;
        }

        public int Waiting => news.Count;

        /// <summary>The next achievement to tell, one at a time.</summary>
        public bool TryNext(out AchievementId id)
        {
            id = default;
            if (news.Count == 0) return false;
            id = news.Dequeue();
            return true;
        }
    }
}
