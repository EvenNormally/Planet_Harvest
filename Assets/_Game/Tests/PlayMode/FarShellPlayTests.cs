using System.Collections;
using NUnit.Framework;
using PlanetHarvest.Mining;
using UnityEngine;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    /// <summary>B-15: the far view of the planet shows craters dug far from the camera.</summary>
    public class FarShellPlayTests
    {
        [TearDown]
        public void TearDown() => GameDriver.DisposeCurrent();

        [UnityTest]
        public IEnumerator Far01_ACraterFarAwayLowersTheFarViewAndNothingElse()
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            var planet = miner.Planet;
            var shell = planet.FarShell;
            Assert.NotNull(shell);
            // A quarter of the way round the planet from the spawn: far outside the meshed near range.
            Vector3 n = (Quaternion.AngleAxis(90, Vector3.right) * planet.Earth.SpawnDirection).normalized;
            Vector3 other = (Quaternion.AngleAxis(-60, Vector3.right) * planet.Earth.SpawnDirection).normalized;
            float before = shell.ShownRadius(n), untouched = shell.ShownRadius(other);
            int refreshes = shell.Refreshes;
            float surface = planet.Earth.SurfaceRadius(n);
            var crater = new ExcavationJob(ExcavationShape.Sphere(n * (surface - 2) / planet.CellSize, 12 / planet.CellSize),
                new HarvestInventory(20000 * GameDriver.Unit), miner.IsFoundation);
            miner.Excavations.RunNow(crater);
            Assert.Greater(crater.Mined, 3000, "a real crater");
            for (int i = 0; i < 600 && shell.PendingTiles > 0; i++) yield return null;
            yield return null;
            float after = shell.ShownRadius(n);
            Debug.Log($"[QA] far shell: {before:0.0} m -> {after:0.0} m over the crater, {shell.Refreshes - refreshes} tiles refreshed");
            Assert.Greater(shell.Refreshes, refreshes, "the touched tiles were rebuilt");
            Assert.Greater(before - after, 6, "the far view sinks into the crater");
            Assert.AreEqual(untouched, shell.ShownRadius(other), 1e-3f, "untouched tiles keep the baked surface");
        }
    }
}
