using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Audio;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;

namespace PlanetHarvest.Tests
{
    /// <summary>Which sound a tool has, how a held tool runs, what switching tools, shapes and windows sounds like.</summary>
    public sealed class ToolToneTests
    {
        private const float Frame = 1 / 60f;

        [Test]
        public void EveryToolHasItsOwnSignature()
        {
            var seen = new HashSet<SoundId>();
            for (int i = 0; i < HandToolCatalog.ToolCount; i++)
            {
                var draw = ToolTone.Draw((MiningTool)i);
                Assert.AreNotEqual(SoundId.None, draw, ((MiningTool)i).ToString());
                Assert.IsTrue(seen.Add(draw), (MiningTool)i + " shares " + draw);
            }
        }

        [Test]
        public void EveryToolIsHeardWhenItWorks()
        {
            for (int i = 0; i < HandToolCatalog.ToolCount; i++)
            {
                var tool = (MiningTool)i;
                bool runs = HandToolCatalog.Input(tool) == ToolInput.Continuous;
                Assert.AreEqual(!runs, ToolTone.Hit(tool) != SoundId.None, tool + ": one use");
                Assert.AreEqual(runs, ToolTone.Load(tool) != SoundId.None, tool + ": rock in it");
                Assert.AreEqual(runs, ToolTone.Stop(tool) != SoundId.None, tool + ": runs down");
                bool held = runs || HandToolCatalog.Input(tool) == ToolInput.Charge || HandToolCatalog.Input(tool) == ToolInput.Sweep;
                Assert.AreEqual(held, ToolTone.Loop(tool) != SoundId.None, tool + ": held");
            }
        }

        [Test]
        public void ADigShapeClicksOnceTwiceOrThreeTimes()
        {
            int top = HandToolCatalog.MaxStage;
            Assert.AreEqual(SoundId.DigMode1, ToolTone.Option(MiningTool.Pick, top, 0));
            Assert.AreEqual(SoundId.DigMode2, ToolTone.Option(MiningTool.Pick, top, 1));
            Assert.AreEqual(SoundId.DigMode3, ToolTone.Option(MiningTool.Pick, top, 2));
            Assert.AreEqual(SoundId.DigMode3, ToolTone.Option(MiningTool.PhaseSplitter, top, 2));
            Assert.AreEqual(SoundId.DigMode2, ToolTone.Option(MiningTool.PlasmaDrill, top, 1));
            Assert.AreEqual(SoundId.ToolOption, ToolTone.Option(MiningTool.SuctionTrunk, top, 1));
            Assert.AreEqual(SoundId.ToolOption, ToolTone.Option(MiningTool.TwinRotorDrill, top, 0));
            Assert.AreEqual(SoundId.ToolOption, ToolTone.Option(MiningTool.ResonanceFork, top, 0));
        }

        [Test]
        public void AToolWithoutShapesDoesNotClick()
        {
            Assert.AreEqual(SoundId.None, ToolTone.Option(MiningTool.Pick, 0, 0));
            Assert.AreEqual(SoundId.None, ToolTone.Option(MiningTool.Drill, HandToolCatalog.MaxStage, 0));
        }

        [Test]
        public void AHeldToolStartsRunsAndStops()
        {
            var run = new ToolRun();
            Assert.AreEqual(RunCue.Start, run.Step(true, false, .5f, Frame));
            Assert.IsFalse(run.Loops, "the start sound comes first");
            for (int i = 0; i < 20; i++) Assert.AreEqual(RunCue.None, run.Step(true, false, .5f, Frame));
            Assert.IsFalse(run.Loops);
            for (int i = 0; i < 20; i++) run.Step(true, false, .5f, Frame);
            Assert.IsTrue(run.Loops);
            Assert.AreEqual(0, run.Load, "nothing is cut");
            Assert.AreEqual(RunCue.Stop, run.Step(false, false, .5f, Frame));
            Assert.IsFalse(run.Loops);
            Assert.AreEqual(RunCue.None, run.Step(false, false, .5f, Frame), "stops once");
        }

        [Test]
        public void AShortTapHasNoStop()
        {
            var run = new ToolRun();
            run.Step(true, false, .5f, Frame);
            for (int i = 0; i < 10; i++) run.Step(true, true, .5f, Frame);
            Assert.AreEqual(RunCue.None, run.Step(false, false, .5f, Frame));
            Assert.AreEqual(RunCue.Start, run.Step(true, false, .5f, Frame), "and starts anew");
        }

        [Test]
        public void TheRockLayerFollowsTheCutAndBitesSteadily()
        {
            var run = new ToolRun();
            run.Step(true, false, .5f, Frame);
            int bites = 0;
            for (int i = 0; i < 120; i++)
            {
                run.Step(true, true, .5f, Frame);
                if (run.Bites) bites++;
            }
            Assert.AreEqual(1, run.Load, .001f);
            Assert.That(bites, Is.InRange(4, 5), "impacts in two seconds");
            run.Step(true, false, .5f, Frame);
            Assert.Greater(run.Load, .8f, "one empty frame does not chop the layer");
            for (int i = 0; i < 30; i++)
            {
                run.Step(true, false, .5f, Frame);
                Assert.IsFalse(run.Bites);
            }
            Assert.AreEqual(0, run.Load, .001f);
        }

        [Test]
        public void ChargingRisesWithTheHeat()
        {
            Assert.AreEqual(.8f, ToolTone.ChargePitch(0), .001f);
            Assert.AreEqual(1.6f, ToolTone.ChargePitch(1), .001f);
            Assert.Greater(ToolTone.ShotVolume(1), ToolTone.ShotVolume(.2f));
        }

