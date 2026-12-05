using System;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;

namespace PlanetHarvest.Buildings
{
    /// <summary>What E at a buffer store did.</summary>
    public enum BufferUse
    {
        /// <summary>Nothing moved (empty backpack and empty store, or full both ways).</summary>
        Nothing = 0,
        /// <summary>Backpack → store.</summary>
        Stored = 1,
        /// <summary>Store → backpack (the backpack held nothing the store takes).</summary>
        Retrieved = 2
    }

    /// <summary>
    /// Buffer store (plan §4): mixed storage of 400 / 1 600 / 6 400 m³ that takes every material of the freight program,
    /// partly when it runs full. Material only moves by <see cref="HarvestInventory.TransferTo(HarvestInventory, MaterialId, long)"/>,
    /// so every cubic metre stays booked once. Pure functions over the building's <see cref="Building.Content"/>; the
    /// beam endpoint and the robot taker wrap them (<see cref="BuildingEndpoint"/>, <see cref="BufferTakers"/>).
    /// </summary>
    public static class BufferRules
    {
        /// <summary>Robots unload into a buffer within this distance of their stand (or their own range, if larger).</summary>
        public const float IntakeRadius = 12;

        /// <summary>Capacity of a level in cm³.</summary>
        public static long Capacity(int level) => BuildingCatalog.Get(BuildingKind.Buffer).StorageVolume(level);

        /// <summary>A buffer takes every material of the freight program.</summary>
        public static bool Takes(FreightProgram program, MaterialId material) =>
            program != null && HarvestInventory.IsResource(material) && program.Contains(material);

        /// <summary>Whether a robot at <paramref name="distance"/> (stand → buffer) with its unload range reaches the buffer.</summary>
        public static bool InReach(float distance, float robotRange) => distance <= Math.Max(robotRange, IntakeRadius);

        /// <summary>Beam intake: takes up to <paramref name="volume"/> of one material (partly when full). Returns the moved volume.</summary>
        public static long Accept(HarvestInventory content, FreightProgram program, HarvestInventory source, MaterialId material,
            long volume)
        {
            if (content == null || source == null || volume <= 0 || !Takes(program, material)) return 0;
            return source.TransferTo(content, material, volume);
        }

        /// <summary>Robot unloading: takes what fits of every program material of <paramref name="source"/>. Returns the moved volume.</summary>
        public static long Feed(HarvestInventory content, FreightProgram program, HarvestInventory source)
        {
            if (content == null || source == null || source.Amount == 0) return 0;
            long moved = 0;
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
            {
                var material = (MaterialId)m;
                if (source.AmountOf(material) > 0 && Takes(program, material)) moved += source.TransferTo(content, material);
            }
            return moved;
        }

        /// <summary>
        /// Source of a beam chain: hands up to <paramref name="limit"/> of one material into a chain's hopper. The adapter
        /// calls it only for materials the chain's target takes (<c>BeamNetwork.Takes(line, material)</c>) and never for a
        /// chain that ends at this buffer.
        /// </summary>
        public static long Supply(HarvestInventory content, HarvestInventory hopper, MaterialId material, long limit = long.MaxValue)
        {
            if (content == null || hopper == null || limit <= 0) return 0;
            return content.TransferTo(hopper, material, limit);
        }

        /// <summary>
        /// E at the buffer: stores the backpack's program materials (what fits); a backpack without any of them takes
        /// back what fits. <paramref name="moved"/> = the moved volume.
        /// </summary>
        public static BufferUse Use(HarvestInventory content, FreightProgram program, HarvestInventory pack, out long moved)
        {
            moved = 0;
            if (content == null || pack == null) return BufferUse.Nothing;
            bool carries = false;
            for (int m = 1; m < HarvestInventory.MaterialSlots && !carries; m++)
                carries = pack.AmountOf((MaterialId)m) > 0 && Takes(program, (MaterialId)m);
            if (carries)
            {
                moved = Feed(content, program, pack);
                return moved > 0 ? BufferUse.Stored : BufferUse.Nothing;
            }
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
                if (content.AmountOf((MaterialId)m) > 0) moved += content.TransferTo(pack, (MaterialId)m);
            return moved > 0 ? BufferUse.Retrieved : BufferUse.Nothing;
        }
    }
}
