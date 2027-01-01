using System;
using System.IO;
using NUnit.Framework;
using PlanetHarvest.Art;
using PlanetHarvest.Characters;
using PlanetHarvest.Core;
using PlanetHarvest.Planets;
using PlanetHarvest.Progression;
using PlanetHarvest.UI;

namespace PlanetHarvest.Tests
{
    /// <summary>Rules of the achievements, when they are told, their file and what they bring.</summary>
    public sealed class AchievementsTests
    {
        private string before, folder;

        [SetUp]
        public void PointTheSavesAtAnEmptyFolder()
        {
            before = SaveSlots.FolderOverride;
            folder = Path.Combine(Path.GetTempPath(), "ph-deeds-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            SaveSlots.FolderOverride = folder;
            AchievementMemory.Reset();
        }

        [TearDown]
        public void Back()
        {
            SaveSlots.FolderOverride = before;
            AchievementMemory.Reset();
            Directory.Delete(folder, true);
        }

        private static AchievementFacts Everything() => new AchievementFacts
        {
            Contracts = 12, StageCount = 12, Removed = 170000000, Mined = .99, FinaleDone = true, SecondTool = true, Hardness = 5,
            ChainDelivered = true, Robot = true, Vehicle = true, Leviathan = true, Biomes = 6, BiomeCount = 6, Layer = (int)Stratum.CoreShell,
            Sites = 40, SiteCount = 40, Cities = 3, CityCount = 3, Finds = 6, FindCount = 6, HighFives = 1, TableWins = 1, BestScores = 1, ShotOfFour = true
        };

        [Test]
        public void NothingAtTheStartEverythingAtTheEnd()
        {
            Assert.AreEqual(0, Achievements.Mask(default), "an empty world has no 'all of them'");
            Assert.AreEqual(Achievements.Count, Logbook.Bits(Achievements.Mask(Everything())));
            Assert.AreEqual(Achievements.Count, Enum.GetValues(typeof(AchievementId)).Length);
        }

        [Test]
        public void ThresholdsAreExact()
        {
            Assert.IsFalse(Achievements.Reached(AchievementId.Cubic1000, new AchievementFacts { Removed = 999 }));
            Assert.IsTrue(Achievements.Reached(AchievementId.Cubic1000, new AchievementFacts { Removed = 1000 }));
            Assert.IsFalse(Achievements.Reached(AchievementId.AllSeaFinds, new AchievementFacts { Finds = 5, FindCount = 6 }));
            Assert.IsTrue(Achievements.Reached(AchievementId.FirstSeaFind, new AchievementFacts { Finds = 1, FindCount = 6 }));
            Assert.IsFalse(Achievements.Reached(AchievementId.Half, new AchievementFacts { Mined = .4999 }));
        }

        [Test]
        public void ALoadedWorldGrantsSilentlyAndNewOnesAreTold()
        {
            var watch = new AchievementWatch();
            watch.Begin();
            var facts = new AchievementFacts { Removed = 1500 };
            int earned = watch.Look(facts, 0, false, false);
            Assert.AreEqual(1 << (int)AchievementId.Cubic1000, earned);
            Assert.AreEqual(0, watch.Waiting, "what the save already holds is granted without a message");
            facts.Robot = true;
            int fresh = watch.Look(facts, earned, false, false);
            Assert.AreEqual(1 << (int)AchievementId.FirstRobot, fresh);
            Assert.IsTrue(watch.TryNext(out var id));
            Assert.AreEqual(AchievementId.FirstRobot, id);
            Assert.AreEqual(0, watch.Look(facts, earned | fresh, false, false));
            Assert.IsFalse(watch.TryNext(out _), "told once");
        }

        [Test]
        public void AGuestEarnsOnlyWhatHappensAfterJoining()
        {
            var watch = new AchievementWatch();
            watch.Begin();
            var facts = new AchievementFacts { Removed = 1500 };
            Assert.AreEqual(0, watch.Look(facts, 0, true, false));
            facts.Removed = 10000;
            Assert.AreEqual(1 << (int)AchievementId.Cubic10000, watch.Look(facts, 0, true, false));
        }

        [Test]
        public void DeveloperHelpEarnsNothing()
        {
            var watch = new AchievementWatch();
            watch.Begin();
            Assert.AreEqual(0, watch.Look(Everything(), 0, false, true));
            Assert.AreEqual(0, watch.Waiting);
        }

        [Test]
        public void EarnedOnesAndBestScoresSurviveARestart()
        {
            var memory = AchievementMemory.Current;
            memory.Grant(1 << (int)AchievementId.Finale | 1 << (int)AchievementId.FirstShot);
            Assert.IsFalse(memory.Score(true, 12), "the first score only sets the mark");
            Assert.IsFalse(memory.Score(true, 12));
            Assert.IsTrue(memory.Score(true, 13));
            AchievementMemory.Reset();
            memory = AchievementMemory.Current;
            Assert.AreEqual(2, memory.EarnedCount);
            Assert.IsTrue(memory.Has(AchievementId.Finale));
            Assert.IsFalse(memory.Has(AchievementId.Half));
            Assert.AreEqual(13, memory.BestScrapball);
        }

        [Test]
        public void EarnedPalettesAndFacesOpenWithTheirAchievement()
        {
            Assert.IsTrue(Rewards.Unlocked(BuildingColours.Works));
            Assert.IsTrue(Rewards.Unlocked(BuildingColours.RustRed), "what was free stays free");
            Assert.IsFalse(Rewards.Unlocked(BuildingColours.Halfway));
            AchievementMemory.Current.Grant(1 << (int)AchievementId.Half);
            Assert.IsTrue(Rewards.Unlocked(BuildingColours.Halfway));
            Assert.IsFalse(Rewards.Unlocked(BuildingColours.Heart));
            for (int i = 0; i < FaceTemplates.Earned.Length; i++)
            {
                Assert.IsFalse(Rewards.FaceUnlocked(i));
                Assert.AreSame(FaceTemplates.Earned[i], Rewards.FaceOf(Rewards.FaceDeed(i)));
                Assert.IsFalse(FaceTemplates.Earned[i].Create().IsEmpty);
                AchievementMemory.Current.Grant(1 << (int)Rewards.FaceDeed(i));
                Assert.IsTrue(Rewards.FaceUnlocked(i));
            }
            Assert.IsNull(Rewards.FaceOf(AchievementId.FirstShot));
        }

        [Test]
        public void EveryAchievementAndRewardHasItsTextsInBothLanguages()
        {
            var language = Localization.Language;
            try
            {
                foreach (var spoken in new[] { GameLanguage.German, GameLanguage.English })
                {
                    Localization.Language = spoken;
                    for (int i = 0; i < Achievements.Count; i++)
                    {
                        var id = (AchievementId)i;
                        Has(Achievements.TitleKey(id));
                        Has(Achievements.AboutKey(id));
                        StringAssert.DoesNotContain("deed.", ProgressWatch.DeedLine(id));
                    }
                    foreach (var face in FaceTemplates.Earned) Has(face.NameKey);
                    foreach (var colours in new[] { BuildingColours.Halfway, BuildingColours.SeaFloor, BuildingColours.Heart }) Has("settings.lock." + colours);
                }
            }
            finally { Localization.Language = language; }
        }

        private static void Has(string key) => Assert.AreNotEqual(key, Localization.Text(key), $"{key} / {Localization.Language}");
    }
}
