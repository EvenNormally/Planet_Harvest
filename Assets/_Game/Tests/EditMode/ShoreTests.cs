using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Planets;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>Beaches and sea floor of the shipped planet (ENTSCHEIDUNGEN.md #245): sand at the water, no grass below the line.</summary>
    public class ShoreTests
    {
        private static ShoreMap map;
        private static ShoreMap Map => map ??= new ShoreMap(ShippedWorld.Field);

        [Test]
        public void EveryWetPlaceIsBelowItsWaterLineAndDryLandFarAwayIsNoShore()
        {
            var field = ShippedWorld.Field;
            int wet = 0, inland = 0;
            for (int i = 0; i < 40000; i++)
            {
                Vector3 up = ShippedWorld.Fibonacci(i, 40000);
                float ground = field.SurfaceRadius(up);
                float height = Map.Height(up * ground);
                if (ShippedWorld.Wet(up))
                {
                    wet++;
                    Assert.Less(height, .01f, $"{up}: wet ground reads {height:F2} m");
                }
                else if (height >= ShoreMap.Highest) inland++;
            }
            Assert.Greater(wet, 5000);
            Assert.Greater(inland, 15000, "most of the land is no shore");
        }

        [Test]
        public void TheChannelKeepsTheHeight()
        {
            foreach (float h in new[] { ShoreMap.Lowest, -10, -1, 0, 1.5f, ShoreMap.Highest })
                Assert.AreEqual(h, ShoreMap.Decode(ShoreMap.Encode(h)), 1e-3f);
            Assert.AreEqual(1, ShoreMap.Encode(99), "no shore");
        }

        private static int Clumps(float height, SurfaceBiome biome, out List<GrassClump> clumps)
        {
            var v = new List<Vector3> { new Vector3(0, 100, 0), new Vector3(0, 100, 6), new Vector3(6, 100, 0) };
            var c = new List<Color>();
            for (int i = 0; i < 3; i++) c.Add(new Color(1, 0, (int)biome / 16f, ShoreMap.Encode(height)));
            clumps = new List<GrassClump>();
            return GrassField.Scatter(v, c, new List<int> { 0, 1, 2 }, clumps);
        }

        [Test]
        public void GrassThinsOutTowardsTheWaterAndNeverGrowsInIt()
        {
            int meadow = Clumps(ShoreMap.Highest, SurfaceBiome.Meadow, out _);
            int dune = Clumps(2.2f, SurfaceBiome.Meadow, out var blades);
            Assert.Greater(meadow, dune, "beach grass stands apart");
            Assert.Greater(dune, 0);
            Assert.IsTrue(blades.TrueForAll(x => x.Biome == SurfaceBiome.Shore), "in the colours of the beach");
            Assert.AreEqual(0, Clumps(-.5f, SurfaceBiome.Meadow, out _), "no grass under water");
        }
    }
}
