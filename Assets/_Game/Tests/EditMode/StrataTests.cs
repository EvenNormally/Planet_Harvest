using NUnit.Framework;
using PlanetHarvest.Planets;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Geology foundation (Plan 3.1): layer bounds per planet radius, classification, the layer map on the analytic test
    /// sphere, a small procedural planet and the shipped coast world, conservative box ranges, determinism, no allocation.
    /// </summary>
    public class StrataTests
    {
        private const int MoonRadius = 30;

        private static void AssertFloors(StrataProfile profile, float floor1, float floor2, float floor3, string label)
        {
            Assert.AreEqual(floor1, profile.Floor1, 1e-3f, label + " floor 1");
            Assert.AreEqual(floor2, profile.Floor2, 1e-3f, label + " floor 2");
            Assert.AreEqual(floor3, profile.Floor3, 1e-3f, label + " floor 3");
        }

        [Test]
        public void ProfileBoundsAreAbsoluteFromRadius120AndScaleWithTheCrustBelow()
        {
            AssertFloors(StrataProfile.For(340), 4, 13, 40, "r 340");
            AssertFloors(StrataProfile.For(120), 4, 13, 40, "r 120");
            // r 48: core 7.2 m, crust 40.8 m.
            AssertFloors(StrataProfile.For(48), 1.632f, 5.304f, 16.32f, "r 48");
            // r 26: core 6.5 m (minimum), crust 19.5 m.
            AssertFloors(StrataProfile.For(26), .78f, 2.535f, 7.8f, "r 26");
            // Explicit core: crust 80 m.
            AssertFloors(StrataProfile.For(100, 20, 5), 3.2f, 10.4f, 32f, "explicit");

            var live = StrataProfile.For(340);
            Assert.AreEqual(EarthPlanetField.CoreRadiusFor(340), live.CoreRadius, "same core rule as the generator");
            Assert.AreEqual(EarthPlanetField.HeartRadiusFor(340), live.HeartRadius, "same heart rule as the generator");
            Assert.AreEqual(20f, live.HeartRadius);
            Assert.AreEqual(61f, live.CoreRadius, 1e-3f);

            var previous = StrataProfile.For(20);
            for (float r = 20.5f; r <= 400; r += .5f)
            {
                var profile = StrataProfile.For(r);
                Assert.GreaterOrEqual(profile.Floor1, previous.Floor1, "floor 1 never shrinks, r " + r);
                Assert.GreaterOrEqual(profile.Floor2, previous.Floor2, "floor 2 never shrinks, r " + r);
                Assert.GreaterOrEqual(profile.Floor3, previous.Floor3, "floor 3 never shrinks, r " + r);
                Assert.Less(profile.Floor1, profile.Floor2);
                Assert.Less(profile.Floor2, profile.Floor3);
                previous = profile;
            }
        }

        [Test]
        public void ClassifyFollowsHeartCoreAndDepthAtTheBounds()
        {
            var p = StrataProfile.For(340);
            Assert.AreEqual(Stratum.Topsoil, p.Classify(-3, 330), "above the original surface");
            Assert.AreEqual(Stratum.Topsoil, p.Classify(0, 330));
            Assert.AreEqual(Stratum.Topsoil, p.Classify(3.99f, 330));
            Assert.AreEqual(Stratum.Sediment, p.Classify(4, 330));
            Assert.AreEqual(Stratum.Sediment, p.Classify(12.99f, 320));
            Assert.AreEqual(Stratum.Basalt, p.Classify(13, 320));
            Assert.AreEqual(Stratum.Basalt, p.Classify(39.99f, 300));
            Assert.AreEqual(Stratum.Deep, p.Classify(40, 300));
            Assert.AreEqual(Stratum.Deep, p.Classify(278, 61.1f));
            Assert.AreEqual(Stratum.CoreShell, p.Classify(279, 60.9f));
            Assert.AreEqual(Stratum.CoreShell, p.Classify(0, 20), "the core goes by radius, whatever the depth");
            Assert.AreEqual(Stratum.Heart, p.Classify(320, 19.99f));

            Assert.AreEqual(0, (int)Stratum.None);
            Assert.AreEqual(6, (int)Stratum.Heart, "stable values (append only)");
            Assert.AreEqual(0, StrataMap.Hardness(Stratum.None));
            Assert.AreEqual(1, StrataMap.Hardness(Stratum.Topsoil));
            Assert.AreEqual(2, StrataMap.Hardness(Stratum.Sediment));
            Assert.AreEqual(3, StrataMap.Hardness(Stratum.Basalt));
            Assert.AreEqual(4, StrataMap.Hardness(Stratum.Deep));
            Assert.AreEqual(5, StrataMap.Hardness(Stratum.CoreShell));
        }

        [Test]
        public void TestSphereLayersAreRadial()
        {
            // r 30: core 6.5 m, heart 3.9 m, bounds 0.94 / 3.055 / 9.4 m.
            var map = new StrataMap(MoonRadius, 1);
            Assert.AreEqual(.94f, map.Profile.Floor1, 1e-3f);
            Assert.AreEqual(3.055f, map.Profile.Floor2, 1e-3f);
            Assert.AreEqual(9.4f, map.Profile.Floor3, 1e-3f);
            Assert.AreEqual(Stratum.Heart, map.At(Vector3Int.zero));
            Assert.AreEqual(Stratum.CoreShell, map.At(new Vector3Int(0, 5, 0)), "r 5.5");
            Assert.AreEqual(Stratum.Deep, map.At(new Vector3Int(0, 10, 0)), "depth 19.5");
            Assert.AreEqual(Stratum.Basalt, map.At(new Vector3Int(0, 22, 0)), "depth 7.5");
            Assert.AreEqual(Stratum.Sediment, map.At(new Vector3Int(0, 27, 0)), "depth 2.5");
            Assert.AreEqual(Stratum.Topsoil, map.At(new Vector3Int(0, 29, 0)), "depth 0.5");
            // Every direction alike: mirrored and rotated cells.
            Assert.AreEqual(Stratum.Topsoil, map.At(new Vector3Int(-1, -30, -1)));
            Assert.AreEqual(Stratum.Topsoil, map.At(new Vector3Int(29, 0, 0)));
            Assert.AreEqual(Stratum.Sediment, map.At(new Vector3Int(0, 0, -28)));
            // Outward along any axis the layer never gets deeper.
            foreach (var axis in new[] { Vector3Int.up, Vector3Int.down, Vector3Int.right, new Vector3Int(0, 0, -1) })
            {
                var last = Stratum.Heart;
                for (int i = 0; i < MoonRadius + 3; i++)
                {
                    var at = map.At(axis * i);
                    Assert.LessOrEqual((int)at, (int)last, $"{axis} step {i}");
                    last = at;
                }
            }
            // Cell size 2 m: radius 30 m with 15 cells, layers in metres.
            var coarse = new StrataMap(15, 2);
            Assert.AreEqual(map.Profile.Floor2, coarse.Profile.Floor2, 1e-4f);
            Assert.AreEqual(Stratum.Heart, coarse.At(new Vector3Int(0, 1, 0)), "centre (1, 3, 1) m");
            Assert.AreEqual(Stratum.CoreShell, coarse.At(new Vector3Int(0, 2, 0)), "centre (1, 5, 1) m");
            Assert.AreEqual(Stratum.Basalt, coarse.At(new Vector3Int(0, 12, 0)), "depth about 5 m");
        }

        [Test]
        public void RangeOfIsConservativeOnTheTestSphere()
        {
            var map = new StrataMap(MoonRadius, 1);
            var random = new System.Random(4711);
            for (int box = 0; box < 120; box++)
            {
                var min = new Vector3Int(random.Next(-36, 30), random.Next(-36, 30), random.Next(-36, 30));
                var max = min + new Vector3Int(random.Next(0, 14), random.Next(0, 14), random.Next(0, 14));
                AssertRangeHolds(map, min, max);
            }
            // Tight where it can be: a box deep in the Deep layer.
            map.RangeOf(new Vector3Int(-2, 12, -2), new Vector3Int(2, 16, 2), out var shallow, out var deep);
            Assert.AreEqual(Stratum.Deep, shallow);
            Assert.AreEqual(Stratum.Deep, deep);
            map.RangeOf(new Vector3Int(1, 1, 1), new Vector3Int(0, 0, 0), out shallow, out deep);
            Assert.AreEqual(Stratum.None, shallow, "empty box");
            Assert.AreEqual(Stratum.None, deep, "empty box");
        }

        [Test]
        public void RangeOfIsConservativeOnAProceduralPlanetAndTheCoastWorld()
        {
            var small = new StrataMap(new EarthPlanetField(7219, 48, 10));
            var random = new System.Random(17);
            for (int box = 0; box < 60; box++)
            {
                var min = new Vector3Int(random.Next(-60, 50), random.Next(-60, 50), random.Next(-60, 50));
                var max = min + new Vector3Int(random.Next(0, 12), random.Next(0, 12), random.Next(0, 12));
                AssertRangeHolds(small, min, max);
            }

            // Shipped coast world (r 340): boxes of 5 to 40 cells round the surface and below, the larger ones split.
            var field = ShippedWorld.Field;
            var coast = new StrataMap(field);
            int[] sizes = { 5, 12, 24, 40 };
            float[] depths = { 0, 3, 10, 30, 60 };
            for (int i = 0; i < 6; i++)
            {
                Vector3 n = ShippedWorld.Fibonacci(i * 37 + 5, 400).normalized;
                float surface = field.SurfaceRadius(n);
                foreach (float depth in depths)
                {
                    int size = sizes[(i + (int)depth) % sizes.Length];
                    var centre = Vector3Int.FloorToInt(n * (surface - depth));
                    var min = centre - Vector3Int.one * (size / 2);
                    AssertRangeHolds(coast, min, min + Vector3Int.one * (size - 1));
                }
            }
        }

        private static void AssertRangeHolds(StrataMap map, Vector3Int min, Vector3Int max)
        {
            map.RangeOf(min, max, out var shallow, out var deep);
            Assert.AreNotEqual(Stratum.None, shallow);
            Assert.LessOrEqual((int)shallow, (int)deep);
            for (int x = min.x; x <= max.x; x++)
            for (int y = min.y; y <= max.y; y++)
            for (int z = min.z; z <= max.z; z++)
            {
                var at = map.At(new Vector3Int(x, y, z));
                if ((int)at < (int)shallow || (int)at > (int)deep)
                    Assert.Fail($"{new Vector3Int(x, y, z)}: {at} outside {shallow}..{deep} of box {min}..{max}");
            }
        }

        [Test]
        public void TheCoastWorldMapReadsTheOriginalSurface()
        {
            var field = ShippedWorld.Field;
            var map = new StrataMap(field);
            Assert.AreEqual(Stratum.Heart, map.At(Vector3Int.zero));
            Assert.AreEqual(Stratum.CoreShell, map.At(new Vector3Int(0, 30, 0)), "core radius 61 m");
            Vector3 up = field.SpawnDirection;
            float surface = field.SurfaceRadius(up);
            Assert.AreEqual(Stratum.Topsoil, map.At(Vector3Int.FloorToInt(up * (surface - 1.5f))));
            Assert.AreEqual(Stratum.Basalt, map.At(Vector3Int.FloorToInt(up * (surface - 25))));
            Assert.AreEqual(Stratum.Deep, map.At(Vector3Int.FloorToInt(up * (surface - 100))));
        }

        [Test]
        public void TwoMapsOfTheSamePlanetAgree()
        {
            var a = new StrataMap(new EarthPlanetField(7219, 48, 10));
            var b = new StrataMap(new EarthPlanetField(7219, 48, 10));
            var sphereA = new StrataMap(MoonRadius, 1);
            var sphereB = new StrataMap(MoonRadius, 1);
            int deep = 0;
            for (int x = -60; x <= 60; x += 3)
            for (int y = -60; y <= 60; y += 3)
            for (int z = -60; z <= 60; z += 5)
            {
                var cell = new Vector3Int(x, y, z);
                // Query order must not matter (no hidden state).
                b.At(new Vector3Int(-x, -y, -z));
                Assert.AreEqual(a.At(cell), b.At(cell), cell.ToString());
                Assert.AreEqual(sphereA.At(cell), sphereB.At(cell), cell.ToString());
                if (a.At(cell) == Stratum.Deep) deep++;
            }
            Assert.Greater(deep, 0, "the sample reaches the deep layer");
        }

        [Test]
        public void LayerQueriesDoNotAllocate()
        {
            var maps = new[]
            {
                new StrataMap(MoonRadius, 1), new StrataMap(new EarthPlanetField(7219, 48, 10)), new StrataMap(ShippedWorld.Field)
            };
            foreach (var map in maps)
            {
                // The first sweep warms every path up (JIT, type initialisers); the second one is measured.
                int sum = Sweep(map);
                long before = System.GC.GetAllocatedBytesForCurrentThread();
                sum += Sweep(map);
                long after = System.GC.GetAllocatedBytesForCurrentThread();
                Assert.AreEqual(before, after, "At and RangeOf allocate nothing");
                Assert.Greater(sum, 0);
            }
        }

        private static int Sweep(StrataMap map)
        {
            int sum = 0;
            for (int i = 0; i < 10000; i++)
                sum += (int)map.At(new Vector3Int(i % 61 - 30, i / 61 % 61 - 30, i % 13 * 5 - 30));
            for (int i = 0; i < 100; i++)
            {
                map.RangeOf(new Vector3Int(i - 50, 0, 3), new Vector3Int(i - 30, 40, 23), out var s, out var d);
                sum += (int)s + (int)d;
            }
            return sum;
        }
    }
}
