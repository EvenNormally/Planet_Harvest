using System.Collections;
using NUnit.Framework;
using PlanetHarvest.TestWorld;
using UnityEngine;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    /// <summary>Stations 21 to 28 of the test world: seats, speed, ramps, steps, digging, transfer, dug ground and the leviathan.</summary>
    public class TestWorldVehiclePlayTests
    {
        [TearDown]
        public void End() => TestWorldDriver.End();

        /// <summary>Runs scenarios of a station to their end and checks its rows after each.</summary>
        private static IEnumerator Drive(string id, float seconds, params string[] scenarios)
        {
            var director = TestWorldDriver.Director;
            var station = TestWorldDriver.Station(id);
            Assert.IsTrue(director.Teleport(station), id);
            yield return null;
            foreach (string scenario in scenarios)
            {
                TestWorldDriver.Run(station, scenario);
                yield return null;
                yield return TestWorldDriver.Until(station, () => !station.Busy, seconds, scenario + " ends");
                yield return TestWorldDriver.Until(station, () => station.Report.State == StationState.Ok, 8, scenario + " as expected");
                TestContext.WriteLine(scenario + ": " + TestWorldDriver.Describe(station));
            }
            Assert.IsEmpty(station.Notes, id);
        }

        /// <summary>Station 29: the cargo dock unloads and loads the hauler on its pad, also with a rider on it, stops when it leaves, waits when full (#305, #474).</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator TwvCargoDockUnloadsLoadsAndStops()
        {
            using var game = new GameDriver();
            yield return TestWorldDriver.Load(game);
            yield return Drive("29", 30, "unload");
            // The window shows the hauler on the pad, its hold and the dock's buffer.
            var miner = Object.FindAnyObjectByType<PlanetHarvest.Mining.EarthMining>();
            int dock = 0;
            var ledger = miner.Buildings.Ledger;
            for (int i = 0; i < ledger.Count; i++) if (ledger[i].Kind == PlanetHarvest.Buildings.BuildingKind.CargoDock) dock = ledger[i].Id;
            Assert.IsTrue(miner.OpenDevice(PlanetHarvest.Mining.DeviceTarget.Building(dock)));
            yield return GameDriver.Evidence("frachtdock", .3f);
            miner.CloseMenu();
            yield return Drive("29", 30, "load");
            // With a rider on the hauler the dock works just the same, and shows it: samples fly from the hold to the beam head.
            var station = TestWorldDriver.Station("29");
            TestWorldDriver.Run(station, "ridden");
            yield return new WaitForSeconds(1.5f);
            Assert.Greater(miner.Buildings.DockLumps, 0, "samples on their way between hauler and dock");
            yield return GameDriver.Evidence("frachtdock-entlaedt", .1f);
            yield return TestWorldDriver.Until(station, () => !station.Busy, 30, "ridden ends");
            yield return TestWorldDriver.Until(station, () => station.Report.State == StationState.Ok, 8, "ridden as expected");
            TestContext.WriteLine("ridden: " + TestWorldDriver.Describe(station));
            yield return Drive("29", 30, "away", "full");
            Assert.IsEmpty(TestWorldDriver.Director.CheckBalance(), "nothing is lost or doubled");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator TwvVehiclesClimbStepsAndFollowDugGround()
        {
            using var game = new GameDriver();
            yield return TestWorldDriver.Load(game);
            yield return Drive("24", 60, "GiantDrill", "BucketWheel", "CrystalCrawler");
            yield return Drive("27", 5, "crater");
            Assert.IsEmpty(TestWorldDriver.Director.CheckBalance(), "nothing is lost or doubled");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator TwvVehiclesBoardDriveAndCrossRamps()
        {
            using var game = new GameDriver();
            yield return TestWorldDriver.Load(game);
            yield return Drive("21", 5, "seats");
            yield return Drive("22", 40, "speed");
            yield return Drive("23", 60, "ramps", "crawler");
            Assert.IsEmpty(TestWorldDriver.Director.CheckBalance(), "nothing is lost or doubled");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator TwvHoldsMatchTheGroundTheHopperAndTheOrbit()
        {
            using var game = new GameDriver();
            yield return TestWorldDriver.Load(game);
            yield return Drive("25", 20, "borer", "wheel", "crawler", "together", "full");
            Assert.IsEmpty(TestWorldDriver.Director.CheckBalance(), "holds");
            yield return Drive("26", 45, "unload", "beam", "collect");
            Assert.IsEmpty(TestWorldDriver.Director.CheckBalance(), "transfer");
            yield return Drive("28", 20, "maw", "layer");
            Assert.IsEmpty(TestWorldDriver.Director.CheckBalance(), "orbit");
        }
    }
}
