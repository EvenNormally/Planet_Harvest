using NUnit.Framework;
using PlanetHarvest.Audio;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>How tractor beams sound: level and pitch, the point that is heard, passing packets, jams told once.</summary>
    public sealed class BeamToneTests
    {
        [Test]
        public void ABeamWithCargoIsLouderThanAJammedOneAndAnEmptyOneIsQuietest()
        {
            Assert.Greater(BeamTone.HumLevel(true, false), BeamTone.HumLevel(true, true));
            Assert.Greater(BeamTone.HumLevel(true, true), BeamTone.HumLevel(false, false));
            Assert.Greater(BeamTone.HumLevel(false, false), 0, "an empty beam still stands there");
            Assert.LessOrEqual(BeamTone.HumLevel(true, false), 1);
        }

        [Test]
        public void NeighbouringChainsHumAHairApartAndWaterLower()
        {
            for (int id = 1; id < 40; id++)
            {
                Assert.AreNotEqual(BeamTone.HumPitch(id, false), BeamTone.HumPitch(id + 1, false), "chains " + id + " and " + (id + 1));
                Assert.That(BeamTone.HumPitch(id, false), Is.InRange(.97f, 1.03f));
                Assert.Less(BeamTone.HumPitch(id, true), BeamTone.HumPitch(id, false));
            }
        }

        [Test]
        public void ABeamIsHeardAtItsPointNearestToTheEar()
        {
            Vector3 from = new Vector3(0, 5, 0), to = new Vector3(20, 5, 0);
            Assert.AreEqual(0, Vector3.Distance(new Vector3(8, 5, 0), BeamTone.Nearest(from, to, new Vector3(8, 1, 3))), .001f);
            Assert.AreEqual(0, Vector3.Distance(from, BeamTone.Nearest(from, to, new Vector3(-9, 0, 0))), .001f, "not beyond its start");
            Assert.AreEqual(0, Vector3.Distance(to, BeamTone.Nearest(from, to, new Vector3(50, 0, 0))), .001f, "not beyond its end");
            Assert.AreEqual(0, Vector3.Distance(from, BeamTone.Nearest(from, from, to)), .001f, "a beam without length");
        }

        [Test]
        public void PacketsPassTheirMastOncePerStep()
        {
            int passes = 0;
            float before = 0;
            for (int frame = 1; frame <= 300; frame++)
            {
                float now = frame * .031f % 1;
                if (BeamTone.Passes(before, now)) passes++;
                before = now;
            }
            Assert.AreEqual(9, passes, "9.3 steps");
            Assert.IsFalse(BeamTone.Passes(.5f, .5f), "a chain that stands");
            Assert.IsTrue(BeamTone.Passes(.7f, .1f), "a slow frame went over the end of the step");
            Assert.IsFalse(BeamTone.Passes(.9f, .1f), "it had passed before");
        }

        [Test]
        public void AJamIsToldOnceAndAgainOnlyAfterACalmWhile()
        {
            var watch = new JamWatch();
            Assert.AreEqual(0, Told(ref watch, true, JamWatch.TellAfter * .5f), "a moment is no jam");
            Assert.AreEqual(1, Told(ref watch, true, 10));
            Assert.AreEqual(0, Told(ref watch, false, JamWatch.CalmFor * .5f));
            Assert.AreEqual(0, Told(ref watch, true, 10), "it only took a little in between");
            Assert.AreEqual(0, Told(ref watch, false, JamWatch.CalmFor + 1));
            Assert.AreEqual(1, Told(ref watch, true, 10));
        }

        [Test]
        public void AJamFromASaveIsOldNews()
        {
            var watch = new JamWatch();
            watch.Know();
            Assert.AreEqual(0, Told(ref watch, true, 20));
            Assert.AreEqual(0, Told(ref watch, false, JamWatch.CalmFor + 1));
            Assert.AreEqual(1, Told(ref watch, true, 5), "the next one is new");
        }

        private static int Told(ref JamWatch watch, bool jammed, float seconds)
        {
            int told = 0;
            for (float t = 0; t < seconds; t += .05f) if (watch.Step(jammed, .05f)) told++;
            return told;
        }
    }
}