        [Test]
        public void ScrollingTicksAndOnlyTheToolThatRestsIsDrawn()
        {
            var hand = new HandCues();
            hand.Take(HotbarEntry.ForTool(MiningTool.Pick), false);
            Assert.AreEqual(SoundId.None, hand.Step(HotbarEntry.ForTool(MiningTool.Pick), false, Frame));
            Assert.AreEqual(SoundId.HotbarTick, hand.Step(HotbarEntry.ForTool(MiningTool.Drill), false, Frame));
            Assert.AreEqual(SoundId.None, hand.Step(HotbarEntry.ForTool(MiningTool.Drill), false, Frame));
            Assert.AreEqual(SoundId.HotbarTick, hand.Step(HotbarEntry.ForTool(MiningTool.PlasmaDrill), false, Frame));
            Assert.AreEqual(SoundId.DrawPlasmaDrill, NextOf(ref hand, HotbarEntry.ForTool(MiningTool.PlasmaDrill), false));
            Assert.AreEqual(SoundId.None, NextOf(ref hand, HotbarEntry.ForTool(MiningTool.PlasmaDrill), false), "once");
        }

        [Test]
        public void OneStickLessIsNoSwitch()
        {
            var hand = new HandCues();
            hand.Take(HotbarEntry.ForConsumable(default, 3), false);
            Assert.AreEqual(SoundId.None, NextOf(ref hand, HotbarEntry.ForConsumable(default, 2), false));
        }

        [Test]
        public void BusyHandsPutTheToolAwayAndTakeItOutAgain()
        {
            var hand = new HandCues();
            var tool = HotbarEntry.ForTool(MiningTool.SuctionTrunk);
            hand.Take(tool, false);
            Assert.AreEqual(SoundId.ToolHolster, hand.Step(tool, true, Frame));
            Assert.AreEqual(SoundId.None, NextOf(ref hand, tool, true));
            Assert.AreEqual(SoundId.DrawSuctionTrunk, NextOf(ref hand, tool, false));
        }

        [Test]
        public void ALoadedWorldIsSilent()
        {
            var hand = new HandCues();
            var tool = HotbarEntry.ForTool(MiningTool.TwinRotorDrill);
            hand.Take(tool, true);
            Assert.AreEqual(SoundId.None, NextOf(ref hand, tool, true));
        }

        [Test]
        public void EmptySlotsAndTheBuildPlanHaveTheirOwnAnswer()
        {
            Assert.AreEqual(SoundId.None, ToolTone.Draw(HotbarEntry.Empty));
            Assert.AreEqual(SoundId.DrawBlueprint, ToolTone.Draw(HotbarEntry.BuildTool));
            Assert.AreEqual(SoundId.DrawScanner, ToolTone.Draw(HotbarEntry.Scanner));
        }

        [TestCase(FieldMenu.Closed, FieldMenu.Closed, SoundId.None)]
        [TestCase(FieldMenu.Closed, FieldMenu.Inventory, SoundId.UiOpen)]
        [TestCase(FieldMenu.Inventory, FieldMenu.Closed, SoundId.UiClose)]
        [TestCase(FieldMenu.Closed, FieldMenu.Building, SoundId.DeviceOpen)]
        [TestCase(FieldMenu.Closed, FieldMenu.Logistics, SoundId.UiMapOpen)]
        [TestCase(FieldMenu.Logistics, FieldMenu.Closed, SoundId.UiMapClose)]
        [TestCase(FieldMenu.Closed, FieldMenu.Pause, SoundId.UiPause)]
        [TestCase(FieldMenu.Pause, FieldMenu.Settings, SoundId.UiOpen)]
        [TestCase(FieldMenu.Settings, FieldMenu.Pause, SoundId.UiClose)]
        [TestCase(FieldMenu.Pause, FieldMenu.Tutorial, SoundId.UiOpen)]
        [TestCase(FieldMenu.Tutorial, FieldMenu.Pause, SoundId.UiClose)]
        [TestCase(FieldMenu.Pause, FieldMenu.Logbook, SoundId.UiOpen)]
        [TestCase(FieldMenu.Logbook, FieldMenu.Pause, SoundId.UiClose)]
        [TestCase(FieldMenu.Title, FieldMenu.Character, SoundId.UiOpen)]
        [TestCase(FieldMenu.Character, FieldMenu.Title, SoundId.UiClose)]
        [TestCase(FieldMenu.Title, FieldMenu.Closed, SoundId.None)]
        [TestCase(FieldMenu.Pause, FieldMenu.Title, SoundId.None)]
        [TestCase(FieldMenu.Closed, FieldMenu.Build, SoundId.None)]
        [TestCase(FieldMenu.Build, FieldMenu.Closed, SoundId.None)]
        [TestCase(FieldMenu.Closed, FieldMenu.Cutscene, SoundId.None)]
        [TestCase(FieldMenu.Closed, FieldMenu.Ending, SoundId.None)]
        public void AWindowIsHeardWhenItChanges(FieldMenu from, FieldMenu to, SoundId expected) =>
            Assert.AreEqual(expected, ToolTone.Window(from, to));

        [Test]
        public void AFarBlastRumbles()
        {
            Assert.AreEqual(SoundId.Explosion, ToolTone.Blast(20));
            Assert.AreEqual(SoundId.ExplosionFar, ToolTone.Blast(200));
        }

        /// <summary>The next sound within half a second.</summary>
        private static SoundId NextOf(ref HandCues hand, HotbarEntry entry, bool busy)
        {
            for (int i = 0; i < 30; i++)
            {
                var id = hand.Step(entry, busy, Frame);
                if (id != SoundId.None) return id;
            }
            return SoundId.None;
        }
    }
}
