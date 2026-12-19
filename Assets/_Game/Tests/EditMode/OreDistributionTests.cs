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
        private const int BiomeCount = (int)SurfaceBiome.SporeFields + 1;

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
            var prospect = new OnboardingState(0, 0, 50, 1, 0, 100, 0, false, false, false, MaterialId.IronOre);
            Assert.AreEqual(OreGuide.Hint(MaterialId.IronOre), Onboarding.NextStep(prospect));
            // The first contract and a new building come first; without a missing ore the old steps follow.
            var first = new OnboardingState(0, 0, 0, 0, 0, 100, 0, false, false, false, MaterialId.IronOre);
            Assert.AreNotEqual(OreGuide.Hint(MaterialId.IronOre), Onboarding.NextStep(first));
            var none = new OnboardingState(0, 0, 50, 1, 0, 100, 0, false, false);
            Assert.AreEqual(Localization.Text("tip.save"), Onboarding.NextStep(none));
        }
    }
}
