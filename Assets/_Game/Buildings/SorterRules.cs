using System;
using System.Collections.Generic;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using UnityEngine;

namespace PlanetHarvest.Buildings
{
    /// <summary>
    /// Sorter (plan §4, ENTSCHEIDUNGEN.md #204): the end point of mixed chains. Every material goes into the regular intake
    /// <see cref="EarthFreight.Load(HarvestInventory, MaterialId, long)"/>. What a full container refuses waits in the
    /// sorter's own buffer, up to <see cref="BufferCubicMetres"/> per material, and follows as soon as there is room. A
    /// chain takes a material in only while the sorter still has room for it (<see cref="Room"/>), so a full container does
    /// not stop the other materials of the mixture. Its beam inlet works only while coupled to a reserve port in port
    /// range; E sorts the backpack in at once, coupled or not. At most <see cref="BuildingCatalog.SorterLimit"/>.
    /// </summary>
    public static class SorterRules
    {
        /// <summary>Default coupling reach (metres, Mk I port range); the scene may pass the beam settings' value.</summary>
        public const float CouplingRange = 10;

        /// <summary>Waiting room per material (m³) and the whole buffer of a sorter (every material at once).</summary>
        public const int BufferCubicMetres = 200, StorageCubicMetres = BufferCubicMetres * (HarvestInventory.MaterialSlots - 1);
        private const long BufferVolume = BufferCubicMetres * HarvestInventory.CubicMetre;

        /// <summary>The sorter takes every material of the freight program.</summary>
        public static bool Takes(EarthFreight freight, MaterialId material) =>
            freight != null && HarvestInventory.IsResource(material) && freight.Program.Contains(material);

        /// <summary>Volume of a material the sorter can take right now: free container room and its waiting room.</summary>
        public static long Room(EarthFreight freight, HarvestInventory buffer, MaterialId material) => !Takes(freight, material) ? 0
            : Math.Max(0, freight.Container(material).Free) + (buffer != null ? Math.Max(0, BufferVolume - buffer.AmountOf(material)) : 0);

        /// <summary>
        /// Beam intake: loads up to <paramref name="volume"/> into the material's container (what waits goes first), the
        /// rest into the waiting room. Returns the moved volume.
        /// </summary>
        public static long Accept(EarthFreight freight, HarvestInventory buffer, HarvestInventory source, MaterialId material, long volume)
        {
            if (source == null || volume <= 0 || !Takes(freight, material)) return 0;
            if (buffer != null && buffer.AmountOf(material) > 0) freight.Load(buffer, material);
            long moved = freight.Load(source, material, volume);
            if (moved >= volume || buffer == null) return moved;
            long room = BufferVolume - buffer.AmountOf(material);
            return room > 0 ? moved + source.TransferTo(buffer, material, Math.Min(volume - moved, room)) : moved;
        }

        /// <summary>Moves what waits into the containers that have room again. Returns the moved volume; no allocation.</summary>
        public static long Drain(EarthFreight freight, HarvestInventory buffer)
        {
            if (freight == null || buffer == null || buffer.Amount == 0) return 0;
            long moved = 0;
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
                if (buffer.AmountOf((MaterialId)m) > 0 && Takes(freight, (MaterialId)m)) moved += freight.Load(buffer, (MaterialId)m);
            return moved;
        }

        /// <summary>E at the sorter: sorts every deliverable material of the backpack into its container (what fits).</summary>
        public static UnloadResult Sort(EarthFreight freight, HarvestInventory pack) =>
            freight != null && pack != null ? freight.Unload(pack) : new UnloadResult(0, 0, MaterialId.None);

        /// <summary>
        /// Reserve port a sorter inlet at <paramref name="inlet"/> couples to: the nearest of <paramref name="ports"/>
        /// (numbers, positions in <paramref name="points"/>, same frame as the inlet) within <paramref name="range"/>;
        /// 0 = not coupled. Ties: the lower port number.
        /// </summary>
        public static int Couple(Vector3 inlet, IReadOnlyList<int> ports, IReadOnlyList<Vector3> points, float range)
        {
            if (ports == null || points == null) return 0;
            int best = 0;
            float bestDistance = range * range;
            int count = Mathf.Min(ports.Count, points.Count);
            for (int i = 0; i < count; i++)
            {
                float d = (points[i] - inlet).sqrMagnitude;
                if (d > bestDistance || (d == bestDistance && best != 0 && ports[i] > best)) continue;
                bestDistance = d;
                best = ports[i];
            }
            return best;
        }
    }
}
