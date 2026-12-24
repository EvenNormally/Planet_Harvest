using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Audio;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using PlanetHarvest.UI;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>How big the show of a shot is: grades from the freight program, water jets, and what scales with them.</summary>
    public class ShotProfileTests
    {
        private const long M3 = HarvestInventory.CubicMetre;

        private static ContractSpec Stage(string id, params (MaterialId material, int metres)[] asks)
        {
            var requirements = new MaterialRequirement[asks.Length];
            for (int i = 0; i < asks.Length; i++) requirements[i] = new MaterialRequirement(asks[i].material, asks[i].metres);
            return new ContractSpec(id, id, "Akt", 100, requirements);
        }

        /// <summary>A program that starts small and grows by a factor of ten per stage; the third stage is mostly water.</summary>
        private static List<ContractSpec> Stages() => new List<ContractSpec>
        {
            Stage("a", (MaterialId.Soil, 100)),
            Stage("b", (MaterialId.Soil, 600), (MaterialId.Stone, 400)),
            Stage("c", (MaterialId.Water, 7000), (MaterialId.Stone, 3000)),
            Stage("d", (MaterialId.Water, 40000), (MaterialId.Stone, 60000)),
            Stage("e", (MaterialId.Stone, 1000000))
        };

        private static MaterialSpec[] Materials => new[]
        {
            new MaterialSpec(MaterialId.Soil, "Erde", 1500, 1, 20, ContainerKind.PressTub, Color.white),
            new MaterialSpec(MaterialId.Stone, "Stein", 2600, 2.5f, 12, ContainerKind.Barrel, Color.white),
            new MaterialSpec(MaterialId.Water, "Wasser", 1000, 1, 20, ContainerKind.Barrel, Color.white)
        };

        [Test]
        public void PowerRunsLogarithmicallyFromTheSmallestToTheLargestStage()
        {
            Assert.AreEqual(0, ShotProfile.PowerOf(100, 100, 1000000), 1e-6);
            Assert.AreEqual(.5f, ShotProfile.PowerOf(10000, 100, 1000000), 1e-4);
            Assert.AreEqual(1, ShotProfile.PowerOf(1000000, 100, 1000000), 1e-6);
            Assert.AreEqual(1, ShotProfile.PowerOf(5000000, 100, 1000000), 1e-6, "More than asked is no more than the largest.");
            Assert.AreEqual(0, ShotProfile.PowerOf(1, 100, 1000000), 1e-6);
            Assert.AreEqual(0, ShotProfile.PowerOf(0, 100, 1000000));
            Assert.AreEqual(0, ShotProfile.PowerOf(100, 100, 100), "A program of one size has no large shots.");
        }

        [Test]
        public void GradesCoverOneToFive()
        {
            Assert.AreEqual(1, new ShotProfile(ShotKind.Solid, 0, 0).Grade);
            Assert.AreEqual(1, default(ShotProfile).Grade);
            Assert.AreEqual(3, new ShotProfile(ShotKind.Solid, .5f, 0).Grade);
            Assert.AreEqual(ShotProfile.Grades, new ShotProfile(ShotKind.Solid, 1, 0).Grade);
            Assert.AreEqual(ShotProfile.Grades, new ShotProfile(ShotKind.Solid, 7, 0).Grade);
            Assert.AreEqual(1, new ShotProfile(ShotKind.Solid, float.NaN, 0).Grade);
            for (int grade = 1; grade <= ShotProfile.Grades; grade++) Assert.AreEqual(grade, ShotProfile.OfGrade(ShotKind.Water, grade).Grade);
        }

        [Test]
        public void EverythingGrowsWithTheGradeAndTheLargestShotIsInAnotherLeague()
        {
            for (int grade = 2; grade <= ShotProfile.Grades; grade++)
            {
                var small = ShotProfile.OfGrade(ShotKind.Solid, grade - 1);
                var large = ShotProfile.OfGrade(ShotKind.Solid, grade);
                string at = $"grade {grade}";
                Assert.Greater(large.Size, small.Size, at);
                Assert.Greater(large.Amount, small.Amount, at);
                Assert.GreaterOrEqual(large.Rings, small.Rings, at);
                Assert.Greater(large.WaveReach, small.WaveReach, at);
                Assert.Greater(large.LightReach, small.LightReach, at);
                Assert.Greater(large.ShakePeak, small.ShakePeak, at);
                Assert.Greater(large.ShakeReach, small.ShakeReach, at);
                Assert.Greater(large.SoundReach, small.SoundReach, at);
                Assert.GreaterOrEqual(large.CutSeconds, small.CutSeconds, at);
                Assert.GreaterOrEqual(large.ExtraCheers, small.ExtraCheers, at);
                Assert.Greater(large.JetSeconds, small.JetSeconds, at);
                Assert.Greater(large.JetHeight, small.JetHeight, at);
                Assert.Greater(large.JetRadius, small.JetRadius, at);
                Assert.Greater(large.RainReach, small.RainReach, at);
            }
            var first = ShotProfile.OfGrade(ShotKind.Solid, 1);
            var last = ShotProfile.OfGrade(ShotKind.Solid, ShotProfile.Grades);
            Assert.Greater(last.Amount / first.Amount, 5);
            Assert.AreEqual(0, first.CutSeconds, "Small stages leave the camera alone.");
            Assert.Greater(last.CutSeconds, 0);
            Assert.That(ShotProfile.OfGrade(ShotKind.Water, 1).JetSeconds, Is.InRange(4, 5));
            Assert.AreEqual(10, ShotProfile.OfGrade(ShotKind.Water, 5).JetSeconds, 1e-3);
            Assert.Greater(ShotProfile.Heart.Size, last.Size, "The heart is above every stage.");
            Assert.AreEqual(ShotKind.Core, ShotProfile.Heart.Kind);
        }

        [Test]
        public void AStageOfWaterIsAJetWhenNothingElseTakesMoreRoom()
        {
            var stages = Stages();
            Assert.AreEqual(ShotKind.Solid, ShotProfile.KindOf(stages[0]));
            Assert.AreEqual(ShotKind.Water, ShotProfile.KindOf(stages[2]));
            Assert.AreEqual(ShotKind.Solid, ShotProfile.KindOf(stages[3]), "More stone than water.");
        }

        [Test]
        public void TheProfileFollowsTheProgramAndTheLoad()
        {
            var program = new FreightProgram(Materials, Stages());
            Assert.AreEqual(1, ShotProfile.Of(program, 0, 0).Grade);
            Assert.AreEqual(100 * M3, ShotProfile.Of(program, 0, 0).Volume, "Without a load it is what the stage asks for.");
            Assert.AreEqual(ShotKind.Water, ShotProfile.Of(program, 2, 0).Kind);
            Assert.AreEqual(.5f, ShotProfile.Of(program, 2, 0).Power, 1e-3);
            Assert.AreEqual(ShotProfile.Grades, ShotProfile.Of(program, 4, 0).Grade);
            Assert.AreEqual(1, ShotProfile.Of(program, 4, 150 * M3).Grade, "What counts is what was loaded.");
            Assert.AreEqual(1, ShotProfile.Of(program, 9, 0).Grade);
            Assert.AreEqual(1, ShotProfile.Of(null, 0, 0).Grade);
            Assert.AreEqual(1, ShotProfile.Of((EarthFreight)null).Grade);
        }

        [Test]
        public void EveryStageOfTheCampaignHasAProfileAndTheLastIsTheLargestClass()
        {
            var settings = UnityEditor.AssetDatabase.LoadAssetAtPath<ElevatorContractSet>(
                "Assets/_Game/ScriptableObjects/ElevatorContracts_Akt1.asset");
            Assert.IsNotNull(settings);
            var program = settings.CreateProgram();
            int highest = 0;
            for (int i = 0; i < program.Contracts.Count; i++)
            {
                int grade = ShotProfile.Of(program, i, 0).Grade;
                Assert.That(grade, Is.InRange(1, ShotProfile.Grades));
                highest = System.Math.Max(highest, grade);
            }
            Assert.AreEqual(1, ShotProfile.Of(program, 0, 0).Grade, "The campaign starts with a small shot.");
            Assert.AreEqual(ShotProfile.Grades, highest);
        }

        [Test]
        public void TheCameraCutsOnlyForLargeShotsAndOnlyForAFreePlayer()
        {
            var large = ShotProfile.OfGrade(ShotKind.Solid, 4);
            Assert.IsTrue(ShotShow.Wanted(large, 0, true, false, true, 50));
            Assert.IsTrue(ShotShow.Wanted(large, -ShotShow.Lead, true, false, true, 50));
            Assert.IsFalse(ShotShow.Wanted(large, -ShotShow.Lead - .1f, true, false, true, 50), "Not before the last second.");
            Assert.IsFalse(ShotShow.Wanted(large, large.CutSeconds, true, false, true, 50), "It ends by itself.");
            Assert.IsFalse(ShotShow.Wanted(large, 0, false, false, true, 50), "Switched off.");
            Assert.IsFalse(ShotShow.Wanted(large, 0, true, true, true, 50), "Reduced motion.");
            Assert.IsFalse(ShotShow.Wanted(large, 0, true, false, false, 50), "The player is busy.");
            Assert.IsFalse(ShotShow.Wanted(large, 0, true, false, true, ShotShow.CutReach + 1), "Too far away.");
            Assert.IsFalse(ShotShow.Wanted(ShotProfile.OfGrade(ShotKind.Solid, 2), 0, true, false, true, 50), "Too small.");
        }

        [Test]
        public void TheJetShootsUpStandsAndBreaksOffAtTheMuzzle()
        {
            Assert.AreEqual((0f, 0f), WaterShot.Span(0, 6));
            var (tail, front) = WaterShot.Span(3, 6);
            Assert.AreEqual(0, tail, 1e-6);
            Assert.AreEqual(1, front, 1e-6);
            Assert.Greater(WaterShot.Span(7, 6).tail, 0, "The column leaves the barrel.");
            Assert.AreEqual(1, WaterShot.Span(9, 6).tail, 1e-6, "Gone.");
        }

        [Test]
        public void SynthesizedCuesStayInRangeAndLoopsCloseWithoutAJump()
        {
            var once = SynthClip.Render(.5f, (data, noise) => { for (int i = 0; i < data.Length; i++) data[i] = 3 * SynthClip.Noise(noise); }, false);
            Assert.AreEqual(SynthClip.Rate / 2, once.Length);
            foreach (float sample in once) Assert.That(sample, Is.InRange(-1f, 1f));
            Assert.AreEqual(0, once[once.Length - 1], 1e-3, "No click at the end.");
            // A slow ramp would jump from its end to its start; the blended loop does not.
            var loop = SynthClip.Render(1, (data, noise) => { for (int i = 0; i < data.Length; i++) data[i] = i / (float)data.Length; }, true);
            Assert.AreEqual(SynthClip.Rate, loop.Length);
            Assert.Less(System.Math.Abs(loop[0] - loop[loop.Length - 1]), .01f);
        }
    }
}
