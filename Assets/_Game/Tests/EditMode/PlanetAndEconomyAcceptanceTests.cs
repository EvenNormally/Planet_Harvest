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
        public void Eco02_ASalePaysOnceAndRepeatedUnloadOrReloadDoesNotDuplicate()
        {
            var freight = new EarthFreight(TestFreight.Act1());
            var pack = new HarvestInventory(24 * Unit);
            pack.TryAdd(MaterialId.IronOre, 6 * Unit);
            pack.TryAdd(MaterialId.Stone, 5 * Unit);
            var first = freight.Unload(pack);
            Assert.AreEqual(11 * Unit, first.Moved);
            Assert.AreEqual(5 * Unit, first.Stored, "the landing contract asks for stone");
            Assert.AreEqual(6 * Unit, first.Sold, "but not for iron");
            Assert.AreEqual(67, first.Credits);
            Assert.AreEqual(67, freight.Credits);
            var second = freight.Unload(pack);
            Assert.AreEqual(0, second.Moved, "empty pack adds nothing");
            Assert.AreEqual(0, second.Credits);
            freight.Advance(120);
            Assert.AreEqual(67, freight.Credits, "paid once; the partly filled container pays only with the shot");
            Assert.AreEqual(6 * Unit, freight.TotalDelivered);

            var restored = TestFreight.Reload(freight);
            restored.Advance(120);
            Assert.AreEqual(67, restored.Credits, "reload does not pay again");
            Assert.AreEqual(5 * Unit, restored.StageLoad(MaterialId.Stone), "the waiting stone is still there");
            Assert.AreEqual(freight.TotalDelivered, restored.TotalDelivered);
        }
    }
}
