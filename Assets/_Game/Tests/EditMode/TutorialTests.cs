using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using PlanetHarvest.UI;

namespace PlanetHarvest.Tests
{
    /// <summary>The tutorial as pure rules: order of the steps, what counts as done, what an old save skips.</summary>
    public class TutorialTests
    {
        private static TutorialStep Next(in TutorialState state)
        {
            Assert.IsTrue(Tutorial.Next(state, out var step), "a step is open");
            return step;
        }

        private static void Mark(ref TutorialState state, TutorialSeen mark) => state.Seen |= mark;

        [Test]
        public void TheStepsFollowTheFirstHourInOrder()
        {
            var s = new TutorialState { ToolStagePrice = 15, PackPrice = 20, FunnelPrice = 30, MastPrice = 40 };
            Assert.AreEqual(TutorialStep.Move, Next(s));
            Mark(ref s, TutorialSeen.Walked);
            Assert.AreEqual(TutorialStep.Mine, Next(s));
            s.Carried = 3;
            Assert.AreEqual(TutorialStep.Gather, Next(s));
            s.Covered = true;
            Assert.AreEqual(TutorialStep.Unload, Next(s));
            // Unloaded a part: the backpack is empty again and the stage not full.
            s.Carried = 0;
            s.Covered = false;
            s.StageProgress = 12;
            Assert.AreEqual(TutorialStep.Gather, Next(s), "what is still missing has to be fetched first");
            s.Covered = true;
            Assert.AreEqual(TutorialStep.Fill, Next(s), "unloading once is understood, now the capsules have to fill");
            s.StageFull = true;
            Assert.AreEqual(TutorialStep.Arm, Next(s), "the loader arm needs its minute");
            s.FireReady = true;
            Assert.AreEqual(TutorialStep.Fire, Next(s));
            s.FireReady = false;
            s.ShotFlying = true;
            Assert.AreEqual(TutorialStep.Shot, Next(s));

            // The shot arrived: stage two runs, its containers are empty, 60 credits came in.
            s = new TutorialState { Contracts = 1, Credits = 60, Delivered = 20, Seen = s.Seen, ToolStagePrice = 15, PackPrice = 20, FunnelPrice = 30, MastPrice = 40 };
            Assert.AreEqual(TutorialStep.Sell, Next(s), "the hopper chapter comes before the shop: line parts cost more than the first reward");
            Mark(ref s, TutorialSeen.Sold);
            Assert.AreEqual(TutorialStep.Stand, Next(s));
            Mark(ref s, TutorialSeen.Stand);
            Assert.AreEqual(TutorialStep.Teleport, Next(s));
            Mark(ref s, TutorialSeen.Station);
            s.OnStation = true;
            Assert.AreEqual(TutorialStep.Cupola, Next(s), "the planet from above comes before the shop");
            Assert.AreEqual(TutorialGoal.Cupola, Tutorial.Goal(TutorialStep.Cupola, s));
            Mark(ref s, TutorialSeen.Planet);
            Assert.AreEqual(TutorialStep.ToolStage, Next(s));
            s.ToolStages = 1;
            Assert.AreEqual(TutorialStep.Backpack, Next(s));
            s.PackLevel = 1;
            Assert.AreEqual(TutorialStep.Skills, Next(s));
            Mark(ref s, TutorialSeen.Skills);
            Assert.AreEqual(TutorialStep.Return, Next(s));
            s.OnStation = false;
            Mark(ref s, TutorialSeen.Returned);
            Assert.AreEqual(TutorialStep.Funnel, Next(s));
            s.FunnelStands = true;
            Assert.AreEqual(TutorialStep.Masts, Next(s));
            s.ChainHasMast = true;
            Assert.AreEqual(TutorialStep.Port, Next(s));
            s.ChainHasTarget = true;
            Assert.AreEqual(TutorialStep.Feed, Next(s));
            Mark(ref s, TutorialSeen.Fed);
            Assert.AreEqual(TutorialStep.Overview, Next(s));
            Mark(ref s, TutorialSeen.Overview);
            Assert.AreEqual(TutorialStep.Place, Next(s));
            s.Parts = 1;
            Assert.AreEqual(TutorialStep.Remove, Next(s));
            Mark(ref s, TutorialSeen.Removed);
            Assert.AreEqual(TutorialStep.Window, Next(s));
            Mark(ref s, TutorialSeen.Window);
            Assert.AreEqual(TutorialStep.Onward, Next(s));
            Mark(ref s, TutorialSeen.Onward);
            Assert.IsFalse(Tutorial.Next(s, out _), "the tutorial is through");
        }

