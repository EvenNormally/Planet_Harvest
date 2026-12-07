using System.Collections.Generic;
using PlanetHarvest.Machines;
using PlanetHarvest.Mining;
using UnityEngine;

namespace PlanetHarvest.Buildings
{
    /// <summary>
    /// Several robot takers behind one <see cref="IRobotTaker"/> (pure): the robots have a single
    /// <c>ExtraTaker</c> slot next to the beam hoppers, the buildings add their takers here (buffer stores today).
    /// Takers are asked in the order they were added; feeding stops once the source is empty. No allocation per call.
    /// </summary>
    public sealed class RobotTakers : IRobotTaker
    {
        private readonly List<IRobotTaker> takers = new List<IRobotTaker>(2);

        public int Count => takers.Count;

        /// <summary>Adds a taker once (null and repeats are ignored).</summary>
        public void Add(IRobotTaker taker)
        {
            if (taker == null || ReferenceEquals(taker, this) || takers.Contains(taker)) return;
            takers.Add(taker);
        }

        public bool Remove(IRobotTaker taker) => taker != null && takers.Remove(taker);

        public bool Takes(MaterialId material, in RobotReach reach)
        {
            for (int i = 0; i < takers.Count; i++)
                if (takers[i].Takes(material, in reach)) return true;
            return false;
        }

        public bool TryNearest(in RobotReach reach, out Vector3 world)
        {
            for (int i = 0; i < takers.Count; i++)
                if (takers[i].TryNearest(in reach, out world)) return true;
            world = default;
            return false;
        }

        public long Feed(HarvestInventory source, in RobotReach reach)
        {
            if (source == null) return 0;
            long moved = 0;
            for (int i = 0; i < takers.Count && source.Amount > 0; i++) moved += takers[i].Feed(source, in reach);
            return moved;
        }
    }
}
