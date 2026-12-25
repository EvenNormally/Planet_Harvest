using System;
using NUnit.Framework;
using PlanetHarvest.Audio;

namespace PlanetHarvest.Tests
{
    /// <summary>The pure rules of the interface and build mode sounds: one event, one sound.</summary>
    public sealed class UiSoundTests
    {
        private const int Mast = 1, Workshop = 8;

        [Test]
        public void EveryVoiceButTheSilentOneHasASoundOfItsOwn()
        {
            var voices = (ButtonVoice[])Enum.GetValues(typeof(ButtonVoice));
            for (int i = 0; i < voices.Length; i++)
            {
                Assert.AreEqual(voices[i] == ButtonVoice.None, UiCues.Press(voices[i]) == SoundId.None, voices[i].ToString());
                for (int k = 0; k < i; k++) Assert.AreNotEqual(UiCues.Press(voices[k]), UiCues.Press(voices[i]), voices[i].ToString());
            }
            Assert.AreEqual(SoundId.UiClick, UiCues.Press(default(ButtonVoice) + 1), "the plain button clicks");
        }

        [Test]
        public void TheMostImportantOfSeveralMessagesIsHeard()
        {
            Assert.AreEqual(ToastTone.Refused, UiCues.Stronger(ToastTone.Done, ToastTone.Refused));
            Assert.AreEqual(ToastTone.Celebrate, UiCues.Stronger(ToastTone.Celebrate, ToastTone.Notice));
            Assert.AreEqual(SoundId.ToastNotice, UiCues.Toast(ToastTone.Notice));
            Assert.AreEqual(SoundId.ToastDone, UiCues.Toast(ToastTone.Done));
            Assert.AreEqual(SoundId.ToastRefused, UiCues.Toast(ToastTone.Refused));
            Assert.AreEqual(SoundId.ToastCelebrate, UiCues.Toast(ToastTone.Celebrate));
        }

        [Test]
        public void TheLargerSoundReplacesTheMessageOfTheSameEvent()
        {
            Assert.IsTrue(UiCues.Covers(SoundId.StageComplete, ToastTone.Celebrate));
            Assert.IsTrue(UiCues.Covers(SoundId.Purchase, ToastTone.Done));
            Assert.IsTrue(UiCues.Covers(SoundId.SkillBought, ToastTone.Done));
            Assert.IsTrue(UiCues.Covers(SoundId.PlaceInvalid, ToastTone.Refused));
            Assert.IsTrue(UiCues.Covers(SoundId.LinkPick, ToastTone.Notice));
        }

        [Test]
        public void ASoundOfAnotherKindDoesNotSwallowAMessage()
        {
            Assert.IsFalse(UiCues.Covers(SoundId.StageComplete, ToastTone.Refused), "a refusal is always heard");
            Assert.IsFalse(UiCues.Covers(SoundId.PlaceSmall, ToastTone.Celebrate));
            foreach (ToastTone tone in Enum.GetValues(typeof(ToastTone)))
            {
                Assert.IsFalse(UiCues.Covers(SoundId.UiClick, tone), "the click is the press, not its result");
                Assert.IsFalse(UiCues.Covers(SoundId.UiHover, tone));
                Assert.IsFalse(UiCues.Covers(SoundId.StepRegolith, tone));
            }
        }

        [Test]
        public void AGuidanceStepIsTickedOffOnceAndOnlyWhenItIsDone()
        {
            Assert.IsFalse(UiCues.StepDone(null, "mine", false, false, false), "the first step only appears");
            Assert.IsTrue(UiCues.StepDone("mine", "load", false, false, false));
            Assert.IsFalse(UiCues.StepDone("load", "mine", false, false, true), "back to an earlier step");
            Assert.IsTrue(UiCues.StepDone("beam", null, false, false, false), "the guidance is finished");
            Assert.IsFalse(UiCues.StepDone("load", "building", true, false, false), "a new building interrupts");
            Assert.IsTrue(UiCues.StepDone("building", "load", false, true, true), "its window was opened");
        }

