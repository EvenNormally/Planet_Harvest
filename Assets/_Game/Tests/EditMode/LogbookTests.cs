using System;
using System.IO;
using NUnit.Framework;
using PlanetHarvest.Core;
using PlanetHarvest.Planets;
using PlanetHarvest.Progression;
using PlanetHarvest.UI;

namespace PlanetHarvest.Tests
{
    /// <summary>What the logbook counts, its texts, and its files beside the saves.</summary>
    public sealed class LogbookTests
    {
        private string before, folder;

        [SetUp]
        public void PointTheSavesAtAnEmptyFolder()
        {
            before = SaveSlots.FolderOverride;
            folder = Path.Combine(Path.GetTempPath(), "ph-logbook-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            SaveSlots.FolderOverride = folder;
            LogbookMemory.Reset();
            RecordMemory.Reset();
        }

        [TearDown]
        public void Back()
        {
            SaveSlots.FolderOverride = before;
            LogbookMemory.Reset();
            RecordMemory.Reset();
            Directory.Delete(folder, true);
        }

        [Test]
        public void PagesAddUpTheirSections()
        {
            var facts = new LogbookFacts
            {
                BiomeMask = 0b101, Layer = (int)Stratum.Basalt, Ores = 3, OreCount = 10,
                Sites = 4, SiteCount = 40, Finds = 1, FindCount = 6, Stages = 2, StageCount = 12, Deeds = 5
            };
            Assert.AreEqual(2 + 2 + 3, Logbook.Count(LogPage.World, facts, out int total), "two biomes, sediment and basalt, three ores");
            Assert.AreEqual(SurfaceBiomes.Count + Logbook.LayerCount + 10, total);
            Assert.AreEqual(5, Logbook.Count(LogPage.Finds, facts, out total));
            Assert.AreEqual(46, total);
            Assert.AreEqual(2, Logbook.Count(LogPage.Chronicle, facts, out total));
            Assert.AreEqual(12, total);
            Assert.AreEqual(5, Logbook.Count(LogPage.Deeds, facts, out total));
            Assert.AreEqual(Achievements.Count, total);
        }

        [Test]
        public void FullPagesAreFull()
        {
            var facts = new LogbookFacts { BiomeMask = -1, BuiltMask = -1, Layer = (int)Stratum.CoreShell };
            foreach (var section in new[] { LogSection.Biomes, LogSection.Layers, LogSection.Buildings })
            {
                Assert.AreEqual(Logbook.Count(section, facts, out int total), total, section.ToString());
                Assert.Greater(total, 0, section.ToString());
            }
        }

        [Test]
        public void EveryRuinAndEveryFindHasItsStoryInBothLanguages()
        {
            var language = Localization.Language;
            try
            {
                foreach (var spoken in new[] { GameLanguage.German, GameLanguage.English })
                {
                    Localization.Language = spoken;
                    foreach (var spec in StructureSpecs.All) if (spec.IsSite) Has("site.story." + spec.Model, spoken);
                    foreach (var spec in SeabedSpecs.All) Has("find.story." + spec.Model, spoken);
                }
            }
            finally { Localization.Language = language; }
        }

        private static void Has(string key, GameLanguage spoken) => Assert.AreNotEqual(key, Localization.Text(key), $"{key} / {spoken}");

        [Test]
        public void ThePageBelongsToItsSlotAndANewExpeditionStartsEmpty()
        {
            var memory = LogbookMemory.Current;
            memory.Open(1, false, false);
            memory.Page.biomes = 5;
            memory.Page.goal = "Vehicle:0:0";
            memory.Save();
            LogbookMemory.Reset();
            memory = LogbookMemory.Current;
            Assert.AreEqual(5, memory.PageOf(1).biomes);
            Assert.AreEqual("Vehicle:0:0", memory.PageOf(1).goal);
            Assert.AreEqual(0, memory.PageOf(0).biomes, "another slot is another expedition");
            memory.Open(1, false, true);
            Assert.AreEqual(0, memory.Page.biomes, "a new expedition in the same slot");
        }

        [Test]
        public void AGuestNeverWritesIntoTheHostsPages()
        {
            var memory = LogbookMemory.Current;
            memory.Open(0, true, false);
            memory.Page.biomes = 7;
            memory.Save();
            Assert.AreEqual(0, memory.PageOf(0).biomes);
            Assert.IsFalse(File.Exists(Path.Combine(folder, LogbookMemory.FileName)));
            var records = RecordMemory.Current;
            records.Open(0, true, false, 0, false);
            records.StageDone(1, 100, true);
            Assert.AreEqual(100, records.Page.Took(0), "it sees the times of the session");
            Assert.AreEqual(0, records.Best(0));
            Assert.IsFalse(File.Exists(Path.Combine(folder, RecordMemory.FileName)));
        }

        [Test]
        public void TimesAndBestTimesSurviveARestart()
        {
            var records = RecordMemory.Current;
            records.Open(0, false, true, 0, false);
            records.StageDone(1, 600, true);
            records.StageDone(2, 1500, true);
            records.FinaleReached(9000, true);
            records.Count(2, 1);
            RecordMemory.Reset();
            records = RecordMemory.Current;
            Assert.AreEqual(900, records.Best(1));
            Assert.AreEqual(9000, records.BestFinale);
            records.Open(0, false, false, 1, false);
            Assert.AreEqual(600, records.Page.Took(0));
            Assert.AreEqual(-1, records.Page.Took(1), "an older state was loaded: stage 2 is not done there");
            Assert.AreEqual(0, records.Page.finale);
            Assert.AreEqual(2, records.Page.highFives);
            Assert.AreEqual(1, records.Page.tableWins);
            records.StageDone(2, 1300, false);
            Assert.AreEqual(700, records.Page.Took(1));
            Assert.AreEqual(900, records.Best(1), "with developer help there is no best time");
        }

        [Test]
        public void ABrokenFileStartsAnew()
        {
            File.WriteAllText(Path.Combine(folder, LogbookMemory.FileName), "{ broken");
            UnityEngine.TestTools.LogAssert.Expect(UnityEngine.LogType.Warning, new System.Text.RegularExpressions.Regex("logbook"));
            Assert.AreEqual(0, LogbookMemory.Current.PageOf(0).biomes);
        }
    }
}
