using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PlanetHarvest.Planets;
using PlanetHarvest.Progression;
using PlanetHarvest.UI;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Landmarks of the sea floor: derived from the world alone, hidden under the original water line, standing on the bed,
    /// and found by the falling water exactly once.
    /// </summary>
    public class SeabedFindsTests
    {
        private const string Key = "finds-test";
        private static SeabedFinds.Place[] places;
        private static SeabedFinds.Place[] Places => places ??= SeabedFinds.Choose(ShippedWorld.Field, Key);

        private sealed class Water : IWaterBodies
        {
            public readonly float[] Lines;
            public Water(EarthPlanetField field)
            {
                Lines = new float[field.Lakes.Count];
                for (int i = 0; i < Lines.Length; i++) Lines[i] = field.LevelOf(i);
            }
            public int BodyAt(Vector3 direction) => -1;
            public float GroundRadius(Vector3 direction) => 0;
            public float Top(int body) => Lines[body];
            public float Bed(int body) => 0;
            public float Level(int body) => Lines[body];
            public float FillAt(int body, float waterLine) => 0;
        }

        [Test]
        public void EveryLandmarkStandsOnceAndTheSameEverywhere()
        {
            CollectionAssert.AreEquivalent(SeabedSpecs.All.Select(s => s.Model), Places.Select(p => p.Model));
            var again = SeabedFinds.Choose(ShippedWorld.Field, Key);
            Assert.AreEqual(Places.Length, again.Length);
            for (int i = 0; i < again.Length; i++)
            {
                Assert.AreEqual(Places[i].Model, again[i].Model);
                Assert.AreEqual(Places[i].Position, again[i].Position);
                Assert.AreEqual(Places[i].Rotation, again[i].Rotation);
            }
            Assert.Greater(Places.Select(p => p.Body).Distinct().Count(), 1, "sea and a lake");
        }

        [Test]
        public void TheyLieUnderTheOriginalLineWithTheFoundationInTheGround()
        {
            var field = ShippedWorld.Field;
            foreach (var place in Places)
            {
                Assert.AreEqual(place.Body, field.WaterBodyAt(place.Position.normalized), place.Model);
                Assert.Less(place.Position.magnitude + place.Spec.Height, field.LevelOf(place.Body), place.Model + " is hidden by the untouched water");
                Assert.LessOrEqual(StructureSiting.LargestGap(place.Spec, place.Position, place.Rotation, field.SurfaceRadius), 0, place.Model);
                Assert.Less(Vector3.Angle(place.Rotation * Vector3.up, place.Position), .1f, "upright");
            }
        }

        [Test]
        public void TheClearingRoundALandmarkNeverReachesTheShore()
        {
            // Plants keep SeabedFindsView.Clearing metres away from a landmark. That must stay a matter of the sea bed: if the
            // clearing reached ground the land rule plants on, forests that every older save knows would lose plants.
            var field = ShippedWorld.Field;
            foreach (var place in Places)
            {
                float level = field.LevelOf(place.Body), halfX = place.Spec.HalfX + SeabedFindsView.Clearing, halfZ = place.Spec.HalfZ + SeabedFindsView.Clearing;
                float shallowest = float.MaxValue;
                for (float x = -halfX; x <= halfX + .01f; x += 1.5f)
                    for (float z = -halfZ; z <= halfZ + .01f; z += 1.5f)
                    {
                        Vector3 direction = (place.Position + place.Rotation * new Vector3(x, 0, z)).normalized;
                        shallowest = Mathf.Min(shallowest, level - field.SurfaceRadius(direction));
                    }
                Assert.Greater(shallowest, PlanetHarvest.Planets.Flora.FloraField.SeabedDepth, place.Model + ": the whole clearing is sea bed");
            }
        }

        [Test]
        public void TheyKeepAwayFromRuinsTheLandingSiteAndEachOther()
        {
            var field = ShippedWorld.Field;
            Vector3 landing = field.SpawnDirection * field.SurfaceRadius(field.SpawnDirection);
            for (int i = 0; i < Places.Length; i++)
            {
                var place = Places[i];
                Assert.Greater((place.Position - landing).magnitude, 100, place.Model);
                foreach (var ruin in field.Baked.Structures)
                    if (StructureSpecs.TryGet(ruin.Model, out var spec))
                        Assert.IsFalse(StructureSiting.Overlap(place.Spec, place.Position, place.Rotation, spec, ruin.Position, ruin.Rotation), place.Model);
                for (int k = 0; k < i; k++)
                    Assert.GreaterOrEqual((place.Position - Places[k].Position).magnitude, SeabedFinds.NarrowSpacing - 10, place.Model);
            }
        }

        [Test]
        public void FallingWaterFindsEachLandmarkOnceAndTheDeepOnesLater()
        {
            var field = ShippedWorld.Field;
            var water = new Water(field);
            var finds = new SeabedDiscovery(Places);
            finds.Settle(water);
            Assert.IsFalse(finds.TryNext(water, out _), "nothing is found in the untouched world");
            var order = new List<int>();
            for (float fall = 0; fall < 32; fall += .5f)
            {
                for (int i = 0; i < water.Lines.Length; i++) water.Lines[i] = field.LevelOf(i) - fall;
                while (finds.TryNext(water, out int find))
                {
                    Assert.GreaterOrEqual(fall, SeabedFinds.FirstFall);
                    Assert.IsTrue(finds.IsDiscovered(find));
                    order.Add(find);
                }
            }
            Assert.AreEqual(finds.Count, order.Count, "an empty sea shows everything");
            CollectionAssert.AllItemsAreUnique(order);
            Assert.AreEqual(finds.Count, finds.Revision);
            // Rising water does not take a find back while the game runs.
            for (int i = 0; i < water.Lines.Length; i++) water.Lines[i] = field.LevelOf(i);
            Assert.IsFalse(finds.TryNext(water, out _));
            Assert.IsTrue(finds.IsDiscovered(0));
        }

        [Test]
        public void ALoadedGameKnowsWhatLiesDryWithoutNews()
        {
            var field = ShippedWorld.Field;
            var water = new Water(field);
            for (int i = 0; i < water.Lines.Length; i++) water.Lines[i] = field.LevelOf(i) - 40;
            var finds = new SeabedDiscovery(Places);
            finds.Settle(water);
            Assert.IsFalse(finds.TryNext(water, out _));
            for (int i = 0; i < finds.Count; i++) Assert.IsTrue(finds.IsDiscovered(i));
            // Another state, loaded into the running game.
            for (int i = 0; i < water.Lines.Length; i++) water.Lines[i] = field.LevelOf(i);
            finds.Settle(water);
            for (int i = 0; i < finds.Count; i++) Assert.IsFalse(finds.IsDiscovered(i));
        }

        [Test]
        public void ThePlaceUnderTheCrosshairBelongsToItsLandmark()
        {
            var finds = new SeabedDiscovery(Places);
            for (int i = 0; i < finds.Count; i++)
            {
                var place = finds.PlaceOf(i);
                Assert.AreEqual(i, finds.At(place.Position + place.Position.normalized * 3, 1));
                Assert.AreEqual(-1, finds.At(place.Position + place.Rotation * Vector3.right * (place.Spec.HalfX + 3), 1));
            }
        }

        [Test]
        public void TheCardShowsALandmarkUnlessSomethingOfTheCrewIsInFront()
        {
            var context = new GuideContext { OnPlanet = true, FindName = "Sondenwrack" };
            Assert.IsTrue(ActionGuide.ShowsFind(context));
            context.AimsPlant = true;
            Assert.IsFalse(ActionGuide.ShowsFind(context), "the coral in front");
            context.AimsPlant = false;
            context.SiteName = "Leuchtturm";
            Assert.IsFalse(ActionGuide.ShowsFind(context), "one card at a time");
            context.SiteName = context.FindName = null;
            Assert.IsFalse(ActionGuide.ShowsFind(context));
        }

        [Test]
        public void AWorldWithoutABakeHasNoLandmarks()
        {
            Assert.AreEqual(0, SeabedFinds.Choose(null, Key).Length);
            Assert.AreEqual(0, new SeabedDiscovery(null).Count);
        }

        [Test]
        public void EveryLandmarkHasANameAndADescriptionInBothLanguages()
        {
            var keys = new HashSet<string>(Localization.All.Select(e => e.Key));
            foreach (var spec in SeabedSpecs.All)
            {
                Assert.IsTrue(keys.Contains(FindText.NamePrefix + spec.Model), spec.Model);
                Assert.IsTrue(keys.Contains(FindText.AboutPrefix + spec.Model), spec.Model);
            }
        }

        [Test]
        public void TheTableFollowsTheManifestsOfTheKit()
        {
            int read = 0;
            foreach (var spec in SeabedSpecs.All)
            {
                string path = Path.GetFullPath($"Tools/Blender/staedte/manifest/{spec.Model}.json");
                if (!File.Exists(path)) continue;
                var manifest = JsonUtility.FromJson<Manifest>(File.ReadAllText(path));
                Assert.AreEqual(manifest.half[0], spec.HalfX, .002f, spec.Model + ": Maße aus Manifesten übernehmen");
                Assert.AreEqual(manifest.half[1], spec.HalfZ, .002f, spec.Model);
                Assert.AreEqual(manifest.height, spec.Height, .002f, spec.Model);
                Assert.AreEqual(manifest.foundation, spec.Foundation, .002f, spec.Model);
                read++;
            }
            if (read == 0) Assert.Ignore("The models of the sea floor have not been exported yet.");
        }

        [System.Serializable] private sealed class Manifest
        {
            public float[] half;
            public float height, foundation;
        }
    }
}
