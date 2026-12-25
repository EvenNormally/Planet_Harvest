using NUnit.Framework;
using PlanetHarvest.Audio;
using PlanetHarvest.Planets;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>What the ambience finds out about a place: current water lines, height, depth, closed sky.</summary>
    public sealed class AmbienceScanTests
    {
        /// <summary>A point <paramref name="metres"/> beside the middle of the mountain lake, <paramref name="height"/> above ground or water.</summary>
        private static Vector3 ByTheLake(EarthPlanetField field, float metres, float height)
        {
            Vector3 centre = field.Lakes[0].Direction, side = Vector3.Cross(centre, Vector3.forward).normalized;
            Vector3 direction = (centre + side * (metres / field.Radius)).normalized;
            return direction * (Mathf.Max(field.SurfaceRadius(direction), field.LevelOf(0)) + height);
        }

        private static AmbiencePlace Survey(EarthPlanetField field, WaterLevels water, VoxelData ground, Vector3 ear)
        {
            var scan = new AmbienceScan();
            scan.Survey(field, water, ground, ear);
            return scan.Place;
        }

        [Test]
        public void ALookIsFinishedAfterItsSteps()
        {
            var field = new EarthPlanetField(7219, 48);
            var scan = new AmbienceScan();
            Vector3 ear = field.SpawnDirection * (field.SurfaceRadius(field.SpawnDirection) + 1.7f);
            for (int look = 0; look < 2; look++)
                for (int i = 1; i <= AmbienceScan.Spokes; i++)
                    Assert.AreEqual(i == AmbienceScan.Spokes, scan.Step(field, null, null, ear), "step " + i);
            Assert.AreEqual(1.7f, scan.Place.Height, .01f);
            Assert.AreEqual(0, scan.Place.Depth);
            Assert.AreEqual(0, scan.Place.Enclosed);
            Assert.IsTrue(float.IsPositiveInfinity(scan.Place.Sea) && float.IsPositiveInfinity(scan.Place.Lake), "no water known");
        }

        [Test]
        public void TheShoreFollowsTheWaterLineAndIsGoneWithTheWater()
        {
            var field = new EarthPlanetField(7219);
            var water = new WaterLevels(field);
            var middle = Survey(field, water, null, ByTheLake(field, 0, 1.7f));
            Assert.IsTrue(middle.OnLake);
            Assert.IsFalse(middle.OnSea);
            Assert.AreEqual(1.7f, middle.Height, .05f, "over the water line, not over the bed");
            Assert.That(middle.Lake, Is.InRange(4f, 12f));

            Vector3 bank = ByTheLake(field, 15, 1.7f);
            var full = Survey(field, water, null, bank);
            Assert.IsFalse(full.OnLake);
            Assert.That(full.Lake, Is.InRange(3f, 12f));
            water.SetFill(0, .3f);
            Assert.Greater(Survey(field, water, null, bank).Lake, full.Lake, "the water line draws back");
            water.SetFill(0, 0);
            Assert.Greater(Survey(field, water, null, bank).Lake, AmbienceMix.LakeReach, "no water, no waves");
            Assert.IsFalse(Survey(field, water, null, ByTheLake(field, 0, 1.7f)).OnLake);
        }

        [Test]
        public void TheSeaOfTheShippedWorldIsASea()
        {
            var field = ShippedWorld.Field;
            var water = new WaterLevels(field);
            int sea = field.SeaIndex;
            Vector3 deep = default;
            for (int i = 0; i < 20000 && deep == default; i++)
            {
                Vector3 d = ShippedWorld.Fibonacci(i, 20000);
                if (field.WaterBodyAt(d) == sea && field.LevelOf(sea) - field.SurfaceRadius(d) > 15) deep = d;
            }
            Assert.AreNotEqual(default(Vector3), deep);
            Vector3 ear = deep * (field.LevelOf(sea) + 2);
            var place = Survey(field, water, null, ear);
            Assert.IsTrue(place.OnSea);
            Assert.AreEqual(2, place.Height, .05f);
            water.SetFill(sea, 0);
            place = Survey(field, water, null, ear);
            Assert.IsFalse(place.OnSea);
            Assert.Greater(place.Height, 15, "over the dry bed");
            Assert.IsTrue(float.IsPositiveInfinity(place.Sea));
        }

        [Test]
        public void RockClosesTheSkyAlsoInAnOpenShaft()
        {
            var field = new EarthPlanetField(7219, 48);
            var ground = new VoxelData(field);
            Vector3 up = field.CrystalUp;
            float surface = field.SurfaceRadius(up);
            // The shaft leads from the surface straight down into the crystal cave.
            Vector3 ear = up * (surface - 8);
            Assert.IsTrue(AmbienceScan.Opens(ground, ear, up, surface + 1), "up the shaft one sees the sky");
            Assert.IsFalse(AmbienceScan.Opens(ground, ear, Vector3.Cross(up, Vector3.up).normalized, surface + 1), "beside it is rock");
            var place = Survey(field, null, ground, ear);
            Assert.AreEqual(8, place.Depth, .05f);
            Assert.That(place.DepthShare, Is.InRange(.05f, .5f));
            Assert.Greater(place.Enclosed, .8f);
            Assert.AreEqual(0, Survey(field, null, ground, up * (surface + 1.7f)).Enclosed);
        }
    }
}
