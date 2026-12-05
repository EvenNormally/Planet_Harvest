using System.Collections.Generic;
using PlanetHarvest.Mining;

namespace PlanetHarvest.Player
{
    public enum HotbarKind { Tool, Scanner, Building, BuildTool, Consumable, Pin, Empty }

    /// <summary>
    /// One hotbar tile: a hand tool, the residue scanner, the build plan (<see cref="HotbarKind.BuildTool"/>, key 7), a
    /// consumable, a pin of a build entry or an empty slot (never a material). <see cref="HotbarKind.Building"/> tiles
    /// belong to the old packed rule and are no longer produced (<see cref="Hotbar.ComposeFixed"/>).
    /// </summary>
    public readonly struct HotbarEntry
    {
        public readonly HotbarKind Kind;
        public readonly MiningTool Tool;
        public readonly BuildChoice Building;
        /// <summary>Consumable tiles: which item and how many are left (shown on the tile).</summary>
        public readonly ConsumableKind Consumable;
        public readonly int Count;
        /// <summary>Pin tiles: id of the build entry the player put on this slot (building catalogue or construction kit).</summary>
        public readonly string Pin;

        private HotbarEntry(HotbarKind kind, MiningTool tool, BuildChoice building, ConsumableKind consumable = default, int count = 0,
            string pin = null)
        {
            Kind = kind;
            Tool = tool;
            Building = building;
            Consumable = consumable;
            Count = count;
            Pin = pin;
        }

        public static HotbarEntry ForTool(MiningTool tool) => new HotbarEntry(HotbarKind.Tool, tool, BuildChoice.None);
        public static HotbarEntry BuildTool => new HotbarEntry(HotbarKind.BuildTool, MiningTool.Pick, BuildChoice.None);
        public static HotbarEntry Scanner => new HotbarEntry(HotbarKind.Scanner, MiningTool.Pick, BuildChoice.None);
        public static HotbarEntry ForBuilding(BuildChoice building) => new HotbarEntry(HotbarKind.Building, MiningTool.Pick, building);
        public static HotbarEntry ForConsumable(ConsumableKind kind, int count) =>
            new HotbarEntry(HotbarKind.Consumable, MiningTool.Pick, BuildChoice.None, kind, count);
        /// <summary>Personal shortcut to one build entry (see <see cref="HotbarPins"/>).</summary>
        public static HotbarEntry ForPin(string id) => new HotbarEntry(HotbarKind.Pin, MiningTool.Pick, BuildChoice.None, pin: id);
        /// <summary>A slot without a tile (fixed slots, see <see cref="Hotbar.ComposeFixed"/>).</summary>
        public static HotbarEntry Empty => new HotbarEntry(HotbarKind.Empty, MiningTool.Pick, BuildChoice.None);

        /// <summary>Same tile (the count of a consumable does not matter, see <see cref="SameCount"/>).</summary>
        public bool Same(HotbarEntry other) => Kind == other.Kind && Tool == other.Tool && Building == other.Building &&
            Consumable == other.Consumable && string.Equals(Pin, other.Pin, System.StringComparison.Ordinal);

        public bool SameCount(HotbarEntry other) => Same(other) && Count == other.Count;
    }

    /// <summary>
    /// Hotbar contents (pure rule, ENTSCHEIDUNGEN.md #174, replaces the packed rule of #46, #87 and #120): ten fixed
    /// slots, keys 1–9 and 0 (<see cref="ComposeFixed"/>). Tools from slot 1, the build plan always on key 7, the
    /// player's own pins (<see cref="HotbarPins"/>), consumables and the scanner on free slots; buildings never get a tile
    /// by themselves.
    /// </summary>
    public static class Hotbar
    {
        public const int MaxSlots = 10;
        /// <summary>
        /// Tool tiles at most (B-07, ENTSCHEIDUNGEN.md #120): the active tool plus the strongest other owned tools, in
        /// tier order. Every owned tool stays selectable in the inventory.
        /// </summary>
        public const int MaxToolSlots = 6;
        /// <summary>Slot of the build plan (key 7): fixed from the first frame of a new game, never assignable.</summary>
        public const int BuildPlanSlot = 6;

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

        /// <summary>Number of tool tiles: they occupy the slots 0 … count − 1.</summary>
        public static int ToolTiles(MiningTools tools)
        {
            int count = 0;
            for (int i = 0; tools != null && i < MiningTools.Count; i++)
                if (ShowsTool(tools, (MiningTool)i)) count++;
            return count;
        }

        /// <summary>
        /// Hotbar with fixed slots (ENTSCHEIDUNGEN.md #174, replaces the packed rule of #87 and #120). Always exactly
        /// <see cref="MaxSlots"/> entries:
        /// <list type="bullet">
        /// <item>tool tiles in tier order from slot 0 (at most <see cref="MaxToolSlots"/>),</item>
        /// <item>slot <see cref="BuildPlanSlot"/> is the build plan from the start,</item>
        /// <item>the player's pins on their stored slots, unless a tool tile sits there (the pin stays stored),</item>
        /// <item>consumables in stock and then the scanner on the first free slot in the order 7, 8, 9, 5, 4, 3, 2, 1, 0;
        /// without a free slot the entry is left out,</item>
        /// <item>every other slot is <see cref="HotbarEntry.Empty"/>.</item>
        /// </list>
        /// Buildings, masts and robots never get a tile by themselves.
        /// </summary>
        public static void ComposeFixed(MiningTools tools, Consumables consumables, bool scanner, HotbarPins pins,
            List<HotbarEntry> into)
        {
            into.Clear();
            for (int i = 0; i < MaxSlots; i++) into.Add(HotbarEntry.Empty);
            int toolTiles = 0;
            for (int i = 0; tools != null && i < MiningTools.Count; i++)
                if (ShowsTool(tools, (MiningTool)i)) into[toolTiles++] = HotbarEntry.ForTool((MiningTool)i);
            into[BuildPlanSlot] = HotbarEntry.BuildTool;
            for (int i = toolTiles; pins != null && i < MaxSlots; i++)
            {
                if (i == BuildPlanSlot) continue;
                string id = pins.Get(i);
                if (id != null) into[i] = HotbarEntry.ForPin(id);
            }
            for (int i = 0; consumables != null && i < Consumables.KindCount; i++)
                if (consumables.Has((ConsumableKind)i))
                    PutAutomatic(into, HotbarEntry.ForConsumable((ConsumableKind)i, consumables.Count((ConsumableKind)i)));
            if (scanner) PutAutomatic(into, HotbarEntry.Scanner);
        }

        /// <summary>Automatic tiles look for room behind the build plan first, then towards the tools.</summary>
        private static void PutAutomatic(List<HotbarEntry> into, HotbarEntry entry)
        {
            for (int i = BuildPlanSlot + 1; i < MaxSlots; i++)
                if (into[i].Kind == HotbarKind.Empty) { into[i] = entry; return; }
            for (int i = BuildPlanSlot - 1; i >= 0; i--)
                if (into[i].Kind == HotbarKind.Empty) { into[i] = entry; return; }
        }
    }
}
