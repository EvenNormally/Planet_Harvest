using NUnit.Framework;
using PlanetHarvest.Station;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>Timing of the first look at the planet: dark, shutters, sunrise, and back to the real sun without a jump.</summary>
    public class PlanetRevealRulesTests
    {
        [Test]
        public void ItOpensOnTheNightSideAndTheSunRisesBehindThePlanet()
        {
            Assert.AreEqual(0, PlanetRevealRules.Shutters(0, false));
            Assert.AreEqual(1, PlanetRevealRules.Shutters(PlanetRevealRules.ShuttersOpen, false));
            Assert.AreEqual(1, PlanetRevealRules.Shutters(0, true), "with reduced motion nothing folds");
            Assert.AreEqual(0, PlanetRevealRules.Dim(0));
            Assert.AreEqual(1, PlanetRevealRules.Dim(PlanetRevealRules.Dark), 1e-4f);
            Assert.AreEqual(0, PlanetRevealRules.Dim(PlanetRevealRules.LightBack), 1e-4f);
            for (float t = 0; t <= PlanetRevealRules.ShuttersOpen; t += .1f)
                Assert.IsTrue(WindowSunRules.Eclipsed(PlanetRevealRules.Sun(t, 200)), $"still night at {t}");
            Assert.IsFalse(WindowSunRules.Eclipsed(PlanetRevealRules.Sun(PlanetRevealRules.SunUp, 200)));
            Assert.AreEqual(0, PlanetRevealRules.Hologram(PlanetRevealRules.SunUp), "the real planet has the stage");
            Assert.AreEqual(1, PlanetRevealRules.Hologram(PlanetRevealRules.HologramBack), 1e-4f);
        }

        [Test]
        public void TheSunEndsWhereItBelongsWhereverTheStationIs()
        {
            const float step = 1 / 30f;
            for (int k = 0; k < 40; k++)
            {
                float phase = k / 40f, goal = 0, before = PlanetRevealRules.NightAngle;
                float Real(float t) => WindowSunRules.Angle(Mathf.Repeat(phase + t / SpaceStationHub.OrbitSeconds, 1));
                for (float t = 0; t < PlanetRevealRules.Settled + 1; t += step)
                {
                    goal = t < PlanetRevealRules.SunUp ? PlanetRevealRules.Goal(Real(t)) : PlanetRevealRules.Follow(goal, Real(t));
                    float now = PlanetRevealRules.Sun(t, goal);
                    Assert.Less(Mathf.Abs(now - before), .6f, $"phase {phase}, no jump at {t}");
                    before = now;
                }
                Assert.AreEqual(0, Mathf.DeltaAngle(before, Real(PlanetRevealRules.Settled + 1)), .2f, $"phase {phase}: the real sun again");
            }
        }

        [Test]
        public void TheGoalLiesAheadOrALittleBehind()
        {
            for (float real = 0; real < 360; real += 7)
            {
                float goal = PlanetRevealRules.Goal(real);
                Assert.That(goal - PlanetRevealRules.MorningAngle, Is.InRange(-PlanetRevealRules.Backwards, 360 - PlanetRevealRules.Backwards));
                Assert.AreEqual(0, Mathf.DeltaAngle(goal, real), .01f);
            }
            Assert.AreEqual(362, PlanetRevealRules.Follow(358, 2), .01f, "the orbit began anew, the sun did not");
        }

        [Test]
        public void TheCupolaBeginsBehindItsDoor()
        {
            Assert.IsTrue(PlanetRevealRules.Inside(new Vector3(0, 1.1f, -5.6f)));
            Assert.IsTrue(PlanetRevealRules.Inside(new Vector3(0, 1.1f, -9.4f)), "at the panes");
            Assert.IsFalse(PlanetRevealRules.Inside(new Vector3(0, 1.1f, -2.7f)), "in the doorway");
            Assert.IsFalse(PlanetRevealRules.Inside(new Vector3(0, 1.1f, 12)));
        }
    }
}
