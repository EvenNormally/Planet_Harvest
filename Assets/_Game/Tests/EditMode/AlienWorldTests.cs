using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Planets;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>Generator 9: 150-m planet, overgrown with forest, alien biomes and large lakes.</summary>
    public class AlienWorldTests
    {
        private static readonly EarthPlanetField Field = new EarthPlanetField(7219);

        [Test]
        public void AlienBiomesCoverAThirdOfTheSurfaceAndTheLandingCapStaysMeadow()
        {
            var counts = new Dictionary<SurfaceBiome, int>();
            const int samples = 8000;
            for (int i = 0; i < samples; i++)
            {
                float y = 1 - 2 * (i + .5f) / samples, ring = Mathf.Sqrt(1 - y * y), angle = i * 2.399963f;
                var n = new Vector3(ring * Mathf.Cos(angle), y, ring * Mathf.Sin(angle));
                var biome = Field.BiomeAt(n);
                counts[biome] = counts.TryGetValue(biome, out int c) ? c + 1 : 1;
                // Spawn, base and both ramps lie inside the flat 30° cap: always meadow (or the mountain lake shore).
                if (Vector3.Angle(n, Vector3.up) < 29) Assert.That(biome, Is.EqualTo(SurfaceBiome.Meadow).Or.EqualTo(SurfaceBiome.Shore), $"{n}");
            }
            int alien = 0;
            foreach (var biome in new[] { SurfaceBiome.CrystalSteppe, SurfaceBiome.GlowMarsh, SurfaceBiome.TentacleJungle, SurfaceBiome.SporeFields })
            {
                Assert.Greater(counts.TryGetValue(biome, out int c) ? c : 0, samples / 50, $"{biome} is findable");
                alien += counts[biome];
            }
            Assert.Greater(alien, samples / 3);
        }

        [Test]
        public void TheForestCoversMostOfTheLand()
        {
            int land = 0, forest = 0, deep = 0;
            const int samples = 8000;
            for (int i = 0; i < samples; i++)
            {
                float y = 1 - 2 * (i + .5f) / samples, ring = Mathf.Sqrt(1 - y * y), angle = i * 2.399963f;
                var n = new Vector3(ring * Mathf.Cos(angle), y, ring * Mathf.Sin(angle));
                if (Field.InLakeBasin(n, out _)) continue;
                land++;
                var biome = Field.BiomeAt(n);
                if (SurfaceBiomes.IsForest(biome)) forest++;
                if (biome == SurfaceBiome.DeepForest) deep++;
            }
            Assert.Greater(forest, land * .55f, "a wild planet");
            Assert.Greater(deep, 0, "with a primeval forest");
        }

        [Test]
        public void LargeLakesAreBigLevelledAndHoldWater()
        {
            Assert.GreaterOrEqual(Field.Lakes.Count, 5, "Mountain lake plus at least four large lakes");
            for (int i = 1; i < Field.Lakes.Count; i++)
            {
                var lake = Field.Lakes[i];
                Assert.GreaterOrEqual(lake.Radius, 24, "Large lake");
                Assert.Greater(Vector3.Angle(lake.Direction, Vector3.up), 40, "Away from the landing site");
                // The bed lies below the water, the shore all round lies above it (no leaking rim).
                Assert.Less(Field.SurfaceRadius(lake.Direction), Field.WaterLevel - 3);
                for (int k = 0; k < 24; k++)
                {
                    var side = Quaternion.AngleAxis(k * 15, lake.Direction) * Vector3.Cross(lake.Direction, Vector3.right).normalized;
                    Vector3 rim = (lake.Direction * Field.Radius + side * lake.Radius * 1.05f).normalized;
                    Assert.GreaterOrEqual(Field.SurfaceRadius(rim), Field.WaterLevel, $"Lake {i}: rim at {k * 15}°");
                }
                for (int j = 0; j < i; j++)
                    Assert.Greater((lake.Direction - Field.Lakes[j].Direction).magnitude * Field.Radius, lake.Radius + Field.Lakes[j].Radius,
                        "Lakes do not overlap");
                Assert.IsTrue(Field.InLakeBasin(lake.Direction, out int index) && index == i);
            }
        }

        [Test]
        public void NoGalleryOpensIntoALake()
        {
            foreach (var entrance in Field.GalleryEntrances)
                foreach (var lake in Field.Lakes)
                    Assert.Greater((entrance - lake.Direction).magnitude * Field.Radius, lake.Radius * 2.2f - .01f);
        }
    }
}
