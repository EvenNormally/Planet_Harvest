using NUnit.Framework;
using PlanetHarvest.Planets;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>The sun on the ground: always day, carried along with whoever walks, and a steady round of its own.</summary>
    public class SunCourseTests
    {
        private const float Radius = 340, Elevation = PlanetAtmosphere.SunElevation;

        private static float Over(Vector3 sun, Vector3 up) => 90 - Vector3.Angle(sun, up);

        [Test]
        public void ItIsAlwaysDayWhereverOneWalks()
        {
            var random = new System.Random(7219);
            Vector3 up = Vector3.up, sun = SunCourse.Level(Vector3.forward, up, Elevation);
            for (int i = 0; i < 4000; i++)
            {
                // A step of up to six degrees over the planet in any direction, and a second of the day.
                var wander = new Vector3((float)random.NextDouble() - .5f, (float)random.NextDouble() - .5f, (float)random.NextDouble() - .5f);
                Vector3 next = (up + wander * .2f).normalized;
                sun = SunCourse.Turn(SunCourse.Carry(sun, up, next, Elevation), next, SunCourse.DegreesPerSecond);
                up = next;
                Assert.AreEqual(Elevation, Over(sun, up), .01f, $"step {i}");
                Assert.AreEqual(1, sun.magnitude, 1e-4f);
            }
        }

        [Test]
        public void WalkingRoundThePoleDoesNotSwingTheSun()
        {
            // A circle of fifteen metres round the pole, where the landing base lies: the sun placed by north went once round
            // the whole sky on it (and leapt where north gives way to its stand-in, eleven metres from the pole). Carried
            // along, it turns with the walker's own up and no more.
            Vector3 At(float degrees)
            {
                float a = degrees * Mathf.Deg2Rad;
                return new Vector3(Mathf.Cos(a) * 15, Radius, Mathf.Sin(a) * 15).normalized;
            }
            Vector3 up = At(0), sun = PlanetAtmosphere.LocalSunDirection(up, Vector3.up, Vector3.forward), first = sun;
            float byNorth = 0;
            Vector3 north = sun;
            for (int i = 1; i <= 360; i++)
            {
                Vector3 next = At(i), carried = SunCourse.Carry(sun, up, next, Elevation);
                Assert.LessOrEqual(Vector3.Angle(sun, carried), Vector3.Angle(up, next) + .01f, $"step {i}");
                Vector3 placed = PlanetAtmosphere.LocalSunDirection(next, Vector3.up, Vector3.forward);
                byNorth += Vector3.Angle(north, placed);
                north = placed;
                sun = carried;
                up = next;
            }
            Assert.Less(Vector3.Angle(first, sun), 1, "back where the walk began the sun is where it was");
            Assert.Greater(byNorth, 200, "the fault this replaces: by north the sun flew round the sky");
        }

        [Test]
        public void TheDayGoesRoundEvenlyAndKeepsItsHeight()
        {
            Vector3 up = new Vector3(.3f, .8f, -.5f).normalized, sun = SunCourse.Level(Vector3.right, up, Elevation), first = sun;
            float step = SunCourse.DegreesPerSecond * 10, width = Mathf.Cos(Elevation * Mathf.Deg2Rad);
            int steps = Mathf.RoundToInt(SunCourse.DayMinutes * 60 / 10);
            for (int i = 0; i < steps; i++)
            {
                Vector3 next = SunCourse.Turn(sun, up, step);
                // The same small way in every ten seconds: the arc on the circle the sun runs on.
                Assert.AreEqual(step * width, Vector3.Angle(sun, next), .02f, $"step {i}");
                Assert.AreEqual(Elevation, Over(next, up), .01f);
                sun = next;
            }
            Assert.Less(Vector3.Angle(first, sun), .5f, "once round in a day");
        }

        [Test]
        public void NoPlaceLeavesTheSunWithoutADirection()
        {
            Vector3 sun = SunCourse.Level(Vector3.forward, Vector3.up, Elevation);
            // To the far side of the planet in one step, and a sun that stood right overhead.
            foreach (var carried in new[] { SunCourse.Carry(sun, Vector3.up, Vector3.down, Elevation), SunCourse.Level(Vector3.up, Vector3.up, Elevation),
                         SunCourse.Level(Vector3.right, Vector3.right, Elevation), SunCourse.Carry(sun, Vector3.up, Vector3.up, Elevation) })
            {
                Assert.IsFalse(float.IsNaN(carried.x) || float.IsNaN(carried.y) || float.IsNaN(carried.z));
                Assert.AreEqual(1, carried.magnitude, 1e-4f);
            }
            Assert.AreEqual(Elevation, Over(SunCourse.Carry(sun, Vector3.up, Vector3.down, Elevation), Vector3.down), .01f);
            Assert.Less(Vector3.Angle(sun, SunCourse.Carry(sun, Vector3.up, Vector3.up, Elevation)), .01f, "standing still moves nothing");
        }
    }
}
