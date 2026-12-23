using System.Collections;
using NUnit.Framework;
using PlanetHarvest.Mining;
using PlanetHarvest.Voxel;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    /// <summary>Mined ground comes apart in the scene: lumps appear with the hole, and nothing about the booking changes.</summary>
    public class GroundBreakPlayTests
    {
        [TearDown]
        public void TearDown() => GameDriver.DisposeCurrent();

        [UnityTest]
        public IEnumerator Break01_MiningWithAToolMakesLumpsAndTheBalanceIsUnchanged()
        {
            var pad = InputSystem.AddDevice<Gamepad>();
            try
            {
                using var game = new GameDriver();
                yield return game.Load();
                var miner = game.Miner;
                InputSystem.QueueStateEvent(pad, new GamepadState { rightStick = Vector2.down });
                yield return new WaitForSeconds(.8f);
                InputSystem.QueueStateEvent(pad, new GamepadState());
                yield return null;
                Assert.AreNotEqual(MaterialId.None, miner.Target, "looks at the ground");
                Assert.IsNotNull(miner.GroundBreaks);
                long made = miner.GroundBreaks.Made, packed = miner.Inventory.Amount;
                int removed = 0;
                void Count(Vector3Int cell) => removed++;
                miner.Planet.CellMined += Count;
                try
                {
                    InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.West));
                    yield return null;
                    yield return null;
                    InputSystem.QueueStateEvent(pad, new GamepadState());
                    for (float limit = Time.realtimeSinceStartup + 3; miner.GroundBreaks.Made == made && Time.realtimeSinceStartup < limit;) yield return null;
                }
                finally { miner.Planet.CellMined -= Count; }
                Assert.Greater(removed, 0, "the drill mined");
                Assert.Greater(miner.GroundBreaks.Made, made, "the ground breaks into lumps");
                Assert.AreEqual(removed * GameDriver.Unit, miner.Inventory.Amount - packed, "every cell is booked once, lumps are only a picture");
                yield return new WaitForSeconds(GroundBreak.LongestLife + .3f);
                Assert.AreEqual(0, miner.GroundBreaks.Live, "all lumps end");
                Assert.AreEqual(0, miner.Planet.Breaks.Waiting);
            }
            finally { InputSystem.RemoveDevice(pad); }
        }

        /// <summary>A direction on the landing meadow in sight of the player, with its ground meshed.</summary>
        private static Vector3 Meadow(VoxelPlanet planet)
        {
            Vector3 n = (Quaternion.AngleAxis(10, Vector3.right) * planet.Earth.SpawnDirection).normalized;
            planet.EnsureLoadedAround(planet.transform.TransformPoint(n * planet.Earth.SurfaceRadius(n)), 30);
            return n;
        }

        private static void Crater(GameDriver game, Vector3 n)
        {
            var planet = game.Miner.Planet;
            Vector3 middle = n * (planet.Earth.SurfaceRadius(n) - 2) / planet.CellSize;
            var job = new ExcavationJob(ExcavationShape.Sphere(middle, 9f / planet.CellSize),
                new HarvestInventory(20000 * GameDriver.Unit), game.Miner.IsFoundation)
            {
                Break = new BreakSource(BreakStyle.Blast, middle, radius: 9)
            };
            game.Miner.Excavations.RunNow(job);
            Assert.Greater(job.Mined, 1000, "a real crater");
        }

        [UnityTest]
        public IEnumerator Break02_ACutReleasesItsLumpsOnlyWhenItIsShown()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var planet = game.Miner.Planet;
            var breaks = game.Miner.GroundBreaks;
            Vector3 n = Meadow(planet);
            Assert.Less(Vector3.Distance(game.Player.transform.position, planet.transform.TransformPoint(n * planet.Earth.SurfaceRadius(n))),
                GroundBreakRenderer.Reach - 15, "in sight of the player");
            yield return null;
            long made = breaks.Made;
            Crater(game, n);
            Assert.IsTrue(planet.CutsPending, "the crater waits for its chunks");
            Assert.Greater(planet.Breaks.Waiting, 50, "its lumps wait with it");
            Assert.AreEqual(made, breaks.Made, "none flies while the old ground still stands");
            for (float limit = Time.realtimeSinceStartup + 5; planet.CutsPending && Time.realtimeSinceStartup < limit;)
            {
                Assert.AreEqual(made, breaks.Made);
                yield return null;
            }
            Assert.IsFalse(planet.CutsPending);
            Assert.Greater(breaks.Made, made + 50, "they fly with the new picture");
            Assert.LessOrEqual(breaks.Live, GroundBreakRenderer.MostPieces);

            // Shown by force (developer scenes, acceptance shots): no lumps at all.
            Vector3 other = (Quaternion.AngleAxis(-10, Vector3.right) * planet.Earth.SpawnDirection).normalized;
            planet.EnsureLoadedAround(planet.transform.TransformPoint(other * planet.Earth.SurfaceRadius(other)), 30);
            for (float limit = Time.realtimeSinceStartup + 5; planet.Breaks.Waiting > 0 && Time.realtimeSinceStartup < limit;) yield return null;
            made = breaks.Made;
            Crater(game, other);
            planet.FlushAllNow();
            yield return null;
            Assert.AreEqual(made, breaks.Made);
            Assert.AreEqual(0, planet.Breaks.Waiting);
        }
    }
}
