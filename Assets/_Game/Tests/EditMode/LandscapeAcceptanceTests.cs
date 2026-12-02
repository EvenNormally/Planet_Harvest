using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PlanetHarvest.Planets;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// PLN-02..PLN-07 on the planet every player gets (the baked coast planet of StarterEarth.asset since 01.12.2026).
    /// Baseline of generator 6 (r 150 m): relief 32.8 m, land height P1..P99 23.0 m; the targets below were fixed
    /// before the rebuild. Water bodies have their own levels now (sea, mountain lake, spore lake), so shore tests read
    /// the level of the body they measure.
    /// </summary>
    public class LandscapeAcceptanceTests
    {
        private static EarthPlanetField Field => ShippedWorld.Field;

        private static Vector3 Sample(int i, int count)
        {
            float y = 1 - 2 * (i + .5f) / count, ring = Mathf.Sqrt(1 - y * y), angle = i * 2.399963f;
            return new Vector3(ring * Mathf.Cos(angle), y, ring * Mathf.Sin(angle));
        }

        private static float SlopeDegrees(Vector3 n, float step = 2)
        {
            var a = Vector3.Cross(n, Mathf.Abs(n.y) < .9f ? Vector3.up : Vector3.right).normalized;
            var b = Vector3.Cross(n, a);
            float r = Field.Radius;
            float dx = Field.SurfaceRadius((n * r + a * step).normalized) - Field.SurfaceRadius((n * r - a * step).normalized);
            float dy = Field.SurfaceRadius((n * r + b * step).normalized) - Field.SurfaceRadius((n * r - b * step).normalized);
            return Mathf.Atan(new Vector2(dx, dy).magnitude / (2 * step)) * Mathf.Rad2Deg;
        }

        [Test]
        public void Pln02_TheCircumferenceIsAtLeastOneKilometre() => Assert.GreaterOrEqual(2 * Mathf.PI * Field.Radius, 1000f);

        [Test]
        public void Pln03_MountainsAreFarHigherThanBefore()
        {
            const int count = 60000;
            var land = new List<float>();
            float low = float.MaxValue, high = float.MinValue;
            for (int i = 0; i < count; i++)
            {
                var n = Sample(i, count);
                float h = Field.SurfaceRadius(n);
                low = Mathf.Min(low, h);
                high = Mathf.Max(high, h);
                if (!ShippedWorld.Wet(n)) land.Add(h);
            }
            land.Sort();
            Assert.GreaterOrEqual(high - low, 60, "peak to valley");
            Assert.GreaterOrEqual(land[land.Count * 99 / 100] - land[land.Count / 100], 40, "land P1..P99");
        }

        [Test]
        public void Pln04_LargeLakesHaveFlatAndSteepShoresAndBays()
        {
            int steep = 0, flat = 0;
            for (int l = 0; l < Field.Lakes.Count; l++)
            {
                var lake = Field.Lakes[l];
                // Lakes only: the sea's coast spans 70 degrees of arc (CoastPlanetTests.TheCoastHasASickleBayCliffsAndBeaches).
                if (lake.Kind != WaterKind.Lake) continue;
                float level = Field.LevelOf(l);
                var side = Vector3.Cross(lake.Direction, Vector3.right).normalized;
                var shore = new List<float>();
                for (int k = 0; k < 72; k++)
                {
                    var along = Quaternion.AngleAxis(k * 5, lake.Direction) * side;
                    float d = 1;
                    while (d < lake.Radius * 2.2f && Field.SurfaceRadius((lake.Direction * Field.Radius + along * d).normalized) < level) d += .5f;
                    shore.Add(d);
                    float slope = SlopeDegrees((lake.Direction * Field.Radius + along * d).normalized, 1.5f);
                    if (slope > 24) steep++;
                    if (slope < 9) flat++;
                }
                Assert.Less(shore.Max(), lake.Radius * 2.15f, $"{lake.Name}: the shore closes");
                // Bays: the outline turns back and forth several times, not only once (an ellipse would give 4).
                int turns = 0;
                for (int k = 0; k < 72; k++)
                {
                    float a = shore[(k + 71) % 72], b = shore[k], c = shore[(k + 1) % 72];
                    if ((b - a) * (c - b) < 0) turns++;
                }
                Assert.GreaterOrEqual(turns, 5, $"{lake.Name}: bays and headlands");
            }
            Assert.Greater(steep, 10, "some steep banks");
            Assert.Greater(flat, 40, "flat beaches");
        }

        [Test]
        public void Pln05_BiomesFollowHeightAndWater()
        {
            const int count = 30000;
            var height = new Dictionary<SurfaceBiome, List<float>>();
            var toWater = new Dictionary<SurfaceBiome, List<float>>();
            // Wet directions (any body, its own level) as the reference for "near water".
            var wetPoints = new List<Vector3>();
            for (int i = 0; i < 6000; i++) { var w = Sample(i, 6000); if (ShippedWorld.Wet(w)) wetPoints.Add(w); }
            for (int i = 0; i < count; i++)
            {
                var n = Sample(i, count);
                var biome = Field.BiomeAt(n);
                if (!height.ContainsKey(biome)) { height[biome] = new List<float>(); toWater[biome] = new List<float>(); }
                height[biome].Add(Field.SurfaceRadius(n));
                if (i % 5 == 0) toWater[biome].Add(wetPoints.Min(w => Vector3.Angle(n, w)) * Mathf.Deg2Rad * Field.Radius);
            }
            Assert.Greater(height[SurfaceBiome.Highland].Average(), height[SurfaceBiome.Meadow].Average() + 8, "highland lies high");
            float Distance(SurfaceBiome b) => toWater[b].Count > 0 ? toWater[b].Average() : float.MaxValue;
            float wet = (Distance(SurfaceBiome.GlowMarsh) + Distance(SurfaceBiome.TentacleJungle)) / 2;
            float dry = (Distance(SurfaceBiome.RockField) + Distance(SurfaceBiome.CrystalSteppe)) / 2;
            Assert.Less(wet, dry * .75f, $"wet biomes lie nearer water ({wet:F0} m vs {dry:F0} m)");
        }

        [Test]
        public void Pln06_TheLandingSiteStaysFlatAndDry()
        {
            for (int i = 0; i < 400; i++)
            {
                var n = Quaternion.AngleAxis(i * 29, Vector3.up) * (Quaternion.AngleAxis(i % 16, Vector3.right) * Field.SpawnDirection);
                Assert.Less(SlopeDegrees(n), 10, "flat around the landing site");
                Assert.IsFalse(ShippedWorld.Wet(n), "dry");
            }
        }

        [Test]
        public void Pln07_CavesAreReachableFromTheirEntrances()
        {
            int reachable = 0;
            foreach (var entrance in Field.GalleryEntrances.Take(6))
            {
                // Breadth-first walk through air cells (2 m grid), starting in the mouth.
                var start = Vector3Int.RoundToInt(entrance * Field.SurfaceRadius(entrance) / 2);
                var queue = new Queue<Vector3Int>();
                var seen = new HashSet<Vector3Int> { start };
                queue.Enqueue(start);
                float deepest = 0;
                while (queue.Count > 0 && seen.Count < 40000 && deepest < 14)
                {
                    var cell = queue.Dequeue();
                    for (int a = 0; a < 6; a++)
                    {
                        var next = cell;
                        next[a / 2] += a % 2 == 0 ? 1 : -1;
                        if (seen.Contains(next)) continue;
                        Vector3 p = (Vector3)next * 2;
                        float depth = Field.Depth(p);
                        // Stay inside the cave system (under the surface or right at the mouth).
                        if (Field.Density(p) > 0 || (depth < 1.5f && Vector3.Distance(p, entrance * Field.SurfaceRadius(entrance)) > 6)) continue;
                        seen.Add(next);
                        queue.Enqueue(next);
                        deepest = Mathf.Max(deepest, depth);
                    }
                }
                if (deepest >= 14) reachable++;
            }
            Assert.GreaterOrEqual(reachable, 3, "several cave systems lead down from the surface");
        }
    }
}
