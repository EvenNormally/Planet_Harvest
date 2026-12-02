using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Mining;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Load test for giant excavations (ENTSCHEIDUNGEN.md #105): a 20-m crater beside the player plus six large jobs
    /// at once (a giant robot fleet) run through the shared scheduler. Measures the scheduler's frame time, meshing
    /// time and frame times, and checks that every removed cell is booked exactly once.
    /// </summary>
    [Category("Profiling")]
    public class ExcavationLoadPlayTests
    {
        [UnityTest]
        public IEnumerator GiantCraterAndSixMachinesStayWithinTheFrameBudgetAndBookEveryCell()
        {
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            yield return new WaitForSeconds(.5f);
            var miner = Object.FindFirstObjectByType<EarthMining>();
            var planet = miner.Planet;
            var scheduler = miner.Excavations;
            Assert.IsNotNull(scheduler);
            // Baseline: the same scene without excavations (the editor's own frame cost).
            double baseSum = 0, baseMax = 0;
            for (int i = 0; i < 60; i++)
            {
                yield return null;
                baseSum += Time.unscaledDeltaTime * 1000;
                baseMax = System.Math.Max(baseMax, Time.unscaledDeltaTime * 1000);
            }

            Vector3 local = planet.transform.InverseTransformPoint(miner.transform.position);
            Vector3 up = local.normalized;
            Vector3 side = Vector3.Cross(up, Vector3.forward).normalized;
            if (side.sqrMagnitude < .5f) side = Vector3.Cross(up, Vector3.right).normalized;
            Vector3 ahead = Vector3.Cross(side, up);

            const long Big = 400000 * HarvestInventory.CubicMetre;
            var packs = new List<HarvestInventory>();
            var jobs = new List<ExcavationJob>();
            void Add(ExcavationShape shape)
            {
                var pack = new HarvestInventory(Big);
                packs.Add(pack);
                var job = new ExcavationJob(shape, pack, miner.IsFoundation);
                jobs.Add(job);
                Assert.IsTrue(scheduler.Enqueue(job));
            }
            // The crater: 20 m radius, 40 m ahead of the player, centre 8 m below the ground.
            Add(ExcavationShape.Sphere(local + ahead * 40 - up * 8, 20));
            // Six "giant robots" digging capsules 60–140 m away.
            for (int i = 0; i < 6; i++)
            {
                float angle = i * 60 * Mathf.Deg2Rad;
                Vector3 dir = (side * Mathf.Cos(angle) + ahead * Mathf.Sin(angle)).normalized;
                Vector3 at = local + dir * (60 + i * 14) - up * 6;
                Add(new ExcavationShape(at, at + dir * 24, 6));
            }

            int initialSolid = planet.Data.SolidCount;
            double schedulerMax = 0, frameMax = 0, frameSum = 0, meshMax = 0, lastMesh = planet.RebuildMilliseconds;
            double spikeScheduler = 0, spikeMesh = 0;
            int frames = 0, slowFrames = 0;
            float deadline = Time.realtimeSinceStartup + 240;
            while ((scheduler.Active > 0 || planet.PendingRebuilds > 0) && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                frames++;
                schedulerMax = System.Math.Max(schedulerMax, scheduler.LastFrameMs);
                double frame = Time.unscaledDeltaTime * 1000;
                double mesh = planet.RebuildMilliseconds - lastMesh;
                lastMesh = planet.RebuildMilliseconds;
                meshMax = System.Math.Max(meshMax, mesh);
                if (frame > frameMax) { spikeScheduler = scheduler.LastFrameMs; spikeMesh = mesh; }
                frameMax = System.Math.Max(frameMax, frame);
                frameSum += frame;
                if (frame > 33) slowFrames++;
            }
            Assert.AreEqual(0, scheduler.Active, "All jobs finished within the time limit.");

            long booked = 0;
            int mined = 0;
            foreach (var pack in packs) booked += pack.Amount;
            foreach (var job in jobs) mined += job.Mined;
            int removed = initialSolid - planet.Data.SolidCount;
            Assert.Greater(mined, 20000, "The crater and the fleet removed a large volume.");
            Assert.AreEqual(removed, mined, "Every removed cell belongs to exactly one job.");
            Assert.AreEqual((long)mined * HarvestInventory.CubicMetre, booked, "Every removed cell is booked exactly once.");
            // The shared budget is 1.5 ms; one slice may overrun it a little (first touch of a chunk).
            Assert.Less(schedulerMax, 12, "The scheduler stays near its per-frame budget.");
            TestContext.Out.WriteLine(
                $"{mined} cells in {frames} frames · scheduler max {schedulerMax:F2} ms · frame mean {frameSum / Mathf.Max(1, frames):F1} ms, " +
                $"max {frameMax:F1} ms, {slowFrames} frames > 33 ms · meshes rebuilt {planet.MeshRebuilds} · " +
                $"baseline mean {baseSum / 60:F1} ms, max {baseMax:F1} ms · meshing max {meshMax:F1} ms · " +
                $"slowest frame: scheduler {spikeScheduler:F1} ms, meshing {spikeMesh:F1} ms");
        }
    }
}
