using NUnit.Framework;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using PlanetHarvest.Player;
using PlanetHarvest.Progression;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>Acceptance cases WLD-02/WLD-05 and ECO-02 (Docs/QA/Gameplay-Abnahme.md).</summary>
    public class PlanetAndEconomyAcceptanceTests
    {
        private const long Unit = HarvestInventory.CubicMetre;
        /// <summary>WLD cases measure the shipped planet (baked coast planet).</summary>
        private static EarthPlanetField Field => ShippedWorld.Field;

        [Test]
        public void Wld02_MountainsAndValleysGiveRealReliefAndThereAreSeveralCaverns()
        {
            float low = float.MaxValue, high = float.MinValue;
            const int samples = 20000;
            for (int i = 0; i < samples; i++)
            {
                float y = 1 - 2 * (i + .5f) / samples, ring = Mathf.Sqrt(1 - y * y), angle = i * 2.399963f;
                float h = Field.SurfaceRadius(new Vector3(ring * Mathf.Cos(angle), y, ring * Mathf.Sin(angle)));
                low = Mathf.Min(low, h);
                high = Mathf.Max(high, h);
            }
            Assert.Greater(high - low, Field.Radius * .12f, $"relief {low:F1}..{high:F1} m");
            Assert.GreaterOrEqual(Field.CrystalCaverns.Count, 3, "chambers with finds");
            Assert.GreaterOrEqual(Field.GalleryEntrances.Count, 2, "cave systems with their own entrances");
        }

        [Test]
        public void Wld05_LargeLakeShoresAreIrregular()
        {
            for (int l = 0; l < Field.Lakes.Count; l++)
            {
                var lake = Field.Lakes[l];
                float level = Field.LevelOf(l);
                var side = Vector3.Cross(lake.Direction, Vector3.right).normalized;
                float min = float.MaxValue, max = 0, sum = 0;
                const int rays = 48;
                for (int k = 0; k < rays; k++)
                {
                    var along = Quaternion.AngleAxis(k * 360f / rays, lake.Direction) * side;
                    float shore = lake.Radius * 2;
                    for (float d = 1; d < lake.Radius * 2; d += .5f)
                        if (Field.SurfaceRadius((lake.Direction * Field.Radius + along * d).normalized) >= level) { shore = d; break; }
                    min = Mathf.Min(min, shore);
                    max = Mathf.Max(max, shore);
                    sum += shore;
                }
                Assert.Greater((max - min) / (sum / rays), .08f, $"lake {l}: shore {min:F1}..{max:F1} m is nearly a circle");
            }
        }

        [Test]
        public void Eco02_APartialShipmentPaysOnceAndRepeatedUnloadDoesNotDuplicate()
        {
            var freight = new EarthFreight(TestFreight.Act1());
            var pack = new HarvestInventory(24 * Unit);
            pack.TryAdd(MaterialId.Stone, 6 * Unit);
            var first = freight.Unload(pack);
            Assert.AreEqual(6 * Unit, first.Moved);
            var second = freight.Unload(pack);
            Assert.AreEqual(0, second.Moved, "empty pack adds nothing");
            freight.Advance(EarthFreight.LegSeconds * 4);
            if (freight.TotalDelivered == 0)
            {
                Assert.IsTrue(freight.Ship(MaterialId.Stone));
                Assert.IsFalse(freight.Ship(MaterialId.Stone), "second press while flying");
                freight.Advance(EarthFreight.LegSeconds * 4);
            }
            Assert.AreEqual(6 * Unit, freight.TotalDelivered);
            long credits = freight.Credits;
            Assert.Greater(credits, 0, "partial load pays");
            freight.Advance(EarthFreight.LegSeconds * 4);
            Assert.AreEqual(credits, freight.Credits, "paid once");

            var restored = new EarthFreight(TestFreight.Act1());
            restored.Restore(freight.Capture());
            restored.Advance(EarthFreight.LegSeconds * 4);
            Assert.AreEqual(credits, restored.Credits, "reload does not pay again");
            Assert.AreEqual(freight.TotalDelivered, restored.TotalDelivered);
        }
    }
}
