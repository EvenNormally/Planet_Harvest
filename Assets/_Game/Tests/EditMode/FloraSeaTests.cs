using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Planets;
using PlanetHarvest.Planets.Flora;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Plants on the beds of seas and lakes: only below the original water line, the same on every machine, in stands with
    /// bare sand between them, and without any effect on what grows on land.
    /// </summary>
    public class FloraSeaTests
    {
        private const string Key = "flora-sea-test";

        private static bool Underwater(in PlantInfo plant) => plant.Species >= (int)FloraSpecies.Kelp_Giant;

        private static float Depth(EarthPlanetField field, Vector3 up)
        {
            int body = field.WaterBodyAt(up);
            return body < 0 ? float.MinValue : field.LevelOf(body) - field.SurfaceRadius(up);
        }

        [Test]
        public void TheLandGrowsExactlyTheSameWithAndWithoutTheSeaFloor()
        {
            var with = new FloraMap(ShippedWorld.Field, Key);
            var without = new FloraMap(ShippedWorld.Field, Key, null, null, false);
            List<PlantInfo> all = new List<PlantInfo>(), land = new List<PlantInfo>();
            int compared = 0, sea = 0;
            // Every sector: a saved game stores felled plants by their slot.
            for (int sector = 0; sector < with.SectorCount; sector++)
            {
                FloraField.Plants(with, sector, all);
                FloraField.Plants(without, sector, land);
                int at = 0;
                foreach (var plant in all)
                {
                    if (Underwater(plant)) { sea++; continue; }
                    Assert.Less(at, land.Count, "no additional plant on land");
                    var other = land[at++];
                    if (!plant.Id.Equals(other.Id) || plant.Species != other.Species || plant.Variant != other.Variant || plant.Position != other.Position ||
                        plant.Up != other.Up || plant.Yaw != other.Yaw || plant.Scale != other.Scale || plant.Height != other.Height ||
                        plant.Radius != other.Radius || plant.Solid != other.Solid || plant.Yield != other.Yield || plant.Toughness != other.Toughness)
                        Assert.Fail($"plant {plant.Id.Sector}/{plant.Id.Index} changed");
                    compared++;
                }
                Assert.AreEqual(land.Count, at, "no plant on land is lost");
            }
            Assert.Greater(compared, 100000);
            Assert.That(sea, Is.InRange(15000, 60000), "plants on the sea floor");
        }

        [Test]
        public void SeaPlantsStandBelowTheOriginalLineAndNeverBreakTheSurface()
        {
            var field = ShippedWorld.Field;
            var map = new FloraMap(field, Key);
            var plants = new List<PlantInfo>();
            var seen = new int[FloraField.SpeciesCount];
            for (int sector = 0; sector < map.SectorCount; sector += 3)
            {
                FloraField.Plants(map, sector, plants);
                foreach (var plant in plants)
                {
                    float depth = Depth(field, plant.Position.normalized);
                    if (!Underwater(plant)) { Assert.Less(depth, .85f, "land plants keep out of deep water"); continue; }
                    seen[plant.Species]++;
                    Assert.Greater(depth, FloraField.SeabedDepth - .05f, "deeper than the reeds");
                    Assert.Less(plant.Height, depth, "stays below the untouched surface");
                    if (plant.Species == (int)FloraSpecies.Kelp_Giant) Assert.That(depth, Is.InRange(7f, 21.5f), "kelp grows at medium depth");
                    if (plant.Species == (int)FloraSpecies.Coral_Fan || plant.Species == (int)FloraSpecies.Coral_Organ)
                        Assert.Less(depth, 16.5f, "corals need light");
                }
            }
            for (int s = (int)FloraSpecies.Kelp_Giant; s <= (int)FloraSpecies.Shell_Spire; s++)
                Assert.Greater(seen[s], 100, ((FloraSpecies)s).ToString());
        }

        [Test]
        public void TheSeaFloorIsPlantedInStandsWithBareSandBetween()
        {
            var field = ShippedWorld.Field;
            var map = new FloraMap(field, Key);
            var plants = new List<PlantInfo>();
            int bare = 0, dense = 0, sectors = 0;
            for (int sector = 0; sector < map.SectorCount; sector++)
            {
                // Sectors that lie in deep water as a whole.
                Vector3 centre = map.Centre(sector), side = Vector3.Cross(centre, Mathf.Abs(centre.y) < .9f ? Vector3.up : Vector3.right).normalized;
                Vector3 front = Vector3.Cross(centre, side);
                bool under = Depth(field, centre) > 3;
                for (int k = 0; k < 4 && under; k++)
                    under = Depth(field, (centre + ((k & 1) == 0 ? side : -side) * .045f + ((k & 2) == 0 ? front : -front) * .045f).normalized) > 3;
                if (!under) continue;
                sectors++;
                int count = FloraField.Plants(map, sector, plants);
                if (count < 10) bare++;
                if (count > 80) dense++;
            }
            Assert.Greater(sectors, 200, "precondition: open water");
            Assert.Greater(bare, sectors / 6, "sand between the stands");
            Assert.Greater(dense, sectors / 25, "reefs worth finding");
        }

        [Test]
        public void ReservedGroundUnderWaterStaysClearAndMissingModelsDoNotGrow()
        {
            var field = ShippedWorld.Field;
            var open = new FloraMap(field, Key);
            var plants = new List<PlantInfo>();
            Vector3 reef = Vector3.zero;
            for (int sector = 0; sector < open.SectorCount && reef == Vector3.zero; sector++)
            {
                FloraField.Plants(open, sector, plants);
                foreach (var plant in plants) if (plant.Species == (int)FloraSpecies.Coral_Organ) { reef = plant.Position; break; }
            }
            Assert.AreNotEqual(Vector3.zero, reef, "precondition: a reef");
            var traits = FloraTraits.Defaults();
            traits[(int)FloraSpecies.Coral_Fan].Available = false;
            var map = new FloraMap(field, Key, traits, p => (p - reef).sqrMagnitude < 64);
            var sectors = new List<int>();
            map.SectorsAround(reef, 30, sectors);
            foreach (int sector in sectors)
            {
                FloraField.Plants(map, sector, plants);
                foreach (var plant in plants)
                {
                    Assert.Greater((plant.Position - reef).magnitude, 7.5f);
                    Assert.AreNotEqual((int)FloraSpecies.Coral_Fan, plant.Species);
                }
            }
        }

        [Test]
        public void TheTableKnowsWhichSpeciesGrowUnderWater()
        {
            var rows = FloraTraits.Defaults();
            Assert.AreEqual(FloraField.SpeciesCount, rows.Length);
            // Values are save format: the sea was appended after the reeds.
            Assert.AreEqual(15, (int)FloraSpecies.Reed_Clump);
            Assert.AreEqual(16, (int)FloraSpecies.Kelp_Giant);
            Assert.AreEqual(22, (int)FloraSpecies.Shell_Spire);
            for (int i = 0; i < rows.Length; i++)
            {
                Assert.AreEqual(i, (int)rows[i].Species);
                Assert.AreEqual(i >= 16, rows[i].Underwater, rows[i].Species.ToString());
            }
        }
    }
}
