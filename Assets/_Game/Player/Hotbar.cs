using System.Collections.Generic;
using PlanetHarvest.Mining;

namespace PlanetHarvest.Player
{
    public enum HotbarKind { Tool, Scanner, Building, BuildTool, Consumable }

    /// <summary>One hotbar tile: a hand tool, the residue scanner, a placeable building or a consumable (never a material).</summary>
    public readonly struct HotbarEntry
    {
        public readonly HotbarKind Kind;
        public readonly MiningTool Tool;
        public readonly BuildChoice Building;
        /// <summary>Consumable tiles: which item and how many are left (shown on the tile).</summary>
        public readonly ConsumableKind Consumable;
        public readonly int Count;

        private HotbarEntry(HotbarKind kind, MiningTool tool, BuildChoice building, ConsumableKind consumable = default, int count = 0)
        {
            Kind = kind;
            Tool = tool;
            Building = building;
            Consumable = consumable;
            Count = count;
        }

        public static HotbarEntry ForTool(MiningTool tool) => new HotbarEntry(HotbarKind.Tool, tool, BuildChoice.None);
        public static HotbarEntry BuildTool => new HotbarEntry(HotbarKind.BuildTool, MiningTool.Pick, BuildChoice.None);
        public static HotbarEntry Scanner => new HotbarEntry(HotbarKind.Scanner, MiningTool.Pick, BuildChoice.None);
        public static HotbarEntry ForBuilding(BuildChoice building) => new HotbarEntry(HotbarKind.Building, MiningTool.Pick, building);
        public static HotbarEntry ForConsumable(ConsumableKind kind, int count) =>
            new HotbarEntry(HotbarKind.Consumable, MiningTool.Pick, BuildChoice.None, kind, count);

        /// <summary>Same tile (the count of a consumable does not matter, see <see cref="SameCount"/>).</summary>
        public bool Same(HotbarEntry other) => Kind == other.Kind && Tool == other.Tool && Building == other.Building &&
            Consumable == other.Consumable;

        public bool SameCount(HotbarEntry other) => Same(other) && Count == other.Count;
    }

    /// <summary>
    /// Hotbar contents (pure rule, see ENTSCHEIDUNGEN.md #46 and #87): every owned hand tool in tier order, then the
    /// build tool (owned from the start), the residue scanner once it is unlocked, then shortcut tiles for the unlocked
    /// buildings (collector hopper/tractor mast, drill robot). Locked entries are left out, so the bar never shows
    /// gaps. At most <see cref="MaxSlots"/> tiles, keys 1–9 and 0. Consumables in stock (dynamite) follow the build tool;
    /// a full bar drops the last building shortcut instead (it stays reachable through the build tool and J).
    /// </summary>
    public static class Hotbar
    {
        public const int MaxSlots = 10;
        /// <summary>
        /// Tool tiles at most (B-07, ENTSCHEIDUNGEN.md #120): the active tool plus the strongest other owned tools, in
        /// tier order. Every owned tool stays selectable in the inventory.
        /// </summary>
        public const int MaxToolSlots = 6;

        public static void Compose(MiningTools tools, bool scanner, bool beam, bool robot, List<HotbarEntry> into) =>
            Compose(tools, null, scanner, beam, robot, into);

        /// <summary>True if <paramref name="tool"/> gets a hotbar tile (see <see cref="MaxToolSlots"/>).</summary>
        public static bool ShowsTool(MiningTools tools, MiningTool tool)
        {
            if (!tools.Owns(tool)) return false;
            if (tool == tools.Active) return true;
            // Rank among the other owned tools, strongest (highest tier) first; one tile stays for the active tool.
            int stronger = 0;
            for (int i = MiningTools.Count - 1; i > (int)tool; i--)
                if (tools.Owns((MiningTool)i) && (MiningTool)i != tools.Active) stronger++;
            return stronger < MaxToolSlots - 1;
        }

        public static void Compose(MiningTools tools, Consumables consumables, bool scanner, bool beam, bool robot, List<HotbarEntry> into)
        {
            into.Clear();
            for (int i = 0; i < MiningTools.Count; i++)
                if (ShowsTool(tools, (MiningTool)i)) into.Add(HotbarEntry.ForTool((MiningTool)i));
            into.Add(HotbarEntry.BuildTool);
            for (int i = 0; consumables != null && i < Consumables.KindCount; i++)
                if (consumables.Has((ConsumableKind)i))
                    into.Add(HotbarEntry.ForConsumable((ConsumableKind)i, consumables.Count((ConsumableKind)i)));
            if (scanner) into.Add(HotbarEntry.Scanner);
            if (beam) into.Add(HotbarEntry.ForBuilding(BuildChoice.Beam));
            if (robot) into.Add(HotbarEntry.ForBuilding(BuildChoice.Robot));
            if (into.Count > MaxSlots) into.RemoveRange(MaxSlots, into.Count - MaxSlots);
        }
    }
}
