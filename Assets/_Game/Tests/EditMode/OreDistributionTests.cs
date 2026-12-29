using NUnit.Framework;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using PlanetHarvest.Progression;
using PlanetHarvest.UI;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>Ore provinces (#257): tables, the generated planet, the world key and the prospecting hints.</summary>
    public class OreDistributionTests
    {
        private const int BiomeCount = SurfaceBiomes.Count;

        [Test]
        public void TheTablesGiveEachBiomeItsOwnOresAndKeepTheAverage()
        {
            // Iron never forms in the topsoil pockets; copper leads there, iron in the basalt.
            for (int b = 0; b < BiomeCount; b++)
            {
                var biome = (SurfaceBiome)b;
                for (float roll = 0; roll < 1; roll += .01f)
                    Assert.AreNotEqual(MaterialId.IronOre, OreDistribution.VeinMineral(biome, Stratum.Topsoil, roll), biome.ToString());
                Assert.Greater(OreDistribution.VeinShare(biome, Stratum.Basalt, MaterialId.IronOre),
                    OreDistribution.VeinShare(biome, Stratum.Sediment, MaterialId.IronOre), biome + ": more iron in the basalt");
                Assert.Greater(OreDistribution.VeinShare(biome, Stratum.Sediment, MaterialId.CopperOre),
                    OreDistribution.VeinShare(biome, Stratum.Deep, MaterialId.CopperOre), biome + ": copper near the top");
            }
            Assert.Greater(OreDistribution.VeinShare(SurfaceBiome.Highland, Stratum.Basalt, MaterialId.IronOre),
                OreDistribution.VeinShare(SurfaceBiome.MushroomForest, Stratum.Basalt, MaterialId.IronOre));
            Assert.Greater(OreDistribution.VeinShare(SurfaceBiome.MushroomForest, Stratum.Sediment, MaterialId.CopperOre),
                OreDistribution.VeinShare(SurfaceBiome.Highland, Stratum.Sediment, MaterialId.CopperOre));
            Assert.Greater(OreDistribution.VeinShare(SurfaceBiome.CrystalSteppe, Stratum.Basalt, MaterialId.Crystal), .12f);
            Assert.Less(OreDistribution.VeinShare(SurfaceBiome.Meadow, Stratum.Basalt, MaterialId.Crystal), .05f);

            // Best places, as the hints name them.
            var best = new SurfaceBiome[2];
            Assert.AreEqual(2, OreDistribution.BestBiomes(MaterialId.IronOre, best));
            CollectionAssert.AreEquivalent(new[] { SurfaceBiome.Highland, SurfaceBiome.RockField }, best);
            OreDistribution.BestBiomes(MaterialId.Gold, best);
            Assert.AreEqual(SurfaceBiome.SporeFields, best[0]);
            OreDistribution.BestBiomes(MaterialId.AlienAlloy, best);
            Assert.AreEqual(SurfaceBiome.TentacleJungle, best[0]);
            OreDistribution.BestBiomes(MaterialId.Crystal, best);
            Assert.AreEqual(SurfaceBiome.CrystalSteppe, best[0]);

            // The planet holds about as much ore as before: richness and the metal factors average about 1.
            float richness = 0;
            for (int b = 0; b < BiomeCount; b++) richness += OreDistribution.RichnessOf((SurfaceBiome)b);
            Assert.That(richness / BiomeCount, Is.InRange(.9f, 1.15f));
            foreach (var ore in new[] { MaterialId.CopperOre, MaterialId.IronOre, MaterialId.Quartz, MaterialId.Titanium, MaterialId.Gold, MaterialId.AlienAlloy })
            {
                float sum = 0;
                for (int b = 0; b < BiomeCount; b++) sum += OreDistribution.FactorOf((SurfaceBiome)b, ore);
                Assert.That(sum / BiomeCount, Is.InRange(.85f, 1.35f), ore.ToString());
            }
        }

        [Test]
        public void TheShippedPlanetFollowsTheProvinces()
        {
            var field = ShippedWorld.Field;
            var cells = new long[BiomeCount, (int)MaterialId.PlanetHeart + 1];
            var solid = new long[BiomeCount];
            const int directions = 6000;
            for (int i = 0; i < directions; i++)
            {
                float y = 1 - 2 * (i + .5f) / directions;
                float ring = Mathf.Sqrt(1 - y * y);
                float angle = i * 2.399963f;
                var normal = new Vector3(ring * Mathf.Cos(angle), y, ring * Mathf.Sin(angle));
                int biome = (int)field.BiomeAt(normal);
                float top = field.SurfaceRadius(normal);
                for (float depth = 3; depth < 45; depth += 1)
                {
                    var material = field.MaterialAt(normal * (top - depth));
                    if (material == MaterialId.None) continue;
                    solid[biome]++;
                    cells[biome, (int)material]++;
                }
            }
            float Share(SurfaceBiome biome, MaterialId ore) => solid[(int)biome] > 0 ? cells[(int)biome, (int)ore] / (float)solid[(int)biome] : 0;
            var report = new System.Text.StringBuilder();
            for (int b = 0; b < BiomeCount; b++)
                report.Append((SurfaceBiome)b).Append(": Cu ").Append(Share((SurfaceBiome)b, MaterialId.CopperOre).ToString("P1"))
                    .Append(" Fe ").Append(Share((SurfaceBiome)b, MaterialId.IronOre).ToString("P1"))
                    .Append(" Qz ").Append(Share((SurfaceBiome)b, MaterialId.Quartz).ToString("P1"))
                    .Append(" Cr ").Append(Share((SurfaceBiome)b, MaterialId.Crystal).ToString("P1"))
                    .Append(" Ti ").Append(Share((SurfaceBiome)b, MaterialId.Titanium).ToString("P2"))
                    .Append(" Au ").Append(Share((SurfaceBiome)b, MaterialId.Gold).ToString("P2"))
                    .Append(" (").Append(solid[b]).Append(")\n");
            TestContext.WriteLine(report.ToString());
            Assert.Greater(Share(SurfaceBiome.Highland, MaterialId.IronOre), Share(SurfaceBiome.MushroomForest, MaterialId.IronOre) * 1.5f, report.ToString());
            Assert.Greater(Share(SurfaceBiome.MushroomForest, MaterialId.CopperOre), Share(SurfaceBiome.Highland, MaterialId.CopperOre) * 1.5f, report.ToString());
            Assert.Greater(Share(SurfaceBiome.CrystalSteppe, MaterialId.Quartz) + Share(SurfaceBiome.CrystalSteppe, MaterialId.Crystal),
                (Share(SurfaceBiome.Meadow, MaterialId.Quartz) + Share(SurfaceBiome.Meadow, MaterialId.Crystal)) * 1.5f, report.ToString());
            Assert.Greater(Share(SurfaceBiome.Highland, MaterialId.Titanium), Share(SurfaceBiome.Shore, MaterialId.Titanium), report.ToString());
        }

        [Test]
        public void OreSignsStandOnlyAboveShallowOre()
        {
            var field = ShippedWorld.Field;
            int signs = 0;
            const int directions = 2000;
            for (int i = 0; i < directions; i++)
            {
                float y = 1 - 2 * (i + .5f) / directions;
                float ring = Mathf.Sqrt(1 - y * y);
                var normal = new Vector3(ring * Mathf.Cos(i * 2.399963f), y, ring * Mathf.Sin(i * 2.399963f));
                var ore = PlanetDecoration.OreBelow(field, normal, out float depth);
                if (ore == MaterialId.None) continue;
                signs++;
                Assert.IsTrue(OreBearing.IsOre(ore));
                Assert.That(depth, Is.InRange(2.5f, PlanetDecoration.OreSignDepth));
                Assert.AreEqual(ore, field.MaterialAt(normal * (field.SurfaceRadius(normal) - depth)), "the ore lies where the sign says");
            }
            // Signs mark places, not the whole planet.
            Assert.That(signs, Is.InRange(directions / 50, directions / 2), "directions with shallow ore");
        }

        [Test]
        public void TheOreLayoutIsPartOfTheWorldKey()
        {
            StringAssert.EndsWith("/erz" + OreDistribution.Version, OreDistribution.KeySuffix);
            Assert.AreEqual("earth/base/kueste-g1-abc", OreDistribution.BaseOf("earth/base/kueste-g1-abc/erz2"));
            Assert.AreEqual("earth/base/kueste-g1-abc", OreDistribution.BaseOf("earth/base/kueste-g1-abc"));
            Assert.AreEqual("a/erzx", OreDistribution.BaseOf("a/erzx"), "only a numbered suffix is the ore layout");
            Assert.IsTrue(OreDistribution.OnlyOresDiffer("earth/base/kueste-g1-abc", "earth/base/kueste-g1-abc/erz2"));
            Assert.IsTrue(OreDistribution.OnlyOresDiffer("earth/base/kueste-g1-abc/erz2", "earth/base/kueste-g1-abc/erz3"));
            Assert.IsFalse(OreDistribution.OnlyOresDiffer("earth/base/kueste-g1-abc/erz2", "earth/base/kueste-g1-abc/erz2"));
            Assert.IsFalse(OreDistribution.OnlyOresDiffer("earth/base/kueste-g1-old", "earth/base/kueste-g1-abc/erz2"));
            Assert.IsTrue(Core.LoadErrorText.Keys is string[] keys && System.Array.IndexOf(keys, "save.oreLayout") >= 0);
        }

        /// <summary>#563: what stages 1-3 ask for shows in the walls of the first cave, iron where the first drill cuts.</summary>
        [Test]
        public void TheFirstCaveHoldsTheOreOfTheFirstStages()
        {
            var field = ShippedWorld.Field;
            var strata = new StrataMap(field);
            var path = StarterOre.Gallery(ShippedWorld.World);
            Assert.AreEqual(9, path.Count, "gallery of the first cave");
            Vector3 min = path[0], max = path[0];
            foreach (var p in path) { min = Vector3.Min(min, p); max = Vector3.Max(max, p); }
            Vector3Int low = Vector3Int.FloorToInt(min) - Vector3Int.one * 8, high = Vector3Int.CeilToInt(max) + Vector3Int.one * 8;
            var steps = new[] { Vector3Int.right, Vector3Int.left, Vector3Int.up, Vector3Int.down, Vector3Int.forward, Vector3Int.back };
            int ironFront = 0, copperFront = 0, iron = 0, copper = 0, quartz = 0, ironShown = 0, copperShown = 0, softShown = 0;
            for (int x = low.x; x <= high.x; x++)
            for (int y = low.y; y <= high.y; y++)
            for (int z = low.z; z <= high.z; z++)
            {
                var cell = new Vector3Int(x, y, z);
                Vector3 centre = cell + Vector3.one * .5f;
                var ore = field.MaterialAt(centre);
                if (ore != MaterialId.IronOre && ore != MaterialId.CopperOre && ore != MaterialId.Quartz) continue;
                bool soft = StrataMap.Hardness(strata.At(cell)) <= 1, shown = false;
                foreach (var step in steps) shown |= field.MaterialAt(centre + step) == MaterialId.None;
                if (ore == MaterialId.Quartz) quartz++;
                else if (ore == MaterialId.IronOre)
                {
                    iron++;
                    if (soft) ironFront++;
                    if (shown) ironShown++;
                    if (shown && soft) softShown++;
                }
                else
                {
                    copper++;
                    if (soft) copperFront++;
                    if (shown) copperShown++;
                }
            }
            string found = $"iron {ironFront}/{iron} ({ironShown} shown, {softShown} of them soft), copper {copperFront}/{copper} ({copperShown} shown), quartz {quartz}";
            TestContext.WriteLine(found);
            Assert.GreaterOrEqual(ironFront, 40, found);
            Assert.GreaterOrEqual(copperFront, 30, found);
            Assert.GreaterOrEqual(iron, 120, found);
            Assert.GreaterOrEqual(copper, 100, found);
            Assert.GreaterOrEqual(quartz, 30, found);
            Assert.GreaterOrEqual(softShown, 12, "the iron of stage 2 lies open for the starting drill: " + found);
            Assert.GreaterOrEqual(copperShown, 25, "the copper of stage 2 lies open: " + found);
        }

        /// <summary>#576: the start region holds clearly more iron than the land around it, also close to the surface.</summary>
        [Test]
        public void TheStartRegionHoldsMoreIron()
        {
            var field = ShippedWorld.Field;
            Vector3 spawn = field.SpawnDirection, right = Vector3.Cross(spawn, Vector3.right).normalized, ahead = Vector3.Cross(spawn, right);
            // Share of iron per zone (start region, ring outside it) and depth band (pockets, sediment, basalt).
            var solid = new int[2, 3];
            var iron = new int[2, 3];
            const float reach = 260;
            for (float x = -reach; x <= reach; x += 2)
            for (float y = -reach; y <= reach; y += 2)
            {
                float arc = Mathf.Sqrt(x * x + y * y);
                if (arc < 20 || arc > reach || (arc > StarterOre.RegionFull && arc < StarterOre.RegionEnd)) continue;
                int zone = arc <= StarterOre.RegionFull ? 0 : 1;
                float angle = arc / field.Radius;
                Vector3 normal = (spawn * Mathf.Cos(angle) + (right * x + ahead * y) / arc * Mathf.Sin(angle)).normalized;
                float top = field.SurfaceRadius(normal);
                for (float depth = 2.6f; depth < 30; depth += 1)
                {
                    var material = field.MaterialAt(normal * (top - depth));
                    if (material == MaterialId.None) continue;
                    int band = depth < 7 ? 0 : depth < 13 ? 1 : 2;
                    solid[zone, band]++;
                    if (material == MaterialId.IronOre) iron[zone, band]++;
                }
            }
            float Share(int zone, int band) => iron[zone, band] / (float)solid[zone, band];
            string found = $"iron at the base {Share(0, 0):P2} / {Share(0, 1):P2} / {Share(0, 2):P2}, outside {Share(1, 0):P2} / {Share(1, 1):P2} / {Share(1, 2):P2}";
            TestContext.WriteLine(found);
            Assert.Greater(Share(0, 0), .005f, "iron pockets close to the surface: " + found);
            Assert.Greater(Share(0, 1), Share(1, 1) * 2, found);
            Assert.Greater(Share(0, 2), Share(1, 2) * 1.5f, found);
            Assert.AreEqual(0, StarterOre.IronBonus(-spawn * field.Radius, spawn, field.Radius), "nothing on the far side");
        }

        /// <summary>New ore never moves plants and seabed finds: they keep the seed key of the layout they were scattered with.</summary>
        [Test]
        public void PlantsAndFindsKeepTheirSeedKey()
        {
            Assert.AreEqual("earth/base/kueste-g1-abc/erz2", OreDistribution.ScatterKey("earth/base/kueste-g1-abc" + OreDistribution.KeySuffix));
            Assert.AreEqual("earth/base/kueste-g1-abc/erz2", OreDistribution.ScatterKey("earth/base/kueste-g1-abc/erz2"));
        }

        [Test]
        public void TheHintsNameTheRightPlacesInBothLanguages()
        {
            var previous = Localization.Language;
            try
            {
                foreach (var language in new[] { GameLanguage.German, GameLanguage.English })
                {
                    Localization.Language = language;
                    foreach (var ore in new[] { MaterialId.CopperOre, MaterialId.IronOre, MaterialId.Quartz, MaterialId.Crystal,
                        MaterialId.Titanium, MaterialId.Gold, MaterialId.AlienAlloy, MaterialId.CoreMaterial })
                    {
                        string hint = OreGuide.Hint(ore);
                        Assert.IsNotNull(hint, ore.ToString());
                        StringAssert.Contains(ore.Name(), hint);
                        StringAssert.DoesNotContain("…", hint);
                        StringAssert.DoesNotContain("{", hint);
                    }
                    StringAssert.Contains(Localization.Text("biome.Highland"), OreGuide.Hint(MaterialId.IronOre));
                    StringAssert.Contains(Localization.Text("biome.SporeFields"), OreGuide.Hint(MaterialId.Gold));
                    StringAssert.Contains(MaterialId.Crystal.Name(), OreGuide.BiomeLine(SurfaceBiome.CrystalSteppe));
                    StringAssert.Contains(MaterialId.IronOre.Name(), OreGuide.BiomeLine(SurfaceBiome.Highland));
                    StringAssert.Contains(Localization.Text("biome.Meadow"), OreGuide.BiomeLine(SurfaceBiome.Meadow));
                    foreach (var layer in new[] { Stratum.Sediment, Stratum.Basalt, Stratum.Deep, Stratum.CoreShell })
                        Assert.IsNotNull(OreGuide.LayerLine(layer));
                    Assert.IsNull(OreGuide.LayerLine(Stratum.Topsoil));
                    StringAssert.Contains("6", OreGuide.SignLine(MaterialId.CopperOre, 6));
                }
            }
            finally { Localization.Language = previous; }
        }

        [Test]
        public void TheGuidanceExplainsAMissingOreAfterTheFirstContract()
        {
            // The card names the ore once nothing more urgent is open: the first building and the steps of the tutorial
            // come first (Progression/Tutorial.Card), and without a missing ore the card has nothing to say.
            Assert.AreEqual(CardTopic.Prospect, Tutorial.Card(false, false, false, true, MaterialId.IronOre));
            Assert.AreEqual(CardTopic.Step, Tutorial.Card(false, false, true, true, MaterialId.IronOre));
            Assert.AreEqual(CardTopic.FirstBuilding, Tutorial.Card(false, true, false, true, MaterialId.IronOre));
            Assert.AreEqual(CardTopic.None, Tutorial.Card(false, false, false, true, MaterialId.None));
            StringAssert.DoesNotContain("prospect.", OreGuide.Hint(MaterialId.IronOre), "the hint has its wording");
        }
    }
}
