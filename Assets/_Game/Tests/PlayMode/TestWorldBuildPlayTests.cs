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

        /// <summary>
        /// The house of station 54 from three sides (pictures only with Temp/ph-evidence): the whole house, a wall corner with
        /// its post from near, and the roof with railings where stairs and ramp arrive.
        /// </summary>
        private static IEnumerator HousePictures(GameDriver game)
        {
            var modules = game.Miner.Modules;
            Transform ramp = null;
            foreach (var module in modules.Ledger.All)
                if (module.Kind == PlanetHarvest.Construction.ModuleKind.Ramp) ramp = modules.RootOf(module.Id);
            Assert.NotNull(ramp, "the ramp of the house");
            Assert.Greater(modules.PostCount, 8, "posts stand at the ends of walls and railings");
            // The ramp rises towards the house; its corner lies 4 m ahead and 6 m to the right of the ramp's middle.
            Vector3 p = ramp.position, f = ramp.forward, r = ramp.right, u = ramp.up;
            Vector3 corner = p + f * 4 + r * 6;
            yield return game.EvidenceFrom("konstruktion_haus", p - f * 9 + r * 17 + u * 9, p + f * 8 + r * 2 + u * 2.5f);
            yield return game.EvidenceFrom("konstruktion_haus_ecke", corner - f * 4.5f + r * 4.5f + u * 2.6f, corner + u * 2.2f);
            yield return game.EvidenceFrom("konstruktion_haus_dach", p + f * 8 - r * 13 + u * 12, p + f * 8 + r * 2 + u * 4);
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
            yield return HousePictures(game);
            yield return Drive("61", 5, "tour", "tour");
            yield return Drive("64", 110, "sell", "fire");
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
            yield return Drive("81", 10, "sorterOff", "shortage", "repair");
            Assert.IsEmpty(TestWorldDriver.Director.CheckBalance(), "nothing is lost or doubled");
        }
    }
}
