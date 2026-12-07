using System.Reflection;
using NUnit.Framework;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Generator 7: the indestructible planet heart inside the minable core shell, and the underworld tiers (mid-depth
    /// cave systems, deep domes, ruins, the heart-view chamber) on procedural planets and the baked coast planet.
    /// </summary>
    public class PlanetHeartTests
    {
        private static readonly MethodInfo RemoveMethod = typeof(VoxelData).GetMethod("TryRemove",
            BindingFlags.NonPublic | BindingFlags.Instance);
        private static readonly MethodInfo MineMethod = typeof(HarvestInventory).GetMethod("TryMine",
            BindingFlags.NonPublic | BindingFlags.Instance);

        /// <summary>Small planet (radius 48): fast to sample; its heart shrinks to 60 % of the 7.2-m core.</summary>
        private static EarthPlanetField Small() => new EarthPlanetField(7219, 48, 10);

        private static bool Remove(VoxelData data, Vector3Int cell, out MaterialId material)
        {
            var args = new object[] { cell, MaterialId.None };
            bool removed = (bool)RemoveMethod.Invoke(data, args);
            material = (MaterialId)args[1];
            return removed;
        }

        [Test]
        public void TheHeartIsAppendedAsMaterial14WithoutAnInventorySlot()
        {
            Assert.AreEqual(13, (int)MaterialId.CoreMaterial, "save and network format");
            Assert.AreEqual(14, (int)MaterialId.PlanetHeart, "save and network format");
            Assert.AreEqual(14, HarvestInventory.MaterialSlots, "the heart has no slot");
            Assert.IsFalse(HarvestInventory.IsResource(MaterialId.PlanetHeart));
            Assert.IsFalse(MaterialId.PlanetHeart.IsTerrain(), "not part of the extraction quota");
            Assert.AreEqual("Planetenherz", MaterialId.PlanetHeart.GermanName());
            Assert.AreEqual(20f, EarthPlanetField.HeartRadius, "40 m across");
            Assert.AreEqual(61f, EarthPlanetField.CoreRadiusFor(340), 1e-3f, "the shell moved out with the heart");
            Assert.AreEqual(EarthPlanetField.HeartRadius, EarthPlanetField.HeartRadiusFor(340), "the live world");
            Assert.AreEqual(13.5f, new EarthPlanetField(7219).PlanetHeartRadius, 1e-3f, "60 % of the 22.5-m core of the 150-m planet");
            Assert.Less(Small().PlanetHeartRadius, Small().CoreRadius, "small planets keep a core shell");
        }

        [Test]
        public void TheHeartIsSolidButNoRemovalPathTakesIt()
        {
            var data = new VoxelData(Small(), 16);
            var centre = Vector3Int.zero;
            Assert.AreEqual(MaterialId.PlanetHeart, data.MaterialAt(centre));
            Assert.IsTrue(data.IsSolid(centre));
            Assert.IsTrue(data.IsHeart(centre));
            Assert.IsFalse(data.IsOriginalSolid(centre), "a mined delta naming the heart is invalid");
            Assert.IsFalse(Remove(data, centre, out var material));
            Assert.AreEqual(MaterialId.None, material);
            // The path of every tool, robot and charge: the inventory refuses it as well.
            var pack = new HarvestInventory(100 * HarvestInventory.CubicMetre);
            var args = new object[] { data, centre, HarvestInventory.CubicMetre, MaterialId.None };
            Assert.IsFalse((bool)MineMethod.Invoke(pack, args));
            Assert.AreEqual(0, pack.Amount);
            Assert.IsTrue(data.IsSolid(centre));
            Assert.AreEqual(0, data.RemovedCount);
            Assert.AreEqual(data.InitialCount, data.SolidCount);
        }

        [Test]
        public void SamplingTheFieldAllocatesNothing()
        {
            // Survey stations and support checks ask for thousands of cells per frame (QA-013).
            var field = new EarthPlanetField(7219);
            int Sweep()
            {
                int solid = 0;
                for (int i = 0; i < 4000; i++)
                    if (field.MaterialAt(new Vector3(i % 97 - 48, i / 7 % 89 - 44, i % 31 * 3 - 46)) != MaterialId.None) solid++;
                return solid;
            }
            Assert.Greater(Sweep(), 0);
            var probe = AllocationProbe.Begin();
            Sweep();
            int allocated = AllocationProbe.End(probe);
            Assert.AreEqual(0, allocated);
        }

        [Test]
        public void TheHeartIsNotCountedInThePlanetVolume()
        {
            var field = Small();
            var data = new VoxelData(field, 16);
            long minable = 0, heart = 0;
            int extent = field.Extent;
            for (int x = -extent; x < extent; x++)
            for (int y = -extent; y < extent; y++)
            for (int z = -extent; z < extent; z++)
            {
                var p = new Vector3(x + .5f, y + .5f, z + .5f);
                if (field.Density(p) <= 0) continue;
                if (field.MaterialAt(p) == MaterialId.PlanetHeart) heart++;
                else minable++;
            }
            float r = field.PlanetHeartRadius;
            Assert.AreEqual(4f / 3f * Mathf.PI * r * r * r, heart, r * r * 12, "heart cells");
            Assert.AreEqual(minable, data.InitialCount, "InitialCount holds only minable cells");
            Assert.AreEqual(data.InitialCount, data.MinableInitialCount);
        }

        [Test]
        public void TheCoreShellStaysMinableAndOnlyTheHeartRemains()
        {
            var field = Small();
            var data = new VoxelData(field, 16);
            int removed = 0, core = 0, heart = 0;
            const int half = 8;
            for (int x = -half; x < half; x++)
            for (int y = -half; y < half; y++)
            for (int z = -half; z < half; z++)
            {
                var cell = new Vector3Int(x, y, z);
                var original = data.MaterialAt(cell);
                if (original == MaterialId.None) continue;
                if (original == MaterialId.PlanetHeart)
                {
                    heart++;
                    Assert.IsFalse(Remove(data, cell, out _));
                    continue;
                }
                Assert.IsTrue(Remove(data, cell, out var mined), cell.ToString());
                Assert.AreEqual(original, mined);
                if (mined == MaterialId.CoreMaterial) core++;
                removed++;
            }
            Assert.Greater(core, 100, "the core-material shell round the heart is minable");
            Assert.Greater(heart, 100);
            Assert.AreEqual(data.InitialCount - removed, data.SolidCount);
            for (int x = -half; x < half; x++)
            for (int y = -half; y < half; y++)
            for (int z = -half; z < half; z++)
            {
                var cell = new Vector3Int(x, y, z);
                if (data.IsSolid(cell)) Assert.IsTrue(data.IsHeart(cell), "only the heart is left " + cell);
            }
            // The residue scanner skips the heart: nothing minable is left within 6 cells of the centre.
            Assert.IsFalse(data.TryNearestSolidByChunks(Vector3Int.zero, 6, out var nearest), nearest.ToString());
        }

        [Test]
        public void TheProceduralPlanetHasDeepDomesHallsAndAWindowOntoTheHeart()
        {
            var field = new EarthPlanetField(7219);
            int domes = 0, halls = 0, views = 0;
            foreach (var place in field.UndergroundPlaces)
            {
                float depth = field.Depth(place.Centre);
                switch (place.Kind)
                {
                    case CaveFeature.Dome:
                        domes++;
                        Assert.Greater(depth, 100, "domes lie more than 100 m deep");
                        Assert.Greater(place.Centre.magnitude - place.Radius, field.CoreRadius, "domes stay outside the core");
                        Assert.AreEqual(MaterialId.None, field.MaterialAt(place.Centre), "domes are open");
                        break;
                    case CaveFeature.Hall:
                        halls++;
                        Assert.That(depth, Is.InRange(field.Radius * .27f - 1, field.Radius * .6f + 1), "mid-depth halls");
                        Assert.AreEqual(MaterialId.None, field.MaterialAt(place.Centre));
                        break;
                    case CaveFeature.HeartView:
                        views++;
                        Assert.AreEqual(MaterialId.None, field.MaterialAt(place.Centre));
                        // The window shaft is open right down to the heart, which stays solid.
                        Assert.AreEqual(MaterialId.None, field.MaterialAt(place.Up * (field.PlanetHeartRadius + .6f)));
                        Assert.AreEqual(MaterialId.PlanetHeart, field.MaterialAt(place.Up * (field.PlanetHeartRadius - .5f)));
                        break;
                }
            }
            Assert.GreaterOrEqual(domes, 1, "deep domes");
            Assert.GreaterOrEqual(halls, 2, "mid-depth cave systems");
            Assert.AreEqual(1, views, "one heart-view chamber");
            Assert.Greater(field.CrystalCaverns.Count, 2, "crystal caverns and grottos");
        }

        [Test]
        public void TheShippedCoastPlanetHasTheUnderworld()
        {
            var field = ShippedWorld.Field;
            Assert.AreEqual(CoastWorldGenerator.Version, field.Baked.GeneratorVersion, "re-bake after generator changes");
            Assert.AreEqual(MaterialId.PlanetHeart, field.MaterialAt(new Vector3(.5f, .5f, .5f)));
            int domes = 0, halls = 0, ruins = 0, views = 0;
            foreach (var place in field.UndergroundPlaces)
            {
                float depth = field.Depth(place.Centre);
                if (place.Kind == CaveFeature.Dome)
                {
                    domes++;
                    Assert.That(depth, Is.InRange(EarthPlanetField.DomeMinDepth - 1, EarthPlanetField.DomeMaxDepth + 1));
                    Assert.That(place.Radius, Is.InRange(5f, 25f));
                }
                else if (place.Kind == CaveFeature.Hall)
                {
                    halls++;
                    Assert.That(depth, Is.InRange(EarthPlanetField.MidCaveMinDepth, EarthPlanetField.MidCaveMaxDepth));
                }
                else if (place.Kind == CaveFeature.Ruin) ruins++;
                else views++;
            }
            Assert.GreaterOrEqual(domes, 4, "giant domes 100-220 m deep");
            Assert.GreaterOrEqual(halls, 6, "cave systems 40-90 m deep");
            Assert.GreaterOrEqual(ruins, 1, "alien ruins");
            Assert.AreEqual(1, views, "heart-view chamber");
            Assert.GreaterOrEqual(field.GalleryEntrances.Count, 40, "about 70 shallow galleries plus ramps, most of them open");
        }
    }
}
