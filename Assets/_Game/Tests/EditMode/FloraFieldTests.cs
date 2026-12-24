using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Planets;
using PlanetHarvest.Planets.Flora;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// The vegetation as a pure function of the world: the same plants on every machine, clear areas, density per biome,
    /// room between trunks, the set of felled plants and the ray test of the tools.
    /// </summary>
    public class FloraFieldTests
    {
        private const string Key = "flora-test";

        private static FloraMap Shipped(Func<Vector3, bool> reserved = null) => new FloraMap(ShippedWorld.Field, Key, null, reserved);

        /// <summary>Sectors spread evenly over the planet.</summary>
        private static IEnumerable<int> Sample(FloraMap map, int count)
        {
            int step = Mathf.Max(1, map.SectorCount / count);
            for (int s = 0; s < map.SectorCount; s += step) yield return s;
        }

        [Test]
        public void TheSameWorldGrowsTheSamePlantsAndAnotherWorldOthers()
        {
            var a = Shipped();
            var b = Shipped();
            var other = new FloraMap(ShippedWorld.Field, Key + "2");
            var first = new List<PlantInfo>();
            var second = new List<PlantInfo>();
            int plants = 0, moved = 0;
            foreach (int sector in Sample(a, 60))
            {
                FloraField.Plants(a, sector, first);
                FloraField.Plants(b, sector, second);
                Assert.AreEqual(first.Count, second.Count);
                for (int i = 0; i < first.Count; i++)
                {
                    Assert.AreEqual(first[i].Id, second[i].Id);
                    Assert.AreEqual(first[i].Species, second[i].Species);
                    Assert.AreEqual(first[i].Variant, second[i].Variant);
                    Assert.AreEqual(first[i].Position, second[i].Position);
                    Assert.AreEqual(first[i].Yaw, second[i].Yaw);
                }
                plants += first.Count;
                FloraField.Plants(other, sector, second);
                if (first.Count != second.Count) moved++;
            }
            Assert.Greater(plants, 1000, "the planet is overgrown");
            Assert.Greater(moved, 10, "the world identity is part of the seed");
        }

        [Test]
        public void IdsAreSortedUniqueAndBelongToTheirSector()
        {
            var map = Shipped();
            var plants = new List<PlantInfo>();
            foreach (int sector in Sample(map, 60))
            {
                FloraField.Plants(map, sector, plants);
                int last = -1;
                foreach (var plant in plants)
                {
                    Assert.AreEqual(sector, plant.Id.Sector);
                    Assert.Greater(plant.Id.Index, last);
                    Assert.Less(plant.Id.Index, FloraField.SlotsPerSector);
                    last = plant.Id.Index;
                    Assert.Greater(Vector3.Dot(plant.Up, plant.Position.normalized), .6f, "grows away from the planet");
                    Assert.Greater(plant.Height, .1f);
                    Assert.Greater(plant.Yield, 0);
                    Assert.Greater(plant.Toughness, 0);
                }
            }
        }

        [Test]
        public void SectorsCoverThePlanetAndTheSearchFindsEveryNeighbour()
        {
            var map = Shipped();
            for (int s = 0; s < map.SectorCount; s++) Assert.AreEqual(s, map.SectorOf(map.Centre(s)));
            var near = new List<int>();
            var random = new System.Random(5);
            for (int i = 0; i < 2000; i++)
            {
                Vector3 up = new Vector3((float)random.NextDouble() - .5f, (float)random.NextDouble() - .5f, (float)random.NextDouble() - .5f).normalized;
                Vector3 p = up * map.Ground.Radius;
                near.Clear();
                map.SectorsAround(p, 12, near);
                Vector3 side = Vector3.Cross(up, Mathf.Abs(up.y) < .9f ? Vector3.up : Vector3.right).normalized;
                CollectionAssert.AllItemsAreUnique(near);
                Assert.LessOrEqual(near.Count, 9);
                for (int k = 0; k < 16; k++)
                {
                    Vector3 rim = p + Quaternion.AngleAxis(k * 22.5f, up) * side * 11.5f;
                    Assert.Contains(map.SectorOf(rim), near);
                }
            }
        }

        [Test]
        public void LandingSiteReservedGroundAndDeepWaterStayClear()
        {
            var field = ShippedWorld.Field;
            Vector3 ruin = Vector3.zero;
            var open = Shipped();
            var plants = new List<PlantInfo>();
            foreach (int sector in Sample(open, 200))
                if (FloraField.Plants(open, sector, plants) > 60) { ruin = plants[30].Position; break; }
            Assert.AreNotEqual(Vector3.zero, ruin, "precondition: a wooded sector");
            const float footprint = 9;
            var map = Shipped(p => (p - ruin).sqrMagnitude < footprint * footprint);
            var sectors = new List<int>();
            map.SectorsAround(ruin, footprint + 2, sectors);
            int around = 0;
            foreach (int sector in sectors)
            {
                FloraField.Plants(map, sector, plants);
                around += plants.Count;
                foreach (var plant in plants) Assert.Greater((plant.Position - ruin).magnitude, footprint - .5f, "ruin");
            }
            Assert.Greater(around, 0, "the wood goes on beside it");

            sectors.Clear();
            Vector3 landing = field.SpawnDirection * field.SurfaceRadius(field.SpawnDirection);
            map.SectorsAround(landing, FloraField.LandingClearing + 5, sectors);
            foreach (int sector in sectors)
            {
                FloraField.Plants(map, sector, plants);
                foreach (var plant in plants)
                    Assert.Greater(Vector3.Angle(plant.Position, landing) * Mathf.Deg2Rad * field.Radius, FloraField.LandingClearing - .5f, "landing site");
            }

            foreach (int sector in Sample(map, 300))
            {
                FloraField.Plants(map, sector, plants);
                foreach (var plant in plants)
                {
                    Vector3 up = plant.Position.normalized;
                    int body = field.WaterBodyAt(up);
                    if (body < 0) continue;
                    float over = field.SurfaceRadius(up) - field.LevelOf(body);
                    // The sea floor has plants of its own (FloraSeaTests); everything else keeps out of deep water.
                    if (plant.Species >= (int)FloraSpecies.Kelp_Giant) { Assert.Less(over, -1.5f, "sea plants keep out of the shallows"); continue; }
                    Assert.Greater(over, -.85f, "nothing grows in deep water");
                    if (over < 0)
                        Assert.IsTrue(plant.Species == (int)FloraSpecies.Reed_Clump || plant.Species == (int)FloraSpecies.Mangrove,
                            $"{(FloraSpecies)plant.Species} stands in water");
                }
            }
        }

        [Test]
        public void ForestsAreDenseAndOpenLandIsLight()
        {
            var map = Shipped();
            var plants = new List<PlantInfo>();
            var trees = new float[16];
            var under = new float[16];
            var area = new float[16];
            float sectorArea = 4 * Mathf.PI * map.Ground.Radius * map.Ground.Radius / map.SectorCount;
            for (int s = 0; s < map.SectorCount; s++)
            {
                // Only sectors that lie wholly in one biome, dry and off the landing site.
                Vector3 centre = map.Centre(s);
                var biome = map.Ground.BiomeAt(centre);
                if (Vector3.Angle(centre, map.Ground.SpawnDirection) * Mathf.Deg2Rad * map.Ground.Radius < 110) continue;
                bool whole = true;
                Vector3 side = Vector3.Cross(centre, Mathf.Abs(centre.y) < .9f ? Vector3.up : Vector3.right).normalized;
                for (int k = 0; k < 8 && whole; k++)
                {
                    Vector3 rim = (centre * map.Ground.Radius + Quaternion.AngleAxis(k * 45, centre) * side * 18).normalized;
                    whole = map.Ground.BiomeAt(rim) == biome && map.Ground.WaterBodyAt(rim) < 0;
                }
                if (!whole || map.Ground.WaterBodyAt(centre) >= 0) continue;
                FloraField.Plants(map, s, plants);
                foreach (var plant in plants)
                    if (plant.Id.Index < FloraField.TreeSlots * FloraField.TreeSlots) trees[(int)biome]++;
                    else under[(int)biome]++;
                area[(int)biome] += sectorArea;
            }
            int forests = 0;
            for (int b = 0; b < 16; b++)
            {
                if (area[b] < sectorArea * 6) continue;     // too little of it for a mean
                var biome = (SurfaceBiome)b;
                float t = trees[b] / area[b], u = under[b] / area[b];
                TestContext.Out.WriteLine($"{biome}: {area[b]:F0} m², {t:F3} trees and {u:F3} undergrowth per m²");
                if (SurfaceBiomes.IsForest(biome))
                {
                    forests++;
                    Assert.That(t, Is.InRange(.04f, .16f), $"{biome}: trees per m²");
                    Assert.That(u, Is.InRange(.15f, .45f), $"{biome}: undergrowth per m²");
                }
                else
                {
                    Assert.Less(t, .03f, $"{biome}: open land");
                    Assert.Less(u, .1f, $"{biome}: open land");
                }
            }
            Assert.Greater(forests, 0, "the world has forests");
        }

        [Test]
        public void TrunksKeepTheirDistance()
        {
            var map = Shipped();
            var plants = new List<PlantInfo>();
            foreach (int sector in Sample(map, 150))
            {
                FloraField.Plants(map, sector, plants);
                for (int i = 0; i < plants.Count; i++)
                {
                    if (plants[i].Id.Index >= FloraField.TreeSlots * FloraField.TreeSlots) break;
                    for (int j = i + 1; j < plants.Count; j++)
                    {
                        if (plants[j].Id.Index >= FloraField.TreeSlots * FloraField.TreeSlots) break;
                        // Trunks sink a little with the slope: a hand's breadth of tolerance.
                        Assert.Greater((plants[i].Position - plants[j].Position).magnitude, plants[i].Radius + plants[j].Radius - .1f,
                            $"{plants[i].Id} and {plants[j].Id}");
                    }
                }
            }
        }

        [Test]
        public void TheOldTrailRoundThePlanetCarriesNoTrunkAndNoThicket()
        {
            var map = Shipped();
            var route = ShippedWorld.Field.Baked.Route;
            float radius = ShippedWorld.Field.Radius;
            var plants = new List<PlantInfo>();
            var sectors = new List<int>();
            int near = 0, soft = 0;
            for (int i = 0; i < route.Count; i += 2)
            {
                sectors.Clear();
                map.SectorsAround(route[i] * radius, 6, sectors);
                foreach (int sector in sectors)
                {
                    FloraField.Plants(map, sector, plants);
                    foreach (var plant in plants)
                    {
                        float away = (plant.Position.normalized - route[i].normalized).magnitude * radius;
                        if (away > 6) continue;
                        near++;
                        if (!plant.Blocks) { if (away < FloraField.TrailHalf) soft++; continue; }
                        Assert.GreaterOrEqual(away, FloraField.TrailHalf, $"blocking plant {plant.Id} (species {plant.Species}) on the trail at waypoint {i}");
                    }
                }
            }
            Assert.Greater(near, 500, "the trail runs through vegetation");
            Assert.Greater(soft, 20, "soft undergrowth grows over the trail");
        }

        [Test]
        public void BigUndergrowthIsSolidOffTheTrailAndSoftOnIt()
        {
            var map = Shipped();
            var route = ShippedWorld.Field.Baked.Route;
            float radius = ShippedWorld.Field.Radius;
            var plants = new List<PlantInfo>();
            var sectors = new List<int>();
            int onTrail = 0, beside = 0;
            for (int i = 0; i < route.Count; i += 2)
            {
                sectors.Clear();
                map.SectorsAround(route[i] * radius, 6, sectors);
                foreach (int sector in sectors)
                {
                    FloraField.Plants(map, sector, plants);
                    foreach (var plant in plants)
                    {
                        if (plant.Blocks) { Assert.IsTrue(plant.Solid, $"{plant.Id} blocks"); continue; }
                        if (!FloraShape.IsBigUndergrowth((FloraSpecies)plant.Species))
                        {
                            Assert.IsFalse(plant.Solid, $"{(FloraSpecies)plant.Species} {plant.Id} bends aside");
                            continue;
                        }
                        float away = (plant.Position.normalized - route[i].normalized).magnitude * radius;
                        if (plant.Solid) beside++;
                        if (away >= FloraField.TrailHalf) continue;
                        onTrail++;
                        Assert.IsFalse(plant.Solid, $"{(FloraSpecies)plant.Species} {plant.Id} on the trail at waypoint {i}");
                    }
                }
            }
            Assert.Greater(onTrail, 0, "big undergrowth grows over the trail");
            Assert.Greater(beside, 50, "and stands in the way beside it");
        }

        /// <summary>Saves name plants by sector and slot: how thick the bodies are must never decide what grows.</summary>
        [Test]
        public void SolidBodiesDoNotChangeWhatGrows()
        {
            var plain = Shipped();
            var traits = FloraTraits.Defaults();
            // The crown radius only feeds the solid body: absurdly thick bushes touch the trail much more often.
            for (int i = 0; i < traits.Length; i++) traits[i].CrownRadius *= 5;
            var thick = new FloraMap(ShippedWorld.Field, Key, traits);
            var first = new List<PlantInfo>();
            var second = new List<PlantInfo>();
            var sectors = new HashSet<int>(Sample(plain, 40));
            var route = ShippedWorld.Field.Baked.Route;
            for (int i = 0; i < route.Count; i += 6) sectors.Add(plain.SectorOf(route[i]));
            int softer = 0;
            foreach (int sector in sectors)
            {
                FloraField.Plants(plain, sector, first);
                FloraField.Plants(thick, sector, second);
                Assert.AreEqual(first.Count, second.Count, $"sector {sector}");
                for (int i = 0; i < first.Count; i++)
                {
                    Assert.AreEqual(first[i].Id, second[i].Id);
                    Assert.AreEqual(first[i].Species, second[i].Species);
                    Assert.AreEqual(first[i].Variant, second[i].Variant);
                    Assert.AreEqual(first[i].Position, second[i].Position);
                    Assert.AreEqual(first[i].Scale, second[i].Scale);
                    Assert.AreEqual(first[i].Yaw, second[i].Yaw);
                    Assert.AreEqual(first[i].Blocks, second[i].Blocks);
                    if (first[i].Solid && !second[i].Solid) softer++;
                }
            }
            Assert.Greater(softer, 0, "precondition: the bodies did differ");
        }

        [Test]
        public void NamedPlacesOfTheWorldKeepStandingRoom()
        {
            var map = Shipped();
            var plants = new List<PlantInfo>();
            var sectors = new List<int>();
            foreach (var site in ShippedWorld.World.Sites)
            {
                sectors.Clear();
                map.SectorsAround(site.Position, 6, sectors);
                foreach (int sector in sectors)
                {
                    FloraField.Plants(map, sector, plants);
                    foreach (var plant in plants)
                        if (plant.Blocks)
                            Assert.GreaterOrEqual((plant.Position - site.Position).magnitude, FloraField.SpotClearing - .5f,
                                $"blocking plant {plant.Id} (species {plant.Species}) at {site.Name}");
                }
            }
        }

        [Test]
        public void MissingSpeciesDoNotGrow()
        {
            var traits = FloraTraits.Defaults();
            for (int i = 0; i < traits.Length; i++) traits[i].Available = traits[i].Species == FloraSpecies.Shroom_Giant;
            var map = new FloraMap(ShippedWorld.Field, Key, traits);
            var plants = new List<PlantInfo>();
            int found = 0;
            foreach (int sector in Sample(map, 200))
            {
                FloraField.Plants(map, sector, plants);
                found += plants.Count;
                foreach (var plant in plants) Assert.AreEqual((int)FloraSpecies.Shroom_Giant, plant.Species);
            }
            Assert.Greater(found, 0);
        }

        [Test]
        public void TheProceduralPlanetGrowsPlantsToo()
        {
            var map = new FloraMap(new EarthPlanetField(7219), Key);
            var plants = new List<PlantInfo>();
            int found = 0;
            foreach (int sector in Sample(map, 80)) found += FloraField.Plants(map, sector, plants);
            Assert.Greater(found, 0);
        }

        [Test]
        public void ReusedListsAllocateNothing()
        {
            var map = Shipped();
            var plants = new List<PlantInfo>(FloraField.SlotsPerSector);
            var around = new List<int>(32);
            int wooded = 0, most = 0;
            foreach (int sector in Sample(map, 200))
            {
                int count = FloraField.Plants(map, sector, plants);
                if (count > most) { most = count; wooded = sector; }
            }
            var probe = AllocationProbe.Begin();
            for (int i = 0; i < 20; i++)
            {
                FloraField.Plants(map, wooded, plants);
                around.Clear();
                map.SectorsAround(map.Centre(wooded) * map.Ground.Radius, 12, around);
            }
            int allocated = AllocationProbe.End(probe);
            Assert.AreEqual(0, allocated);
        }

        [Test]
        public void FelledPlantsSurviveCaptureAndRestore()
        {
            var state = new FloraState();
            int removed = 0, restored = 0;
            state.Removed += _ => removed++;
            var ids = new[] { new PlantId(4, 0), new PlantId(4, 7), new PlantId(4, 8), new PlantId(900, FloraField.SlotsPerSector - 1) };
            foreach (var id in ids) Assert.IsTrue(state.Remove(id));
            Assert.IsFalse(state.Remove(ids[1]), "a plant falls once");
            Assert.AreEqual(ids.Length, removed);
            Assert.AreEqual(ids.Length, state.RemovedCount);
            var copy = new FloraState();
            copy.Restored += () => restored++;
            Assert.IsTrue(copy.Remove(new PlantId(77, 3)), "older content is replaced");
            var snapshot = JsonUtility.FromJson<FloraSnapshot>(JsonUtility.ToJson(state.Capture()));
            Assert.IsTrue(FloraState.IsValid(snapshot));
            copy.Restore(snapshot);
            Assert.AreEqual(1, restored);
            Assert.AreEqual(ids.Length, copy.RemovedCount);
            foreach (var id in ids) Assert.IsTrue(copy.IsRemoved(id));
            Assert.IsFalse(copy.IsRemoved(new PlantId(77, 3)));
            Assert.IsFalse(copy.IsRemoved(new PlantId(4, 9)));
            copy.Restore(null);
            Assert.AreEqual(0, copy.RemovedCount, "older saves: the forest is untouched");
        }

        [Test]
        public void TheRayFindsATrunkInFrontAndNothingBesideOrBehind()
        {
            Vector3 foot = new Vector3(0, 0, 3), top = new Vector3(0, 9, 3), eye = new Vector3(0, 1.7f, 0);
            Assert.IsTrue(FloraShape.RayHits(eye, Vector3.forward, 4, foot, top, .4f, out float along));
            Assert.AreEqual(3, along, .01f);
            Assert.IsFalse(FloraShape.RayHits(eye, Vector3.back, 4, foot, top, .4f, out _), "behind the eye");
            Assert.IsFalse(FloraShape.RayHits(eye, Vector3.forward, 2, foot, top, .4f, out _), "out of reach");
            Assert.IsFalse(FloraShape.RayHits(eye, Quaternion.Euler(0, 15, 0) * Vector3.forward, 4, foot, top, .4f, out _), "beside it");
            Assert.IsTrue(FloraShape.RayHits(eye, new Vector3(0, -1.4f, 3).normalized, 4, foot, top, .4f, out _), "at the foot");
            Assert.IsTrue(FloraShape.RayHits(eye, Vector3.up, 4, Vector3.zero, new Vector3(0, 9, 0), .4f, out _), "straight up inside the crown");
        }

        [Test]
        public void CapsulesFollowTheVariantOrTheTrunk()
        {
            var traits = FloraTraits.Defaults()[(int)FloraSpecies.Vine_Arch];
            var plant = new PlantInfo { Position = new Vector3(0, 340, 0), Up = Vector3.up, Scale = 2, Radius = .7f, Height = 8, Variant = 1 };
            Assert.AreEqual(1, FloraShape.CapsuleCount(traits, plant));
            FloraShape.Capsule(traits, plant, 0, out var a, out var b, out float radius);
            Assert.AreEqual(8, (b - a).magnitude, .01f);
            Assert.AreEqual(.7f, radius, 1e-4f);
            traits.Capsules = new[]
            {
                new FloraCapsule { Variant = 0, X = 9, Radius = 1, Height = 1 },
                new FloraCapsule { Variant = 1, X = -2, Radius = .3f, Height = 2 },
                new FloraCapsule { Variant = 1, X = 2, Radius = .3f, Height = 2 },
            };
            Assert.AreEqual(2, FloraShape.CapsuleCount(traits, plant), "both feet of the arch, the middle stays open");
            FloraShape.Capsule(traits, plant, 1, out a, out b, out radius);
            Assert.AreEqual(4, a.x, .01f);
            Assert.AreEqual(4, (b - a).magnitude, .01f);
            Assert.AreEqual(.6f, radius, 1e-4f);
        }

        [Test]
        public void SolidBodiesAreCoarserThanTheAimAndSoftPlantsHaveNone()
        {
            foreach (var traits in FloraTraits.Defaults())
            {
                var plant = new PlantInfo
                {
                    Species = (int)traits.Species, Position = new Vector3(0, 340, 0), Up = Vector3.up, Scale = 1.1f,
                    Radius = traits.TrunkRadius * 1.1f, Height = traits.HeightOf(2) * 1.1f, Variant = 2, Blocks = traits.Blocks
                };
                int count = FloraShape.SolidCount(traits, plant);
                if (traits.Blocks)
                {
                    Assert.AreEqual(FloraShape.CapsuleCount(traits, plant), count, $"{traits.Species}");
                    FloraShape.Capsule(traits, plant, 0, out _, out _, out float slim);
                    FloraShape.Solid(traits, plant, 0, out var foot, out var top, out float wide);
                    Assert.AreEqual(slim * FloraShape.SolidFactor + FloraShape.SolidExtra, wide, 1e-4f, $"{traits.Species}");
                    Assert.LessOrEqual((top - foot).magnitude, FloraShape.MaxSolidHeight + .01f, $"{traits.Species}");
                }
                else if (traits.Species == FloraSpecies.Fern_Giant || traits.Species == FloraSpecies.Bush_Broadleaf || traits.Species == FloraSpecies.Sapling)
                {
                    Assert.AreEqual(1, count, $"{traits.Species}");
                    FloraShape.Solid(traits, plant, 0, out var foot, out var top, out float wide);
                    Assert.AreEqual(plant.Position, foot, $"{traits.Species}");
                    Assert.AreEqual(plant.Height * FloraShape.BushHeight, (top - foot).magnitude, .01f, $"{traits.Species}");
                    Assert.AreEqual(traits.CrownRadius * plant.Scale * FloraShape.BushGirth, wide, 1e-4f, $"{traits.Species}");
                }
                else Assert.AreEqual(0, count, $"{traits.Species} bends aside");
            }
        }

        [Test]
        public void ABodyInsideACapsuleIsNoticedAndOneBesideItIsNot()
        {
            Vector3 foot = new Vector3(3, 340, 0), top = new Vector3(3, 341.2f, 0);
            bool At(float x, float feet) => FloraShape.Touches(foot, top, .6f, new Vector3(x, 340.3f + feet, 0), new Vector3(x, 341.9f + feet, 0), .3f);
            Assert.IsTrue(At(3, 0), "in the middle");
            Assert.IsTrue(At(3.8f, 0), "at the rim");
            Assert.IsFalse(At(4, 0), "beside it");
            Assert.IsFalse(At(3, 1.5f), "above it");
        }
    }
}