        [Test]
        public void AnOldSaveStartsWhereItsPlayerStands()
        {
            // Never saw the tutorial, but bought a tool stage: the hopper is still worth a word, the way to the station is not.
            var bought = new TutorialState { Contracts = 1, ToolStages = 1 };
            Assert.AreEqual(TutorialStep.Sell, Next(bought));
            bought.Seen = TutorialSeen.Sold | TutorialSeen.Stand;
            Assert.AreEqual(TutorialStep.Backpack, Next(bought));
            // A part built early skips nothing before it.
            var eager = new TutorialState { Contracts = 1, Parts = 1 };
            Assert.AreEqual(TutorialStep.Sell, Next(eager));
            // Whoever finished the second stage needs no explanation any more, only what was never done stays open.
            var veteran = new TutorialState { Contracts = 2 };
            Assert.IsTrue(Tutorial.Done(TutorialStep.Onward, veteran));
            Assert.AreEqual(TutorialStep.ToolStage, Next(veteran));
            var noLine = new TutorialState { Contracts = 2, ToolStages = 1, PackLevel = 1 };
            Assert.AreEqual(TutorialStep.Funnel, Next(noLine), "a line was never built: that chapter is still worth it");
            var built = new TutorialState { Contracts = 5, ToolStages = 3, PackLevel = 2, ChainHasTarget = true };
            Assert.IsFalse(Tutorial.Next(built, out _), "purchases made, a line stands: nothing left to explain");
        }

        [Test]
        public void OnlyASaleAfterTheFirstShotIsBetweenTheStages()
        {
            var first = new TutorialState { Carried = 5 };
            var seen = Tutorial.Notice(first, sold: true, fed: false, removed: false, standOpen: false, skillsOpen: false,
                overviewOpen: false, windowOpen: false, walked: 0, onwardShown: 0);
            Assert.AreEqual(TutorialSeen.None, seen & TutorialSeen.Sold, "soil beyond the full capsule of stage one is no lesson yet");
            var landed = new TutorialState { Contracts = 1 };
            seen = Tutorial.Notice(landed, true, false, false, false, false, false, false, 0, 0);
            Assert.AreNotEqual(TutorialSeen.None, seen & TutorialSeen.Sold);
        }

        [Test]
        public void WhatWasSeenIsNoticedOnce()
        {
            var s = new TutorialState { Contracts = 1, OnStation = true, Parts = 1 };
            var seen = Tutorial.Notice(s, false, true, true, true, true, true, true, Tutorial.WalkMetres, Tutorial.OnwardSeconds);
            var all = TutorialSeen.Walked | TutorialSeen.Stand | TutorialSeen.Station | TutorialSeen.Skills | TutorialSeen.Fed |
                      TutorialSeen.Overview | TutorialSeen.Placed | TutorialSeen.Removed | TutorialSeen.Window | TutorialSeen.Onward;
            Assert.AreEqual(all, seen, "on the station nobody has come back yet, and nothing was sold");
            s.Seen = seen;
            s.OnStation = false;
            seen = Tutorial.Notice(s, false, false, false, false, false, false, false, 0, 0);
            Assert.AreEqual(all | TutorialSeen.Returned, seen, "back on the planet after the visit; marks never go away");
            var quiet = Tutorial.Notice(new TutorialState(), false, false, false, false, false, false, false, Tutorial.WalkMetres - 1, 0);
            Assert.AreEqual(TutorialSeen.None, quiet, "a planet dweller who never went up has not returned either");
        }

