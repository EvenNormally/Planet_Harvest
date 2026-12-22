using System.Collections;
using NUnit.Framework;
using PlanetHarvest.Mining;
using PlanetHarvest.TestWorld;
using UnityEngine;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    /// <summary>Stations 12 and 31 to 38 of the test world: deposits, hardness, holes, chunk borders, robots and lost ground.</summary>
    public class TestWorldMiningPlayTests
    {
        [TearDown]
        public void End() => TestWorldDriver.End();

        private static void AssertOk(TestStation station)
        {
            TestWorldDriver.Director.Measure(station);
            TestContext.WriteLine(TestWorldDriver.Describe(station));
            Assert.AreEqual(StationState.Ok, station.Report.State, TestWorldDriver.Describe(station));
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator TwmCutsFollowMaterialHardnessAndChunkBordersAndAResetPutsTheGroundBack()
        {
            using var game = new GameDriver();
            yield return TestWorldDriver.Load(game);
            var director = TestWorldDriver.Director;
            var data = game.Miner.Planet.Data;
            var runs = new[]
            {
                ("12", new[] { "stage0", "stage4" }), ("31", new[] { "sample" }), ("32", new[] { "hardness" }), ("33", new[] { "profiles" }),
                ("34", new[] { "tunnel", "trench", "cavern", "island" }), ("35", new[] { "repeat" }), ("38", new[] { "probe" })
            };
            foreach (var (id, scenarios) in runs)
            {
                var station = TestWorldDriver.Station(id);
                Assert.IsTrue(director.Teleport(station), id);
                yield return null;
                foreach (string scenario in scenarios)
                {
                    TestWorldDriver.Run(station, scenario);
                    yield return null;
                }
                if (id == "34")
                    yield return TestWorldDriver.Until(station, () => TestWorldDriver.Row(station, "islands").Actual > 0, 30, "the loose block is found");
                AssertOk(station);
                Assert.IsEmpty(station.Notes, id);
            }
            Assert.IsEmpty(director.CheckBalance(), "nothing is lost or doubled");

            // The ground of a reset station is whole again, the neighbours keep their holes.
            int Mined(string id)
            {
                int cells = 0;
                foreach (var cell in data.Removed)
                    foreach (var plot in TestWorldDriver.Station(id).Plots)
                        if (TestWorldLayout.Contains(plot, cell)) { cells++; break; }
                return cells;
            }
            Assert.Greater(Mined("35"), 0);
            Assert.Greater(Mined("33"), 0);
            int beside = Mined("33");
            Assert.IsTrue(director.Reset(TestWorldDriver.Station("35")));
            Assert.AreEqual(0, Mined("35"), "the ground is back");
            Assert.AreEqual(beside, Mined("33"), "the wall keeps its holes");
            Assert.IsEmpty(director.CheckBalance(), "putting ground back books nothing");
        }

        /// <summary>39: two collection stations with overlapping circles empty a giant's and a sweeper's box (#306).</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator TwmCollectionDronesEmptyRobotBoxesWithoutCrowding()
        {
            using var game = new GameDriver();
            yield return TestWorldDriver.Load(game);
            var station = TestWorldDriver.Station("39");
            Assert.IsEmpty(station.Notes);
            Assert.IsTrue(TestWorldDriver.Director.Teleport(station));
            yield return new WaitForSeconds(1);
            AssertOk(station);
            Assert.AreEqual(0, TestWorldDriver.Row(station, "sharedCrates").Actual, "no box before the scenario");
            TestWorldDriver.Run(station, "start");
            Assert.IsEmpty(station.Notes);
            yield return TestWorldDriver.Until(station, () => TestWorldDriver.Row(station, "dronesAway").Actual > 0, 10, "drones take off");
            Assert.AreEqual(2, TestWorldDriver.Row(station, "sharedCrates").Actual, "both boxes lie in both circles");
            Assert.Greater(game.Miner.Buildings.CollectorsShown, 0, "the drones are shown");
            yield return TestWorldDriver.Until(station, () => TestWorldDriver.Row(station, "collectorA").Actual + TestWorldDriver.Row(station, "collectorB").Actual >= 360 &&
                                                              TestWorldDriver.Row(station, "dronesAway").Actual == 0, 150, "both boxes are emptied");
            AssertOk(station);
            Assert.Greater(TestWorldDriver.Row(station, "collectorA").Actual, 0, "station A got material");
            Assert.Greater(TestWorldDriver.Row(station, "collectorB").Actual, 0, "station B got material");
            // The window lists the boxes in the circle.
            int id = 0;
            var ledger = game.Miner.Buildings.Ledger;
            for (int i = 0; i < ledger.Count; i++) if (ledger[i].Kind == PlanetHarvest.Buildings.BuildingKind.CollectorStation) { id = ledger[i].Id; break; }
            Assert.IsTrue(game.Miner.OpenDevice(DeviceTarget.Building(id)));
            yield return GameDriver.Evidence("sammelstation", .3f);
            game.Miner.CloseMenu();
            Assert.IsEmpty(TestWorldDriver.Director.CheckBalance(), "nothing is lost or doubled");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator TwmLostGroundPausesTheBuildingSinksTheMastAndRobotsKeepTheirBalance()
        {
            using var game = new GameDriver();
            yield return TestWorldDriver.Load(game);
            TestStation under = TestWorldDriver.Station("37"), robots = TestWorldDriver.Station("36");
            Assert.IsTrue(TestWorldDriver.Director.Teleport(under));
            yield return new WaitForSeconds(1);
            AssertOk(under);
            TestWorldDriver.Run(under, "undermine");
            yield return TestWorldDriver.Until(under, () => under.Report.State == StationState.Ok && TestWorldDriver.Has(under, "supportLost"), 20,
                "building, mast and hover node behave as the rules say");
            AssertOk(under);

            Assert.IsEmpty(robots.Notes);
            yield return TestWorldDriver.Until(robots, () => TestWorldDriver.Row(robots, "inStore").Actual > 5, 40, "the robot's ore reaches the store");
            AssertOk(robots);
            TestWorldDriver.Run(robots, "stop");
            yield return TestWorldDriver.Until(robots, () => TestWorldDriver.Row(robots, "robotsWorking").Actual == 0, 10, "all robots stop");
            Assert.IsTrue(TestWorldDriver.Director.Reset(robots));
            Assert.IsEmpty(robots.Notes, "the field can be built again");
            yield return new WaitForSeconds(2);
            AssertOk(robots);
            Assert.IsEmpty(TestWorldDriver.Director.CheckBalance(), "nothing is lost or doubled");
        }
    }
}
