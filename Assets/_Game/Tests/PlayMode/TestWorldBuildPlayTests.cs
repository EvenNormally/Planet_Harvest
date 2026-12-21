using System.Collections;
using NUnit.Framework;
using PlanetHarvest.TestWorld;
using UnityEngine;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Stations 51 to 81 of the test world: building rules on slopes, invalid places and decks, demolition while running,
    /// stores, shipping, failure and restart, and the whole chain from the robot to the orbit.
    /// </summary>
    public class TestWorldBuildPlayTests
    {
        [TearDown]
        public void End() => TestWorldDriver.End();

        private static bool Fine(TestStation station) => !station.Busy && (station.Report.State == StationState.Ok || station.Report.State == StationState.Info);

        private static IEnumerator Drive(string id, float seconds, params string[] scenarios)
        {
            var station = TestWorldDriver.Station(id);
            foreach (string scenario in scenarios)
            {
                TestWorldDriver.Run(station, scenario);
                yield return null;
                yield return TestWorldDriver.Until(station, () => Fine(station), seconds, scenario + " as expected");
                TestContext.WriteLine(scenario + ": " + TestWorldDriver.Describe(station));
                Assert.IsEmpty(station.Notes, string.Join("\n", station.Notes));
            }
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator TwbBuildingRulesHoldOnSlopesInvalidPlacesAndDecks()
        {
            using var game = new GameDriver();
            yield return TestWorldDriver.Load(game);
            foreach (string id in new[] { "51", "52", "53", "54", "61", "64" })
                Assert.IsEmpty(TestWorldDriver.Station(id).Notes, TestWorldDriver.Describe(TestWorldDriver.Station(id)));
            yield return Drive("51", 5, "life", "kinds");
            yield return Drive("52", 5, "tour");
            yield return Drive("53", 5, "tour");
            yield return Drive("54", 5, "deck", "height");
            yield return Drive("61", 5, "tour", "tour");
            yield return Drive("64", 60, "ship", "auto");
            Assert.IsEmpty(TestWorldDriver.Director.CheckBalance(), "nothing is lost or doubled");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator TwbDemolitionFailureAndSharedStoresLoseNothing()
        {
            using var game = new GameDriver();
            yield return TestWorldDriver.Load(game);
            foreach (string id in new[] { "55", "62", "71" })
                Assert.IsEmpty(TestWorldDriver.Station(id).Notes, TestWorldDriver.Describe(TestWorldDriver.Station(id)));
            yield return Drive("55", 25, "off", "on", "sender", "mast", "sink", "source");
            yield return Drive("62", 30, "hands");
            yield return Drive("71", 60, "off", "on", "undermine", "lower", "refill");
            Assert.IsEmpty(TestWorldDriver.Director.CheckBalance(), "nothing is lost or doubled");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator TwbWholeChainDeliversBacksUpAndRecovers()
        {
            using var game = new GameDriver();
            yield return TestWorldDriver.Load(game);
            var chain = TestWorldDriver.Station("81");
            Assert.IsEmpty(chain.Notes, TestWorldDriver.Describe(chain));
            yield return TestWorldDriver.Until(chain, () => Fine(chain), 90, "iron and copper reach their ports");
            TestContext.WriteLine(TestWorldDriver.Describe(chain));

            // Full tailings: stone backs up, nothing vanishes, and after the repair the rest runs on.
            TestWorldDriver.Run(chain, "surplus");
            yield return TestWorldDriver.Until(chain, () => TestWorldDriver.Row(chain, "blocked").Actual > 0, 60, "the rest backs up");
            Assert.AreEqual(StationState.Ok, chain.Report.State, TestWorldDriver.Describe(chain));
            TestWorldDriver.Run(chain, "repair");
            yield return TestWorldDriver.Until(chain, () => TestWorldDriver.Row(chain, "blocked").Actual < 1, 60, "the backlog dissolves by itself");
            yield return Drive("81", 10, "sorterOff", "shippingOff", "shortage", "repair");
            Assert.IsEmpty(TestWorldDriver.Director.CheckBalance(), "nothing is lost or doubled");
        }
    }
}
