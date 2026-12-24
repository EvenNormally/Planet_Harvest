using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Core;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using PlanetHarvest.Progression;
using PlanetHarvest.Voxel;
using UnityEditor;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    public class CampaignTests
    {
        private const long Unit = HarvestInventory.CubicMetre;

        private static FreightProgram Program() =>
            AssetDatabase.LoadAssetAtPath<ElevatorContractSet>("Assets/_Game/ScriptableObjects/ElevatorContracts_Akt1.asset").CreateProgram();

        [Test]
        public void CrystalCaveIsHollowLinedWithCrystalsAndReachableByShaft()
        {
            var field = new EarthPlanetField(7219);
            Vector3 cave = field.CrystalCave;
            Assert.AreEqual(MaterialId.None, field.MaterialAt(cave));
            Assert.Greater(field.Depth(cave), 10, "The cave lies deep below the surface.");
            int crystals = 0;
            for (int x = -7; x <= 7; x++)
            for (int y = -7; y <= 7; y++)
            for (int z = -7; z <= 7; z++)
                if (field.MaterialAt(cave + new Vector3(x, y, z)) == MaterialId.Crystal) crystals++;
            Assert.Greater(crystals, 20);
            // The shaft is open all the way from the cave to the surface.
            Vector3 up = EarthPlanetField.CrystalDirection;
            for (float d = 0; d < EarthPlanetField.CrystalDepth; d += .5f)
                Assert.AreEqual(MaterialId.None, field.MaterialAt(cave + up * d), $"shaft blocked at {d} m");
            Assert.Greater(Vector3.Angle(up, field.SpawnDirection), 90, "Far from the landing site.");
        }

        /// <summary>
        /// Material volumes of the planet, estimated from every second cell on each axis (x8). The full 120-m world has
        /// about 24 million cells; the estimate is accurate to a few percent for every material that matters here.
        /// </summary>
        internal static long[] EstimatedVolumes(EarthPlanetField field)
        {
            var available = new long[HarvestInventory.MaterialSlots];
            int r = field.Extent;
            for (int x = -r; x < r; x += 2)
            for (int y = -r; y < r; y += 2)
            for (int z = -r; z < r; z += 2)
            {
                var material = field.MaterialAt(new Vector3(x + .5f, y + .5f, z + .5f));
                // The indestructible planet heart is no resource and has no slot.
                if (material != MaterialId.PlanetHeart) available[(int)material] += 8 * Unit;
            }
            return available;
        }

        [Test]
        public void EveryContractCanBeFulfilledWithTheFiniteWorld()
        {
            var program = Program();
            var required = new long[HarvestInventory.MaterialSlots];
            foreach (var contract in program.Contracts)
                foreach (var requirement in contract.Requirements)
                    required[(int)requirement.Material] += requirement.Volume;
            var available = EstimatedVolumes(new EarthPlanetField(7219));
            var water = AssetDatabase.LoadAssetAtPath<WaterSettings>("Assets/_Game/ScriptableObjects/WaterAndPump.asset");
            available[(int)MaterialId.Water] = (water.LakeCubicMetres + (long)water.SeaCubicMetres) * Unit; // the sea stages ask for the sea
            for (int m = 1; m < required.Length; m++)
            {
                if ((MaterialId)m == MaterialId.Biomass) continue; // plants are checked in the scene test
                // Twice the requirement: the estimate is sampled, and players never find every last cell.
                long needed = (MaterialId)m == MaterialId.Water ? required[m] : 2 * required[m];
                Assert.GreaterOrEqual(available[m], needed, $"{(MaterialId)m}: {available[m] / Unit} m³ for {required[m] / Unit} m³ required");
            }
            var acts = new HashSet<string>();
            foreach (var contract in program.Contracts) acts.Add(contract.Act);
            CollectionAssert.IsSubsetOf(new[] { "Akt 1", "Akt 2", "Akt 3", "Akt 4" }, acts);
        }

        [Test]
        public void GeneratorFiveLayersTheResourcesByDepthInActOrder()
        {
            var field = new EarthPlanetField(7219);
            Assert.AreEqual(9, EarthPlanetField.GeneratorVersion);
            Assert.AreEqual(150, field.Radius);
            // The indestructible heart (60 % of this planet's core) sits inside the minable core-material shell.
            Assert.AreEqual(MaterialId.PlanetHeart, field.MaterialAt(Vector3.zero));
            Assert.AreEqual(EarthPlanetField.HeartRadiusFor(150), field.PlanetHeartRadius);
            int shell = 0;
            foreach (var axis in new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back })
                if (field.MaterialAt(axis * (field.PlanetHeartRadius + field.CoreRadius) * .5f) == MaterialId.CoreMaterial) shell++;
            Assert.GreaterOrEqual(shell, 5, "core material round the heart (at most one axis meets the heart-view window)");
            var count = new long[(int)MaterialId.PlanetHeart + 1];
            var shallowest = new float[count.Length];
            for (int i = 0; i < shallowest.Length; i++) shallowest[i] = float.MaxValue;
            int r = field.Extent;
            for (int x = -r; x < r; x += 2)
            for (int y = -r; y < r; y += 2)
            for (int z = -r; z < r; z += 2)
            {
                var p = new Vector3(x + .5f, y + .5f, z + .5f);
                var material = field.MaterialAt(p);
                count[(int)material] += 8;
                if (material != MaterialId.None) shallowest[(int)material] = Mathf.Min(shallowest[(int)material], field.Depth(p));
            }
            var report = new System.Text.StringBuilder();
            foreach (var m in new[] { MaterialId.Soil, MaterialId.Stone, MaterialId.CopperOre, MaterialId.IronOre, MaterialId.Quartz,
                MaterialId.Crystal, MaterialId.Titanium, MaterialId.Gold, MaterialId.AlienAlloy, MaterialId.CoreMaterial })
                report.Append(m).Append(' ').Append(count[(int)m].ToString("N0")).Append(" m³ ab ").Append(shallowest[(int)m].ToString("0.0")).Append(" m; ");
            TestContext.WriteLine(report.ToString());
            // Act order: copper near the surface, iron in the rock below, then titanium, gold, alien alloy, core.
            Assert.Less(shallowest[(int)MaterialId.CopperOre], 5);
            Assert.GreaterOrEqual(shallowest[(int)MaterialId.Titanium], EarthPlanetField.TitaniumDepth);
            Assert.GreaterOrEqual(shallowest[(int)MaterialId.Gold], EarthPlanetField.GoldDepth);
            Assert.GreaterOrEqual(shallowest[(int)MaterialId.AlienAlloy], EarthPlanetField.AlienDepth);
            Assert.Greater(count[(int)MaterialId.Titanium], 5000);
            Assert.Greater(count[(int)MaterialId.Gold], 500);
            Assert.Greater(count[(int)MaterialId.AlienAlloy], 100, "Rare, but present");
            Assert.Greater(count[(int)MaterialId.Crystal], 300, "Crystal caverns");
            Assert.Greater(count[(int)MaterialId.CoreMaterial], 15000);
            Assert.AreEqual(10, (int)MaterialId.Gold);
            Assert.AreEqual(13, (int)MaterialId.CoreMaterial);
            foreach (var material in new[] { MaterialId.Gold, MaterialId.Titanium, MaterialId.AlienAlloy, MaterialId.CoreMaterial })
            {
                Assert.IsTrue(material.IsTerrain());
                Assert.IsTrue(Program().Contains(material), $"{material} has a lift container");
            }
        }

        [Test]
        public void TheLargeWorldHasCavesBiomesAndAnUntouchedLandingSite()
        {
            var field = new EarthPlanetField(7219);
            Assert.Greater(field.CarveCount, 200, "Galleries, chambers, caverns and the underworld (generator 7)");
            var biomes = new HashSet<SurfaceBiome>();
            var random = new System.Random(3);
            for (int i = 0; i < 4000; i++)
            {
                var direction = new Vector3((float)random.NextDouble() * 2 - 1, (float)random.NextDouble() * 2 - 1, (float)random.NextDouble() * 2 - 1);
                if (direction.sqrMagnitude < .01f) continue;
                biomes.Add(field.BiomeAt(direction));
            }
            CollectionAssert.IsSupersetOf(biomes, new[] { SurfaceBiome.Meadow, SurfaceBiome.Highland, SurfaceBiome.MushroomForest,
                SurfaceBiome.RockField, SurfaceBiome.Shore, SurfaceBiome.CrystalSteppe, SurfaceBiome.GlowMarsh,
                SurfaceBiome.TentacleJungle, SurfaceBiome.SporeFields, SurfaceBiome.DeepForest });
            // The landing site (and the base beside it) stands on solid ground without caves below.
            Vector3 spawn = field.SpawnDirection;
            Assert.AreEqual(SurfaceBiome.Meadow, field.BiomeAt(spawn));
            Vector3 side = Vector3.Cross(spawn, Vector3.right).normalized;
            Vector3 site = (spawn * field.Radius + side * 22).normalized;
            for (float d = 2; d < 12; d += 1)
                Assert.Greater(field.Density(site * (field.SurfaceRadius(site) - d)), 0, $"Ground below the base site at {d} m");
        }

        [Test]
        public void VersionFiveArraysGrowForTheDeepMaterials()
        {
            var state = new ExpeditionSnapshot
            {
                version = 5, host = new MinerSnapshot { amounts = new long[10] }, guest = new MinerSnapshot { amounts = new long[10] },
                freight = new FreightSnapshot { deliveredByMaterial = new long[10], loadsByMaterial = new long[10] }
            };
            state.freight.deliveredByMaterial[(int)MaterialId.Crystal] = 3 * Unit;
            state.Upgrade(TestFreight.Act1());
            Assert.AreEqual(HarvestInventory.MaterialSlots, state.host.amounts.Length);
            Assert.AreEqual(14, state.freight.loadsByMaterial.Length);
            Assert.AreEqual(3 * Unit, state.freight.deliveredByMaterial[(int)MaterialId.Crystal]);
        }

        [Test]
        public void VersionFourArraysGrowForCrystal()
        {
            var state = new ExpeditionSnapshot
            {
                version = 4, host = new MinerSnapshot { amounts = new long[9] }, guest = new MinerSnapshot { amounts = new long[9] },
                freight = new FreightSnapshot { deliveredByMaterial = new long[9], loadsByMaterial = new long[9] }
            };
            state.freight.deliveredByMaterial[(int)MaterialId.Biomass] = 2 * Unit;
            state.Upgrade(TestFreight.Act1());
            Assert.AreEqual(ExpeditionSnapshot.CurrentVersion, state.version);
            Assert.AreEqual(HarvestInventory.MaterialSlots, state.freight.deliveredByMaterial.Length);
            Assert.AreEqual(2 * Unit, state.freight.deliveredByMaterial[(int)MaterialId.Biomass]);
            Assert.AreEqual(HarvestInventory.MaterialSlots, state.host.amounts.Length);
            Assert.IsTrue(MaterialId.Crystal.IsTerrain());
        }
    }
}
