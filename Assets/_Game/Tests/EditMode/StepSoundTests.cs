using NUnit.Framework;
using PlanetHarvest.Audio;
using PlanetHarvest.Characters;
using PlanetHarvest.Mining;

namespace PlanetHarvest.Tests
{
    /// <summary>Steps by ground, their rhythm from the way covered, and touchdowns by the speed of the fall.</summary>
    public sealed class StepSoundTests
    {
        private const float Frame = 1 / 60f;

        [Test]
        public void EveryMaterialHasAStep()
        {
            foreach (MaterialId material in System.Enum.GetValues(typeof(MaterialId)))
                Assert.AreNotEqual(SoundId.None, StepSound.On(material), material.ToString());
            Assert.AreEqual(SoundId.StepRegolith, StepSound.On(MaterialId.Regolith));
            Assert.AreEqual(SoundId.StepStone, StepSound.On(MaterialId.Stone));
            Assert.AreEqual(SoundId.StepSoil, StepSound.On(MaterialId.Soil));
            Assert.AreEqual(SoundId.StepOre, StepSound.On(MaterialId.IronOre));
            Assert.AreEqual(SoundId.StepOre, StepSound.On(MaterialId.Titanium));
            Assert.AreEqual(SoundId.StepCrystal, StepSound.On(MaterialId.Quartz));
            Assert.AreEqual(SoundId.StepBiomass, StepSound.On(MaterialId.Biomass));
        }

        [Test]
        public void TheCrewIsHeardAsItsFeetAreSeen()
        {
            var gait = GaitSet.Contract;
            Assert.AreEqual(gait.stroll.Stride / 2, StepSound.Metres(gait.stroll.speed, StepSound.CrewShare), .001f);
            Assert.AreEqual(gait.walk.Stride / 2, StepSound.Metres(gait.walk.speed, StepSound.CrewShare), .001f);
            Assert.AreEqual(gait.run.Stride / 2, StepSound.Metres(gait.run.speed, StepSound.CrewShare), .001f);
        }

        [Test]
        public void StepsGetFasterWithSpeedAndNeverRattle()
        {
            float before = 0;
            for (float speed = 1; speed <= 30; speed += .5f)
            {
                float rate = speed / StepSound.Metres(speed, StepSound.OwnShare);
                Assert.GreaterOrEqual(rate, before - .001f, "at " + speed + " m/s");
                Assert.LessOrEqual(rate, StepSound.MostPerSecond + .001f, "at " + speed + " m/s");
                before = rate;
            }
        }

        [TestCase(4, 26)]
        [TestCase(7, 31)]
        public void WalkingTenSecondsGivesItsSteps(float speed, int expected)
        {
            var cadence = new StepCadence();
            cadence.Stand();
            int steps = 0;
            for (int i = 0; i < 600; i++)
                if (cadence.Step(speed * Frame, speed, StepSound.OwnShare, Frame)) steps++;
            Assert.That(steps, Is.InRange(expected - 1, expected + 1));
        }

        [Test]
        public void TheFirstStepComesSoonAfterStandingAndLateAfterLanding()
        {
            var walks = new StepCadence();
            walks.Stand();
            var landed = new StepCadence();
            landed.Land();
            Assert.Greater(FramesToStep(ref landed), FramesToStep(ref walks) * 1.7f);
        }

        [Test]
        public void StandingIsSilent()
        {
            var cadence = new StepCadence();
            for (int i = 0; i < 600; i++) Assert.IsFalse(cadence.Step(.2f * Frame, .2f, StepSound.OwnShare, Frame));
        }

        [Test]
        public void ALongFrameGivesOneStep()
        {
            var cadence = new StepCadence();
            Assert.IsTrue(cadence.Step(40, 4, StepSound.OwnShare, Frame));
            Assert.IsFalse(cadence.Step(4 * Frame, 4, StepSound.OwnShare, Frame));
        }

        [Test]
        public void ARunIsLouderAndHigherThanAWalk()
        {
            Assert.AreEqual(1, StepSound.Volume(4), .001f);
            Assert.AreEqual(1.3f, StepSound.Volume(7), .001f);
            Assert.Less(StepSound.Volume(1.5f), .8f);
            Assert.AreEqual(1, StepSound.Pitch(4), .001f);
            Assert.That(StepSound.Pitch(7), Is.InRange(1.04f, 1.08f));
        }

        [Test]
        public void AFallLandsSoftOrHardByItsSpeed()
        {
            Assert.AreEqual(SoundId.None, StepSound.Landing(1, out float bump));
            Assert.AreEqual(0, bump);
            Assert.AreEqual(SoundId.LandSoft, StepSound.Landing(6, out float jump), "an ordinary jump");
            Assert.AreEqual(SoundId.LandHard, StepSound.Landing(StepSound.HardFrom, out float fall));
            Assert.AreEqual(SoundId.LandHard, StepSound.Landing(60, out float deep));
            Assert.That(jump, Is.InRange(.5f, .9f));
            Assert.Greater(deep, fall);
            Assert.AreEqual(1, deep, .001f);
        }

        [Test]
        public void ASprintThatEndsAtOnceSlides()
        {
            var slide = new SlideStop();
            Assert.IsFalse(slide.Step(7, true, Frame));
            Assert.IsFalse(slide.Step(3, true, .05f));
            Assert.IsTrue(slide.Step(.4f, true, .05f));
            Assert.IsFalse(slide.Step(.1f, true, .05f), "once");
        }

        [Test]
        public void SlowingDownWalkingOffAndLeavingTheGroundDoNotSlide()
        {
            var slide = new SlideStop();
            slide.Step(7, true, Frame);
            slide.Step(4, true, .2f);
            slide.Step(4, true, .2f);
            Assert.IsFalse(slide.Step(.2f, true, .05f), "too slow for a stop");
            slide.Step(7, true, Frame);
            slide.Step(7, false, Frame);
            Assert.IsFalse(slide.Step(0, true, Frame), "jumped off");
            slide = new SlideStop();
            slide.Step(4, true, Frame);
            Assert.IsFalse(slide.Step(0, true, Frame), "a walk just ends");
        }

        private static int FramesToStep(ref StepCadence cadence)
        {
            for (int i = 1; i < 600; i++)
                if (cadence.Step(4 * Frame, 4, StepSound.OwnShare, Frame)) return i;
            return 600;
        }
    }
}
