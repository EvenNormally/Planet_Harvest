using System.Collections;
using NUnit.Framework;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Voxel;
using UnityEngine;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    /// <summary>A large excavation appears in one piece: its chunks keep their old mesh and collider until all are ready.</summary>
    public class CutSwapPlayTests
    {
        [TearDown]
        public void TearDown() => GameDriver.DisposeCurrent();

        /// <summary>A direction on the landing meadow about 60 m from the base, with its ground meshed.</summary>
        private static Vector3 Meadow(VoxelPlanet planet)
        {
            Vector3 n = (Quaternion.AngleAxis(10, Vector3.right) * planet.Earth.SpawnDirection).normalized;
            planet.EnsureLoadedAround(planet.transform.TransformPoint(n * planet.Earth.SurfaceRadius(n)), 30);
            return n;
        }

        /// <summary>Distance from 20 m above the untouched surface down to the collider of the ground.</summary>
        private static float Ground(VoxelPlanet planet, Vector3 n)
        {
            Physics.SyncTransforms();
            Vector3 from = planet.transform.TransformPoint(n * (planet.Earth.SurfaceRadius(n) + 20));
            Assert.IsTrue(Physics.Raycast(from, -planet.transform.TransformDirection(n), out var hit, 90, GroundLayer.GroundMask,
                QueryTriggerInteraction.Ignore), "ground below");
            return hit.distance;
        }

        private static ExcavationJob Crater(GameDriver game, Vector3 n)
        {
            var planet = game.Miner.Planet;
            var job = new ExcavationJob(ExcavationShape.Sphere(n * (planet.Earth.SurfaceRadius(n) - 2) / planet.CellSize, 9f / planet.CellSize),
                new HarvestInventory(20000 * GameDriver.Unit), game.Miner.IsFoundation);
            game.Miner.Excavations.RunNow(job);
            Assert.Greater(job.Mined, 1000, "a real crater");
            return job;
        }

        [UnityTest]
        public IEnumerator Cut01_FlushAllNowShowsAWaitingCutAtOnce()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var planet = game.Miner.Planet;
            Vector3 n = Meadow(planet);
            float before = Ground(planet, n);
            Crater(game, n);
            Assert.IsTrue(planet.CutsPending, "the crater waits for its chunks");
            Assert.Greater(planet.WaitingChunks, 3);
            Assert.AreEqual(before, Ground(planet, n), .01f, "until then the old ground carries");
            planet.FlushAllNow();
            Assert.IsFalse(planet.CutsPending, "nothing waits after FlushAllNow");
            Assert.AreEqual(0, planet.WaitingChunks);
            Assert.AreEqual(0, planet.PendingRebuilds);
            Assert.Greater(Ground(planet, n), before + 6, "mesh collider and voxels agree at once");
        }

        [UnityTest]
        public IEnumerator Cut02_ACutShowsByItselfAndGroundLoadedForSomeoneNeverWaits()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var planet = game.Miner.Planet;
            Vector3 n = Meadow(planet);
            float before = Ground(planet, n);
            Crater(game, n);
            for (float limit = Time.realtimeSinceStartup + 5; planet.CutsPending && Time.realtimeSinceStartup < limit;) yield return null;
            Assert.IsFalse(planet.CutsPending, "the closed cut shows without help");
            for (float limit = Time.realtimeSinceStartup + 5; planet.PendingRebuilds > 0 && Time.realtimeSinceStartup < limit;) yield return null;
            Assert.Greater(Ground(planet, n), before + 6);

            // A second one, and someone arrives there in the same moment.
            Vector3 other = (Quaternion.AngleAxis(14, Vector3.right) * planet.Earth.SpawnDirection).normalized;
            Vector3 at = planet.transform.TransformPoint(other * planet.Earth.SurfaceRadius(other));
            planet.EnsureLoadedAround(at, 30);
            before = Ground(planet, other);
            Crater(game, other);
            Assert.IsTrue(planet.CutsPending);
            planet.EnsureLoadedAround(at, 30);
            Assert.IsFalse(planet.CutsPending, "arriving ground does not wait");
            Assert.Greater(Ground(planet, other), before + 6);
        }

        [UnityTest]
        public IEnumerator Cut03_ACutThatIsDugForTooLongShowsWhatIsReady()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            var planet = miner.Planet;
            Vector3 n = Meadow(planet);
            float middle = planet.Earth.SurfaceRadius(n) - 60;
            int rate = Application.targetFrameRate, sync = QualitySettings.vSyncCount;
            // Slow frames: the dig then surely takes longer than a cut may wait (its work per frame is fixed).
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 30;
            try
            {
                int timeouts = planet.CutTimeouts;
                for (int i = 0; i < 2; i++)
                    Assert.IsTrue(miner.Excavations.Enqueue(new ExcavationJob(
                        ExcavationShape.Sphere(n * (middle - i * 12) / planet.CellSize, 40f / planet.CellSize),
                        new HarvestInventory(400000 * GameDriver.Unit), miner.IsFoundation)));
                bool waited = false;
                for (float limit = Time.realtimeSinceStartup + 30; miner.Excavations.Active > 0 && planet.CutTimeouts == timeouts &&
                     Time.realtimeSinceStartup < limit;)
                {
                    waited |= planet.CutsPending;
                    yield return null;
                }
                Assert.IsTrue(waited, "the cut waits first");
                Assert.Greater(planet.CutTimeouts, timeouts, "but not for ever");
                Assert.Greater(miner.Excavations.Active, 0, "it was still being dug");
                miner.Excavations.CancelAll();
                for (float limit = Time.realtimeSinceStartup + 5; planet.CutsPending && Time.realtimeSinceStartup < limit;) yield return null;
                Assert.IsFalse(planet.CutsPending, "a cancelled dig leaves no waiting cut behind");
            }
            finally
            {
                QualitySettings.vSyncCount = sync;
                Application.targetFrameRate = rate;
            }
        }
    }
}
