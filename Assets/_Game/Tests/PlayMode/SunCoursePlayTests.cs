using System.Collections;
using NUnit.Framework;
using PlanetHarvest.Planets;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// The sun in the running game (#637): the landing base lies at the pole, where a sun placed by north flew round the sky
    /// with every few steps. Carried along with the walker it keeps its height, and turns no more than the walker's own "up"
    /// and its steady round allow.
    /// </summary>
    public class SunCoursePlayTests
    {
        [TearDown]
        public void TearDown() => GameDriver.DisposeCurrent();

        [UnityTest]
        public IEnumerator TheSunKeepsItsPlaceInTheSkyWhileOneWalksAtThePole()
        {
            var game = new GameDriver();
            yield return game.Load();
            var planet = game.Miner.Planet.transform;
            var sun = RenderSettings.sun.transform;
            var view = Camera.main.transform;
            yield return null;
            yield return null;
            Vector3 Up() => (view.position - planet.position).normalized;
            Vector3 lastSun = -sun.forward, lastUp = Up(), lastPlace = view.position;
            float walked = 0, worst = 0;
            foreach (var key in new[] { Key.W, Key.D, Key.S, Key.A })
            {
                game.Hold(key);
                for (float end = Time.time + 2.5f; Time.time < end;)
                {
                    yield return null;
                    Vector3 now = -sun.forward, up = Up();
                    Assert.AreEqual(PlanetAtmosphere.SunElevation, 90 - Vector3.Angle(now, up), .5f, "always the same height over the horizon");
                    // The camera moves after the sun was set this frame: a little play for that.
                    float turned = Vector3.Angle(lastSun, now);
                    float allowed = Vector3.Angle(lastUp, up) + SunCourse.DegreesPerSecond * Time.deltaTime + .15f;
                    worst = Mathf.Max(worst, turned - allowed);
                    Assert.LessOrEqual(turned, allowed, $"the sun leapt while walking with {key}");
                    walked += (view.position - lastPlace).magnitude;
                    lastSun = now;
                    lastUp = up;
                    lastPlace = view.position;
                }
            }
            game.Release();
            yield return null;
            Assert.Greater(walked, 8, "the walk went somewhere");
            Debug.Log($"[SunCourse] walked {walked:0.0} m at the pole, largest excess {worst:0.000}°");
        }
    }
}
