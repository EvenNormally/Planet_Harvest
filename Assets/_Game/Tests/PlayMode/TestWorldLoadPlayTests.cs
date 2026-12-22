using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using PlanetHarvest.Core;
using PlanetHarvest.TestWorld;
using UnityEngine;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Load scenarios of station 111: each runs for a while and is measured. Limits cover the work of the game's own systems;
    /// frame times of an editor on an unknown computer are written down, not judged (see Docs/Reports/QA-018).
    /// </summary>
    [Category("Profiling")]
    public class TestWorldLoadPlayTests
    {
        private string folder;

        [SetUp]
        public void Begin()
        {
            folder = Path.Combine(Path.GetTempPath(), "PlanetHarvestTestWorld-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            SaveSlots.FolderOverride = folder;
        }

        [TearDown]
        public void End()
        {
            TestWorldDriver.End();
            SaveSlots.FolderOverride = null;
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator TwlEveryLoadRunsAndKeepsTheBalance()
        {
            using var game = new GameDriver();
            // A measurement never runs capped by the frame-rate setting.
            FramePacing.MeasureUnlimited = true;
            yield return TestWorldDriver.Load(game);
            var director = TestWorldDriver.Director;
            var station = TestWorldDriver.Station("111");
            var wrong = new List<string>();
            yield return new WaitForSeconds(5);
            director.Meter.Restart();
            yield return new WaitForSeconds(10);
            TestContext.WriteLine("Grundlast: " + director.Meter.Describe() + "\n  " + director.Meter.Spikes.Describe());
            foreach (var scenario in new[] { "robots", "chains", "vehicles", "terrain", "all" })
            {
                TestWorldDriver.Run(station, scenario);
                yield return new WaitForSeconds(3);
                // The start itself (placing, meshing the field) is not part of the running load.
                director.Meter.Restart();
                yield return new WaitForSeconds(12);
                string measured = director.Meter.Describe() + "\n  " + director.Meter.Spikes.Describe();
                director.Measure(station);
                TestContext.WriteLine(scenario + ": " + measured + "\n" + TestWorldDriver.Describe(station));
                if (station.Notes.Count > 0) wrong.Add(scenario + ": " + string.Join(", ", station.Notes));
                if (station.Report.State == StationState.Wrong) wrong.Add(scenario + ": " + TestWorldDriver.Describe(station));
            }
            TestWorldDriver.Run(station, "stop");
            yield return null;
            Assert.IsFalse(game.Miner.Crew.Hosting, "the load closes its session");
            Assert.IsTrue(director.Reset(station));
            foreach (var other in director.Stations) yield return TestWorldDriver.Until(other, () => !other.Busy, 60, "scenario ends");
            foreach (var (material, difference) in director.CheckBalance()) wrong.Add($"{material}: {difference} cm³");
            Assert.IsEmpty(wrong, string.Join("\n", wrong));
        }
    }
}
