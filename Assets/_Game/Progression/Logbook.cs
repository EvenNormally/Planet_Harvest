using System;
using System.Collections.Generic;
using PlanetHarvest.Buildings;

namespace PlanetHarvest.Progression
{
    public enum LogPage { World = 0, Finds = 1, Gear = 2, Chronicle = 3, Deeds = 4 }

    /// <summary>The groups a page is divided into; each one counts "x of y".</summary>
    public enum LogSection { Biomes, Layers, Ores, SeaFinds, Tools, Vehicles, Buildings, Stages, Deeds }

    /// <summary>What the logbook counts, read from the game by its screen.</summary>
    public struct LogbookFacts
    {
        /// <summary>Visited biomes and ever built buildings as bits, the deepest layer as <see cref="Planets.Stratum"/>.</summary>
        public int BiomeMask, BuiltMask, Layer;
        public int Ores, OreCount;
        public int Sites, SiteCount;
        public int Finds, FindCount;
        public int Tools, ToolCount, Vehicles, VehicleCount;
        public int Stages, StageCount;
        public int Deeds;
    }

    /// <summary>All ruins of one kind in one city (or the wilderness): they share a line of the logbook and its story.</summary>
    public struct RuinRow
    {
        public int Group;
        public string Model;
        public int Done, All;
    }

    /// <summary>
    /// Pure rules of the logbook: what belongs to which page and how much of it is found. Everything is derived from the
    /// state of the game and from the page of <see cref="LogbookMemory"/>; the logbook itself pays and changes nothing.
    /// </summary>
    public static class Logbook
    {
        public const int PageCount = 5;
        /// <summary>The layers below the topsoil that one can reach (sediment, basalt, deep rock, core shell).</summary>
        public const int FirstLayer = (int)Planets.Stratum.Sediment, LastLayer = (int)Planets.Stratum.CoreShell, LayerCount = LastLayer - FirstLayer + 1;

        /// <summary>Building types the logbook lists: everything that works; furniture is a matter of taste.</summary>
        public static readonly int BuildingMask = FindBuildings();

        private static int FindBuildings()
        {
            int mask = 0;
            var entries = BuildingCatalog.Entries;
            for (int i = 0; i < entries.Count; i++)
                if (entries[i].Offered && entries[i].Kind != BuildingKind.None && entries[i].Kind < BuildingKind.Bench) mask |= 1 << (int)entries[i].Kind;
            return mask;
        }

        public static int Bits(int mask)
        {
            int count = 0;
            for (uint rest = (uint)mask; rest != 0; rest &= rest - 1) count++;
            return count;
        }

        /// <summary>Layers reached below the topsoil.</summary>
        public static int Layers(int deepest) => Math.Max(0, Math.Min(LayerCount, deepest - FirstLayer + 1));

        public static int Count(LogSection section, in LogbookFacts facts, out int total)
        {
            switch (section)
            {
                case LogSection.Biomes: total = Planets.SurfaceBiomes.Count; return Bits(facts.BiomeMask & (1 << total) - 1);
                case LogSection.Layers: total = LayerCount; return Layers(facts.Layer);
                case LogSection.Ores: total = facts.OreCount; return facts.Ores;
                case LogSection.SeaFinds: total = facts.FindCount; return facts.Finds;
                case LogSection.Tools: total = facts.ToolCount; return facts.Tools;
                case LogSection.Vehicles: total = facts.VehicleCount; return facts.Vehicles;
                case LogSection.Buildings: total = Bits(BuildingMask); return Bits(facts.BuiltMask & BuildingMask);
                case LogSection.Stages: total = facts.StageCount; return facts.Stages;
                default: total = Achievements.Count; return facts.Deeds;
            }
        }

        /// <summary>"x of y" of a whole page.</summary>
        public static int Count(LogPage page, in LogbookFacts facts, out int total)
        {
            int done, all;
            switch (page)
            {
                case LogPage.World:
                    done = Count(LogSection.Biomes, facts, out total);
                    done += Count(LogSection.Layers, facts, out all);
                    total += all;
                    done += Count(LogSection.Ores, facts, out all);
                    total += all;
                    return done;
                case LogPage.Finds:
                    done = facts.Sites + Count(LogSection.SeaFinds, facts, out total);
                    total += facts.SiteCount;
                    return done;
                case LogPage.Gear:
                    done = Count(LogSection.Tools, facts, out total);
                    done += Count(LogSection.Vehicles, facts, out all);
                    total += all;
                    done += Count(LogSection.Buildings, facts, out all);
                    total += all;
                    return done;
                case LogPage.Chronicle: return Count(LogSection.Stages, facts, out total);
                default: return Count(LogSection.Deeds, facts, out total);
            }
        }

        /// <summary>The ruins of a world as lines, by group and in the order of the baked list.</summary>
        public static void Ruins(ExcavationSites digs, List<RuinRow> into)
        {
            into.Clear();
            if (digs == null) return;
            for (int g = 0; g < digs.GroupCount; g++)
            {
                string group = digs.GroupName(g);
                int first = into.Count;
                for (int i = 0; i < digs.Count; i++)
                {
                    int site = digs.IdAt(i);
                    if (digs.GroupOf(site) != group) continue;
                    string model = digs.ModelOf(site);
                    int at = first;
                    while (at < into.Count && into[at].Model != model) at++;
                    var row = at < into.Count ? into[at] : new RuinRow { Group = g, Model = model };
                    row.All++;
                    if (digs.IsDone(site)) row.Done++;
                    if (at < into.Count) into[at] = row;
                    else into.Add(row);
                }
            }
        }
    }
}
