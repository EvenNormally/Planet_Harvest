using System;
using NUnit.Framework;
using PlanetHarvest.Audio;
using PlanetHarvest.Planets;

namespace PlanetHarvest.Tests
{
    /// <summary>The mix of the ambience: which beds a place has and how they give way to each other.</summary>
    public sealed class AmbienceMixTests
    {
        private static float[] Weigh(AmbiencePlace place)
        {
            var weights = new float[AmbienceMix.Beds];
            AmbienceMix.Weigh(place, weights);
            return weights;
        }

        private static float Of(AmbiencePlace place, AmbienceBed bed) => Weigh(place)[(int)bed];

        private static AmbiencePlace In(SurfaceBiome biome)
        {
            var place = AmbiencePlace.Open;
            place.Height = 1.7f;
            place.Add(biome, 1);
            return place;
        }

        private static void OnlyBed(AmbiencePlace place, AmbienceBed bed)
        {
            var weights = Weigh(place);
            for (int i = 0; i < weights.Length; i++)
                if (i == (int)bed) Assert.Greater(weights[i], .7f, bed.ToString());
                else Assert.AreEqual(0, weights[i], ((AmbienceBed)i).ToString());
        }

        [Test]
        public void EveryBedHasASoundOfItsOwn()
        {
            Assert.AreEqual(Enum.GetValues(typeof(AmbienceBed)).Length, AmbienceMix.Beds);
            for (int i = 0; i < AmbienceMix.Beds; i++)
            {
                Assert.AreNotEqual(SoundId.None, AmbienceMix.SoundOf((AmbienceBed)i));
                for (int k = 0; k < i; k++) Assert.AreNotEqual(AmbienceMix.SoundOf((AmbienceBed)k), AmbienceMix.SoundOf((AmbienceBed)i));
            }
        }

        [TestCase(SurfaceBiome.Meadow, AmbienceBed.Meadow)]
        [TestCase(SurfaceBiome.DeepForest, AmbienceBed.Forest)]
        [TestCase(SurfaceBiome.MushroomForest, AmbienceBed.Mushroom)]
        [TestCase(SurfaceBiome.SporeFields, AmbienceBed.Mushroom)]
        [TestCase(SurfaceBiome.GlowMarsh, AmbienceBed.Marsh)]
        [TestCase(SurfaceBiome.CrystalSteppe, AmbienceBed.Crystal)]
        public void LifeLeadsAndTheWindLiesUnderIt(SurfaceBiome biome, AmbienceBed bed)
        {
            var weights = Weigh(In(biome));
            float wind = weights[(int)AmbienceBed.WindOpen] + weights[(int)AmbienceBed.WindHigh];
            Assert.Greater(weights[(int)bed], .7f);
            // Under a canopy the wind stays out, on open ground it lies under the life (#577).
            Assert.That(wind, Is.InRange(.15f, .65f));
            int heard = 0;
            foreach (float weight in weights)
            {
                Assert.That(weight, Is.InRange(0f, 1f));
                if (weight > 0) heard++;
            }
            Assert.LessOrEqual(heard, 3, "a place is a few beds, not all of them");
        }

        [Test]
        public void TheJungleIsForestWithSomeMarsh()
        {
            var place = In(SurfaceBiome.TentacleJungle);
            Assert.Greater(Of(place, AmbienceBed.Forest), .5f);
            Assert.That(Of(place, AmbienceBed.Marsh), Is.InRange(.15f, .35f));
        }

        /// <summary>#577: the forest is a quiet place, and where biomes meet one of them leads.</summary>
        [Test]
        public void TheForestIsNotDrownedInWindAndNeighbours()
        {
            var forest = Weigh(In(SurfaceBiome.DeepForest));
            Assert.Less(forest[(int)AmbienceBed.WindOpen] + forest[(int)AmbienceBed.WindHigh], .3f);
            var border = AmbiencePlace.Open;
            border.Height = 1.7f;
            border.Add(SurfaceBiome.DeepForest, .7f);
            border.Add(SurfaceBiome.MushroomForest, .3f);
            Assert.AreEqual(.7f, Of(border, AmbienceBed.Forest), .01f);
            Assert.Less(Of(border, AmbienceBed.Mushroom), .15f);
        }

        /// <summary>#578: on the meadow of the start region the wind stays well under the meadow.</summary>
        [Test]
        public void TheStartMeadowHasLittleWind()
        {
            var meadow = Weigh(In(SurfaceBiome.Meadow));
            Assert.AreEqual(1, meadow[(int)AmbienceBed.Meadow], .001f);
            Assert.That(meadow[(int)AmbienceBed.WindOpen], Is.InRange(.2f, .45f));
        }