        [Test]
        public void ALineThatCarriedSomethingStaysLearnedWhenItIsTakenDown()
        {
            var s = new TutorialState { Contracts = 1, ToolStages = 1, PackLevel = 1,
                Seen = TutorialSeen.Sold | TutorialSeen.Stand | TutorialSeen.Skills | TutorialSeen.Returned | TutorialSeen.Fed };
            Assert.AreEqual(TutorialStep.Overview, Next(s), "no funnel stands, yet the chapter does not start over");
            // The same for a part that was built and removed again in the next step.
            s.Seen |= TutorialSeen.Overview | TutorialSeen.Placed | TutorialSeen.Removed;
            Assert.AreEqual(TutorialStep.Window, Next(s));
        }

        [Test]
        public void ShortOfCreditsTheCardSendsToTheHopper()
        {
            var s = new TutorialState { Contracts = 1, Credits = 5, ToolStagePrice = 15,
                Seen = TutorialSeen.Sold | TutorialSeen.Stand | TutorialSeen.Station | TutorialSeen.Planet };
            Assert.AreEqual(TutorialStep.ToolStage, Next(s));
            Assert.AreEqual(10, Tutorial.Short(TutorialStep.ToolStage, s));
            Assert.AreEqual(TutorialGoal.Intake, Tutorial.Goal(TutorialStep.ToolStage, s));
            s.Credits = 15;
            Assert.AreEqual(0, Tutorial.Short(TutorialStep.ToolStage, s));
            Assert.AreEqual(TutorialGoal.Teleporter, Tutorial.Goal(TutorialStep.ToolStage, s), "from the planet the way leads over the teleporter");
            s.OnStation = true;
            Assert.AreEqual(TutorialGoal.ToolDesk, Tutorial.Goal(TutorialStep.ToolStage, s));
            Assert.AreEqual(0, Tutorial.Short(TutorialStep.Move, s), "a step without a price never lacks credits");
            s.ToolStagePrice = long.MaxValue;
            Assert.AreEqual(0, Tutorial.Short(TutorialStep.ToolStage, s), "nothing on sale is no debt");
        }

        [Test]
        public void TheChaptersShareOutEveryStep()
        {
            var none = new TutorialState();
            int steps = 0;
            for (int c = 0; c < Tutorial.ChapterCount; c++)
            {
                var chapter = (TutorialChapter)c;
                Assert.AreEqual(0, Tutorial.Progress(chapter, none, out int total), $"{chapter}: nothing done at the start");
                Assert.Greater(total, 0);
                steps += total;
                for (int i = (int)Tutorial.First(chapter); i <= (int)Tutorial.Last(chapter); i++)
                    Assert.AreEqual(chapter, Tutorial.Chapter((TutorialStep)i));
            }
            Assert.AreEqual(Tutorial.StepCount, steps);
            var landed = new TutorialState { Contracts = 1 };
            Assert.AreEqual(8, Tutorial.Progress(TutorialChapter.Landing, landed, out int landing), "the first shot closes the first chapter");
            Assert.AreEqual(8, landing);
        }

        [Test]
        public void TheCardNamesTheMostUrgentThing()
        {
            Assert.AreEqual(CardTopic.Finale, Tutorial.Card(true, true, true, true, MaterialId.IronOre));
            Assert.AreEqual(CardTopic.FirstBuilding, Tutorial.Card(false, true, true, true, MaterialId.IronOre));
            Assert.AreEqual(CardTopic.Step, Tutorial.Card(false, false, true, true, MaterialId.IronOre), "the tutorial goes on before the ore of stage two");
            Assert.AreEqual(CardTopic.Prospect, Tutorial.Card(false, false, false, true, MaterialId.IronOre));
            Assert.AreEqual(CardTopic.Prospect, Tutorial.Card(false, false, true, false, MaterialId.IronOre), "hints off: the ore hint stays");
            Assert.AreEqual(CardTopic.None, Tutorial.Card(false, false, true, false, MaterialId.None));
        }

