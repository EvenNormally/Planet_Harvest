using System.Collections;
using NUnit.Framework;
using PlanetHarvest.Planets;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    /// <summary>SWM-01..SWM-05: swimming and diving in a real large lake with the normal keys, without any skill.</summary>
    public class SwimmingPlayTests
    {
        [TearDown] public void RemoveTestDevices() => GameDriver.DisposeCurrent();

        /// <summary>
        /// Distance from the planet centre minus the water level of the basin below the player (each body of the coast
        /// planet has its own level): negative below the surface.
        /// </summary>
        private static float Height(GameDriver game)
        {
            var field = game.Miner.Planet.Earth;
            Vector3 local = game.Miner.Planet.transform.InverseTransformPoint(game.Player.transform.position);
            int body = field.WaterBodyAt(local);
            return local.magnitude - (body >= 0 ? field.LevelOf(body) : field.WaterLevel);
        }

        /// <summary>The deep mountain lake (index 0 of the coast planet).</summary>
        private const int DeepLake = 0;

        /// <summary>Drops the player above the middle of a large lake (the same teleport the game uses).</summary>
        private static IEnumerator IntoLake(GameDriver game, int lake, float above)
        {
            var planet = game.Miner.Planet;
            Vector3 n = planet.Earth.Lakes[lake].Direction;
            Vector3 up = planet.transform.TransformDirection(n);
            // Above the visible (possibly pumped) surface of the lake.
            float level = planet.Earth.LevelOf(lake);
            var surface = lake == 0 ? game.Miner.Landscape.LakeSurface : null;
            if (surface) level *= surface.localScale.x;
            Vector3 world = planet.transform.TransformPoint(n * (level + above));
            Vector3 forward = Vector3.ProjectOnPlane(planet.transform.forward, up).normalized;
            game.Miner.Place(Station.CrewLocation.Planet, world, Quaternion.LookRotation(forward, up));
            yield return new WaitForSeconds(3);
        }

        [UnityTest]
        public IEnumerator Swm01_ThePlayerFloatsAtTheSurfaceInsteadOfSinkingToTheBed()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return IntoLake(game, DeepLake, 1.5f);
            Assert.Greater(Height(game), -1.2f, "floats with the head above water");
            Assert.Less(Height(game), 1.0f, "does not hover above the lake");
            yield return new WaitForSeconds(2);
            Assert.Greater(Height(game), -1.2f, "stays afloat");
        }

        [UnityTest]
        public IEnumerator Swm02_SwimForwardDiveMoveUnderWaterRiseAndSurface()
        {
            using var game = new GameDriver();
            yield return game.Load();
            yield return IntoLake(game, DeepLake, 1);
            Vector3 start = game.Player.transform.position;
            yield return game.HoldFor(2, Key.W);
            Assert.Greater(Vector3.Distance(start, game.Player.transform.position), 2.5f, "swims forward at the surface");
            Assert.Greater(Height(game), -1.2f, "still at the surface");
            yield return game.HoldFor(1.5f, Key.C);
            float deep = Height(game);
            Assert.Less(deep, -2f, "dives on command");
            Vector3 under = game.Player.transform.position;
            yield return game.HoldFor(1, Key.W);
            Assert.Greater(Vector3.ProjectOnPlane(game.Player.transform.position - under, game.Player.transform.up).magnitude, 1.2f,
                "moves forward under water");
            yield return game.HoldFor(.5f, Key.C);
            float lower = Height(game);
            yield return game.HoldFor(1, Key.Space);
            Assert.Greater(Height(game), lower + 1, "swims up");
            yield return game.HoldFor(3, Key.Space);
            Assert.Greater(Height(game), -1.2f, "surfaces");
        }

        [UnityTest]
        public IEnumerator Swm03_FromTheShoreIntoTheLakeAndBackOntoLand()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var planet = game.Miner.Planet;
            var field = planet.Earth;
            int shores = 0;
            // Several different shores of two lakes.
            foreach (var (index, turn) in new[] { (1, 0f), (1, 130f), (2, 250f) })
            {
                var lake = field.Lakes[index];
                float level = field.LevelOf(index);
                Vector3 side = default;
                float d = 2;
                // From the requested direction on, the first shore with swimming depth within 25 m of the water's edge
                // (the spore lake is flat: coves and shoals do not count as a way into deep water).
                for (float extra = 0; extra < 360; extra += 10)
                {
                    side = Quaternion.AngleAxis(turn + extra, lake.Direction) * Vector3.Cross(lake.Direction, Vector3.right).normalized;
                    d = 2;
                    while (d < lake.Radius * 2 && field.SurfaceRadius((lake.Direction * field.Radius + side * d).normalized) < level + .2f) d += .5f;
                    bool deep = false;
                    for (float back = 0; back < 25 && !deep; back += 1)
                        deep = field.SurfaceRadius((lake.Direction * field.Radius + side * (d - back)).normalized) < level - 2.8f;
                    if (deep) break;
                }
                Vector3 n = (lake.Direction * field.Radius + side * (d + 1.5f)).normalized;
                Vector3 up = planet.transform.TransformDirection(n);
                Vector3 inward = Vector3.ProjectOnPlane(planet.transform.TransformDirection(lake.Direction) - up, up).normalized;
                game.Miner.Place(Station.CrewLocation.Planet, planet.transform.TransformPoint(n * (field.SurfaceRadius(n) + 1.3f)),
                    Quaternion.LookRotation(inward, up));
                yield return new WaitForSeconds(1);
                float end = Time.time + 12;
                game.Hold(Key.W);
                bool afloat = false;
                while (Time.time < end && !afloat)
                {
                    Vector3 local = planet.transform.InverseTransformPoint(game.Player.transform.position);
                    afloat = field.SurfaceRadius(local) < level - 2.5f && Height(game) > -1.2f;
                    yield return null;
                }
                game.Release();
                Assert.IsTrue(afloat, $"lake {index} shore {turn}: walks in and floats over deep water");
                // Turn around and swim back out.
                up = game.Player.transform.up;
                game.Miner.Place(Station.CrewLocation.Planet, game.Player.transform.position, Quaternion.LookRotation(
                    -Vector3.ProjectOnPlane(game.Player.transform.forward, up).normalized, up));
                end = Time.time + 20;
                game.Hold(Key.W);
                bool ashore = false;
                while (Time.time < end && !ashore)
                {
                    ashore = game.Player.IsGrounded && Height(game) > .9f;
                    yield return null;
                }
                game.Release();
                Assert.IsTrue(ashore, $"lake {index} shore {turn}: gets back onto land (height {Height(game):F1})");
                shores++;
            }
            Assert.AreEqual(3, shores);
        }

        [UnityTest]
        public IEnumerator Swm04_APartlyPumpedLakeFloatsThePlayerAtItsLowerLevel()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var pump = game.Miner.Pump.Pump;
            pump.Reservoir.Restore(pump.Reservoir.Capacity / 2);
            yield return new WaitForSeconds(.5f);
            var surface = game.Miner.Landscape.LakeSurface;
            yield return IntoLake(game, 0, 1);
            var planet = game.Miner.Planet.transform;
            var filter = surface.GetComponentInChildren<MeshFilter>();
            var mesh = filter.sharedMesh;
            float level = planet.InverseTransformPoint(filter.transform.TransformPoint(mesh.vertices[0])).magnitude;
            float player = planet.InverseTransformPoint(game.Player.transform.position).magnitude;
            Assert.Less(level, game.Miner.Planet.Earth.LevelOf(0) - .2f, "the surface sank");
            Assert.AreEqual(level, player, .7f, "floats at the lowered surface, not at the full level");
            Assert.IsFalse(game.Player.IsGrounded, "floats instead of standing on the bed");
        }
    }
}
