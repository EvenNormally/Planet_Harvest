using NUnit.Framework;
using PlanetHarvest.Planets;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>The overgrown coast planet, measured at the generator itself (not at the shipped bake).</summary>
    public class BiomeShareTests
    {
        [Test]
        public void TheForestCoversTwoThirdsOfTheLandAndEveryBiomeHasItsPlace()
        {
            var field = new EarthPlanetField(BakedWorld.Read(CoastWorldGenerator.Generate(7219, 340, 96, false).Write()));
            const int samples = 24000;
            var counts = new int[16];
            int land = 0, forest = 0;
            for (int i = 0; i < samples; i++)
            {
                Vector3 n = CoastWorldSurvey.Fibonacci(i, samples);
                int body = field.WaterBodyAt(n);
                if (body >= 0 && field.SurfaceRadius(n) < field.LevelOf(body)) continue;
                var biome = field.BiomeAt(n);
                land++;
                counts[(int)biome]++;
                if (SurfaceBiomes.IsForest(biome)) forest++;
            }
            string shares = "";
            for (int b = 0; b < SurfaceBiomes.Count; b++) shares += $"{(SurfaceBiome)b} {100f * counts[b] / land:F1} %, ";
            TestContext.WriteLine($"forest {100f * forest / land:F1} % of the land: {shares}");
            Assert.GreaterOrEqual(forest, land * .6f, "forest on at least 60 % of the land: " + shares);
            Assert.LessOrEqual(forest, land * .8f, "heights, steppe and clearings stay open: " + shares);
            Assert.Greater(counts[(int)SurfaceBiome.DeepForest], land / 4, "the primeval forest leads: " + shares);
            for (int b = 0; b < SurfaceBiomes.Count; b++) Assert.Greater(counts[b], land / 200, (SurfaceBiome)b + " is findable: " + shares);
            Assert.AreEqual(SurfaceBiome.Meadow, field.BiomeAt(field.SpawnDirection), "the landing site is a clearing");
        }
    }
}