        [Test]
        public void EveryStepHasItsTextInBothLanguagesAndForTheGamepad()
        {
            var previous = Localization.Language;
            var placeholder = new Regex(@"\{(\d+)");
            try
            {
                foreach (var language in new[] { GameLanguage.German, GameLanguage.English })
                {
                    Localization.Language = language;
                    var state = new TutorialState { ToolStagePrice = 15, PackPrice = 20, FunnelPrice = 30, MastPrice = 40 };
                    var facts = new TutorialText.Facts(8, 10);
                    for (int i = 0; i < Tutorial.StepCount; i++)
                    {
                        var step = (TutorialStep)i;
                        string key = Tutorial.Key(step);
                        Assert.AreNotEqual(key, Localization.Text(key), $"{key}: text missing");
                        if (TutorialText.RawKey(step) != GuideKey.None)
                            Assert.AreNotEqual(key + ".pad", Localization.Text(key + ".pad"), $"{key}: no wording for a device without the key");
                        foreach (Match m in placeholder.Matches(Localization.Text(key)))
                            Assert.Less(int.Parse(m.Groups[1].Value), 3, $"{key}: the layout test fills three arguments");
                        string text = TutorialText.Step(step, state, facts);
                        StringAssert.DoesNotContain("{", text, $"{key}: an argument stayed open");
                    }
                    var poor = new TutorialState { Contracts = 1, Credits = 5, ToolStagePrice = 15, PackPrice = 20, FunnelPrice = 30, MastPrice = 40 };
                    foreach (var step in new[] { TutorialStep.ToolStage, TutorialStep.Backpack, TutorialStep.Funnel, TutorialStep.Masts })
                    {
                        string card = TutorialText.Card(step, poor, facts);
                        StringAssert.Contains(Tutorial.Short(step, poor).ToString(), card, $"{step}: the card names what is missing");
                        StringAssert.DoesNotContain("tutorial.goal", card, $"{step}: the purchase has a name");
                    }
                    for (int c = 0; c < Tutorial.ChapterCount; c++)
                        StringAssert.DoesNotContain("tutorial.", TutorialText.Heading((TutorialChapter)c));
                }
            }
            finally { Localization.Language = previous; }
        }

        [Test]
        public void TheMemoryKeepsMarksPerSlotNextToTheSaves()
        {
            string before = SaveSlots.FolderOverride;
            string folder = Path.Combine(Path.GetTempPath(), "ph-tutorial-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                SaveSlots.FolderOverride = folder;
                TutorialMemory.Reset();
                var memory = TutorialMemory.Current;
                Assert.IsTrue(memory.Tips, "the hints show until someone switches them off");
                Assert.AreEqual(TutorialSeen.None, memory.Seen(1));
                memory.Remember(1, TutorialSeen.Walked | TutorialSeen.Sold);
                memory.SetTips(false);
                TutorialMemory.Reset();
                var read = TutorialMemory.Current;
                Assert.AreEqual(TutorialSeen.Walked | TutorialSeen.Sold, read.Seen(1));
                Assert.AreEqual(TutorialSeen.None, read.Seen(0), "another slot is another expedition");
                Assert.IsFalse(read.Tips);
                Assert.AreEqual(TutorialSeen.None, read.Seen(99), "no slot, no marks");
            }
            finally
            {
                SaveSlots.FolderOverride = before;
                TutorialMemory.Reset();
                Directory.Delete(folder, true);
            }
        }
    }
}
