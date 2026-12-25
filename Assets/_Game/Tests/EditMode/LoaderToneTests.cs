using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Audio;
using PlanetHarvest.Logistics;
using PlanetHarvest.Progression;

namespace PlanetHarvest.Tests
{
    /// <summary>The loader arm: grip, lift and drop sound once per container, its drive follows the claw.</summary>
    public sealed class LoaderToneTests
    {
        [Test]
        public void EveryContainerIsGrippedLiftedAndDroppedOnce()
        {
            var furthest = LoaderStage.Rest;
            for (int run = 0; run < 2; run++)
            {
                var heard = new List<SoundId>();
                for (float t = 0; t < EarthFreight.LiftSeconds; t += .1f) Note(LoaderMotion.At(true, false, t / EarthFreight.LiftSeconds, 90).Stage, ref furthest, heard);
                for (float t = 0; t < EarthFreight.ReturnSeconds; t += .1f) Note(LoaderMotion.At(true, true, t / EarthFreight.ReturnSeconds, 90).Stage, ref furthest, heard);
                CollectionAssert.AreEqual(new[] { SoundId.LoaderGrip, SoundId.LoaderLift, SoundId.LoaderDrop }, heard, "run " + run);
                if (run == 0) Note(LoaderMotion.At(false, false, 0).Stage, ref furthest, heard);
            }
        }

        [Test]
        public void AGuestSetBackByTheHostHearsNoStageTwice()
        {
            var furthest = LoaderStage.Reach;
            Assert.AreEqual(SoundId.LoaderGrip, LoaderTone.Reach(LoaderStage.Grip, ref furthest));
            Assert.AreEqual(SoundId.None, LoaderTone.Reach(LoaderStage.Reach, ref furthest));
            Assert.AreEqual(SoundId.None, LoaderTone.Reach(LoaderStage.Grip, ref furthest));
            Assert.AreEqual(SoundId.LoaderLift, LoaderTone.Reach(LoaderStage.Raise, ref furthest));
        }

        [Test]
        public void TheDriveIsSilentAtRestAndRisesWithTheSpeed()
        {
            Assert.AreEqual(0, LoaderTone.DriveLevel(0));
            Assert.AreEqual(1, LoaderTone.DriveLevel(LoaderTone.FullSpeed + 1), .001f);
            Assert.Greater(LoaderTone.DriveLevel(2), .3f, "a slow claw is heard as well");
            float last = 0;
            for (float speed = 0; speed <= 30; speed += 1)
            {
                float pitch = LoaderTone.DrivePitch(speed);
                Assert.GreaterOrEqual(pitch, last);
                Assert.That(pitch, Is.InRange(.6f, 1.8f));
                last = pitch;
            }
        }

        private static void Note(LoaderStage stage, ref LoaderStage furthest, List<SoundId> heard)
        {
            var cue = LoaderTone.Reach(stage, ref furthest);
            if (cue != SoundId.None) heard.Add(cue);
        }
    }
}
