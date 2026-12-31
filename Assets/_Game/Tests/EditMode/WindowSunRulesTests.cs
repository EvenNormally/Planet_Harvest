using NUnit.Framework;
using PlanetHarvest.Station;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>The sun as the station sees it: one day per orbit, a short night, and dawn over the crew's base.</summary>
    public class WindowSunRulesTests
    {
        private const float Midnight = 1 - WindowSunRules.BaseAfterMidnight / 360;

        [Test]
        public void ItGoesRoundOncePerOrbitAndNeverBack()
        {
            float before = WindowSunRules.Angle(Midnight), way = 0;
            for (int i = 1; i <= 720; i++)
            {
                float now = WindowSunRules.Angle(Mathf.Repeat(Midnight + i / 720f, 1)), step = Mathf.DeltaAngle(before, now);
                Assert.Greater(step, 0, $"step {i}");
                Assert.Less(step, 1.2f, $"no jump at step {i}");
                way += step;
                before = now;
            }
            Assert.AreEqual(360, way, .1f);
        }

        [Test]
        public void MidnightHidesTheSunAndNoonLightsTheWholeDisc()
        {
            float midnight = WindowSunRules.Angle(Midnight + 1e-5f), noon = WindowSunRules.Angle(Mathf.Repeat(Midnight + .5f, 1));
            Assert.AreEqual(0, Mathf.DeltaAngle(0, midnight), .1f);
            Assert.AreEqual(180, noon, .1f);
            Assert.IsTrue(WindowSunRules.Eclipsed(midnight));
            Assert.Greater(WindowSunRules.FromPlanet(noon), 160, "behind the station");
            Assert.AreEqual(1, WindowSunRules.Local(33).magnitude, 1e-4f);
        }

        [Test]
        public void TheNightIsShort()
        {
            int dark = 0;
            for (int i = 0; i < 1000; i++) if (WindowSunRules.Eclipsed(WindowSunRules.Angle(i / 1000f))) dark++;
            Assert.That(dark, Is.InRange(40, 110), "of a thousand moments: about a minute of the ten the orbit takes");
        }

        /// <summary>Degrees the sun stands over the horizon of the base (which lies below the station at phase 0).</summary>
        private static float OverTheBase(float phase)
        {
            // The station's axes in the frame of the orbit: outward and along its flight.
            float a = phase * 2 * Mathf.PI;
            Vector3 sun = WindowSunRules.Local(WindowSunRules.Angle(Mathf.Repeat(phase, 1)));
            return 90 - Vector3.Angle(sun, new Vector3(-Mathf.Sin(a), 0, Mathf.Cos(a)));
        }

        [Test]
        public void TheBaseComesIntoViewInTheDarkAndLiesInTheMorningSunBelowTheStation()
        {
            // The rim of what can be seen lies 63 degrees from the point below the station.
            Assert.Less(OverTheBase(-.14f), -5, "its lights are on when it comes over the edge");
            Assert.That(OverTheBase(0), Is.InRange(8, 25), "long shadows when it passes below");
            Assert.Greater(OverTheBase(.1f), 5, "and daylight as long as it is in view");
        }
    }
}
