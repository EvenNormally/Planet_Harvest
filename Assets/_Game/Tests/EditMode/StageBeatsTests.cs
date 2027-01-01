using NUnit.Framework;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using PlanetHarvest.Progression;
using PlanetHarvest.UI;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>The moments between two shots.</summary>
    public sealed class StageBeatsTests
    {
        private const long Unit = HarvestInventory.CubicMetre;

        private static void Load(EarthFreight freight, MaterialId material, int cubicMetres)
        {
            var pack = new HarvestInventory(cubicMetres * Unit);
            Assert.IsTrue(pack.TryAdd(material, pack.Capacity));
            freight.Load(pack, material);
        }

        private static FreightProgram Long() => new FreightProgram(
            new[]
            {
                new MaterialSpec(MaterialId.Soil, "Erde", 1500, 1, 20, ContainerKind.PressTub, Color.white),
                new MaterialSpec(MaterialId.Stone, "Stein", 2600, 2.5f, 12, ContainerKind.Barrel, Color.white)
            },
            new[]
            {
                new ContractSpec("gross", "Groß", "Akt 1", 10, new MaterialRequirement(MaterialId.Soil, 1600), new MaterialRequirement(MaterialId.Stone, 400))
            });

        [Test]
        public void EveryFullMaterialIsOneMoment()
        {
            var freight = new EarthFreight(TestFreight.Act1());
            var beats = new StageBeats();
            Assert.IsFalse(beats.Look(freight, out _), "the first look only takes over");
            Load(freight, MaterialId.Soil, 10);
            Assert.IsFalse(beats.Look(freight, out _), "half a container");
            Load(freight, MaterialId.Soil, 10);
            Assert.IsTrue(beats.Look(freight, out var beat));
            Assert.AreEqual(BeatKind.MaterialFull, beat.Kind);
            Assert.AreEqual(MaterialId.Soil, beat.Material);
            Assert.AreEqual(1, beat.Open);
            Assert.AreEqual(2, beat.Total);
            Assert.IsFalse(beats.Look(freight, out _), "told once");
            Load(freight, MaterialId.Stone, 12);
            Assert.IsTrue(beats.Look(freight, out beat));
            Assert.AreEqual(BeatKind.AllFull, beat.Kind);
        }

        [Test]
        public void ANewStageAndALoadedOneAreSilent()
        {
            var freight = new EarthFreight(TestFreight.Act1());
            var beats = new StageBeats();
            beats.Look(freight, out _);
            TestFreight.Complete(freight, 1);
            Assert.IsFalse(beats.Look(freight, out _), "the finished stage has its own celebration");
            Load(freight, MaterialId.IronOre, 4);
            beats.Reset();
            Assert.IsFalse(beats.Look(freight, out _), "after a load nothing is told again");
        }

        [Test]
        public void OnlyLongStagesCountQuarters()
        {
            Assert.IsFalse(StageBeats.HasQuarters(TestFreight.Act1().Contracts[0]));
            var freight = new EarthFreight(Long());
            Assert.IsTrue(StageBeats.HasQuarters(freight.Contracts.Current));
            var beats = new StageBeats();
            beats.Look(freight, out _);
            Load(freight, MaterialId.Soil, 499);
            Assert.IsFalse(beats.Look(freight, out _));
            Load(freight, MaterialId.Soil, 1);
            Assert.IsTrue(beats.Look(freight, out var beat));
            Assert.AreEqual(BeatKind.Quarter, beat.Kind);
            Assert.AreEqual(25, beat.Percent);
            Load(freight, MaterialId.Soil, 1000);
            Assert.IsTrue(beats.Look(freight, out beat));
            Assert.AreEqual(75, beat.Percent, "a jump tells the last quarter only");
            Load(freight, MaterialId.Soil, 100);
            Assert.IsTrue(beats.Look(freight, out beat));
            Assert.AreEqual(BeatKind.MaterialFull, beat.Kind, "a full container counts more than a share");
        }

        [Test]
        public void EveryMomentHasItsLineInBothLanguages()
        {
            var language = Localization.Language;
            try
            {
                foreach (var spoken in new[] { GameLanguage.German, GameLanguage.English })
                {
                    Localization.Language = spoken;
                    foreach (var kind in new[] { BeatKind.MaterialFull, BeatKind.AllFull, BeatKind.Quarter })
                    {
                        string line = ProgressWatch.BeatLine(new StageBeat(kind, MaterialId.CopperOre, 1, 3, 50));
                        Assert.IsNotEmpty(line);
                        StringAssert.DoesNotContain("beat.", line);
                    }
                }
            }
            finally { Localization.Language = language; }
        }
    }
}
