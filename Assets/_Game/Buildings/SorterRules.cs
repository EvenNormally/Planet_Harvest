using System.Collections.Generic;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using UnityEngine;

namespace PlanetHarvest.Buildings
{
    /// <summary>
    /// Sorter (plan §4): the end point of mixed chains. Every material goes into the regular intake
    /// <see cref="EarthFreight.Load(HarvestInventory, MaterialId, long)"/> (partly when a container is full; the rest stays
    /// in the packet or the backpack, nothing vanishes). Its beam inlet works only while coupled to a reserve port in port
    /// range; E sorts the backpack in at once, coupled or not. At most <see cref="BuildingCatalog.SorterLimit"/>.
    /// </summary>
    public static class SorterRules
    {
        /// <summary>Default coupling reach (metres, Mk I port range); the scene may pass the beam settings' value.</summary>
        public const float CouplingRange = 10;

        /// <summary>The sorter takes every material of the freight program.</summary>
        public static bool Takes(EarthFreight freight, MaterialId material) =>
            freight != null && HarvestInventory.IsResource(material) && freight.Program.Contains(material);

        /// <summary>Beam intake: loads up to <paramref name="volume"/> into the material's container. Returns the moved volume.</summary>
        public static long Accept(EarthFreight freight, HarvestInventory source, MaterialId material, long volume)
        {
            if (source == null || volume <= 0 || !Takes(freight, material)) return 0;
            return freight.Load(source, material, volume);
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