        [Test]
        public void HighGroundAndHeightHaveTheHighWind()
        {
            OnlyBed(In(SurfaceBiome.RockField), AmbienceBed.WindHigh);
            OnlyBed(In(SurfaceBiome.Shore), AmbienceBed.WindOpen);
            var place = In(SurfaceBiome.DeepForest);
            place.Height = 100;
            OnlyBed(place, AmbienceBed.WindHigh);
            place.Height = 900;
            OnlyBed(place, AmbienceBed.Space);
        }

        [Test]
        public void AFelledForestFallsSilentAndLetsTheWindIn()
        {
            var forest = In(SurfaceBiome.DeepForest);
            var felled = forest;
            felled.Plants = 0;
            Assert.Less(Of(felled, AmbienceBed.Forest), .3f * Of(forest, AmbienceBed.Forest));
            Assert.Greater(Of(felled, AmbienceBed.WindOpen), Of(forest, AmbienceBed.WindOpen));
        }

        [Test]
        public void ShoresFadeWithTheDistanceToTheWaterLine()
        {
            float before = 1.01f;
            for (int metres = 0; metres <= 60; metres += 5)
            {
                var place = In(SurfaceBiome.Shore);
                place.Sea = metres;
                float now = Of(place, AmbienceBed.ShoreSea);
                Assert.LessOrEqual(now, before, metres + " m");
                before = now;
            }
            Assert.AreEqual(0, before);
            var beach = In(SurfaceBiome.Shore);
            beach.Sea = beach.Lake = 1;
            Assert.AreEqual(1, Of(beach, AmbienceBed.ShoreSea), .001f);
            Assert.AreEqual(1, Of(beach, AmbienceBed.ShoreLake), .001f);
            beach.Sea = beach.Lake = float.PositiveInfinity;
            Assert.AreEqual(0, Of(beach, AmbienceBed.ShoreSea), "pumped dry");
            beach.OnSea = true;
            Assert.Greater(Of(beach, AmbienceBed.ShoreSea), .3f, "far out the swell is still there");
        }

        [Test]
        public void UndergroundTheCaveTakesOverAndGivesWayToTheDeep()
        {
            var cave = In(SurfaceBiome.DeepForest);
            cave.Height = -20;
            cave.Depth = 20;
            cave.DepthShare = .06f;
            cave.Enclosed = 1;
            OnlyBed(cave, AmbienceBed.Cave);
            var deep = cave;
            deep.Depth = 280;
            deep.DepthShare = .88f;
            Assert.Greater(Of(deep, AmbienceBed.Deep), .9f);
            Assert.Less(Of(deep, AmbienceBed.Cave), .2f);
            deep.Enclosed = 0;
            Assert.Greater(Of(deep, AmbienceBed.Deep), .5f, "the heart is felt under the open sky too");
            var pit = cave;
            pit.Enclosed = 0;
            Assert.AreEqual(0, Of(pit, AmbienceBed.Cave), "an open pit is no cave");
            Assert.That(Of(pit, AmbienceBed.WindOpen), Is.InRange(.3f, Of(In(SurfaceBiome.Shore), AmbienceBed.WindOpen)));
        }

        [Test]
        public void TheStationIsAlone()
        {
            var place = In(SurfaceBiome.DeepForest);
            place.Height = 900;
            place.Aboard = true;
            OnlyBed(place, AmbienceBed.Station);
        }

        [Test]
        public void UnderWaterEverythingElseIsNearlyGone()
        {
            var place = In(SurfaceBiome.Shore);
            place.OnSea = true;
            place.Sea = 10;
            place.Height = -.5f;
            place.WaterOver = .5f;
            var weights = Weigh(place);
            Assert.Greater(weights[(int)AmbienceBed.Underwater], .7f);
            for (int i = 0; i < weights.Length; i++)
                if (i != (int)AmbienceBed.Underwater) Assert.LessOrEqual(weights[i], AmbienceMix.Drowned, ((AmbienceBed)i).ToString());
        }

        [Test]
        public void GustsComeMoreOftenHighUp()
        {
            Assert.AreEqual(24, AmbienceMix.GustWait(0, 0), .001f);
            Assert.AreEqual(50, AmbienceMix.GustWait(0, 1), .001f);
            Assert.AreEqual(8, AmbienceMix.GustWait(1, 0), .001f);
            Assert.AreEqual(16, AmbienceMix.GustWait(1, 1), .001f);
        }
    }
}
