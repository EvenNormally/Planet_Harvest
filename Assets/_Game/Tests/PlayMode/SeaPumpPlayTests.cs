using System.Collections;
using NUnit.Framework;
using PlanetHarvest.Planets;
using UnityEngine;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    /// <summary>The sea as a pumpable body in the scene: its surface sinks in steps, lays ground dry and finally vanishes.</summary>
    public class SeaPumpPlayTests
    {
        /// <summary>Sets the remaining share of a water body (the scene shows it within a few seconds).</summary>
        private static void SetFill(GameDriver game, int body, float fill) => game.Miner.Landscape.Water.SetFill(body, fill);

        /// <summary>A direction of a body whose original ground lies between two depths below its full level.</summary>
        private static Vector3 Spot(EarthPlanetField field, int body, float minDepth, float maxDepth)
        {
            for (int i = 0; i < 20000; i++)
            {
                Vector3 d = CoastWorldSurvey.Fibonacci(i, 20000);
                if (field.WaterBodyAt(d) != body) continue;
                float depth = field.LevelOf(body) - field.SurfaceRadius(d);
                if (depth > minDepth && depth < maxDepth) return d;
            }
            Assert.Fail($"no ground of body {body} between {minDepth} and {maxDepth} m");
            return default;
        }

        /// <summary>Radius (planet-local) of the first vertex of a body's first surface mesh: where the picture is.</summary>
        private static float SurfaceRadius(GameDriver game, Transform body)
        {
            var filter = body.GetComponentInChildren<MeshFilter>();
            return game.Miner.Planet.transform.InverseTransformPoint(filter.transform.TransformPoint(filter.sharedMesh.vertices[0])).magnitude;
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator Sea01_TheSeaSinksInStepsLaysGroundDryAndFinallyHasNoSurface()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var planet = game.Miner.Planet;
            var field = planet.Earth;
            var landscape = game.Miner.Landscape;
            var levels = landscape.Water;
            int sea = field.SeaIndex;
            var surface = landscape.WaterBodies[sea];
            float full = field.LevelOf(sea);
            Vector3 shallow = Spot(field, sea, 1.5f, 3), deep = Spot(field, sea, 15, 24);
            Vector3 shallowGround = planet.transform.TransformPoint(shallow * (field.SurfaceRadius(shallow) + .1f));
            Vector3 deepGround = planet.transform.TransformPoint(deep * (field.SurfaceRadius(deep) + .1f));
            Assert.IsTrue(landscape.InLake(shallowGround), "the full sea covers the shallows");
            Assert.AreEqual(full, SurfaceRadius(game, surface), .01f, "the surface starts at the full level");
            float last = full;
            foreach (float fill in new[] { .75f, .5f, .25f })
            {
                SetFill(game, sea, fill);
                yield return new WaitForSeconds(2.5f);
                float shown = SurfaceRadius(game, surface);
                TestContext.WriteLine($"fill {fill:P0}: surface at {shown - field.Radius:F2} m");
                Assert.Less(shown, last - .5f, $"the surface sank at {fill:P0}");
                Assert.AreEqual(levels.Basins.Level(sea, fill), shown, .05f, "it stands where the basin curve puts it");
                Assert.IsTrue(surface.gameObject.activeSelf);
                Assert.IsTrue(landscape.TryWaterDepth(deepGround, out float depth), "the deep still holds water");
                Assert.AreEqual(shown - field.SurfaceRadius(deep) - .1f, depth, .1f, "depth is measured from the visible surface");
                last = shown;
            }
            Assert.IsFalse(landscape.InLake(shallowGround), "the former shallows are land now");
            Assert.IsFalse(landscape.TryWaterDepth(shallowGround, out _), "nobody swims there");
            for (int body = 0; body < field.Lakes.Count; body++)
                if (body != sea) Assert.AreEqual(1, landscape.WaterBodies[body].localScale.x, 1e-5f, field.Lakes[body].Name + " did not move");
            SetFill(game, sea, 0);
            yield return new WaitForSeconds(.5f);
            Assert.IsFalse(surface.gameObject.activeSelf, "an empty sea has no surface");
            Assert.IsFalse(landscape.TryWaterDepth(deepGround, out _), "and no water");
            Assert.IsFalse(landscape.InLake(deepGround), "its bed can be built on");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator Sea02_ThePlayerFloatsAtTheLoweredSeaLevel()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var planet = game.Miner.Planet;
            var field = planet.Earth;
            var landscape = game.Miner.Landscape;
            int sea = field.SeaIndex;
            SetFill(game, sea, .5f);
            yield return new WaitForSeconds(2.5f);
            float level = landscape.Water.Shown(sea);
            Assert.Less(level, field.LevelOf(sea) - 3, "half the sea is gone");
            Vector3 deep = Spot(field, sea, 15, 24);
            Vector3 up = planet.transform.TransformDirection(deep);
            game.Miner.Place(Station.CrewLocation.Planet, planet.transform.TransformPoint(deep * (level + 1)),
                Quaternion.LookRotation(Vector3.ProjectOnPlane(planet.transform.forward, up).normalized, up));
            yield return new WaitForSeconds(3);
            float height = planet.transform.InverseTransformPoint(game.Player.transform.position).magnitude - level;
            TestContext.WriteLine($"sea at {level - field.Radius:F2} m, player {height:F2} m above it");
            Assert.IsTrue(game.Player.IsSwimming, "swims in the lowered sea");
            Assert.AreEqual(-.4f, height, .9f, "floats at the lowered surface, not at the old sea level");
            Assert.IsFalse(game.Player.IsGrounded);
        }
    }
}
