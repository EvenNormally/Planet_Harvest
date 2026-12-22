using System.Collections;
using System.IO;
using NUnit.Framework;
using PlanetHarvest.Core;
using PlanetHarvest.TestWorld;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Station 82, the whole network (plan LOGISTIKNETZ scenarios 21, 23, 26; ENTSCHEIDUNGEN.md #307): it runs, survives a
    /// save in full swing, a late guest sees the same network, and an endurance run keeps the balance and its memory.
    /// </summary>
    public class TestWorldNetworkPlayTests
    {
        private const int Port = 24799;
        private string folder;

        [SetUp]
        public void Begin()
        {
            folder = Path.Combine(Path.GetTempPath(), "PlanetHarvestNetwork-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            SaveSlots.FolderOverride = folder;
        }

        [TearDown]
        public void End()
        {
            Time.timeScale = 1;
            TestWorldDriver.End();
            SaveSlots.FolderOverride = null;
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }

        private static void AssertOk(TestStation station)
        {
            TestWorldDriver.Director.Measure(station);
            TestContext.WriteLine(TestWorldDriver.Describe(station));
            Assert.IsEmpty(station.Notes, string.Join("\n", station.Notes));
            Assert.AreEqual(StationState.Ok, station.Report.State, TestWorldDriver.Describe(station));
        }

        private static IEnumerator StartNetwork(GameDriver game)
        {
            yield return TestWorldDriver.Load(game);
            var network = TestWorldDriver.Station("82");
            // 82 is built on demand: the mixed trunk 4C makes room for its sorter.
            var director = TestWorldDriver.Director;
            Assert.IsTrue(director.Unload(TestWorldDriver.Station("4C")));
            Assert.IsTrue(director.Rebuild(network));
            Assert.IsEmpty(network.Notes, string.Join("\n", network.Notes));
            Assert.IsTrue(TestWorldDriver.Director.Teleport(network));
            yield return new WaitForSeconds(1);
            AssertOk(network);
            TestWorldDriver.Run(network, "start");
            Assert.IsEmpty(network.Notes, string.Join("\n", network.Notes));
            // Store A holds only iron (row "foreign", checked by AssertOk); how much arrived first depends on the trunk's mix.
            yield return TestWorldDriver.Until(network, () => TestWorldDriver.Row(network, "inStore").Actual > 20 &&
                                                              TestWorldDriver.Row(network, "consumed").Actual > 50 &&
                                                              TestWorldDriver.Row(network, "dronesAway").Actual > 0, 120,
                "iron reaches store A, the rest the consumer, drones fly");
            AssertOk(network);
        }

        /// <summary>Scenario 21: saved with drones in the air, the dock unloading and packets on every chain; loaded, it runs on.</summary>
        [UnityTest, Timeout(400000)]
        public IEnumerator TwnTheWholeNetworkRunsAndSurvivesASaveInFullSwing()
        {
            using var game = new GameDriver();
            yield return StartNetwork(game);
            var network = TestWorldDriver.Station("82");
            var save = TestWorldDriver.Station("101");
            TestWorldDriver.Run(save, "roundtrip");
            yield return null;
            yield return TestWorldDriver.Until(save, () => !save.Busy, 20, "the round trip ends");
            AssertOk(save);
            double before = TestWorldDriver.Row(network, "trunkDelivered").Actual;
            yield return TestWorldDriver.Until(network, () => TestWorldDriver.Row(network, "trunkDelivered").Actual > before + 20, 60,
                "the trunk runs on after loading");
            AssertOk(network);
            Assert.IsEmpty(TestWorldDriver.Director.CheckBalance(), "nothing is lost or doubled");
        }

        /// <summary>Scenario 23: a guest joins the running network and gets the same chains, buildings and drones.</summary>
        [UnityTest, Timeout(400000)]
        public IEnumerator TwnALateGuestGetsTheSameNetwork()
        {
            using var game = new GameDriver();
            yield return StartNetwork(game);
            var miner = game.Miner;
            miner.Crew.Host(Port);
            Assert.IsTrue(miner.Crew.Hosting);
            using (var guest = new GuestProbe(miner.Planet, "netz-82", miner.Beams.Settings))
            {
                guest.Join(Port);
                for (float end = Time.realtimeSinceStartup + 20; !guest.Ready && Time.realtimeSinceStartup < end;)
                {
                    guest.Tick();
                    yield return null;
                }
                Assert.IsTrue(guest.Ready, "the guest has the world");
                long joined = guest.BytesReceived;
                for (float end = Time.realtimeSinceStartup + 3; Time.realtimeSinceStartup < end;)
                {
                    guest.Tick();
                    yield return null;
                }
                Assert.AreEqual(miner.Beams.Lines.Count, guest.Chains, "same chains");
                Assert.AreEqual(miner.Buildings.Ledger.Count, guest.Buildings.buildings.Length, "same buildings");
                Assert.AreEqual(miner.Buildings.Ledger.Collectors.Count, guest.Buildings.collectors?.Length ?? 0, 1.01, "the drones in the air (± one landing)");
                TestContext.WriteLine($"join {joined / 1024} KB, then {(guest.BytesReceived - joined) / 1024} KB in 3 s");
                Assert.Less(joined, 4 * 1024 * 1024, "the whole join stays small");
            }
            miner.Crew.StopSession();
            Assert.IsEmpty(TestWorldDriver.Director.CheckBalance(), "nothing is lost or doubled");
        }

        /// <summary>
        /// Scenario 26, shortened: ten minutes of game time at four times the speed. No stall without a cause, the balance
        /// holds at every check and the managed memory stays within 5 %.
        /// </summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator TwnTheNetworkRunsTenMinutesWithoutLossOrGrowth()
        {
            using var game = new GameDriver();
            yield return StartNetwork(game);
            var station = TestWorldDriver.Station("82");
            System.GC.Collect();
            yield return new WaitForSeconds(2);
            long memory = System.GC.GetTotalMemory(true), peak = memory;
            Time.timeScale = 4;
            float start = Time.time, worstStall = 0;
            double delivered = TestWorldDriver.Row(station, "trunkDelivered").Actual;
            while (Time.time - start < 600)
            {
                yield return new WaitForSecondsRealtime(10);
                Assert.IsEmpty(TestWorldDriver.Director.CheckBalance(), "balance at " + (Time.time - start).ToString("0") + " s");
                TestWorldDriver.Director.Measure(station);
                worstStall = Mathf.Max(worstStall, (float)TestWorldDriver.Row(station, "stalled").Actual);
                peak = System.Math.Max(peak, System.GC.GetTotalMemory(false));
            }
            Time.timeScale = 1;
            System.GC.Collect();
            yield return new WaitForSeconds(2);
            long after = System.GC.GetTotalMemory(true);
            AssertOk(station);
            double through = TestWorldDriver.Row(station, "trunkDelivered").Actual - delivered;
            TestContext.WriteLine($"10 min: trunk {through:0} m³, worst stall {worstStall:0.0} s, memory {memory / 1048576.0:0.0} → {after / 1048576.0:0.0} MB " +
                                  $"(peak {peak / 1048576.0:0.0}), native {Profiler.GetTotalAllocatedMemoryLong() / 1048576.0:0} MB");
            Assert.Greater(through, 1000, "the network keeps delivering");
            Assert.Less(worstStall, 30, "no stall without a cause");
            Assert.LessOrEqual(after, memory * 1.05, "no memory growth");
        }
    }
}
