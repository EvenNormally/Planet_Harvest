using System.Collections.Generic;
using PlanetHarvest.Mining;

namespace PlanetHarvest.Player
{
    public enum HotbarKind { Tool, Scanner, Building }

    /// <summary>One hotbar tile: a hand tool, the residue scanner or a placeable building (never a material).</summary>
    public readonly struct HotbarEntry
    {
        public readonly HotbarKind Kind;
        public readonly MiningTool Tool;
        public readonly BuildChoice Building;

        private HotbarEntry(HotbarKind kind, MiningTool tool, BuildChoice building)
        {
            Kind = kind;
            Tool = tool;
            Building = building;
        }

        public static HotbarEntry ForTool(MiningTool tool) => new HotbarEntry(HotbarKind.Tool, tool, BuildChoice.None);
        public static HotbarEntry Scanner => new HotbarEntry(HotbarKind.Scanner, MiningTool.Pick, BuildChoice.None);
        public static HotbarEntry ForBuilding(BuildChoice building) => new HotbarEntry(HotbarKind.Building, MiningTool.Pick, building);

        public bool Same(HotbarEntry other) => Kind == other.Kind && Tool == other.Tool && Building == other.Building;
    }

    /// <summary>
    /// Hotbar contents (pure rule, see ENTSCHEIDUNGEN.md #46): every owned hand tool in tier order, then the residue
    /// scanner once it is unlocked, then the placeable buildings that are unlocked (collector hopper/tractor mast,
    /// drill robot). Locked entries are left out, so the bar never shows gaps. At most <see cref="MaxSlots"/> tiles,
    /// keys 1–9.
    /// </summary>
    public static class Hotbar
    {
        public const int MaxSlots = 9;

        public static void Compose(MiningTools tools, bool scanner, bool beam, bool robot, List<HotbarEntry> into)
        {
            into.Clear();
            for (int i = 0; i < MiningTools.Count; i++)
                if (tools.Owns((MiningTool)i)) into.Add(HotbarEntry.ForTool((MiningTool)i));
            if (scanner) into.Add(HotbarEntry.Scanner);
            if (beam) into.Add(HotbarEntry.ForBuilding(BuildChoice.Beam));
            if (robot) into.Add(HotbarEntry.ForBuilding(BuildChoice.Robot));
            if (into.Count > MaxSlots) into.RemoveRange(MaxSlots, into.Count - MaxSlots);
        }
    }
}