        [Test]
        public void TheBuildModeIsHeardGoingOnChangingAndGoingOff()
        {
            var cues = new BuildCues();
            Assert.AreEqual(SoundId.None, cues.Step(0, false, false, BuildCues.Unknown, 0));
            Assert.AreEqual(SoundId.BuildOpen, cues.Step(Mast, false, false, BuildCues.Unknown, 1));
            Assert.AreEqual(SoundId.None, cues.Step(Mast, false, false, BuildCues.Unknown, 2));
            Assert.AreEqual(SoundId.BuildPick, cues.Step(Workshop, false, false, BuildCues.Unknown, 3));
            Assert.AreEqual(SoundId.BuildClose, cues.Step(0, false, false, BuildCues.Unknown, 4));
            Assert.AreEqual(SoundId.MoveLift, cues.Step(Workshop, false, true, BuildCues.Unknown, 5), "picked up, not chosen");
        }

        [Test]
        public void TheBuildPanelOnlySuspendsTheMode()
        {
            var cues = new BuildCues();
            cues.Step(Mast, false, false, BuildCues.Unknown, 0);
            Assert.AreEqual(SoundId.None, cues.Step(0, true, false, BuildCues.Unknown, 1), "panel open");
            Assert.AreEqual(SoundId.None, cues.Step(Mast, false, false, BuildCues.Unknown, 2), "closed again: the same mast");
            cues.Step(0, true, false, BuildCues.Unknown, 3);
            Assert.AreEqual(SoundId.BuildPick, cues.Step(Workshop, false, false, BuildCues.Unknown, 4), "something else was chosen");
        }

        [Test]
        public void TheGhostTicksInNewCellsAndNeverRattles()
        {
            int a = BuildCues.Place(1, 4, 7, 0), b = BuildCues.Place(1, 5, 7, 0), c = BuildCues.Place(1, 6, 7, 0);
            var cues = new BuildCues();
            cues.Step(Workshop, false, false, a, 0);
            Assert.AreEqual(SoundId.None, cues.Step(Workshop, false, false, a, 1), "it stands still");
            Assert.AreEqual(SoundId.BuildSnap, cues.Step(Workshop, false, false, b, 2));
            Assert.AreEqual(SoundId.None, cues.Step(Workshop, false, false, c, 2 + BuildCues.SnapGap * .5f), "too soon");
            Assert.AreEqual(SoundId.BuildSnap, cues.Step(Workshop, false, false, c, 2 + BuildCues.SnapGap * 1.5f), "still new");
            Assert.AreEqual(SoundId.None, cues.Step(Workshop, false, false, BuildCues.Unknown, 5));
            Assert.AreEqual(SoundId.None, cues.Step(Workshop, false, false, c, 6), "the aim was lost for a moment");
        }

        [Test]
        public void AnAnchorSoundsEveryTimeTheGhostLocksIn()
        {
            int port = BuildCues.Place(2, 3, 0, 0);
            var cues = new BuildCues();
            cues.Step(Mast, false, false, BuildCues.Free, 0);
            Assert.AreEqual(SoundId.BuildSnap, cues.Step(Mast, false, false, port, 1));
            Assert.AreEqual(SoundId.None, cues.Step(Mast, false, false, BuildCues.Free, 2));
            Assert.AreEqual(SoundId.BuildSnap, cues.Step(Mast, false, false, port, 3));
        }

        [Test]
        public void ALoadedWorldIsTakenOverInSilence()
        {
            var cues = new BuildCues();
            cues.Step(Mast, false, false, BuildCues.Unknown, 0);
            cues.Reset(0, false, BuildCues.Unknown);
            Assert.AreEqual(SoundId.None, cues.Step(0, false, false, BuildCues.Unknown, 1));
        }
    }
}
