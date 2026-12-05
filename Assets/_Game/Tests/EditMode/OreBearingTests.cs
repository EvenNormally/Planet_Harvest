using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>Ore bearing on synthetic planets: nearest ore, preference, range and the RADIAL depth.</summary>
    public class OreBearingTests
    {
        /// <summary>Stone ball of a radius around the local origin with single ore cells placed by the test.</summary>
        private sealed class Field : IOreSource
        {
            private readonly float radius;
            public readonly Dictionary<Vector3Int, MaterialId> Ores = new Dictionary<Vector3Int, MaterialId>();

            public Field(float radius) => this.radius = radius;

            public MaterialId MaterialAt(Vector3Int cell)
            {
                if (Ores.TryGetValue(cell, out var ore)) return ore;
                var centre = new Vector3(cell.x + .5f, cell.y + .5f, cell.z + .5f);
                return centre.magnitude <= radius ? MaterialId.Stone : MaterialId.None;
            }
        }

        // The player stands on the "equator" (+X): local up is +X, world Y is sideways here.
        private static readonly Vector3 Standing = new Vector3(40.5f, .5f, .5f);

        [Test]
        public void FindsTheNearestOreWithItsRadialDepth()
        {
            var field = new Field(40);
            field.Ores[new Vector3Int(34, 0, 0)] = MaterialId.CopperOre; // 6 m straight down (radially)
            field.Ores[new Vector3Int(40, 8, 0)] = MaterialId.IronOre;   // 8 m along world Y, about the same radius
            var result = OreBearing.Find(field, Standing, 18);
            Assert.IsTrue(result.Found);
            Assert.AreEqual(MaterialId.CopperOre, result.Material);
            Assert.AreEqual(new Vector3Int(34, 0, 0), result.Cell);
            Assert.AreEqual(6, result.Distance, 1e-3f);
            Assert.AreEqual(Standing.magnitude - new Vector3(34.5f, .5f, .5f).magnitude, result.Depth, 1e-4f);
            Assert.Greater(result.Depth, 5.9f, "deeper towards the centre");

            field.Ores.Remove(new Vector3Int(34, 0, 0));
            var sideways = OreBearing.Find(field, Standing, 18);
            Assert.AreEqual(MaterialId.IronOre, sideways.Material);
            Assert.AreEqual(8, sideways.Distance, 1e-3f);
            // 8 m of world-Y offset, but almost no radial depth: the ore lies beside the player, slightly higher.
            Assert.Less(Mathf.Abs(sideways.Depth), 1f, $"radial depth {sideways.Depth:F2} m, not the world-Y offset");
            Assert.Less(sideways.Depth, 0, "a hair farther from the centre = higher");
        }

        [Test]
        public void DepthIsRadialOnEveryHemisphere()
        {
            var field = new Field(40);
            var southPole = new Vector3(.5f, -40.5f, .5f);
            field.Ores[new Vector3Int(0, -35, 0)] = MaterialId.Quartz; // 6 m towards the centre = up in world Y
            var result = OreBearing.Find(field, southPole, 18);
            Assert.AreEqual(MaterialId.Quartz, result.Material);
            Assert.AreEqual(6, result.Depth, .05f, "positive although the ore is higher in world Y");
        }

        [Test]
        public void BulkMaterialHeartAndFarOreAreIgnored()
        {
            var field = new Field(40);
            field.Ores[new Vector3Int(38, 0, 0)] = MaterialId.Soil;
            field.Ores[new Vector3Int(36, 0, 0)] = MaterialId.PlanetHeart;
            field.Ores[new Vector3Int(10, 0, 0)] = MaterialId.Gold; // 30 m away
            Assert.IsFalse(OreBearing.Find(field, Standing, 18).Found);
            var far = OreBearing.Find(field, Standing, 34);
            Assert.AreEqual(MaterialId.Gold, far.Material);
            Assert.IsFalse(OreBearing.IsOre(MaterialId.Stone));
            Assert.IsFalse(OreBearing.IsOre(MaterialId.Water));
            Assert.IsTrue(OreBearing.IsOre(MaterialId.Titanium));
        }

        [Test]
        public void PreferredMaterialsWinOverNearerOre()
        {
            var field = new Field(40);
            field.Ores[new Vector3Int(36, 0, 0)] = MaterialId.CopperOre; // 4 m
            field.Ores[new Vector3Int(30, 0, 0)] = MaterialId.IronOre;   // 10 m
            var preferred = new[] { MaterialId.IronOre, MaterialId.None };
            var result = OreBearing.Find(field, Standing, 18, preferred, 1);
            Assert.AreEqual(MaterialId.IronOre, result.Material);
            Assert.IsTrue(result.Preferred);
            Assert.AreEqual(10, result.Distance, 1e-3f);
            // No preferred ore in range: the nearest ore of any kind.
            var none = OreBearing.Find(field, Standing, 8, preferred, 1);
            Assert.AreEqual(MaterialId.CopperOre, none.Material);
            Assert.IsFalse(none.Preferred);
        }

        [Test]
        public void ContractPreferenceListsTheStillNeededOres()
        {
            var freight = new EarthFreight(TestFreight.Act1());
            var buffer = new MaterialId[HarvestInventory.MaterialSlots];
            Assert.AreEqual(0, OreBearing.ContractPreference(freight, buffer), "soil and stone are no ore");
            TestFreight.Deliver(freight, MaterialId.Soil, 20);
            TestFreight.Deliver(freight, MaterialId.Stone, 12);
            Assert.AreEqual(1, OreBearing.ContractPreference(freight, buffer));
            Assert.AreEqual(MaterialId.IronOre, buffer[0]);
        }
    }
}
