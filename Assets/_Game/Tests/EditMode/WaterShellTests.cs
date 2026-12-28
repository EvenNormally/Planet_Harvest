using NUnit.Framework;
using PlanetHarvest.Planets;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>The ground round the water that cannot be mined while the water stands there (#556), on the shipped world.</summary>
    public sealed class WaterShellTests
    {
        private static WaterShell shell;
        private static WaterShell Shell => shell ??= new WaterShell(ShippedWorld.Field);
        private static WaterLevels Full() => new WaterLevels(ShippedWorld.Field);

        private static bool Wet(Vector3 n) => ShippedWorld.Wet(n);

        /// <summary>Metres to the nearest original water within 30 m, or infinity.</summary>
        private static float WaterDistance(Vector3 n)
        {
            if (Wet(n)) return 0;
            Vector3 right = Vector3.Cross(n, Mathf.Abs(n.y) < .9f ? Vector3.up : Vector3.right).normalized, forward = Vector3.Cross(right, n);
            for (float d = .5f; d <= 30; d += .5f)
                for (int s = 0; s < 48; s++)
                {
                    float a = s * Mathf.PI / 24;
                    if (Wet((n + (right * Mathf.Cos(a) + forward * Mathf.Sin(a)) * (d / ShippedWorld.Field.Radius)).normalized)) return d;
                }
            return float.PositiveInfinity;
        }

        [Test]
        public void BedAndCrustStayAndTheRockBelowIsFree()
        {
            var field = ShippedWorld.Field;
            var water = Full();
            int seen = 0;
            for (int i = 0; i < 20000; i++)
            {
                Vector3 n = ShippedWorld.Fibonacci(i, 20000);
                if (!Wet(n)) continue;
                seen++;
                float bed = field.SurfaceRadius(n);
                Assert.IsTrue(Shell.Holds(n * (bed - .5f), water), $"bed at {n}");
                Assert.IsFalse(Shell.Holds(n * (field.LevelOf(field.WaterBodyAt(n)) + WaterShell.Freeboard + .1f), water), "above the line");
                float low = water.Basins.Bed(field.WaterBodyAt(n));
                Assert.IsFalse(Shell.Holds(n * (low - WaterShell.Crust - 1), water), "deep below the body");
            }
            Assert.Greater(seen, 3000);
        }

        [Test]
        public void TheBankIsAboutEightMetresWideAndOnlyBelowTheLine()
        {
            var field = ShippedWorld.Field;
            var water = Full();
            int near = 0, far = 0;
            for (int i = 0; i < 5000; i++)
            {
                Vector3 n = ShippedWorld.Fibonacci(i, 5000);
                if (Wet(n)) continue;
                float distance = WaterDistance(n);
                bool any = false;
                for (int l = 0; l < field.Lakes.Count; l++) any |= Shell.Holds(n * (field.LevelOf(l) - .3f), water);
                if (distance <= 5) { near++; Assert.IsTrue(any, $"bank {distance} m beside the water at {n}"); }
                else if (distance >= 11) { far++; Assert.IsFalse(any, $"free ground {distance} m from the water at {n}"); }
            }
            Assert.Greater(near, 20);
            Assert.Greater(far, 1500);
        }

        [Test]
        public void ASinkingLevelOnlyFreesGroundAndAnEmptyBodyHoldsNothing()
        {
            var field = ShippedWorld.Field;
            var water = Full();
            int full = 0, last = int.MaxValue;
            foreach (float fill in new[] { 1f, .6f, .3f, .05f, 0f })
            {
                for (int l = 0; l < field.Lakes.Count; l++) water.SetFill(l, fill);
                int held = 0;
                for (int i = 0; i < 20000; i++)
                    for (int d = 0; d < 30; d += 3)
                    {
                        Vector3 p = ShippedWorld.Fibonacci(i, 20000);
                        p *= field.SurfaceRadius(p) - d - .5f;
                        if (!Shell.Holds(p, water)) continue;
                        held++;
                    }
                Assert.LessOrEqual(held, last, $"fill {fill}");
                last = held;
                if (fill == 1) full = held;
            }
            Assert.Greater(full, 5000);
            Assert.AreEqual(0, last);
        }

        [Test]
        public void ATunnelUnderTheCrustIsDryAndTheBasinIsNot()
        {
            var field = ShippedWorld.Field;
            var water = Full();
            // Everything is dug away: only the place decides.
            System.Predicate<Vector3Int> rock = cell => Shell.Dry((Vector3)cell + Vector3.one * .5f);
            System.Predicate<Vector3Int> kept = cell => rock(cell) || Shell.Holds((Vector3)cell + Vector3.one * .5f, water);
            int seen = 0;
            for (int i = 0; i < 20000; i++)
            {
                Vector3 n = ShippedWorld.Fibonacci(i, 20000);
                if (!Wet(n)) continue;
                int body = field.WaterBodyAt(n);
                float bed = field.SurfaceRadius(n);
                if (field.LevelOf(body) - bed < 1) continue;
                seen++;
                Assert.IsTrue(Art.UnderwaterState.Evaluate(water, n * (bed + .5f), out _, rock), "over the bed");
                Assert.IsTrue(Art.UnderwaterState.Evaluate(water, n * (bed - 2), out _, rock), "an old hole in the crust stays flooded");
                float below = water.Basins.Bed(body) - WaterShell.Crust - 3;
                Assert.IsFalse(Art.UnderwaterState.Evaluate(water, n * below, out _, rock), "the tunnel");
                // With the shell in place nothing that can be dug under the bed is ever wet, at no depth and on no slope.
                for (float r = bed - 1.8f; r > below; r -= .5f)
                    Assert.IsFalse(Art.UnderwaterState.Evaluate(water, n * r, out _, kept), $"{bed - r} m under the bed at {n}");
            }
            Assert.Greater(seen, 1000);
        }
    }
}
