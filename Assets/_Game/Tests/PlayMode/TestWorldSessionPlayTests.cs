using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PlanetHarvest.Core;
using PlanetHarvest.TestWorld;
using UnityEngine;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    /// <summary>Stations 91 and 101 of the test world: a guest over a local link, and the round trip of a save.</summary>
    public class TestWorldSessionPlayTests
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

        private static IEnumerator Drive(string id, string scenario, float seconds)
        {
            var station = TestWorldDriver.Station(id);
            TestWorldDriver.Run(station, scenario);
            yield return null;
            yield return TestWorldDriver.Until(station, () => !station.Busy, seconds, scenario + " ends");
            TestWorldDriver.Director.Measure(station);
            TestContext.WriteLine(TestWorldDriver.Describe(station));
            Assert.IsEmpty(station.Notes, string.Join("\n", station.Notes));
            Assert.AreEqual(StationState.Ok, station.Report.State, TestWorldDriver.Describe(station));
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator TwsAGuestJoinsLateBuildsMinesLeavesAndReturns()
        {
            using var game = new GameDriver();
            yield return TestWorldDriver.Load(game);
            yield return Drive("91", "probe", 60);
            Assert.IsFalse(game.Miner.Crew.Hosting, "the probe closes its session");
            Assert.IsEmpty(TestWorldDriver.Director.CheckBalance(), "nothing is lost or doubled");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator TwsARoundTripKeepsEveryPartAndRunsOn()
        {
            using var game = new GameDriver();
            yield return TestWorldDriver.Load(game);
            // In full swing: material in chains, drones in the air, robots at work.
            yield return new WaitForSeconds(6);
            yield return Drive("101", "roundtrip", 20);
            Assert.IsTrue(Directory.Exists(Path.Combine(folder, "Testwelt")), "saves go into the folder of the test world");
            Assert.IsEmpty(Directory.GetFiles(folder), "nothing is written beside the player's saves");
            Assert.IsEmpty(TestWorldDriver.Director.CheckBalance(), "the balance holds after loading");

            // The loaded chains go on by themselves, and a station can be reset as before.
            var chain = TestWorldDriver.Station("81");
            double Delivered() => chain.Report.Rows.Where(r => r.Key == "testworld.row.tailings").Select(r => r.Actual).FirstOrDefault();
            TestWorldDriver.Director.Measure(chain);
            double before = Delivered();
            yield return TestWorldDriver.Until(chain, () => Delivered() > before, 60, "the whole chain runs on after loading");
            Assert.IsTrue(TestWorldDriver.Director.Reset(TestWorldDriver.Station("41")));
            Assert.IsEmpty(TestWorldDriver.Station("41").Notes);
            Assert.IsEmpty(TestWorldDriver.Director.CheckBalance(), "nothing is lost or doubled");
        }
    }
}
