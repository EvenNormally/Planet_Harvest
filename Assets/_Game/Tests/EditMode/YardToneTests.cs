using NUnit.Framework;
using PlanetHarvest.Audio;
using PlanetHarvest.Progression;

namespace PlanetHarvest.Tests
{
    /// <summary>The yard of the cannon: containers that open and fill, the sinking platform, moments of a timeline.</summary>
    public sealed class YardToneTests
    {
        [Test]
        public void AFullContainerIsToldAlsoWhenTheLoaderTakesItAtOnce()
        {
            Assert.AreEqual(ContainerCue.Filled, YardTone.Cue(CapsuleState.Filling, CapsuleState.Ready));
            Assert.AreEqual(ContainerCue.Filled, YardTone.Cue(CapsuleState.Filling, CapsuleState.Lifting));
            Assert.AreEqual(ContainerCue.None, YardTone.Cue(CapsuleState.Ready, CapsuleState.Lifting), "told when it became full");
            Assert.AreEqual(ContainerCue.None, YardTone.Cue(CapsuleState.Lifting, CapsuleState.Chambered));
        }

        [Test]
        public void ANewStageOpensTheContainersItAsksFor()
        {
            Assert.AreEqual(ContainerCue.Opened, YardTone.Cue(CapsuleState.None, CapsuleState.Filling));
            Assert.AreEqual(ContainerCue.Opened, YardTone.Cue(CapsuleState.Chambered, CapsuleState.Filling));
            Assert.AreEqual(ContainerCue.None, YardTone.Cue(CapsuleState.Chambered, CapsuleState.None), "it is not needed any more");
            Assert.AreEqual(ContainerCue.None, YardTone.Cue(CapsuleState.Filling, CapsuleState.None));
            Assert.AreEqual(ContainerCue.None, YardTone.Cue(CapsuleState.Filling, CapsuleState.Filling));
        }

        [Test]
        public void TheFlowRisesWithTheLoadAndThePlatformWithItsSpeed()
        {
            Assert.Less(YardTone.FillPitch(0), YardTone.FillPitch(.5f));
            Assert.Less(YardTone.FillPitch(.5f), YardTone.FillPitch(1));
            Assert.AreEqual(YardTone.FillPitch(1), YardTone.FillPitch(3));
            Assert.AreEqual(0, YardTone.SinkLevel(0));
            Assert.AreEqual(1, YardTone.SinkLevel(1), .001f);
            Assert.Less(YardTone.SinkPitch(.2f), YardTone.SinkPitch(1));
        }

        [Test]
        public void AMomentIsCrossedExactlyOnce()
        {
            int crossed = 0;
            float before = -1;
            for (float now = 0; now < 5; now += .13f)
            {
                if (YardTone.Crossed(before, now, 2)) crossed++;
                before = now;
            }
            Assert.AreEqual(1, crossed);
            Assert.IsTrue(YardTone.Crossed(1.9f, 2, 2));
            Assert.IsFalse(YardTone.Crossed(2, 2.1f, 2));
        }
    }
}
